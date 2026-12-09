using Ww.Blaze.Client.Avalonia.Models;

using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Mock;

public enum GridMode { Plain, Attack, Move, Aura }

/// <summary>
/// Mock combat grid for M1 (decision D1): a made-up 16 × 16 room with its wall ring (18 × 18 drawn), four heroes and two creatures, in
/// the four modes of the boards. The overlays are worked out here with simple rules (reach with rubble costing 2, line of sight by
/// sampling, aura radius 5) because M1 has no engine; in M2 the server's previews fill the same <see cref="CombatGridState"/>.
/// </summary>
public static class MockCombatGrid
{
    public const int Playable = 16;
    public const int Drawn = Playable + 2;

    /// <summary>The 16 × 16 room: '.' floor, '#' wall, 'o' pillar, 'r' rubble.</summary>
    public static readonly string[] Room =
    [
        "................",
        "...###.......o..",
        "...#............",
        "......rr........",
        ".........o......",
        "................",
        "..o.........##..",
        "......rr.....#..",
        ".....rrr........",
        "................",
        "....###.........",
        "..........rr....",
        "................",
        "...o............",
        "................",
        "................",
    ];

    // Doors in the wall ring, 4 wide (D17): top columns 8-11, bottom columns 4-7, left rows 6-9 (the entry).
    private static readonly (int From, int To) TopDoor = (8, 11), BottomDoor = (4, 7), LeftDoor = (6, 9);

    public static CombatGridState Create(GridMode mode)
    {
        var s = new CombatGridState(Drawn, Drawn);
        for (var r = 0; r < Drawn; r++)
            for (var c = 0; c < Drawn; c++)
            {
                if (!s.IsPlayable(c, r)) { s.Terrain[c, r] = Terrain.Wall; continue; }
                s.Terrain[c, r] = Room[r - 1][c - 1] switch { '#' => Terrain.Wall, 'o' => Terrain.Pillar, 'r' => Terrain.Rubble, _ => Terrain.Floor };
            }
        for (var c = TopDoor.From; c <= TopDoor.To; c++) s.Terrain[c, 0] = Terrain.Door;
        for (var c = BottomDoor.From; c <= BottomDoor.To; c++) s.Terrain[c, Drawn - 1] = Terrain.Door;
        for (var r = LeftDoor.From; r <= LeftDoor.To; r++) { s.Terrain[0, r] = Terrain.Door; s.EntryDoors.Add((0, r)); }

        var active = mode != GridMode.Plain;
        s.Units.Add(new GridUnit(4, 8, UnitSide.Hero, "B", Palette.Hex.GiltBright, 56 / 75.0, Name: "Brann"));
        s.Units.Add(new GridUnit(3, 6, UnitSide.Hero, "I", Palette.Hex.BrightLapis, 31 / 55.0, active, "Isolde"));
        s.Units.Add(new GridUnit(3, 8, UnitSide.Hero, "K", Palette.Hex.BrightVerdigris, 52 / 65.0, Name: "Kess"));
        s.Units.Add(new GridUnit(5, 5, UnitSide.Hero, "O", Palette.Hex.GiltBright, 1, Name: "Orm"));
        s.Units.Add(new GridUnit(12, 6, UnitSide.Monster, "", "", 52 / 75.0, Name: "Cinder Brute"));
        s.Units.Add(new GridUnit(15, 9, UnitSide.Monster, "", "", 1, Name: "Ash Acolyte"));

        switch (mode)
        {
            case GridMode.Attack: Attack(s); break;
            case GridMode.Move: Move(s); break;
            case GridMode.Aura: Auras(s); break;
        }
        return s;
    }

    /// <summary>Line of sight between two squares by sampling along the line; walls and pillars in between block it.</summary>
    public static bool LineOfSight(CombatGridState s, int ac, int ar, int bc, int br)
    {
        const int n = 48;
        for (var i = 1; i < n; i++)
        {
            var t = i / (double)n;
            var c = (int)Math.Floor(ac + 0.5 + (bc - ac) * t);
            var r = (int)Math.Floor(ar + 0.5 + (br - ar) * t);
            if ((c == ac && r == ar) || (c == bc && r == br)) continue;
            if (s.Blocks(c, r)) return false;
        }
        return true;
    }

    private static void Attack(CombatGridState s)
    {
        const int bc = 12, br = 6;
        for (var dr = -2; dr <= 2; dr++)
            for (var dc = -2; dc <= 2; dc++)
            {
                int c = bc + dc, r = br + dr;
                if (!s.IsPlayable(c, r) || s.Blocks(c, r)) continue;
                s.Overlays[c, r] |= LineOfSight(s, bc, br, c, r) ? CellOverlay.Area : CellOverlay.NoLos;
            }
        // A square in the burst that the pillar and wall hide, for the "no line of sight" chip.
        var hidden = Enumerable.Range(-2, 5).SelectMany(dr => Enumerable.Range(-2, 5).Select(dc => (c: bc + dc, r: br + dr)))
            .Where(p => s.IsPlayable(p.c, p.r) && s.Overlays[p.c, p.r].HasFlag(CellOverlay.NoLos)).Cast<(int c, int r)?>().FirstOrDefault();
        var (nc, nr) = hidden ?? (bc + 1, br + 2);
        s.Attack = new AttackPreview(3, 6, bc, br, bc, br, 5, "75%", nc, nr, "no LOS");
    }

    private static void Move(CombatGridState s)
    {
        const int sc = 3, sr = 6, budget = 6;
        bool Occupied(int c, int r) => s.Units.Any(u => u.Side == UnitSide.Monster && u.Col == c && u.Row == r);
        bool Ally(int c, int r) => s.Units.Any(u => u.Side == UnitSide.Hero && !u.IsActive && u.Col == c && u.Row == r);

        var dist = new Dictionary<(int, int), int> { [(sc, sr)] = 0 };
        var prev = new Dictionary<(int, int), (int, int)>();
        var open = new List<(int c, int r, int d)> { (sc, sr, 0) };
        while (open.Count > 0)
        {
            open.Sort((a, b) => a.d.CompareTo(b.d));
            var cur = open[0]; open.RemoveAt(0);
            if (cur.d > dist[(cur.c, cur.r)]) continue;
            for (var dr = -1; dr <= 1; dr++)
                for (var dc = -1; dc <= 1; dc++)
                {
                    if (dc == 0 && dr == 0) continue;
                    int nc = cur.c + dc, nr = cur.r + dr;
                    if (!s.IsPlayable(nc, nr) || s.Blocks(nc, nr) || Occupied(nc, nr)) continue;
                    if (dc != 0 && dr != 0 && (s.Blocks(cur.c + dc, cur.r) || s.Blocks(cur.c, cur.r + dr))) continue; // no cutting corners
                    var nd = cur.d + (s.Terrain[nc, nr] == Terrain.Rubble ? 2 : 1);
                    if (nd > budget) continue;
                    if (!dist.TryGetValue((nc, nr), out var old) || nd < old)
                    {
                        dist[(nc, nr)] = nd;
                        prev[(nc, nr)] = (cur.c, cur.r);
                        open.Add((nc, nr, nd));
                    }
                }
        }

        foreach (var ((c, r), _) in dist)
        {
            if ((c, r) == (sc, sr) || Ally(c, r)) continue;
            s.Overlays[c, r] |= CellOverlay.Reach;
            if (s.Terrain[c, r] == Terrain.Rubble) s.Labels[c, r] = "x2";
        }

        var dest = (c: 6, r: 9);
        if (!dist.ContainsKey(dest)) return;
        var steps = new List<(int Col, int Row)>();
        var k = dest;
        while (k != (sc, sr)) { steps.Insert(0, k); k = prev[k]; }
        foreach (var (c, r) in steps) s.StepNumbers[c, r] = dist[(c, r)];
        s.Path = new GridPath(sc, sr, steps, $"Move {dist[dest]} / {budget}, last step over rubble");
    }

    private static void Auras(CombatGridState s)
    {
        void Paint(int cc, int cr, int rad, CellOverlay kind)
        {
            for (var dr = -rad; dr <= rad; dr++)
                for (var dc = -rad; dc <= rad; dc++)
                {
                    int c = cc + dc, r = cr + dr;
                    if (!s.IsPlayable(c, r) || s.Blocks(c, r)) continue;
                    s.Overlays[c, r] |= kind;
                }
        }
        Paint(3, 6, 5, CellOverlay.AllyAura);   // Isolde, radius 5
        Paint(4, 8, 5, CellOverlay.EnemyAura);  // Brann, radius 5
    }
}
