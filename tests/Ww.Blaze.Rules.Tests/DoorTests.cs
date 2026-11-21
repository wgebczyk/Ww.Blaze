using Ww.Blaze.Content;
using Ww.Blaze.Rules;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

/// <summary>M2.6: the pool of layouts the game plays on, the doors of the wall ring (D17) and where the party starts.</summary>
public class DoorTests
{
    [Fact]
    public void Every_pool_layout_has_four_centred_doors_and_a_precomputed_los_table()
    {
        var pool = BattleMap.Pool(16);
        Assert.Equal(32, pool.Length);
        for (int i = 0; i < pool.Length; i++)
        {
            var map = pool[i];
            Assert.Equal(i, map.LayoutId);
            Assert.Equal(4, map.Doors.Count);
            Assert.All(map.Doors, d => { Assert.Equal(6, d.Offset); Assert.Equal(4, Door.Width); });
            Assert.Equal([DoorSide.West, DoorSide.North, DoorSide.East, DoorSide.South], map.Doors.Select(d => d.Side));
        }
        Assert.Same(pool, BattleMap.Pool(16));                                   // built once, shared by every fight
        Assert.Empty(BattleMap.Empty(16).Doors);                                 // the legacy empty field has no ring
        // line of sight needs no tracing per fight: the walls of the layout decide it, and it is symmetric
        var m = pool[3];
        Assert.True(m.HasLos(new Pos(0, 0), new Pos(0, 0)));
        for (int a = 0; a < 40; a++) for (int b = 0; b < 40; b++)
            Assert.Equal(m.HasLos(m.At(a), m.At(b)), m.HasLos(m.At(b), m.At(a)));
    }

    [Fact]
    public void The_west_door_keeps_the_spawns_the_simulator_measured()
    {
        foreach (var map in BattleMap.Pool(16))
        {
            var west = map.HeroSpawns(6);
            Assert.Equal(west, map.HeroSpawns(6, DoorSide.West));
            Assert.All(west, p => { Assert.True(p.X <= 1); Assert.InRange(p.Y, 6, 9); });   // next to the door (rows 6-9)
            Assert.Equal(map.EnemySpawns().Count, map.EnemySpawns(DoorSide.West).Count);
            Assert.All(map.EnemySpawns(), p => Assert.True(p.X >= 8));
        }
    }

    [Theory]
    [InlineData(DoorSide.North)]
    [InlineData(DoorSide.East)]
    [InlineData(DoorSide.South)]
    [InlineData(DoorSide.West)]
    public void Heroes_start_next_to_the_door_they_came_in_by_and_enemies_in_the_far_half(DoorSide side)
    {
        var rules = new RulesConfig();
        var heroes = DungeonFactory.Party(rules, 5, ["duelist", "assassin", "sorcerer", "cleric"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var foes = Enumerable.Range(0, 4).Select(i => DungeonFactory.Monster(rules, 5, i % 4)).ToArray();
        for (int seed = 1; seed <= 40; seed++)
        {
            var e = Encounter.Create(seed, new FightSetup(heroes, foes, rules, Entry: side));
            Assert.Equal(side, e.Entry);
            var door = e.Map.DoorAt(side);
            var hs = e.Combatants.Where(c => c.IsHero).Select(c => c.Pos).ToList();
            var es = e.Combatants.Where(c => !c.IsHero).Select(c => c.Pos).ToList();
            Assert.Equal(8, hs.Concat(es).Distinct().Count());                    // nobody shares a square
            int Depth(Pos p) => side switch { DoorSide.West => p.X, DoorSide.East => 15 - p.X, DoorSide.North => p.Y, _ => 15 - p.Y };
            int Along(Pos p) => side is DoorSide.West or DoorSide.East ? p.Y : p.X;
            Assert.All(hs, p => { Assert.True(Depth(p) <= 1, $"{p} is not next to the {side} door"); Assert.True(e.Map.Walkable(p)); });
            Assert.All(hs, p => Assert.InRange(Along(p), door.Offset - 1, door.Offset + Door.Width));   // on the door's span (a wall may push one square sideways)
            Assert.All(es, p => { Assert.True(Depth(p) >= 8); Assert.True(e.Map.Walkable(p)); });
        }
    }

    [Fact]
    public void A_fight_through_another_door_plays_to_the_end()
    {
        var rules = new RulesConfig();
        var heroes = DungeonFactory.Party(rules, 5, ["duelist", "assassin", "sorcerer", "cleric"], Distribution.Balanced).Select(b => b.Definition).ToArray();
        var foes = Enumerable.Range(0, 3).Select(i => DungeonFactory.Monster(rules, 5, i % 4)).ToArray();
        foreach (var side in Enum.GetValues<DoorSide>())
            for (int seed = 1; seed <= 5; seed++)
                Assert.True(Encounter.Create(seed, new FightSetup(heroes, foes, rules, Entry: side)).Run().Rounds > 0);
    }
}
