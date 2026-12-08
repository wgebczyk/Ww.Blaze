using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The hero sheet overlay's logic (plan M4.5): asks the server for the sheet of one hero (<see cref="HeroSheetQuery"/>), turns it into the model the control draws, and turns clicks into rune commands. It holds
/// no rules: what fits, what it costs and what the numbers are all come from the reply; the buttons are disabled outside the town because the server says so (<see cref="HeroSheetDto.CanChangeRunes"/>).
/// </summary>
public sealed class HeroSheetPresenter : IHeroSheetActions
{
    private static readonly string[] Tints = ["#e2b857", "#6fb0d6", "#7fc9a0", "#d98fc7", "#c9a27f", "#9a8fe0"];

    private readonly GameClient _client;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _running;
    private string? _target;
    private int? _moving;
    private int[]? _spend;   // points being placed, on top of the sheet's attributes

    public HeroSheetPresenter(GameClient client) => _client = client;

    /// <summary>The overlay changed (a new model, or it opened or closed).</summary>
    public event Action? Changed;

    public bool IsOpen { get; private set; }
    public int Hero { get; private set; }
    public string? Notice { get; private set; }
    public HeroSheetDto? Sheet { get; private set; }

    public int HeroCount => _client.World?.Heroes.Count ?? _client.Town?.Heroes.Count ?? 0;

    public async Task WhenIdleAsync()
    {
        while (Volatile.Read(ref _running) > 0) await Task.Delay(2);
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

    private async Task Load()
    {
        var reply = await _client.RequestAsync(q => new HeroSheetQuery(q, Hero, _target));
        if (reply is HeroSheetReply r) { Sheet = r.Sheet; _target = r.Sheet.Target; }
        else if (reply is Refused f) { Notice = $"No sheet: {f.Reason}."; IsOpen = false; }
    }

    /// <summary>Opens the sheet of a hero (the party's first, or the one asked for). Only in a campaign.</summary>
    public void Open(int hero = 0) => _ = Run(async () =>
    {
        Hero = hero; _moving = null; _spend = null; Notice = null; _target = null;
        IsOpen = true;
        await Load();
    });

    public void HeroPicked(int hero) => Open(hero);

    /// <summary>Opens the forge (set by the game view): the sheet closes first.</summary>
    public Action? OpenForge { get; set; }

    public void OpenForgeClicked()
    {
        CloseClicked();
        OpenForge?.Invoke();
    }

    public void CloseClicked()
    {
        IsOpen = false; _moving = null; _spend = null;
        Changed?.Invoke();
    }

    public void SpendClicked()
    {
        if (Sheet?.Progress is not { CanSpend: true, Unspent: > 0 } || _running > 0) return;
        _spend = [0, 0, 0];
        Notice = null;
        Changed?.Invoke();
    }

    public void SpendStepClicked(int attribute, int step)
    {
        if (_spend is null || Sheet?.Progress is not { } p || attribute is < 0 or > 2 || _running > 0) return;
        if (step > 0 ? _spend.Sum() >= p.Unspent : _spend[attribute] == 0) return;
        _spend[attribute] += Math.Sign(step);
        Changed?.Invoke();
    }

    public void SpendConfirmClicked()
    {
        if (_spend is not { } add || Sheet is not { } s || add.Sum() == 0 || _running > 0) return;
        _spend = null;
        Command(q => new RespecCmd(q, Hero, s.Might + add[0], s.Agility + add[1], s.Mind + add[2]));
    }

    public void SpendCancelClicked()
    {
        _spend = null;
        Changed?.Invoke();
    }

    public void TargetClicked(string socketId)
    {
        if (_running > 0) return;
        if (_moving is { } serial)
        {
            _moving = null;
            Command(q => new MoveRuneCmd(q, Hero, serial, socketId), socketId);
            return;
        }
        _target = socketId;
        Notice = null;
        _ = Run(Load);
    }

    public void SocketClicked(int serial) { if (_target is { } t) Command(q => new SocketRuneCmd(q, Hero, serial, t)); }

    public void MoveClicked(int serial)
    {
        _moving = serial;
        Notice = null;
        Changed?.Invoke();
    }

    public void ToStashClicked(int serial) => Command(q => new UnsocketRuneCmd(q, Hero, serial));
    public void BreakClicked(int serial) => Command(q => new BreakRuneCmd(q, serial));

    private void Command(Func<long, ClientMessage> make, string? newTarget = null)
    {
        if (_running > 0) return;
        Notice = null;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(make);
            if (!result.Ok) Notice = Refusal(result.Refusal);
            else if (newTarget is not null) _target = newTarget;
            await Load();
        });
    }

    private static string Refusal(string? r) => r switch
    {
        Refusals.WrongMode => "Runes are changed in town only.",
        Refusals.NotInStash => "That rune is not in the stash.",
        Refusals.NeedsDefenseRune => "Armor takes only defense runes.",
        Refusals.NeedsShapeRune => "Defense runes fit only armor.",
        Refusals.NotOnWeaponList => "This weapon type does not take that rune.",
        "EncounterOnly" => "This rune fits only encounter powers.",
        "NotOnArea" => "Not on an area power.",
        Refusals.NeedsMovementKind => "The power must allow movement.",
        Refusals.CategoryTaken => "Only one rune of each category.",
        Refusals.NoFreeSocket => "No free socket there.",
        Refusals.ItemNotWorn => "The item does not fit the hero yet.",
        var other => $"Not allowed: {other}."
    };

    // ------------------------------------------------------------------------------------------------ the model

    private static string Title(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..].Replace('-', ' ');
    private static string Roman(int t) => t switch { 1 => "I", 2 => "II", _ => "III" };
    private static string Signed(int v) => v >= 0 ? $"+{v}" : $"−{-v}";
    private static string Plural(int n, string w) => $"{n} {w}{(n == 1 ? "" : "s")}";

    private static SheetRuneModel Rune(RuneDto r) => new(r.Serial, $"{r.Name} {Roman(r.Tier)}", $"{r.Text} Forge price {r.Price}, breaks for {r.Refund}.", r.Category);

    private static string Describe(SheetNumberDto n)
    {
        var parts = n.Parts.Where(p => p.Source != "Base" && p.Value != 0).ToList();
        var armor = parts.Where(p => p.Source.EndsWith(" armor", StringComparison.Ordinal)).Sum(p => p.Value);
        var rest = parts.Where(p => !p.Source.EndsWith(" armor", StringComparison.Ordinal)).Select(p => $"{p.Source.ToLowerInvariant()} {p.Value}").ToList();
        if (armor != 0) rest.Insert(0, $"armor {armor}");
        return rest.Count == 0 ? n.Name : $"{n.Name} · {string.Join(", ", rest)}";
    }

    public HeroSheetModel Build()
    {
        if (Sheet is not { } s) return MockHeroSheet.Model;
        string cls = Title(s.ClassId);
        string shortName = CombatPresenter.DisplayName(s.Name).Split(' ').Last();
        string family = s.Armor.Count > 0 ? Title(s.Armor[0].Family) : "No";
        int armorTier = s.Armor.Count > 0 ? s.Armor.Max(a => a.Tier) : 0;

        var numbers = new List<SheetNumberModel>
        {
            new(Describe(s.Fortitude), s.Fortitude.Total.ToString()), new(Describe(s.Reflex), s.Reflex.Total.ToString()), new(Describe(s.Will), s.Will.Total.ToString()),
            new(Describe(s.ArmorClass), s.ArmorClass.Total.ToString()), new(Describe(s.Attack), Signed(s.Attack.Total)), new("Basic damage" + (s.BasicDamage.Parts.Count > 1 ? " · with weapon rune" : ""), s.BasicDamage.Total.ToString()),
        };
        if (s.Resist.Total > 0) numbers.Add(new("Damage reduction · Resist rune", s.Resist.Total.ToString()));

        var items = new List<SheetItemModel>();
        foreach (var a in s.Armor)
            items.Add(new(Title(a.Slot), $"{Title(a.Family)} tier {a.Tier}, +{a.ArmorClass}", "armor:" + a.Slot, a.Rune is { } r ? Rune(r) : null, false, a.Worn ? null : a.Problem, _target == "armor:" + a.Slot));
        items.Add(s.Shield is { } sh ? new("Shield", $"Tier {sh.Tier}, +{sh.ArmorClass} Armor Class", null, null, false, sh.Worn ? null : sh.Problem, false)
                                      : new("Shield", "none, +2 Armor Class with a one-hand weapon", null, null, true, null, false));
        if (s.Weapon is { } w)
            items.Add(new("Weapon", $"{Title(w.Type)}, tier D{w.Tier}: {w.Damage} damage, {Signed(w.Accuracy)} accuracy", "weapon", w.Rune is { } wr ? Rune(wr) : null, false, w.Worn ? null : w.Problem, _target == "weapon"));
        string weaponRunes = s.Weapon is null ? "" : $" The weapon socket takes {string.Join(" or ", s.Weapon.RuneList.Select(Title))}.";
        string equipText = $"Armor holds defense runes: one Guard, one Ward and one Resist at most across the three pieces.{weaponRunes} Armor +{s.Armor.Where(a => a.Worn).Sum(a => a.ArmorClass)} in all; needs {s.ArmorPair} {s.ArmorRequirement}.";

        var stash = s.Stash.Select(r => new SheetStashModel(Rune(r.Rune), r.Fits, r.WhyNot)).ToList();
        string? hint = _moving is { } mv ? "Pick the socket to move the rune to." : null;

        string targetPower = _target?.StartsWith("power:", StringComparison.Ordinal) == true ? _target[6..] : "";
        var powers = s.Powers.Select(p => new SheetPowerRowModel(p.Id, p.Name, $"{Title(p.Usage)}, {p.Kind}" + (p.Effect.Length > 0 ? ". " + char.ToUpperInvariant(p.Effect[0]) + p.Effect[1..] + "." : ""), p.Sockets, p.Runes.Count, p.Id == targetPower)).ToList();

        SheetPowerDetailModel? detail = null;
        if (s.Powers.FirstOrDefault(p => p.Id == targetPower) is { } d)
        {
            var sockets = d.Runes.Select(r => new SheetSocketModel(Rune(r))).Concat(Enumerable.Range(0, Math.Max(0, d.Sockets - d.Runes.Count)).Select(_ => new SheetSocketModel(null))).ToList();
            string gained = (d.Effect.Length > 0 ? $"Does: {d.Effect}. " : "") + $"{Title(d.Kind)}. Gained at level {d.GainedLevel}: tier {d.Tier}, so {Plural(d.Tier, "socket")}" + (d.Upgrades > 0 ? $", and {d.Upgrades} more from upgrades." : ".");
            string runes = d.Runes.Count == 0 ? "no runes" : string.Join(", ", d.Runes.Select(r => r.Name.ToLowerInvariant()));
            detail = new(d.Id, d.Name, Title(d.Usage), gained, $"{d.PlainHit} damage", $"{Signed(d.PlainBonus)} to hit", $"{d.Hit} damage, {runes}", $"{Signed(d.Bonus)} to hit", sockets,
                "Runes change shape, not strength. Each pays for its effect in damage or accuracy. One rune per category.");
        }
        string upgrades = $"Upgrades: {s.UpgradesUsed} of {s.UpgradesEarned} picked" + (s.NextUpgradeLevel is { } n ? $"; next at level {n}." : ".");
        string passives = s.Passives.Count == 0 ? "" : "Passives: " + string.Join(", ", s.Passives.Select(Title)) + ". ";

        return new HeroSheetModel(shortName[..1], Tints[s.Hero % Tints.Length], shortName, $"{(s.Race is null ? "" : Title(s.Race) + " ")}{cls}, level {s.Level}", "",
            s.MaxHp == 0 ? 1 : (double)s.Hp / s.MaxHp, $"{s.Hp} of {s.MaxHp} HP", s.Wounds == 0 ? "no Wounds" : Plural(s.Wounds, "Wound"),
            s.Race is null ? "No race" : Title(s.Race), $"Speed {s.Speed}", s.Aura, s.AuraAlly, "The aura's effect and its socket come with the race rules.", null,
            $"{s.Might + s.Agility + s.Mind} of {s.Pool} points", [new("Might", s.Might.ToString()), new("Agility", s.Agility.ToString()), new("Mind", s.Mind.ToString())],
            $"The {cls} pair is {s.ArmorPair}. {family} armor needs both at {s.ArmorRequirement}.", numbers,
            $"{family.ToLowerInvariant()}, tier {armorTier}", items, equipText, Plural(s.Stash.Count, "rune"), stash, $"Runes are changed in town only. Essence {Math.Round(s.Essence)}. Breaking a rune returns 50% of its essence.", hint,
            "diamonds are sockets", powers, passives + upgrades, detail, s.CanChangeRunes, Notice, XpBlock(s));
    }

    private SheetXpModel? XpBlock(HeroSheetDto s)
    {
        if (s.Progress is not { } p) return null;
        bool top = p.ToNext == 0, waiting = p.ReadyLevel > p.Level;
        int xp = top ? 0 : Math.Min(p.Xp + p.Gain, p.ToNext);
        string note = top ? "no further XP" : waiting ? "level-up waiting" : p.Gain > 0 ? $"+{p.Gain} this level" : p.Level == 1 && p.Xp == 0 ? "kills fill the bar" : $"{p.ToNext - xp} to level {p.Level + 1}";
        var rate = p.Rate switch { "strong" => XpRateKind.Strong, "weak" => XpRateKind.Weak, _ => XpRateKind.Full };
        int levels = p.ReadyLevel - p.Level;
        string? ready = !waiting ? null : $"{(levels == 1 ? $"Level {p.ReadyLevel} is" : $"Levels {p.Level + 1} to {p.ReadyLevel} are")} waiting. Applied on the level result screen, with {3 * levels} points to spend.";

        int left = p.Unspent - (_spend?.Sum() ?? 0);
        string? unspent = p.Unspent == 0 ? null : left == 0 ? "All points placed" : $"{Plural(left, "attribute point")} to spend";
        IReadOnlyList<XpSpendRowModel>? rows = null;
        if (_spend is { } add)
        {
            int[] have = [s.Might, s.Agility, s.Mind];
            rows = [.. new[] { "Might", "Agility", "Mind" }.Select((label, i) => new XpSpendRowModel(label, have[i] + add[i], add[i], add[i] > 0, left > 0))];
        }
        return new SheetXpModel(new XpBarModel(p.Level, xp, p.ToNext, note, p.Gain), rate, p.Percent, ready, unspent, p.CanSpend ? null : "Points are placed between dungeon levels.", rows);
    }
}
