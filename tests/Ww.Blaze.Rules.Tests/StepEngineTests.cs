using System.IO;
using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

public class StepEngineTests
{
    private static Encounter Fresh(int seed, int level = 5, string[]? party = null, int monsters = 2, int pool = 3, RulesConfig? rules = null, bool record = true)
    {
        rules ??= new RulesConfig { DiagonalExtra = 0, SpeedShift = 0, RangeScale = 1 };
        var heroes = DungeonFactory.Party(rules, level, party ?? ["fighter", "mage", "rogue", "cleric"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var foes = Enumerable.Range(0, monsters).Select(i => DungeonFactory.Monster(rules, level, i % 4)).ToArray();
        var e = Encounter.Create(seed, new FightSetup(heroes, foes, rules, null, pool > 0 ? new SurgeBudget { Left = pool } : null));
        e.RecordEvents = record;
        return e;
    }

    private static bool[] FoesOf(Encounter e, Combatant hero)
    {
        var blocked = new bool[e.Map.Size * e.Map.Size];
        foreach (var c in e.Combatants) if (c.Alive && c.IsHero != hero.IsHero) blocked[e.Map.Index(c.Pos)] = true;
        return blocked;
    }

    [Test]
    public async Task A_hero_turn_waits_for_a_command_and_monsters_play_inside_apply()
    {
        var e = Fresh(1);
        var first = e.CurrentActor;
        await Assert.That(first).IsNotNull();
        await Assert.That(first!.IsHero).IsTrue();
        await Assert.That(e.IsOver).IsFalse();
        await Assert.That(e.CurrentActor).IsEqualTo(first);                 // asking does not advance anything

        var r = e.Apply(new EndTurnCommand());
        await Assert.That(r.Ok).IsTrue();
        await Assert.That(r.Events.Any(ev => ev is TurnEnded te && te.Unit == first.Index)).IsTrue();
        // after the end of the turn the next hero waits, and every monster in between has played its whole turn
        await Assert.That(e.IsOver || e.CurrentActor!.IsHero).IsTrue();
        foreach (var t in r.Events.OfType<TurnStarted>().Where(t => !e.Combatants[t.Unit].IsHero)) await Assert.That(r.Events.Any(ev => ev is TurnEnded te && te.Unit == t.Unit)).IsTrue();
    }

    [Test]
    public async Task Bad_moves_are_refused_and_change_nothing()
    {
        var e = Fresh(2);
        var hero = e.CurrentActor!;
        var start = hero.Pos;
        int before = e.Events.Count;

        await Assert.That(e.Apply(new MoveCommand([])).Refusal).IsEqualTo(Refusal.BadPath);
        await Assert.That(e.Apply(new MoveCommand([new Pos(start.X + 5, start.Y + 5)])).Refusal).IsEqualTo(Refusal.BadPath);   // not a step
        var other = e.Combatants.First(c => c != hero && c.IsHero);
        // a step onto a creature is refused when it is the last square
        var onto = e.Combatants.First(c => c != hero && c.Alive && c.Pos.DistanceTo(start) == 1 && e.Map.StepCost(start, c.Pos) is not null && !c.IsHero == false).Pos;
        await Assert.That(e.Apply(new MoveCommand([onto])).Refusal).IsEqualTo(Refusal.BadPath);

        // a path that costs more than the speed
        var costs = e.Map.MoveCosts(start, 99, FoesOf(e, hero));
        int far = Enumerable.Range(0, costs.Length).First(i => costs[i] > hero.Speed && costs[i] < int.MaxValue && !e.Combatants.Any(c => c.Alive && c.Pos == e.Map.At(i)));
        var path = e.Map.PathTo(start, e.Map.At(far), 99, FoesOf(e, hero))!;
        await Assert.That(e.Apply(new MoveCommand(path)).Refusal).IsEqualTo(Refusal.TooFar);

        await Assert.That(hero.Pos).IsEqualTo(start);
        await Assert.That(e.Events.Count).IsEqualTo(before);
        await Assert.That(e.CurrentActor).IsSameReferenceAs(hero);
        await Assert.That(other).IsNotNull();
    }

    [Test]
    public async Task A_legal_walk_costs_speed_and_cannot_be_repeated_beyond_it()
    {
        var e = Fresh(3);
        var hero = e.CurrentActor!;
        var start = hero.Pos;
        var costs = e.Map.MoveCosts(start, hero.Speed, FoesOf(e, hero));
        int target = Enumerable.Range(0, costs.Length).First(i => costs[i] == hero.Speed && !e.Combatants.Any(c => c.Alive && c.Pos == e.Map.At(i)));
        var path = e.Map.PathTo(start, e.Map.At(target), hero.Speed, FoesOf(e, hero))!;

        var r = e.Apply(new MoveCommand(path));
        await Assert.That(r.Ok).IsTrue();
        var moved = await Assert.That(r.Events.OfType<UnitMoved>()).HasSingleItem();
        await Assert.That(moved.Cost).IsEqualTo(hero.Speed);
        await Assert.That(moved.Path).IsEqualTo(path);
        await Assert.That(moved.Kind).IsEqualTo("walk");
        await Assert.That(hero.Pos).IsEqualTo(path[^1]);
        await Assert.That(e.TurnInfo!.SpeedLeft).IsEqualTo(0);

        var here = hero.Pos;
        var next = Enumerable.Range(-1, 3).SelectMany(dx => Enumerable.Range(-1, 3).Select(dy => new Pos(here.X + dx, here.Y + dy)))
            .First(p => p != here && e.Map.StepCost(here, p) is not null && !e.Combatants.Any(c => c.Alive && c.Pos == p));
        await Assert.That(e.Apply(new MoveCommand([next])).Refusal).IsEqualTo(Refusal.TooFar);          // one more step: no speed left
    }

    private static List<Pos> WalkTo(Encounter e, Combatant hero, int cost)
    {
        var foes = FoesOf(e, hero);
        var costs = e.Map.MoveCosts(hero.Pos, cost, foes);
        int target = Enumerable.Range(0, costs.Length).First(i => costs[i] == cost && !e.Combatants.Any(c => c.Alive && c.Pos == e.Map.At(i)));
        return e.Map.PathTo(hero.Pos, e.Map.At(target), cost, foes)!;
    }

    [Test]
    public async Task A_dash_spends_the_standard_action_for_a_whole_speed_more()
    {
        var e = Fresh(3);
        var hero = e.CurrentActor!;
        int speed = hero.Speed;
        await Assert.That(e.Apply(new MoveCommand(WalkTo(e, hero, speed))).Ok).IsTrue();              // the plain move: all of the speed
        await Assert.That(e.TurnInfo!.SpeedLeft).IsEqualTo(0);
        await Assert.That(e.GetLegalActions()!.CanDash).IsTrue();

        var preview = e.PreviewMove(dash: true)!;
        await Assert.That(preview.Budget).IsEqualTo(speed);                                           // nothing left plus a whole speed
        await Assert.That(e.PreviewMove()!.Budget).IsEqualTo(0);

        var r = e.Apply(new MoveCommand(WalkTo(e, hero, speed), Dash: true));
        await Assert.That(r.Ok).IsTrue();
        await Assert.That((r.Events.OfType<UnitMoved>()).Single().Kind).IsEqualTo("dash");
        await Assert.That(e.TurnInfo!.StandardUsed).IsTrue();
        await Assert.That(e.GetLegalActions()!.CanDash).IsFalse();
        foreach (var p in e.GetLegalActions()!.Powers.Where(p => !p.Minor)) await Assert.That(p.Usable).IsFalse();     // no attack after the dash
        await Assert.That(e.GetLegalActions()!.CanSurge).IsFalse();
    }

    [Test]
    public async Task A_dash_adds_to_the_speed_left_and_is_allowed_once_and_before_the_standard_action_only()
    {
        var e = Fresh(3);
        var hero = e.CurrentActor!;
        int speed = hero.Speed;
        await Assert.That(e.Apply(new MoveCommand(WalkTo(e, hero, 2))).Ok).IsTrue();                  // part of the speed
        await Assert.That(e.PreviewMove(dash: true)!.Budget).IsEqualTo(speed + (speed - 2));
        await Assert.That(e.Apply(new MoveCommand(WalkTo(e, hero, speed))).Refusal).IsEqualTo(Refusal.TooFar);              // without the dash it is too far
        await Assert.That(e.Apply(new MoveCommand(WalkTo(e, hero, speed), Dash: true)).Ok).IsTrue();
        await Assert.That(e.Apply(new MoveCommand(WalkTo(e, hero, 1), Dash: true)).Refusal).IsEqualTo(Refusal.ActionSpent); // once per turn
        await Assert.That(e.Apply(new MoveCommand(WalkTo(e, hero, 1))).Ok).IsTrue();                  // the speed that is left can still be walked

        // an attack first: no dash
        var f = Fresh(5);
        var h = f.CurrentActor!;
        var legal = f.GetLegalActions()!;
        await Assert.That(legal.CanDash).IsTrue();
        if (f.Apply(f.BotCommand()!) is { Ok: true })
        {
            while (f.CurrentActor == h && !f.TurnInfo!.StandardUsed && !f.IsOver) f.Apply(f.BotCommand()!);
            if (f.CurrentActor == h && f.TurnInfo!.StandardUsed)
            {
                await Assert.That(f.GetLegalActions()!.CanDash).IsFalse();
                await Assert.That(f.Apply(new MoveCommand(WalkTo(f, h, 1), Dash: true)).Refusal).IsEqualTo(Refusal.ActionSpent);
            }
        }
    }

    [Test]
    public async Task A_save_penalty_makes_a_status_harder_to_shake_off()
    {
        var e = Fresh(3);
        var hero = e.CurrentActor!;
        var foe = e.Combatants.First(c => !c.IsHero);
        var rng = new Rng(7);
        hero.ApplyStatus(Status.Dazed, foe, false, savePenalty: 20);              // no d20 minus 20 reaches the save
        for (int i = 0; i < 100; i++) hero.SaveAgainstStatuses(rng);
        await Assert.That(hero.HasStatus(Status.Dazed)).IsTrue();

        hero.ApplyStatus(Status.Slowed, foe, false);                               // without a penalty it ends within a few saves
        for (int i = 0; i < 100; i++) hero.SaveAgainstStatuses(rng);
        await Assert.That(hero.HasStatus(Status.Slowed)).IsFalse();
    }

    [Test]
    public async Task A_dazed_hero_cannot_dash_after_a_move()
    {
        var e = Fresh(3);
        var hero = e.CurrentActor!;
        hero.ApplyStatus(Status.Dazed, e.Combatants.First(c => !c.IsHero), false, brief: false);
        await Assert.That(e.GetLegalActions()!.CanDash).IsTrue();                                     // a dash is a move that uses the standard action
        await Assert.That(e.Apply(new MoveCommand(WalkTo(e, hero, 1))).Ok).IsTrue();
        await Assert.That(e.GetLegalActions()!.CanDash).IsFalse();                                    // dazed: a move or a standard action, not both
        await Assert.That(e.Apply(new MoveCommand(WalkTo(e, hero, 1), Dash: true)).Refusal).IsEqualTo(Refusal.Dazed);
    }

    [Test]
    public async Task An_attack_rolls_with_explain_data_that_adds_up()
    {
        // play bot commands until the first attack of a hero, then check what the events say
        var e = Fresh(4);
        PowerUsed? used = null;
        AttackRolled? roll = null;
        while (!e.IsOver && roll is null)
        {
            var r = e.Apply(e.BotCommand()!);
            await Assert.That(r.Ok).IsTrue();
            used ??= r.Events.OfType<PowerUsed>().FirstOrDefault(p => e.Combatants[p.Unit].IsHero);
            roll = r.Events.OfType<AttackRolled>().FirstOrDefault(a => e.Combatants[a.Unit].IsHero);
        }
        await Assert.That(used).IsNotNull();
        await Assert.That(roll).IsNotNull();
        await Assert.That(roll!.D20).IsBetween(1,20);
        await Assert.That(roll.BonusParts.Sum(p => p.Value)).IsEqualTo(roll.AttackBonus);
        await Assert.That(roll.DefenseParts.Sum(p => p.Value)).IsEqualTo(roll.Defense);
        await Assert.That(roll.BonusParts[0].Source).IsEqualTo("attack");
        bool shouldHit = roll.D20 == 20 || (roll.D20 != 1 && roll.D20 + roll.AttackBonus >= roll.Defense);
        await Assert.That(roll.Hit).IsEqualTo(shouldHit);
    }

    [Test]
    public async Task Every_attack_roll_and_damage_in_a_whole_fight_is_explained()
    {
        for (int seed = 0; seed < 30; seed++)
        {
            var e = Fresh(seed, level: 10, monsters: 3);
            e.Run();
            foreach (var a in e.Events.OfType<AttackRolled>())
            {
                await Assert.That(a.BonusParts.Sum(p => p.Value)).IsEqualTo(a.AttackBonus);
                await Assert.That(a.DefenseParts.Sum(p => p.Value)).IsEqualTo(a.Defense);
                if (a.Note is null) await Assert.That(a.Hit).IsEqualTo(a.D20 == 20 || (a.D20 != 1 && a.D20 + a.AttackBonus >= a.Defense));
            }
            foreach (var d in e.Events.OfType<DamageDealt>())
            {
                await Assert.That(d.Total >= 0).IsTrue();
                await Assert.That(d.Total <= d.Parts.Sum(p => p.Value) - d.Resisted || d.Parts.Sum(p => p.Value) < d.Resisted).IsTrue();
            }
        }
    }

    [Test]
    public async Task An_aura_shows_up_in_the_bonus_parts()
    {
        bool found = false;
        for (int seed = 0; seed < 20 && !found; seed++)
        {
            var e = Fresh(seed, party: ["fighter:human:ally", "mage:human:ally", "rogue:human:ally", "cleric:human:ally"]);
            e.Run();
            found = e.Events.OfType<AttackRolled>().Any(a => e.Combatants[a.Unit].IsHero && a.BonusParts.Any(p => p.Source == "Rally" && p.Value == 2));
        }
        await Assert.That(found).IsTrue();
    }

    [Test]
    public async Task An_attack_power_is_checked_before_it_is_used()
    {
        var e = Fresh(5);
        var hero = e.CurrentActor!;
        var foe = e.Combatants.First(c => !c.IsHero);
        string attack = hero.Def.Attacks.First(a => a.IsBasic).Id;

        await Assert.That(e.Apply(new UsePowerCommand("nope", foe.Index)).Refusal).IsEqualTo(Refusal.UnknownPower);
        await Assert.That(e.Apply(new UsePowerCommand(attack)).Refusal).IsEqualTo(Refusal.BadTarget);                               // no target
        await Assert.That(e.Apply(new UsePowerCommand(attack, e.Combatants.First(c => c.IsHero && c != hero).Index)).Refusal).IsEqualTo(Refusal.BadTarget);  // an ally
        await Assert.That(e.Apply(new UsePowerCommand(attack, foe.Index, Mastery: true)).Refusal).IsEqualTo(Refusal.NotAllowed);   // no Spell Mastery
        if (hero.Pos.DistanceTo(foe.Pos) > Math.Max(hero.Def.Reach, hero.Def.Attacks.First(a => a.IsBasic).Range ?? 0))
            await Assert.That(e.Apply(new UsePowerCommand(attack, foe.Index)).Refusal).IsEqualTo(Refusal.TooFar);
        await Assert.That(e.Events.OfType<PowerUsed>()).IsEmpty();
    }

    [Test]
    public async Task One_standard_action_per_turn_and_an_encounter_power_once_per_fight()
    {
        // walk next to a foe with the bot's own plan, attack with the standard action, then try a second one
        for (int seed = 0; seed < 40; seed++)
        {
            var e = Fresh(seed, monsters: 1);
            var hero = e.CurrentActor!;
            while (true)
            {
                var cmd = e.BotCommand()!;
                var r = e.Apply(cmd);
                await Assert.That(r.Ok).IsTrue();
                if (cmd is UsePowerCommand used && ReferenceEquals(e.CurrentActor, hero))
                {
                    var again = e.Apply(new UsePowerCommand(used.AttackId, used.Target, used.Origin));
                    await Assert.That(again.Refusal is Refusal.ActionSpent or Refusal.PowerUsed).IsTrue();
                    return;
                }
                if (!ReferenceEquals(e.CurrentActor, hero)) break;
            }
        }
        Assert.Fail("no hero attacked in 40 fights");
    }

    [Test]
    public async Task A_surge_heals_a_part_of_max_hp_as_the_standard_action_once_per_hero()
    {
        var e = Fresh(6, pool: 2);
        var hero = e.CurrentActor!;
        hero.TakeDamage(hero.MaxHp / 2, null);
        int before = hero.Hp;

        var r = e.Apply(new UseSurgeCommand());
        await Assert.That(r.Ok).IsTrue();
        int amount = (int)Math.Ceiling(0.25 * hero.MaxHp);
        await Assert.That(hero.Hp).IsEqualTo(Math.Min(hero.MaxHp, before + amount));
        var used = await Assert.That(r.Events.OfType<SurgeUsed>()).HasSingleItem();
        await Assert.That((used.Unit, used.Target, used.Amount, used.PoolLeft, used.Action)).IsEqualTo((hero.Index, hero.Index, amount, 1, "standard"));
        await Assert.That(e.TurnInfo!.StandardUsed).IsTrue();

        await Assert.That(e.Apply(new UseSurgeCommand()).Refusal).IsEqualTo(Refusal.ActionSpent);
        await Assert.That(e.Apply(new UsePowerCommand(hero.Def.Attacks[0].Id, e.Combatants.First(c => !c.IsHero).Index)).Refusal).IsEqualTo(Refusal.ActionSpent);   // the surge was the standard action
    }

    [Test]
    public async Task A_surge_needs_a_pool_a_wound_and_the_rule()
    {
        var none = Fresh(7, pool: 0);
        none.CurrentActor!.TakeDamage(5, null);
        await Assert.That(none.Apply(new UseSurgeCommand()).Refusal).IsEqualTo(Refusal.NoSurge);

        var off = Fresh(7, rules: new RulesConfig { WindMode = "off" });
        off.CurrentActor!.TakeDamage(5, null);
        await Assert.That(off.Apply(new UseSurgeCommand()).Refusal).IsEqualTo(Refusal.NoSurge);

        var full = Fresh(7);
        await Assert.That(full.Apply(new UseSurgeCommand()).Refusal).IsEqualTo(Refusal.NotAllowed);                    // nothing to heal
        await Assert.That(full.Apply(new UseSurgeCommand(Revive: 1)).Refusal).IsEqualTo(Refusal.NotAllowed);           // no revive in a fight (decided 2026-11-20)
    }

    [Test]
    public async Task Statuses_come_and_go_with_events()
    {
        int applied = 0, ended = 0;
        for (int seed = 0; seed < 25; seed++)
        {
            var e = Fresh(seed, level: 10, party: ["wizard", "scout", "bard", "duelist"], monsters: 3);
            e.Run();
            foreach (var a in e.Events.OfType<StatusApplied>())
            {
                applied++;
                await Assert.That(Enum.IsDefined(Enum.Parse<Status>(a.Status))).IsTrue();
                await Assert.That(!e.Combatants[a.Source!.Value].IsHero).IsEqualTo(e.Combatants[a.Unit].IsHero);   // the other side did it
            }
            ended += e.Events.OfType<StatusEnded>().Count();
        }
        await Assert.That(applied > 20).IsTrue().Because($"statuses applied: {applied}");
        await Assert.That(ended > 0).IsTrue();
    }

    [Test]
    public async Task The_fight_ends_with_one_event_and_then_refuses_commands()
    {
        var e = Fresh(8);
        var result = e.Run();
        await Assert.That(e.IsOver).IsTrue();
        await Assert.That(e.FightOutcome).IsEqualTo(result.Outcome);
        await Assert.That(e.CurrentActor).IsNull();
        await Assert.That(e.BotCommand()).IsNull();
        await Assert.That(e.Apply(new EndTurnCommand()).Refusal).IsEqualTo(Refusal.FightOver);

        var ended = await Assert.That(e.Events.OfType<FightEnded>()).HasSingleItem();
        await Assert.That(ended).IsSameReferenceAs(e.Events[^1]);
        await Assert.That(ended.Rounds).IsEqualTo(result.Rounds);
        await Assert.That(e.Events[0]).IsTypeOf<FightStarted>();
        await Assert.That(e.Events.Select(x => x.Seq)).IsEquivalentTo(Enumerable.Range(0, e.Events.Count), CollectionOrdering.Matching);
        await Assert.That(((FightStarted)e.Events[0]).Units.Count).IsEqualTo(e.Combatants.Count);
    }

    [Test]
    public async Task The_same_seed_gives_the_same_events_and_recording_changes_nothing()
    {
        string Log(Encounter e) => string.Join("\n", e.Events.Select(x => x.ToString()));
        var a = Fresh(9); a.Run();
        var b = Fresh(9); b.Run();
        await Assert.That(Log(b)).IsEqualTo(Log(a));

        var quiet = Fresh(9, record: false);
        quiet.Run();
        await Assert.That(quiet.Events).IsEmpty();
        await Assert.That(quiet.Combatants.Select(c => (c.Hp, c.Pos))).IsEquivalentTo(a.Combatants.Select(c => (c.Hp, c.Pos)), CollectionOrdering.Matching);
    }

    [Test]
    public void Events_cannot_be_switched_on_after_the_start()
    {
        var e = Fresh(10, record: false);
        _ = e.CurrentActor;
        Assert.Throws<InvalidOperationException>(() => e.RecordEvents = true);
    }

    [Test]
    public async Task Recording_events_does_not_change_the_fights_of_the_golden_set()
    {
        var golden = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "golden", "fights.txt"));
        for (int n = 0; n < 300; n++)
            await Assert.That(golden[n] == FightScenarios.Play(n, recordEvents: true)).IsTrue().Because($"fight {n}");
    }
}