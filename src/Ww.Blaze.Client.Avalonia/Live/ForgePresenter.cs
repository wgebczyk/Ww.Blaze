using System.Globalization;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The live forge and stash (plan M4.7): asks the server for the forge's list (<see cref="ForgeQuery"/>), keeps the tab, tier and selected rune, and turns clicks into <see cref="ForgeRuneCmd"/> and <see cref="BreakRuneCmd"/>.
/// It holds no rules: the prices, the refund, the text of each tier and whether the essence reaches all come from the reply. The town navigation is the town presenter's.
/// </summary>
public sealed class ForgePresenter : IForgeActions
{
    private static readonly string[] ShapeOrder = ["damage", "status", "movement", "healing", "multi", "usage"];
    private static readonly string[] DefenseOrder = ["guard", "ward", "resist"];

    private readonly GameClient _client;
    private readonly TownPresenter _town;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _running;
    private bool _loading;
    private bool _failed;
    private int _tab;
    private int _tier = 1;
    private string? _def;

    public ForgePresenter(GameClient client, TownPresenter town)
    {
        _client = client;
        _town = town;
    }

    public event Action? Changed;

    public string? Notice { get; private set; }
    public ForgeDto? Forge { get; private set; }
    public int Tab => _tab;
    public int Tier => _tier;
    public string? Selected => _def;

    public async Task WhenIdleAsync()
    {
        while (Volatile.Read(ref _running) > 0) await Task.Delay(2);
    }

    /// <summary>The forge is not showing any more: the choices are forgotten.</summary>
    public void Reset()
    {
        Forge = null; Notice = null; _loading = false; _failed = false; _tab = 0; _tier = 1; _def = null;
    }

    public void EnsureLoaded()
    {
        if (Forge is null && !_loading && !_failed) Reload();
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

    private void Reload()
    {
        _loading = true;
        _ = Run(async () =>
        {
            try
            {
                var reply = await _client.RequestAsync(q => new ForgeQuery(q));
                if (reply is ForgeReply r) Forge = r.Forge;
                else if (reply is Refused f) { Notice = Refusal(f.Reason); _failed = true; }   // no retry loop: the screen shows the refusal
            }
            finally { _loading = false; }
        });
    }

    private void Do(Func<long, ClientMessage> make)
    {
        Notice = null;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(make);
            await _client.FlushAsync();
            if (!result.Ok) Notice = Refusal(result.Refusal);
            Forge = null;
            Reload();   // queued behind this command: the list as it is now
        });
    }

    private static string Refusal(string? r) => r switch
    {
        Refusals.NotEnoughEssence => "There is not enough essence.",
        Refusals.NotInStash => "That rune is not in the stash.",
        Refusals.WrongMode => "Not now.",
        var other => $"Not allowed: {other}."
    };

    // ------------------------------------------------------------------------------------------------ clicks

    public void TabPicked(int tab)
    {
        if (tab == _tab) return;
        _tab = tab; _def = null; Notice = null;
        Changed?.Invoke();
    }

    public void TierPicked(int tier)
    {
        if (tier is < 1 or > 3 || tier == _tier) return;
        _tier = tier; Notice = null;
        Changed?.Invoke();
    }

    public void ItemPicked(string def)
    {
        _def = def; Notice = null;
        Changed?.Invoke();
    }

    public void ForgeConfirmed()
    {
        if (CurrentItem() is not { } item || Forge is not { } f) return;
        int price = item.Tiers[_tier - 1].Price;
        if (price > f.Essence) return;
        string def = item.Def; int tier = _tier;
        Do(q => new ForgeRuneCmd(q, def, tier));
    }

    public void BreakClicked(int serial) => Do(q => new BreakRuneCmd(q, serial));

    // the town navigation
    public void TempleClicked() => _town.TempleClicked();
    public void PartyHallClicked() => _town.PartyHallClicked();
    public void ForgeTileClicked() => _town.ForgeTileClicked();
    public void StashTileClicked() => _town.StashTileClicked();
    public void LeaveTownClicked() => _town.LeaveTownClicked();
    public string? LockedQuest(int place) => _town.LockedQuest(place);
    public bool QuestSelected(int place) => _town.QuestSelected(place);
    public void QuestClicked(int place) => _town.QuestClicked(place);
    public string? LeaveBlocked => _town.LeaveBlocked;
    public void HeroSheetsClicked() => _town.HeroSheetsClicked();
    public void CureClicked(int hero) => _town.CureClicked(hero);
    public void CureAllClicked() => _town.CureAllClicked();
    public void CureAllConfirmed() => _town.CureAllConfirmed();
    public void CureAllDismissed() => _town.CureAllDismissed();

    // ------------------------------------------------------------------------------------------------ model

    private static string N0(double v) => Math.Round(v).ToString("N0", CultureInfo.InvariantCulture);
    private static string Roman(int t) => t switch { 1 => "I", 2 => "II", _ => "III" };
    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private IEnumerable<ForgeItemDto> OnTab() => Forge is null ? [] : Forge.Catalog.Where(i => i.Defense == (_tab == 1));

    private ForgeItemDto? CurrentItem() => OnTab().FirstOrDefault(i => i.Def == _def) ?? OnTab().FirstOrDefault();

    /// <summary>The kind of place a rune fits, from the flags of its kind.</summary>
    private static string FitNote(ForgeItemDto i)
    {
        if (i.Defense) return "Fits armor: each piece takes one defense rune, and Guard, Ward and Resist appear once on the whole set.";
        var notes = new List<string> { "One rune per category in each power." };
        if (i.EncounterOnly) notes.Add("Fits encounter powers only.");
        if (i.NotOnArea) notes.Add("Not on area powers.");
        if (i.NeedsMovement) notes.Add("Needs a power with a direction.");
        return string.Join(" ", notes);
    }

    private static string Detail(ForgeItemDto i, ForgeTierDto t) => $"{Cap(i.Category)}, {Lower(t.Text)}";
    private static string Lower(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];

    public ForgeModel? BuildModel()
    {
        if (Forge is not { } f || CurrentItem() is not { } item) return null;
        var tier = item.Tiers[_tier - 1];
        _def = item.Def;

        var stash = f.Stash.Select(r => new ForgeStashRowModel(r.Serial, $"{r.Name} {Roman(r.Tier)}", $"{Cap(r.Category)}, {Lower(r.Text)} Breaks for {r.Refund}.")).ToList();
        string stashNote = f.Stash.Count == 0
            ? "Breaking a rune returns half of what it cost to forge. A rune is frozen when forged: it never grows stronger."
            : $"Breaking a rune returns half of what it cost to forge ({string.Join(", ", f.Stash.Select(r => r.Refund).Distinct().Order())} essence here). A rune is frozen when forged: it never grows stronger.";

        var order = _tab == 1 ? DefenseOrder : ShapeOrder;
        var groups = OnTab().GroupBy(i => i.Category).OrderBy(g => Array.IndexOf(order, g.Key))
            .Select(g => new ForgeGroupModel(Cap(g.Key), [.. g.Select(i =>
            {
                var t = i.Tiers[_tier - 1];
                return new ForgeItemModel(i.Def, $"{i.Name} {Roman(_tier)}", t.Text, t.Price.ToString(CultureInfo.InvariantCulture), i.Def == item.Def);
            })])).ToList();

        double missing = tier.Price - f.Essence;
        bool can = missing <= 0;
        string why = $"You need {N0(missing)} more essence.";
        string name = $"{item.Name} {Roman(_tier)}";
        string price = $"{tier.Price} essence";
        string priceText = $"Price is a weight times the essence of a fair fight. {item.Name} has weight {item.Weight}. A tier II rune costs weight times 12; tier I weight times 4, tier III weight times 41.";
        return new ForgeModel($"{stash.Count} rune{(stash.Count == 1 ? "" : "s")}, not in a power", stash, stashNote, _tab, _tier, groups, name, tier.Text,
            "Frozen when forged: it never grows stronger.", price, priceText, N0(f.Essence), can ? N0(f.Essence - tier.Price) : "—", FitNote(item), $"Forge {name}, {price}", can, can ? null : why, Notice, _town.Snapshot is not { } t || (t.Unlocked & 2) != 0);   // the stash is open before the forge is (prologue)
    }
}
