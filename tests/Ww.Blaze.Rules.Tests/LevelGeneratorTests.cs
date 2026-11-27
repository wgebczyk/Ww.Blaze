using Ww.Blaze.Content;
using Xunit;

namespace Ww.Blaze.Rules.Tests;

public class LevelGeneratorTests
{
    private static DungeonConfig Config(int level = 10, int rooms = 10) => new(level, rooms) { Rules = new RulesConfig() };

    private static LevelMap Make(int seed, int level = 10, int rooms = 10) => LevelGenerator.Generate(Config(level, rooms), 4, new Rng(seed));

    [Fact]
    public void Every_path_to_the_boss_passes_at_least_six_fights_over_many_seeds()
    {
        for (int seed = 0; seed < 2000; seed++)
        {
            var map = Make(seed, rooms: 8 + seed % 5);
            Assert.True(map.FewestFightsToBoss() >= 6, $"seed {seed}: {map.FewestFightsToBoss()}");
        }
    }

    [Fact]
    public void Level_has_the_requested_fight_rooms_one_start_one_boss_and_no_overlaps()
    {
        for (int seed = 0; seed < 500; seed++)
        {
            int n = 8 + seed % 5;
            var map = Make(seed, rooms: n);
            Assert.Equal(n, map.FightRooms.Count());
            Assert.Equal(RoomKind.Start, map.Start.Kind);
            Assert.Equal(RoomKind.Boss, map.Boss.Kind);
            Assert.Equal(map.Rooms.Count, map.Rooms.Select(r => (r.Col, r.Row)).Distinct().Count());
            Assert.Equal(map.Rooms.Count, map.Rooms.Select(r => r.Id).Distinct().Count());
            Assert.All(map.Rooms, r => Assert.True(r.Col >= 0 && r.Col < LevelMap.Columns && r.Row >= 0 && r.Row < LevelMap.Rows));
            Assert.All(map.FightRooms, r => Assert.NotNull(r.Content));
            Assert.Null(map.Start.Content);
        }
    }

    [Fact]
    public void Corridors_are_common_and_rooms_rarely_open_straight_onto_each_other()
    {
        int links = 0, roomToRoom = 0, withCorridor = 0;
        for (int seed = 0; seed < 500; seed++)
        {
            var map = Make(seed, rooms: 8 + seed % 5);
            if (map.Corridors.Any()) withCorridor++;
            Assert.All(map.Corridors, c => Assert.Null(c.Content));
            foreach (var l in map.Links)
            {
                links++;
                if (map.Room(l.A).Kind != RoomKind.Corridor && map.Room(l.B).Kind != RoomKind.Corridor) roomToRoom++;
            }
        }
        Assert.Equal(500, withCorridor);
        Assert.True(roomToRoom < links * 0.25, $"{roomToRoom} of {links} links join two rooms");
    }

    [Fact]
    public void Links_join_neighbouring_tiles_and_every_room_is_reachable()
    {
        for (int seed = 0; seed < 500; seed++)
        {
            var map = Make(seed);
            foreach (var l in map.Links)
            {
                var a = map.Room(l.A); var b = map.Room(l.B);
                Assert.Equal(1, Math.Abs(a.Col - b.Col) + Math.Abs(a.Row - b.Row));
                // the two doors face each other
                var d1 = map.DoorTowards(l.A, l.B); var d2 = map.DoorTowards(l.B, l.A);
                Assert.Equal(((int)d1 + 2) % 4, (int)d2); // West, North, East, South: opposite = +2
            }
            var seen = new HashSet<string> { map.Start.Id };
            var todo = new Stack<string>([map.Start.Id]);
            while (todo.Count > 0)
                foreach (var n in map.Neighbours(todo.Pop()))
                    if (seen.Add(n.Id)) todo.Push(n.Id);
            Assert.Equal(map.Rooms.Count, seen.Count);
        }
    }

    [Fact]
    public void Room_mix_is_three_to_two_to_one()
    {
        var map = Make(1, rooms: 12);
        Assert.Equal(6, map.FightRooms.Count(r => r.Kind == RoomKind.Easy));
        Assert.Equal(4, map.FightRooms.Count(r => r.Kind == RoomKind.Normal));
        Assert.Equal(2, map.FightRooms.Count(r => r.Kind == RoomKind.Hard));
        var ten = Make(1, rooms: 10);
        Assert.Equal(5, ten.FightRooms.Count(r => r.Kind == RoomKind.Easy));
        Assert.Equal(3, ten.FightRooms.Count(r => r.Kind == RoomKind.Normal));
        Assert.Equal(2, ten.FightRooms.Count(r => r.Kind == RoomKind.Hard));
    }

    [Fact]
    public void Same_seed_gives_the_same_level()
    {
        var a = Make(77); var b = Make(77);
        Assert.Equal(a.Rooms.Select(r => (r.Id, r.Col, r.Row, r.Kind)), b.Rooms.Select(r => (r.Id, r.Col, r.Row, r.Kind)));
        Assert.Equal(a.Links, b.Links);
        Assert.Equal(a.Boss.Content!.Enemies.Count, b.Boss.Content!.Enemies.Count);
    }

    [Fact]
    public void Boss_room_has_the_boss_and_fight_rooms_have_monsters()
    {
        var map = Make(5);
        Assert.NotEmpty(map.Boss.Content!.Enemies);
        Assert.All(map.FightRooms, r => Assert.InRange(r.Content!.Enemies.Count, 1, 3));
    }
}
