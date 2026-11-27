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
        var e = Fight(new RulesConfig { Engage = "none" }, new Pos(3, 3), new Pos(4, 2));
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