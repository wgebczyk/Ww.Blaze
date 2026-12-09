namespace Ww.Blaze.Rules;

/// <summary>Room kinds that have rules behind them (decision D8): the start stairs, easy, normal and hard fights, the boss room. A corridor is a passage tile with no fight: the party walks through it
/// and it never counts toward the boss door.</summary>
public enum RoomKind { Start, Easy, Normal, Hard, Boss, Corridor }

/// <summary>One room of a generated level: a tile on the map grid (<see cref="LevelMap.Columns"/> x <see cref="LevelMap.Rows"/>) and what is in it.
/// <paramref name="Content"/> is null for the start room.</summary>
public sealed record LevelRoom(string Id, int Col, int Row, RoomKind Kind, Room? Content, RoomLookRef? Look = null)
{
    public bool IsFight => Kind is RoomKind.Easy or RoomKind.Normal or RoomKind.Hard;
}

/// <summary>The authored room a fight is played in (<see cref="LevelTheme"/> and the id of one of its looks); null: a random layout from the pool.</summary>
public sealed record RoomLookRef(string Theme, string Look)
{
    public RoomLook Resolve() => Themes.Get(Theme).Look(Look);
}

/// <summary>A passage between two rooms on neighbouring tiles. The door of each room is on the side that faces the other (decision D17).</summary>
public sealed record LevelLink(string A, string B);

/// <summary>
/// A level laid out for the dungeon map (problem P7): a room graph on a tile grid. Rule (dungeon-runs.md 2): every path from the start to the boss
/// passes at least <see cref="DungeonConfig.BossDoorAfter"/> fight rooms, so the boss door (which opens after that many cleared rooms) never
/// lets the party skip the fights.
/// </summary>
public sealed class LevelMap
{
    public const int Columns = 10;
    public const int Rows = 8;

    public required IReadOnlyList<LevelRoom> Rooms { get; init; }
    public required IReadOnlyList<LevelLink> Links { get; init; }

    public LevelRoom Start => Rooms.Single(r => r.Kind == RoomKind.Start);
    public LevelRoom Boss => Rooms.Single(r => r.Kind == RoomKind.Boss);
    public IEnumerable<LevelRoom> Corridors => Rooms.Where(r => r.Kind == RoomKind.Corridor);
    public IEnumerable<LevelRoom> FightRooms => Rooms.Where(r => r.IsFight);

    public LevelRoom Room(string id) => Rooms.First(r => r.Id == id);

    public IEnumerable<LevelRoom> Neighbours(string id) =>
        Links.Where(l => l.A == id || l.B == id).Select(l => Room(l.A == id ? l.B : l.A));

    /// <summary>The side of room <paramref name="from"/> on which the door to <paramref name="to"/> sits.</summary>
    public DoorSide DoorTowards(string from, string to)
    {
        var a = Room(from);
        var b = Room(to);
        if (b.Col > a.Col) return DoorSide.East;
        if (b.Col < a.Col) return DoorSide.West;
        return b.Row > a.Row ? DoorSide.South : DoorSide.North;
    }

    /// <summary>The side of room <paramref name="id"/> the party comes in by when it walks the level forward: the door towards the neighbour nearest the start (west for the start itself).</summary>
    public DoorSide EntryOf(string id)
    {
        if (id == Start.Id) return DoorSide.West;
        var dist = new Dictionary<string, int> { [Start.Id] = 0 };
        var queue = new Queue<string>([Start.Id]);
        while (queue.Count > 0)
        {
            var here = queue.Dequeue();
            foreach (var n in Neighbours(here)) if (dist.TryAdd(n.Id, dist[here] + 1)) queue.Enqueue(n.Id);
        }
        var towards = Neighbours(id).OrderBy(n => dist.GetValueOrDefault(n.Id, int.MaxValue)).ThenBy(n => n.Id, StringComparer.Ordinal).First();
        return DoorTowards(id, towards.Id);
    }

    /// <summary>The fewest fight rooms on any path from the start to the boss (the start and the boss do not count).</summary>
    public int FewestFightsToBoss() => FewestFights(Links, Rooms);

    internal static int FewestFights(IEnumerable<LevelLink> links, IReadOnlyList<LevelRoom> rooms)
    {
        // Dijkstra with the cost of entering a room: 1 for a fight room, 0 otherwise.
        var byId = rooms.ToDictionary(r => r.Id);
        var adj = rooms.ToDictionary(r => r.Id, _ => new List<string>());
        foreach (var l in links) { adj[l.A].Add(l.B); adj[l.B].Add(l.A); }
        var start = rooms.Single(r => r.Kind == RoomKind.Start).Id;
        var boss = rooms.Single(r => r.Kind == RoomKind.Boss).Id;
        var dist = rooms.ToDictionary(r => r.Id, _ => int.MaxValue);
        dist[start] = 0;
        var queue = new PriorityQueue<string, int>();
        queue.Enqueue(start, 0);
        while (queue.TryDequeue(out var id, out var d))
        {
            if (d > dist[id]) continue;
            foreach (var n in adj[id])
            {
                int nd = d + (byId[n].IsFight ? 1 : 0);
                if (nd < dist[n]) { dist[n] = nd; queue.Enqueue(n, nd); }
            }
        }
        return dist[boss];
    }
}

