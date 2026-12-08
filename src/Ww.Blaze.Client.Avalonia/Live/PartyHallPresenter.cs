using System.Globalization;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The live party hall (plan M4.6): keeps the draft attributes of each hero, asks the server what the draft would do (<see cref="RespecPreviewQuery"/>) after every stepper click, and turns the reply into the model the
/// respec screen draws. It holds no rules: the floor, the pool, the numbers, the gear that stops fitting, the price and the free undo all come from the reply; the buttons are disabled from it, and a refusal is shown anyway.
/// The town navigation is the town presenter's.
/// </summary>
public sealed class PartyHallPresenter : IPartyHallActions
{
    private static readonly string[] Attributes = ["Might", "Agility", "Mind"];

    private readonly GameClient _client;
    private readonly TownPresenter _town;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<int, int[]> _draft = [];
    private readonly HashSet<int> _spent = [];
    private int _running;
    private int _hero;
    private bool _dialog;
    private bool _loading;
    private bool _failed;

    public PartyHallPresenter(GameClient client, TownPresenter town)
    {
        _client = client;
        _town = town;
    }

    public event Action? Changed;

    public string? Notice { get; private set; }
    public RespecPreviewDto? Preview { get; private set; }
    public int Hero => _hero;
    public bool DialogOpen => _dialog;

    public async Task WhenIdleAsync()
    {
        while (Volatile.Read(ref _running) > 0) await Task.Delay(2);
    }

    /// <summary>The party hall is not showing any more: the drafts are forgotten (a respec not confirmed is not kept).</summary>
    public void Reset()
    {
        _draft.Clear(); _spent.Clear();
        Preview = null; _hero = 0; _dialog = false; _loading = false; _failed = false; Notice = null;
    }

    /// <summary>Asks for the preview of the hero when there is none (the screen was just opened).</summary>
    public void EnsureLoaded()
    {
        if (Preview is null && !_loading && !_failed) Reload();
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
        int hero = _hero;
        _draft.TryGetValue(hero, out var d);
        _ = Run(async () =>
        {
            try
            {
                var reply = await _client.RequestAsync(q => new RespecPreviewQuery(q, hero, d?[0], d?[1], d?[2]));
                if (hero != _hero) return;   // another tab was picked meanwhile
                if (reply is RespecPreviewReply r)
                {
                    Preview = r.Preview;
                    _draft.TryAdd(hero, [r.Preview.NewMight, r.Preview.NewAgility, r.Preview.NewMind]);
                }
                else if (reply is Refused f) { Notice = Refusal(f.Reason); _failed = true; }   // no retry loop: the screen shows the refusal
            }
            finally { _loading = false; }
        });
    }

    private void Do(Func<long, ClientMessage> make, Action? ok = null)
    {
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(make);
            await _client.FlushAsync();
            if (!result.Ok) Notice = Refusal(result.Refusal);
            else ok?.Invoke();
        });
    }

    private static string Refusal(string? r) => r switch
    {
        Refusals.CannotAfford => "The party cannot pay for that.",
        Refusals.BadAttributes => "Those attributes are not allowed.",
        Refusals.NothingToChange => "Nothing has moved.",
        Refusals.WrongMode => "Not now.",
        var other => $"Not allowed: {other}."
    };

    // ------------------------------------------------------------------------------------------------ clicks

    public void HeroPicked(int hero)
    {
        if (hero == _hero && Preview is not null) return;
        _hero = hero; Preview = null; _dialog = false; Notice = null; _failed = false;
        Changed?.Invoke();
        Reload();
    }

    public void AttributeChanged(int attribute, int value)
    {
        if (!_draft.TryGetValue(_hero, out var d) || attribute is < 0 or > 2 || d[attribute] == value) return;
        d[attribute] = value;
        Notice = null;
        Reload();
    }

    public void CancelClicked()
    {
        _draft.Remove(_hero);
        Preview = null; _dialog = false; Notice = null;
        Changed?.Invoke();
        Reload();
    }

    public void ConfirmClicked()
    {
        if (Preview is not { Valid: true, CanPay: true } p || (p.NewMight, p.NewAgility, p.NewMind) == (p.Might, p.Agility, p.Mind)) return;
        _dialog = true; Notice = null;
        Changed?.Invoke();
    }

    public void DialogBack()
    {
        _dialog = false;
        Changed?.Invoke();
    }

    public void DialogConfirmed()
    {
        if (Preview is not { } p || !_draft.TryGetValue(_hero, out var d)) return;
        int hero = _hero;
        bool free = p.Free;
        _dialog = false;
        Do(q => new RespecCmd(q, hero, d[0], d[1], d[2]), () =>
        {
            if (free) _spent.Add(hero);
            _draft.Remove(hero);
            Preview = null;
            Reload();   // queued behind this command: the numbers as they are now
        });
    }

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

    private static string Money(double v) => Math.Round(v).ToString("N0", CultureInfo.InvariantCulture);
    private static string Signed(string label, int v) => label == "Attack" ? (v >= 0 ? "+" : "−") + Math.Abs(v) : v.ToString(CultureInfo.InvariantCulture);
    private static string ShortName(string name) => CombatPresenter.DisplayName(name).Split(' ').Last();

    private static string ItemName(string item) => item switch
    {
        "armor body" => "the body armor",
        "armor helmet" => "the helmet",
        "armor belt" => "the belt",
        var other => "the " + other,
    };

    private static string Join(IReadOnlyList<string> items) => items.Count switch
    {
        0 => "",
        1 => items[0],
        2 => $"{items[0]} and {items[1]}",
        _ => string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1],
    };

    private static RespecNumberModel Number(RespecChangeDto c) =>
        new(c.Name, Signed(c.Name, c.Was), Signed(c.Name, c.Now), c.Now.CompareTo(c.Was));

    /// <summary>The gear check (bold lead-in, text, tone): the server's list of failing items goes into the template.</summary>
    private static RespecNoteModel GearNote(RespecPreviewDto p)
    {
        if (p.NewProblems.Count > 0)
        {
            string items = Join([.. p.NewProblems.Select(x => ItemName(x.Item))]);
            string cap = items.Length > 0 ? char.ToUpperInvariant(items[0]) + items[1..] : items;
            string why = string.Join(" ", p.NewProblems.Select(x => x.Detail));
            return new RespecNoteModel($"{cap} would stop fitting.", $"It would go to the stash and not count until the attributes fit again. {why}", false);
        }
        return new RespecNoteModel("Gear check:", p.Problems.Count == 0 ? "everything the hero wears still fits." : "nothing more stops fitting.", true);
    }

    public PartyHallModel? BuildModel()
    {
        if (_client.Town is not { } t || Preview is not { } p || !_draft.TryGetValue(_hero, out var d)) return null;
        string name = ShortName(p.Name);
        int sum = d.Sum(), unplaced = p.Pool - sum;
        int[] now = [p.Might, p.Agility, p.Mind];
        bool changed = !d.SequenceEqual(now);

        var attributes = new List<RespecAttributeModel>();
        for (var i = 0; i < 3; i++)
        {
            int diff = d[i] - now[i];
            attributes.Add(new RespecAttributeModel(Attributes[i], p.Roles[i], d[i], p.Floor, d[i] + Math.Max(0, unplaced),
                diff != 0 ? $"was {now[i]}" : null, diff == 0 ? null : (diff > 0 ? "+" : "−") + Math.Abs(diff)));
        }

        string intro = unplaced == 0
            ? $"All {p.Pool} points are placed. Move them as you like: none may go below {p.Floor} at level {p.Level}. Race and class points are part of the pool."
            : unplaced > 0 ? $"{unplaced} point{(unplaced == 1 ? "" : "s")} still to place. Lower another attribute to free more, or place them here."
            : $"{-unplaced} point{(unplaced == -1 ? "" : "s")} too many.";

        double price = p.Price;
        string confirm = p.Free ? $"Respec {name}, free" : $"Respec {name}, {Money(price)} loot";
        string? whyNot = !p.Valid ? p.WhyNot : !changed ? "Nothing has moved." : !p.CanPay ? $"It costs {Money(price)} and the party has {Money(p.Loot)}." : null;

        string cost = !changed ? "—" : p.Free ? "free" : Money(price);
        string costDetail = $"Whole party: {Money(t.RespecPrice * t.Heroes.Count)} loot. Respec costs 1.5 times the creature cost for each hero (level {t.PartyLevel}); a party of four costs 6 times.";
        if (p.Moved > 0 && p.Free) costDetail = $"The {p.Moved} moved point{(p.Moved == 1 ? "" : "s")} are covered by the free undo. " + costDetail;

        RespecNoteModel undo = p.FreeUndo > 0
            ? new("Free undo for the last level-up.", $"The {p.FreeUndo} points of your last level-up can be moved again free until you enter the next room. After that any change costs loot. Class, race, powers and passives never change.", true)
            : _spent.Contains(_hero)
                ? new("Free undo used.", "The points of the last level-up have been moved. Any change now costs loot. Class, race, powers and passives never change.", null)
                : new("No free undo.", "A level-up gives 3 points that can be moved free until you enter the next room. That time has passed, so any change costs loot. Class, race, powers and passives never change.", null);

        RespecDialogModel? dialog = null;
        if (_dialog && p.Valid && changed)
        {
            var attrs = new List<RespecNumberModel>();
            for (var i = 0; i < 3; i++) attrs.Add(new(Attributes[i], now[i].ToString(), d[i].ToString(), d[i].CompareTo(now[i])));
            dialog = new RespecDialogModel($"Respec {name}?", attrs, [.. p.Changes.Where(c => c.Name != "Reflex" && c.Name != "Damage" || c.Now != c.Was).Select(Number)], GearNote(p),
                p.Free ? "Cost, covered by the free undo" : "Cost, 1.5 times the creature cost", p.Free ? "free" : Money(price),
                $"You have {Money(p.Loot)}. After: {Money(p.Loot - price)}.", "Go back", p.Free ? "Confirm respec, free" : $"Confirm respec, {Money(price)} loot");
        }

        var upgrade = p.Level >= 8 ? $"Upgrade picks (level 8 and up) are kept as they are." : null;
        return new PartyHallModel([.. t.Heroes.Select(h => ShortName(h.Name))], _hero, "Respec", "Move attribute points and the upgrade pick. Only in town.",
            $"points to place {Math.Max(0, unplaced)} of {p.Pool}", intro, attributes, [.. p.Changes.Select(Number)], GearNote(p),
            p.NewProblems.Count == 0 && p.Problems.Count > 0 ? "Not worn now: " + string.Join(" ", p.Problems.Select(x => $"{ItemName(x.Item)}: {x.Detail}")) : null,
            $"Respec {name}", cost, costDetail, undo, confirm, whyNot is null, whyNot, upgrade, Notice, dialog);
    }
}
