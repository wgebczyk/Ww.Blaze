namespace Ww.Blaze.Rules;

/// <summary>The rules a hand-drawn room must keep so every fight on it can be played; <see cref="Check"/> lists what is wrong (empty: fine).</summary>
public static class LookValidator
{
    public const int Size = 16;

    public static IReadOnlyList<string> Check(RoomLook look)
    {
        var errors = new List<string>();
        void Err(string m) => errors.Add($"{look.Id}: {m}");
        var rows = look.Rows;
        if (rows.Count != Size || rows.Any(r => r.Length != Size)) { Err($"must be {Size} rows of {Size} characters"); return errors; }
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (!look.Legend.ContainsKey(rows[y][x])) Err($"character '{rows[y][x]}' at {x},{y} is not in the legend");
        if (errors.Count > 0) return errors;

        bool Wall(int x, int y) => look.TileAt(x, y) == Tile.Wall;

        // the party comes in by the west door, so its first two columns are clear; the other doors keep a clear lane in front of them
        for (int y = 0; y < Size; y++) for (int x = 0; x < 2; x++) if (Wall(x, y)) Err($"wall in the party's columns at {x},{y}");
        int lo = (Size - Door.Width) / 2;
        for (int a = lo; a < lo + Door.Width; a++)
            for (int d = 0; d < 2; d++)
                foreach (var (x, y) in new[] { (d, a), (Size - 1 - d, a), (a, d), (a, Size - 1 - d) })
                    if (Wall(x, y)) Err($"wall in front of a door at {x},{y}");

        // every open square can be reached from the west door (a diagonal step may not cut a wall corner)
        var seen = new bool[Size, Size];
        var stack = new Stack<(int X, int Y)>();
        seen[0, Size / 2] = true; stack.Push((0, Size / 2));
        while (stack.Count > 0)
        {
            var (cx, cy) = stack.Pop();
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = cx + dx, ny = cy + dy;
                    if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= Size || ny >= Size || seen[nx, ny] || Wall(nx, ny)) continue;
                    if (dx != 0 && dy != 0 && (Wall(nx, cy) || Wall(cx, ny))) continue;
                    seen[nx, ny] = true; stack.Push((nx, ny));
                }
        }
        int cut = 0;
        for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++) if (!Wall(x, y) && !seen[x, y]) cut++;
        if (cut > 0) Err($"{cut} open squares cannot be reached");

        // enemy starts: open squares in the half away from the party's door, no repeats; a boss look names where the boss stands
        if (look.EnemyStarts.Count < (look.IsBoss ? 1 : 3)) Err("too few enemy starts");
        if (look.EnemyStarts.Distinct().Count() != look.EnemyStarts.Count) Err("an enemy start is listed twice");
        foreach (var p in look.EnemyStarts)
        {
            if (p.X < 0 || p.Y < 0 || p.X >= Size || p.Y >= Size) Err($"enemy start {p.X},{p.Y} is outside the room");
            else if (Wall(p.X, p.Y)) Err($"enemy start {p.X},{p.Y} is in a wall");
            else if (p.X < Size / 2) Err($"enemy start {p.X},{p.Y} is not in the far half");
        }
        if (look.IsBoss && (look.BossStart is not { } b || !look.EnemyStarts.Contains(b))) Err("a boss look needs a 'boss' square that is also one of its starts");
        if (!look.IsBoss && look.BossStart is not null) Err("only a boss look has a 'boss' square");
        return errors;
    }

    public static IReadOnlyList<string> Check(LevelTheme theme)
    {
        var errors = theme.Looks.SelectMany(Check).ToList();
        if (!theme.Legend.TryGetValue('.', out var floor) || floor.Tile != Tile.Floor) errors.Add($"{theme.Id}: the legend must define '.' as floor");
        if (theme.Looks.Select(l => l.Id).Distinct().Count() != theme.Looks.Count) errors.Add($"{theme.Id}: a look id is used twice");
        if (theme.FightLooks.Count == 0) errors.Add($"{theme.Id}: no fight looks");
        if (theme.BossLooks.Count == 0) errors.Add($"{theme.Id}: no boss looks");
        return errors;
    }
}
