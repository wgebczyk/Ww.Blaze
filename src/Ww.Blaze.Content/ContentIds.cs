namespace Ww.Blaze.Content;

/// <summary>
/// Stable content ids (plan step M2.0/M2.1, display names in docs/blaze/names.md). An id is lower-case, never changes and is never shown.
/// Classes and races use their existing lower-case <c>Name</c> as id (<see cref="HeroArchetype.Id"/>, <see cref="Race.Id"/>), class powers have
/// <c>class.power-name</c> (<see cref="PowerSlot.Id"/>, <see cref="AttackDefinition.PowerId"/>), passives have <see cref="PassiveIds"/>.
/// </summary>
public static class ContentIds
{
    /// <summary>The eight monster templates of <c>DungeonFactory.Monster</c>, by template number.</summary>
    public static readonly IReadOnlyList<string> MonsterRoles =
        ["brute", "archer", "spitter", "caster", "fort-spitter", "will-caster", "fort-caster", "reflex-caster"];

    /// <summary>The prologue uses the first four roles only (the "all" mix).</summary>
    public const int PrologueRoleCount = 4;

    public sealed record DungeonId(string Id, int FirstLevel, int LastLevel);

    /// <summary>The prologue and the five dungeons (dungeon-runs.md 11.1); each dungeon's last level has the final boss, except the prologue (the town).</summary>
    public static readonly IReadOnlyList<DungeonId> Dungeons =
    [
        new("undercroft", 1, 5), new("mossgrave", 6, 10), new("foundry", 11, 14),
        new("glasswood", 15, 19), new("veilspire", 20, 24), new("emberheart", 25, 30),
    ];

    public const string Town = "town";

    private static readonly HashSet<string> SmallWords = ["of", "and", "the"];

    /// <summary>Names the docs write with an apostrophe (an id has none).</summary>
    private static readonly IReadOnlyDictionary<string, string> Apostrophes = new Dictionary<string, string>
    {
        ["duelists-poise"] = "Duelist's Poise", ["commanders-calm"] = "Commander's Calm", ["leaders-presence"] = "Leader's Presence",
    };

    /// <summary>The display name of a content id: the part after the dot, in title case with the small words low ("Banner of Victory", "Duck and Weave"). The id is never shown.</summary>
    public static string DisplayName(string id)
    {
        var tail = id[(id.IndexOf('.') + 1)..];
        if (Apostrophes.TryGetValue(tail, out var named)) return named;
        var words = tail.Split('-', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', words.Select((w, i) => i > 0 && SmallWords.Contains(w) ? w : char.ToUpperInvariant(w[0]) + w[1..]));
    }

    /// <summary>The display name of a class power from its id: <c>wizard.binding-mist</c> is "Binding Mist".</summary>
    public static string PowerName(string powerId) => DisplayName(powerId);

    /// <summary>The one short word the Confirm button shows for a power ("Cast", "Smite", "Bless"): what the player does with it. A first proposal for each class power; the rest fall back to the kind of attack.</summary>
    private static readonly IReadOnlyDictionary<string, string> PowerVerbs = new Dictionary<string, string>
    {
        ["duelist.marking-strike"] = "Mark", ["duelist.pommel-bash"] = "Bash", ["duelist.shield-bash"] = "Bash", ["duelist.pinning-thrust"] = "Pin", ["duelist.crippling-blow"] = "Cripple", ["duelist.iron-counter"] = "Counter",
        ["berserker.reckless-swing"] = "Swing", ["berserker.whirlwind"] = "Whirl", ["berserker.bloodthirst"] = "Strike", ["berserker.hammering-blow"] = "Hammer", ["berserker.annihilating-blow"] = "Smash", ["berserker.bloody-cleave"] = "Cleave",
        ["marshal.directing-strike"] = "Direct", ["marshal.battle-cry"] = "Rally", ["marshal.coordinated-strike"] = "Lead", ["marshal.focus-fire"] = "Focus", ["marshal.banner-of-victory"] = "Inspire", ["marshal.decisive-command"] = "Order",
        ["assassin.hamstring-cut"] = "Cut", ["assassin.bleeding-strike"] = "Stab", ["assassin.vanishing-strike"] = "Vanish", ["assassin.twin-fangs"] = "Stab", ["assassin.silent-kill"] = "Kill", ["assassin.lethal-garrote"] = "Garrote",
        ["scout.snaring-shot"] = "Snare", ["scout.scatter-shot"] = "Scatter", ["scout.skirmish-shot"] = "Shot", ["scout.blinding-shot"] = "Blind", ["scout.storm-of-arrows"] = "Volley", ["scout.crippling-volley"] = "Volley",
        ["bard.inspiring-strike"] = "Inspire", ["bard.dissonant-chord"] = "Strum", ["bard.mocking-verse"] = "Mock", ["bard.crescendo"] = "Play", ["bard.dominating-aria"] = "Sing", ["bard.finale"] = "Sing",
        ["wizard.thunderclap"] = "Blast", ["wizard.binding-mist"] = "Bind", ["wizard.gravity-well"] = "Pull", ["wizard.withering-wave"] = "Wither", ["wizard.reality-warp"] = "Warp", ["wizard.singularity"] = "Cast",
        ["sorcerer.searing-bolt"] = "Sear", ["sorcerer.smoldering-bolt"] = "Burn", ["sorcerer.frost-lance"] = "Freeze", ["sorcerer.immolate"] = "Burn", ["sorcerer.twin-bolts"] = "Blast", ["sorcerer.disintegrate"] = "Blast",
        ["cleric.radiant-rebuke"] = "Rebuke", ["cleric.healing-smite"] = "Smite", ["cleric.radiant-burst"] = "Burst", ["cleric.shielding-prayer"] = "Bless", ["cleric.mass-renewal"] = "Heal", ["cleric.sanctuary"] = "Ward",
    };

    /// <summary>The Confirm word of a power: its own verb when it has one, else by kind (basic attack "Attack", Melee "Strike", Ranged "Shoot", Close "Blast", Area "Cast").</summary>
    public static string PowerVerb(string? powerId, string kind) =>
        powerId is null ? "Attack"
        : PowerVerbs.TryGetValue(powerId, out var verb) ? verb
        : kind switch { "Melee" => "Strike", "Ranged" => "Shoot", "Close" => "Blast", "Area" => "Cast", _ => "Use" };

    /// <summary>The display name of a class passive from its id: <c>duelists-poise</c> is "Duelist's Poise".</summary>
    public static string PassiveName(string passiveId) => DisplayName(passiveId);

    /// <summary>The name of a class's basic attack (docs/blaze/classes/*.md section 2); null for the generic archetypes.</summary>
    public static string? BasicAttackName(string classId) => classId switch
    {
        "duelist" => "Sword Strike", "berserker" => "Heavy Swing", "marshal" => "Spear Thrust",
        "assassin" => "Dagger Strike", "scout" => "Bow Shot", "bard" => "Rapier Strike",
        "wizard" => "Force Dart", "sorcerer" => "Arcane Bolt", "cleric" => "Mace Strike",
        _ => null,
    };

    public static DungeonId DungeonOfLevel(int level) =>
        Dungeons.FirstOrDefault(d => level >= d.FirstLevel && level <= d.LastLevel)
        ?? throw new ArgumentOutOfRangeException(nameof(level), level, "Levels are 1 to 30.");

    /// <summary>Id of a monster: <c>dungeon.role</c>, for example <c>mossgrave.brute</c>. The level comes from the room, not the id.</summary>
    public static string MonsterId(int level, int template)
    {
        var d = DungeonOfLevel(level);
        int roles = d.Id == "undercroft" ? PrologueRoleCount : MonsterRoles.Count;
        if (template < 0 || template >= roles) throw new ArgumentOutOfRangeException(nameof(template), template, $"{d.Id} has {roles} monster roles.");
        return $"{d.Id}.{MonsterRoles[template]}";
    }

    /// <summary>Id of the boss of a level: <c>dungeon.boss-l06</c>, or <c>dungeon.final</c> when <paramref name="final"/> (the last level of a dungeon after the prologue).</summary>
    public static string BossId(int level, bool final = false)
    {
        var d = DungeonOfLevel(level);
        if (final)
        {
            if (d.Id == "undercroft" || level != d.LastLevel) throw new ArgumentException($"Level {level} has no final boss.", nameof(final));
            return $"{d.Id}.final";
        }
        return $"{d.Id}.boss-l{level:00}";
    }

    public static bool HasFinalBoss(int level) => DungeonOfLevel(level) is { Id: not "undercroft" } d && level == d.LastLevel;
}
