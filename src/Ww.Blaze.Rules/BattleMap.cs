using Ww.Blaze.Content;

using System.Collections.Concurrent;

namespace Ww.Blaze.Rules;

public enum Tile : byte
{
    Floor,
    /// <summary>Wall or pillar: blocks movement and line of sight.</summary>
    Wall,
    /// <summary>Rubble: difficult terrain, entering it costs 2 squares of movement; does not block line of sight.</summary>
    Rubble
}

/// <summary>The side of the wall ring a door is in.</summary>
public enum DoorSide { West, North, East, South }

/// <summary>
/// A door in the wall ring drawn around the field (decision D17). It is an entry point only: the ring is outside the playable squares, so a door changes
/// neither the squares nor line of sight. <paramref name="Offset"/> is the first field square along the side the door spans (rows from the top for West and East,
/// columns from the left for North and South); a door is <see cref="Width"/> squares wide.
/// </summary>
public sealed record Door(DoorSide Side, int Offset)
{
    public const int Width = 4;
    public double Centre => Offset + (Width - 1) / 2.0;
}

/// <summary>
/// The square battle field (<see cref="Size"/> x <see cref="Size"/>, all squares playable). Two modes:
/// <list type="bullet">
/// <item><b>Empty</b> (legacy, <c>--map empty</c>): no obstacles, line of sight everywhere, units do not block movement.</item>
/// <item><b>Rooms</b> (default): generated layouts with pillars, wall segments and rubble. Walls block movement and line of sight,
/// rubble costs 2, a diagonal step may not cut a wall corner, and living enemies block movement (allies may be passed, not stopped on).</item>
/// </list>
/// Line of sight is a ray from square centre to square centre, sampled four times per square; it is blocked by walls only (creatures block only through the creature-aware overload, see EnemiesScreen)
/// and the two end squares do not count. It is symmetric. The rules mirror the combat-grid mock in the high-level UI design.
/// </summary>
/// <summary>
/// What a diagonal step costs more than a straight one (<paramref name="Extra"/>), and how often: every <paramref name="Every"/>-th diagonal of a walk pays it (1 = every diagonal,
/// 2 = every second one). <paramref name="StartK"/> is how many diagonals since the last one that paid, at the start of the walk (a turn's earlier moves count).
/// </summary>
public readonly record struct Diagonals(int Extra = 0, int Every = 1, int StartK = 0)
{
    public bool Active => Extra > 0;
    private int Period => Math.Max(1, Every);
    /// <summary>The surcharge of the next diagonal step after <paramref name="k"/> diagonals since the last one that paid.</summary>
    public int Surcharge(int k) => Extra > 0 && k >= Period - 1 ? Extra : 0;
    /// <summary>The count after a diagonal step.</summary>
    public int Next(int k) => Period <= 1 ? 0 : (k + 1) % Period;
}

public sealed class BattleMap
{

    private const int LayoutsPerSize = 32;
    // Lazy: GetOrAdd may run its factory twice under a race; the Lazy makes the pool once and the losers wait for it (review E3)
    private static readonly ConcurrentDictionary<(int, int), Lazy<BattleMap[]>> Pools = new();
    private static readonly ConcurrentDictionary<int, Lazy<BattleMap>> Empties = new();

    private readonly Tile[] _tiles;
    private readonly bool[]? _los;

    public int Size { get; }
    public bool HasObstacles { get; }

    /// <summary>Index of the layout in the pool of its size (what a snapshot can name instead of sending the tiles); -1 for a hand-made or empty field.</summary>
    public int LayoutId { get; }

    /// <summary>One door of <see cref="Door.Width"/> squares in the middle of each side of the wall ring (none on the legacy empty field).</summary>
    public IReadOnlyList<Door> Doors { get; }

    private BattleMap(int size, Tile[] tiles, bool obstacles, int layoutId = -1)
    {
        Size = size;
        LayoutId = layoutId;
        Doors = obstacles ? Enum.GetValues<DoorSide>().Select(side => new Door(side, (size - Door.Width) / 2)).ToArray() : [];
        _tiles = tiles;
        HasObstacles = obstacles;
        if (!obstacles) return;
        int n = size * size;
        _los = new bool[n * n];
        for (int a = 0; a < n; a++)
            for (int b = a; b < n; b++)
                _los[a * n + b] = _los[b * n + a] = Trace(a, b);
    }

    /// <summary>A hand-made field for tests and fixed rooms: one string per row from the top, <c>#</c> wall, <c>r</c> rubble, anything else floor. Square, with line of sight.</summary>
    public static BattleMap FromRows(params string[] rows)
    {
        int size = rows.Length;
        if (rows.Any(r => r.Length != size)) throw new ArgumentException("The field must be square.", nameof(rows));
        var tiles = new Tile[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tiles[y * size + x] = rows[y][x] switch { '#' => Tile.Wall, 'r' => Tile.Rubble, _ => Tile.Floor };
        return new BattleMap(size, tiles, true);
    }

    public static BattleMap Empty(int size) => Empties.GetOrAdd(size, s => new(() => new BattleMap(s, new Tile[s * s], false))).Value;

    /// <summary>A map for one fight: a random layout from the pool (consumes the RNG), or the empty field (does not).</summary>
    public static BattleMap Pick(Rng rng, RulesConfig cfg)
    {
        int size = cfg.MapSize;
        return cfg.Obstacles ? Pool(size, cfg.MapDensity)[rng.Next(LayoutsPerSize)] : Empty(size);
    }

    /// <summary>The layouts of one size and density, made once per process (the first caller builds them, the others wait). <see cref="Warm"/> builds them at startup.</summary>
    public static BattleMap[] Pool(int size, double density = 1) => Pools.GetOrAdd((size, (int)Math.Round(density * 100)), key => new(() =>
    {
        var maps = new BattleMap[LayoutsPerSize];
        double density = key.Item2 / 100.0;
        Parallel.For(0, LayoutsPerSize, i => maps[i] = Generate(key.Item1, i, density));
        return maps;
    })).Value;

    /// <summary>Builds the maps of these rules before the first fight needs them (a host calls it at startup, so no request pays for the layouts).</summary>
    public static void Warm(RulesConfig cfg)
    {
        if (cfg.Obstacles) Pool(cfg.MapSize, cfg.MapDensity);
        else Empty(cfg.MapSize);
    }

    // ---------------------------------------------------------------- queries

    public int Index(Pos p) => p.Y * Size + p.X;
    public Pos At(int index) => new(index % Size, index / Size);
    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size;
    public Tile TileAt(int x, int y) => _tiles[y * Size + x];
    public bool Walkable(Pos p) => InBounds(p.X, p.Y) && _tiles[Index(p)] != Tile.Wall;
    private int EnterCost(int index) => _tiles[index] == Tile.Rubble ? 2 : 1;

    public bool HasLos(Pos a, Pos b) => _los is null || a == b || _los[Index(a) * Size * Size + Index(b)];

    /// <summary>Line of sight that is also stopped by a creature on the way: <paramref name="screen"/> marks the squares of creatures that block (the attacker's enemies);
    /// the two end squares do not count. Same ray as <see cref="HasLos(Pos, Pos)"/>. Null screen: walls only.</summary>
    public bool HasLos(Pos a, Pos b, bool[]? screen)
    {
        if (!HasLos(a, b)) return false;
        if (screen is null || a == b || a.DistanceTo(b) == 1) return true;   // neighbours (diagonals too) have no square between them
        int steps = Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) * 4;
        for (int i = 1; i < steps; i++)
        {
            double t = i / (double)steps;
            int cx = (int)Math.Floor(a.X + 0.5 + (b.X - a.X) * t);
            int cy = (int)Math.Floor(a.Y + 0.5 + (b.Y - a.Y) * t);
            if ((cx == a.X && cy == a.Y) || (cx == b.X && cy == b.Y)) continue;
            if (screen[cy * Size + cx]) return false;
        }
        return true;
    }

    private bool Trace(int ia, int ib)
    {
        if (ia == ib) return true;
        var (a, b) = (At(ia), At(ib));
        if (a.DistanceTo(b) == 1) return true;   // neighbours (diagonals too) have no square between them: the ray's corner point must not count the square beside the diagonal
        int steps = Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) * 4;
        for (int i = 1; i < steps; i++)
        {
            double t = i / (double)steps;
            int cx = (int)Math.Floor(a.X + 0.5 + (b.X - a.X) * t);
            int cy = (int)Math.Floor(a.Y + 0.5 + (b.Y - a.Y) * t);
            if ((cx == a.X && cy == a.Y) || (cx == b.X && cy == b.Y)) continue;
            if (_tiles[cy * Size + cx] == Tile.Wall) return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- movement

    private bool CanStep(int cx, int cy, int dx, int dy, out int next)
    {
        next = -1;
        int nx = cx + dx, ny = cy + dy;
        if (!InBounds(nx, ny) || _tiles[ny * Size + nx] == Tile.Wall) return false;
        // no cutting a wall corner on a diagonal step
        if (dx != 0 && dy != 0 && (_tiles[cy * Size + nx] == Tile.Wall || _tiles[ny * Size + cx] == Tile.Wall)) return false;
        next = ny * Size + nx;
        return true;
    }

    /// <summary>Movement cost to every square within <paramref name="budget"/> from <paramref name="from"/> (<see cref="int.MaxValue"/> = out of reach).
    /// <paramref name="blocked"/> marks squares that cannot be entered (living enemies).</summary>
    public int[] MoveCosts(Pos from, int budget, bool[] blocked, bool[]? stop = null, bool flat = false, Diagonals diag = default) =>
        Walk([Index(from)], budget, blocked, stop, flat, diag).Dist;

    /// <summary>The cost of entering a square by a step of (dx, dy) after <paramref name="k"/> diagonal steps since the last one that paid: 1 (rubble 2), plus the diagonal surcharge; a flat (engaged) step is 1.</summary>
    private int Enter(int index, int dx, int dy, bool flat, Diagonals diag, int k) => flat ? 1 : EnterCost(index) + (dx != 0 && dy != 0 ? diag.Surcharge(k) : 0);

    private static int NextK(int dx, int dy, bool flat, Diagonals diag, int k) => !flat && dx != 0 && dy != 0 && diag.Active ? diag.Next(k) : k;

    /// <summary>Walks the squares from the start squares (cheapest first by relaxation): the cost to each, where the cheapest way came from, and the diagonal count (mod <see cref="Diagonals.Every"/>) it arrives with.
    /// With a diagonal surcharge the cost of a step depends on the diagonals before it, so each square keeps the cheapest arrival and, on equal cost, the one whose next diagonal is cheaper.</summary>
    private (int[] Dist, int[] Prev, int[] K) Walk(IReadOnlyList<int> starts, int budget, bool[]? blocked, bool[]? stop, bool flat, Diagonals diag)
    {
        var dist = new int[Size * Size];
        var prev = new int[Size * Size];
        var kk = new int[Size * Size];
        Array.Fill(dist, int.MaxValue);
        Array.Fill(prev, -1);
        var queue = new Queue<int>();
        foreach (var st in starts) { dist[st] = 0; kk[st] = diag.StartK; queue.Enqueue(st); }
        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            if (stop is not null && dist[cur] != 0 && stop[cur]) continue;   // movement ends on a square next to a holding enemy
            int cx = cur % Size, cy = cur / Size;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if ((dx == 0 && dy == 0) || !CanStep(cx, cy, dx, dy, out int next) || (blocked is not null && blocked[next])) continue;
                int nd = dist[cur] + Enter(next, dx, dy, flat, diag, kk[cur]);
                int nk = NextK(dx, dy, flat, diag, kk[cur]);
                if (nd <= budget && (nd < dist[next] || (nd == dist[next] && nd != 0 && nk < kk[next])))
                { dist[next] = nd; prev[next] = cur; kk[next] = nk; queue.Enqueue(next); }
            }
        }
        return (dist, prev, kk);
    }

    /// <summary>The cost of one step from <paramref name="from"/> to the adjacent square <paramref name="to"/> (1, rubble 2, a diagonal step its surcharge more; <see cref="Diagonals.StartK"/> is the diagonal count so far), or null when the step is not allowed
    /// (not adjacent, out of the field, a wall, or cutting a wall corner on a diagonal).</summary>
    public int? StepCost(Pos from, Pos to, Diagonals diag = default)
    {
        int dx = to.X - from.X, dy = to.Y - from.Y;
        if (Math.Abs(dx) > 1 || Math.Abs(dy) > 1 || (dx == 0 && dy == 0) || !InBounds(from.X, from.Y)) return null;
        return CanStep(from.X, from.Y, dx, dy, out int next) ? Enter(next, dx, dy, false, diag, diag.StartK) : null;
    }

    /// <summary>The diagonal count after the step from <paramref name="from"/> to <paramref name="to"/>, given the count before it.</summary>
    public static int DiagonalCountAfter(Pos from, Pos to, Diagonals diag, int k) => NextK(to.X - from.X, to.Y - from.Y, false, diag, k);

    /// <summary>The cost to every square within <paramref name="budget"/> of <paramref name="from"/> and, for each, the square the cheapest way came from
    /// (-1 for the start and for squares out of reach). <paramref name="blocked"/> marks squares that cannot be entered (living enemies). The same walk as <see cref="MoveCosts"/>.</summary>
    public (int[] Cost, int[] From) MoveField(Pos from, int budget, bool[] blocked, bool[]? stop = null, bool flat = false, Diagonals diag = default)
    {
        int start = Index(from);
        var (dist, prev, kk) = Walk([start], budget, blocked, stop, flat, diag);
        // Many cheapest ways usually exist (a step across or a step along costs the same): where the walk came from is the neighbour closest to the straight line from the start,
        // so paths run straight and do not hug a wall or bend for no reason. A way counts only if it arrives with the same diagonal count, so the path replays at the same cost.
        for (int i = 0; i < prev.Length; i++)
        {
            if (i == start || dist[i] == int.MaxValue) continue;
            int ix = i % Size, iy = i / Size, sx = start % Size, sy = start / Size;
            long lx = ix - sx, ly = iy - sy;
            long bestCross = long.MaxValue; int bestStep = 0, best = -1;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                int px = ix - dx, py = iy - dy;
                if (!InBounds(px, py)) continue;
                int p = py * Size + px;
                if (dist[p] == int.MaxValue || blocked[p] || (p != start && stop is not null && stop[p])) continue;
                if (!CanStep(px, py, dx, dy, out int n) || n != i || dist[p] + Enter(i, dx, dy, flat, diag, kk[p]) != dist[i] || NextK(dx, dy, flat, diag, kk[p]) != kk[i]) continue;
                long cross = Math.Abs(lx * (py - sy) - ly * (px - sx));
                int step = Math.Abs(dx) + Math.Abs(dy);
                if (best < 0 || cross < bestCross || (cross == bestCross && step < bestStep)) { best = p; bestCross = cross; bestStep = step; }
            }
            if (best >= 0) prev[i] = best;
        }
        return (dist, prev);
    }

    /// <summary>The way across open ground (every step costs 1, a diagonal as much as a straight step): of the steps that get closer, the one nearest the straight line from
    /// <paramref name="from"/> to <paramref name="to"/>, so it runs straight and not as a diagonal followed by a straight stretch. The squares after the start, in order.</summary>
    public static List<Pos> OpenPath(Pos from, Pos to)
    {
        var path = new List<Pos>();
        long lx = to.X - from.X, ly = to.Y - from.Y;
        var cur = from;
        while (cur != to)
        {
            int need = Math.Max(Math.Abs(to.X - cur.X), Math.Abs(to.Y - cur.Y));
            Pos best = cur; long bestCross = long.MaxValue; int bestStep = 0;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                var n = new Pos(cur.X + dx, cur.Y + dy);
                if (Math.Max(Math.Abs(to.X - n.X), Math.Abs(to.Y - n.Y)) != need - 1 || Math.Max(Math.Abs(n.X - from.X), Math.Abs(n.Y - from.Y)) != path.Count + 1) continue;   // one square nearer the target and one further from the start
                long cross = Math.Abs(lx * (n.Y - from.Y) - ly * (n.X - from.X));
                int step = Math.Abs(dx) + Math.Abs(dy);
                if (best == cur || cross < bestCross || (cross == bestCross && step < bestStep)) { best = n; bestCross = cross; bestStep = step; }
            }
            path.Add(best);
            cur = best;
        }
        return path;
    }

    /// <summary>A cheapest path from <paramref name="from"/> to <paramref name="to"/> within <paramref name="budget"/> (the squares after the start, in order), or null when
    /// there is none. <paramref name="blocked"/> marks squares that cannot be entered (living enemies).</summary>
    public List<Pos>? PathTo(Pos from, Pos to, int budget, bool[] blocked, bool[]? stop = null, bool flat = false, Diagonals diag = default)
    {
        var (cost, prev) = MoveField(from, budget, blocked, stop, flat, diag);
        int cur = Index(to), start = Index(from);
        if (cost[cur] == int.MaxValue) return null;
        var path = new List<Pos>();
        while (cur != start)
        {
            path.Add(At(cur));
            cur = prev[cur];
            if (cur < 0) return null;
        }
        path.Reverse();
        return path;
    }

    /// <summary>Walking cost from the nearest of <paramref name="sources"/> to every square, ignoring creatures (the bot's "how far to the enemy").</summary>
    public int[] DistanceField(IEnumerable<Pos> sources, Diagonals diag = default) =>
        Walk(sources.Select(Index).ToList(), int.MaxValue, null, null, false, diag with { StartK = 0 }).Dist;

    // ---------------------------------------------------------------- spawns

    public Door DoorAt(DoorSide side) => Doors.FirstOrDefault(d => d.Side == side) ?? throw new InvalidOperationException("The field has no doors.");

    /// <summary>How deep into the field a square is from the side (0 = the edge row or column) and how far along the side it is.</summary>
    private (int Depth, int Along) FromSide(Pos p, DoorSide side) => side switch
    {
        DoorSide.West => (p.X, p.Y),
        DoorSide.East => (Size - 1 - p.X, p.Y),
        DoorSide.North => (p.Y, p.X),
        _ => (Size - 1 - p.Y, p.X)
    };

    /// <summary>The squares the party starts on when it comes in by the door of <paramref name="side"/>: the two squares deep next to it, nearest the door's middle first,
    /// then the edge row nearest. For the west door this is the first two columns, as before doors existed.</summary>
    public List<Pos> HeroSpawns(int count, DoorSide side = DoorSide.West)
    {
        double mid = Doors.Count > 0 ? DoorAt(side).Centre : (Size - 1) / 2.0;
        return Enumerable.Range(0, Size * Size).Select(At)
            .Where(p => FromSide(p, side).Depth <= 1 && Walkable(p))
            .OrderBy(p => Math.Abs(FromSide(p, side).Along - mid)).ThenBy(p => FromSide(p, side).Depth)
            .Take(count).ToList();
    }

    /// <summary>Squares an enemy may start on: the half of the field away from the party's door, not a wall.</summary>
    public List<Pos> EnemySpawns(DoorSide side = DoorSide.West) =>
        Enumerable.Range(0, Size * Size).Select(At).Where(p => FromSide(p, side).Depth >= Size / 2 && Walkable(p)).ToList();

    // ---------------------------------------------------------------- generation

    /// <summary>Layout <paramref name="layout"/> of a size: pillars, wall segments and rubble patches scaled to the area, the hero columns kept
    /// clear, every open square reachable from the west edge. Deterministic for (size, layout).</summary>
    private static BattleMap Generate(int size, int layout, double density)
    {
        for (int attempt = 0; ; attempt++)
        {
            var rng = new Rng(unchecked(size * 7919 + layout * 104729 + attempt * 31 + (density == 1 ? 0 : (int)Math.Round(density * 100) * 15485863)));
            var t = new Tile[size * size];
            void Set(int x, int y, Tile v) { if (x >= 2 && x < size && y >= 0 && y < size && (v != Tile.Rubble || t[y * size + x] == Tile.Floor)) t[y * size + x] = v; }

            int area = size * size;
            for (int i = 0; i < (int)Math.Round(area / 32 * density); i++) Set(rng.Next(2, size), rng.Next(size), Tile.Wall); // pillars
            for (int i = 0; i < (int)Math.Round(Math.Max(1, size / 6) * density); i++)                                         // wall segments
            {
                int len = rng.Next(3, 6), x = rng.Next(2, size), y = rng.Next(size);
                bool horizontal = rng.Next(2) == 0;
                for (int k = 0; k < len; k++) Set(horizontal ? x + k : x, horizontal ? y : y + k, Tile.Wall);
            }
            for (int i = 0; i < (int)Math.Round(Math.Max(1, size / 4) * density); i++)                                         // rubble patches
            {
                int x = rng.Next(2, size), y = rng.Next(size);
                for (int k = rng.Next(2, 6); k > 0; k--)
                {
                    Set(x, y, Tile.Rubble);
                    x += rng.Next(-1, 2); y += rng.Next(-1, 2);
                }
            }

            if (Connected(size, t)) return new BattleMap(size, t, true, layout);
        }
    }

    private static bool Connected(int size, Tile[] t)
    {
        int open = t.Count(x => x != Tile.Wall);
        if (open < size * size * 3 / 4) return false;
        var seen = new bool[t.Length];
        var stack = new Stack<int>();
        for (int y = 0; y < size; y++) { seen[y * size] = true; stack.Push(y * size); }
        int reached = size;
        while (stack.Count > 0)
        {
            int cur = stack.Pop(), cx = cur % size, cy = cur / size;
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = cx + dx, ny = cy + dy;
                if (nx < 0 || ny < 0 || nx >= size || ny >= size) continue;
                int ni = ny * size + nx;
                if (seen[ni] || t[ni] == Tile.Wall) continue;
                seen[ni] = true; reached++; stack.Push(ni);
            }
        }
        return reached == open;
    }
}
