using System.Text.Json.Serialization;
using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>The categories of powers-and-runes.md 4, plus the three of the defense runes (2.1). At most one rune per category on a power; on the armor set, one per defense category.</summary>
public enum RuneCategory { Damage, Status, Movement, Healing, Multi, Usage, Guard, Ward, Resist }

/// <summary>A kind of rune. <paramref name="Weight"/> is its essence weight (5.2). The flags are the placement rules of section 4.</summary>
public sealed record RuneDef(string Id, string Name, RuneCategory Category, int Weight, bool EncounterOnly = false, bool NotOnArea = false, bool NeedsMovement = false)
{
    /// <summary>Defense runes go on armor pieces; every other rune is a shape rune and goes on powers and weapons.</summary>
    public bool IsDefense => Category is RuneCategory.Guard or RuneCategory.Ward or RuneCategory.Resist;
}

/// <summary>A forged rune: its kind and its frozen tier (1 to 3, powers-and-runes.md 3.2). <paramref name="Serial"/> tells two runes of one kind and tier apart.</summary>
public sealed record Rune(int Serial, string Def, int Tier)
{
    [JsonIgnore]
    public RuneDef Definition => Runes.Get(Def);
}

/// <summary>What a rune does to the power it sits in: hit damage given up, attack bonus change, and whether it pins the hit damage to the floor.</summary>
public sealed record RuneEffect(double HitCost, double BonusAdjust, bool FloorsHit);

/// <summary>The rune catalog, prices and effects (powers-and-runes.md 3 and 5; defense runes 2.1). Pure data and formulas; nothing here knows a hero.</summary>
public static class Runes
{
    public const int HitFloor = 5;

    /// <summary>Essence of one ordinary creature at the typical level of tier I, II, III (5.2: levels 5, 12, 20).</summary>
    public static readonly IReadOnlyList<int> EssenceUnit = [4, 12, 41];

    private static readonly RuneDef[] All =
    [
        new("ongoing", "Ongoing", RuneCategory.Damage, 3),
        new("immobilized", "Immobilized", RuneCategory.Status, 1),
        new("slowed", "Slowed", RuneCategory.Status, 1),
        new("dazed", "Dazed", RuneCategory.Status, 2),
        new("weakened", "Weakened", RuneCategory.Status, 2),
        new("stunned", "Stunned", RuneCategory.Status, 3, EncounterOnly: true),
        new("blinded", "Blinded", RuneCategory.Status, 3),
        new("push", "Push", RuneCategory.Movement, 1),
        new("pull", "Pull", RuneCategory.Movement, 2, NeedsMovement: true),
        new("shift", "Shift", RuneCategory.Movement, 2, NeedsMovement: true),
        new("slide", "Slide", RuneCategory.Movement, 2, NeedsMovement: true),
        new("heal", "Heal", RuneCategory.Healing, 2, EncounterOnly: true),
        new("multi-attack", "Multi-attack", RuneCategory.Multi, 3, NotOnArea: true),
        new("minor-action", "Minor action", RuneCategory.Usage, 4, EncounterOnly: true),
        new("guard", "Guard", RuneCategory.Guard, 1),
        new("ward", "Ward", RuneCategory.Ward, 1),
        new("resist", "Resist", RuneCategory.Resist, 3),
    ];

    private static readonly IReadOnlyDictionary<string, RuneDef> ById = All.ToDictionary(r => r.Id);

    public static IReadOnlyList<RuneDef> Catalog => All;

    public static RuneDef Get(string id) => ById.TryGetValue(id, out var d) ? d : throw new ArgumentException($"Unknown rune '{id}'.", nameof(id));
    public static bool Exists(string id) => ById.ContainsKey(id);

    /// <summary>A new rune of a kind and tier; the serial is the caller's (the stash counts them).</summary>
    public static Rune Make(int serial, string def, int tier)
    {
        Get(def);
        if (tier is < 1 or > 3) throw new ArgumentOutOfRangeException(nameof(tier), tier, "Tiers are I to III.");
        return new Rune(serial, def, tier);
    }

    // ------------------------------------------------------------------ essence (5)

    /// <summary>Forge price in essence: weight times the essence of an ordinary creature at the tier's typical level (5.2: tier I x 4, II x 12, III x 41).</summary>
    public static int ForgePrice(string def, int tier) => Get(def).Weight * EssenceUnit[tier - 1];

    public static int ForgePrice(Rune r) => ForgePrice(r.Def, r.Tier);

    /// <summary>Breaking a rune returns half of its forge price, rounded down (5.3, tunable).</summary>
    public static int BreakRefund(Rune r) => ForgePrice(r) / 2;

    /// <summary>Essence of a defeated creature: its cost divided by 4, elites double, bosses times 5 (5.1, tunable). A boss is not also an elite.</summary>
    public static double EssenceFor(double creatureCost, bool elite = false, bool boss = false) => creatureCost / 4 * (boss ? 5 : elite ? 2 : 1);

    /// <summary>A short description of what the rune does, for the sheet and the forge (the prices are shown separately).</summary>
    public static string Describe(Rune r) => r.Def switch
    {
        "ongoing" => $"Ongoing {Amount(r)}, save ends.",
        "immobilized" => StatusText("Immobilized", r),
        "slowed" => StatusText("Slowed", r),
        "dazed" => StatusText("Dazed", r),
        "weakened" => "Weakened, save ends.",
        "stunned" => "Stunned until the end of the target's next turn, no save.",
        "blinded" => "Blinded, save ends.",
        "push" => $"Pushes the target {PushDistance(r)} square{(PushDistance(r) == 1 ? "" : "s")}.",
        "pull" => "Pulls the target toward you.",
        "shift" => "Shift 2 squares before or after the attack.",
        "slide" => "Slides the target anywhere.",
        "heal" => $"Heals {Amount(r)}.",
        "multi-attack" => "Two attacks.",
        "minor-action" => "Used as a minor action.",
        "guard" => "+1 Armor Class.",
        "ward" => "+1 to Fortitude, Reflex and Will.",
        "resist" => $"Damage reduction {ResistValue(r)} against every hit.",
        _ => "",
    };

    // ------------------------------------------------------------------ tiered statuses (roadmap step 8)

    /// <summary>Penalty on the saving throw against a tier III Immobilized, Slowed or Dazed (tunable).</summary>
    public const int HardSavePenalty = 2;

    private static bool IsTieredStatus(Rune r) => r.Def is "immobilized" or "slowed" or "dazed";

    /// <summary>Tier I of Immobilized, Slowed and Dazed lasts until the end of the target's next turn, no save.</summary>
    public static bool IsBrief(Rune r) => IsTieredStatus(r) && r.Tier == 1;

    /// <summary>Tier III of Immobilized, Slowed and Dazed: the target saves at this penalty (0 for every other rune and tier).</summary>
    public static int SavePenalty(Rune r) => IsTieredStatus(r) && r.Tier == 3 ? HardSavePenalty : 0;

    private static string StatusText(string name, Rune r) => r.Tier switch
    {
        1 => $"{name} until the end of the target's next turn, no save.",
        2 => $"{name}, save ends.",
        _ => $"{name}, save ends at −{HardSavePenalty} to the save.",
    };

    // ------------------------------------------------------------------ magnitudes

    /// <summary>Ongoing and Heal amounts by tier: 5, 10, 20 (3.2).</summary>
    public static int Amount(Rune r) => r.Tier switch { 1 => 5, 2 => 10, _ => 20 };

    /// <summary>Push distance 1 to 3 by tier (3.1, tunable).</summary>
    public static int PushDistance(Rune r) => r.Tier;

    /// <summary>Damage reduction of a Resist rune: 1, 3, 5 (2.1).</summary>
    public static int ResistValue(Rune r) => r.Tier switch { 1 => 1, 2 => 3, _ => 5 };

    // ------------------------------------------------------------------ effect on a power (3.1)

    /// <summary>
    /// The hit-damage cost and attack bonus change of a shape rune on a power of the given usage, with a weapon of tier <paramref name="weaponTier"/> (1 to 6).
    /// Stunned and Minor action have no fixed cost: they pin the hit to the floor of 5 (<see cref="RuneEffect.FloorsHit"/>).
    /// </summary>
    public static RuneEffect Effect(Rune r, AttackUsage usage, int weaponTier)
    {
        bool enc = usage == AttackUsage.Encounter;
        return r.Def switch
        {
            "ongoing" => new(r.Tier switch { 1 => 5, 2 => 7, _ => enc ? 25 : 15 }, enc ? 2 : 1, false),
            "immobilized" => r.Tier switch { 1 => new(1, 0, false), 2 => new(3, -0.5, false), _ => new(6, -1, false) },
            "slowed" => r.Tier switch { 3 => new(3, 0, false), _ => new(1, 0, false) },
            "dazed" => r.Tier switch { 1 => new(1, 0, false), 2 => new(3, 0, false), _ => new(6, -1, false) },
            "weakened" => new(2, -2, false),
            "stunned" => new(0, -2, true),
            "blinded" => new(3, 0, false),
            "push" => new(0, 0, false),
            "pull" => new(1, 0, false),
            "shift" => new(2.5, 0, false),
            "slide" => new(0, -4, false),
            "heal" => new(r.Tier switch { 1 => 2, 2 => 8, _ => 20 }, 1, false),
            "multi-attack" => new(MultiCost(weaponTier), -1, false),
            "minor-action" => new(0, 0, true),
            _ => new(0, 0, false),     // defense runes do nothing to a power
        };
    }

    /// <summary>Multi-attack hit cost by weapon tier: -(W - 2) / 2 rounded down, W the weapon damage: 4, 6, 9, 11, 14, 16.</summary>
    public static int MultiCost(int weaponTier) => (Baseline.WeaponDamage(Math.Clamp(weaponTier, 1, 6)) - 2) / 2;

    /// <summary>The hit damage of a power with these runes: the plain hit minus the sum of their costs, not below 5; a floor rune makes it 5. Fractions round half to even (Shift: 2.5 pays 2).</summary>
    public static int HitDamage(int plainHit, IEnumerable<RuneEffect> effects)
    {
        var list = effects.ToList();
        if (list.Any(e => e.FloorsHit)) return Math.Min(plainHit, HitFloor);
        return Math.Max(HitFloor, plainHit - (int)Math.Round(list.Sum(e => e.HitCost), MidpointRounding.ToEven));
    }

    /// <summary>The attack bonus change of these runes, rounded half to even (Immobilized's -0.5 rounds to 0).</summary>
    public static int BonusAdjust(IEnumerable<RuneEffect> effects) => (int)Math.Round(effects.Sum(e => e.BonusAdjust), MidpointRounding.ToEven);
}
