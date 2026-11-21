using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

public class StepEngineTests
{
    private static Encounter Fresh(int seed, int level = 5, string[]? party = null, int monsters = 2, int pool = 3, RulesConfig? rules = null, bool record = true)
    {
        rules ??= new RulesConfig();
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

    [Fact]
    public void A_hero_turn_waits_for_a_command_and_monsters_play_inside_apply()
    {
        var e = Fresh(1);
        var first = e.CurrentActor;
        Assert.NotNull(first);
        Assert.True(first!.IsHero);
        Assert.False(e.IsOver);
        Assert.Equal(first, e.CurrentActor);                 // asking does not advance anything

        var r = e.Apply(new EndTurnCommand());
        Assert.True(r.Ok);
        Assert.Contains(r.Events, ev => ev is TurnEnded te && te.Unit == first.Index);
        // after the end of the turn the next hero waits, and every monster in between has played its whole turn
        Assert.True(e.IsOver || e.CurrentActor!.IsHero);
        Assert.All(r.Events.OfType<TurnStarted>().Where(t => !e.Combatants[t.Unit].IsHero), t => Assert.Contains(r.Events, ev => ev is TurnEnded te && te.Unit == t.Unit));
    }

    [Fact]
    public void Bad_moves_are_refused_and_change_nothing()
    {
        var e = Fresh(2);
        var hero = e.CurrentActor!;
        var start = hero.Pos;
        int before = e.Events.Count;

        Assert.Equal(Refusal.BadPath, e.Apply(new MoveCommand([])).Refusal);
        Assert.Equal(Refusal.BadPath, e.Apply(new MoveCommand([new Pos(start.X + 5, start.Y + 5)])).Refusal);   // not a step
        var other = e.Combatants.First(c => c != hero && c.IsHero);
        // a step onto a creature is refused when it is the last square
        var onto = e.Combatants.First(c => c != hero && c.Alive && c.Pos.DistanceTo(start) == 1 && e.Map.StepCost(start, c.Pos) is not null && !c.IsHero == false).Pos;
        Assert.Equal(Refusal.BadPath, e.Apply(new MoveCommand([onto])).Refusal);

        // a path that costs more than the speed
        var costs = e.Map.MoveCosts(start, 99, FoesOf(e, hero));
        int far = Enumerable.Range(0, costs.Length).First(i => costs[i] > hero.Speed && costs[i] < int.MaxValue && !e.Combatants.Any(c => c.Alive && c.Pos == e.Map.At(i)));
        var path = e.Map.PathTo(start, e.Map.At(far), 99, FoesOf(e, hero))!;
        Assert.Equal(Refusal.TooFar, e.Apply(new MoveCommand(path)).Refusal);

        Assert.Equal(start, hero.Pos);
        Assert.Equal(before, e.Events.Count);
        Assert.Same(hero, e.CurrentActor);
        Assert.NotNull(other);
    }

    [Fact]
    public void A_legal_walk_costs_speed_and_cannot_be_repeated_beyond_it()
    {
        var e = Fresh(3);
        var hero = e.CurrentActor!;
        var start = hero.Pos;
        var costs = e.Map.MoveCosts(start, hero.Speed, FoesOf(e, hero));
        int target = Enumerable.Range(0, costs.Length).First(i => costs[i] == hero.Speed && !e.Combatants.Any(c => c.Alive && c.Pos == e.Map.At(i)));
        var path = e.Map.PathTo(start, e.Map.At(target), hero.Speed, FoesOf(e, hero))!;

        var r = e.Apply(new MoveCommand(path));
        Assert.True(r.Ok, r.Refusal + " " + r.Detail);
        var moved = Assert.Single(r.Events.OfType<UnitMoved>());
        Assert.Equal(hero.Speed, moved.Cost);
        Assert.Equal(path, moved.Path);
        Assert.Equal("walk", moved.Kind);
        Assert.Equal(path[^1], hero.Pos);
        Assert.Equal(0, e.TurnInfo!.SpeedLeft);

        var here = hero.Pos;
        var next = Enumerable.Range(-1, 3).SelectMany(dx => Enumerable.Range(-1, 3).Select(dy => new Pos(here.X + dx, here.Y + dy)))
            .First(p => p != here && e.Map.StepCost(here, p) is not null && !e.Combatants.Any(c => c.Alive && c.Pos == p));
        Assert.Equal(Refusal.TooFar, e.Apply(new MoveCommand([next])).Refusal);          // one more step: no speed left
    }

    private static List<Pos> WalkTo(Encounter e, Combatant hero, int cost)
    {
        var foes = FoesOf(e, hero);
        var costs = e.Map.MoveCosts(hero.Pos, cost, foes);
        int target = Enumerable.Range(0, costs.Length).First(i => costs[i] == cost && !e.Combatants.Any(c => c.Alive && c.Pos == e.Map.At(i)));
        return e.Map.PathTo(hero.Pos, e.Map.At(target), cost, foes)!;
    }

    [Fact]
    public void A_dash_spends_the_standard_action_for_a_whole_speed_more()
    {
        var e = Fresh(3);
        var hero = e.CurrentActor!;
        int speed = hero.Speed;
        Assert.True(e.Apply(new MoveCommand(WalkTo(e, hero, speed))).Ok);              // the plain move: all of the speed
        Assert.Equal(0, e.TurnInfo!.SpeedLeft);
        Assert.True(e.GetLegalActions()!.CanDash);

        var preview = e.PreviewMove(dash: true)!;
        Assert.Equal(speed, preview.Budget);                                           // nothing left plus a whole speed
        Assert.Equal(0, e.PreviewMove()!.Budget);

        var r = e.Apply(new MoveCommand(WalkTo(e, hero, speed), Dash: true));
        Assert.True(r.Ok, r.Refusal + " " + r.Detail);
        Assert.Equal("dash", Assert.Single(r.Events.OfType<UnitMoved>()).Kind);
        Assert.True(e.TurnInfo!.StandardUsed);
        Assert.False(e.GetLegalActions()!.CanDash);
        Assert.All(e.GetLegalActions()!.Powers.Where(p => !p.Minor), p => Assert.False(p.Usable));     // no attack after the dash
        Assert.False(e.GetLegalActions()!.CanSurge);
    }

    [Fact]
    public void A_dash_adds_to_the_speed_left_and_is_allowed_once_and_before_the_standard_action_only()
    {
        var e = Fresh(3);
        var hero = e.CurrentActor!;
        int speed = hero.Speed;
        Assert.True(e.Apply(new MoveCommand(WalkTo(e, hero, 2))).Ok);                  // part of the speed
        Assert.Equal(speed + (speed - 2), e.PreviewMove(dash: true)!.Budget);
        Assert.Equal(Refusal.TooFar, e.Apply(new MoveCommand(WalkTo(e, hero, speed))).Refusal);              // without the dash it is too far
        Assert.True(e.Apply(new MoveCommand(WalkTo(e, hero, speed), Dash: true)).Ok);
        Assert.Equal(Refusal.ActionSpent, e.Apply(new MoveCommand(WalkTo(e, hero, 1), Dash: true)).Refusal); // once per turn
        Assert.True(e.Apply(new MoveCommand(WalkTo(e, hero, 1))).Ok);                  // the speed that is left can still be walked

        // an attack first: no dash
        var f = Fresh(5);
        var h = f.CurrentActor!;
        var legal = f.GetLegalActions()!;
        Assert.True(legal.CanDash);
        if (f.Apply(f.BotCommand()!) is { Ok: true })
        {
            while (f.CurrentActor == h && !f.TurnInfo!.StandardUsed && !f.IsOver) f.Apply(f.BotCommand()!);
            if (f.CurrentActor == h && f.TurnInfo!.StandardUsed)
            {
                Assert.False(f.GetLegalActions()!.CanDash);
                Assert.Equal(Refusal.ActionSpent, f.Apply(new MoveCommand(WalkTo(f, h, 1), Dash: true)).Refusal);
            }
        }
    }

    [Fact]
    public void A_dazed_hero_cannot_dash_after_a_move()
    {
        var e = Fresh(3);
        var hero = e.CurrentActor!;
        hero.ApplyStatus(Status.Dazed, e.Combatants.First(c => !c.IsHero), false, brief: false);
        Assert.True(e.GetLegalActions()!.CanDash);                                     // a dash is a move that uses the standard action
        Assert.True(e.Apply(new MoveCommand(WalkTo(e, hero, 1))).Ok);
        Assert.False(e.GetLegalActions()!.CanDash);                                    // dazed: a move or a standard action, not both
        Assert.Equal(Refusal.Dazed, e.Apply(new MoveCommand(WalkTo(e, hero, 1), Dash: true)).Refusal);
    }

    [Fact]
    public void An_attack_rolls_with_explain_data_that_adds_up()
    {
        // play bot commands until the first attack of a hero, then check what the events say
        var e = Fresh(4);
        PowerUsed? used = null;
        AttackRolled? roll = null;
        while (!e.IsOver && roll is null)
        {
            var r = e.Apply(e.BotCommand()!);
            Assert.True(r.Ok);
            used ??= r.Events.OfType<PowerUsed>().FirstOrDefault(p => e.Combatants[p.Unit].IsHero);
            roll = r.Events.OfType<AttackRolled>().FirstOrDefault(a => e.Combatants[a.Unit].IsHero);
        }
        Assert.NotNull(used);
        Assert.NotNull(roll);
        Assert.InRange(roll!.D20, 1, 20);
        Assert.Equal(roll.AttackBonus, roll.BonusParts.Sum(p => p.Value));
        Assert.Equal(roll.Defense, roll.DefenseParts.Sum(p => p.Value));
        Assert.Equal("attack", roll.BonusParts[0].Source);
        bool shouldHit = roll.D20 == 20 || (roll.D20 != 1 && roll.D20 + roll.AttackBonus >= roll.Defense);
        Assert.Equal(shouldHit, roll.Hit);
    }

    [Fact]
    public void Every_attack_roll_and_damage_in_a_whole_fight_is_explained()
    {
        for (int seed = 0; seed < 30; seed++)
        {
            var e = Fresh(seed, level: 10, monsters: 3);
            e.Run();
            foreach (var a in e.Events.OfType<AttackRolled>())
            {
                Assert.Equal(a.AttackBonus, a.BonusParts.Sum(p => p.Value));
                Assert.Equal(a.Defense, a.DefenseParts.Sum(p => p.Value));
                if (a.Note is null) Assert.Equal(a.D20 == 20 || (a.D20 != 1 && a.D20 + a.AttackBonus >= a.Defense), a.Hit);
            }
            foreach (var d in e.Events.OfType<DamageDealt>())
            {
                Assert.True(d.Total >= 0);
                Assert.True(d.Total <= d.Parts.Sum(p => p.Value) - d.Resisted || d.Parts.Sum(p => p.Value) < d.Resisted);
            }
        }
    }

    [Fact]
    public void An_aura_shows_up_in_the_bonus_parts()
    {
        bool found = false;
        for (int seed = 0; seed < 20 && !found; seed++)
        {
            var e = Fresh(seed, party: ["fighter:human:ally", "mage:human:ally", "rogue:human:ally", "cleric:human:ally"]);
            e.Run();
            found = e.Events.OfType<AttackRolled>().Any(a => e.Combatants[a.Unit].IsHero && a.BonusParts.Any(p => p.Source == "Rally" && p.Value == 2));
        }
        Assert.True(found);
    }

    [Fact]
    public void An_attack_power_is_checked_before_it_is_used()
    {
        var e = Fresh(5);
        var hero = e.CurrentActor!;
        var foe = e.Combatants.First(c => !c.IsHero);
        string attack = hero.Def.Attacks.First(a => a.IsBasic).Id;

        Assert.Equal(Refusal.UnknownPower, e.Apply(new UsePowerCommand("nope", foe.Index)).Refusal);
        Assert.Equal(Refusal.BadTarget, e.Apply(new UsePowerCommand(attack)).Refusal);                               // no target
        Assert.Equal(Refusal.BadTarget, e.Apply(new UsePowerCommand(attack, e.Combatants.First(c => c.IsHero && c != hero).Index)).Refusal);  // an ally
        Assert.Equal(Refusal.NotAllowed, e.Apply(new UsePowerCommand(attack, foe.Index, Mastery: true)).Refusal);   // no Spell Mastery
        if (hero.Pos.DistanceTo(foe.Pos) > Math.Max(hero.Def.Reach, hero.Def.Attacks.First(a => a.IsBasic).Range ?? 0))
            Assert.Equal(Refusal.TooFar, e.Apply(new UsePowerCommand(attack, foe.Index)).Refusal);
        Assert.Empty(e.Events.OfType<PowerUsed>());
    }

    [Fact]
    public void One_standard_action_per_turn_and_an_encounter_power_once_per_fight()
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
                Assert.True(r.Ok);
                if (cmd is UsePowerCommand used && ReferenceEquals(e.CurrentActor, hero))
                {
                    var again = e.Apply(new UsePowerCommand(used.AttackId, used.Target, used.Origin));
                    Assert.True(again.Refusal is Refusal.ActionSpent or Refusal.PowerUsed);
                    return;
                }
                if (!ReferenceEquals(e.CurrentActor, hero)) break;
            }
        }
        Assert.Fail("no hero attacked in 40 fights");
    }

    [Fact]
    public void A_surge_heals_a_part_of_max_hp_as_the_standard_action_once_per_hero()
    {
        var e = Fresh(6, pool: 2);
        var hero = e.CurrentActor!;
        hero.TakeDamage(hero.MaxHp / 2, null);
        int before = hero.Hp;

        var r = e.Apply(new UseSurgeCommand());
        Assert.True(r.Ok, r.Refusal.ToString());
        int amount = (int)Math.Ceiling(0.25 * hero.MaxHp);
        Assert.Equal(Math.Min(hero.MaxHp, before + amount), hero.Hp);
        var used = Assert.Single(r.Events.OfType<SurgeUsed>());
        Assert.Equal((hero.Index, hero.Index, amount, 1, "standard"), (used.Unit, used.Target, used.Amount, used.PoolLeft, used.Action));
        Assert.True(e.TurnInfo!.StandardUsed);

        Assert.Equal(Refusal.ActionSpent, e.Apply(new UseSurgeCommand()).Refusal);
        Assert.Equal(Refusal.ActionSpent, e.Apply(new UsePowerCommand(hero.Def.Attacks[0].Id, e.Combatants.First(c => !c.IsHero).Index)).Refusal);   // the surge was the standard action
    }

    [Fact]
    public void A_surge_needs_a_pool_a_wound_and_the_rule()
    {
        var none = Fresh(7, pool: 0);
        none.CurrentActor!.TakeDamage(5, null);
        Assert.Equal(Refusal.NoSurge, none.Apply(new UseSurgeCommand()).Refusal);

        var off = Fresh(7, rules: new RulesConfig { WindMode = "off" });
        off.CurrentActor!.TakeDamage(5, null);
        Assert.Equal(Refusal.NoSurge, off.Apply(new UseSurgeCommand()).Refusal);

        var full = Fresh(7);
        Assert.Equal(Refusal.NotAllowed, full.Apply(new UseSurgeCommand()).Refusal);                    // nothing to heal
        Assert.Equal(Refusal.NotAllowed, full.Apply(new UseSurgeCommand(Revive: 1)).Refusal);           // no revive in a fight (decided 2026-11-20)
    }

    [Fact]
    public void Statuses_come_and_go_with_events()
    {
        int applied = 0, ended = 0;
        for (int seed = 0; seed < 25; seed++)
        {
            var e = Fresh(seed, level: 10, party: ["wizard", "scout", "bard", "duelist"], monsters: 3);
            e.Run();
            foreach (var a in e.Events.OfType<StatusApplied>())
            {
                applied++;
                Assert.True(Enum.IsDefined(Enum.Parse<Status>(a.Status)));
                Assert.Equal(e.Combatants[a.Unit].IsHero, !e.Combatants[a.Source!.Value].IsHero);   // the other side did it
            }
            ended += e.Events.OfType<StatusEnded>().Count();
        }
        Assert.True(applied > 20, $"statuses applied: {applied}");
        Assert.True(ended > 0);
    }

    [Fact]
    public void The_fight_ends_with_one_event_and_then_refuses_commands()
    {
        var e = Fresh(8);
        var result = e.Run();
        Assert.True(e.IsOver);
        Assert.Equal(result.Outcome, e.FightOutcome);
        Assert.Null(e.CurrentActor);
        Assert.Null(e.BotCommand());
        Assert.Equal(Refusal.FightOver, e.Apply(new EndTurnCommand()).Refusal);

        var ended = Assert.Single(e.Events.OfType<FightEnded>());
        Assert.Same(e.Events[^1], ended);
        Assert.Equal(result.Rounds, ended.Rounds);
        Assert.IsType<FightStarted>(e.Events[0]);
        Assert.Equal(Enumerable.Range(0, e.Events.Count), e.Events.Select(x => x.Seq));
        Assert.Equal(e.Combatants.Count, ((FightStarted)e.Events[0]).Units.Count);
    }

    [Fact]
    public void The_same_seed_gives_the_same_events_and_recording_changes_nothing()
    {
        string Log(Encounter e) => string.Join("\n", e.Events.Select(x => x.ToString()));
        var a = Fresh(9); a.Run();
        var b = Fresh(9); b.Run();
        Assert.Equal(Log(a), Log(b));

        var quiet = Fresh(9, record: false);
        quiet.Run();
        Assert.Empty(quiet.Events);
        Assert.Equal(a.Combatants.Select(c => (c.Hp, c.Pos)), quiet.Combatants.Select(c => (c.Hp, c.Pos)));
    }

    [Fact]
    public void Events_cannot_be_switched_on_after_the_start()
    {
        var e = Fresh(10, record: false);
        _ = e.CurrentActor;
        Assert.Throws<InvalidOperationException>(() => e.RecordEvents = true);
    }

    [Fact]
    public void Recording_events_does_not_change_the_fights_of_the_golden_set()
    {
        var golden = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "golden", "fights.txt"));
        for (int n = 0; n < 300; n++)
            Assert.True(golden[n] == FightScenarios.Play(n, recordEvents: true), $"fight {n}");
    }
}
