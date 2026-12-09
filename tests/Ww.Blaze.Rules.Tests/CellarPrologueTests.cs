using Ww.Blaze.Content;

namespace Ww.Blaze.Rules.Tests;

public class CellarPrologueTests
{
    private static DungeonConfig Config() => Prologue.Config(new DungeonConfig(1) { Rules = new RulesConfig() }, Prologue.Of(1));

    private static LevelMap Make(int seed) => LevelGenerator.Generate(Config(), 1, new Rng(seed));

    [Test]
    public async Task Level_1_uses_the_cellar_recipe()
    {
        await Assert.That(Config().Recipe).IsEqualTo("cellar-prologue");
        await Assert.That(LevelRecipes.For(Config()).Id).IsEqualTo("cellar-prologue");
        await Assert.That(LevelRecipes.For(Config() with { Recipe = "classic" }).Id).IsEqualTo("classic");
        await Assert.That(() => LevelRecipes.For(Config() with { Recipe = "nope" })).Throws<KeyNotFoundException>();
    }

    [Test]
    public async Task The_level_is_three_fights_in_a_chain_with_at_most_one_corridor_and_every_room_has_a_look()
    {
        var corridors = new HashSet<int>();
        var bosses = new HashSet<string>();
        for (int seed = 0; seed < 300; seed++)
        {
            var map = Make(seed);
            await Assert.That(map.FightRooms.Count()).IsEqualTo(3);
            await Assert.That(map.Corridors.Count() <= 1).IsTrue();
            await Assert.That(map.FewestFightsToBoss()).IsEqualTo(3);
            await Assert.That(map.Links.Count).IsEqualTo(map.Rooms.Count - 1);
            await Assert.That(map.Rooms.Select(r => (r.Col, r.Row)).Distinct().Count()).IsEqualTo(map.Rooms.Count);
            var fightLooks = map.FightRooms.Select(r => r.Look!.Look).ToList();
            await Assert.That(fightLooks.Distinct().Count()).IsEqualTo(3);
            await Assert.That(Themes.Get("cellar").Look(map.Boss.Look!.Look).IsBoss).IsTrue();
            foreach (var r in map.FightRooms) await Assert.That(Themes.Get("cellar").Look(r.Look!.Look).IsBoss).IsFalse();
            await Assert.That(map.Start.Look).IsNull();
            corridors.Add(map.Corridors.Count());
            bosses.Add(map.Boss.Look!.Look);
        }
        await Assert.That(corridors.Count).IsEqualTo(2);   // sometimes none, sometimes one
        await Assert.That(bosses.Count).IsEqualTo(2);      // both boss looks come up
    }

    [Test]
    public async Task The_same_seed_builds_the_same_level_and_the_classic_levels_have_no_looks()
    {
        var a = Make(7); var b = Make(7);
        await Assert.That(a.Rooms.Select(r => (r.Id, r.Col, r.Row, r.Look)).ToList()).IsEquivalentTo(b.Rooms.Select(r => (r.Id, r.Col, r.Row, r.Look)).ToList());
        var classic = LevelGenerator.Generate(new DungeonConfig(10, 8) { Rules = new RulesConfig() }, 4, new Rng(3));
        await Assert.That(classic.Rooms.All(r => r.Look is null)).IsTrue();
    }

    [Test]
    public async Task The_entry_side_of_every_room_in_the_chain_faces_the_room_before_it()
    {
        for (int seed = 0; seed < 100; seed++)
        {
            var map = Make(seed);
            await Assert.That(map.EntryOf("start")).IsEqualTo(DoorSide.West);
            foreach (var link in map.Links)
            {
                var (before, after) = ChainTo(map, link.A).Count < ChainTo(map, link.B).Count ? (link.A, link.B) : (link.B, link.A);
                await Assert.That(map.EntryOf(after)).IsEqualTo(map.DoorTowards(after, before));
            }
        }
    }

    [Test]
    public async Task A_fight_in_a_look_room_is_played_on_the_look_turned_to_the_door_the_party_came_in_by()
    {
        var (party, _) = DungeonStateTests.Setup(1);
        var cfg = Config();
        for (int seed = 0; seed < 20; seed++)
        {
            var state = DungeonState.Start(party.Take(1).ToArray(), cfg, seed);
            var map = state.Map;
            var room = map.Neighbours("start").First(n => n.IsFight || n.Kind == RoomKind.Corridor);
            while (room.Kind == RoomKind.Corridor) room = map.Neighbours(room.Id).First(n => n.Id != "start");
            // walk the chain to the first fight room, through its corridor if it has one
            var path = ChainTo(map, room.Id);
            foreach (var step in path) { state.Apply(new MoveToRoom(step)); if (state.Phase == DungeonPhase.Fight) break; }
            await Assert.That(state.Phase).IsEqualTo(DungeonPhase.Fight);
            var entry = map.DoorTowards(room.Id, path.Count > 1 ? path[^2] : "start");
            var expected = room.Look!.Resolve().Oriented(entry);
            await Assert.That(state.Fight!.Map).IsEqualTo(expected.Map);
        }
    }

    private static List<string> ChainTo(LevelMap map, string id)
    {
        var path = new List<string>();
        var seen = new HashSet<string> { "start" };
        bool Walk(string here)
        {
            if (here == id) return true;
            foreach (var n in map.Neighbours(here))
                if (seen.Add(n.Id)) { path.Add(n.Id); if (Walk(n.Id) || n.Id == id) return true; path.RemoveAt(path.Count - 1); }
            return false;
        }
        Walk("start");
        return path;
    }
}
