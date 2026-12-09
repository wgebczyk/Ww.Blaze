using System.IO;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using R = Ww.Blaze.Rules;
using static Ww.Blaze.Server.Tests.ServerTests;
using System.Threading.Tasks;

namespace Ww.Blaze.Server.Tests;

/// <summary>M3.4: the dungeon over the socket: modes, commands, fog by omission, and a restart in the middle of a level.</summary>
public sealed class DungeonSocketTests
{
    private static async Task<(Client C, DungeonSnapshot Map)> Enter(Running s, string token, long seed = 1, int level = 1, string preset = "solo", int rooms = 8)
    {
        var c = await Client.Open(s);
        await c.Hello(token);
        var welcome = await c.Expect<Welcome>();
        await Assert.That(welcome.Mode).IsEqualTo("menu");
        long start = await c.Send(q => new StartSandboxLevel(q, level, preset, seed, rooms));
        var map = await c.Expect<DungeonSnapshot>();
        await Assert.That(map.ReplyTo).IsEqualTo(start);
        return (c, map);
    }

    [Test]
    public async Task A_level_starts_on_the_map_with_only_the_start_and_its_neighbours_in_view()
    {
        await using var s = await Start();
        var (c, map) = await Enter(s, await s.RegisterAsync());
        await using var _ = c;

        await Assert.That(map.Phase).IsEqualTo("map");
        await Assert.That(map.Level).IsEqualTo(1);
        await Assert.That(map.Pool).IsEqualTo(5);       // 5 per hero, one hero
        await Assert.That(map.PoolMax).IsEqualTo(5);
        await Assert.That(map.BossDoorNeeded).IsEqualTo(6);
        await Assert.That(map.BossDoorOpen).IsFalse();
        await Assert.That(map.RoomsCleared).IsEqualTo(0);
        await Assert.That(map.Heroes).HasSingleItem();
        await Assert.That(map.Heroes[0].Hp).IsEqualTo(map.Heroes[0].MaxHp);

        var start = map.Map.Rooms.Single(r => r.Visibility == "visited");
        await Assert.That(start.Id).IsEqualTo(map.Here);
        await Assert.That(start.Kind).IsEqualTo("start");
        await Assert.That(start.HasParty).IsTrue();
        foreach (var r in map.Map.Rooms.Where(r => r.Visibility == "seen")) { await Assert.That(r.Kind).IsNull(); await Assert.That(r.CanEnter).IsTrue(); await Assert.That(r.HasParty).IsFalse(); }
        await Assert.That(map.Map.Links).IsNotEmpty();
        foreach (var l in map.Map.Links) await Assert.That(new[] { l.A, l.B }).Contains(start.Id);   // only links of the visited room
    }

    [Test]
    public async Task Walking_into_a_room_starts_a_fight_and_a_lost_fight_ends_the_level_and_goes_back_to_the_menu()
    {
        await using var s = await Start(reactionSeconds: 0.2);
        var (c, map) = await Enter(s, await s.RegisterAsync());
        await using var _ = c;

        var (fight, _) = await c.WalkToFight(map);
        await Assert.That(fight.Units.Count(u => u.IsHero)).IsEqualTo(1);

        // commands of the map are not accepted during the fight
        await c.Send(q => new LeaveLevelCmd(q));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo(Refusals.WrongMode);

        // the hero does nothing; the monsters win
        FightEndedEvent? ended = null;
        bool myTurn = fight.Actor is not null && fight.Pending is null;
        for (int i = 0; i < 4000 && ended is null; i++)
        {
            if (myTurn) { await c.Send(q => new EndTurnCmd(q)); myTurn = false; }
            var m = await c.Next() ?? throw new InvalidOperationException("closed");
            switch (m)
            {
                case TurnStartedEvent t when fight.Units[t.Unit].IsHero: myTurn = true; break;
                case FightEndedEvent f: ended = f; break;
            }
        }
        await Assert.That(ended).IsNotNull();
        await Assert.That(ended!.Outcome).IsEqualTo("EnemiesWin");

        // the fight view stays until the player continues; then the level result shows
        await c.Send(q => new ContinueCmd(q));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        var over = await c.Expect<DungeonSnapshot>();
        await Assert.That(over.Phase).IsEqualTo("result");
        await Assert.That(over.Result!.End).IsEqualTo("WipedInRoom");
        await Assert.That(over.Result.KeptLoot).IsEqualTo(over.Loot / 2);

        await c.Send(q => new MoveToRoomCmd(q, map.Map.Rooms[0].Id));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo(Refusals.WrongMode);

        await c.Send(q => new ContinueCmd(q));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await c.Send(q => new ContinueCmd(q));
        await Assert.That((await c.Until<CommandResult>()).Refusal).IsEqualTo(Refusals.NothingToContinue);
    }

    [Test]
    public async Task Leave_level_ends_it_with_a_result_and_bad_commands_are_refused_with_a_reason()
    {
        await using var s = await Start();
        var (c, map) = await Enter(s, await s.RegisterAsync());
        await using var _ = c;

        await c.Send(q => new MoveToRoomCmd(q, "nowhere"));
        var bad = await c.Until<CommandResult>();
        await Assert.That(bad.Ok).IsFalse();
        await Assert.That(bad.Refusal).IsEqualTo("UnknownRoom");

        await c.Send(q => new SpendSurgesCmd(q));    // everybody is at full HP
        var full = await c.Until<CommandResult>();
        await Assert.That(full.Ok).IsFalse();
        await Assert.That(full.Refusal).IsEqualTo("FullHp");

        await c.Send(q => new EnterBossCmd(q));
        var boss = await c.Until<CommandResult>();
        await Assert.That(boss.Ok).IsFalse();
        await Assert.That(boss.Refusal).IsEqualTo("NotNextDoor");

        await c.Send(q => new LeaveLevelCmd(q));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        var over = await c.Expect<DungeonSnapshot>();
        await Assert.That(over.Phase).IsEqualTo("result");
        await Assert.That(over.Result!.End).IsEqualTo("Left");
        await Assert.That(over.Result.KeptLoot).IsEqualTo(0);
        await Assert.That(over.Result.Dungeon).IsEqualTo("The Undercroft");
        await Assert.That(over.Result.LevelInDungeon).IsEqualTo(1);
        await Assert.That(over.Result.LevelsInDungeon).IsEqualTo(5);
        await Assert.That(over.Result.NextLevelExists).IsTrue();
        await Assert.That(over.Result.FinalBoss).IsFalse();
        await Assert.That(over.Result.PartyWounds).IsEqualTo(0);
        await Assert.That(over.Result.WoundCap).IsEqualTo(3);
        await Assert.That(over.Result.VisitFee > 0).IsTrue();
        foreach (var h in over.Heroes) await Assert.That(h.NewWounds).IsEqualTo(0);
        await Assert.That(over.Map.Rooms.Any(r => r.HasParty)).IsFalse();
    }

    [Test]
    public async Task Sandbox_level_exists_only_in_development_and_checks_its_input()
    {
        await using (var prod = await Start(development: false))
        {
            await using var c = await Client.Open(prod);
            await c.Hello(await prod.RegisterAsync());
            await c.Expect<Welcome>();
            await c.Send(q => new StartSandboxLevel(q, 1, "solo", 1));
            await Assert.That((await c.Expect<Refused>()).Reason).IsEqualTo("NotAvailable");
        }
        await using var s = await Start();
        await using var d = await Client.Open(s);
        await d.Hello(await s.RegisterAsync());
        await d.Expect<Welcome>();
        await d.Send(q => new StartSandboxLevel(q, 99, "solo", 1));
        await Assert.That((await d.Expect<Refused>()).Reason).IsEqualTo("BadLevel");
        await d.Send(q => new StartSandboxLevel(q, 5, "nope", 1));
        await Assert.That((await d.Expect<Refused>()).Reason).IsEqualTo("UnknownPreset");
        await d.Send(q => new StartSandboxLevel(q, 5, "solo", 1, 3));
        await Assert.That((await d.Expect<Refused>()).Reason).IsEqualTo("BadRooms");
    }

    [Test]
    public async Task A_visited_room_with_an_authored_look_sends_its_drawing_turned_to_the_door_the_party_came_in_by()
    {
        var rules = new Ww.Blaze.Content.RulesConfig();
        var cfg = R.Prologue.Config(new R.DungeonConfig(1) { Rules = rules }, R.Prologue.Of(1));
        var party = R.DungeonFactory.Party(rules, 1, ["duelist"], Ww.Blaze.Content.Distribution.Balanced).Select(b => b.Definition).ToArray();
        var state = R.DungeonState.Start(party, cfg, 5);

        var before = Wire.Dungeon(state, 1, 0);
        foreach (var r in before.Map.Rooms) await Assert.That(r.Look).IsNull();      // nothing about a room until the party has been in it

        var first = state.Map.Neighbours("start").First();
        state.Apply(new R.MoveToRoom(first.Id));
        var snap = Wire.Dungeon(state, 2, 0);
        var sent = snap.Map.Rooms.Single(r => r.Id == first.Id);
        if (first.Look is { } reference)
        {
            await Assert.That(sent.Look).IsNotNull();
            await Assert.That(sent.Look!.Rows.Count).IsEqualTo(16);
            await Assert.That(sent.Look.Rows).IsEquivalentTo(reference.Resolve().Oriented(state.Map.EntryOf(first.Id)).Rows);
            await Assert.That(sent.Look.Name).IsEqualTo(reference.Resolve().Name);
            await Assert.That(sent.Look.Legend["."]).IsEqualTo("floor");
            foreach (var c in sent.Look.Rows.SelectMany(r => r).Distinct()) await Assert.That(sent.Look.Legend.ContainsKey(c.ToString())).IsTrue();
        }
        foreach (var r in snap.Map.Rooms.Where(r => r.Visibility == "seen")) await Assert.That(r.Look).IsNull();
    }

    [Test]
    public async Task Undiscovered_rooms_are_never_sent_over_the_wire()
    {
        // A whole level played by the bot: at every decision the JSON on the wire holds only rooms that are visited or next to a visited one.
        int checks = 0;
        var problems = new List<string>();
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

                if (!snap.Map.Rooms.Select(r => r.Id).OrderBy(x => x).SequenceEqual(allowed.OrderBy(x => x))) problems.Add("the rooms on the wire are not the visited ones and their neighbours");
                foreach (var hidden in all.Except(allowed)) if (json.Contains($"\"{hidden}\"")) problems.Add($"{hidden} is on the wire");   // not as a room, not in a link
                foreach (var r in snap.Map.Rooms.Where(r => r.Visibility == "seen")) if (r.Kind is not null) problems.Add($"{r.Id} shows its kind before it is visited");
                foreach (var l in snap.Map.Links) if (!(visited.Contains(l.A) || visited.Contains(l.B))) problems.Add($"link {l.A}-{l.B} touches no visited room");
                foreach (var r in snap.Map.Rooms.Where(r => r.Kind == "boss")) if (!visited.Contains(r.Id)) problems.Add($"the boss room {r.Id} is shown unvisited");   // the kind "boss" only for a room the party has been in
                if (json.Contains("enemies")) problems.Add("the wire says something about a room's monsters");   // nothing about a room's monsters
                checks++;
            });
        }
        await Assert.That(problems).IsEmpty();
        await Assert.That(checks > 30).IsTrue().Because($"{checks} checks");
    }

    [Test]
    public async Task Killing_the_server_in_the_middle_of_a_fight_resumes_the_fight_where_it_was()
    {
        var file = Path.Combine(Path.GetTempPath(), $"blaze-socket-{Guid.NewGuid():N}.db");
        try
        {
            string token;
            CombatSnapshot before;
            await using (var first = await Start(saveFile: file))
            {
                token = await first.RegisterAsync();
                var (c, map) = await Enter(first, token, seed: 5);
                await using var _ = c;
                var fight = (await c.WalkToFight(map)).Fight;   // a fight is on, and it is saved with the level
                await c.Send(q => new EndTurnCmd(q));             // one command into it: the monsters play their turns
                await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
                await using var look = await Client.Open(first);    // a second connection takes over and is sent the fight as it stands
                await look.Hello(token);
                await look.Expect<Welcome>();
                before = await look.Expect<CombatSnapshot>();
            }                                                    // the server stops here

            await using var second = await Start(saveFile: file);
            await using var again = await Client.Open(second);
            await again.Hello(token);
            var welcome = await again.Expect<Welcome>();
            await Assert.That(welcome.Mode).IsEqualTo("combat");
            var resumed = await again.Expect<CombatSnapshot>();

            // the same fight at the same moment: what the snapshot shows, apart from its numbering
            static string Shown(CombatSnapshot s) => ProtocolJson.Write(s with { Seq = 0, ReplyTo = 0, Opening = null });
            await Assert.That(Shown(resumed)).IsEqualTo(Shown(before));

            // and it goes on
            await again.Send(q => new EndTurnCmd(q));
            await Assert.That((await again.Until<CommandResult>()).Ok).IsTrue();
        }
        finally
        {
            foreach (var f in new[] { file, file + "-wal", file + "-shm" }) try { File.Delete(f); } catch (IOException) { }
        }
    }

    [Test]
    public async Task A_second_connection_takes_over_the_level_and_sees_the_map()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();
        var (first, map) = await Enter(s, token);
        await using var _ = first;

        await using var second = await Client.Open(s);
        await second.Hello(token);
        await Assert.That((await second.Expect<Welcome>()).Mode).IsEqualTo("dungeon");
        var snap = await second.Expect<DungeonSnapshot>();
        await Assert.That(snap.Here).IsEqualTo(map.Here);
        await Assert.That(snap.Seq - 1).IsEqualTo(1);   // sequence numbers restart on a new connection: Welcome was 1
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
        throw new InvalidOperationException("no seed brought the party to the boss door");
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
        await Assert.That((await c.Expect<Welcome>()).Mode).IsEqualTo("dungeon");
        return (c, await c.Expect<DungeonSnapshot>());
    }

    [Test]
    public async Task A_final_boss_needs_the_gate_warning_before_the_party_may_enter()
    {
        var store = new MemorySaveStore();
        string token = store.Register();
        SaveAtBossDoor(store, store.PlayerOf(token)!, finalBoss: true);
        await using var s = await Start(store: store);
        var (c, map) = await ConnectAtBossDoor(s, token);
        await using var _ = c;

        await Assert.That(map.FinalBoss).IsTrue();
        await Assert.That(map.BossDoorOpen).IsTrue();
        var bossRoom = map.Map.Rooms.Single(r => r.Visibility == "seen" && r.Id == "boss");   // seen next door: shown as a "?", no kind
        await Assert.That(bossRoom.Kind).IsNull();
        await Assert.That(bossRoom.CanEnter).IsTrue();

        // walking into the boss room by the room command points at EnterBoss
        await c.Send(q => new MoveToRoomCmd(q, "boss"));
        var viaRoom = await c.Until<CommandResult>();
        await Assert.That(viaRoom.Ok).IsFalse();
        await Assert.That(viaRoom.Detail).IsEqualTo("UseEnterBoss");

        // EnterBoss without the warning is refused with BossWarning, and nothing changes
        await c.Send(q => new EnterBossCmd(q));
        var refused = await c.Until<CommandResult>();
        await Assert.That(refused.Ok).IsFalse();
        await Assert.That(refused.Refusal).IsEqualTo("BossWarning");

        // the facts of the warning
        await c.Send(q => new BossWarningQuery(q));
        var w = await c.Until<BossWarningReply>();
        await Assert.That(w.Dungeon).IsEqualTo("Mossgrave Barrows");
        await Assert.That(w.Boss).IsEqualTo("Hadrec, the Barrow King");
        await Assert.That(w.Actions).IsEqualTo(2);
        await Assert.That(w.ImmuneStunned).IsTrue();
        await Assert.That(w.ImmuneDominated).IsTrue();
        await Assert.That(w.SecondAreaAttack).IsTrue();
        await Assert.That(w.RewardFactor).IsEqualTo(5.0);

        // confirmed: the fight starts, and the boss makes two attacks a turn
        await c.Send(q => new EnterBossCmd(q, Confirmed: true));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        var fight = await c.Expect<CombatSnapshot>();
        await Assert.That(fight.Units.Where(u => !u.IsHero).Max(u => u.Actions)).IsEqualTo(2);
        await Assert.That(fight.Units.Where(u => u.IsHero).Max(u => u.Actions)).IsEqualTo(1);
    }

    [Test]
    public async Task A_level_boss_is_entered_without_a_warning_and_the_warning_is_not_answered_elsewhere()
    {
        var store = new MemorySaveStore();
        string token = store.Register();
        SaveAtBossDoor(store, store.PlayerOf(token)!, finalBoss: false);
        await using var s = await Start(store: store);
        var (c, map) = await ConnectAtBossDoor(s, token);
        await using var _ = c;
        await Assert.That(map.FinalBoss).IsFalse();

        await c.Send(q => new BossWarningQuery(q));
        await Assert.That((await c.Until<Refused>()).Reason).IsEqualTo("NoBossWarning");

        await c.Send(q => new EnterBossCmd(q));
        await Assert.That((await c.Until<CommandResult>()).Ok).IsTrue();
        await Assert.That((await c.Expect<CombatSnapshot>()).Units.Where(u => !u.IsHero).Max(u => u.Actions)).IsEqualTo(2);
    }

    [Test]
    public async Task The_warning_is_not_answered_far_from_the_boss_or_in_the_menu()
    {
        await using var s = await Start();
        string token = await s.RegisterAsync();
        await using var c = await Client.Open(s);
        await c.Hello(token);
        await c.Expect<Welcome>();
        await c.Send(q => new BossWarningQuery(q));
        await Assert.That((await c.Until<Refused>()).Reason).IsEqualTo("NoBossWarning");       // the menu
        await c.Send(q => new StartSandboxLevel(q, 10, "solo", 3, 8, true));
        await c.Expect<DungeonSnapshot>();
        await c.Send(q => new BossWarningQuery(q));
        await Assert.That((await c.Until<Refused>()).Reason).IsEqualTo("NoBossWarning");       // the start room: the boss is far away
    }

    [Test]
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
            await Assert.That(snap.FinalBoss).IsEqualTo(final);
        }
    }
}