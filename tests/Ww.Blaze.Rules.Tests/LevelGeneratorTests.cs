using Ww.Blaze.Content;
using System.Threading.Tasks;

namespace Ww.Blaze.Rules.Tests;

public class LevelGeneratorTests
{
    private static DungeonConfig Config(int level = 10, int rooms = 10) => new(level, rooms) { Rules = new RulesConfig() };

    private static LevelMap Make(int seed, int level = 10, int rooms = 10) => LevelGenerator.Generate(Config(level, rooms), 4, new Rng(seed));

    [Test]
    public async Task Every_path_to_the_boss_passes_at_least_six_fights_over_many_seeds()
    {
        for (int seed = 0; seed < 2000; seed++)
        {
            var map = Make(seed, rooms: 8 + seed % 5);
            await Assert.That(map.FewestFightsToBoss() >= 6).IsTrue().Because($"seed {seed}: {map.FewestFightsToBoss()}");
        }
    }

    [Test]
    public async Task Level_has_the_requested_fight_rooms_one_start_one_boss_and_no_overlaps()
    {
        for (int seed = 0; seed < 500; seed++)
        {
            int n = 8 + seed % 5;
            var map = Make(seed, rooms: n);
            await Assert.That(map.FightRooms.Count()).IsEqualTo(n);
            await Assert.That(map.Start.Kind).IsEqualTo(RoomKind.Start);
            await Assert.That(map.Boss.Kind).IsEqualTo(RoomKind.Boss);
            await Assert.That(map.Rooms.Select(r => (r.Col, r.Row)).Distinct().Count()).IsEqualTo(map.Rooms.Count);
            await Assert.That(map.Rooms.Select(r => r.Id).Distinct().Count()).IsEqualTo(map.Rooms.Count);
            foreach (var r in map.Rooms) await Assert.That(r.Col >= 0 && r.Col < LevelMap.Columns && r.Row >= 0 && r.Row < LevelMap.Rows).IsTrue();
            foreach (var r in map.FightRooms) await Assert.That(r.Content).IsNotNull();
            await Assert.That(map.Start.Content).IsNull();
        }
    }

    [Test]
    public async Task Corridors_are_common_and_rooms_rarely_open_straight_onto_each_other()
    {
        int links = 0, roomToRoom = 0, withCorridor = 0;
        for (int seed = 0; seed < 500; seed++)
        {
            var map = Make(seed, rooms: 8 + seed % 5);
            if (map.Corridors.Any()) withCorridor++;
            foreach (var c in map.Corridors) await Assert.That(c.Content).IsNull();
            foreach (var l in map.Links)
            {
                links++;
                if (map.Room(l.A).Kind != RoomKind.Corridor && map.Room(l.B).Kind != RoomKind.Corridor) roomToRoom++;
            }
        }
        await Assert.That(withCorridor).IsEqualTo(500);
        await Assert.That(roomToRoom < links * 0.25).IsTrue().Because($"{roomToRoom} of {links} links join two rooms");
    }

    [Test]
    public async Task Links_join_neighbouring_tiles_and_every_room_is_reachable()
    {
        for (int seed = 0; seed < 500; seed++)
        {
            var map = Make(seed);
            foreach (var l in map.Links)
            {
                var a = map.Room(l.A); var b = map.Room(l.B);
                await Assert.That(Math.Abs(a.Col - b.Col) + Math.Abs(a.Row - b.Row)).IsEqualTo(1);
                // the two doors face each other
                var d1 = map.DoorTowards(l.A, l.B); var d2 = map.DoorTowards(l.B, l.A);
                await Assert.That((int)d2).IsEqualTo(((int)d1 + 2) % 4); // West, North, East, South: opposite = +2
            }
            var seen = new HashSet<string> { map.Start.Id };
            var todo = new Stack<string>([map.Start.Id]);
            while (todo.Count > 0)
                foreach (var n in map.Neighbours(todo.Pop()))
                    if (seen.Add(n.Id)) todo.Push(n.Id);
            await Assert.That(seen.Count).IsEqualTo(map.Rooms.Count);
        }
    }

    [Test]
    public async Task Room_mix_is_three_to_two_to_one()
    {
        var map = Make(1, rooms: 12);
        await Assert.That(map.FightRooms.Count(r => r.Kind == RoomKind.Easy)).IsEqualTo(6);
        await Assert.That(map.FightRooms.Count(r => r.Kind == RoomKind.Normal)).IsEqualTo(4);
        await Assert.That(map.FightRooms.Count(r => r.Kind == RoomKind.Hard)).IsEqualTo(2);
        var ten = Make(1, rooms: 10);
        await Assert.That(ten.FightRooms.Count(r => r.Kind == RoomKind.Easy)).IsEqualTo(5);
        await Assert.That(ten.FightRooms.Count(r => r.Kind == RoomKind.Normal)).IsEqualTo(3);
        await Assert.That(ten.FightRooms.Count(r => r.Kind == RoomKind.Hard)).IsEqualTo(2);
    }

    [Test]
    public async Task Same_seed_gives_the_same_level()
    {
        var a = Make(77); var b = Make(77);
        await Assert.That(b.Rooms.Select(r => (r.Id, r.Col, r.Row, r.Kind))).IsEquivalentTo(a.Rooms.Select(r => (r.Id, r.Col, r.Row, r.Kind)), CollectionOrdering.Matching);
        await Assert.That(b.Links).IsEquivalentTo(a.Links, CollectionOrdering.Matching);
        await Assert.That(b.Boss.Content!.Enemies.Count).IsEqualTo(a.Boss.Content!.Enemies.Count);
    }

    [Test]
    public async Task Boss_room_has_the_boss_and_fight_rooms_have_monsters()
    {
        var map = Make(5);
        await Assert.That(map.Boss.Content!.Enemies).IsNotEmpty();
        foreach (var r in map.FightRooms) await Assert.That(r.Content!.Enemies.Count).IsBetween(1,3);
    }
}