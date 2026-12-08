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
    public bool InTemple => Snapshot is { Screen: WireScreens.Temple };
    public bool InPartyHall => Snapshot is { Screen: WireScreens.PartyHall };
    public bool InForge => Snapshot is { Screen: WireScreens.Forge or WireScreens.Stash };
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
        Refusals.CannotAfford => "The party cannot pay for that.",
        Refusals.NothingToCure => "Nobody has Wounds to cure.",
        Refusals.NotAvailable or Refusals.Locked => "That place is not open yet.",
        Refusals.QuestsOpen => "Three quests open the road out; finish them first.",
        Refusals.WrongMode => "Not now.",
        var other => $"Not allowed: {other}."
    };

    // ------------------------------------------------------------------------------------------------ clicks

    public void TempleClicked() { _quest = -1; Do(q => new OpenTownScreenCmd(q, InTemple ? WireScreens.Town : WireScreens.Temple)); }
    public void ForgeTileClicked() { _quest = -1; Do(q => new OpenTownScreenCmd(q, Snapshot is { Screen: WireScreens.Forge } ? WireScreens.Town : WireScreens.Forge)); }
    public void StashTileClicked() { _quest = -1; Do(q => new OpenTownScreenCmd(q, Snapshot is { Screen: WireScreens.Stash } ? WireScreens.Town : WireScreens.Stash)); }

    /// <summary>The hero sheet's Open forge: the forge, unless it is already open.</summary>
    public void OpenForgeFromSheet()
    {
        if (Snapshot is { Screen: WireScreens.Forge }) return;
        Do(q => new OpenTownScreenCmd(q, WireScreens.Forge));
    }

    public void PartyHallClicked() { _quest = -1; Do(q => new OpenTownScreenCmd(q, InPartyHall ? WireScreens.Town : WireScreens.PartyHall)); }
    public void LeaveTownClicked() => Do(q => new LeaveTownCmd(q));

    // ------------------------------------------------------------------------------------------------ prologue quests (dungeon-runs.md 10)

    // placeholder texts until the naming pass (plan M5.7): the quest that unlocks each place, in the order temple, forge, party hall
    private static readonly string[] Places = [WireScreens.Temple, WireScreens.Forge, WireScreens.PartyHall];
    private static readonly string[] PlaceNames = ["temple", "forge", "party hall"];
    private static readonly string[] QuestNames = ["Reopen the temple", "Relight the forge", "Reclaim the party hall"];

    private int _quest = -1;

    private bool Locked(int place) => Snapshot is { } t && place is >= 0 and < 3 && (t.Unlocked & (1 << place)) == 0;

    public string? LockedQuest(int place) => Locked(place) ? QuestNames[place] : null;

    public bool QuestSelected(int place) => _quest == place && Locked(place);

    public void QuestClicked(int place)
    {
        if (!Locked(place) || _running > 0) return;
        _quest = place;
        Notice = null;
        if (Snapshot is { Screen: not WireScreens.Town }) Do(q => new OpenTownScreenCmd(q, WireScreens.Town));   // the briefing is on the square: walk back to it from the stash
        else Changed?.Invoke();
    }

    public void QuestDismissed()
    {
        _quest = -1;
        Changed?.Invoke();
    }

    public void BeginQuestClicked()
    {
        if (!QuestSelected(_quest)) return;
        string place = Places[_quest];
        _quest = -1;
        Do(q => new EnterQuestCmd(q, place));
    }

    public string? LeaveBlocked => Snapshot is { CanLeave: false } ? "Three quests open the road out; finish them first." : null;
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
        ? new TopBarModel(t.Screen switch { WireScreens.Temple => "World map / Town / Temple", WireScreens.PartyHall => "World map / Town / Party hall", WireScreens.Forge => "World map / Town / Forge", WireScreens.Stash => "World map / Town / Stash", _ => "World map / Town" }, "Loot", (int)Math.Round(t.Loot), "Essence", (int)Math.Round(t.Essence))
        : new TopBarModel("Town");

    /// <summary>The party rail in town: every hero at his max HP (nothing is fought here), and a footer that follows the screen (Wounds in the temple, essence at the forge, loot elsewhere).</summary>
    public PartyRailModel BuildRail()
    {
        if (Snapshot is not { } t) return new PartyRailModel(0, [], new RailFooterModel("Loot", "-"));
        var heroes = t.Heroes.Select(h => new HeroTileModel(ShortName(h.Name), h.ClassId.Length > 0 ? char.ToUpperInvariant(h.ClassId[0]) + h.ClassId[1..] : ClassOf(h.Name), t.PartyLevel, h.MaxHp, h.MaxHp, h.Wounds, [], Tints[h.Id % Tints.Length])).ToList();
        var footer = t.Screen switch
        {
            WireScreens.Temple => new RailFooterModel("Wounds in party", t.PartyWounds.ToString()),
            WireScreens.Forge or WireScreens.Stash => new RailFooterModel("Essence", Money(t.Essence)),
            _ => new RailFooterModel("Loot", Money(t.Loot)),
        };
        return new PartyRailModel(t.PartyLevel, heroes, footer);
    }

    public TownHubModel BuildHub()
    {
        if (Snapshot is not { } t) return new TownHubModel("", [], "");
        if (t.Quest is { } quest)
        {
            // the prologue: places are locked, each behind a quest; the facts are those of the party's strength now
            var rows = Enumerable.Range(0, 3).Select(p => new QuestRowModel(QuestNames[p], PlaceNames[p], !Locked(p))).ToList();
            QuestBriefModel? brief = null;
            if (QuestSelected(_quest))
            {
                int p = _quest;
                brief = new QuestBriefModel(QuestNames[p], PlaceNames[p], "[Story text. Why the place is shut and what waits inside. Not written yet.]",
                    [("Party", $"{quest.PartySize} heroes"), ("Rooms", $"{quest.Rooms}, then a boss with {(quest.BossActions == 1 ? "one action" : $"{quest.BossActions} actions")}"),
                     ("Unlocks", $"the {PlaceNames[p]}"), ("A hero joins", quest.HeroJoins ? "yes, when it is done" : "no, the party is complete")], "Begin quest");
            }
            return new TownHubModel("The walls hold, but the doors are shut.",
                [("Heroes", quest.PartySize.ToString())],
                "Choose a shut place to see its quest. The quests can be done in any order; each opens its place. Wounds, loot and the visit fee start once the temple is open. The road out opens when all three are done.", rows, brief);
        }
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
