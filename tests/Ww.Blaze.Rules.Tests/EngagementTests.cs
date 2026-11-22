using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using Xunit;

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
        Assert.Same(e.Combatants[0], e.CurrentActor);
        return e;
    }

    [Fact]
    public void Without_engagement_the_corridor_is_walked_to_the_end()
    {
        var move = Fight(new RulesConfig { Engage = "none" }, new Pos(0, 3), new Pos(4, 2)).PreviewMove()!;
        Assert.Equal(7, move.At(new Pos(7, 3))?.Cost);
    }

    [Fact]
    public void A_move_stops_on_the_first_square_next_to_an_enemy()
    {
        var move = Fight(new RulesConfig(), new Pos(0, 3), new Pos(4, 2)).PreviewMove()!;
        Assert.Equal(3, move.At(new Pos(3, 3))?.Cost);       // may enter it ...
        Assert.Null(move.At(new Pos(4, 3)));                  // ... but not walk on
        Assert.Null(move.At(new Pos(7, 3)));
    }

    [Fact]
    public void An_engaged_creature_moves_one_square()
    {
        var e = Fight(new RulesConfig(), new Pos(3, 3), new Pos(4, 2));
        var move = e.PreviewMove()!;
        Assert.Equal(1, move.Budget);
        Assert.Equal(1, move.At(new Pos(2, 3))?.Cost);
        Assert.Null(move.At(new Pos(1, 3)));
        Assert.Equal(Refusal.TooFar, e.Apply(new MoveCommand([new Pos(2, 3), new Pos(1, 3)])).Refusal);
        Assert.Equal(Refusal.None, e.Apply(new MoveCommand([new Pos(2, 3)])).Refusal);
    }

    [Fact]
    public void Disengaging_may_step_onto_rubble_and_into_another_enemy_square()
    {
        var rows = (string[])Corridor.Clone();
        rows[3] = "..r....."; // rubble at (2,3): costs 2 to walk, but the one square of an engaged creature may be any terrain
        var h = Def("hero", 8, new AttackDefinition("hit", "hit", AttackKind.Melee, AttackUsage.AtWill, new AttackHit(10, Defense.ArmorClass), [new AttackResult(ResultKind.Damage, 5)], true));
        var layout = new FightLayout(BattleMap.FromRows(rows), [new Pos(3, 3)], [new Pos(4, 2)]);
        var e = Encounter.Create(1, new FightSetup([h], [Def("foe", 6)], new RulesConfig(), Layout: layout));
        var move = e.PreviewMove()!;
        Assert.Equal(1, move.At(new Pos(2, 3))?.Cost);       // the rubble square, one step
        Assert.Equal(1, move.At(new Pos(4, 3))?.Cost);       // still next to the foe: allowed, a shift does not need to leave its zone
        Assert.Null(move.At(new Pos(1, 3)));                  // two squares: no
        Assert.Equal(Refusal.None, e.Apply(new MoveCommand([new Pos(2, 3)])).Refusal);
    }

    [Fact]
    public void An_engaged_creature_cannot_dash()
    {
        var e = Fight(new RulesConfig(), new Pos(3, 3), new Pos(4, 2));
        Assert.Equal(1, e.PreviewMove(dash: true)!.Budget);
        var legal = e.GetLegalActions()!;
        Assert.False(legal.CanDash);                          // the dash is not offered
        Assert.Equal(1, legal.SpeedLeft);                     // and the speed shown is the one square
    }

    [Fact]
    public void The_rule_can_be_switched_off()
    {
        var e = Fight(new RulesConfig { Engage = "none" }, new Pos(3, 3), new Pos(4, 2));
        Assert.Equal(8, e.PreviewMove()!.Budget);
    }

    [Fact]
    public void Fights_with_the_rule_play_to_the_end_without_a_refused_bot_command()
    {
        var rules = new RulesConfig();
        for (int seed = 0; seed < 40; seed++)
        {
            int level = 3 + seed % 4 * 5;
            var heroes = DungeonFactory.Party(rules, level, ["duelist", "scout", "wizard", "cleric"], Distribution.Balanced).Select(b => b.Definition).ToArray();
            var foes = Enumerable.Range(0, 2 + seed % 3).Select(i => DungeonFactory.Monster(rules, level, i % 4)).ToArray();
            var e = Encounter.Create(seed, new FightSetup(heroes, foes, rules, null, new SurgeBudget { Left = 3 }));
            e.Run();                                  // throws when the bot's own command is refused
            Assert.True(e.IsOver);
        }
    }
}
