using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

/// <summary>M2.5: reactions asked of the player. The engine parks inside a monster's action, waits for React or Decline, and goes on.</summary>
public class ReactionTests
{
    private static Encounter Fight(int seed, bool ask, int monsters = 3, int actions = 1, int level = 5)
    {
        var rules = new RulesConfig();
        var heroes = DungeonFactory.Party(rules, level, ["duelist", "assassin", "sorcerer", "cleric"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var foes = Enumerable.Range(0, monsters).Select(i => DungeonFactory.Monster(rules, level, i % 4) with { Actions = actions }).ToArray();
        var e = Encounter.Create(seed, new FightSetup(heroes, foes, rules, null, new SurgeBudget { Left = 3 }));
        e.RecordEvents = true;
        e.HeroReactions = ask ? HeroReactionMode.Ask : HeroReactionMode.Automatic;
        return e;
    }

    /// <summary>Plays to the end; the hero bot plays the turns, <paramref name="answer"/> decides every prompt.</summary>
    private static void Drive(Encounter e, Func<ReactionPrompt, bool> answer, Action<ReactionPrompt>? seen = null)
    {
        for (int step = 0; !e.IsOver; step++)
        {
            Assert.True(step < 20000, "the fight does not end");
            Command cmd;
            if (e.PendingReaction is { } p)
            {
                seen?.Invoke(p);
                cmd = answer(p) ? new ReactCommand(p.Reactor, p.ReactionId) : new DeclineCommand();
            }
            else cmd = e.BotCommand()!;
            var r = e.Apply(cmd);
            Assert.True(r.Ok, $"{cmd} refused: {r.Refusal} {r.Detail}");
        }
    }

    [Fact]
    public void Taking_every_prompt_plays_exactly_the_automatic_fight()
    {
        int prompts = 0;
        for (int seed = 1; seed <= 80; seed++)
        {
            var auto = Fight(seed, ask: false);
            auto.Run();
            using var ask = Fight(seed, ask: true);
            Drive(ask, _ => true, _ => prompts++);

            Assert.Equal(auto.FightOutcome, ask.FightOutcome);
            Assert.Equal(auto.Round, ask.Round);
            Assert.Equal(auto.Combatants.Select(c => c.Hp), ask.Combatants.Select(c => c.Hp));
            Assert.Equal(auto.Combatants.Select(c => c.Pos), ask.Combatants.Select(c => c.Pos));
            Assert.Equal(auto.Events.Count, ask.Events.Count(ev => ev is not (ReactionOffered or ReactionAnswered)));
        }
        Assert.True(prompts > 10, "the sample fights should offer reactions");
    }

    [Fact]
    public void A_monsters_action_stops_at_the_prompt_and_only_an_answer_goes_on()
    {
        for (int seed = 1; seed <= 100; seed++)
        {
            using var e = Fight(seed, ask: true);
            while (!e.IsOver && e.PendingReaction is null) Assert.True(e.Apply(e.BotCommand()!).Ok);
            if (e.PendingReaction is not { } p || e.CurrentActor is not null) continue;   // want a prompt in the middle of a monster's turn

            Assert.Equal(p, e.PendingReaction);                                // asking again shows the same prompt (a reconnect)
            Assert.True(e.Combatants[p.Reactor].IsHero);
            int events = e.Events.Count;
            Assert.Equal(Refusal.ReactionPending, e.Apply(new EndTurnCommand()).Refusal);
            Assert.Equal(Refusal.BadTarget, e.Apply(new ReactCommand(p.Reactor, "no-such-reaction")).Refusal);
            Assert.Equal(events, e.Events.Count);                              // refusals change nothing
            Assert.Equal(p, e.PendingReaction);

            var r = e.Apply(new ReactCommand(p.Reactor, p.ReactionId));
            Assert.True(r.Ok);
            Assert.Contains(r.Events, ev => ev is ReactionAnswered { Taken: true } a && a.Reactor == p.Reactor);
            Assert.NotEqual(p, e.PendingReaction);
            Assert.Equal(Refusal.NoReactionPending, e.PendingReaction is null ? e.Apply(new DeclineCommand()).Refusal : Refusal.NoReactionPending);
            return;
        }
        Assert.Fail("no seed paused inside a monster's turn");
    }

    [Fact]
    public void A_declined_reaction_is_not_spent_and_the_fight_goes_on()
    {
        using var e = Fight(3, ask: true);
        int declined = 0;
        Drive(e, _ => false, _ => declined++);
        Assert.True(e.IsOver);
        Assert.Equal(declined, e.Events.OfType<ReactionAnswered>().Count(a => !a.Taken));
        Assert.DoesNotContain(e.Events, ev => ev is ReactionAnswered { Taken: true });
        Assert.DoesNotContain(e.Events, ev => ev is Triggered t && t.Id is "slip-away" or "arcane-ward" or "warding-prayer" or "counterpoint");
    }

    [Fact]
    public void Two_heroes_that_can_react_to_one_attack_are_asked_one_after_the_other()
    {
        for (int seed = 1; seed <= 600; seed++)
        {
            using var e = Fight(seed, ask: true, monsters: 4);
            var offered = new List<ReactionPrompt>();
            bool secondTaken = false;
            Drive(e, p =>
            {
                var prev = offered.LastOrDefault();
                bool sameAttack = prev is not null && prev.Attacker == p.Attacker && prev.Target == p.Target && prev.AttackId == p.AttackId && prev.D20 == p.D20 && prev.Trigger == "attack";
                offered.Add(p);
                if (sameAttack && prev!.Reactor != p.Reactor) { secondTaken = true; return true; }   // the first hero declined, the second one takes it
                return false;
            });
            if (!secondTaken) continue;

            var events = e.Events.ToList();
            int i = events.FindIndex(ev => ev is ReactionAnswered { Taken: true });
            Assert.True(i >= 0);
            var taken = (ReactionAnswered)events[i];
            Assert.Contains(events.Skip(i), ev => ev is AttackRolled { Note: "deflected" } || ev is Triggered || ev is DamageDealt || ev is AttackRolled);
            Assert.Contains(events.Take(i).OfType<ReactionAnswered>(), a => !a.Taken && a.Reactor != taken.Reactor);
            return;
        }
        Assert.Fail("no sample fight offered two heroes a reaction to the same attack");
    }

    [Fact]
    public void A_boss_with_two_actions_can_prompt_in_both_and_each_hero_reacts_once_per_round()
    {
        bool twoInOneTurn = false;
        for (int seed = 1; seed <= 400 && !twoInOneTurn; seed++)
        {
            using var e = Fight(seed, ask: true, monsters: 2, actions: 2);
            var takenRounds = new HashSet<(int, int)>();
            Drive(e, _ => true);

            int round = 0;
            var inTurn = new List<int>();     // prompts in the monster's current turn
            int? monster = null;
            foreach (var ev in e.Events)
            {
                switch (ev)
                {
                    case RoundStarted rs: round = rs.Round; break;
                    case TurnStarted ts: inTurn.Clear(); monster = e.Combatants[ts.Unit].IsHero ? null : ts.Unit; break;
                    case ReactionOffered ro when monster is not null && ro.Prompt.ReactionId != "iron-counter": inTurn.Add(ro.Prompt.Reactor); break;
                    case ReactionAnswered { Taken: true } a when a.ReactionId != "iron-counter":
                        Assert.True(takenRounds.Add((a.Reactor, round)), $"hero {a.Reactor} reacted twice in round {round}");
                        break;
                    case TurnEnded: if (inTurn.Count >= 2) twoInOneTurn = true; inTurn.Clear(); break;
                }
            }
            // every attack of both actions has its prompt answered before the next one is rolled: the log keeps prompt and answer in pairs
            Assert.Equal(e.Events.OfType<ReactionOffered>().Count(), e.Events.OfType<ReactionAnswered>().Count());
        }
        Assert.True(twoInOneTurn, "a boss turn with two prompts (one per action) should occur in the sample");
    }

    [Fact]
    public void Reactions_stay_automatic_unless_asked_for()
    {
        var e = Fight(5, ask: false);
        e.Run();
        Assert.DoesNotContain(e.Events, ev => ev is ReactionOffered);
        Assert.Null(e.PendingReaction);
        Assert.Equal(Refusal.FightOver, e.Apply(new DeclineCommand()).Refusal);
        Assert.Throws<InvalidOperationException>(() => e.HeroReactions = HeroReactionMode.Ask);
    }

    [Fact]
    public void An_abandoned_fight_with_a_pending_prompt_can_be_disposed()
    {
        Encounter e = null!;
        for (int seed = 1; seed < 30; seed++)       // the first seed whose fight asks a hero within 400 steps
        {
            e = Fight(seed, ask: true);
            for (int i = 0; i < 400 && !e.IsOver && e.PendingReaction is null; i++) e.Apply(e.BotCommand()!);
            if (e.PendingReaction is not null) break;
            e.Dispose();
        }
        Assert.NotNull(e.PendingReaction);
        e.Dispose();
        e.Dispose();
    }
}
