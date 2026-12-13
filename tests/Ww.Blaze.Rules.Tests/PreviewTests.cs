using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using System.Threading.Tasks;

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

    private static Encounter Fight(string[] rows, CreatureDefinition hero, Pos heroAt, params (int Ac, Pos At)[] foes) => FightWith(new RulesConfig { DiagonalExtra = 0, SpeedShift = 0, RangeScale = 1 }, rows, hero, heroAt, foes);

    private static Encounter FightWith(RulesConfig rules, string[] rows, CreatureDefinition hero, Pos heroAt, params (int Ac, Pos At)[] foes)
    {
        var enemies = foes.Select((f, i) => Def("foe" + i, f.Ac, 6)).ToArray();     // no attacks: they stand still
        var layout = new FightLayout(BattleMap.FromRows(rows), [heroAt], foes.Select(f => f.At).ToArray());
        var e = Encounter.Create(1, new FightSetup([hero], enemies, rules, Layout: layout));
        e.RecordEvents = true;
        if (!ReferenceEquals(e.CurrentActor, e.Combatants[0])) throw new InvalidOperationException("the hero must act first");                // the hero is first: the only one who can act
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

    [Test]
    public async Task Reach_costs_follow_walls_rubble_and_corner_cutting()
    {
        // hero speed 4 at (0,0); worked out by hand: a diagonal may not cut the wall corner at (1,1), rubble costs 2
        var hero = Def("hero", 15, 4, Atk("hit", AttackKind.Melee, 10, 12, basic: true));
        var e = Fight(WithRubbleAt30(), hero, new Pos(0, 0), (15, new Pos(7, 7)));
        var move = e.PreviewMove()!;

        int? Cost(int x, int y) => move.At(new Pos(x, y))?.Cost;
        await Assert.That(move.Budget).IsEqualTo(4);
        await Assert.That(Cost(0, 0)).IsEqualTo(0);
        await Assert.That(Cost(1, 0)).IsEqualTo(1);
        await Assert.That(Cost(2, 0)).IsEqualTo(2);
        await Assert.That(Cost(3, 0)).IsEqualTo(4);     // the rubble square: 2 + 2
        await Assert.That(Cost(3, 1)).IsEqualTo(3);     // diagonal from (2,0)
        await Assert.That(Cost(4, 0)).IsEqualTo(4);     // from (3,1); through the rubble it would be 5
        await Assert.That(Cost(5, 0)).IsNull();
        await Assert.That(Cost(1, 1)).IsNull();         // the wall
        await Assert.That(Cost(2, 1)).IsEqualTo(3);     // (1,0) -> (2,1) would cut the wall corner, so around by (2,0)
        await Assert.That(Cost(1, 2)).IsEqualTo(3);     // (0,1) -> (1,2) would cut it as well
        await Assert.That(Cost(2, 2)).IsEqualTo(4);
        await Assert.That(Cost(3, 2)).IsEqualTo(4);
        await Assert.That(Cost(3, 3)).IsNull();
        await Assert.That(Cost(0, 4)).IsEqualTo(4);
        await Assert.That(Cost(2, 4)).IsEqualTo(4);
        await Assert.That(move.At(new Pos(3, 0))!.From).IsEqualTo(new Pos(2, 0));
        await Assert.That(move.At(new Pos(4, 0))!.From).IsEqualTo(new Pos(3, 1));
        await Assert.That(move.At(new Pos(0, 0))!.From).IsNull();
    }

    [Test]
    public async Task A_path_from_the_preview_is_a_command_the_engine_accepts()
    {
        var hero = Def("hero", 15, 4, Atk("hit", AttackKind.Melee, 10, 12, basic: true));
        var e = Fight(WithRubbleAt30(), hero, new Pos(0, 0), (15, new Pos(7, 7)));
        var path = e.PreviewMove()!.PathTo(new Pos(4, 0))!;
        await Assert.That(path).IsEquivalentTo([new Pos(1, 0), new Pos(2, 0), new Pos(3, 1), new Pos(4, 0)], CollectionOrdering.Matching);   // the only cheapest way: through the rubble would cost 5
        var r = e.Apply(new MoveCommand(path));
        await Assert.That(r.Ok).IsTrue();
        await Assert.That(e.Combatants[0].Pos).IsEqualTo(new Pos(4, 0));
        await Assert.That(e.PreviewMove()!.Budget).IsEqualTo(0);
        await Assert.That(e.PreviewMove()!.PathTo(new Pos(5, 0))).IsNull();
    }

    [Test]
    public async Task An_enemy_blocks_the_way_and_an_ally_blocks_only_the_stop()
    {
        var hero = Def("hero", 15, 4, Atk("hit", AttackKind.Melee, 10, 12, basic: true));
        // an enemy at (2,0): the east is only reachable around the south end of the wall
        var e = Fight(Reach, hero, new Pos(0, 0), (15, new Pos(2, 0)));
        var move = e.PreviewMove()!;
        await Assert.That(move.At(new Pos(2, 0))).IsNull();                  // not enterable
        await Assert.That(move.At(new Pos(2, 1))).IsNull();
        await Assert.That(move.At(new Pos(3, 1))).IsNull();
        await Assert.That(move.At(new Pos(2, 2))!.Cost).IsEqualTo(4);        // (0,1) (0,2) (1,2) (2,2)
        await Assert.That(move.PathTo(new Pos(2, 0))).IsNull();
    }

    [Test]
    public async Task An_ally_square_can_be_walked_through_but_not_stopped_on()
    {
        var hero = Def("hero", 15, 4, Atk("hit", AttackKind.Melee, 10, 12, basic: true));
        var ally = Def("ally", 15, 4, Atk("hit", AttackKind.Melee, 10, 12, basic: true));
        var layout = new FightLayout(BattleMap.FromRows(Reach), [new Pos(0, 0), new Pos(1, 0)], [new Pos(7, 7)]);
        var e = Encounter.Create(1, new FightSetup([hero, ally], [Def("foe", 15, 6)], new RulesConfig(), Layout: layout));
        // either hero may be first; only the one at (0,0) is of interest
        while (e.CurrentActor!.Index != 0) e.Apply(new EndTurnCommand());
        var move = e.PreviewMove()!;
        var ahead = move.At(new Pos(1, 0))!;
        await Assert.That(ahead.CanStop).IsFalse();
        await Assert.That(ahead.Cost).IsEqualTo(1);
        await Assert.That(move.At(new Pos(2, 0))!.Cost).IsEqualTo(2);        // through the ally
        await Assert.That(move.PathTo(new Pos(1, 0))).IsNull();
        await Assert.That(e.Apply(new MoveCommand([new Pos(1, 0)])).Refusal).IsEqualTo(Refusal.BadPath);
        await Assert.That(e.Apply(new MoveCommand([new Pos(1, 0), new Pos(2, 0)])).Ok).IsTrue();
    }

    // ------------------------------------------------------------------ PreviewPower

    private static readonly string[] Open8 = Enumerable.Repeat("........", 8).ToArray();

    [Test]
    public async Task A_ranged_attack_lists_targets_in_range_and_marks_the_one_behind_a_wall()
    {
        var rows = (string[])Open8.Clone();
        rows[3] = "...#....";                                   // a wall at (3,3)
        var hero = Def("hero", 15, 6, Atk("bow", AttackKind.Ranged, 10, 12, range: 6, basic: true));
        // +10 against AC 15: needs 5 on the d20, 16 of 20 faces: 80 %. AC 18 needs 8, 13 of 20: 65 %.
        var e = Fight(rows, hero, new Pos(0, 3), (15, new Pos(5, 0)), (18, new Pos(5, 3)), (15, new Pos(7, 7)));
        var p = e.PreviewPower("bow")!;

        await Assert.That(p.Shape).IsEqualTo("single");
        await Assert.That(p.Usable).IsTrue();
        await Assert.That(p.Range).IsEqualTo(6);
        await Assert.That(p.Options.Count).IsEqualTo(2);                       // (7,7) is 7 squares away
        var seen = p.Options.Single(o => o.Target == 1);
        await Assert.That(seen.Valid).IsTrue();
        var a = await Assert.That(seen.Affected).HasSingleItem();
        await Assert.That(a.LineOfSight).IsTrue();
        await Assert.That(a.HitChance).IsEqualTo(0.80);
        await Assert.That((a.DamageMin, a.DamageMax)).IsEqualTo((12, 12));

        var hidden = p.Options.Single(o => o.Target == 2);      // the wall at (3,3) is on the row between (0,3) and (5,3)
        await Assert.That(hidden.Valid).IsFalse();
        await Assert.That(hidden.Affected[0].LineOfSight).IsFalse();
        await Assert.That(hidden.Affected[0].HitChance).IsEqualTo(0);
        await Assert.That(e.Apply(new UsePowerCommand("bow", 2)).Refusal).IsEqualTo(Refusal.NoLineOfSight);
    }

    [Test]
    public async Task Approach_lists_the_squares_the_hero_can_walk_to_and_still_use_a_ranged_power()
    {
        var rows = Enumerable.Repeat(new string('.', 16), 16).ToArray();
        var hero = Def("hero", 15, 6, Atk("bow", AttackKind.Ranged, 10, 12, range: 6, basic: true));
        var e = Fight(rows, hero, new Pos(0, 3), (15, new Pos(8, 3)), (15, new Pos(15, 3)));
        int speed = e.PreviewMove()!.Budget;

        // in range already: nothing to walk
        var near = e.PreviewApproach("bow", new Pos(5, 3))!;
        await Assert.That(near.InRange).IsTrue();

        // 8 squares away with range 6: any square within 6 of it, that the walk reaches
        var far = e.PreviewApproach("bow", new Pos(8, 3))!;
        await Assert.That(far.InRange).IsFalse();
        await Assert.That(far.Range).IsEqualTo(6);
        await Assert.That(far.Tiles.Count > 0).IsTrue();
        await Assert.That(far.Tiles.All(t => t.Pos.DistanceTo(new Pos(8, 3)) <= 6 && t.Cost <= speed && t.CanStop)).IsTrue();
        await Assert.That(far.Tiles.Min(t => t.Cost)).IsEqualTo(2);       // (2,3) is the nearest square in range

        // 15 squares away: even the whole walk is short; the answer says by how many squares
        var beyond = e.PreviewApproach("bow", new Pos(15, 3))!;
        await Assert.That(beyond.Tiles).IsEmpty();
        await Assert.That(beyond.Short).IsEqualTo(15 - 6 - speed);
        await Assert.That(e.PreviewApproach("nope", new Pos(8, 3))).IsNull();
    }

    [Test]
    public async Task Approach_works_for_melee_area_burst_and_blast_powers_too()
    {
        var rows = Enumerable.Repeat(new string('.', 16), 16).ToArray();
        var hero = Def("hero", 15, 6,
            Atk("sword", AttackKind.Melee, 10, 8, basic: true),
            Atk("bomb", AttackKind.Area, 10, 6, range: 4, radius: 1, usage: AttackUsage.Encounter),
            Atk("burst", AttackKind.Close, 10, 7, range: 2, shape: CloseShape.Burst, usage: AttackUsage.Encounter),
            Atk("wave", AttackKind.Close, 10, 6, range: 3, shape: CloseShape.Blast, usage: AttackUsage.Encounter));
        var e = Fight(rows, hero, new Pos(0, 3), (15, new Pos(6, 3)));
        var foe = new Pos(6, 3);

        // each is out of reach from (0,3) but within the walk (speed 6), and every square offered is one the power works from
        var melee = e.PreviewApproach("sword", foe)!;
        await Assert.That(melee.InRange).IsFalse();
        await Assert.That(melee.Tiles.Count > 0 && melee.Tiles.All(t => t.Pos.DistanceTo(foe) <= 1)).IsTrue();

        var area = e.PreviewApproach("bomb", foe)!;
        await Assert.That(area.InRange).IsFalse();
        await Assert.That(area.Tiles.Count > 0 && area.Tiles.All(t => t.Pos.DistanceTo(foe) <= 4)).IsTrue();

        var burst = e.PreviewApproach("burst", foe)!;
        await Assert.That(burst.InRange).IsFalse();
        await Assert.That(burst.Range).IsEqualTo(2);
        await Assert.That(burst.Tiles.Count > 0 && burst.Tiles.All(t => t.Pos.DistanceTo(foe) <= 2)).IsTrue();

        var blast = e.PreviewApproach("wave", foe)!;
        await Assert.That(blast.InRange).IsFalse();
        await Assert.That(blast.Tiles.Count > 0 && blast.Tiles.All(t => t.Pos.DistanceTo(foe) <= 3 && t.Pos != foe)).IsTrue();
        await Assert.That(blast.Tiles.Min(t => t.Cost)).IsEqualTo(3);       // (3,3) is the nearest square that is 3 away

        // already inside the blast: nothing to walk
        await Assert.That(e.PreviewApproach("wave", new Pos(2, 3))!.InRange).IsTrue();
    }

    [Test]
    public async Task An_enemy_on_the_line_blocks_a_ranged_attack_but_an_ally_does_not()
    {
        var bow = Atk("bow", AttackKind.Ranged, 10, 12, range: 8, basic: true);
        var hero = Def("hero", 15, 6, bow);
        var ally = Def("ally", 15, 6, bow);
        // the hero at (0,3) shoots along row 3: the far foe stands at (6,3); (3,3) holds an enemy in the first case and an ally in the second
        var enemies = new[] { Def("near", 15, 6), Def("far", 15, 6) };
        var withEnemy = Encounter.Create(1, new FightSetup([hero], enemies, new RulesConfig(),
            Layout: new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 3)], [new Pos(3, 3), new Pos(6, 3)])));
        var p = withEnemy.PreviewPower("bow")!;
        await Assert.That(p.Options.Single(o => o.Target == 1).Valid).IsTrue();          // the near foe is in the clear
        var behind = p.Options.Single(o => o.Target == 2);                 // the far foe is behind it
        await Assert.That(behind.Valid).IsFalse();
        await Assert.That(withEnemy.Apply(new UsePowerCommand("bow", 2)).Refusal).IsEqualTo(Refusal.NoLineOfSight);

        var withAlly = Encounter.Create(1, new FightSetup([hero, ally], [enemies[1]], new RulesConfig(),
            Layout: new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 3), new Pos(3, 3)], [new Pos(6, 3)])));
        while (withAlly.CurrentActor!.Index != 0) withAlly.Apply(new EndTurnCommand());
        await Assert.That(withAlly.PreviewPower("bow")!.Options.Single().Valid).IsTrue();   // the ally at (3,3) does not block

        var off = Encounter.Create(1, new FightSetup([hero], enemies, new RulesConfig { EnemiesScreen = false },
            Layout: new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 3)], [new Pos(3, 3), new Pos(6, 3)])));
        await Assert.That(off.PreviewPower("bow")!.Options.Single(o => o.Target == 2).Valid).IsTrue();   // switched off: walls only
    }

    [Test]
    public async Task A_natural_20_multiplies_the_damage_of_the_hit_and_nothing_else_does()
    {
        var hero = Def("hero", 15, 6, Atk("sword", AttackKind.Melee, 4, 9, basic: true));
        foreach (int mult in new[] { 2, 1 })
        {
            int crits = 0, plain = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                var rules = new RulesConfig { CritMultiplier = mult, DiagonalExtra = 0, SpeedShift = 0, RangeScale = 1 };
                var e = Encounter.Create(seed, new FightSetup([hero], [Def("foe", 20, 6)], rules, Layout: new FightLayout(BattleMap.FromRows(Open8), [new Pos(3, 3)], [new Pos(4, 3)])));
                e.RecordEvents = true;
                var r = e.Apply(new UsePowerCommand("sword", 1));
                await Assert.That(r.Refusal).IsEqualTo(Refusal.None);
                var roll = r.Events.OfType<AttackRolled>().Single();
                if (!roll.Hit) continue;
                var parts = r.Events.OfType<DamageDealt>().First().Parts;
                if (roll.D20 == 20) { crits++; await Assert.That(parts.Sum(p => p.Value)).IsEqualTo(9 * mult); }
                else { plain++; await Assert.That(parts.Sum(p => p.Value)).IsEqualTo(9); }
            }
            await Assert.That(crits > 0).IsTrue();
            await Assert.That(plain > 0).IsTrue();
        }
    }

    [Test]
    public async Task Flanking_adds_to_a_melee_attack_when_an_ally_stands_on_the_opposite_side()
    {
        var sword = Atk("sword", AttackKind.Melee, 4, 9, basic: true);
        var hero = Def("hero", 15, 6, sword);
        var ally = Def("ally", 15, 6, sword);
        var foe = Def("foe", 20, 6);

        double Chance(RulesConfig rules, Pos allyAt)
        {
            var e = Encounter.Create(1, new FightSetup([hero, ally], [foe], rules, Layout: new FightLayout(BattleMap.FromRows(Open8), [new Pos(3, 3), allyAt], [new Pos(4, 3)])));
            while (e.CurrentActor!.Index != 0) e.Apply(new EndTurnCommand());
            return e.PreviewPower("sword")!.Options.Single().Affected[0].HitChance;
        }

        var on = new RulesConfig { DiagonalExtra = 0, SpeedShift = 0, RangeScale = 1 };
        await Assert.That(Chance(on, new Pos(5, 3))).IsEqualTo(0.35);                                      // +4 against AC 20 is 25 %: flanked +6 is 35 %
        await Assert.That(Chance(on, new Pos(5, 4))).IsEqualTo(0.25);                                      // not on the opposite square
        await Assert.That(Chance(new RulesConfig { DiagonalExtra = 0, SpeedShift = 0, RangeScale = 1, FlankBonus = 0 }, new Pos(5, 3))).IsEqualTo(0.25);   // the rule off
    }

    [Test]
    public async Task A_melee_attack_lists_only_what_is_within_reach()
    {
        var hero = Def("hero", 15, 6, Atk("sword", AttackKind.Melee, 4, 9, basic: true));
        // +4 against AC 20 needs 16: 5 of 20 faces: 25 %
        var e = Fight(Open8, hero, new Pos(3, 3), (20, new Pos(4, 4)), (20, new Pos(5, 5)));
        var p = e.PreviewPower("sword")!;
        var only = await Assert.That(p.Options).HasSingleItem();
        await Assert.That(only.Target).IsEqualTo(1);
        await Assert.That(only.Affected[0].HitChance).IsEqualTo(0.25);
    }

    [Test]
    public async Task The_hit_chance_never_leaves_five_to_ninety_five_percent()
    {
        var hero = Def("hero", 15, 6, Atk("hit", AttackKind.Melee, 30, 9, basic: true), Atk("miss", AttackKind.Melee, -20, 9));
        var e = Fight(Open8, hero, new Pos(3, 3), (10, new Pos(4, 3)));
        await Assert.That(e.PreviewPower("hit")!.Options[0].Affected[0].HitChance).IsEqualTo(0.95);
        await Assert.That(e.PreviewPower("miss")!.Options[0].Affected[0].HitChance).IsEqualTo(0.05);
    }

    [Test]
    public async Task A_burst_hits_everyone_in_range_it_can_see()
    {
        var rows = (string[])Open8.Clone();
        rows[0] = ".#......";                                   // a wall at (1,0)
        var hero = Def("hero", 15, 6, Atk("burst", AttackKind.Close, 10, 7, range: 2, shape: CloseShape.Burst, usage: AttackUsage.Encounter));
        var e = Fight(rows, hero, new Pos(0, 0), (15, new Pos(2, 0)), (15, new Pos(0, 2)), (15, new Pos(3, 3)), (15, new Pos(1, 1)));
        var p = e.PreviewPower("burst")!;
        await Assert.That(p.Shape).IsEqualTo("burst");
        var o = await Assert.That(p.Options).HasSingleItem();
        await Assert.That(o.Origin).IsNull();
        await Assert.That(o.Affected.Select(a => a.Unit - 1).OrderBy(x => x)).IsEquivalentTo([0, 1, 3], CollectionOrdering.Matching);      // the foe at (3,3) is 3 squares away
        await Assert.That(o.Affected.Single(a => a.Unit == 1).LineOfSight).IsFalse();                    // (2,0) is behind the wall at (1,0)
        await Assert.That(o.Affected.Single(a => a.Unit == 2).LineOfSight).IsTrue();
        await Assert.That(o.Valid).IsTrue();
        // the command hits exactly those who are seen
        var used = e.Apply(new UsePowerCommand("burst")).Events.OfType<PowerUsed>().Single();
        await Assert.That(used.Targets.OrderBy(x => x)).IsEquivalentTo([2, 4], CollectionOrdering.Matching);
    }

    [Test]
    public async Task An_area_can_be_centred_on_every_visible_square_in_range()
    {
        var hero = Def("hero", 15, 6, Atk("fireball", AttackKind.Area, 10, 8, range: 6, radius: 1, usage: AttackUsage.Encounter));
        var e = FightWith(new RulesConfig { EnemiesScreen = false }, Open8, hero, new Pos(0, 0), (15, new Pos(4, 4)), (15, new Pos(5, 4)), (15, new Pos(7, 4)));   // walls only: the enemies on the lines are not the point here
        var p = e.PreviewPower("fireball")!;
        await Assert.That(p.Shape).IsEqualTo("area");
        await Assert.That(p.Radius).IsEqualTo(1);
        await Assert.That(p.Options.Count).IsEqualTo(49);                     // centres (0..6, 0..6)

        PowerOption At(int x, int y) => p.Options.Single(o => o.Origin == new Pos(x, y));
        await Assert.That(At(5, 4).Affected.Select(a => a.Unit).OrderBy(x => x)).IsEquivalentTo([1, 2], CollectionOrdering.Matching);           // radius 1 around (5,4): (4,4) and (5,4)
        await Assert.That(At(6, 4).Affected.Select(a => a.Unit).OrderBy(x => x)).IsEquivalentTo([2, 3], CollectionOrdering.Matching);           // (5,4) and (7,4)
        await Assert.That(At(4, 4).Affected.Select(a => a.Unit).OrderBy(x => x)).IsEquivalentTo([1, 2], CollectionOrdering.Matching);
        await Assert.That(At(0, 0).Affected).IsEmpty();
        await Assert.That(At(0, 0).Valid).IsFalse();
        await Assert.That(At(5, 4).Valid).IsTrue();
        foreach (var a in At(5, 4).Affected) await Assert.That(a.HitChance).IsEqualTo(0.80);
    }

    [Test]
    public async Task An_area_does_not_reach_around_a_wall_next_to_its_centre()
    {
        var rows = (string[])Open8.Clone();
        rows[3] = ".....#..";                                   // a wall at (5,3)
        var hero = Def("hero", 15, 6, Atk("fireball", AttackKind.Area, 10, 8, range: 6, radius: 2, usage: AttackUsage.Encounter));
        var e = Fight(rows, hero, new Pos(0, 0), (15, new Pos(5, 2)), (15, new Pos(5, 5)));
        var o = e.PreviewPower("fireball")!.Options.Single(x => x.Origin == new Pos(5, 4));
        await Assert.That(o.Affected.Single(a => a.Unit == 1).LineOfSight).IsFalse();   // (5,2) is behind the wall at (5,3), seen from (5,4)
        await Assert.That(o.Affected.Single(a => a.Unit == 2).LineOfSight).IsTrue();
        await Assert.That(o.Valid).IsTrue();
    }

    [Test]
    public async Task A_blast_square_must_touch_the_hero_and_the_counts_come_out_by_hand()
    {
        var hero = Def("hero", 15, 6, Atk("wave", AttackKind.Close, 10, 6, range: 3, shape: CloseShape.Blast, usage: AttackUsage.Encounter));
        var e = Fight(Open8, hero, new Pos(3, 3), (15, new Pos(4, 3)), (15, new Pos(4, 4)));
        var p = e.PreviewPower("wave")!;
        await Assert.That(p.Shape).IsEqualTo("blast");
        await Assert.That(p.Options.Count).IsEqualTo(16);                    // the 16 positions of a 3 x 3 square that touches the hero's square
        await Assert.That(p.Options.Count(o => o.Affected.Any(a => a.Unit == 1))).IsEqualTo(3);
        await Assert.That(p.Options.Count(o => o.Affected.Any(a => a.Unit == 2))).IsEqualTo(5);
        await Assert.That(p.Options.Where(o => o.Affected.Any(a => a.Unit == 1)).Select(o => o.Origin!.Value).OrderBy(q => q.Y)).IsEquivalentTo([new Pos(4, 1), new Pos(4, 2), new Pos(4, 3)], CollectionOrdering.Matching);
        var both = p.Options.Single(o => o.Origin == new Pos(4, 2));
        await Assert.That(both.Affected.Select(a => a.Unit).OrderBy(x => x)).IsEquivalentTo([1, 2], CollectionOrdering.Matching);
        await Assert.That(e.Apply(new UsePowerCommand("wave", Origin: new Pos(4, 2))).Ok).IsTrue();
    }

    [Test]
    public async Task A_power_that_cannot_be_used_says_why()
    {
        var hero = Def("hero", 15, 6, Atk("bolt", AttackKind.Ranged, 10, 12, range: 6, basic: true), Atk("smash", AttackKind.Melee, 10, 20, usage: AttackUsage.Encounter));
        var e = Fight(Open8, hero, new Pos(3, 3), (15, new Pos(4, 3)));
        var before = e.GetLegalActions()!;
        foreach (var p in before.Powers) await Assert.That(p.Usable).IsTrue();
        await Assert.That(before.CanMove).IsTrue();
        await Assert.That(before.CanSurge).IsFalse();                          // no pool, and nothing to heal

        await Assert.That(e.Apply(new UsePowerCommand("smash", 1)).Ok).IsTrue();
        var after = e.GetLegalActions()!;
        foreach (var p in after.Powers) await Assert.That(p.Usable).IsFalse();
        await Assert.That(after.Powers.Single(p => p.AttackId == "smash").WhyNot).IsEqualTo(Refusal.PowerUsed);   // an encounter power, used
        await Assert.That(after.Powers.Single(p => p.AttackId == "bolt").WhyNot).IsEqualTo(Refusal.ActionSpent);  // the standard action, spent
        await Assert.That(e.PreviewPower("bolt")!.Usable).IsFalse();
        await Assert.That(e.PreviewPower("bolt")!.WhyNot).IsEqualTo(Refusal.ActionSpent);
    }

    // ------------------------------------------------------------------ auras

    [Test]
    public async Task Aura_zones_cover_the_squares_in_reach_and_the_creatures_in_them()
    {
        var rules = new RulesConfig { DiagonalExtra = 0, SpeedShift = 0, RangeScale = 1 };
        var party = DungeonFactory.Party(rules, 5, ["fighter:human:ally", "mage", "rogue", "cleric"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var foe = Def("foe", 15, 6);
        // heroes: (0,0) carries Rally; (4,4) is 4 squares away (inside, the radius at level 5 is 4); (5,5) is 5 away (outside); (3,0) inside
        var layout = new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 0), new Pos(4, 4), new Pos(5, 5), new Pos(3, 0)], [new Pos(7, 7)]);
        var e = Encounter.Create(1, new FightSetup(party, [foe], rules, Layout: layout));
        var zone = await Assert.That(e.GetAuraZones()).HasSingleItem();
        await Assert.That(zone.Unit).IsEqualTo(0);
        await Assert.That(zone.Aura).IsEqualTo("Rally");
        await Assert.That(zone.Side).IsEqualTo(AuraSide.Ally);
        await Assert.That(zone.Radius).IsEqualTo(4);
        await Assert.That(zone.Tiles.Count).IsEqualTo(25);                    // x and y from 0 to 4, no walls
        await Assert.That(zone.Covered.OrderBy(x => x)).IsEquivalentTo([0, 1, 3], CollectionOrdering.Matching);
    }

    [Test]
    public async Task An_enemy_aura_covers_the_other_side_and_no_zone_without_auras()
    {
        var rules = new RulesConfig { DiagonalExtra = 0, SpeedShift = 0, RangeScale = 1 };
        var party = DungeonFactory.Party(rules, 5, ["fighter:human:enemy"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var layout = new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 0)], [new Pos(3, 3), new Pos(7, 7)]);
        var e = Encounter.Create(1, new FightSetup(party, [Def("a", 15, 6), Def("b", 15, 6)], rules, Layout: layout));
        var zone = await Assert.That(e.GetAuraZones()).HasSingleItem();
        await Assert.That(zone.Side).IsEqualTo(AuraSide.Enemy);
        await Assert.That(zone.Covered).IsEquivalentTo([1], CollectionOrdering.Matching);                       // only the foe at (3,3) is within 4 squares

        var off = Encounter.Create(1, new FightSetup(party, [Def("a", 15, 6)], new RulesConfig { AurasEnabled = false }, Layout: layout));
        await Assert.That(off.GetAuraZones()).IsEmpty();
    }

    // ------------------------------------------------------------------ previews and the engine agree

    [Test]
    public async Task Previews_agree_with_what_the_engine_does_in_whole_fights()
    {
        int moves = 0, attacks = 0;
        for (int seed = 0; seed < 25; seed++)
        {
            var rules = new RulesConfig { DiagonalExtra = 0, SpeedShift = 0, RangeScale = 1 };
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
                        await Assert.That(tile).IsNotNull();
                            await Assert.That(tile!.CanStop).IsTrue();
                            int cost = Enumerable.Range(0, m.Path.Count).Sum(i => e.Map.StepCost(i == 0 ? hero.Pos : m.Path[i - 1], m.Path[i])!.Value);
                        // a hero next to an enemy is held: his steps cost 1 whatever the square (flat), so the step costs below only apply when he starts free
                        bool free = !e.Combatants.Any(f => f.Alive && f.IsHero != hero.IsHero && hero.Pos.DistanceTo(f.Pos) <= 1);
                        if (free) await Assert.That(tile.Cost).IsEqualTo(cost);                       // the cheapest way costs what the bot's way costs
                            var viaPreview = preview.PathTo(end)!;
                        if (free) await Assert.That(viaPreview.Count == 0 ? 0 : Enumerable.Range(0, viaPreview.Count).Sum(i => e.Map.StepCost(i == 0 ? hero.Pos : viaPreview[i - 1], viaPreview[i])!.Value)).IsEqualTo(cost);
                            moves++;
                        break;
                    }
                    case UsePowerCommand u:
                    {
                        var preview = e.PreviewPower(u.AttackId, u.Mastery)!;
                        await Assert.That(preview.Usable).IsTrue();
                            var option = preview.Options.Single(o => o.Target == u.Target && o.Origin == u.Origin);
                        await Assert.That(option.Valid).IsTrue();
                            var expected = option.Affected.Where(a => a.LineOfSight).Select(a => a.Unit).OrderBy(x => x).ToArray();
                        var legal = e.GetLegalActions()!;
                        await Assert.That(legal.Powers.Single(p => p.AttackId == u.AttackId).Usable).IsTrue();
                            int mark = e.Events.Count;
                        var result = e.Apply(cmd);
                        await Assert.That(result.Ok).IsTrue();
                            var used = result.Events.OfType<PowerUsed>().Single();
                        await Assert.That(used.Targets.OrderBy(x => x).ToArray()).IsEquivalentTo(expected, CollectionOrdering.Matching);
                            foreach (var roll in result.Events.OfType<AttackRolled>().Where(r => r.Unit == hero.Index))
                        {
                            // the chance the preview gave is the one the roll was made against
                            double chance = Rules.HitChance(roll.AttackBonus, roll.Defense);
                            var a = option.Affected.Single(x => x.Unit == roll.Target);
                            if (roll.Note is null) await Assert.That(a.HitChance).IsEqualTo(chance);
                            }
                        attacks++;
                        continue;
                    }
                }
                await Assert.That(e.Apply(cmd).Ok).IsTrue();
            }
        }
        await Assert.That(moves > 100 && attacks > 100).IsTrue().Because($"{moves} moves, {attacks} attacks");
    }

    // ------------------------------------------------------------------ a scene to check diagonal melee

    /// <summary>
    /// The Assassin at (3,4) with two creatures side by side above him: one at (3,3) straight in front of him and one at (4,3) diagonally. The field is open and the foes stand still.
    /// Diagonal melee has reach 1 like any other direction, and no extra cost: both targets are valid for the basic attack and both are in range where he stands.
    /// </summary>
    [Test]
    public async Task The_assassin_can_hit_the_creature_in_front_and_the_one_diagonal_to_it()
    {
        var assassin = GenericHero.AtLevel(5, new RulesConfig()).As(HeroClasses.Assassin).Balanced().DefaultPowers().Build().Definition;
        var basic = assassin.Attacks.First(a => a.IsBasic);
        var e = Fight(Open8, assassin, new Pos(3, 4), (15, new Pos(3, 3)), (15, new Pos(4, 3)));
        var p = e.PreviewPower(basic.Id)!;

        await Assert.That(p.Usable).IsTrue();
        await Assert.That(p.Options.Count).IsEqualTo(2);
        await Assert.That(p.Options.All(o => o.Valid)).IsTrue();                       // in front and diagonal alike
        await Assert.That(e.PreviewApproach(basic.Id, new Pos(3, 3))!.InRange).IsTrue();
        await Assert.That(e.PreviewApproach(basic.Id, new Pos(4, 3))!.InRange).IsTrue();
    }

    /// <summary>
    /// The scene of the report: the Assassin at (4,3) with a creature right beside him at (5,3) and one above that at (5,2), diagonal to him. The creature beside him must not screen the diagonal one:
    /// the ray between neighbours has no square to pass through.
    /// </summary>
    [Test]
    public async Task A_creature_beside_the_hero_does_not_screen_the_diagonal_one_above_it()
    {
        var assassin = GenericHero.AtLevel(5, new RulesConfig()).As(HeroClasses.Assassin).Balanced().DefaultPowers().Build().Definition;
        var basic = assassin.Attacks.First(a => a.IsBasic);
        var e = Fight(Open8, assassin, new Pos(4, 3), (15, new Pos(5, 3)), (15, new Pos(5, 2)));
        var p = e.PreviewPower(basic.Id)!;

        await Assert.That(p.Options.Count).IsEqualTo(2);
        await Assert.That(p.Options.All(o => o.Valid)).IsTrue();
        await Assert.That(e.PreviewApproach(basic.Id, new Pos(5, 2))!.InRange).IsTrue();
    }

    [Test]
    public async Task Inspecting_an_enemy_rolls_perception_once_per_turn_and_returns_reachable_tiles_on_success()
    {
        // High Mind hero (Will = 30 -> +20 bonus) guarantees passing DC 10 vs level 1 foe unless nat 1; pick seed that doesn't roll 1
        var hero = new CreatureDefinition("hero", "Hero", 1, 10, 30, new Defenses(15, 10, 10, 30), new Movement(6),
            [Atk("hit", AttackKind.Melee, 10, 12, basic: true)]);
        var e = Fight(Reach, hero, new Pos(0, 0), (15, new Pos(4, 4)), (15, new Pos(6, 6)));

        var first = e.InspectEnemyMove(1)!;
        await Assert.That(first.AlreadyChecked).IsFalse();
        await Assert.That(first.Bonus).IsEqualTo(20);
        await Assert.That(first.Dc).IsEqualTo(10 + e.Combatants[1].Def.Level / 2);
        await Assert.That(first.Passed).IsTrue();
        await Assert.That(first.Tiles).Contains(new Pos(4, 4));
        await Assert.That(first.Tiles).DoesNotContain(new Pos(1, 1));   // wall

        // Second check in the same turn does not reroll
        var second = e.InspectEnemyMove(2)!;
        await Assert.That(second.AlreadyChecked).IsTrue();
        await Assert.That(second.Roll).IsEqualTo(first.Roll);
        await Assert.That(second.Passed).IsTrue();
        await Assert.That(second.Tiles).Contains(new Pos(6, 6));
    }

    [Test]
    public async Task Failed_perception_check_blocks_enemy_move_inspection_until_next_turn()
    {
        // Low Mind hero (Will = 10 -> +0 bonus) vs high level foe (level 40 -> DC 30): only nat 20 passes; seed 1 rolls < 20
        var hero = new CreatureDefinition("hero", "Hero", 1, 10, 30, new Defenses(15, 10, 10, 10), new Movement(6),
            [Atk("hit", AttackKind.Melee, 10, 12, basic: true)]);
        var foe = new CreatureDefinition("foe", "Foe", 40, 15, 100, new Defenses(15, 10, 10, 10), new Movement(6),
            [Atk("hit", AttackKind.Melee, 10, 12, basic: true)]);
        var layout = new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 0)], [new Pos(5, 5)]);
        var e = Encounter.Create(2, new FightSetup([hero], [foe], new RulesConfig(), Layout: layout));

        var first = e.InspectEnemyMove(1)!;
        await Assert.That(first.AlreadyChecked).IsFalse();
        await Assert.That(first.Passed).IsFalse();
        await Assert.That(first.Tiles).IsEmpty();

        var again = e.InspectEnemyMove(1)!;
        await Assert.That(again.AlreadyChecked).IsTrue();
        await Assert.That(again.Roll).IsEqualTo(first.Roll);
        await Assert.That(again.Passed).IsFalse();
        await Assert.That(again.Tiles).IsEmpty();
    }

    [Test]
    public async Task Successful_perception_check_latches_across_turns_without_consuming_next_turn_check()
    {
        var hero = new CreatureDefinition("hero", "Hero", 1, 10, 30, new Defenses(15, 10, 10, 30), new Movement(6),
            [Atk("hit", AttackKind.Melee, 10, 12, basic: true)]);
        var foe1 = new CreatureDefinition("foe-a", "Foe A", 1, 10, 30, new Defenses(15, 10, 10, 10), new Movement(5),
            [Atk("hit", AttackKind.Melee, 10, 12, basic: true)], ClassId: "brute", RaceId: "undercroft");
        var foe2 = new CreatureDefinition("foe-b", "Foe B", 1, 10, 30, new Defenses(15, 10, 10, 10), new Movement(5),
            [Atk("hit", AttackKind.Melee, 10, 12, basic: true)], ClassId: "archer", RaceId: "undercroft");
        var layout = new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 0)], [new Pos(4, 4), new Pos(6, 6)]);
        var e = Encounter.Create(1, new FightSetup([hero], [foe1, foe2], new RulesConfig(), Layout: layout));

        var first = e.InspectEnemyMove(1)!;
        await Assert.That(first.Passed).IsTrue();
        await Assert.That(first.AlreadyChecked).IsFalse();

        // Save/Restore preserves the latch
        var restored = Encounter.Restore(1, new FightSetup([hero], [foe1, foe2], new RulesConfig(), Layout: layout), e.Save());
        var afterRestore = restored.InspectEnemyMove(1, rollIfNeeded: false)!;
        await Assert.That(afterRestore.Passed).IsTrue();
        await Assert.That(afterRestore.Tiles).IsNotEmpty();

        // Advance to next hero turn
        e.Apply(new EndTurnCommand());
        while (!e.IsOver && e.CurrentActor is null) e.Apply(new EndTurnCommand());
        if (!e.IsOver)
        {
            // Foe 1 stays latched even on hover (rollIfNeeded: false)
            var hoverLatched = e.InspectEnemyMove(1, rollIfNeeded: false)!;
            await Assert.That(hoverLatched.Passed).IsTrue();
            await Assert.That(hoverLatched.AlreadyChecked).IsTrue();
            await Assert.That(hoverLatched.Tiles).IsNotEmpty();

            // Inspecting Foe 2 on the new turn still gets its own fresh check
            var secondFoe = e.InspectEnemyMove(2)!;
            await Assert.That(secondFoe.AlreadyChecked).IsFalse();
        }
    }

    [Test]
    public async Task Bestiary_kills_of_same_race_class_level_grant_check_bonus_and_known_status_at_10()
    {
        var hero = new CreatureDefinition("hero", "Hero", 1, 10, 30, new Defenses(15, 10, 10, 12), new Movement(6),
            [Atk("hit", AttackKind.Melee, 10, 12, basic: true)]);
        var foe = new CreatureDefinition("foe", "Goblin Brute", 4, 10, 30, new Defenses(15, 10, 10, 10), new Movement(6),
            [Atk("hit", AttackKind.Melee, 10, 12, basic: true)], ClassId: "brute", RaceId: "undercroft");
        var diffLevel = foe with { Level = 5 };
        var diffClass = foe with { ClassId = "archer" };
        var diffRace = foe with { RaceId = "mossgrave" };

        var kills = new Dictionary<string, int>
        {
            [EnemyTypeKey.From(foe).ToStorageKey()] = 5,          // +2 bonus
            [EnemyTypeKey.From(diffLevel).ToStorageKey()] = 20,   // should not match
            [EnemyTypeKey.From(diffClass).ToStorageKey()] = 20,   // should not match
            [EnemyTypeKey.From(diffRace).ToStorageKey()] = 20,    // should not match
        };
        var layout = new FightLayout(BattleMap.FromRows(Open8), [new Pos(0, 0)], [new Pos(4, 4)]);
        var e = Encounter.Create(1, new FightSetup([hero], [foe], new RulesConfig(), Layout: layout, BestiaryKills: kills));

        await Assert.That(e.IsEnemyKnown(foe)).IsFalse();
        var check = e.InspectEnemyMove(1)!;
        // Mind mod = 12 - 10 = +2, bestiary bonus = 5 / 2 = +2 -> +4 total
        await Assert.That(check.Bonus).IsEqualTo(4);

        // At 10 kills, enemy is Known and always visible even without rolling
        kills[EnemyTypeKey.From(foe).ToStorageKey()] = 10;
        var eKnown = Encounter.Create(1, new FightSetup([hero], [foe], new RulesConfig(), Layout: layout, BestiaryKills: kills));
        await Assert.That(eKnown.IsEnemyKnown(foe)).IsTrue();
        var hover = eKnown.InspectEnemyMove(1, rollIfNeeded: false)!;
        await Assert.That(hover.Passed).IsTrue();
        await Assert.That(hover.AlreadyChecked).IsTrue();
        await Assert.That(hover.Tiles).Contains(new Pos(4, 4));
    }
}
