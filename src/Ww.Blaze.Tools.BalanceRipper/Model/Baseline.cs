namespace Ww.Blaze.Tools.BalanceRipper.Model;

/// <summary>
/// Reference numbers for a "typical" creature of a given level. Single source of truth for generated creatures.
/// Levels 1..30; values from level 23 on are extrapolated design choices.
/// </summary>
public static class Baseline
{
    public const int MinLevel = 1;
    public const int MaxLevel = 30;
    /// <summary>Creatures (bosses above all) may sit above the hero cap: a boss is the party level + an offset, not capped at 30.</summary>
    public const int MaxCreatureLevel = 40;
    public const int DefaultSpeed = 6;

    private static readonly (int Level, int Cost)[] CostMedians =
        [(1, 4), (3, 8), (5, 15), (8, 28), (10, 36), (12, 50), (15, 82), (18, 130), (20, 165), (22, 198)];

    public static void CheckLevel(int level)
    {
        if (level is < MinLevel or > MaxLevel)
            throw new ArgumentOutOfRangeException(nameof(level), level, $"Level must be {MinLevel}..{MaxLevel}.");
    }

    /// <summary>Levels above the party for a level boss: 3 up to level 19, 6 from level 20 (the party has its fifth and sixth attack by then). Calibrated for about 90 % completion (dungeon-runs.md 2).</summary>
    public static int BossLevelOffset(int partyLevel) => partyLevel >= 20 ? 6 : 3;

    /// <summary>Extra boss HP factor of the rule: 1 up to level 24, 1.15 from level 25 (the heroes' sixth attack at 26 and the level-29 passive).</summary>
    public static double BossHpStep(int partyLevel) => partyLevel >= 25 ? 1.15 : 1.0;

    /// <summary>HP factor of a dungeon's final boss on top of the level-boss rule: 1.8 up to level 19, 1.3 from level 20 (where the boss is already +6 levels). Calibrated for about 55-60 % completion.</summary>
    public static double FinalBossHpFactor(int partyLevel) => partyLevel >= 20 ? 1.3 : 1.8;

    public static void CheckCreatureLevel(int level)
    {
        if (level is < MinLevel or > MaxCreatureLevel)
            throw new ArgumentOutOfRangeException(nameof(level), level, $"Creature level must be {MinLevel}..{MaxCreatureLevel}.");
    }

    public static int Save(int level) => 12 + level;

    public static int ArmorClass(int level) => 13 + level;

    public static int HitPoints(int level) => level switch
    {
        <= 1 => 15,
        <= 16 => 15 + 5 * level,
        _ => 15 * level - 145
    };

    /// <summary>Experiment (tool switch <c>--hpmode</c>): how the frail (-10) and sturdy (+10) adjustment is applied. flat = rules.md 3.1 (a flat 10);
    /// pct = a share of the baseline HP (<see cref="HpPercent"/>); floor = flat 10 for sturdy and for frail at most down to <see cref="HpFloor"/> HP;
    /// hybrid = flat up to level 10, a percentage from level 11 (continuous at level 10).</summary>
    public static string HpMode { get; set; } = "pct";
    public static double HpPercent { get; set; } = 0.15;
    public static int HpFloor { get; set; } = 10;

    /// <summary>Baseline HP of a hero with the class adjustment (-10 frail, 0 standard, +10 sturdy) applied by <see cref="HpMode"/>.</summary>
    public static int AdjustedHp(int level, int adjustment)
    {
        int b = HitPoints(level);
        if (adjustment == 0) return b;
        int sign = Math.Sign(adjustment);
        double delta = HpMode switch
        {
            "pct" => sign * HpPercent * b,
            "hybrid" => level <= 10 ? adjustment : sign * (10.0 / HitPoints(10)) * b,
            "floor" => sign > 0 ? adjustment : -Math.Min(10, Math.Max(0, b - HpFloor)),
            _ => adjustment
        };
        return Math.Max(1, (int)Math.Round(b + delta, MidpointRounding.AwayFromZero));
    }

    /// <summary>Median cost, linearly interpolated between the table levels.</summary>
    public static int Cost(int level)
    {
        for (int i = 1; i < CostMedians.Length; i++)
        {
            var (l0, c0) = CostMedians[i - 1];
            var (l1, c1) = CostMedians[i];
            if (level <= l1) return (int)Math.Round(c0 + (c1 - c0) * (level - l0) / (double)(l1 - l0));
        }
        return (int)Math.Round(0.54 * level * level - 3.2 * level + 15, MidpointRounding.AwayFromZero); // extrapolated above level 22
    }

    /// <summary>Attack modifier: level + 5 versus AC, level + 4 versus a save (Close and Area: level + 3).</summary>
    public static int AttackBonus(int level, AttackKind kind, Defense defense) => defense switch
    {
        Defense.ArmorClass => level + 5,
        _ when kind is AttackKind.Close or AttackKind.Area => level + 3,
        _ => level + 4
    };

    /// <summary>Hit damage of a basic at-will melee attack: 10 / 15 / 20 / 25 / 30 steps.</summary>
    public static int BasicDamage(int level) => level switch
    {
        <= 5 => 10,
        <= 10 => 15,
        <= 14 => 20,
        <= 19 => 25,
        <= 24 => 30,
        _ => 35
    };

    /// <summary>Hit damage adjustment for the attack shape (versus melee).</summary>
    public static int KindDamageAdjustment(AttackKind kind) => kind switch
    {
        AttackKind.Ranged => -2,
        AttackKind.Close => -3,
        AttackKind.Area => -3,
        _ => 0
    };

    /// <summary>Hit damage adjustment for limited use.</summary>
    public static int UsageDamageAdjustment(AttackUsage usage) => usage == AttackUsage.Encounter ? 2 : 0;

    /// <summary>Typical ongoing damage: 5 up to level 9, 10 from level 10, 20 from level 16.</summary>
    public static int OngoingDamage(int level) => level switch { <= 9 => 5, <= 15 => 10, _ => 20 };

    /// <summary>Hit damage given up for adding ongoing damage: about 3.5 plus a quarter of the ongoing value.</summary>
    public static int OngoingHitCost(int ongoing) => (int)Math.Round(3.5 + ongoing / 4.0, MidpointRounding.AwayFromZero);

    /// <summary>Attack bonus gained for adding ongoing damage.</summary>
    public static int OngoingBonusAdjustment(AttackUsage usage) => usage == AttackUsage.Encounter ? 2 : 1;

    // ------------------------------------------------------------------ heroes

    /// <summary>Total attribute points at a level (over a base of 0 each): 6 + 3 per level.</summary>
    public static int AttributePool(int level) => 6 + 3 * level;

    /// <summary>Minimum value of each attribute: 2 + half the level, rounded down.</summary>
    public static int AttributeFloor(int level) => 2 + level / 2;

    /// <summary>Soft cap of the primary attribute: level + 5.</summary>
    public static int AttributeSoftCap(int level) => level + 5;

    /// <summary>Armor tier typical for a level: 1 for levels 1-3, 2 for 4-6 and so on, up to 10.</summary>
    public static int ArmorTierForLevel(int level) => Math.Min(10, (level + 2) / 3);

    /// <summary>Armor value of a family at a tier (1..10): heavy 3k, light 3k - 3, cloth 3k - 6, never below 0.</summary>
    public static int ArmorValue(ArmorFamily family, int tier) =>
        Math.Max(0, 3 * tier - family switch { ArmorFamily.Heavy => 0, ArmorFamily.Light => 3, _ => 6 });

    /// <summary>Shield bonus to armor class.</summary>
    public const int ShieldValue = 2;

    /// <summary>Both attributes of the armor family pair must be at least this for a tier: 3k - 1.</summary>
    public static int ArmorRequirement(int tier) => 3 * tier - 1 + GearRequirementShift;

    /// <summary>Rule (rules.md 5.4): a hero cannot use an armor or weapon tier above the one typical for his level. Tool switch <c>--nogate</c> turns it off.</summary>
    public static bool LevelGateGear { get; set; } = true;

    /// <summary>Experiment knob (tool only, <c>--reqshift</c>): added to every armor and weapon attribute requirement. Rules value: 0.</summary>
    public static int GearRequirementShift { get; set; }

    /// <summary>Weapon damage tier 1..6 (levels 1-5, 6-10, 11-14, 15-19, 20-24, 25-30): 10, 15, 20, 25, 30, 35.</summary>
    public static int WeaponDamage(int tier) => 5 + 5 * tier;

    /// <summary>Experiment (tool switch <c>--wprofile</c>): per class weapon type profile (damage change, accuracy change, shield allowed). Rules value: none (every weapon of a tier is the same).</summary>
    public static Dictionary<string, (int Damage, int Accuracy, bool Shield)> WeaponProfiles { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Weapon accuracy by damage tier: +1, +1, +2, +2, +3, +3.</summary>
    public static int WeaponAccuracy(int tier) => (tier + 1) / 2;

    /// <summary>Weapon damage tier typical for a level (also the tier of a class-provided implement).</summary>
    public static int WeaponTierForLevel(int level) => level switch { <= 5 => 1, <= 10 => 2, <= 14 => 3, <= 19 => 4, <= 24 => 5, _ => 6 };

    /// <summary>Typical first level of a weapon damage tier.</summary>
    public static int WeaponTierFirstLevel(int tier) => tier switch { 1 => 1, 2 => 6, 3 => 11, 4 => 15, 5 => 20, _ => 25 };

    /// <summary>Attack attribute needed for a weapon tier: typical first level + 3.</summary>
    public static int WeaponPrimaryRequirement(int tier) => WeaponTierFirstLevel(tier) + 3 + GearRequirementShift;

    /// <summary>The other required attribute for a weapon tier: typical first level + 1.</summary>
    public static int WeaponSecondaryRequirement(int tier) => WeaponTierFirstLevel(tier) + 1 + GearRequirementShift;

    /// <summary>Balanced reference build: primary L + 3, secondaries L + 2 and L + 1 (sum = pool).</summary>
    public static (int Primary, int Second, int Third) BalancedAttributes(int level) => (level + 3, level + 2, level + 1);
}

public enum ArmorFamily { Heavy, Light, Cloth }
