using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ww.Blaze.Content;

public enum Defense { ArmorClass, Fortitude, Reflex, Will }
public enum AttackKind { Melee, Ranged, Close, Area }
public enum CloseShape { Blast, Burst }
public enum AttackUsage { AtWill, Encounter }
public enum ResultKind { Damage, OngoingDamage, Status }

public sealed record Defenses(int ArmorClass, int Fortitude, int Reflex, int Will)
{
    public int Get(Defense d) => d switch
    {
        Defense.ArmorClass => ArmorClass,
        Defense.Fortitude => Fortitude,
        Defense.Reflex => Reflex,
        Defense.Will => Will,
        _ => throw new ArgumentOutOfRangeException(nameof(d))
    };
}

public sealed record Movement(int Speed, bool CanFly = false);
public sealed record Traits(int Reach = 1);
public sealed record AttackHit(int AttackModifier, Defense Defense);
public sealed record AttackResult(ResultKind Kind, int Value, string? DamageKind = null, string? EndOn = null);

public sealed record AttackDefinition(
    string Id,
    string Name,
    AttackKind Kind,
    AttackUsage Usage,
    AttackHit AttackHit,
    IReadOnlyList<AttackResult> Results,
    bool IsBasic = false,
    int? Range = null,
    CloseShape? CloseAttackKind = null,
    int? AreaRadius = null,
    int Hits = 1,
    IReadOnlyList<AllyEffect>? AllyEffects = null,
    int ShiftBefore = 0,
    int ShiftAfter = 0,
    bool CounterBasic = false,
    ForcedMove? Forced = null,
    bool MinorAction = false,
    string? PowerId = null);

/// <summary>Forced movement of a target that is hit (powers-and-runes.md 3.1 movement runes): push it away from the attacker, pull it toward the attacker,
/// slide it anywhere. The bot picks the square (see Encounter.ForceMove). Distance in squares.</summary>
public enum ForcedKind { Push, Pull, Slide }
public sealed record ForcedMove(ForcedKind Kind, int Distance);

public sealed record CreatureDefinition(
    string Id,
    string Name,
    int Level,
    int Cost,
    int HitPoints,
    Defenses Defenses,
    Movement Movement,
    IReadOnlyList<AttackDefinition> Attacks,
    Traits? Traits = null,
    AuraOption? Aura = null,
    IReadOnlyList<string>? Passives = null,
    int Actions = 1,
    bool SaveAtStart = false,
    bool ImmuneDominated = false,
    bool ImmuneStunned = false,
    int Resist = 0,
    string? ClassId = null,
    string? RaceId = null)
{
    public int Reach => Traits?.Reach ?? 1;
}

public static class CreatureLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() }
    };

    public static List<CreatureDefinition> LoadDirectory(string dir)
    {
        var list = new List<CreatureDefinition>();
        foreach (var file in Directory.EnumerateFiles(dir, "*.json").Order())
        {
            var def = JsonSerializer.Deserialize<CreatureDefinition>(File.ReadAllText(file), Options)
                      ?? throw new InvalidDataException($"Empty creature file: {file}");
            Validate(def, file);
            list.Add(def);
        }
        if (list.Count == 0) throw new InvalidDataException($"No creature json files in {dir}");
        return list.OrderBy(c => c.Cost).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
    }

    private static void Validate(CreatureDefinition c, string file)
    {
        foreach (var a in c.Attacks)
        {
            if (a.Kind != AttackKind.Melee && a.Range is null)
                throw new InvalidDataException($"{file}: attack '{a.Id}' needs a range");
            if (a.Kind == AttackKind.Close && a.CloseAttackKind is null)
                throw new InvalidDataException($"{file}: close attack '{a.Id}' needs closeAttackKind");
            if (a.Kind == AttackKind.Area && a.AreaRadius is null)
                throw new InvalidDataException($"{file}: area attack '{a.Id}' needs areaRadius");
        }
    }
}
