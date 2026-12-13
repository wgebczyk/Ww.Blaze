using Microsoft.Extensions.Logging;
using Ww.Blaze.Content;
using Ww.Blaze.Protocol;
using Ww.Blaze.Rules;

namespace Ww.Blaze.Server;

/// <summary>
/// Saving and resuming a dungeon run (plan M3.3): the party and the level are rebuilt from the saved choices, the run from its last checkpoint. The session writes a checkpoint
/// whenever <see cref="DungeonState.Checkpoint"/> has a new version, and a combat log when a fight ends.
/// </summary>
public static class DungeonSaves
{
    public const string DungeonMode = "dungeon";
    public const string WorldMode = "world";
    /// <summary>A world with nothing to go back to (a sandbox level that was left).</summary>
    public const string MenuMode = "menu";

    /// <summary>The party and configuration that the specs stand for (derived every time; the numbers change when the balance does).</summary>
    public static (CreatureDefinition[] Party, DungeonConfig Config) Build(PartySpec party, LevelSpec level, IReadOnlyList<Loadout>? loadouts = null)
    {
        var rules = new RulesConfig();
        var distribution = Enum.Parse<Distribution>(party.Distribution, ignoreCase: true);
        // a campaign's heroes are built at their own levels and fight with what they wear and carry; without loadouts, generic heroes of the dungeon's level
        bool own = loadouts is not null && loadouts.Count == party.Classes.Length;
        var heroes = party.Classes.Select((entry, i) => DungeonFactory.Party(rules, own ? loadouts![i].Level : level.Level, [entry], distribution)[0].Definition).ToArray();
        if (own)
            for (int i = 0; i < heroes.Length; i++)
            {
                var entry = HeroEntry.Parse(party.Classes[i]);
                heroes[i] = LoadoutHero.Build(loadouts![i], heroes[i], entry.Race is { } race ? Race.Parse(race) : null, entry.Aura, rules);
            }
        if (level.Prologue) return (heroes, Prologue.Config(new DungeonConfig(level.Level) { Rules = rules }, Prologue.Of(level.Level)) with { WoundsEnabled = level.PrologueWounds });   // the authored levels 1 to 5 (M5.4); Wounds count once the temple is open
        return (heroes, new DungeonConfig(level.Level, level.Rooms, FinalBoss: level.FinalBoss, PayFactor: level.Replay ? Progression.RepeatBonus : 1) { Rules = rules });
    }

    public static DungeonState Start(PartySpec party, LevelSpec level, long seed, int[]? startWounds = null, IReadOnlyList<Loadout>? loadouts = null, int[]? heroLevels = null, IReadOnlyDictionary<string, int>? bestiaryKills = null)
    {
        var (heroes, cfg) = Build(party, level, loadouts);
        return DungeonState.Start(heroes, cfg, seed, startWounds, heroLevels, bestiaryKills);
    }

    /// <summary>The save for the run's last checkpoint.</summary>
    public static WorldSave Capture(DungeonState state, PartySpec party, LevelSpec level, CampaignState? campaign = null) =>
        new(SaveMigrations.CurrentVersion, CatalogBuilder.Build().Version, DungeonMode, party, level, state.Checkpoint, campaign);

    /// <summary>The save for a campaign standing on the world map (or in the town): no level in progress.</summary>
    public static WorldSave CaptureWorld(PartySpec party, CampaignState campaign) =>
        new(SaveMigrations.CurrentVersion, CatalogBuilder.Build().Version, WorldMode, party, new LevelSpec(Math.Min(campaign.NextLevel, CampaignState.LastLevel)), null, campaign);   // the town and its screens are saved as "world" with the campaign's own mode

    /// <summary>Writes the run's last checkpoint if it is newer than the stored one.</summary>
    public static bool Checkpoint(ISaveStore store, string playerId, DungeonState state, PartySpec party, LevelSpec level)
    {
        var saved = store.LoadWorld(playerId)?.Dungeon;
        if (saved is not null && saved.Seed == state.Seed && saved.Version >= state.Checkpoint.Version) return false;
        store.SaveWorld(playerId, Capture(state, party, level));
        return true;
    }

    /// <summary>The run a player left (a crash, a restart, a closed window), at its last checkpoint; null when there is none.</summary>
    /// <remarks>The level map is generated again from the seed. If the saved rooms are not in it (the generator or the content changed), the level starts over.</remarks>
    /// <param name="prepare">The state's switches, set before a fight saved in the middle is rebuilt (see <see cref="DungeonState.Restore"/>).</param>
    public static (DungeonState State, PartySpec Party, LevelSpec Level)? Resume(ISaveStore store, string playerId, ILogger? log = null, Action<DungeonState>? prepare = null) =>
        Resume(store.LoadWorld(playerId), playerId, log, prepare);

    /// <summary>The run in a save already read from the store; null when it holds none.</summary>
    public static (DungeonState State, PartySpec Party, LevelSpec Level)? Resume(WorldSave? save, string playerId, ILogger? log = null, Action<DungeonState>? prepare = null)
    {
        if (save is not { Mode: DungeonMode, Dungeon: { } snapshot }) return null;
        var (heroes, cfg) = Build(save.Party, save.Level, save.Campaign?.Loadouts);
        var levels = save.Campaign?.HeroLevels();
        if (save.ContentVersion != CatalogBuilder.Build().Version)
        {
            log?.LogWarning("Player {Player}: the level was saved with content {Saved}, this is {Current}", playerId, save.ContentVersion, CatalogBuilder.Build().Version);
            if (snapshot.Fight is { State: not null } fight) snapshot = snapshot with { Fight = fight with { State = null } };   // the fight's creatures may differ now: it starts again from its seed
        }
        var bestiaryKills = save.Campaign?.BestiaryKills;
        if (DungeonState.Fits(heroes.Length, cfg, snapshot)) return (DungeonState.Restore(heroes, cfg, snapshot, levels, prepare, bestiaryKills), save.Party, save.Level);
        log?.LogWarning("Player {Player}: the saved rooms are not on the level's map any more; the level starts over", playerId);
        return (DungeonState.Start(heroes, cfg, snapshot.Seed, snapshot.StartWounds ?? snapshot.Wounds, levels, bestiaryKills), save.Party, save.Level);
    }

    /// <summary>The combat log of the fight that ended last: its events in wire form (the explain data included), the seed and the room, so the fight can be replayed or inspected.
    /// The state must have been started with <see cref="DungeonState.RecordFightEvents"/>.</summary>
    public static CombatLogEntry? LogOf(string playerId, DungeonState state)
    {
        if (state.LastFight is not { } done) return null;
        var events = done.Fight.Events.Select((e, i) => ProtocolJson.Write(Wire.Event(e, i + 1))).ToArray();
        return new CombatLogEntry(playerId, done.Seed, done.RoomId, done.Fight.FightOutcome?.ToString() ?? "Unfinished", done.Fight.Round,
            CatalogBuilder.Build().Version, events, DateTimeOffset.UtcNow);
    }
}
