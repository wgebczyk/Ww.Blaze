using Ww.Blaze.Content;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

public class DungeonStateTests
{
    private static readonly string[] Classes = ["fighter", "mage", "rogue", "fighter"];

    private static (CreatureDefinition[] Party, DungeonConfig Cfg) Setup(int level = 10, int rooms = 10)
    {
        var rules = new RulesConfig();
        var party = DungeonFactory.Party(rules, level, Classes, Distribution.Balanced).Select(b => b.Definition).ToArray();
        return (party, new DungeonConfig(level, rooms) { Rules = rules });
    }

    private static DungeonState Start(long seed, int level = 10, int rooms = 10)
    {
        var (party, cfg) = Setup(level, rooms);
        return DungeonState.Start(party, cfg, seed);
    }

    /// <summary>Plays the running fight to its end with the hero bot.</summary>
    private static void FinishFight(DungeonState s)
    {
        while (s.Phase == DungeonPhase.Fight) Assert.True(s.ApplyFight(s.Fight!.BotCommand()!).Ok);
    }

    private static string FirstFightDoor(DungeonState s) => s.Map.Neighbours(s.Here).First(r => r.IsFight).Id;

    [Fact]
    public void A_new_run_starts_on_the_map_in_the_start_room_with_a_full_pool()
    {
        var s = Start(1);
        Assert.Equal(DungeonPhase.Map, s.Phase);
        Assert.Equal(s.Map.Start.Id, s.Here);
        Assert.Equal(20, s.Pool);   // 5 per hero, 4 heroes
        Assert.Equal(0, s.FreeSurges);
        Assert.Equal(0, s.RoomsCleared);
        Assert.False(s.BossDoorOpen);
        Assert.All(Enumerable.Range(0, s.PartySize), i => Assert.Equal(s.MaxHp(i), s.Hp(i)));
    }

    [Fact]
    public void Moves_are_refused_to_unknown_and_far_rooms_and_the_boss_is_not_next_to_the_start()
    {
        var s = Start(2);
        Assert.Equal(DungeonRefusal.UnknownRoom, s.Apply(new MoveToRoom("nope")).Refusal);
        var far = s.Map.Rooms.First(r => r.IsFight && !s.Map.Neighbours(s.Here).Contains(r));
        Assert.Equal(DungeonRefusal.NotNextDoor, s.Apply(new MoveToRoom(far.Id)).Refusal);
        Assert.Equal(DungeonRefusal.NotNextDoor, s.Apply(new MoveToRoom(s.Map.Boss.Id)).Refusal);
    }

    [Fact]
    public void Boss_door_is_open_by_the_time_the_boss_is_next_door()
    {
        // The map guarantees six fights on every path to the boss, so a party that reaches the boss's neighbour has cleared six rooms
        // (or the fights on the way were lost). The bot walks there by the shortest way.
        int reached = 0; string log = "";
        for (long seed = 0; seed < 30; seed++)
        {
            var s = Start(seed);
            while (s.Phase != DungeonPhase.Over && !s.Map.Neighbours(s.Here).Any(r => r.Kind == RoomKind.Boss))
            {
                if (s.Phase == DungeonPhase.Fight) { FinishFight(s); continue; }
                s.SpendAll();
                var step = StepToBoss(s);
                var go = s.Apply(new MoveToRoom(step)); if (!go.Ok) { log += $" [{seed}:{go.Refusal} {go.Detail}]"; s.Abandon(); break; }
            }
            if (s.Phase == DungeonPhase.Fight) FinishFight(s);   // the party is standing in the room next to the boss, still fighting for it
            if (s.Phase == DungeonPhase.Map)
            {
                reached++;
                Assert.True(s.BossDoorOpen, $"seed {seed}: {s.RoomsCleared} cleared");
            }
        }
        Assert.True(reached > 10, $"reached {reached} of 30{log}");
    }

    private static string StepToBoss(DungeonState s)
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
                if (n.Kind == RoomKind.Boss) return first[n.Id];
                queue.Enqueue(n.Id);
            }
        }
        throw new InvalidOperationException("No way to the boss.");
    }

    [Fact]
    public void Walking_into_a_fight_room_starts_the_fight_through_the_door_it_faces()
    {
        var s = Start(4);
        var room = FirstFightDoor(s);
        var from = s.Here;
        Assert.True(s.Apply(new MoveToRoom(room)).Ok);
        Assert.Equal(DungeonPhase.Fight, s.Phase);
        Assert.NotNull(s.Fight);
        Assert.Equal(s.Map.DoorTowards(room, from), s.Fight!.Entry);
        Assert.Equal(DungeonRefusal.WrongPhase, s.Apply(new MoveToRoom(from)).Refusal);
        Assert.Equal(DungeonRefusal.WrongPhase, s.Apply(new SpendSurge()).Refusal);
        Assert.Equal(DungeonRefusal.WrongPhase, s.Apply(new LeaveLevel()).Refusal);
    }

    [Fact]
    public void A_won_fight_clears_the_room_pays_the_loot_and_gives_one_free_surge()
    {
        for (long seed = 10; seed < 40; seed++)
        {
            var s = Start(seed);
            var room = FirstFightDoor(s);
            s.Apply(new MoveToRoom(room));
            FinishFight(s);
            if (s.Phase != DungeonPhase.Map) continue;   // lost the first room: try another seed
            Assert.True(s.IsCleared(room));
            Assert.Equal(1, s.RoomsCleared);
            Assert.Equal(s.Map.Room(room).Content!.Cost, s.Loot);
            Assert.Equal(1, s.FreeSurges);
            Assert.Equal(s.Loot / 2, s.LootAtStake);
            // walking back to a cleared room or the start costs nothing and keeps the free surge
            Assert.True(s.Apply(new MoveToRoom(s.Map.Start.Id)).Ok);
            Assert.Equal(DungeonPhase.Map, s.Phase);
            Assert.Equal(1, s.FreeSurges);
            return;
        }
        Assert.Fail("no seed won its first room");
    }

    [Fact]
    public void Surge_heals_a_quarter_of_max_hp_free_one_first_and_refuses_a_full_hero()
    {
        for (long seed = 100; seed < 200; seed++)
        {
            var s = Start(seed);
            s.Apply(new MoveToRoom(FirstFightDoor(s)));
            FinishFight(s);
            if (s.Phase != DungeonPhase.Map || s.LowestHero() is not { } hero) continue;
            int before = s.Hp(hero), pool = s.Pool;
            Assert.True(s.Apply(new SpendSurge(hero)).Ok);
            Assert.Equal(Math.Min(s.MaxHp(hero), before + (int)Math.Ceiling(0.25 * s.MaxHp(hero))), s.Hp(hero));
            Assert.Equal(0, s.FreeSurges);   // the free one was used first
            Assert.Equal(pool, s.Pool);
            var full = Enumerable.Range(0, s.PartySize).Where(i => s.Hp(i) == s.MaxHp(i) && i != hero).ToList();
            if (full.Count > 0) Assert.Equal(DungeonRefusal.FullHp, s.Apply(new SpendSurge(full[0])).Refusal);
            Assert.Equal(DungeonRefusal.UnknownHero, s.Apply(new SpendSurge(9)).Refusal);
            if (s.Hp(hero) < s.MaxHp(hero))
            {
                Assert.True(s.Apply(new SpendSurge(hero)).Ok);
                Assert.Equal(pool - 1, s.Pool);   // now the pool pays
            }
            return;
        }
        Assert.Fail("no seed left a hurt hero");
    }

    [Fact]
    public void Leaving_the_level_ends_it_and_keeps_half_the_loot()
    {
        for (long seed = 200; seed < 260; seed++)
        {
            var s = Start(seed);
            s.Apply(new MoveToRoom(FirstFightDoor(s)));
            FinishFight(s);
            if (s.Phase != DungeonPhase.Map) continue;
            double loot = s.Loot;
            Assert.True(s.Apply(new LeaveLevel()).Ok);
            Assert.Equal(DungeonPhase.Over, s.Phase);
            Assert.Equal(EndState.Left, s.Result.End);
            Assert.Equal(loot / 2, s.KeptLoot);
            Assert.Equal(loot / 4, s.Essence, 6);                                       // a creature gives its cost divided by 4 (powers-and-runes.md 5.1)
            Assert.Equal(Math.Round(loot / 8, MidpointRounding.AwayFromZero), s.KeptEssence);   // and the loot's keep rule applies
            Assert.Equal(DungeonRefusal.WrongPhase, s.Apply(new MoveToRoom(s.Map.Start.Id)).Refusal);
            return;
        }
        Assert.Fail("no seed won its first room");
    }

    [Fact]
    public void A_dropped_hero_gains_one_wound_and_loses_a_tenth_of_base_hp()
    {
        int checkedWounds = 0;
        var (party, _) = Setup(5);
        for (long seed = 300; seed < 340; seed++)
        {
            var s = Start(seed, level: 5);
            DungeonBot.Play(s, new DungeonPolicy("rush", 6));
            for (int i = 0; i < s.PartySize; i++)
            {
                Assert.InRange(s.Wounds(i), 0, s.Config.WoundCap);
                if (s.Wounds(i) > 0)
                {
                    Assert.Equal((int)Math.Round(party[i].HitPoints * (1 - 0.1 * s.Wounds(i))), s.MaxHp(i));
                    checkedWounds++;
                }
            }
        }
        Assert.True(checkedWounds > 0, "no hero gained a Wound in 40 levels at level 5");
    }

    [Fact]
    public void Bot_levels_end_in_a_result_with_consistent_figures()
    {
        int completed = 0;
        for (long seed = 0; seed < 40; seed++)
        {
            var s = Start(seed);
            var res = DungeonBot.Play(s, new DungeonPolicy("rush", 6));
            Assert.Equal(DungeonPhase.Over, s.Phase);
            Assert.InRange(res.RoomsCleared, 0, 10);
            Assert.InRange(s.Pool, 0, s.PoolMax);
            if (res.End == EndState.Completed)
            {
                completed++;
                Assert.True(res.RoomsCleared >= 6);
                Assert.True(res.BossReached);
                Assert.Equal(res.Reward, s.KeptLoot);
                double factor = s.Config.FinalBoss ? s.Config.FinalBossRewardFactor : s.Config.BossRewardFactor;
                Assert.True(s.BossEssence > 0);
                Assert.Equal(s.BossLoot / factor * 5 / 4, s.BossEssence, 6);              // the boss gives five times a creature's share
                Assert.Equal((res.Reward - s.BossLoot) / 4 + s.BossEssence, s.Essence, 6);
                Assert.Equal(Math.Round(s.Essence, MidpointRounding.AwayFromZero), s.KeptEssence);
            }
            else
            {
                Assert.Equal(res.Reward / 2, s.KeptLoot);
                Assert.Equal(0, s.BossEssence);
                Assert.Equal(Math.Round(s.Essence / 2, MidpointRounding.AwayFromZero), s.KeptEssence);
            }
        }
        Assert.True(completed > 20, $"only {completed} of 40 completed");
    }

    [Fact]
    public void A_final_boss_pays_five_times_and_a_level_boss_three_times()
    {
        var (party, cfg) = Setup();
        foreach (var finalBoss in new[] { false, true })
        {
            var c = cfg with { FinalBoss = finalBoss };
            bool seen = false;
            for (long seed = 0; seed < 60 && !seen; seed++)
            {
                var s = DungeonState.Start(party, c, seed);
                var res = DungeonBot.Play(s, new DungeonPolicy("rush", 6));
                if (res.End != EndState.Completed) continue;
                double rooms = s.Map.FightRooms.Where(r => s.IsCleared(r.Id)).Sum(r => r.Content!.Cost);
                Assert.Equal(s.Map.Boss.Content!.Cost * (finalBoss ? 5.0 : 3.0), res.Reward - rooms, 6);
                seen = true;
            }
            Assert.True(seen);
        }
    }

    [Fact]
    public void New_wounds_and_the_boss_reward_are_tracked_for_the_result_and_survive_a_checkpoint()
    {
        var (party, cfg) = Setup(5);
        bool sawBoss = false, sawWounds = false;
        for (long seed = 500; seed < 560; seed++)
        {
            var s = DungeonState.Start(party, cfg, seed, startWounds: [1, 0, 0, 0]);
            var res = DungeonBot.Play(s, new DungeonPolicy("rush", 6));
            Assert.Equal(res.WoundsGained, Enumerable.Range(0, s.PartySize).Sum(s.NewWounds));
            Assert.Equal(Enumerable.Range(0, s.PartySize).Sum(s.Wounds), 1 + res.WoundsGained);
            sawWounds |= res.WoundsGained > 0;
            if (res.End == EndState.Completed)
            {
                sawBoss = true;
                Assert.Equal(s.Map.Boss.Content!.Cost * 3.0, s.BossLoot, 6);
                Assert.Equal(res.Reward - s.BossLoot, s.Map.FightRooms.Where(r => s.IsCleared(r.Id)).Sum(r => r.Content!.Cost), 6);
            }
            else Assert.Equal(0, s.BossLoot);
            Assert.NotNull(s.LastFightRoom);
            var back = DungeonState.Restore(party, cfg, s.Checkpoint);
            Assert.Equal(Enumerable.Range(0, s.PartySize).Select(s.NewWounds), Enumerable.Range(0, s.PartySize).Select(back.NewWounds));
            Assert.Equal(s.BossLoot, back.BossLoot);
            Assert.Equal(s.Essence, back.Essence, 6);                      // essence survives a checkpoint
            Assert.Equal(s.BossEssence, back.BossEssence, 6);
            Assert.Equal(s.LastFightRoom!.Id, back.LastFightRoom!.Id);
            Assert.Equal(s.VisitFee, back.VisitFee);
        }
        Assert.True(sawBoss && sawWounds);
    }

    /// <summary>The state machine plays the same game as <see cref="DungeonRun.Play"/>: the completion rate on laid-out maps matches the simulator's for the same settings.</summary>
    [Theory]
    [InlineData(10, 6)]
    [InlineData(10, 8)]
    [InlineData(20, 6)]
    public void Completion_rate_matches_the_simulator_policy_runner(int level, int clear)
    {
        var (party, cfg) = Setup(level);
        var policy = new DungeonPolicy("clear", clear);
        const int runs = 250;
        int viaState = 0, viaRun = 0;
        for (int i = 0; i < runs; i++)
        {
            var s = DungeonState.Start(party, cfg, 7000 + i);
            if (DungeonBot.Play(s, policy).Completed) viaState++;
            var lvl = DungeonFactory.Level(cfg, party.Length, new Rng(9000 + i));
            if (DungeonRun.Play(party, cfg, lvl, policy, new Rng(11000 + i)).Completed) viaRun++;
        }
        double a = viaState / (double)runs, b = viaRun / (double)runs;
        Assert.True(Math.Abs(a - b) < 0.09, $"state {a:P1} vs run {b:P1}");
    }
}
