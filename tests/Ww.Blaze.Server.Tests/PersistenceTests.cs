using System.Text.Json.Nodes;
using Ww.Blaze.Protocol;
using Ww.Blaze.Rules;
using Ww.Blaze.Server;
using Xunit;

namespace Ww.Blaze.Server.Tests;

public sealed class TempFile : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"blaze-test-{Guid.NewGuid():N}.db");

    public void Dispose()
    {
        foreach (var f in new[] { Path, Path + "-wal", Path + "-shm" })
            try { File.Delete(f); } catch (IOException) { }
    }
}

public class PersistenceTests
{
    private static readonly PartySpec Party = new(["fighter", "mage", "rogue", "fighter"]);
    private static readonly LevelSpec Level = new(8);
    private static readonly DungeonPolicy Policy = new("clear 7", 7);

    [Fact]
    public void Tokens_and_players_survive_a_restart_and_are_stored_as_hashes()
    {
        using var file = new TempFile();
        string token, player;
        {
            var store = new SqliteSaveStore(file.Path);
            token = store.Register();
            player = store.PlayerOf(token)!;
            Assert.NotNull(player);
            Assert.Null(store.PlayerOf("nobody"));
            Assert.Null(store.PlayerOf(""));
        }
        var again = new SqliteSaveStore(file.Path);
        Assert.Equal(player, again.PlayerOf(token));
        Assert.NotEqual(player, again.PlayerOf(again.Register()));
        Assert.DoesNotContain(token, File.ReadAllText(file.Path, System.Text.Encoding.Latin1));
    }

    [Fact]
    public void World_save_round_trips_and_a_new_checkpoint_replaces_the_old()
    {
        using var file = new TempFile();
        var store = new SqliteSaveStore(file.Path);
        var player = store.PlayerOf(store.Register())!;
        Assert.Null(store.LoadWorld(player));

        var state = DungeonSaves.Start(Party, Level, 5);
        var first = DungeonSaves.Capture(state, Party, Level);
        store.SaveWorld(player, first);
        var loaded = store.LoadWorld(player)!;
        Assert.Equal(DungeonSaves.DungeonMode, loaded.Mode);
        Assert.Equal(Party.Classes, loaded.Party.Classes);
        Assert.Equal(Level, loaded.Level);
        Assert.Equal(first.ContentVersion, loaded.ContentVersion);
        Assert.Equal(first.Dungeon!.Rng, loaded.Dungeon!.Rng);
        Assert.Equal(first.Dungeon.Hp, loaded.Dungeon.Hp);
        Assert.Equal(first.Dungeon.Seed, loaded.Dungeon.Seed);

        state.Apply(new LeaveLevel());
        store.SaveWorld(player, DungeonSaves.Capture(state, Party, Level));
        var after = store.LoadWorld(player)!.Dungeon!;
        Assert.True(after.Over);
        Assert.Equal(EndState.Left, after.Figures.End);
        Assert.True(after.Version > first.Dungeon.Version);
    }

    [Fact]
    public void Checkpoint_writes_only_newer_versions()
    {
        var store = new MemorySaveStore();
        var player = store.PlayerOf(store.Register())!;
        var state = DungeonSaves.Start(Party, Level, 6);
        Assert.True(DungeonSaves.Checkpoint(store, player, state, Party, Level));
        Assert.False(DungeonSaves.Checkpoint(store, player, state, Party, Level));
        state.Apply(new LeaveLevel());
        Assert.True(DungeonSaves.Checkpoint(store, player, state, Party, Level));
    }

    [Fact]
    public void A_save_from_an_older_schema_is_migrated_on_load_and_a_newer_one_is_refused()
    {
        using var file = new TempFile();
        var state = DungeonSaves.Start(Party, Level, 7);
        var save = DungeonSaves.Capture(state, Party, Level);

        // version 0 saves called the field "Distribution" "Spread"; the step renames it
        var steps = new Dictionary<int, Action<JsonObject>>
        {
            [0] = node => { var party = node["Party"]!.AsObject(); party["Distribution"] = party["Spread"]!.DeepClone(); party.Remove("Spread"); }
        };
        var migrations = new SaveMigrations(1, steps);
        var old = JsonNode.Parse(SaveMigrations.Write(save))!.AsObject();
        old["SchemaVersion"] = 0;
        var oldParty = old["Party"]!.AsObject();
        oldParty["Spread"] = oldParty["Distribution"]!.DeepClone();
        oldParty.Remove("Distribution");

        var read = migrations.Read(old.ToJsonString());
        Assert.Equal(1, read.SchemaVersion);
        Assert.Equal("Balanced", read.Party.Distribution);

        Assert.Throws<InvalidOperationException>(() => new SaveMigrations(1, new Dictionary<int, Action<JsonObject>>()).Read(old.ToJsonString())); // no step from 0
        var newer = JsonNode.Parse(SaveMigrations.Write(save))!.AsObject();
        newer["SchemaVersion"] = 2;
        Assert.Throws<InvalidOperationException>(() => migrations.Read(newer.ToJsonString()));
    }

    [Fact]
    public void Combat_logs_are_stored_with_their_seed_room_and_events()
    {
        using var file = new TempFile();
        var store = new SqliteSaveStore(file.Path);
        var player = store.PlayerOf(store.Register())!;
        var state = DungeonSaves.Start(Party, Level, 11);
        state.RecordFightEvents = true;
        int logged = 0;
        DungeonBot.Play(state, Policy, s =>
        {
            if (s.LastFight is not null && s.LastFight.Seed != lastSeed)
            {
                lastSeed = s.LastFight.Seed;
                store.AddCombatLog(player, DungeonSaves.LogOf(player, s)!);
                logged++;
            }
        });
        Assert.True(logged >= 6, $"{logged} fights");

        var logs = store.CombatLogs(player);
        Assert.Equal(logged, logs.Count);
        Assert.All(logs, l =>
        {
            Assert.NotEmpty(l.Events);
            Assert.Contains(l.Outcome, new[] { "HeroesWin", "EnemiesWin", "Draw" });
            Assert.True(l.Rounds >= 1);
            Assert.False(string.IsNullOrEmpty(l.RoomId));
            Assert.Equal(DungeonSaves.Capture(state, Party, Level).ContentVersion, l.ContentVersion);
            Assert.IsAssignableFrom<ServerMessage>(ProtocolJson.ReadServer(l.Events[0]));   // wire events, readable by the client's reader
        });
        Assert.Equal(logs.Count, logs.Select(l => l.FightSeed).Distinct().Count());
    }

    private long lastSeed = long.MinValue;

    private sealed class Crash : Exception;

    /// <summary>Plays a level with checkpoints written to the store, and "kills the server" (an exception, everything in memory dropped) when asked to.</summary>
    private static void PlayWithCheckpoints(ISaveStore store, string player, DungeonState state, Func<DungeonState, bool> crashNow)
    {
        DungeonBot.Play(state, Policy, s =>
        {
            DungeonSaves.Checkpoint(store, player, s, Party, Level);
            if (crashNow(s)) throw new Crash();
        });
    }

    [Theory]
    [InlineData(21, 2)]
    [InlineData(22, 4)]
    [InlineData(23, 5)]
    public void Killing_the_server_in_the_middle_of_a_level_resumes_at_the_last_checkpoint_and_finishes_the_same_level(long seed, int clearedAtCrash)
    {
        // the level played without any interruption
        var plain = DungeonSaves.Start(Party, Level, seed);
        DungeonBot.Play(plain, Policy);

        using var file = new TempFile();
        string token, player;
        {
            var store = new SqliteSaveStore(file.Path);
            token = store.Register();
            player = store.PlayerOf(token)!;
            var live = DungeonSaves.Start(Party, Level, seed);
            try
            {
                // crash when the party has just walked into a fight room after `clearedAtCrash` rooms were cleared: the fight is not over, nothing of it is saved
                PlayWithCheckpoints(store, player, live, s => s.Phase == DungeonPhase.Fight && s.RoomsCleared == clearedAtCrash);
            }
            catch (Crash) { }
            Assert.NotEqual(DungeonPhase.Over, live.Phase);   // the seeds are chosen so that the party reaches the crash point
            Assert.Equal(DungeonPhase.Fight, live.Phase);
        }

        // a new server process: a fresh store on the same file, a fresh session
        var reopened = new SqliteSaveStore(file.Path);
        Assert.Equal(player, reopened.PlayerOf(token));
        var (resumed, _, _) = DungeonSaves.Resume(reopened, player)!.Value;
        Assert.Equal(DungeonPhase.Map, resumed.Phase);          // back on the map, before the fight that was lost
        Assert.Equal(clearedAtCrash, resumed.RoomsCleared);
        Assert.Null(resumed.Fight);

        PlayWithCheckpoints(reopened, player, resumed, _ => false);

        Assert.Equal(plain.Result.End, resumed.Result.End);
        Assert.Equal(plain.Result.RoomsCleared, resumed.Result.RoomsCleared);
        Assert.Equal(plain.Result.Reward, resumed.Result.Reward);
        Assert.Equal(plain.Result.WoundsGained, resumed.Result.WoundsGained);
        Assert.Equal(plain.Result.PoolUsed, resumed.Result.PoolUsed);
        Assert.Equal(plain.Pool, resumed.Pool);
        for (int i = 0; i < plain.PartySize; i++)
        {
            Assert.Equal(plain.Hp(i), resumed.Hp(i));
            Assert.Equal(plain.Wounds(i), resumed.Wounds(i));
        }

        // the finished level is what is stored
        var final = reopened.LoadWorld(player)!.Dungeon!;
        Assert.True(final.Over);
        Assert.Equal(plain.Result.End, final.Figures.End);
    }

    [Fact]
    public void Restoring_a_checkpoint_gives_back_the_same_map_and_state()
    {
        var state = DungeonSaves.Start(Party, Level, 31);
        DungeonCheckpoint? snap = null;
        var wall = new List<string>();
        DungeonBot.Play(state, Policy, s =>
        {
            if (snap is null && s.RoomsCleared == 3 && s.Phase == DungeonPhase.Map) snap = s.Checkpoint;
        });
        if (snap is null) return;   // lost before three rooms: nothing to restore

        var (heroes, cfg) = DungeonSaves.Build(Party, Level);
        var back = DungeonState.Restore(heroes, cfg, snap);
        Assert.Equal(state.Map.Rooms.Select(r => (r.Id, r.Col, r.Row, r.Kind)), back.Map.Rooms.Select(r => (r.Id, r.Col, r.Row, r.Kind)));
        Assert.Equal(state.Map.Links, back.Map.Links);
        Assert.Equal(snap.Here, back.Here);
        Assert.Equal(snap.Pool, back.Pool);
        Assert.Equal(snap.FreeSurges, back.FreeSurges);
        Assert.Equal(3, back.RoomsCleared);
        Assert.Equal(snap.Hp, Enumerable.Range(0, back.PartySize).Select(back.Hp));
        Assert.Equal(snap.Wounds, Enumerable.Range(0, back.PartySize).Select(back.Wounds));
        Assert.Equal(snap.Figures.Reward, back.Loot);
        Assert.Equal(snap.Version + 1, back.Checkpoint.Version);   // a restored run marks its own first checkpoint
        Assert.Equal(snap.Rng, back.Checkpoint.Rng);
    }
}
