using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Ww.Blaze.Content;
using Attr = Ww.Blaze.Content.Attribute;

namespace Ww.Blaze.Rules;

public enum ArmorSlot { Body, Helmet, Belt }

/// <summary>One of the three armor pieces (rules.md 5.4): a family and a tier. The family value is shared out evenly, so a piece gives k (heavy), k - 1 (light) or k - 2 (cloth), never below 0. Each piece holds one defense rune.</summary>
public sealed record ArmorPiece(ArmorSlot Slot, ArmorFamily Family, int Tier)
{
    public int ArmorClass => Math.Max(0, Tier - Family switch { ArmorFamily.Heavy => 0, ArmorFamily.Light => 1, _ => 2 });
}

/// <summary>The shield: a flat +2 (5.4), with the requirement of its tier.</summary>
public sealed record Shield(int Tier)
{
    public int ArmorClass => Baseline.ShieldValue;
}

public enum WeaponType { OneHanded, TwoHanded, Finesse, Spear, Bow, Implement }

/// <summary>
/// A weapon: a type and a damage tier D1 to D6 (rules.md 5.4, powers-and-runes.md 2.2). The type is a style: a small plus and minus on the tier (two-handed +4 damage, -1 accuracy, no shield; finesse -2 damage, +1 accuracy)
/// and the list of shape runes its one socket takes.
/// </summary>
public sealed record Weapon(WeaponType Type, int Tier)
{
    public int Damage => Baseline.WeaponDamage(Tier) + Type switch { WeaponType.TwoHanded => 4, WeaponType.Finesse => -2, _ => 0 };
    public int Accuracy => Baseline.WeaponAccuracy(Tier) + Type switch { WeaponType.TwoHanded => -1, WeaponType.Finesse => 1, _ => 0 };
    public bool AllowsShield => Type != WeaponType.TwoHanded;

    public IReadOnlyList<string> RuneList => Type switch
    {
        WeaponType.TwoHanded => ["ongoing", "push"],
        WeaponType.Finesse => ["multi-attack", "slowed", "shift"],
        WeaponType.Spear => ["slowed", "pull", "push"],
        WeaponType.Bow => ["ongoing", "multi-attack", "slowed"],
        WeaponType.Implement => ["ongoing", "slowed"],
        _ => ["slowed", "push"],
    };
}

/// <summary>An item or setting that does not fit the hero: <paramref name="Item"/> names it ("armor body", "shield", "weapon", "attributes", "upgrade"), <paramref name="Code"/> says why, <paramref name="Detail"/> gives the numbers.</summary>
public sealed record GearProblem(string Item, string Code, string Detail);

/// <summary>What a hero's build needs to know about his class (powers, attack attributes) and the rules in force. Built once per hero.</summary>
public sealed class HeroContext
{
    /// <summary>The levels that give a power upgrade, one extra socket each (rules.md 5.5, level-progression.md).</summary>
    public static readonly IReadOnlyList<int> UpgradeLevels = [8, 12, 18, 23];

    public const int MaxSockets = 6;

    public required HeroArchetype Archetype { get; init; }
    public required int Level { get; init; }
    public required RulesConfig Config { get; init; }
    public required IReadOnlyList<PowerInfo> Powers { get; init; }

    public static HeroContext For(HeroArchetype archetype, int level, RulesConfig? config = null)
    {
        config ??= new RulesConfig();
        var built = GenericHero.AtLevel(level, config).As(archetype).DefaultPowers().Build();
        var powers = new List<PowerInfo>();
        foreach (var slot in archetype.DefaultPowers.Where(s => s.Level <= level && s.Id is not null))
        {
            var attack = built.Definition.Attacks.First(a => a.PowerId == slot.Id);
            powers.Add(new PowerInfo(slot.Id!, attack.Name, attack.Kind, attack.Usage, slot.Level, attack.Results.Any(r => r.Kind == ResultKind.OngoingDamage)));
        }
        return new HeroContext { Archetype = archetype, Level = level, Config = config, Powers = powers };
    }

    public static HeroContext For(string classId, int level, RulesConfig? config = null) =>
        For(HeroClasses.All.Concat([HeroArchetype.Fighter, HeroArchetype.Mage, HeroArchetype.Rogue]).FirstOrDefault(a => a.Id == classId)
            ?? throw new ArgumentException($"Unknown class '{classId}'.", nameof(classId)), level, config);

    public PowerInfo? Power(string id) => Powers.FirstOrDefault(p => p.Id == id);

    /// <summary>How many upgrade picks the hero has earned at his level.</summary>
    public int UpgradesEarned => UpgradeLevels.Count(l => l <= Level);
}

/// <summary>A class power as the build sees it: its kind and usage, and the level it was gained at (its tier is the weapon-tier band of that level: sockets = tier, powers-and-runes.md 2).</summary>
public sealed record PowerInfo(string Id, string Name, AttackKind Kind, AttackUsage Usage, int GainedLevel, bool HasOngoing = false)
{
    public int Tier => Baseline.WeaponTierForLevel(GainedLevel);
}

/// <summary>
/// What a hero wears and carries: attributes, armor pieces, shield, weapon, the runes in their sockets and the upgrade picks (rules.md 5.4 and 5.5, powers-and-runes.md 2).
/// Immutable; <see cref="Sockets"/> and <see cref="GearRules"/> make the next one. Derived numbers are never stored (<see cref="HeroSheet"/>).
/// </summary>
public sealed record Loadout(string ClassId, int Level, HeroAttributes Attributes, ImmutableList<ArmorPiece> Armor, Shield? Shield, Weapon? Weapon,
    ImmutableDictionary<ArmorSlot, Rune> ArmorRunes, Rune? WeaponRune, ImmutableDictionary<string, ImmutableList<Rune>> PowerRunes, ImmutableList<string> Upgrades)
{
    public static Loadout Start(string classId, int level, HeroAttributes attributes) =>
        new(classId, level, attributes, [], null, null, ImmutableDictionary<ArmorSlot, Rune>.Empty, null, ImmutableDictionary<string, ImmutableList<Rune>>.Empty, []);

    public ArmorPiece? Piece(ArmorSlot slot) => Armor.FirstOrDefault(p => p.Slot == slot);

    public IEnumerable<Rune> PowerRunesOf(string powerId) => PowerRunes.TryGetValue(powerId, out var l) ? l : [];

    /// <summary>Every rune that is socketed anywhere.</summary>
    [JsonIgnore]
    public IEnumerable<Rune> AllRunes => ArmorRunes.Values.Concat(WeaponRune is { } w ? [w] : []).Concat(PowerRunes.Values.SelectMany(l => l));
}

/// <summary>Wearing and carrying: what the hero's attributes and level allow (rules.md 5.4), and the list of what does not fit.</summary>
public static class GearRules
{
    /// <summary>The armor tier a hero may wear at a level (the level gate).</summary>
    public static int ArmorTierCap(HeroContext ctx) => ctx.Config.LevelGateGear ? Baseline.ArmorTierForLevel(ctx.Level) : 10;

    public static int WeaponTierCap(HeroContext ctx) => ctx.Config.LevelGateGear ? Baseline.WeaponTierForLevel(ctx.Level) : 6;

    /// <summary>Why an armor piece does not fit, or null when it does. Both attributes of the family's pair must reach 3k - 1, and the tier may not pass the level's.</summary>
    public static GearProblem? WhyNotArmor(ArmorPiece p, Loadout l, HeroContext ctx)
    {
        string item = "armor " + p.Slot.ToString().ToLowerInvariant();
        if (p.Tier < 1 || p.Tier > 10) return new(item, "BadTier", $"Tier {p.Tier}.");
        if (p.Tier > ArmorTierCap(ctx)) return new(item, "TierAboveLevel", $"Tier {p.Tier}, the level allows {ArmorTierCap(ctx)}.");
        return PairProblem(item, HeroArchetype.ArmorPair(p.Family), Baseline.ArmorRequirement(ctx.Config, p.Tier), l);
    }

    /// <summary>The shield uses the requirement of its tier for the pair of attributes of the class's own armor family (5.4 leaves the pair open; the class's family is the natural reading).</summary>
    public static GearProblem? WhyNotShield(Shield s, Loadout l, HeroContext ctx)
    {
        if (s.Tier < 1 || s.Tier > 10) return new("shield", "BadTier", $"Tier {s.Tier}.");
        if (s.Tier > ArmorTierCap(ctx)) return new("shield", "TierAboveLevel", $"Tier {s.Tier}, the level allows {ArmorTierCap(ctx)}.");
        if (l.Weapon is { AllowsShield: false }) return new("shield", "TwoHandedWeapon", "A two-handed weapon leaves no hand for a shield.");
        return PairProblem("shield", HeroArchetype.ArmorPair(ctx.Archetype.Armor), Baseline.ArmorRequirement(ctx.Config, s.Tier), l);
    }

    /// <summary>A class-provided implement follows the level and needs nothing; any other weapon needs its attack attribute at (first level + 3) and one more at (first level + 1), and may not pass the level's tier.</summary>
    public static GearProblem? WhyNotWeapon(Weapon w, Loadout l, HeroContext ctx)
    {
        if (w.Tier < 1 || w.Tier > 6) return new("weapon", "BadTier", $"Tier {w.Tier}.");
        bool implement = w.Type == WeaponType.Implement;
        if (implement != ctx.Archetype.ImplementWeapon)
            return new("weapon", "WrongKind", ctx.Archetype.ImplementWeapon ? "This class uses an implement." : "Only the implement classes use an implement.");
        if (implement) return w.Tier == Baseline.WeaponTierForLevel(ctx.Level) ? null : new("weapon", "ImplementTier", $"An implement is always tier {Baseline.WeaponTierForLevel(ctx.Level)} at this level.");
        if (w.Tier > WeaponTierCap(ctx)) return new("weapon", "TierAboveLevel", $"Tier {w.Tier}, the level allows {WeaponTierCap(ctx)}.");

        var main = ctx.Archetype.AttackAttribute[ctx.Archetype.BasicKind];
        int need1 = Baseline.WeaponPrimaryRequirement(ctx.Config, w.Tier), need2 = Baseline.WeaponSecondaryRequirement(ctx.Config, w.Tier);
        if (l.Attributes.Get(main) < need1) return new("weapon", "AttributeTooLow", $"{main} {l.Attributes.Get(main)}, needs {need1}.");
        int other = Enum.GetValues<Attr>().Where(a => a != main).Max(l.Attributes.Get);
        if (other < need2) return new("weapon", "AttributeTooLow", $"Another attribute is {other}, needs {need2}.");
        return null;
    }

    private static GearProblem? PairProblem(string item, (Attr, Attr) pair, int need, Loadout l)
    {
        foreach (var a in new[] { pair.Item1, pair.Item2 })
            if (l.Attributes.Get(a) < need) return new(item, "AttributeTooLow", $"{a} {l.Attributes.Get(a)}, needs {need}.");
        return null;
    }

    /// <summary>Everything that does not fit: the attributes (the pool and the floor), duplicate armor slots, and every item above its requirement or level. Items on this list are not worn (they stay in the stash).</summary>
    public static IReadOnlyList<GearProblem> Check(Loadout l, HeroContext ctx)
    {
        var problems = new List<GearProblem>();
        int pool = Baseline.AttributePool(ctx.Level), floor = Baseline.AttributeFloor(ctx.Level);
        if (l.Attributes.Sum != pool) problems.Add(new("attributes", "PoolMismatch", $"The attributes add up to {l.Attributes.Sum}, the pool at level {ctx.Level} is {pool}."));
        foreach (var a in Enum.GetValues<Attr>())
            if (l.Attributes.Get(a) < floor) problems.Add(new("attributes", "BelowFloor", $"{a} {l.Attributes.Get(a)}, the floor is {floor}."));
        foreach (var dup in l.Armor.GroupBy(p => p.Slot).Where(g => g.Count() > 1))
            problems.Add(new("armor " + dup.Key.ToString().ToLowerInvariant(), "DuplicateSlot", "Two pieces in one slot."));
        foreach (var p in l.Armor) if (WhyNotArmor(p, l, ctx) is { } why) problems.Add(why);
        if (l.Shield is { } s && WhyNotShield(s, l, ctx) is { } sw) problems.Add(sw);
        if (l.Weapon is { } w && WhyNotWeapon(w, l, ctx) is { } ww) problems.Add(ww);
        if (l.Upgrades.Count > ctx.UpgradesEarned) problems.Add(new("upgrade", "TooMany", $"{l.Upgrades.Count} upgrade picks, {ctx.UpgradesEarned} earned at level {ctx.Level}."));
        foreach (var id in l.Upgrades.Where(u => ctx.Power(u) is null)) problems.Add(new("upgrade", "UnknownPower", id));
        foreach (var g in l.Upgrades.GroupBy(u => u))
            if (ctx.Power(g.Key) is { } pw && pw.Tier + g.Count() > HeroContext.MaxSockets) problems.Add(new("upgrade", "TooManySockets", $"{pw.Name} would hold more than {HeroContext.MaxSockets}."));
        return problems;
    }

    /// <summary>The armor pieces, shield and weapon the hero can use now: what <see cref="Check"/> does not list.</summary>
    public static (IReadOnlyList<ArmorPiece> Armor, Shield? Shield, Weapon? Weapon) Worn(Loadout l, HeroContext ctx)
    {
        var armor = l.Armor.GroupBy(p => p.Slot).Select(g => g.First()).Where(p => WhyNotArmor(p, l, ctx) is null).ToList();
        var shield = l.Shield is { } s && WhyNotShield(s, l, ctx) is null ? s : null;
        var weapon = l.Weapon is { } w && WhyNotWeapon(w, l, ctx) is null ? w : null;
        return (armor, shield, weapon);
    }
}
