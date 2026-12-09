namespace Ww.Blaze.Rules;

/// <summary>Grid helpers shared by the stages that place rooms on the level map.</summary>
public static class LevelLayout
{
    public static readonly (int Dc, int Dr)[] Steps = [(1, 0), (0, -1), (0, 1), (-1, 0)];

    public static bool Joins(LevelLink l, string a, string b) => (l.A == a && l.B == b) || (l.A == b && l.B == a);

    public static bool InGrid((int Col, int Row) c) => c.Col >= 0 && c.Col < LevelMap.Columns && c.Row >= 0 && c.Row < LevelMap.Rows;

    public static bool Touches((int Col, int Row) a, (int Col, int Row) b) => Math.Abs(a.Col - b.Col) + Math.Abs(a.Row - b.Row) == 1;

    /// <summary>Lays the spine on the grid: a walk with one node per entry of <paramref name="pattern"/> (true = corridor) between the start and the boss. The first thing a layout stage does after it has drawn its own pattern.</summary>
    public static void PlaceSpine(LevelDraft d, List<bool> pattern)
    {
        List<(int Col, int Row)> cells = [];
        for (int attempt = 0; attempt < 400 && cells.Count == 0; attempt++)
            cells = Walk(pattern.Count + 2, d.Rng) ?? [];
        if (cells.Count == 0) throw new InvalidOperationException("No spine found.");

        d.Cells.AddRange(cells);
        d.Corridor.Add(false);
        d.Corridor.AddRange(pattern);
        d.Corridor.Add(false);
        d.Parent.Add(-1);
        for (int i = 1; i < d.Cells.Count; i++) d.Parent.Add(i - 1);
        foreach (var c in d.Cells) d.Occupied.Add(c);
        d.BossIdx = d.Cells.Count - 1;
        d.Placed = d.Spine;
    }

    /// <summary>A self-avoiding walk of <paramref name="length"/> tiles from the west edge, east-biased.</summary>
    public static List<(int Col, int Row)>? Walk(int length, Rng rng)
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
    public static List<RoomKind> Mix(int count, Rng rng)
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

/// <summary>Builds a <see cref="LevelMap"/> from a seed (milestone M3.1) with the recipe the config asks for.</summary>
public static class LevelGenerator
{
    public static LevelMap Generate(DungeonConfig cfg, int partySize, Rng rng) => LevelRecipes.For(cfg).Build(cfg, partySize, rng);
}
