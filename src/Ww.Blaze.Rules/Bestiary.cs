using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>
/// Identifies a monster type for bestiary and kill-count tracking.
/// Currently matches on (Race, Class, Level); expand fields here as monster taxonomy grows.
/// </summary>
public readonly record struct EnemyTypeKey(string Race, string Class, int Level)
{
    public static EnemyTypeKey From(CreatureDefinition def) =>
        new(def.RaceId ?? "", def.ClassId ?? def.Id, def.Level);

    /// <summary>Stable string key for persistence (e.g. "undercroft|brute|1").</summary>
    public string ToStorageKey() => $"{Race}|{Class}|{Level}";
}

/// <summary>
/// Bestiary progression rules derived from monster kills: check bonuses and known-enemy status.
/// </summary>
public static class Bestiary
{
    public const int KillsPerCheckBonus = 2;
    public const int KnownThreshold = 10;

    /// <summary>Perception check bonus from slaying monsters of the same type (+1 per 2 kills).</summary>
    public static int CheckBonus(int kills) => Math.Max(0, kills) / KillsPerCheckBonus;

    /// <summary>True once enough monsters of this type have been slain that its movement range is always visible.</summary>
    public static bool IsKnown(int kills) => kills >= KnownThreshold;

    public static int KillsOf(IReadOnlyDictionary<string, int>? kills, CreatureDefinition def) =>
        kills is not null && kills.TryGetValue(EnemyTypeKey.From(def).ToStorageKey(), out var count) ? count : 0;

    public static void AddKill(IDictionary<string, int> kills, CreatureDefinition def)
    {
        var key = EnemyTypeKey.From(def).ToStorageKey();
        kills[key] = kills.TryGetValue(key, out var count) ? count + 1 : 1;
    }
}
