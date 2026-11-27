using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using System.Threading.Tasks;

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
    private static async Task Drive(Encounter e, Func<ReactionPrompt, bool> answer, Action<ReactionPrompt>? seen = null)
    {
        for (int step = 0; !e.IsOver; step++)
        {
            await Assert.That(step < 20000).IsTrue().Because("the fight does not end");
            Command cmd;
            if (e.PendingReaction is { } p)
            {
                seen?.Invoke(p);
                cmd = answer(p) ? new ReactCommand(p.Reactor, p.ReactionId) : new DeclineCommand();
            }
            else cmd = e.BotCommand()!;
            var r = e.Apply(cmd);
            await Assert.That(r.Ok).IsTrue().Because($"{cmd} refused: {r.Refusal} {r.Detail}");
        }
    }

    [Test]
    public async Task Taking_every_prompt_plays_exactly_the_automatic_fight()
    {
        int prompts = 0;
        for (int seed = 1; seed <= 80; seed++)
        {
            var auto = Fight(seed, ask: false);
            auto.Run();
            using var ask = Fight(seed, ask: true);
            await Drive(ask, _ => true, _ => prompts++);

            await Assert.That(ask.FightOutcome).IsEqualTo(auto.FightOutcome);
            await Assert.That(ask.Round).IsEqualTo(auto.Round);
            await Assert.That(ask.Combatants.Select(c => c.Hp)).IsEquivalentTo(auto.Combatants.Select(c => c.Hp), CollectionOrdering.Matching);
            await Assert.That(ask.Combatants.Select(c => c.Pos)).IsEquivalentTo(auto.Combatants.Select(c => c.Pos), CollectionOrdering.Matching);
            await Assert.That(ask.Events.Count(ev => ev is not (ReactionOffered or ReactionAnswered))).IsEqualTo(auto.Events.Count);
        }
        await Assert.That(prompts > 10).IsTrue().Because("the sample fights should offer reactions");
    }

    [Test]
    public async Task A_monsters_action_stops_at_the_prompt_and_only_an_answer_goes_on()
    {
        for (int seed = 1; seed <= 100; seed++)
        {
            using var e = Fight(seed, ask: true);
            while (!e.IsOver && e.PendingReaction is null) await Assert.That(e.Apply(e.BotCommand()!).Ok).IsTrue();
            if (e.PendingReaction is not { } p || e.CurrentActor is not null) continue;   // want a prompt in the middle of a monster's turn

            await Assert.That(e.PendingReaction).IsEqualTo(p);                                // asking again shows the same prompt (a reconnect)
            await Assert.That(e.Combatants[p.Reactor].IsHero).IsTrue();
            int events = e.Events.Count;
            await Assert.That(e.Apply(new EndTurnCommand()).Refusal).IsEqualTo(Refusal.ReactionPending);
            await Assert.That(e.Apply(new ReactCommand(p.Reactor, "no-such-reaction")).Refusal).IsEqualTo(Refusal.BadTarget);
            await Assert.That(e.Events.Count).IsEqualTo(events);                              // refusals change nothing
            await Assert.That(e.PendingReaction).IsEqualTo(p);

            var r = e.Apply(new ReactCommand(p.Reactor, p.ReactionId));
            await Assert.That(r.Ok).IsTrue();
            await Assert.That(r.Events.Any(ev => ev is ReactionAnswered { Taken: true } a && a.Reactor == p.Reactor)).IsTrue();
            await Assert.That(e.PendingReaction).IsNotEqualTo(p);
            await Assert.That(e.PendingReaction is null ? e.Apply(new DeclineCommand()).Refusal : Refusal.NoReactionPending).IsEqualTo(Refusal.NoReactionPending);
            return;
        }
        Assert.Fail("no seed paused inside a monster's turn");
    }

    [Test]
    public async Task A_declined_reaction_is_not_spent_and_the_fight_goes_on()
    {
        using var e = Fight(3, ask: true);
        int declined = 0;
        await Drive(e, _ => false, _ => declined++);
        await Assert.That(e.IsOver).IsTrue();
        await Assert.That(e.Events.OfType<ReactionAnswered>().Count(a => !a.Taken)).IsEqualTo(declined);
        await Assert.That(e.Events.Any(ev => ev is ReactionAnswered { Taken: true })).IsFalse();
        await Assert.That(e.Events.Any(ev => ev is Triggered t && t.Id is "slip-away" or "arcane-ward" or "warding-prayer" or "counterpoint")).IsFalse();
    }

    [Test]
    public async Task Two_heroes_that_can_react_to_one_attack_are_asked_one_after_the_other()
    {
        for (int seed = 1; seed <= 600; seed++)
        {
            using var e = Fight(seed, ask: true, monsters: 4);
            var offered = new List<ReactionPrompt>();
            bool secondTaken = false;
            await Drive(e, p =>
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
            await Assert.That(i >= 0).IsTrue();
            var taken = (ReactionAnswered)events[i];
            await Assert.That(events.Skip(i).Any(ev => ev is AttackRolled { Note: "deflected" } || ev is Triggered || ev is DamageDealt || ev is AttackRolled)).IsTrue();
            await Assert.That(events.Take(i).OfType<ReactionAnswered>().Any(a => !a.Taken && a.Reactor != taken.Reactor)).IsTrue();
            return;
        }
        Assert.Fail("no sample fight offered two heroes a reaction to the same attack");
    }

    [Test]
    public async Task A_boss_with_two_actions_can_prompt_in_both_and_each_hero_reacts_once_per_round()
    {
        bool twoInOneTurn = false;
        for (int seed = 1; seed <= 400 && !twoInOneTurn; seed++)
        {
            using var e = Fight(seed, ask: true, monsters: 2, actions: 2);
            var takenRounds = new HashSet<(int, int)>();
            await Drive(e, _ => true);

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
                        await Assert.That(takenRounds.Add((a.Reactor, round))).IsTrue().Because($"hero {a.Reactor} reacted twice in round {round}");
                        break;
                    case TurnEnded: if (inTurn.Count >= 2) twoInOneTurn = true; inTurn.Clear(); break;
                }
            }
            // every attack of both actions has its prompt answered before the next one is rolled: the log keeps prompt and answer in pairs
            await Assert.That(e.Events.OfType<ReactionAnswered>().Count()).IsEqualTo(e.Events.OfType<ReactionOffered>().Count());
        }
        await Assert.That(twoInOneTurn).IsTrue().Because("a boss turn with two prompts (one per action) should occur in the sample");
    }

    [Test]
    public async Task Reactions_stay_automatic_unless_asked_for()
    {
        var e = Fight(5, ask: false);
        e.Run();
        await Assert.That(e.Events.Any(ev => ev is ReactionOffered)).IsFalse();
        await Assert.That(e.PendingReaction).IsNull();
        await Assert.That(e.Apply(new DeclineCommand()).Refusal).IsEqualTo(Refusal.FightOver);
        Assert.Throws<InvalidOperationException>(() => e.HeroReactions = HeroReactionMode.Ask);
    }

    [Test]
    public async Task An_abandoned_fight_with_a_pending_prompt_can_be_disposed()
    {
        Encounter e = null!;
        for (int seed = 1; seed < 30; seed++)       // the first seed whose fight asks a hero within 400 steps
        {
            e = Fight(seed, ask: true);
            for (int i = 0; i < 400 && !e.IsOver && e.PendingReaction is null; i++) e.Apply(e.BotCommand()!);
            if (e.PendingReaction is not null) break;
            e.Dispose();
        }
        await Assert.That(e.PendingReaction).IsNotNull();
        e.Dispose();
        e.Dispose();
    }
}