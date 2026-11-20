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
