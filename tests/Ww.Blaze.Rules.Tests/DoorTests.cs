using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

/// <summary>M2.6: the pool of layouts the game plays on, the doors of the wall ring (D17) and where the party starts.</summary>
public class DoorTests
{
    [Test]
    public async Task Every_pool_layout_has_four_centred_doors_and_a_precomputed_los_table()
    {
        var pool = BattleMap.Pool(16);
        var doorWidth = Door.Width;                          // a local: the analyzer refuses an assertion on a constant
        await Assert.That(pool.Length).IsEqualTo(32);
        for (int i = 0; i < pool.Length; i++)
        {
            var map = pool[i];
            await Assert.That(map.LayoutId).IsEqualTo(i);
            await Assert.That(map.Doors.Count).IsEqualTo(4);
            foreach (var d in map.Doors) { await Assert.That(d.Offset).IsEqualTo(6); await Assert.That(doorWidth).IsEqualTo(4); }
            await Assert.That(map.Doors.Select(d => d.Side)).IsEquivalentTo([DoorSide.West, DoorSide.North, DoorSide.East, DoorSide.South], CollectionOrdering.Matching);
        }
        await Assert.That(BattleMap.Pool(16)).IsSameReferenceAs(pool);                                   // built once, shared by every fight
        await Assert.That(BattleMap.Empty(16).Doors).IsEmpty();                                 // the legacy empty field has no ring
        // line of sight needs no tracing per fight: the walls of the layout decide it, and it is symmetric
        var m = pool[3];
        await Assert.That(m.HasLos(new Pos(0, 0), new Pos(0, 0))).IsTrue();
        for (int a = 0; a < 40; a++) for (int b = 0; b < 40; b++)
            await Assert.That(m.HasLos(m.At(b), m.At(a))).IsEqualTo(m.HasLos(m.At(a), m.At(b)));
    }

    [Test]
    public async Task The_west_door_keeps_the_spawns_the_simulator_measured()
    {
        foreach (var map in BattleMap.Pool(16))
        {
            var west = map.HeroSpawns(6);
            await Assert.That(map.HeroSpawns(6, DoorSide.West)).IsEquivalentTo(west, CollectionOrdering.Matching);
            foreach (var p in west) { await Assert.That(p.X <= 1).IsTrue(); await Assert.That(p.Y).IsBetween(6,9); }   // next to the door (rows 6-9)
            await Assert.That(map.EnemySpawns(DoorSide.West).Count).IsEqualTo(map.EnemySpawns().Count);
            foreach (var p in map.EnemySpawns()) await Assert.That(p.X >= 8).IsTrue();
        }
    }

    [Test]
    [Arguments(DoorSide.North)]
    [Arguments(DoorSide.East)]
    [Arguments(DoorSide.South)]
    [Arguments(DoorSide.West)]
    public async Task Heroes_start_next_to_the_door_they_came_in_by_and_enemies_in_the_far_half(DoorSide side)
    {
        var rules = new RulesConfig();
        var heroes = DungeonFactory.Party(rules, 5, ["duelist", "assassin", "sorcerer", "cleric"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var foes = Enumerable.Range(0, 4).Select(i => DungeonFactory.Monster(rules, 5, i % 4)).ToArray();
        for (int seed = 1; seed <= 40; seed++)
        {
            var e = Encounter.Create(seed, new FightSetup(heroes, foes, rules, Entry: side));
            await Assert.That(e.Entry).IsEqualTo(side);
            var door = e.Map.DoorAt(side);
            var hs = e.Combatants.Where(c => c.IsHero).Select(c => c.Pos).ToList();
            var es = e.Combatants.Where(c => !c.IsHero).Select(c => c.Pos).ToList();
            await Assert.That(hs.Concat(es).Distinct().Count()).IsEqualTo(8);                    // nobody shares a square
            int Depth(Pos p) => side switch { DoorSide.West => p.X, DoorSide.East => 15 - p.X, DoorSide.North => p.Y, _ => 15 - p.Y };
            int Along(Pos p) => side is DoorSide.West or DoorSide.East ? p.Y : p.X;
            foreach (var p in hs) { await Assert.That(Depth(p) <= 1).IsTrue().Because($"{p} is not next to the {side} door"); await Assert.That(e.Map.Walkable(p)).IsTrue(); }
            foreach (var p in hs) await Assert.That(Along(p)).IsBetween(door.Offset - 1,door.Offset + Door.Width);   // on the door's span (a wall may push one square sideways)
            foreach (var p in es) { await Assert.That(Depth(p) >= 8).IsTrue(); await Assert.That(e.Map.Walkable(p)).IsTrue(); }
        }
    }

    [Test]
    public async Task A_fight_through_another_door_plays_to_the_end()
    {
        var rules = new RulesConfig();
        var heroes = DungeonFactory.Party(rules, 5, ["duelist", "assassin", "sorcerer", "cleric"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var foes = Enumerable.Range(0, 3).Select(i => DungeonFactory.Monster(rules, 5, i % 4)).ToArray();
        foreach (var side in Enum.GetValues<DoorSide>())
            for (int seed = 1; seed <= 5; seed++)
                await Assert.That(Encounter.Create(seed, new FightSetup(heroes, foes, rules, Entry: side)).Run().Rounds > 0).IsTrue();
    }
}