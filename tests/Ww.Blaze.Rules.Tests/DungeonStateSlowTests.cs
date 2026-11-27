using Ww.Blaze.Content;
using Xunit;
using static Ww.Blaze.Rules.Tests.DungeonStateTests;

namespace Ww.Blaze.Rules.Tests;

// The slow dungeon-state tests, one class each: xUnit runs the tests of a class one after another and different classes at the same time,
// so these run side by side instead of adding up (the helpers are the ones of DungeonStateTests).

public class DungeonStateSlow1Tests
{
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
        Parallel.For(0, runs, i =>     // every run has its own seeds and state, so the runs are independent and the counts do not depend on the order
        {
            var s = DungeonState.Start(party, cfg, 7000 + i);
            if (DungeonBot.Play(s, policy).Completed) Interlocked.Increment(ref viaState);
            var lvl = DungeonFactory.Level(cfg, party.Length, new Rng(9000 + i));
            if (DungeonRun.Play(party, cfg, lvl, policy, new Rng(11000 + i)).Completed) Interlocked.Increment(ref viaRun);
        });
        double a = viaState / (double)runs, b = viaRun / (double)runs;
        Assert.True(Math.Abs(a - b) < 0.09, $"state {a:P1} vs run {b:P1}");
    }
}

public class DungeonStateSlow2Tests
{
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
}

public class DungeonStateSlow3Tests
{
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
}

public class DungeonStateSlow4Tests
{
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
}

public class DungeonStateSlow5Tests
{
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
}
