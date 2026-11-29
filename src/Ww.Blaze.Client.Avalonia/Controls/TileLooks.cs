using Avalonia;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The floor and rubble tile drawings of the Try 2 design (board P2Tiles): 12 floor marks and 8 rubble kinds, each with a roll weight, every one drawn on a 56 unit tile in the Room board's ink, and any of them turned a quarter.
/// Nothing is random at run time: a tile's look is made from the room's seed and the tile's own coordinates, so a room looks the same every time it is entered. A marked floor tile never repeats the mark of its left or upper
/// neighbour, which keeps cracks from lining up in rows. Rubble is always the brown tint and the same cost whichever stones lie there.
/// </summary>
internal static class TileLooks
{
    private const int Plain = 0;
    private static readonly int[] FloorWeights = [30, 14, 14, 8, 8, 4, 5, 5, 4, 4, 2, 2];   // plain, hairline across, hairline down, hairline + fork, two slabs, four slabs, chipped corner, worn hollow, old stain, scuffs, grit, spider crack
    private static readonly int[] RubbleWeights = [30, 15, 12, 8, 5, 12, 10, 8];            // scatter, dense, corner heap, fallen block, broken drum, wall spill, gravel, heavy stones

    private static readonly Color Ink = Color.Parse("#2b2118");
    private static readonly Color Stone = Color.Parse("#c9b285");
    private static readonly Color Grit = Color.Parse("#5a4a38");

    /// <summary>What a tile shows: its mark (0 is plain) and its quarter turns (0 to 3).</summary>
    public readonly record struct Look(int Mark, int Turns);

    /// <summary>The look of every floor and rubble tile of the field (other tiles stay plain); the same state and seed always give the same result.</summary>
    public static Look[,] Roll(CombatGridState s)
    {
        var looks = new Look[s.Columns, s.Rows];
        for (var r = 0; r < s.Rows; r++)
            for (var c = 0; c < s.Columns; c++)
            {
                var t = s.Terrain[c, r];
                if (t is not (Terrain.Floor or Terrain.Rubble or Terrain.Door)) continue;   // an exit is a floor tile like any other
                var rng = Mix(s.Seed, c, r, 1);
                var rubble = t == Terrain.Rubble;
                var weights = rubble ? RubbleWeights : FloorWeights;
                int mark = Pick(rng, weights);
                if (!rubble && mark != Plain)
                {
                    // a marked tile never repeats the mark of its left or upper neighbour: roll again, then settle for plain
                    for (var tries = 0; tries < 4 && (Same(looks, s, c - 1, r, mark) || Same(looks, s, c, r - 1, mark)); tries++) mark = Pick(rng, weights);
                    if (Same(looks, s, c - 1, r, mark) || Same(looks, s, c, r - 1, mark)) mark = Plain;
                }
                looks[c, r] = new Look(mark, rng.Next(4));
            }
        return looks;
    }

    /// <summary>The look of a floor tile outside the field (the corridor beyond an exit), from the same seed and its own coordinates.</summary>
    public static Look RollOutside(CombatGridState s, int c, int r)
    {
        var rng = Mix(s.Seed, c, r, 1);
        return new Look(Pick(rng, FloorWeights), rng.Next(4));
    }

    private static bool Same(Look[,] looks, CombatGridState s, int c, int r, int mark) =>
        c >= 0 && r >= 0 && s.Terrain[c, r] is Terrain.Floor or Terrain.Door && looks[c, r].Mark == mark;

    private static int Pick(Random rng, int[] weights)
    {
        int roll = rng.Next(weights.Sum()), i = 0;
        while (roll >= weights[i]) roll -= weights[i++];
        return i;
    }

    /// <summary>A generator that depends only on the room's seed and the tile (and a salt), never on the process: the same on every run and machine.</summary>
    private static Random Mix(int seed, int c, int r, int salt) =>
        new(unchecked(seed * 73856093 ^ (c + 1) * 19349663 ^ (r + 1) * 83492791 ^ salt * 2654435));

    /// <summary>Draws a tile's mark inside <paramref name="clip"/> (the tile less its grid line); the tile spans <paramref name="origin"/> to + <paramref name="size"/>.</summary>
    public static void Draw(DrawingContext ctx, CombatGridState s, Look look, bool rubble, int c, int r, Point origin, double size, Rect clip)
    {
        if (!rubble && look.Mark == Plain) return;
        var rng = Mix(s.Seed, c, r, 2);
        using var clipped = ctx.PushClip(clip);
        var turn = Matrix.CreateTranslation(-28, -28) * Matrix.CreateRotation(look.Turns * Math.PI / 2) * Matrix.CreateTranslation(28, 28);
        using var placed = ctx.PushTransform(turn * Matrix.CreateScale(size / 56, size / 56) * Matrix.CreateTranslation(origin.X, origin.Y));
        if (rubble) Rubble(ctx, look.Mark, rng); else FloorMark(ctx, look.Mark, rng);
    }

    // -- floor --------------------------------------------------------------------------------------------------------

    private static Pen Line(double opacity, double width) => new(new SolidColorBrush(Ink, opacity), width, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    private static double U(Random rng, double lo, double hi) => lo + rng.NextDouble() * (hi - lo);

    private static void FloorMark(DrawingContext ctx, int mark, Random rng)
    {
        switch (mark)
        {
            case 1: Hairline(ctx, rng, false); break;
            case 2: Hairline(ctx, rng, true); break;
            case 3:
                Hairline(ctx, rng, false, 36, 44);
                double fx = U(rng, 10, 30), fy = U(rng, 8, 22);
                Path(ctx, Line(.35, .9), $"M{F(fx)} {F(fy)} l6.7 2.8 l3.4 6.7 m-3.4 -6.7 l5.6 -3.4");
                break;
            case 4:
                double hy = U(rng, 16, 38), vx = U(rng, 16, 40);
                Path(ctx, Line(.14, 1.1), $"M0 {F(hy)} H56");
                Path(ctx, Line(.14, 1.1), rng.Next(2) == 0 ? $"M{F(vx)} {F(hy)} V56" : $"M{F(vx)} {F(hy)} V0");
                break;
            case 5:
                Path(ctx, Line(.11, 1), "M28 0 V56 M0 28 H56");
                double sx = rng.Next(2) == 0 ? U(rng, 2, 10) : U(rng, 34, 42), sy = rng.Next(2) == 0 ? U(rng, 6, 14) : U(rng, 34, 46);
                Path(ctx, Line(.14, .9), $"M{F(sx)} {F(sy)} L{F(sx + U(rng, 14, 20))} {F(sy - U(rng, 1, 4))}");
                break;
            case 6:
                double a = U(rng, 8, 11), b = U(rng, 9, 12);
                var chip = Poly([new(0, 0), new(a, 0), new(a * .45, U(rng, 5, 6.5)), new(0, b)]);
                ctx.DrawGeometry(new SolidColorBrush(Color.Parse("#dfcda4")), Line(.35, .8), chip);
                break;
            case 7:
                ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#96682f"), .09), null, new Point(U(rng, 22, 34), U(rng, 22, 34)), U(rng, 13, 19), U(rng, 8, 12));
                break;
            case 8:
                double cx = U(rng, 16, 40), cy = U(rng, 16, 40), rad = U(rng, 8, 13);
                var pts = new List<Point>();
                for (var i = 0; i < 9; i++)
                {
                    double ang = i * 2 * Math.PI / 9 + U(rng, -.25, .25), rr = rad * U(rng, .65, 1.15);
                    pts.Add(new Point(cx + rr * Math.Cos(ang), cy + rr * Math.Sin(ang) * .8));
                }
                ctx.DrawGeometry(new SolidColorBrush(Ink, .07), null, Poly(pts));
                break;
            case 9:
                double ox = U(rng, 8, 26), oy = U(rng, 12, 30);
                for (var i = 0; i < 3; i++)
                    Path(ctx, Line(.2, .8), $"M{F(ox + i * 4)} {F(oy + i * 2)} l{F(U(rng, 8, 11))} {F(-U(rng, .8, 1.3))}");
                break;
            case 10:
                for (var i = 0; i < 4; i++)
                    ctx.DrawEllipse(new SolidColorBrush(Grit, .45), null, new Point(U(rng, 6, 50), U(rng, 6, 50)), U(rng, .8, 1.4), U(rng, .8, 1.4));
                break;
            case 11:
                double px = U(rng, 16, 40), py = U(rng, 16, 40);
                var sb = new System.Text.StringBuilder();
                for (var i = 0; i < 5; i++)
                {
                    double ang = i * 2 * Math.PI / 5 + U(rng, -.5, .5), len = U(rng, 12, 20);
                    double mx = px + len * .5 * Math.Cos(ang) + U(rng, -1.5, 1.5), my = py + len * .5 * Math.Sin(ang) + U(rng, -1.5, 1.5);
                    sb.Append($"M{F(px)} {F(py)} L{F(mx)} {F(my)} L{F(px + len * Math.Cos(ang))} {F(py + len * Math.Sin(ang))} ");
                }
                Path(ctx, Line(.22, .8), sb.ToString());
                break;
        }
    }

    private static void Hairline(DrawingContext ctx, Random rng, bool down, double lo = 14, double hi = 42)
    {
        double p = U(rng, lo, hi), mid = U(rng, 25, 35), j = U(rng, -1.2, 1.2), k = U(rng, -1.2, 1.2);
        var d = down ? $"M{F(p)} 1 L{F(p + j)} {F(mid)} L{F(p + k)} 55" : $"M1 {F(p)} L{F(mid)} {F(p + j)} L55 {F(p + k)}";
        Path(ctx, Line(.16, .9), d);
    }

    // -- rubble -------------------------------------------------------------------------------------------------------

    private static void Rubble(DrawingContext ctx, int kind, Random rng)
    {
        switch (kind)
        {
            case 0:   // scatter
                for (int i = 0, n = rng.Next(5, 8); i < n; i++) Rock(ctx, rng, U(rng, 8, 48), U(rng, 8, 48), U(rng, 2.6, 4.4), false);
                break;
            case 1:   // dense: grit and small stones everywhere
                for (var i = 0; i < 8; i++) ctx.DrawEllipse(new SolidColorBrush(Grit, .5), null, new Point(U(rng, 5, 51), U(rng, 5, 51)), .9, .9);
                for (int i = 0, n = rng.Next(8, 11); i < n; i++) Rock(ctx, rng, U(rng, 6, 50), U(rng, 6, 50), U(rng, 2.0, 3.6), false);
                break;
            case 2:   // corner heap: a pile against one corner
                for (int i = 0, n = rng.Next(6, 9); i < n; i++)
                {
                    double d = U(rng, 0, 1); d *= d;
                    Rock(ctx, rng, 50 - d * U(rng, 4, 20), 6 + d * U(rng, 4, 22), U(rng, 3, 6), true);
                }
                break;
            case 3:   // fallen block: one slab with a crack, a few chips beside it
                double cx = U(rng, 24, 32), cy = U(rng, 22, 30), w = U(rng, 15, 18), h = U(rng, 10, 12), tilt = U(rng, -.25, .25);
                var slab = new List<Point>();
                foreach (var (x, y) in new[] { (-w, -h), (w, -h * .9), (w * .9, h), (-w * .95, h * 1.05) })
                    slab.Add(new Point(cx + x * Math.Cos(tilt) - y * Math.Sin(tilt), cy + x * Math.Sin(tilt) + y * Math.Cos(tilt)));
                Shape(ctx, Poly(slab), true);
                Path(ctx, Line(.45, .8), $"M{F(cx - 4)} {F(cy - h * .8)} L{F(cx)} {F(cy)} L{F(cx - 3)} {F(cy + h * .8)}");
                for (var i = 0; i < 3; i++) Rock(ctx, rng, rng.Next(2) == 0 ? U(rng, 40, 51) : U(rng, 5, 14), rng.Next(2) == 0 ? U(rng, 40, 50) : U(rng, 5, 12), U(rng, 2.2, 3.2), false);
                break;
            case 4:   // broken drum: a round slab, rings and a crack
                double ex = U(rng, 24, 30), ey = U(rng, 22, 28);
                ctx.DrawEllipse(new SolidColorBrush(Ink, .2), null, new Point(ex + 1, ey + 1.6), 13, 11);
                ctx.DrawEllipse(new SolidColorBrush(Stone), new Pen(new SolidColorBrush(Ink), .9), new Point(ex, ey), 13, 11);
                ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Ink, .3), .7), new Point(ex, ey), 8.5, 7);
                Path(ctx, Line(.5, .8), $"M{F(ex + 3)} {F(ey - 11)} L{F(ex + 1)} {F(ey - 3)} L{F(ex + 5)} {F(ey + 4)} L{F(ex + 3)} {F(ey + 11)}");
                Rock(ctx, rng, U(rng, 40, 48), U(rng, 36, 46), U(rng, 2.4, 3.2), false);
                Rock(ctx, rng, U(rng, 7, 13), U(rng, 38, 44), U(rng, 2.4, 3.2), false);
                break;
            case 5:   // wall spill: stones fallen from the wall along one edge
                for (int i = 0, n = rng.Next(7, 10); i < n; i++)
                {
                    double d = U(rng, 0, 1); d *= d;
                    Rock(ctx, rng, U(rng, 4, 50), 4 + d * U(rng, 4, 20), U(rng, 2.4, 5.4), i % 3 == 0);
                }
                break;
            case 6:   // gravel: a drift of small stones
                double gx = U(rng, 18, 38), gy = U(rng, 18, 38);
                for (int i = 0, n = rng.Next(12, 16); i < n; i++) Rock(ctx, rng, gx + U(rng, -16, 16), gy + U(rng, -16, 16), U(rng, 1.4, 2.3), false, 5);
                break;
            case 7:   // heavy stones: four big ones
                var spots = new[] { (14.0, 17.0), (38.0, 14.0), (28.0, 35.0), (46.0, 34.0) };
                foreach (var (x, y) in spots) Rock(ctx, rng, x + U(rng, -3, 3), y + U(rng, -3, 3), U(rng, 6.5, 10), true);
                break;
        }
    }

    /// <summary>A stone: an irregular polygon in the stone colour with an ink outline; the bigger ones also throw a short shadow.</summary>
    private static void Rock(DrawingContext ctx, Random rng, double cx, double cy, double rad, bool shadow, int sides = 0)
    {
        int n = sides > 0 ? sides : rng.Next(5, 7);
        var pts = new List<Point>();
        double start = U(rng, 0, 6.28);
        for (var i = 0; i < n; i++)
        {
            double ang = start + i * 2 * Math.PI / n + U(rng, -.3, .3), rr = rad * U(rng, .75, 1.15);
            pts.Add(new Point(cx + rr * Math.Cos(ang), cy + rr * Math.Sin(ang) * .9));
        }
        Shape(ctx, Poly(pts), shadow);
    }

    private static void Shape(DrawingContext ctx, StreamGeometry g, bool shadow)
    {
        if (shadow)
            using (ctx.PushTransform(Matrix.CreateTranslation(.9, 1.3)))
                ctx.DrawGeometry(new SolidColorBrush(Ink, .2), null, g);
        ctx.DrawGeometry(new SolidColorBrush(Stone), new Pen(new SolidColorBrush(Ink), .9, lineJoin: PenLineJoin.Round), g);
    }

    // -- small helpers ------------------------------------------------------------------------------------------------

    private static string F(double v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

    private static void Path(DrawingContext ctx, Pen pen, string data) => ctx.DrawGeometry(null, pen, Geometry.Parse(data));

    private static StreamGeometry Poly(IReadOnlyList<Point> pts)
    {
        var g = new StreamGeometry();
        using var gc = g.Open();
        gc.BeginFigure(pts[0], true);
        for (var i = 1; i < pts.Count; i++) gc.LineTo(pts[i]);
        gc.EndFigure(true);
        return g;
    }
}
