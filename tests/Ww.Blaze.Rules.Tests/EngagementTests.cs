using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

/// <summary>Engagement (rules.md 2.0): next to an enemy a creature moves 1 square, a move onto a square next to an enemy ends there, shifts are free.</summary>
public class EngagementTests
{
    private static CreatureDefinition Def(string id, int speed, params AttackDefinition[] attacks) =>
        new(id, id, 5, 10, 60, new Defenses(15, 12, 12, 12), new Movement(speed), attacks);

    // an 8 x 8 field: a corridor along row 3 and an alcove at (4,2) where the foe stands, next to (3,3), (4,3) and (5,3)
    private static readonly string[] Corridor =
    [
        "########",
        "########",
        "####.###",
        "........",
        "########",
        "########",
        "########",
        "########",
    ];

    private static Encounter Fight(RulesConfig rules, Pos hero, Pos foe, int speed = 8)
    {
        var h = Def("hero", speed, new AttackDefinition("hit", "hit", AttackKind.Melee, AttackUsage.AtWill, new AttackHit(10, Defense.ArmorClass), [new AttackResult(ResultKind.Damage, 5)], true));
        var layout = new FightLayout(BattleMap.FromRows(Corridor), [hero], [foe]);
        var e = Encounter.Create(1, new FightSetup([h], [Def("foe", 6)], rules, Layout: layout));   // the foe has no attacks: it stands still
        if (!ReferenceEquals(e.CurrentActor, e.Combatants[0])) throw new InvalidOperationException("the hero must act first");
        return e;
    }

    private static AttackDefinition Shot(AttackKind kind) =>
        new("shot", "shot", kind, AttackUsage.AtWill, new AttackHit(10, Defense.ArmorClass), [new AttackResult(ResultKind.Damage, 5)], false, Range: 10, AreaRadius: kind == AttackKind.Area ? 1 : null);

    [Test]
    public async Task A_ranged_or_area_attack_next_to_an_enemy_rolls_minus_4_and_a_melee_attack_does_not()
    {
        var hero = Fight(new RulesConfig(), new Pos(3, 3), new Pos(4, 2)).Combatants[0];                       // next to the foe
        await Assert.That(new RulesConfig().EngagePenalty).IsEqualTo(4);
        await Assert.That(hero.EngagedPenalty(Shot(AttackKind.Ranged))).IsEqualTo(4);
        await Assert.That(hero.EngagedPenalty(Shot(AttackKind.Area))).IsEqualTo(4);
        await Assert.That(hero.EngagedPenalty(Shot(AttackKind.Close))).IsEqualTo(0);
        await Assert.That(hero.EngagedPenalty(Shot(AttackKind.Melee))).IsEqualTo(0);
        await Assert.That(hero.EngagedPenalty(Shot(AttackKind.Ranged), new Pos(0, 3))).IsEqualTo(0);            // from a square away from the foe
    }

    [Test]
    public async Task The_engaged_penalty_is_the_configured_one_and_zero_turns_it_off()
    {
        var off = Fight(new RulesConfig { EngagePenalty = 0 }, new Pos(3, 3), new Pos(4, 2)).Combatants[0];
        await Assert.That(off.EngagedPenalty(Shot(AttackKind.Ranged))).IsEqualTo(0);
        var two = Fight(new RulesConfig { EngagePenalty = 2 }, new Pos(3, 3), new Pos(4, 2)).Combatants[0];
        await Assert.That(two.EngagedPenalty(Shot(AttackKind.Ranged))).IsEqualTo(2);
    }

    [Test]
    public async Task A_speed_shift_changes_every_move_budget()
    {
        var plain = Fight(new RulesConfig { Engage = "none", SpeedShift = 0 }, new Pos(0, 3), new Pos(4, 2)).PreviewMove()!;
        var slower = Fight(new RulesConfig { Engage = "none", SpeedShift = -3 }, new Pos(0, 3), new Pos(4, 2)).PreviewMove()!;
        await Assert.That(plain.Budget).IsEqualTo(8);
        await Assert.That(slower.Budget).IsEqualTo(5);
        await Assert.That(slower.At(new Pos(5, 3))?.Cost).IsEqualTo(5);
        await Assert.That(slower.At(new Pos(6, 3))).IsNull();
    }

    private static Encounter OpenFight(RulesConfig rules, int speed = 8)
    {
        var h = Def("hero", speed, new AttackDefinition("hit", "hit", AttackKind.Melee, AttackUsage.AtWill, new AttackHit(10, Defense.ArmorClass), [new AttackResult(ResultKind.Damage, 5)], true));
        var layout = new FightLayout(BattleMap.FromRows(Enumerable.Repeat("........", 8).ToArray()), [new Pos(0, 0)], [new Pos(7, 7)]);
        return Encounter.Create(1, new FightSetup([h], [Def("foe", 6)], rules, Layout: layout));
    }

    [Test]
    public async Task A_diagonal_step_costs_extra_when_the_rule_says_so()
    {
        var plain = OpenFight(new RulesConfig { Engage = "none", DiagonalExtra = 0, SpeedShift = 0 }).PreviewMove()!;
        var dear = OpenFight(new RulesConfig { Engage = "none", DiagonalExtra = 1, DiagonalEvery = 1, SpeedShift = 0 }).PreviewMove()!;
        await Assert.That(plain.At(new Pos(4, 4))?.Cost).IsEqualTo(4);        // today: a diagonal costs 1
        await Assert.That(dear.At(new Pos(4, 4))?.Cost).IsEqualTo(8);         // four diagonal steps of 2
        await Assert.That(dear.At(new Pos(4, 0))?.Cost).IsEqualTo(4);         // straight steps are unchanged
        await Assert.That(dear.At(new Pos(3, 1))?.Cost).IsEqualTo(4);         // one diagonal (2) and two straight (1 each)... cheaper than three diagonals
        await Assert.That(dear.At(new Pos(5, 5))).IsNull();                   // 10 is more than the speed of 8
    }

    [Test]
    public async Task A_move_is_refused_when_its_diagonal_steps_cost_more_than_the_speed()
    {
        var e = OpenFight(new RulesConfig { Engage = "none", DiagonalExtra = 1, DiagonalEvery = 1, SpeedShift = 0 });
        await Assert.That(e.Apply(new MoveCommand([new Pos(1, 1), new Pos(2, 2), new Pos(3, 3), new Pos(4, 4), new Pos(5, 5)])).Refusal).IsEqualTo(Refusal.TooFar);
        await Assert.That(e.Apply(new MoveCommand([new Pos(1, 1), new Pos(2, 2), new Pos(3, 3), new Pos(4, 4)])).Refusal).IsEqualTo(Refusal.None);
        await Assert.That(e.Combatants[0].Pos).IsEqualTo(new Pos(4, 4));
    }

    [Test]
    public async Task Every_second_diagonal_step_costs_2_and_the_count_runs_on_through_the_turn()
    {
        var rules = new RulesConfig { Engage = "none", SpeedShift = 0 };              // the diagonal defaults: a surcharge of 1 on every second diagonal
        await Assert.That(rules.DiagonalExtra).IsEqualTo(1);
        await Assert.That(rules.DiagonalEvery).IsEqualTo(2);

        var move = OpenFight(rules).PreviewMove()!;
        await Assert.That(move.At(new Pos(1, 1))?.Cost).IsEqualTo(1);   // the first diagonal is free of the surcharge
        await Assert.That(move.At(new Pos(2, 2))?.Cost).IsEqualTo(3);   // the second pays 2
        await Assert.That(move.At(new Pos(4, 4))?.Cost).IsEqualTo(6);   // 1 + 2 + 1 + 2
        await Assert.That(move.At(new Pos(4, 0))?.Cost).IsEqualTo(4);
        await Assert.That(move.At(new Pos(6, 6))).IsNull();             // 9 is more than the speed of 8
        var path = move.PathTo(new Pos(4, 4))!;
        await Assert.That(path.Count).IsEqualTo(4);

        var e = OpenFight(rules);
        await Assert.That(e.Apply(new MoveCommand(path)).Ok).IsTrue();            // the previewed path is accepted at its previewed cost
        await Assert.That(e.PreviewMove()!.Budget).IsEqualTo(2);                   // 8 - 6

        var split = OpenFight(rules);
        await Assert.That(split.Apply(new MoveCommand([new Pos(1, 1)])).Ok).IsTrue();   // 1: the first diagonal
        await Assert.That(split.Apply(new MoveCommand([new Pos(2, 2)])).Ok).IsTrue();   // 2: the second, in another command of the same turn
        await Assert.That(split.PreviewMove()!.Budget).IsEqualTo(5);                       // 8 - 3: splitting a walk does not reset the count
    }

    [Test]
    public async Task A_range_scale_shortens_ranged_and_area_attacks_only()
    {
        int Range(AttackKind kind, double scale)
        {
            var def = GenericCreature.AtLevel(10, new RulesConfig { RangeScale = scale }).Attack(kind).Build();
            return def.Attacks.Single().Range!.Value;
        }
        await Assert.That(Range(AttackKind.Ranged, 1)).IsEqualTo(10);
        await Assert.That(Range(AttackKind.Ranged, 0.6)).IsEqualTo(6);
        await Assert.That(Range(AttackKind.Area, 0.7)).IsEqualTo(7);
        await Assert.That(Range(AttackKind.Close, 0.5)).IsEqualTo(3);        // a close attack keeps its size
        await Assert.That(Range(AttackKind.Ranged, 0.01)).IsEqualTo(1);      // never below one square
    }

    [Test]
    public async Task Without_engagement_the_corridor_is_walked_to_the_end()
    {
        var move = Fight(new RulesConfig { Engage = "none" }, new Pos(0, 3), new Pos(4, 2)).PreviewMove()!;
        await Assert.That(move.At(new Pos(7, 3))?.Cost).IsEqualTo(7);
    }

    [Test]
    public async Task A_move_stops_on_the_first_square_next_to_an_enemy()
    {
        var move = Fight(new RulesConfig(), new Pos(0, 3), new Pos(4, 2)).PreviewMove()!;
        await Assert.That(move.At(new Pos(3, 3))?.Cost).IsEqualTo(3);       // may enter it ...
        await Assert.That(move.At(new Pos(4, 3))).IsNull();                  // ... but not walk on
        await Assert.That(move.At(new Pos(7, 3))).IsNull();
    }

    [Test]
    public async Task An_engaged_creature_moves_one_square()
    {
        var e = Fight(new RulesConfig(), new Pos(3, 3), new Pos(4, 2));
        var move = e.PreviewMove()!;
        await Assert.That(move.Budget).IsEqualTo(1);
        await Assert.That(move.At(new Pos(2, 3))?.Cost).IsEqualTo(1);
        await Assert.That(move.At(new Pos(1, 3))).IsNull();
        await Assert.That(e.Apply(new MoveCommand([new Pos(2, 3), new Pos(1, 3)])).Refusal).IsEqualTo(Refusal.TooFar);
        await Assert.That(e.Apply(new MoveCommand([new Pos(2, 3)])).Refusal).IsEqualTo(Refusal.None);
    }

    [Test]
    public async Task Disengaging_may_step_onto_rubble_and_into_another_enemy_square()
    {
        var rows = (string[])Corridor.Clone();
        rows[3] = "..r....."; // rubble at (2,3): costs 2 to walk, but the one square of an engaged creature may be any terrain
        var h = Def("hero", 8, new AttackDefinition("hit", "hit", AttackKind.Melee, AttackUsage.AtWill, new AttackHit(10, Defense.ArmorClass), [new AttackResult(ResultKind.Damage, 5)], true));
        var layout = new FightLayout(BattleMap.FromRows(rows), [new Pos(3, 3)], [new Pos(4, 2)]);
        var e = Encounter.Create(1, new FightSetup([h], [Def("foe", 6)], new RulesConfig(), Layout: layout));
        var move = e.PreviewMove()!;
        await Assert.That(move.At(new Pos(2, 3))?.Cost).IsEqualTo(1);       // the rubble square, one step
        await Assert.That(move.At(new Pos(4, 3))?.Cost).IsEqualTo(1);       // still next to the foe: allowed, a shift does not need to leave its zone
        await Assert.That(move.At(new Pos(1, 3))).IsNull();                  // two squares: no
        await Assert.That(e.Apply(new MoveCommand([new Pos(2, 3)])).Refusal).IsEqualTo(Refusal.None);
    }

    [Test]
    public async Task An_engaged_creature_cannot_dash()
    {
        var e = Fight(new RulesConfig(), new Pos(3, 3), new Pos(4, 2));
        await Assert.That(e.PreviewMove(dash: true)!.Budget).IsEqualTo(1);
        var legal = e.GetLegalActions()!;
        await Assert.That(legal.CanDash).IsFalse();                          // the dash is not offered
        await Assert.That(legal.SpeedLeft).IsEqualTo(1);                     // and the speed shown is the one square
    }

    [Test]
    public async Task The_rule_can_be_switched_off()
    {
        var e = Fight(new RulesConfig { Engage = "none", SpeedShift = 0 }, new Pos(3, 3), new Pos(4, 2));
        await Assert.That(e.PreviewMove()!.Budget).IsEqualTo(8);
    }

    [Test]
    public async Task Fights_with_the_rule_play_to_the_end_without_a_refused_bot_command()
    {
        var rules = new RulesConfig();
        for (int seed = 0; seed < 40; seed++)
        {
            int level = 3 + seed % 4 * 5;
            var heroes = DungeonFactory.Party(rules, level, ["duelist", "scout", "wizard", "cleric"], Distribution.Balanced).Select(b => b.Definition).ToArray();
            var foes = Enumerable.Range(0, 2 + seed % 3).Select(i => DungeonFactory.Monster(rules, level, i % 4)).ToArray();
            var e = Encounter.Create(seed, new FightSetup(heroes, foes, rules, null, new SurgeBudget { Left = 3 }));
            e.Run();                                  // throws when the bot's own command is refused
            await Assert.That(e.IsOver).IsTrue();
        }
    }
}