using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

/// <summary>
/// Previews against numbers worked out by hand on small fixed fields (the cases of the combat grid board: reach with rubble, a wall that
/// hides a target, a burst, an area centre, a blast square). The creatures have fixed stats and the enemies have no attacks, so nothing
/// moves before the hero's first turn.
/// </summary>
public class PreviewTests
{
    private static AttackDefinition Atk(string id, AttackKind kind, int bonus, int damage, int? range = null, CloseShape? shape = null, int? radius = null,
        AttackUsage usage = AttackUsage.AtWill, bool basic = false) =>
        new(id, id, kind, usage, new AttackHit(bonus, Defense.ArmorClass), [new AttackResult(ResultKind.Damage, damage)], basic, range, shape, radius);

    private static CreatureDefinition Def(string id, int ac, int speed, params AttackDefinition[] attacks) =>
        new(id, id, 5, 10, 60, new Defenses(ac, 12, 12, 12), new Movement(speed), attacks);

    private static Encounter Fight(string[] rows, CreatureDefinition hero, Pos heroAt, params (int Ac, Pos At)[] foes) => FightWith(new RulesConfig(), rows, hero, heroAt, foes);

    private static Encounter FightWith(RulesConfig rules, string[] rows, CreatureDefinition hero, Pos heroAt, params (int Ac, Pos At)[] foes)
    {
        var enemies = foes.Select((f, i) => Def("foe" + i, f.Ac, 6)).ToArray();     // no attacks: they stand still
        var layout = new FightLayout(BattleMap.FromRows(rows), [heroAt], foes.Select(f => f.At).ToArray());
        var e = Encounter.Create(1, new FightSetup([hero], enemies, rules, Layout: layout));
        e.RecordEvents = true;
        Assert.Same(e.Combatants[0], e.CurrentActor);                // the hero is first: the only one who can act
        return e;
    }

    // ------------------------------------------------------------------ PreviewMove

    private static readonly string[] Reach =
    [
        "........",
        ".#......",     // a wall at (1,1)
        "........",
        "........",
        "........",
        "........",
        "........",
        "........",
    ];

    private static string[] WithRubbleAt30() { var r = (string[])Reach.Clone(); r[0] = "...r...."; return r; }

    [Fact]
    public void Reach_costs_follow_walls_rubble_and_corner_cutting()
    {
        // hero speed 4 at (0,0); worked out by hand: a diagonal may not cut the wall corner at (1,1), rubble costs 2
        var hero = Def("hero", 15, 4, Atk("hit", AttackKind.Melee, 10, 12, basic: true));
        var e = Fight(WithRubbleAt30(), hero, new Pos(0, 0), (15, new Pos(7, 7)));
        var move = e.PreviewMove()!;

        int? Cost(int x, int y) => move.At(new Pos(x, y))?.Cost;
        Assert.Equal(4, move.Budget);
        Assert.Equal(0, Cost(0, 0));
        Assert.Equal(1, Cost(1, 0));
        Assert.Equal(2, Cost(2, 0));
        Assert.Equal(4, Cost(3, 0));     // the rubble square: 2 + 2
        Assert.Equal(3, Cost(3, 1));     // diagonal from (2,0)
        Assert.Equal(4, Cost(4, 0));     // from (3,1); through the rubble it would be 5
        Assert.Null(Cost(5, 0));
        Assert.Null(Cost(1, 1));         // the wall
        Assert.Equal(3, Cost(2, 1));     // (1,0) -> (2,1) would cut the wall corner, so around by (2,0)
        Assert.Equal(3, Cost(1, 2));     // (0,1) -> (1,2) would cut it as well
        Assert.Equal(4, Cost(2, 2));
        Assert.Equal(4, Cost(3, 2));
        Assert.Null(Cost(3, 3));
        Assert.Equal(4, Cost(0, 4));
        Assert.Equal(4, Cost(2, 4));
        Assert.Equal(new Pos(2, 0), move.At(new Pos(3, 0))!.From);
        Assert.Equal(new Pos(3, 1), move.At(new Pos(4, 0))!.From);
        Assert.Null(move.At(new Pos(0, 0))!.From);
    }

    [Fact]
    public void A_path_from_the_preview_is_a_command_the_engine_accepts()
    {
        var hero = Def("hero", 15, 4, Atk("hit", AttackKind.Melee, 10, 12, basic: true));
        var e = Fight(WithRubbleAt30(), hero, new Pos(0, 0), (15, new Pos(7, 7)));
        var path = e.PreviewMove()!.PathTo(new Pos(4, 0))!;
        Assert.Equal([new Pos(1, 0), new Pos(2, 0), new Pos(3, 1), new Pos(4, 0)], path);   // the only cheapest way: through the rubble would cost 5
        var r = e.Apply(new MoveCommand(path));
        Assert.True(r.Ok, r.Refusal + " " + r.Detail);
        Assert.Equal(new Pos(4, 0), e.Combatants[0].Pos);
        Assert.Equal(0, e.PreviewMove()!.Budget);
        Assert.Null(e.PreviewMove()!.PathTo(new Pos(5, 0)));
    }

    [Fact]
    public void An_enemy_blocks_the_way_and_an_ally_blocks_only_the_stop()
    {
        var hero = Def("hero", 15, 4, Atk("hit", AttackKind.Melee, 10, 12, basic: true));
        // an enemy at (2,0): the east is only reachable around the south end of the wall
        var e = Fight(Reach, hero, new Pos(0, 0), (15, new Pos(2, 0)));
        var move = e.PreviewMove()!;
        Assert.Null(move.At(new Pos(2, 0)));                  // not enterable
        Assert.Null(move.At(new Pos(2, 1)));
        Assert.Null(move.At(new Pos(3, 1)));
        Assert.Equal(4, move.At(new Pos(2, 2))!.Cost);        // (0,1) (0,2) (1,2) (2,2)
        Assert.Null(move.PathTo(new Pos(2, 0)));
    }

    [Fact]
    public void An_ally_square_can_be_walked_through_but_not_stopped_on()
    {
        var hero = Def("hero", 15, 4, Atk("hit", AttackKind.Melee, 10, 12, basic: true));
        var ally = Def("ally", 15, 4, Atk("hit", AttackKind.Melee, 10, 12, basic: true));
        var layout = new FightLayout(BattleMap.FromRows(Reach), [new Pos(0, 0), new Pos(1, 0)], [new Pos(7, 7)]);
        var e = Encounter.Create(1, new FightSetup([hero, ally], [Def("foe", 15, 6)], new RulesConfig(), Layout: layout));
        // either hero may be first; only the one at (0,0) is of interest
        while (e.CurrentActor!.Index != 0) e.Apply(new EndTurnCommand());
        var move = e.PreviewMove()!;
        var ahead = move.At(new Pos(1, 0))!;
        Assert.False(ahead.CanStop);
        Assert.Equal(1, ahead.Cost);
        Assert.Equal(2, move.At(new Pos(2, 0))!.Cost);        // through the ally
        Assert.Null(move.PathTo(new Pos(1, 0)));
        Assert.Equal(Refusal.BadPath, e.Apply(new MoveCommand([new Pos(1, 0)])).Refusal);
        Assert.True(e.Apply(new MoveCommand([new Pos(1, 0), new Pos(2, 0)])).Ok);
    }

    // ------------------------------------------------------------------ PreviewPower

    private static readonly string[] Open8 = Enumerable.Repeat("........", 8).ToArray();

    [Fact]
    public void A_ranged_attack_lists_targets_in_range_and_marks_the_one_behind_a_wall()
    {
        var rows = (string[])Open8.Clone();
        rows[3] = "...#....";                                   // a wall at (3,3)
        var hero = Def("hero", 15, 6, Atk("bow", AttackKind.Ranged, 10, 12, range: 6, basic: true));
        // +10 against AC 15: needs 5 on the d20, 16 of 20 faces: 80 %. AC 18 needs 8, 13 of 20: 65 %.
        var e = Fight(rows, hero, new Pos(0, 3), (15, new Pos(5, 0)), (18, new Pos(5, 3)), (15, new Pos(7, 7)));
        var p = e.PreviewPower("bow")!;

        Assert.Equal("single", p.Shape);
        Assert.True(p.Usable);
        Assert.Equal(6, p.Range);
        Assert.Equal(2, p.Options.Count);                       // (7,7) is 7 squares away
        var seen = p.Options.Single(o => o.Target == 1);
        Assert.True(seen.Valid);
        var a = Assert.Single(seen.Affected);
        Assert.True(a.LineOfSight);
        Assert.Equal(0.80, a.HitChance, 9);
        Assert.Equal((12, 12), (a.DamageMin, a.DamageMax));

        var hidden = p.Options.Single(o => o.Target == 2);      // the wall at (3,3) is on the row between (0,3) and (5,3)
        Assert.False(hidden.Valid);
        Assert.False(hidden.Affected[0].LineOfSight);
        Assert.Equal(0, hidden.Affected[0].HitChance);
        Assert.Equal(Refusal.NoLineOfSight, e.Apply(new UsePowerCommand("bow", 2)).Refusal);
    }

    [Fact]
    public void An_enemy_on_the_line_blocks_a_ranged_attack_but_an_ally_does_not()
    {
        var bow = Atk("bow", AttackKind.Ranged, 10, 12, range: 8, basic: true);
        var hero = Def("hero", 15, 6, bow);
        var ally = Def("ally", 15, 6, bow);
        // the hero at (0,3) shoots along row 3: the far foe stands at (6,3); (3,3) holds an enemy in the first case and an ally in the second
        var enemies = new[] { Def("near", 15, 6), Def("far", 15, 6) };
        var withEnemy = Encounter.Create(1, new FightSetup([hero], enemies, new RulesConfig(),
            Layout: new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 3)], [new Pos(3, 3), new Pos(6, 3)])));
        var p = withEnemy.PreviewPower("bow")!;
        Assert.True(p.Options.Single(o => o.Target == 1).Valid);          // the near foe is in the clear
        var behind = p.Options.Single(o => o.Target == 2);                 // the far foe is behind it
        Assert.False(behind.Valid);
        Assert.Equal(Refusal.NoLineOfSight, withEnemy.Apply(new UsePowerCommand("bow", 2)).Refusal);

        var withAlly = Encounter.Create(1, new FightSetup([hero, ally], [enemies[1]], new RulesConfig(),
            Layout: new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 3), new Pos(3, 3)], [new Pos(6, 3)])));
        while (withAlly.CurrentActor!.Index != 0) withAlly.Apply(new EndTurnCommand());
        Assert.True(withAlly.PreviewPower("bow")!.Options.Single().Valid);   // the ally at (3,3) does not block

        var off = Encounter.Create(1, new FightSetup([hero], enemies, new RulesConfig { EnemiesScreen = false },
            Layout: new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 3)], [new Pos(3, 3), new Pos(6, 3)])));
        Assert.True(off.PreviewPower("bow")!.Options.Single(o => o.Target == 2).Valid);   // switched off: walls only
    }

    [Fact]
    public void A_melee_attack_lists_only_what_is_within_reach()
    {
        var hero = Def("hero", 15, 6, Atk("sword", AttackKind.Melee, 4, 9, basic: true));
        // +4 against AC 20 needs 16: 5 of 20 faces: 25 %
        var e = Fight(Open8, hero, new Pos(3, 3), (20, new Pos(4, 4)), (20, new Pos(5, 5)));
        var p = e.PreviewPower("sword")!;
        var only = Assert.Single(p.Options);
        Assert.Equal(1, only.Target);
        Assert.Equal(0.25, only.Affected[0].HitChance, 9);
    }

    [Fact]
    public void The_hit_chance_never_leaves_five_to_ninety_five_percent()
    {
        var hero = Def("hero", 15, 6, Atk("hit", AttackKind.Melee, 30, 9, basic: true), Atk("miss", AttackKind.Melee, -20, 9));
        var e = Fight(Open8, hero, new Pos(3, 3), (10, new Pos(4, 3)));
        Assert.Equal(0.95, e.PreviewPower("hit")!.Options[0].Affected[0].HitChance, 9);
        Assert.Equal(0.05, e.PreviewPower("miss")!.Options[0].Affected[0].HitChance, 9);
    }

    [Fact]
    public void A_burst_hits_everyone_in_range_it_can_see()
    {
        var rows = (string[])Open8.Clone();
        rows[0] = ".#......";                                   // a wall at (1,0)
        var hero = Def("hero", 15, 6, Atk("burst", AttackKind.Close, 10, 7, range: 2, shape: CloseShape.Burst, usage: AttackUsage.Encounter));
        var e = Fight(rows, hero, new Pos(0, 0), (15, new Pos(2, 0)), (15, new Pos(0, 2)), (15, new Pos(3, 3)), (15, new Pos(1, 1)));
        var p = e.PreviewPower("burst")!;
        Assert.Equal("burst", p.Shape);
        var o = Assert.Single(p.Options);
        Assert.Null(o.Origin);
        Assert.Equal([0, 1, 3], o.Affected.Select(a => a.Unit - 1).OrderBy(x => x));      // the foe at (3,3) is 3 squares away
        Assert.False(o.Affected.Single(a => a.Unit == 1).LineOfSight);                    // (2,0) is behind the wall at (1,0)
        Assert.True(o.Affected.Single(a => a.Unit == 2).LineOfSight);
        Assert.True(o.Valid);
        // the command hits exactly those who are seen
        var used = e.Apply(new UsePowerCommand("burst")).Events.OfType<PowerUsed>().Single();
        Assert.Equal([2, 4], used.Targets.OrderBy(x => x));
    }

    [Fact]
    public void An_area_can_be_centred_on_every_visible_square_in_range()
    {
        var hero = Def("hero", 15, 6, Atk("fireball", AttackKind.Area, 10, 8, range: 6, radius: 1, usage: AttackUsage.Encounter));
        var e = FightWith(new RulesConfig { EnemiesScreen = false }, Open8, hero, new Pos(0, 0), (15, new Pos(4, 4)), (15, new Pos(5, 4)), (15, new Pos(7, 4)));   // walls only: the enemies on the lines are not the point here
        var p = e.PreviewPower("fireball")!;
        Assert.Equal("area", p.Shape);
        Assert.Equal(1, p.Radius);
        Assert.Equal(49, p.Options.Count);                     // centres (0..6, 0..6)

        PowerOption At(int x, int y) => p.Options.Single(o => o.Origin == new Pos(x, y));
        Assert.Equal([1, 2], At(5, 4).Affected.Select(a => a.Unit).OrderBy(x => x));           // radius 1 around (5,4): (4,4) and (5,4)
        Assert.Equal([2, 3], At(6, 4).Affected.Select(a => a.Unit).OrderBy(x => x));           // (5,4) and (7,4)
        Assert.Equal([1, 2], At(4, 4).Affected.Select(a => a.Unit).OrderBy(x => x));
        Assert.Empty(At(0, 0).Affected);
        Assert.False(At(0, 0).Valid);
        Assert.True(At(5, 4).Valid);
        Assert.All(At(5, 4).Affected, a => Assert.Equal(0.80, a.HitChance, 9));
    }

    [Fact]
    public void An_area_does_not_reach_around_a_wall_next_to_its_centre()
    {
        var rows = (string[])Open8.Clone();
        rows[3] = ".....#..";                                   // a wall at (5,3)
        var hero = Def("hero", 15, 6, Atk("fireball", AttackKind.Area, 10, 8, range: 6, radius: 2, usage: AttackUsage.Encounter));
        var e = Fight(rows, hero, new Pos(0, 0), (15, new Pos(5, 2)), (15, new Pos(5, 5)));
        var o = e.PreviewPower("fireball")!.Options.Single(x => x.Origin == new Pos(5, 4));
        Assert.False(o.Affected.Single(a => a.Unit == 1).LineOfSight);   // (5,2) is behind the wall at (5,3), seen from (5,4)
        Assert.True(o.Affected.Single(a => a.Unit == 2).LineOfSight);
        Assert.True(o.Valid);
    }

    [Fact]
    public void A_blast_square_must_touch_the_hero_and_the_counts_come_out_by_hand()
    {
        var hero = Def("hero", 15, 6, Atk("wave", AttackKind.Close, 10, 6, range: 3, shape: CloseShape.Blast, usage: AttackUsage.Encounter));
        var e = Fight(Open8, hero, new Pos(3, 3), (15, new Pos(4, 3)), (15, new Pos(4, 4)));
        var p = e.PreviewPower("wave")!;
        Assert.Equal("blast", p.Shape);
        Assert.Equal(16, p.Options.Count);                    // the 16 positions of a 3 x 3 square that touches the hero's square
        Assert.Equal(3, p.Options.Count(o => o.Affected.Any(a => a.Unit == 1)));
        Assert.Equal(5, p.Options.Count(o => o.Affected.Any(a => a.Unit == 2)));
        Assert.Equal([new Pos(4, 1), new Pos(4, 2), new Pos(4, 3)], p.Options.Where(o => o.Affected.Any(a => a.Unit == 1)).Select(o => o.Origin!.Value).OrderBy(q => q.Y));
        var both = p.Options.Single(o => o.Origin == new Pos(4, 2));
        Assert.Equal([1, 2], both.Affected.Select(a => a.Unit).OrderBy(x => x));
        Assert.True(e.Apply(new UsePowerCommand("wave", Origin: new Pos(4, 2))).Ok);
    }

    [Fact]
    public void A_power_that_cannot_be_used_says_why()
    {
        var hero = Def("hero", 15, 6, Atk("bolt", AttackKind.Ranged, 10, 12, range: 6, basic: true), Atk("smash", AttackKind.Melee, 10, 20, usage: AttackUsage.Encounter));
        var e = Fight(Open8, hero, new Pos(3, 3), (15, new Pos(4, 3)));
        var before = e.GetLegalActions()!;
        Assert.All(before.Powers, p => Assert.True(p.Usable));
        Assert.True(before.CanMove);
        Assert.False(before.CanSurge);                          // no pool, and nothing to heal

        Assert.True(e.Apply(new UsePowerCommand("smash", 1)).Ok);
        var after = e.GetLegalActions()!;
        Assert.All(after.Powers, p => Assert.False(p.Usable));
        Assert.Equal(Refusal.PowerUsed, after.Powers.Single(p => p.AttackId == "smash").WhyNot);   // an encounter power, used
        Assert.Equal(Refusal.ActionSpent, after.Powers.Single(p => p.AttackId == "bolt").WhyNot);  // the standard action, spent
        Assert.False(e.PreviewPower("bolt")!.Usable);
        Assert.Equal(Refusal.ActionSpent, e.PreviewPower("bolt")!.WhyNot);
    }

    // ------------------------------------------------------------------ auras

    [Fact]
    public void Aura_zones_cover_the_squares_in_reach_and_the_creatures_in_them()
    {
        var rules = new RulesConfig();
        var party = DungeonFactory.Party(rules, 5, ["fighter:human:ally", "mage", "rogue", "cleric"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var foe = Def("foe", 15, 6);
        // heroes: (0,0) carries Rally; (4,4) is 4 squares away (inside, the radius at level 5 is 4); (5,5) is 5 away (outside); (3,0) inside
        var layout = new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 0), new Pos(4, 4), new Pos(5, 5), new Pos(3, 0)], [new Pos(7, 7)]);
        var e = Encounter.Create(1, new FightSetup(party, [foe], rules, Layout: layout));
        var zone = Assert.Single(e.GetAuraZones());
        Assert.Equal(0, zone.Unit);
        Assert.Equal("Rally", zone.Aura);
        Assert.Equal(AuraSide.Ally, zone.Side);
        Assert.Equal(4, zone.Radius);
        Assert.Equal(25, zone.Tiles.Count);                    // x and y from 0 to 4, no walls
        Assert.Equal([0, 1, 3], zone.Covered.OrderBy(x => x));
    }

    [Fact]
    public void An_enemy_aura_covers_the_other_side_and_no_zone_without_auras()
    {
        var rules = new RulesConfig();
        var party = DungeonFactory.Party(rules, 5, ["fighter:human:enemy"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var layout = new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 0)], [new Pos(3, 3), new Pos(7, 7)]);
        var e = Encounter.Create(1, new FightSetup(party, [Def("a", 15, 6), Def("b", 15, 6)], rules, Layout: layout));
        var zone = Assert.Single(e.GetAuraZones());
        Assert.Equal(AuraSide.Enemy, zone.Side);
        Assert.Equal([1], zone.Covered);                       // only the foe at (3,3) is within 4 squares

        var off = Encounter.Create(1, new FightSetup(party, [Def("a", 15, 6)], new RulesConfig { AurasEnabled = false }, Layout: layout));
        Assert.Empty(off.GetAuraZones());
    }

    // ------------------------------------------------------------------ previews and the engine agree

    [Fact]
    public void Previews_agree_with_what_the_engine_does_in_whole_fights()
    {
        int moves = 0, attacks = 0;
        for (int seed = 0; seed < 25; seed++)
        {
            var rules = new RulesConfig();
            var party = DungeonFactory.Party(rules, 12, ["fighter:human:ally", "scout", "wizard", "cleric:elf:ally"], Distribution.Balanced).Select(b => b.Definition).ToArray();
            var foes = Enumerable.Range(0, 3).Select(i => DungeonFactory.Monster(rules, 12, i + 1)).ToArray();
            var e = Encounter.Create(seed, new FightSetup(party, foes, rules, Surges: new SurgeBudget { Left = 3 })) ;
            e.RecordEvents = true;

            while (!e.IsOver)
            {
                var hero = e.CurrentActor!;
                var cmd = e.BotCommand()!;
                switch (cmd)
                {
                    case MoveCommand m:
                    {
                        var preview = e.PreviewMove(m.ShiftForPower)!;
                        var end = m.Path[^1];
                        var tile = preview.At(end);
                        Assert.NotNull(tile);
                        Assert.True(tile!.CanStop);
                        int cost = Enumerable.Range(0, m.Path.Count).Sum(i => e.Map.StepCost(i == 0 ? hero.Pos : m.Path[i - 1], m.Path[i])!.Value);
                        Assert.Equal(cost, tile.Cost);                       // the cheapest way costs what the bot's way costs
                        var viaPreview = preview.PathTo(end)!;
                        Assert.Equal(cost, viaPreview.Count == 0 ? 0 : Enumerable.Range(0, viaPreview.Count).Sum(i => e.Map.StepCost(i == 0 ? hero.Pos : viaPreview[i - 1], viaPreview[i])!.Value));
                        moves++;
                        break;
                    }
                    case UsePowerCommand u:
                    {
                        var preview = e.PreviewPower(u.AttackId, u.Mastery)!;
                        Assert.True(preview.Usable);
                        var option = preview.Options.Single(o => o.Target == u.Target && o.Origin == u.Origin);
                        Assert.True(option.Valid);
                        var expected = option.Affected.Where(a => a.LineOfSight).Select(a => a.Unit).OrderBy(x => x).ToArray();
                        var legal = e.GetLegalActions()!;
                        Assert.True(legal.Powers.Single(p => p.AttackId == u.AttackId).Usable);
                        int mark = e.Events.Count;
                        var result = e.Apply(cmd);
                        Assert.True(result.Ok);
                        var used = result.Events.OfType<PowerUsed>().Single();
                        Assert.Equal(expected, used.Targets.OrderBy(x => x).ToArray());
                        foreach (var roll in result.Events.OfType<AttackRolled>().Where(r => r.Unit == hero.Index))
                        {
                            // the chance the preview gave is the one the roll was made against
                            double chance = Rules.HitChance(roll.AttackBonus, roll.Defense);
                            var a = option.Affected.Single(x => x.Unit == roll.Target);
                            if (roll.Note is null) Assert.Equal(chance, a.HitChance, 9);
                        }
                        attacks++;
                        continue;
                    }
                }
                Assert.True(e.Apply(cmd).Ok);
            }
        }
        Assert.True(moves > 100 && attacks > 100, $"{moves} moves, {attacks} attacks");
    }
}
