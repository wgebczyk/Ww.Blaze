using Ww.Blaze.Content;
using static Ww.Blaze.Rules.Tests.DungeonStateTests;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

// The slow dungeon-state tests, one class each: xUnit runs the tests of a class one after another and different classes at the same time,
// so these run side by side instead of adding up (the helpers are the ones of DungeonStateTests).

[Category("Slow")]
public class DungeonStateSlow1Tests
{
    /// <summary>The state machine plays the same game as <see cref="DungeonRun.Play"/>: the completion rate on laid-out maps matches the simulator's for the same settings.</summary>
    [Test]
    [Arguments(10, 6)]
    [Arguments(10, 8)]
    [Arguments(20, 6)]
    public async Task Completion_rate_matches_the_simulator_policy_runner(int level, int clear)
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
        await Assert.That(Math.Abs(a - b) < 0.09).IsTrue().Because($"state {a:P1} vs run {b:P1}");
    }
}

[Category("Slow")]
public class DungeonStateSlow2Tests
{
    [Test]
    public async Task New_wounds_and_the_boss_reward_are_tracked_for_the_result_and_survive_a_checkpoint()
    {
        var (party, cfg) = Setup(5);
        bool sawBoss = false, sawWounds = false;
        for (long seed = 500; seed < 560; seed++)
        {
            var s = DungeonState.Start(party, cfg, seed, startWounds: [1, 0, 0, 0]);
            var res = DungeonBot.Play(s, new DungeonPolicy("rush", 6));
            await Assert.That(Enumerable.Range(0, s.PartySize).Sum(s.NewWounds)).IsEqualTo(res.WoundsGained);
            await Assert.That(1 + res.WoundsGained).IsEqualTo(Enumerable.Range(0, s.PartySize).Sum(s.Wounds));
            sawWounds |= res.WoundsGained > 0;
            if (res.End == EndState.Completed)
            {
                sawBoss = true;
                await Assert.That(s.BossLoot).IsEqualTo(Money.Of(s.Map.Boss.Content!.Cost * 3.0));
                await Assert.That(s.Map.FightRooms.Where(r => s.IsCleared(r.Id)).Sum(r => Money.Of(r.Content!.Cost))).IsEqualTo(res.Reward - s.BossLoot);
            }
            else await Assert.That(s.BossLoot).IsEqualTo(0);
            await Assert.That(s.LastFightRoom).IsNotNull();
            var back = DungeonState.Restore(party, cfg, s.Checkpoint);
            await Assert.That(Enumerable.Range(0, s.PartySize).Select(back.NewWounds)).IsEquivalentTo(Enumerable.Range(0, s.PartySize).Select(s.NewWounds), CollectionOrdering.Matching);
            await Assert.That(back.BossLoot).IsEqualTo(s.BossLoot);
            await Assert.That(back.Essence).IsEqualTo(s.Essence);                      // essence survives a checkpoint
            await Assert.That(back.BossEssence).IsEqualTo(s.BossEssence);
            await Assert.That(back.LastFightRoom!.Id).IsEqualTo(s.LastFightRoom!.Id);
            await Assert.That(back.VisitFee).IsEqualTo(s.VisitFee);
        }
        await Assert.That(sawBoss && sawWounds).IsTrue();
    }
}

[Category("Slow")]
public class DungeonStateSlow3Tests
{
    [Test]
    public async Task Boss_door_is_open_by_the_time_the_boss_is_next_door()
    {
        // The map guarantees six fights on every path to the boss, so a party that reaches the boss's neighbour has cleared six rooms
        // (or the fights on the way were lost). The bot walks there by the shortest way.
        int reached = 0; string log = "";
        for (long seed = 0; seed < 30; seed++)
        {
            var s = Start(seed);
            while (s.Phase != DungeonPhase.Over && !s.Map.Neighbours(s.Here).Any(r => r.Kind == RoomKind.Boss))
            {
                if (s.Phase == DungeonPhase.Fight) { await FinishFight(s); continue; }
                s.SpendAll();
                var step = StepToBoss(s);
                var go = s.Apply(new MoveToRoom(step)); if (!go.Ok) { log += $" [{seed}:{go.Refusal} {go.Detail}]"; s.Abandon(); break; }
            }
            if (s.Phase == DungeonPhase.Fight) await FinishFight(s);   // the party is standing in the room next to the boss, still fighting for it
            if (s.Phase == DungeonPhase.Map)
            {
                reached++;
                await Assert.That(s.BossDoorOpen).IsTrue().Because($"seed {seed}: {s.RoomsCleared} cleared");
            }
        }
        await Assert.That(reached > 10).IsTrue().Because($"reached {reached} of 30{log}");
    }
}

[Category("Slow")]
public class DungeonStateSlow4Tests
{
    [Test]
    public async Task A_dropped_hero_gains_one_wound_and_loses_a_tenth_of_base_hp()
    {
        int checkedWounds = 0;
        var (party, _) = Setup(5);
        for (long seed = 300; seed < 340; seed++)
        {
            var s = Start(seed, level: 5);
            DungeonBot.Play(s, new DungeonPolicy("rush", 6));
            for (int i = 0; i < s.PartySize; i++)
            {
                await Assert.That(s.Wounds(i)).IsBetween(0,s.Config.WoundCap);
                if (s.Wounds(i) > 0)
                {
                    await Assert.That(s.MaxHp(i)).IsEqualTo((int)Math.Round(party[i].HitPoints * (1 - 0.1 * s.Wounds(i))));
                    checkedWounds++;
                }
            }
        }
        await Assert.That(checkedWounds > 0).IsTrue().Because("no hero gained a Wound in 40 levels at level 5");
    }
}

[Category("Slow")]
public class DungeonStateSlow5Tests
{
    [Test]
    public async Task Bot_levels_end_in_a_result_with_consistent_figures()
    {
        int completed = 0;
        for (long seed = 0; seed < 40; seed++)
        {
            var s = Start(seed);
            var res = DungeonBot.Play(s, new DungeonPolicy("rush", 6));
            await Assert.That(s.Phase).IsEqualTo(DungeonPhase.Over);
            await Assert.That(res.RoomsCleared).IsBetween(0,10);
            await Assert.That(s.Pool).IsBetween(0,s.PoolMax);
            if (res.End == EndState.Completed)
            {
                completed++;
                await Assert.That(res.RoomsCleared >= 6).IsTrue();
                await Assert.That(res.BossReached).IsTrue();
                await Assert.That(s.KeptLoot).IsEqualTo(res.Reward);
                double factor = s.Config.FinalBoss ? s.Config.FinalBossRewardFactor : s.Config.BossRewardFactor;
                await Assert.That(s.BossEssence > 0).IsTrue();
                await Assert.That(s.BossEssence).IsEqualTo(s.BossLoot / Money.Of(factor) * 5 / 4);              // the boss gives five times a creature's share
                await Assert.That(s.Essence).IsEqualTo((res.Reward - s.BossLoot) / 4 + s.BossEssence);
                await Assert.That(s.KeptEssence).IsEqualTo(Math.Round(s.Essence, MidpointRounding.AwayFromZero));
            }
            else
            {
                await Assert.That(s.KeptLoot).IsEqualTo(res.Reward / 2);
                await Assert.That(s.BossEssence).IsEqualTo(0);
                await Assert.That(s.KeptEssence).IsEqualTo(Math.Round(s.Essence / 2, MidpointRounding.AwayFromZero));
            }
        }
        await Assert.That(completed > 20).IsTrue().Because($"only {completed} of 40 completed");
    }
}