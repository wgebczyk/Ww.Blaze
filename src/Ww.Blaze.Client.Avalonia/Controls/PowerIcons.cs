using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>How a power icon is drawn now.</summary>
public enum PowerIconState { Normal, Selected, Used }

/// <summary>
/// The power icons of the Try 4 design ("Icon grammar"): one ink line weight on a 24 grid, in three layers that each answer one question. The frame says how often (basic: thin, softer ink; at-will: ink with an inner rule and a notched top left corner; encounter: gilt double frame,
/// faded once used; passive: a round medallion). The glyph says what the power is. The badges (at most two, bottom right, in the colour of the rune category) say what it adds; a reaction has a return tab at the top right.
/// All sizes are those of the board's 56 px tile and scale with the tile.
/// </summary>
public static class PowerIcons
{
    private static readonly Dictionary<string, PowerIconEntry> ByKey = PowerIconData.All.ToDictionary(e => Key(e.Name));

    /// <summary>The lookup key of a power name or id: the last part after a dot, lower case, letters and digits only ("duelist.marking-strike" and "Marking Strike" are the same power).</summary>
    public static string Key(string nameOrId)
    {
        var s = nameOrId[(nameOrId.LastIndexOf('.') + 1)..];
        return new string(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    }

    /// <summary>The icon of a power by its name or id, or null for a power the design does not cover (monster attacks, say).</summary>
    public static PowerIconEntry? Find(params string?[] namesOrIds)
    {
        foreach (var n in namesOrIds)
            if (!string.IsNullOrEmpty(n) && ByKey.TryGetValue(Key(n), out var e)) return e;
        return null;
    }

    private static readonly Color Paper = PowerBadges.Paper, Ink = PowerBadges.Ink, Soft = PowerBadges.Soft, Gilt = PowerBadges.Gilt, BadgeInk = PowerBadges.BadgeInk;

    /// <summary>Extra room the badges take outside the tile at the bottom and right, in tile units of 56 (the radius of the ring beyond the tile).</summary>
    public const double BadgeOverhang = 9;

    /// <summary>Draws the icon in <paramref name="tile"/> (the square of the tile itself); the badges reach <see cref="BadgeOverhang"/> beyond its bottom and right.</summary>
    public static void Draw(DrawingContext ctx, Rect tile, PowerIconEntry e, PowerIconState state = PowerIconState.Normal, Color? glyphColour = null)
    {
        if (state != PowerIconState.Used) { DrawCore(ctx, tile, e, state, glyphColour); return; }
        using (ctx.PushOpacity(.45)) DrawCore(ctx, tile, e, state, glyphColour);   // an encounter power used up is faded until the next fight
    }

    private static void DrawCore(DrawingContext ctx, Rect tile, PowerIconEntry e, PowerIconState state, Color? glyphColour)
    {
        double k = tile.Width / 56;
        bool round = e.Frame == PowerFrame.Passive;
        var paper = round ? PowerBadges.PassivePaper : Paper;

        // frame
        var border = e.Frame switch { PowerFrame.Basic => Soft, PowerFrame.AtWill => Ink, PowerFrame.Encounter => Gilt, _ => Soft };
        if (state == PowerIconState.Selected) border = Gilt;
        double bw = e.Frame == PowerFrame.Basic ? 1 : 1.5;
        var half = bw * k / 2;
        var outer = new Rect(tile.X + half, tile.Y + half, tile.Width - bw * k, tile.Height - bw * k);
        double radius = round ? outer.Width / 2 : 9 * k - half;
        ctx.DrawRectangle(new SolidColorBrush(paper), new Pen(new SolidColorBrush(border), bw * k), outer, radius, radius);
        if (e.Frame is PowerFrame.AtWill or PowerFrame.Passive or PowerFrame.Encounter)
        {
            // the inner rule: 3 px of paper inside the border, then a 1 px rule (at-will, passive) or a 1.5 px gilt band (encounter)
            double band = e.Frame == PowerFrame.Encounter ? 1.5 : 1;
            double inset = (bw + 3 + band / 2) * k;
            var ring = new Rect(tile.X + inset, tile.Y + inset, tile.Width - 2 * inset, tile.Height - 2 * inset);
            var ringColour = e.Frame == PowerFrame.Encounter ? Gilt : round ? Color.FromArgb(77, 43, 33, 24) : Color.FromArgb(56, 43, 33, 24);
            double rr = round ? ring.Width / 2 : Math.Max(0, 9 * k - inset);
            ctx.DrawRectangle(null, new Pen(new SolidColorBrush(ringColour), band * k), ring, rr, rr);
        }
        if (e.Frame == PowerFrame.AtWill)
        {
            // the at-will notch: an ink right triangle, 10 px legs, in the top left corner 4 px inside the border, so at-will reads apart from basic at bar size
            double nx = tile.X + (bw + 4) * k, ny = tile.Y + (bw + 4) * k, n = 10 * k;
            var notch = new StreamGeometry();
            using (var c = notch.Open()) { c.BeginFigure(new Point(nx, ny), true); c.LineTo(new Point(nx + n, ny)); c.LineTo(new Point(nx, ny + n)); c.EndFigure(true); }
            ctx.DrawGeometry(new SolidColorBrush(state == PowerIconState.Selected ? Gilt : Ink), null, notch);
        }

        // glyph
        var colour = glyphColour ?? (state == PowerIconState.Selected ? PowerBadges.GiltInk : e.Frame == PowerFrame.Basic ? Soft : Ink);
        double g = 28 * k;
        using (ctx.PushTransform(Matrix.CreateScale(g / 24, g / 24) * Matrix.CreateTranslation(tile.X + (tile.Width - g) / 2, tile.Y + (tile.Height - g) / 2)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(colour), 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Glyph(e.Glyph));

        // badges: 21 px discs on the bottom right edge, the second one beside the first; a ring of paper and one of ink round them
        for (var i = 0; i < e.Badges.Length; i++)
        {
            double cx = tile.Right - 6 * k - i * 23 * k, cy = tile.Bottom - 6 * k;   // right:-6 and right:17 of the padding box (the 1.5 px border is outside it)
            Disc(ctx, new Point(cx, cy), 10.5 * k, e.Badges[i], 13 * k, ink: true);
        }
        if (e.ReactionTab is { } tab)
            Disc(ctx, new Point(tile.Right - 6 * k, tile.Y + 6 * k), 9.5 * k, tab, 11 * k, ink: false);
    }

    private static void Disc(DrawingContext ctx, Point c, double r, PowerBadge badge, double icon, bool ink)
    {
        double k = r / 10.5;
        if (ink) ctx.DrawEllipse(new SolidColorBrush(Ink), null, c, r + 3 * k, r + 3 * k);
        ctx.DrawEllipse(new SolidColorBrush(Paper), null, c, r + 2 * k, r + 2 * k);
        ctx.DrawEllipse(new SolidColorBrush(Color.Parse(badge.Colour)), null, c, r, r);
        using (ctx.PushTransform(Matrix.CreateScale(icon / 24, icon / 24) * Matrix.CreateTranslation(c.X - icon / 2, c.Y - icon / 2)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(BadgeInk), 2.4, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Glyph(badge.Path));
    }

    private static readonly Dictionary<string, Geometry> Cache = [];

    private static Geometry Glyph(string path)
    {
        if (!Cache.TryGetValue(path, out var g)) Cache[path] = g = Geometry.Parse(path);
        return g;
    }
}

/// <summary>A power's icon as a control (for cards): the tile at <see cref="TileSize"/> px, with room for the badges beyond its bottom right.</summary>
public sealed class BzPowerTile : Control
{
    public double TileSize { get; }
    private readonly PowerIconEntry _entry;

    public BzPowerTile(PowerIconEntry entry, double tileSize = 48) { _entry = entry; TileSize = tileSize; }

    protected override Size MeasureOverride(Size available)
    {
        double extra = PowerIcons.BadgeOverhang * TileSize / 56;
        return new Size(TileSize + extra, TileSize + extra);
    }

    public override void Render(DrawingContext ctx) => PowerIcons.Draw(ctx, new Rect(0, 0, TileSize, TileSize), _entry);
}
