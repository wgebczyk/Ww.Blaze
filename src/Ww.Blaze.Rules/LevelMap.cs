namespace Ww.Blaze.Rules;

/// <summary>Room kinds that have rules behind them (decision D8): the start stairs, easy, normal and hard fights, the boss room. A corridor is a passage tile with no fight: the party walks through it
/// and it never counts toward the boss door.</summary>
public enum RoomKind { Start, Easy, Normal, Hard, Boss, Corridor }

/// <summary>One room of a generated level: a tile on the map grid (<see cref="LevelMap.Columns"/> x <see cref="LevelMap.Rows"/>) and what is in it.
/// <paramref name="Content"/> is null for the start room.</summary>
public sealed record LevelRoom(string Id, int Col, int Row, RoomKind Kind, Room? Content)
{
    public bool IsFight => Kind is RoomKind.Easy or RoomKind.Normal or RoomKind.Hard;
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

/// <summary>Builds a <see cref="LevelMap"/> from a seed (milestone M3.1).</summary>
public static class LevelGenerator
{
    private static readonly (int Dc, int Dr)[] Steps = [(1, 0), (0, -1), (0, 1), (-1, 0)];

    /// <summary>Chance that a gap on the spine, and a side branch, gets a corridor tile: rooms mostly meet through corridors, a room opening straight onto another room is the exception.</summary>
    private const double SpineCorridorChance = 0.7, SideCorridorChance = 0.6;

    /// <summary>
    /// A spine of <c>BossDoorAfter</c> fight rooms runs from the start to the boss (a self-avoiding walk that mostly heads east), usually with a corridor tile between one room and the next;
    /// the other fight rooms hang off it as side rooms, mostly at the end of a corridor of their own, and a few extra passages are added where they do not shorten the way to the boss
    /// (and only where one end is a corridor, so rooms rarely open onto each other). Easy, normal and hard fights are mixed 3 : 2 : 1 over all fight rooms.
    /// <c>cfg.Rooms</c> is the number of fight rooms (8-12 by the rules, at least the boss door count); corridors are on top of that.
    /// </summary>
    public static LevelMap Generate(DungeonConfig cfg, int partySize, Rng rng)
    {
        int fights = Math.Clamp(cfg.Rooms, cfg.BossDoorAfter, 12);
        int spine = cfg.BossDoorAfter;

        // the spine, interior nodes in order: a corridor (maybe) before each spine room and before the boss
        var pattern = new List<bool> { };     // true = corridor
        for (int i = 0; i <= spine; i++)
        {
            if (rng.NextDouble() < SpineCorridorChance) pattern.Add(true);
            if (i < spine) pattern.Add(false);
        }

        List<(int Col, int Row)> cells = [];
        for (int attempt = 0; attempt < 400 && cells.Count == 0; attempt++)
            cells = Walk(pattern.Count + 2, rng) ?? [];
        if (cells.Count == 0) throw new InvalidOperationException("No spine found.");

        var cellList = new List<(int Col, int Row)>(cells);
        var corridor = new List<bool> { false };
        corridor.AddRange(pattern);
        corridor.Add(false);
        var parent = new List<int> { -1 };          // index of the room each one was attached to
        for (int i = 1; i < cellList.Count; i++) parent.Add(i - 1);

        var occupied = cellList.ToHashSet();
        int bossIdx = cellList.Count - 1;
        int placed = spine;
        // side rooms: any free tile next to a node other than the boss (and not touching the boss)
        while (placed < fights)
        {
            var options = new List<(int From, (int, int) Cell)>();
            for (int i = 0; i < cellList.Count; i++)
            {
                if (i == bossIdx) continue;
                foreach (var (dc, dr) in Steps)
                {
                    var c = (cellList[i].Col + dc, cellList[i].Row + dr);
                    if (InGrid(c) && !occupied.Contains(c) && !Touches(c, cellList[bossIdx])) options.Add((i, c));
                }
            }
            if (options.Count == 0) break;
            var pick = options[rng.Next(options.Count)];
            int from = pick.From;
            if (!corridor[from] && rng.NextDouble() < SideCorridorChance)
            {
                // a corridor tile first, with the room one step beyond it
                var beyond = new List<(int, int)>();
                foreach (var (dc, dr) in Steps)
                {
                    var c = (pick.Cell.Item1 + dc, pick.Cell.Item2 + dr);
                    if (InGrid(c) && c != cellList[from] && !occupied.Contains(c) && !Touches(c, cellList[bossIdx])) beyond.Add(c);
                }
                if (beyond.Count > 0)
                {
                    cellList.Add(pick.Cell); corridor.Add(true); parent.Add(from); occupied.Add(pick.Cell);
                    from = cellList.Count - 1;
                    pick = (from, beyond[rng.Next(beyond.Count)]);
                }
            }
            cellList.Add(pick.Cell);
            corridor.Add(false);
            parent.Add(from);
            occupied.Add(pick.Cell);
            placed++;
        }

        // Rooms and kinds.
        int fightCount = placed;
        var kinds = Mix(fightCount, rng);
        var rooms = new List<LevelRoom>();
        for (int i = 0; i < cellList.Count; i++)
            rooms.Add(i == 0 ? new LevelRoom("start", cellList[0].Col, cellList[0].Row, RoomKind.Start, null) : null!);
        rooms[bossIdx] = new LevelRoom("boss", cellList[bossIdx].Col, cellList[bossIdx].Row, RoomKind.Boss, DungeonFactory.BossRoom(cfg, partySize));
        // fight rooms and corridors get ids in layout order, kinds shuffled over the fights
        int fightIdx = 0, corridorIdx = 0;
        for (int i = 1; i < cellList.Count; i++)
        {
            if (i == bossIdx) continue;
            if (corridor[i]) { rooms[i] = new LevelRoom($"c{++corridorIdx}", cellList[i].Col, cellList[i].Row, RoomKind.Corridor, null); continue; }
            var kind = kinds[fightIdx];
            rooms[i] = new LevelRoom($"r{fightIdx + 1}", cellList[i].Col, cellList[i].Row, kind, DungeonFactory.FightRoom(cfg, partySize, kind, rng, fightIdx));
            fightIdx++;
        }
        var links = new List<LevelLink>();
        for (int i = 1; i < cellList.Count; i++) links.Add(new LevelLink(rooms[parent[i]].Id, rooms[i].Id));

        // Extra passages between neighbouring tiles (loops), only where one end is a corridor and the way to the boss keeps its length.
        var candidates = new List<(int, int)>();
        for (int i = 0; i < rooms.Count; i++)
            for (int j = i + 1; j < rooms.Count; j++)
                if ((corridor[i] || corridor[j]) && Touches(cellList[i], cellList[j]) && !links.Any(l => Joins(l, rooms[i].Id, rooms[j].Id))) candidates.Add((i, j));
        int extra = rng.Next(0, 3);
        while (extra > 0 && candidates.Count > 0)
        {
            int k = rng.Next(candidates.Count);
            var (a, b) = candidates[k];
            candidates.RemoveAt(k);
            var next = links.Append(new LevelLink(rooms[a].Id, rooms[b].Id)).ToList();
            if (LevelMap.FewestFights(next, rooms) >= spine) { links = next; extra--; }
        }

        return new LevelMap { Rooms = rooms, Links = links };
    }

    private static bool Joins(LevelLink l, string a, string b) => (l.A == a && l.B == b) || (l.A == b && l.B == a);

    private static bool InGrid((int Col, int Row) c) => c.Col >= 0 && c.Col < LevelMap.Columns && c.Row >= 0 && c.Row < LevelMap.Rows;

    private static bool Touches((int Col, int Row) a, (int Col, int Row) b) => Math.Abs(a.Col - b.Col) + Math.Abs(a.Row - b.Row) == 1;

    /// <summary>A self-avoiding walk of <paramref name="length"/> tiles from the west edge, east-biased.</summary>
    private static List<(int Col, int Row)>? Walk(int length, Rng rng)
    {
        var path = new List<(int Col, int Row)> { (0, rng.Next(2, LevelMap.Rows - 2)) };
        var used = new HashSet<(int, int)> { path[0] };
        bool Extend()
        {
            if (path.Count == length) return true;
            var here = path[^1];
            var moves = new List<(int Col, int Row)>();
            foreach (var (dc, dr) in Steps)
            {
                var c = (here.Col + dc, here.Row + dr);
                if (!InGrid(c) || used.Contains(c)) continue;
                int weight = dc == 1 ? 4 : dc == -1 ? 1 : 2;
                for (int w = 0; w < weight; w++) moves.Add(c);
            }
            while (moves.Count > 0)
            {
                var c = moves[rng.Next(moves.Count)];
                moves.RemoveAll(m => m == c);
                path.Add(c); used.Add(c);
                if (Extend()) return true;
                path.RemoveAt(path.Count - 1); used.Remove(c);
            }
            return false;
        }
        return Extend() ? path : null;
    }

    /// <summary>Easy, normal and hard in the ratio 3 : 2 : 1, shuffled; the remainder after rounding goes to easy, then normal.</summary>
    private static List<RoomKind> Mix(int count, Rng rng)
    {
        int hard = (int)Math.Round(count / 6.0);
        int normal = (int)Math.Round(count * 2 / 6.0);
        int easy = count - hard - normal;
        var list = new List<RoomKind>();
        list.AddRange(Enumerable.Repeat(RoomKind.Easy, easy));
        list.AddRange(Enumerable.Repeat(RoomKind.Normal, normal));
        list.AddRange(Enumerable.Repeat(RoomKind.Hard, hard));
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }
}
