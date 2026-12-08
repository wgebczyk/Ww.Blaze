using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>The party the player chose, as the entries <c>DungeonFactory.Party</c> reads ("class" or "class:race:side"). The heroes' numbers are derived from it, never saved (architecture 1, principle 6).</summary>
public sealed record PartySpec(string[] Classes, string Distribution = "Balanced");

/// <summary>The level being played: what the configuration is built from.</summary>
public sealed record LevelSpec(int Level, int Rooms = 10, bool FinalBoss = false, bool Prologue = false, bool PrologueWounds = false, bool Replay = false);

/// <summary>
/// What is stored for a player's world (architecture 6.3): choices (the party), progress and resources (the dungeon snapshot: rooms cleared, surges, HP, Wounds, loot), the mode,
/// the world seed and the random stream (inside the snapshot), and the content version. <see cref="Dungeon"/> is null outside a level. <see cref="Campaign"/> (M4.1) is null in a sandbox save; saves written before it read as null.
/// </summary>
public sealed record WorldSave(int SchemaVersion, string ContentVersion, string Mode, PartySpec Party, LevelSpec Level, DungeonCheckpoint? Dungeon, CampaignState? Campaign = null);

/// <summary>The stored log of one fight: the wire events as JSON lines, plus what is needed to find and replay it (the seed, the room, the content version).</summary>
public sealed record CombatLogEntry(string PlayerId, long FightSeed, string RoomId, string Outcome, int Rounds, string ContentVersion, string[] Events, DateTimeOffset Created);

/// <summary>
/// The save format and its migrations (architecture 6.3: "a versioned hook for renamed ids and removed content"). A save is JSON with a schema version; to read an older one,
/// each step turns version <c>n</c> into <c>n + 1</c> on the raw JSON, so a step can rename an id or drop a field before the record is read.
/// The JSON has the shape of <c>SaveData.cs</c>, not of the engine's records; a property it does not know is an error, never silently dropped.
/// </summary>
public sealed class SaveMigrations
{
    public const int CurrentVersion = 2;

    public static readonly SaveMigrations Default = new(CurrentVersion, new Dictionary<int, Action<JsonObject>> { [1] = DropDerived });

    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() }, WriteIndented = false };
    private static readonly JsonSerializerOptions Strict = new(Json) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    /// <summary>Version 1 wrote the engine's records as they were, computed properties included. Version 2 keeps only what is stored.</summary>
    private static void DropDerived(JsonObject save)
    {
        if (save["Campaign"] is not JsonObject campaign) return;
        foreach (var name in new[] { "NextLevel", "Finished", "QuestsOpen", "WoundsCount", "TotalWounds" }) campaign.Remove(name);
        foreach (var loadout in (campaign["Loadouts"] as JsonArray ?? []).OfType<JsonObject>())
        {
            (loadout["Attributes"] as JsonObject)?.Remove("Sum");
            foreach (var piece in (loadout["Armor"] as JsonArray ?? []).OfType<JsonObject>()) piece.Remove("ArmorClass");
            (loadout["Shield"] as JsonObject)?.Remove("ArmorClass");
            if (loadout["Weapon"] is JsonObject weapon)
                foreach (var name in new[] { "Damage", "Accuracy", "AllowsShield", "RuneList" }) weapon.Remove(name);
        }
    }

    private readonly int _current;
    private readonly IReadOnlyDictionary<int, Action<JsonObject>> _steps;

    /// <param name="current">The schema version of the code that reads.</param>
    /// <param name="steps">For each version <c>n</c> below <paramref name="current"/>: the step that makes a version-<c>n</c> save a version-<c>n + 1</c> save.</param>
    public SaveMigrations(int current, IReadOnlyDictionary<int, Action<JsonObject>> steps)
    {
        _current = current;
        _steps = steps;
    }

    public static string Write(WorldSave save) => JsonSerializer.Serialize(WorldData.From(save), Json);

    /// <summary>Reads a stored save, running every step from its version up to the current one. A save from a newer version is refused.</summary>
    public WorldSave Read(string json)
    {
        var node = JsonNode.Parse(json)?.AsObject() ?? throw new JsonException("The save is not an object.");
        int version = node["SchemaVersion"]?.GetValue<int>() ?? throw new JsonException("The save has no schema version.");
        if (version > _current) throw new InvalidOperationException($"The save is version {version}; this server reads up to {_current}.");
        for (int v = version; v < _current; v++)
        {
            if (!_steps.TryGetValue(v, out var step)) throw new InvalidOperationException($"No migration from save version {v}.");
            step(node);
            node["SchemaVersion"] = v + 1;
        }
        return (node.Deserialize<WorldData>(Strict) ?? throw new JsonException("Empty save.")).ToSave();
    }

    public static string WriteLog(CombatLogEntry log) => JsonSerializer.Serialize(log, Json);
    public static CombatLogEntry ReadLog(string json) => JsonSerializer.Deserialize<CombatLogEntry>(json, Json) ?? throw new JsonException("Empty log.");
}
