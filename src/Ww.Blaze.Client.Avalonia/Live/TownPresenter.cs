using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The live town and temple (plan M4.3): the server's <see cref="TownSnapshot"/> becomes the models the town square and the temple draw, and the clicks become town commands.
/// The prices, Wounds and max HP all come from the snapshot; whether a cure can be paid is the server's too (the button is disabled from the snapshot, and a refusal is shown anyway).
/// </summary>
public sealed class TownPresenter : ITownActions
{
    private static readonly string[] Tints = ["#e2b857", "#6fb0d6", "#7fc9a0", "#d98fc7", "#c9a27f", "#9a8fe0"];

    private readonly GameClient _client;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _running;
    private bool _confirming;

    public TownPresenter(GameClient client) => _client = client;

    public event Action? Changed;

    /// <summary>The last thing the server refused, shown under the Cure all button until the next action.</summary>
    public string? Notice { get; private set; }

    public TownSnapshot? Snapshot => _client.Town;
    public bool InTemple => Snapshot is { Screen: "temple" };
    public bool InPartyHall => Snapshot is { Screen: "partyHall" };
    public bool InForge => Snapshot is { Screen: "forge" or "stash" };
    public bool Confirming => _confirming;

    public void Refresh() => Changed?.Invoke();

    /// <summary>Opens the hero sheet overlay (set by the game view).</summary>
    public Action? OpenSheet { get; set; }

    public void HeroSheetsClicked() => OpenSheet?.Invoke();

    public async Task WhenIdleAsync()
    {
        while (Volatile.Read(ref _running) > 0) await Task.Delay(2);
    }

    private void Do(Func<long, ClientMessage> make)
    {
        if (_running > 0) return;
        Notice = null;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(make);
            await _client.FlushAsync();
            if (!result.Ok) Notice = Refusal(result.Refusal);
        });
    }

    private async Task Run(Func<Task> op)
    {
        Interlocked.Increment(ref _running);
        await _lock.WaitAsync();
        try { await op(); }
        catch (Exception e) when (e is IOException or InvalidOperationException or TimeoutException or OperationCanceledException or System.Net.WebSockets.WebSocketException)
        {
            Notice = e is TimeoutException ? "The server did not answer." : e.Message;
        }
        finally
        {
            _lock.Release();
            Interlocked.Decrement(ref _running);
        }
        Changed?.Invoke();
    }

    private static string Refusal(string? r) => r switch
    {
        "CannotAfford" => "The party cannot pay for that.",
        "NothingToCure" => "Nobody has Wounds to cure.",
        "NotAvailable" => "That place is not open yet.",
        "WrongMode" => "Not now.",
        var other => $"Not allowed: {other}."
    };

    // ------------------------------------------------------------------------------------------------ clicks

    public void TempleClicked() => Do(q => new OpenTownScreenCmd(q, InTemple ? "town" : "temple"));
    public void ForgeTileClicked() => Do(q => new OpenTownScreenCmd(q, Snapshot is { Screen: "forge" } ? "town" : "forge"));
    public void StashTileClicked() => Do(q => new OpenTownScreenCmd(q, Snapshot is { Screen: "stash" } ? "town" : "stash"));

    /// <summary>The hero sheet's Open forge: the forge, unless it is already open.</summary>
    public void OpenForgeFromSheet()
    {
        if (Snapshot is { Screen: "forge" }) return;
        Do(q => new OpenTownScreenCmd(q, "forge"));
    }

    public void PartyHallClicked() => Do(q => new OpenTownScreenCmd(q, InPartyHall ? "town" : "partyHall"));
    public void LeaveTownClicked() => Do(q => new LeaveTownCmd(q));
    public void CureClicked(int hero) => Do(q => new CureCmd(q, hero));

    public void CureAllClicked()
    {
        if (Snapshot is not { PartyWounds: > 0 }) return;
        _confirming = true;
        Notice = null;
        Changed?.Invoke();
    }

    public void CureAllDismissed()
    {
        _confirming = false;
        Changed?.Invoke();
    }

    public void CureAllConfirmed()
    {
        _confirming = false;
        Do(q => new CureCmd(q));
    }

    // ------------------------------------------------------------------------------------------------ models

    private static string Money(double v) => Math.Round(v).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    private static string Plural(int n, string word) => $"{n} {word}{(n == 1 ? "" : "s")}";
    private static string ShortName(string name) => CombatPresenter.DisplayName(name).Split(' ').Last();
    private static string ClassOf(string name) { var w = CombatPresenter.DisplayName(name).Split(' '); return w.Length > 1 ? string.Join(' ', w[..^1]) : "Hero"; }

    public TopBarModel BuildTopBar() => Snapshot is { } t
        ? new TopBarModel(t.Screen switch { "temple" => "World map / Town / Temple", "partyHall" => "World map / Town / Party hall", "forge" => "World map / Town / Forge", "stash" => "World map / Town / Stash", _ => "World map / Town" }, "Loot", (int)Math.Round(t.Loot), "Essence", (int)Math.Round(t.Essence))
        : new TopBarModel("Town");

    /// <summary>The party rail in town: every hero at his max HP (nothing is fought here), and a footer that follows the screen (Wounds in the temple, essence at the forge, loot elsewhere).</summary>
    public PartyRailModel BuildRail()
    {
        if (Snapshot is not { } t) return new PartyRailModel(0, [], new RailFooterModel("Loot", "-"));
        var heroes = t.Heroes.Select(h => new HeroTileModel(ShortName(h.Name), h.ClassId.Length > 0 ? char.ToUpperInvariant(h.ClassId[0]) + h.ClassId[1..] : ClassOf(h.Name), t.PartyLevel, h.MaxHp, h.MaxHp, h.Wounds, [], Tints[h.Id % Tints.Length])).ToList();
        var footer = t.Screen switch
        {
            "temple" => new RailFooterModel("Wounds in party", t.PartyWounds.ToString()),
            "forge" or "stash" => new RailFooterModel("Essence", Money(t.Essence)),
            _ => new RailFooterModel("Loot", Money(t.Loot)),
        };
        return new PartyRailModel(t.PartyLevel, heroes, footer);
    }

    public TownHubModel BuildHub()
    {
        if (Snapshot is not { } t) return new TownHubModel("", [], "");
        return new TownHubModel("Walls, a bell and a place to rest.",
            [("Visit fee paid", Money(t.FeePaid)), ("Loot in hand", Money(t.Loot)), ("Wounds in the party", t.PartyWounds.ToString()), ("Cure price per Wound", Money(t.CurePrice))],
            "The temple cures Wounds for loot, the party hall moves attribute points, and the forge makes runes from essence. The stash holds the runes that are not in a socket. Leave town to go back to the world map; the visit fee is not paid again until the next visit.");
    }

    public TempleModel BuildTemple()
    {
        if (Snapshot is not { } t) return MockTemple.Model(false);
        var rows = t.Heroes.Select(h =>
        {
            bool hurt = h.Wounds > 0;
            bool afford = h.CureCost <= t.Loot;
            string hp = hurt ? $"{h.MaxHp} to {h.CuredMaxHp}" : h.MaxHp.ToString();
            string note = hurt ? $"Max HP {h.MaxHp}. Cured, it is {h.CuredMaxHp}." : $"Max HP {h.MaxHp}. Nothing to cure.";
            string wounds = hurt ? $"{Plural(h.Wounds, "Wound")}. Max HP is {h.Wounds * t.WoundPercent} per cent lower." : "No Wounds.";
            return new TempleHeroModel(h.Id, ShortName(h.Name)[..1], Tints[h.Id % Tints.Length], ShortName(h.Name), $"{ClassOf(h.Name)} {t.PartyLevel}", h.Wounds, wounds, hp, note,
                hurt ? Money(h.CureCost) : "—", hurt && afford, hurt && !afford ? $"It costs {Money(h.CureCost)} and the party has {Money(t.Loot)}." : null);
        }).ToList();

        bool any = t.PartyWounds > 0, canAll = any && t.CureAllCost <= t.Loot;
        string? why = !any ? "Nobody has Wounds to cure." : !canAll ? $"The party has {Money(t.Loot)} loot; curing everyone costs {Money(t.CureAllCost)}." : null;
        string note2 = Notice ?? (any ? $"{Plural(t.PartyWounds, "Wound")}. Leaves {Money(t.Loot - t.CureAllCost)} loot." : "The party is healthy.");
        var dialog = _confirming && any
            ? new TempleDialogModel(t.Heroes.Where(h => h.Wounds > 0).Select(h => (ShortName(h.Name), Plural(h.Wounds, "Wound"))).ToList(), $"{Plural(t.PartyWounds, "Wound")} at {Money(t.CurePrice)}", Money(t.CureAllCost), $"Cure all, {Money(t.CureAllCost)} loot")
            : null;
        return new TempleModel($"Curing costs {Money(t.CurePrice)} loot per Wound. A Wound is {t.WoundPercent} per cent of base HP; a hero holds up to {t.WoundCap} and can gain one per fight.", rows,
            $"{Money(t.FeePaid)} loot",
            $"You paid {Money(t.FeePaid)} loot to enter town. The fee is the same however many Wounds you cure. It is why a trip home is a real choice.",
            $"{Money(t.CureAllCost)} loot", note2, canAll, why is not null && Notice is null ? why : null, dialog);
    }
}
