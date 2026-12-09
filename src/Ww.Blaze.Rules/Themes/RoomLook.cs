using System.Collections.Concurrent;

namespace Ww.Blaze.Rules;

/// <summary>
/// One authored room (a battle field drawn by hand): 16 rows of 16 characters, drawn once for a party that comes in by the <b>west</b> door. <see cref="Oriented"/> turns it by 0, 90, 180 or 270 degrees
/// so the party's door ends up where the party really entered; walls, ground and enemy starts turn together. Every character of <see cref="Rows"/> is defined by the theme's legend
/// (<see cref="LevelTheme.Legend"/>): what it is called and whether the rules see it as floor, rubble or wall.
/// </summary>
public sealed class RoomLook(string id, string name, string tag, string note, bool isBoss, IReadOnlyList<string> rows, IReadOnlyList<Pos> enemyStarts, Pos? bossStart, IReadOnlyDictionary<char, LegendEntry> legend)
{
    /// <summary>What one character of the drawing means.</summary>
    public IReadOnlyDictionary<char, LegendEntry> Legend { get; } = legend;

    /// <summary>The tile the rules see at square (<paramref name="x"/>, <paramref name="y"/>) of the drawing.</summary>
    public Tile TileAt(int x, int y) => Legend[Rows[y][x]].Tile;

    public string Id { get; } = id;
    public string Name { get; } = name;
    public string Tag { get; } = tag;
    public string Note { get; } = note;
    public bool IsBoss { get; } = isBoss;
    /// <summary>The drawing, for the west door (first row at the top).</summary>
    public IReadOnlyList<string> Rows { get; } = rows;
    /// <summary>Squares an enemy may start on, in the half away from the party's door.</summary>
    public IReadOnlyList<Pos> EnemyStarts { get; } = enemyStarts;
    /// <summary>Where the boss stands (boss looks only).</summary>
    public Pos? BossStart { get; } = bossStart;

    public int Size => Rows.Count;

    private readonly ConcurrentDictionary<DoorSide, Lazy<OrientedLook>> _oriented = new();

    /// <summary>The room turned so the party's door is on <paramref name="entry"/>. Made once per side (the line-of-sight table of a field is not cheap).</summary>
    public OrientedLook Oriented(DoorSide entry) => _oriented.GetOrAdd(entry, e => new(() => Turn(e))).Value;

    private OrientedLook Turn(DoorSide entry)
    {
        int n = Size;
        int turns = entry switch { DoorSide.West => 0, DoorSide.North => 1, DoorSide.East => 2, _ => 3 };
        var grid = Rows.Select(r => r.ToCharArray()).ToArray();
        Pos Move(Pos p) { for (int t = 0; t < turns; t++) p = new Pos(n - 1 - p.Y, p.X); return p; }   // a quarter turn clockwise: the west side becomes the north side
        for (int t = 0; t < turns; t++)
        {
            var next = new char[n][];
            for (int y = 0; y < n; y++) { next[y] = new char[n]; for (int x = 0; x < n; x++) next[y][x] = grid[n - 1 - x][y]; }
            grid = next;
        }
        var rows = grid.Select(r => new string(r)).ToArray();
        var map = BattleMap.FromRows(rows.Select(r => string.Concat(r.Select(c => Legend[c].Tile switch { Tile.Wall => '#', Tile.Rubble => 'r', _ => '.' }))).ToArray());
        return new OrientedLook(this, entry, rows, map, EnemyStarts.Select(Move).ToArray(), BossStart is { } b ? Move(b) : null);
    }
}

/// <summary>A <see cref="RoomLook"/> turned to a door: the drawing, the battle field the rules play on, and the enemy starts.</summary>
public sealed record OrientedLook(RoomLook Look, DoorSide Entry, IReadOnlyList<string> Rows, BattleMap Map, IReadOnlyList<Pos> EnemyStarts, Pos? BossStart)
{
    /// <summary>
    /// The fight on this field: the heroes next to the party's door, the enemies on the look's starts in order (the boss on its own square; more enemies than starts take the far half of the field).
    /// Nothing is drawn from a random stream, so a saved fight is rebuilt the same way.
    /// </summary>
    public FightLayout Layout(int heroes, int enemies)
    {
        var heroSquares = Map.HeroSpawns(heroes, Entry);
        var taken = new HashSet<Pos>(heroSquares);
        var squares = new List<Pos>();
        if (BossStart is { } b) { squares.Add(b); taken.Add(b); }
        foreach (var p in EnemyStarts) if (squares.Count < enemies && taken.Add(p)) squares.Add(p);
        foreach (var p in Map.EnemySpawns(Entry)) if (squares.Count < enemies && taken.Add(p)) squares.Add(p);
        return new FightLayout(Map, heroSquares, squares);
    }
}

/// <summary>One character of a theme's legend: its name, and the tile the rules play it as (<see cref="Tile.Wall"/> blocks, <see cref="Tile.Rubble"/> costs 2, <see cref="Tile.Floor"/>).</summary>
public sealed record LegendEntry(string Name, Tile Tile);
