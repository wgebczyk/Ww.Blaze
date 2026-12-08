using System.IO;
using System.Text.Json.Nodes;
using Ww.Blaze.Protocol;
using Ww.Blaze.Rules;
using Ww.Blaze.Server;
using System.Threading.Tasks;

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

    [Test]
    public async Task Tokens_and_players_survive_a_restart_and_are_stored_as_hashes()
    {
        using var file = new TempFile();
        string token, player;
        {
            var store = new SqliteSaveStore(file.Path);
            token = store.Register();
            player = store.PlayerOf(token)!;
            await Assert.That(player).IsNotNull();
            await Assert.That(store.PlayerOf("nobody")).IsNull();
            await Assert.That(store.PlayerOf("")).IsNull();
        }
        var again = new SqliteSaveStore(file.Path);
        await Assert.That(again.PlayerOf(token)).IsEqualTo(player);
        await Assert.That(again.PlayerOf(again.Register())).IsNotEqualTo(player);
        await Assert.That(File.ReadAllText(file.Path, System.Text.Encoding.Latin1)).DoesNotContain(token);
    }

    [Test]
    public async Task World_save_round_trips_and_a_new_checkpoint_replaces_the_old()
    {
        using var file = new TempFile();
        var store = new SqliteSaveStore(file.Path);
        var player = store.PlayerOf(store.Register())!;
        await Assert.That(store.LoadWorld(player)).IsNull();

        var state = DungeonSaves.Start(Party, Level, 5);
        var first = DungeonSaves.Capture(state, Party, Level);
        store.SaveWorld(player, first);
        var loaded = store.LoadWorld(player)!;
        await Assert.That(loaded.Mode).IsEqualTo(DungeonSaves.DungeonMode);
        await Assert.That(loaded.Party.Classes).IsEquivalentTo(Party.Classes, CollectionOrdering.Matching);
        await Assert.That(loaded.Level).IsEqualTo(Level);
        await Assert.That(loaded.ContentVersion).IsEqualTo(first.ContentVersion);
        await Assert.That(loaded.Dungeon!.Rng).IsEqualTo(first.Dungeon!.Rng);
        await Assert.That(loaded.Dungeon.Hp).IsEquivalentTo(first.Dungeon.Hp, CollectionOrdering.Matching);
        await Assert.That(loaded.Dungeon.Seed).IsEqualTo(first.Dungeon.Seed);

        state.Apply(new LeaveLevel());
        store.SaveWorld(player, DungeonSaves.Capture(state, Party, Level));
        var after = store.LoadWorld(player)!.Dungeon!;
        await Assert.That(after.Over).IsTrue();
        await Assert.That(after.Figures.End).IsEqualTo(EndState.Left);
        await Assert.That(after.Version > first.Dungeon.Version).IsTrue();
    }

    [Test]
    public async Task A_level_restarted_in_the_middle_keeps_the_collected_XP_and_the_heroes_levels()
    {
        using var file = new TempFile();
        var store = new SqliteSaveStore(file.Path);
        var player = store.PlayerOf(store.Register())!;
        var campaign = new CampaignState(GameMode.Dungeon, 7, 0, 0, new int[4], 8, Heroes: [new(7, 30), new(7), new(5), new(20)]);

        var state = DungeonSaves.Start(Party, Level, 5, heroLevels: campaign.HeroLevels());
        DungeonBot.Play(state, Policy, s => { if (s.Phase == DungeonPhase.Map && s.RoomsCleared == 2) store.SaveWorld(player, DungeonSaves.Capture(s, Party, Level, campaign)); });

        var saved = store.LoadWorld(player)!;
        var resumed = DungeonSaves.Resume(store, player)!.Value.State;
        await Assert.That(saved.Dungeon!.Xp!.Sum()).IsGreaterThan(0);
        await Assert.That(Enumerable.Range(0, 4).Select(resumed.Xp).ToArray()).IsEquivalentTo(saved.Dungeon.Xp!, CollectionOrdering.Matching);
        await Assert.That(saved.Campaign!.Heroes!).IsEquivalentTo(campaign.Heroes!, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Checkpoint_writes_only_newer_versions()
    {
        var store = new MemorySaveStore();
        var player = store.PlayerOf(store.Register())!;
        var state = DungeonSaves.Start(Party, Level, 6);
        await Assert.That(DungeonSaves.Checkpoint(store, player, state, Party, Level)).IsTrue();
        await Assert.That(DungeonSaves.Checkpoint(store, player, state, Party, Level)).IsFalse();
        state.Apply(new LeaveLevel());
        await Assert.That(DungeonSaves.Checkpoint(store, player, state, Party, Level)).IsTrue();
    }

    [Test]
    public async Task A_save_from_an_older_schema_is_migrated_on_load_and_a_newer_one_is_refused()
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
        await Assert.That(read.SchemaVersion).IsEqualTo(1);
        await Assert.That(read.Party.Distribution).IsEqualTo("Balanced");

        Assert.Throws<InvalidOperationException>(() => new SaveMigrations(1, new Dictionary<int, Action<JsonObject>>()).Read(old.ToJsonString())); // no step from 0
        var newer = JsonNode.Parse(SaveMigrations.Write(save))!.AsObject();
        newer["SchemaVersion"] = 2;
        Assert.Throws<InvalidOperationException>(() => migrations.Read(newer.ToJsonString()));
    }

    [Test]
    public async Task Combat_logs_are_stored_with_their_seed_room_and_events()
    {
        using var file = new TempFile();
        var store = new SqliteSaveStore(file.Path);
        var player = store.PlayerOf(store.Register())!;
        var state = DungeonSaves.Start(Party, Level, 11);
        state.RecordFightEvents = true;
        int logged = 0;
        long lastSeed = long.MinValue;
        DungeonBot.Play(state, Policy, s =>
        {
            if (s.LastFight is not null && s.LastFight.Seed != lastSeed)
            {
                lastSeed = s.LastFight.Seed;
                store.AddCombatLog(player, DungeonSaves.LogOf(player, s)!);
                logged++;
            }
        });
        await Assert.That(logged >= 6).IsTrue().Because($"{logged} fights");

        var logs = store.CombatLogs(player);
        await Assert.That(logs.Count).IsEqualTo(logged);
        foreach (var l in logs)
        {
            await Assert.That(l.Events).IsNotEmpty();
            await Assert.That(new[] { "HeroesWin", "EnemiesWin", "Draw" }).Contains(l.Outcome);
            await Assert.That(l.Rounds >= 1).IsTrue();
            await Assert.That(string.IsNullOrEmpty(l.RoomId)).IsFalse();
            await Assert.That(l.ContentVersion).IsEqualTo(DungeonSaves.Capture(state, Party, Level).ContentVersion);
            await Assert.That(ProtocolJson.ReadServer(l.Events[0])).IsAssignableTo<ServerMessage>();   // wire events, readable by the client's reader
        }
        await Assert.That(logs.Select(l => l.FightSeed).Distinct().Count()).IsEqualTo(logs.Count);
    }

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

    [Test]
    [Arguments(21, 2, 3)]
    [Arguments(22, 4, 9)]
    [Arguments(23, 1, 4)]
    public async Task Killing_the_server_in_the_middle_of_a_fight_resumes_the_fight_where_it_was(long seed, int clearedAtCrash, int commandsBeforeCrash)
    {
        // the level played without any interruption, and without fight checkpoints: they must not change the play
        var plain = DungeonSaves.Start(Party, Level, seed);
        DungeonBot.Play(plain, Policy);

        using var file = new TempFile();
        string player;
        int roundAtCrash;
        {
            var store = new SqliteSaveStore(file.Path);
            player = store.PlayerOf(store.Register())!;
            var live = DungeonSaves.Start(Party, Level, seed);
            live.CheckpointFights = true;
            try
            {
                DungeonBot.Play(live, Policy, s =>
                {
                    DungeonSaves.Checkpoint(store, player, s, Party, Level);
                    if (s.Phase != DungeonPhase.Fight || s.RoomsCleared != clearedAtCrash) return;
                    for (int i = 0; i < commandsBeforeCrash && s.Phase == DungeonPhase.Fight && !s.Fight!.IsOver; i++)
                    {
                        s.ApplyFight(s.Fight!.BotCommand()!);
                        DungeonSaves.Checkpoint(store, player, s, Party, Level);
                    }
                    throw new Crash();
                });
            }
            catch (Crash) { }
            await Assert.That(live.Phase).IsEqualTo(DungeonPhase.Fight);   // the seeds are chosen so that the crash comes in the middle of a fight
            roundAtCrash = live.Fight!.Round;
        }

        var reopened = new SqliteSaveStore(file.Path);
        var (resumed, _, _) = DungeonSaves.Resume(reopened, player, prepare: d => d.CheckpointFights = true)!.Value;
        await Assert.That(resumed.Phase).IsEqualTo(DungeonPhase.Fight);        // in the fight, not back on the map
        await Assert.That(resumed.RoomsCleared).IsEqualTo(clearedAtCrash);
        await Assert.That(resumed.Fight!.Round).IsEqualTo(roundAtCrash);

        PlayWithCheckpoints(reopened, player, resumed, _ => false);

        await Assert.That(resumed.Result.End).IsEqualTo(plain.Result.End);
        await Assert.That(resumed.Result.RoomsCleared).IsEqualTo(plain.Result.RoomsCleared);
        await Assert.That(resumed.Result.Reward).IsEqualTo(plain.Result.Reward);
        await Assert.That(resumed.Result.WoundsGained).IsEqualTo(plain.Result.WoundsGained);
        await Assert.That(resumed.Result.HpLost).IsEqualTo(plain.Result.HpLost);
        await Assert.That(resumed.Pool).IsEqualTo(plain.Pool);
        for (int i = 0; i < plain.PartySize; i++) await Assert.That(resumed.Hp(i)).IsEqualTo(plain.Hp(i));
    }

    [Test]
    [Arguments(21, 2)]
    [Arguments(22, 4)]
    [Arguments(23, 5)]
    public async Task Killing_the_server_in_the_middle_of_a_level_resumes_at_the_last_checkpoint_and_finishes_the_same_level(long seed, int clearedAtCrash)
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
            await Assert.That(live.Phase).IsNotEqualTo(DungeonPhase.Over);   // the seeds are chosen so that the party reaches the crash point
            await Assert.That(live.Phase).IsEqualTo(DungeonPhase.Fight);
        }

        // a new server process: a fresh store on the same file, a fresh session
        var reopened = new SqliteSaveStore(file.Path);
        await Assert.That(reopened.PlayerOf(token)).IsEqualTo(player);
        var (resumed, _, _) = DungeonSaves.Resume(reopened, player)!.Value;
        await Assert.That(resumed.Phase).IsEqualTo(DungeonPhase.Map);          // back on the map, before the fight that was lost
        await Assert.That(resumed.RoomsCleared).IsEqualTo(clearedAtCrash);
        await Assert.That(resumed.Fight).IsNull();

        PlayWithCheckpoints(reopened, player, resumed, _ => false);

        await Assert.That(resumed.Result.End).IsEqualTo(plain.Result.End);
        await Assert.That(resumed.Result.RoomsCleared).IsEqualTo(plain.Result.RoomsCleared);
        await Assert.That(resumed.Result.Reward).IsEqualTo(plain.Result.Reward);
        await Assert.That(resumed.Result.WoundsGained).IsEqualTo(plain.Result.WoundsGained);
        await Assert.That(resumed.Result.PoolUsed).IsEqualTo(plain.Result.PoolUsed);
        await Assert.That(resumed.Pool).IsEqualTo(plain.Pool);
        for (int i = 0; i < plain.PartySize; i++)
        {
            await Assert.That(resumed.Hp(i)).IsEqualTo(plain.Hp(i));
            await Assert.That(resumed.Wounds(i)).IsEqualTo(plain.Wounds(i));
        }

        // the finished level is what is stored
        var final = reopened.LoadWorld(player)!.Dungeon!;
        await Assert.That(final.Over).IsTrue();
        await Assert.That(final.Figures.End).IsEqualTo(plain.Result.End);
    }

    [Test]
    public async Task Restoring_a_checkpoint_gives_back_the_same_map_and_state()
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
        await Assert.That(back.Map.Rooms.Select(r => (r.Id, r.Col, r.Row, r.Kind))).IsEquivalentTo(state.Map.Rooms.Select(r => (r.Id, r.Col, r.Row, r.Kind)), CollectionOrdering.Matching);
        await Assert.That(back.Map.Links).IsEquivalentTo(state.Map.Links, CollectionOrdering.Matching);
        await Assert.That(back.Here).IsEqualTo(snap.Here);
        await Assert.That(back.Pool).IsEqualTo(snap.Pool);
        await Assert.That(back.FreeSurges).IsEqualTo(snap.FreeSurges);
        await Assert.That(back.RoomsCleared).IsEqualTo(3);
        await Assert.That(Enumerable.Range(0, back.PartySize).Select(back.Hp)).IsEquivalentTo(snap.Hp, CollectionOrdering.Matching);
        await Assert.That(Enumerable.Range(0, back.PartySize).Select(back.Wounds)).IsEquivalentTo(snap.Wounds, CollectionOrdering.Matching);
        await Assert.That(back.Loot).IsEqualTo(snap.Figures.Reward);
        await Assert.That(back.Checkpoint.Version).IsEqualTo(snap.Version + 1);   // a restored run marks its own first checkpoint
        await Assert.That(back.Checkpoint.Rng).IsEqualTo(snap.Rng);
    }
}