using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The "Linen" table behind every screen of the parchment kit.
/// Same layers and numbers as <c>.bz-table.linen</c> in blaze-parchment.css:
/// base colour, four soft blotches + a warm centre glow, two sets of faint gilt map rings,
/// an edge vignette, and a tiled speckle texture on top. Positions and blotch sizes are
/// relative to the control (like the CSS percentages); ring spacing and speckle are in pixels.
/// Put it as the first (bottom) child of the shell's root Panel. Not hit-testable.
/// </summary>
public sealed class LinenTable : Control
{
    // ---- palette (ARGB) -------------------------------------------------------
    static readonly Color Base = Palette.Table;

    // (centerX%, centerY%, radiusX%, radiusY%, colour, fade-out stop) — drawn bottom to top
    static readonly (double cx, double cy, double rx, double ry, Color c, double end)[] Blotches =
    {
        (0.40, 0.10, 0.22, 0.40, Palette.Alpha(Palette.LinenDark, 20), 0.70), // dark, top
        (0.60, 0.52, 0.45, 0.35, Palette.Alpha(Palette.LinenLight, 20), 0.70), // warm glow, centre
        (0.88, 0.16, 0.30, 0.26, Palette.Alpha(Palette.LinenMid, 23), 0.70), // dark, top right
        (0.18, 0.78, 0.38, 0.30, Palette.Alpha(Palette.LinenWarm, 26), 0.70), // dark, bottom left
    };

    // map rings: centre in %, first radius, step, colour
    static readonly (double cx, double cy, double first, double step, Color c)[] Rings =
    {
        (0.12, 0.18, 110, 220, Palette.Alpha(Palette.GiltBright, 8)),
        (0.82, 0.74,  70, 140, Palette.Alpha(Palette.GiltBright, 11)),
    };

    // vignette: ellipse 120% x 100% centred at 50%,45%; clear to 45%, then to this colour at the edge
    static readonly Color Vignette = Palette.Alpha(Palette.LinenDeep, 36);

    const string NoiseUri = "avares://Ww.Blaze.Client.Avalonia/Assets/Textures/linen-noise-220.png";
    const double NoiseTile = 220;

    static IBrush? _noise;

    public LinenTable()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= 0 || h <= 0) return;
        var area = new Rect(0, 0, w, h);

        using (ctx.PushClip(area))
        {
            // 1. base
            ctx.DrawRectangle(new SolidColorBrush(Base), null, area);

            // 2. blotches and glow — radial gradient filling an ellipse, fading to transparent
            foreach (var b in Blotches)
            {
                var brush = new RadialGradientBrush
                {
                    GradientStops =
                    {
                        new GradientStop(b.c, 0),
                        new GradientStop(Color.FromArgb(0, b.c.R, b.c.G, b.c.B), b.end),
                    },
                };
                ctx.DrawEllipse(brush, null, new Point(b.cx * w, b.cy * h), b.rx * w, b.ry * h);
            }

            // 3. map rings — 1 px circles every `step` px, starting at `first`
            var maxR = Math.Sqrt(w * w + h * h);
            foreach (var r in Rings)
            {
                var pen = new Pen(new SolidColorBrush(r.c), 1);
                var c = new Point(r.cx * w, r.cy * h);
                for (var rad = r.first + 0.5; rad < maxR; rad += r.step)
                    ctx.DrawEllipse(null, pen, c, rad, rad);
            }

            // 4. vignette
            var vig = new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(0, Vignette.R, Vignette.G, Vignette.B), 0.45),
                    new GradientStop(Vignette, 1.0),
                },
            };
            ctx.DrawEllipse(vig, null, new Point(0.5 * w, 0.45 * h), 1.2 * w, 1.0 * h);

            // 5. speckle — 220 px tile, never scaled
            _noise ??= LoadNoise();
            if (_noise != null) ctx.DrawRectangle(_noise, null, area);
        }
    }

    internal static IBrush? LoadNoise()
    {
        try
        {
            var bmp = new Bitmap(AssetLoader.Open(new Uri(NoiseUri)));
            return new ImageBrush(bmp)
            {
                TileMode = TileMode.Tile,
                Stretch = Stretch.None,
                AlignmentX = AlignmentX.Left,
                AlignmentY = AlignmentY.Top,
                DestinationRect = new RelativeRect(0, 0, NoiseTile, NoiseTile, RelativeUnit.Absolute),
            };
        }
        catch
        {
            return null; // texture missing: the table still renders, just without speckle
        }
    }
}
