using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using Xunit;
using R = Ww.Blaze.Rules;
using static Ww.Blaze.Server.Tests.ServerTests;

namespace Ww.Blaze.Server.Tests;

/// <summary>M3.4: the dungeon over the socket: modes, commands, fog by omission, and a restart in the middle of a level.</summary>
public sealed class DungeonSocketTests
{
    private static async Task<(Client C, DungeonSnapshot Map)> Enter(Running s, string token, long seed = 1, int level = 1, string preset = "solo", int rooms = 8)
    {
        var c = await Client.Open(s);
        await c.Hello(token);
        var welcome = await c.Expect<Welcome>();
        Assert.Equal("menu", welcome.Mode);
        long start = await c.Send(q => new StartSandboxLevel(q, level, preset, seed, rooms));
        var map = await c.Expect<DungeonSnapshot>();
        Assert.Equal(start, map.ReplyTo);
        return (c, map);
    }

    private static string NeighbourFight(DungeonSnapshot d) => d.Map.Rooms.First(r => r.CanEnter && r.Kind != "boss").Id;

    [Fact]
    public async Task A_level_starts_on_the_map_with_only_the_start_and_its_neighbours_in_view()
    {
        await using var s = await Start();
        var (c, map) = await Enter(s, await s.RegisterAsync());
        await using var _ = c;

        Assert.Equal("map", map.Phase);
        Assert.Equal(1, map.Level);
        Assert.Equal(5, map.Pool);       // 5 per hero, one hero
        Assert.Equal(5, map.PoolMax);
        Assert.Equal(6, map.BossDoorNeeded);
        Assert.False(map.BossDoorOpen);
        Assert.Equal(0, map.RoomsCleared);
        Assert.Single(map.Heroes);
        Assert.Equal(map.Heroes[0].MaxHp, map.Heroes[0].Hp);

        var start = map.Map.Rooms.Single(r => r.Visibility == "visited");
        Assert.Equal(map.Here, start.Id);
        Assert.Equal("start", start.Kind);
        Assert.True(start.HasParty);
        Assert.All(map.Map.Rooms.Where(r => r.Visibility == "seen"), r => { Assert.Null(r.Kind); Assert.True(r.CanEnter); Assert.False(r.HasParty); });
        Assert.NotEmpty(map.Map.Links);
        Assert.All(map.Map.Links, l => Assert.Contains(start.Id, new[] { l.A, l.B }));   // only links of the visited room
    }

    [Fact]
    public async Task Walking_into_a_room_starts_a_fight_and_a_lost_fight_ends_the_level_and_goes_back_to_the_menu()
    {
        await using var s = await Start(reactionSeconds: 0.2);
        var (c, map) = await Enter(s, await s.RegisterAsync());
        await using var _ = c;

        long move = await c.Send(q => new MoveToRoomCmd(q, NeighbourFight(map)));
        var result = await c.Expect<CommandResult>();
        Assert.Equal(move, result.ReplyTo);
        Assert.True(result.Ok);
        var fight = await c.Expect<CombatSnapshot>();
        Assert.Equal(1, fight.Units.Count(u => u.IsHero));

        // commands of the map are not accepted during the fight
        await c.Send(q => new LeaveLevelCmd(q));
        Assert.Equal("WrongMode", (await c.Until<Refused>()).Reason);

        // the hero does nothing; the monsters win
        FightEndedEvent? ended = null;
        bool myTurn = fight.Actor is not null && fight.Pending is null;
        for (int i = 0; i < 4000 && ended is null; i++)
        {
            if (myTurn) { await c.Send(q => new EndTurnCmd(q)); myTurn = false; }
            var m = await c.Next() ?? throw new Xunit.Sdk.XunitException("closed");
            switch (m)
            {
                case TurnStartedEvent t when fight.Units[t.Unit].IsHero: myTurn = true; break;
                case FightEndedEvent f: ended = f; break;
            }
        }
        Assert.NotNull(ended);
        Assert.Equal("EnemiesWin", ended!.Outcome);

        // the fight view stays until the player continues; then the level result shows
        await c.Send(q => new ContinueCmd(q));
        Assert.True((await c.Until<CommandResult>()).Ok);
        var over = await c.Expect<DungeonSnapshot>();
        Assert.Equal("result", over.Phase);
        Assert.Equal("WipedInRoom", over.Result!.End);
        Assert.Equal(over.Loot / 2, over.Result.KeptLoot);

        await c.Send(q => new MoveToRoomCmd(q, map.Map.Rooms[0].Id));
        Assert.Equal("WrongMode", (await c.Until<Refused>()).Reason);

        await c.Send(q => new ContinueCmd(q));
        Assert.True((await c.Until<CommandResult>()).Ok);
        await c.Send(q => new ContinueCmd(q));
        Assert.Equal("NothingToContinue", (await c.Until<Refused>()).Reason);
    }

    [Fact]
    public async Task Leave_level_ends_it_with_a_result_and_bad_commands_are_refused_with_a_reason()
    {
        await using var s = await Start();
        var (c, map) = await Enter(s, await s.RegisterAsync());
        await using var _ = c;

        await c.Send(q => new MoveToRoomCmd(q, "nowhere"));
        var bad = await c.Until<CommandResult>();
        Assert.False(bad.Ok);
        Assert.Equal("UnknownRoom", bad.Refusal);

        await c.Send(q => new SpendSurgesCmd(q));    // everybody is at full HP
        var full = await c.Until<CommandResult>();
        Assert.False(full.Ok);
        Assert.Equal("FullHp", full.Refusal);

        await c.Send(q => new EnterBossCmd(q));
        var boss = await c.Until<CommandResult>();
        Assert.False(boss.Ok);
        Assert.Equal("NotNextDoor", boss.Refusal);

        await c.Send(q => new LeaveLevelCmd(q));
        Assert.True((await c.Until<CommandResult>()).Ok);
        var over = await c.Expect<DungeonSnapshot>();
        Assert.Equal("result", over.Phase);
        Assert.Equal("Left", over.Result!.End);
        Assert.Equal(0, over.Result.KeptLoot);
        Assert.Equal("The Undercroft", over.Result.Dungeon);
        Assert.Equal(1, over.Result.LevelInDungeon);
        Assert.Equal(5, over.Result.LevelsInDungeon);
        Assert.True(over.Result.NextLevelExists);
        Assert.False(over.Result.FinalBoss);
        Assert.Equal(0, over.Result.PartyWounds);
        Assert.Equal(3, over.Result.WoundCap);
        Assert.True(over.Result.VisitFee > 0);
        Assert.All(over.Heroes, h => Assert.Equal(0, h.NewWounds));
        Assert.DoesNotContain(over.Map.Rooms, r => r.HasParty);
    }

    [Fact]
    public async Task Sandbox_level_exists_only_in_development_and_checks_its_input()
    {
        await using (var prod = await Start(development: false))
        {
            await using var c = await Client.Open(prod);
            await c.Hello(await prod.RegisterAsync());
            await c.Expect<Welcome>();
            await c.Send(q => new StartSandboxLevel(q, 1, "solo", 1));
            Assert.Equal("NotAvailable", (await c.Expect<Refused>()).Reason);
        }
        await using var s = await Start();
        await using var d = await Client.Open(s);
        await d.Hello(await s.RegisterAsync());
        await d.Expect<Welcome>();
        await d.Send(q => new StartSandboxLevel(q, 99, "solo", 1));
        Assert.Equal("BadLevel", (await d.Expect<Refused>()).Reason);
        await d.Send(q => new StartSandboxLevel(q, 5, "nope", 1));
        Assert.Equal("UnknownPreset", (await d.Expect<Refused>()).Reason);
        await d.Send(q => new StartSandboxLevel(q, 5, "solo", 1, 3));
        Assert.Equal("BadRooms", (await d.Expect<Refused>()).Reason);
    }

    [Fact]
    public void Undiscovered_rooms_are_never_sent_over_the_wire()
    {
        // A whole level played by the bot: at every decision the JSON on the wire holds only rooms that are visited or next to a visited one.
        int checks = 0;
        for (long seed = 1; seed <= 6; seed++)
        {
            var state = DungeonSaves.Start(new PartySpec(["fighter", "mage"]), new LevelSpec(6), seed);
            var all = state.Map.Rooms.Select(r => r.Id).ToHashSet();
            R.DungeonBot.Play(state, new R.DungeonPolicy("rush", 6), s =>
            {
                var snap = Wire.Dungeon(s, 1, 0);
                string json = ProtocolJson.Write(snap);
                var visited = s.Map.Rooms.Where(r => s.IsVisited(r.Id)).Select(r => r.Id).ToHashSet();
                var allowed = visited.Concat(visited.SelectMany(v => s.Map.Neighbours(v).Select(n => n.Id))).ToHashSet();

                Assert.Equal(allowed.OrderBy(x => x), snap.Map.Rooms.Select(r => r.Id).OrderBy(x => x));
                foreach (var hidden in all.Except(allowed)) Assert.DoesNotContain($"\"{hidden}\"", json);   // not as a room, not in a link
                Assert.All(snap.Map.Rooms.Where(r => r.Visibility == "seen"), r => Assert.Null(r.Kind));
                Assert.All(snap.Map.Links, l => Assert.True(visited.Contains(l.A) || visited.Contains(l.B)));
                Assert.All(snap.Map.Rooms.Where(r => r.Kind == "boss"), r => Assert.Contains(r.Id, visited));   // the kind "boss" only for a room the party has been in
                Assert.DoesNotContain("enemies", json, StringComparison.OrdinalIgnoreCase);                      // nothing about a room's monsters
                checks++;
            });
        }
        Assert.True(checks > 30, $"{checks} checks");
    }

    [Fact]
    public async Task Killing_the_server_in_the_middle_of_a_level_resumes_the_map_at_the_last_checkpoint()
    {
        var file = Path.Combine(Path.GetTempPath(), $"blaze-socket-{Guid.NewGuid():N}.db");
        try
        {
            string token;
            DungeonSnapshot before;
            await using (var first = await Start(saveFile: file))
            {
                token = await first.RegisterAsync();
                var (c, map) = await Enter(first, token, seed: 5);
                await using var _ = c;
                before = map;
                await c.Send(q => new MoveToRoomCmd(q, NeighbourFight(map)));
                Assert.True((await c.Expect<CommandResult>()).Ok);
                await c.Expect<CombatSnapshot>();           // a fight is on; it is not saved
            }                                              // the server stops here

            await using var second = await Start(saveFile: file);
            await using var again = await Client.Open(second);
            await again.Hello(token);
            var welcome = await again.Expect<Welcome>();
            Assert.Equal("dungeon", welcome.Mode);
            var resumed = await again.Expect<DungeonSnapshot>();

            Assert.Equal("map", resumed.Phase);
            Assert.Equal(before.Here, resumed.Here);
            Assert.Equal(before.Pool, resumed.Pool);
            Assert.Equal(before.Heroes, resumed.Heroes);
            Assert.Equal(before.Map.Rooms.Select(r => (r.Id, r.Col, r.Row, r.Kind, r.Visibility)), resumed.Map.Rooms.Select(r => (r.Id, r.Col, r.Row, r.Kind, r.Visibility)));

            // and the level goes on: leave it, then the result is stored and the next connect finds the menu
            await again.Send(q => new LeaveLevelCmd(q));
            Assert.True((await again.Until<CommandResult>()).Ok);
            await again.Until<DungeonSnapshot>(d => d.Phase == "result");
            await again.Send(q => new ContinueCmd(q));
            Assert.True((await again.Until<CommandResult>()).Ok);
        }
        finally
        {
            foreach (var f in new[] { file, file + "-wal", file + "-shm" }) try { File.Delete(f); } catch (IOException) { }
        }
    }

    [Fact]
    public async Task A_second_connection_takes_over_the_level_and_sees_the_map()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();
        var (first, map) = await Enter(s, token);
        await using var _ = first;

        await using var second = await Client.Open(s);
        await second.Hello(token);
        Assert.Equal("dungeon", (await second.Expect<Welcome>()).Mode);
        var snap = await second.Expect<DungeonSnapshot>();
        Assert.Equal(map.Here, snap.Here);
        Assert.Equal(1, snap.Seq - 1);   // sequence numbers restart on a new connection: Welcome was 1
    }

    // ------------------------------------------------------------------------------------------ M3.6: the gate warning

    private static readonly PartySpec Strong = new(["fighter", "mage", "rogue", "fighter"]);

    /// <summary>A saved level (level 10) with the party standing next to the boss room and the boss door open: found by walking the first six rooms with the bot's fighting.</summary>
    private static void SaveAtBossDoor(ISaveStore store, string player, bool finalBoss)
    {
        var level = new LevelSpec(10, 8, finalBoss);
        for (long seed = 1; seed < 200; seed++)
        {
            var state = DungeonSaves.Start(Strong, level, seed);
            bool ok = true;
            while (ok && state.Phase != R.DungeonPhase.Over && !(state.Phase == R.DungeonPhase.Map && state.BossDoorOpen && state.Map.Neighbours(state.Here).Any(r => r.Kind == R.RoomKind.Boss)))
            {
                if (state.Phase == R.DungeonPhase.Fight)
                {
                    while (state.Phase == R.DungeonPhase.Fight) state.ApplyFight(state.Fight!.BotCommand()!);
                    continue;
                }
                state.SpendAll();
                var step = StepToBoss(state);
                ok = state.Apply(new R.MoveToRoom(step)).Ok;
            }
            if (state.Phase != R.DungeonPhase.Map) continue;
            store.SaveWorld(player, DungeonSaves.Capture(state, Strong, level));
            return;
        }
        throw new Xunit.Sdk.XunitException("no seed brought the party to the boss door");
    }

    private static string StepToBoss(R.DungeonState s)
    {
        var first = new Dictionary<string, string> { [s.Here] = "" };
        var queue = new Queue<string>([s.Here]);
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            foreach (var n in s.Map.Neighbours(id))
            {
                if (first.ContainsKey(n.Id)) continue;
                first[n.Id] = id == s.Here ? n.Id : first[id];
                if (n.Kind == R.RoomKind.Boss) return first[n.Id];
                queue.Enqueue(n.Id);
            }
        }
        throw new InvalidOperationException("no way to the boss");
    }

    private static async Task<(Client C, DungeonSnapshot Map)> ConnectAtBossDoor(Running s, string token)
    {
        var c = await Client.Open(s);
        await c.Hello(token);
        Assert.Equal("dungeon", (await c.Expect<Welcome>()).Mode);
        return (c, await c.Expect<DungeonSnapshot>());
    }

    [Fact]
    public async Task A_final_boss_needs_the_gate_warning_before_the_party_may_enter()
    {
        var store = new MemorySaveStore();
        string token = store.Register();
        SaveAtBossDoor(store, store.PlayerOf(token)!, finalBoss: true);
        await using var s = await Start(store: store);
        var (c, map) = await ConnectAtBossDoor(s, token);
        await using var _ = c;

        Assert.True(map.FinalBoss);
        Assert.True(map.BossDoorOpen);
        var bossRoom = map.Map.Rooms.Single(r => r.Visibility == "seen" && r.Id == "boss");   // seen next door: shown as a "?", no kind
        Assert.Null(bossRoom.Kind);
        Assert.True(bossRoom.CanEnter);

        // walking into the boss room by the room command points at EnterBoss
        await c.Send(q => new MoveToRoomCmd(q, "boss"));
        var viaRoom = await c.Until<CommandResult>();
        Assert.False(viaRoom.Ok);
        Assert.Equal("UseEnterBoss", viaRoom.Detail);

        // EnterBoss without the warning is refused with BossWarning, and nothing changes
        await c.Send(q => new EnterBossCmd(q));
        var refused = await c.Until<CommandResult>();
        Assert.False(refused.Ok);
        Assert.Equal("BossWarning", refused.Refusal);

        // the facts of the warning
        await c.Send(q => new BossWarningQuery(q));
        var w = await c.Until<BossWarningReply>();
        Assert.Equal("Mossgrave Barrows", w.Dungeon);
        Assert.Equal("Hadrec, the Barrow King", w.Boss);
        Assert.Equal(2, w.Actions);
        Assert.True(w.ImmuneStunned);
        Assert.True(w.ImmuneDominated);
        Assert.True(w.SecondAreaAttack);
        Assert.Equal(5.0, w.RewardFactor);

        // confirmed: the fight starts, and the boss makes two attacks a turn
        await c.Send(q => new EnterBossCmd(q, Confirmed: true));
        Assert.True((await c.Until<CommandResult>()).Ok);
        var fight = await c.Expect<CombatSnapshot>();
        Assert.Equal(2, fight.Units.Where(u => !u.IsHero).Max(u => u.Actions));
        Assert.Equal(1, fight.Units.Where(u => u.IsHero).Max(u => u.Actions));
    }

    [Fact]
    public async Task A_level_boss_is_entered_without_a_warning_and_the_warning_is_not_answered_elsewhere()
    {
        var store = new MemorySaveStore();
        string token = store.Register();
        SaveAtBossDoor(store, store.PlayerOf(token)!, finalBoss: false);
        await using var s = await Start(store: store);
        var (c, map) = await ConnectAtBossDoor(s, token);
        await using var _ = c;
        Assert.False(map.FinalBoss);

        await c.Send(q => new BossWarningQuery(q));
        Assert.Equal("NoBossWarning", (await c.Until<Refused>()).Reason);

        await c.Send(q => new EnterBossCmd(q));
        Assert.True((await c.Until<CommandResult>()).Ok);
        Assert.Equal(2, (await c.Expect<CombatSnapshot>()).Units.Where(u => !u.IsHero).Max(u => u.Actions));
    }

    [Fact]
    public async Task The_warning_is_not_answered_far_from_the_boss_or_in_the_menu()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();
        await using var c = await Client.Open(s);
        await c.Hello(token);
        await c.Expect<Welcome>();
        await c.Send(q => new BossWarningQuery(q));
        Assert.Equal("NoBossWarning", (await c.Until<Refused>()).Reason);       // the menu
        await c.Send(q => new StartSandboxLevel(q, 10, "solo", 3, 8, true));
        await c.Expect<DungeonSnapshot>();
        await c.Send(q => new BossWarningQuery(q));
        Assert.Equal("NoBossWarning", (await c.Until<Refused>()).Reason);       // the start room: the boss is far away
    }

    [Fact]
    public async Task Levels_ten_fourteen_nineteen_twenty_four_and_thirty_always_end_in_a_final_boss()
    {
        await using var s = await Start();
        await using var c = await Client.Open(s);
        await c.Hello(await s.RegisterAsync());
        await c.Expect<Welcome>();
        foreach (var (level, final) in new[] { (9, false), (10, true), (11, false), (14, true), (19, true), (24, true), (29, false), (30, true) })
        {
            await c.Send(q => new StartSandboxLevel(q, level, "solo", 3, 8));
            var snap = await c.Until<DungeonSnapshot>();
            Assert.Equal(final, snap.FinalBoss);
        }
    }
}
