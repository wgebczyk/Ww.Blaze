using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace Ww.Blaze.Poc.ParchmentRoom;

/// <summary>Escape hatch to raw Skia from an Avalonia control: everything Avalonia's own brushes cannot do (noise shaders, mask-filter blur on a path).</summary>
internal sealed class SkiaOp(Rect bounds, Action<SKCanvas> draw) : ICustomDrawOperation
{
    public Rect Bounds => bounds;
    public bool HitTest(Point p) => false;
    public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
    public void Dispose() { }

    public void Render(ImmediateDrawingContext context)
    {
        if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return;
        using var lease = feature.Lease();
        var canvas = lease.SkCanvas;
        canvas.Save();
        canvas.ClipRect(new SKRect((float)bounds.Left, (float)bounds.Top, (float)bounds.Right, (float)bounds.Bottom));
        draw(canvas);
        canvas.Restore();
    }
}

internal static class Skia
{
    /// <summary>Paper grain: slow mottling plus fine tooth, both Perlin noise tinted umber. <paramref name="strength"/> 1 is the map; panels use less.</summary>
    public static void Grain(DrawingContext ctx, Rect area, double strength = 1)
    {
        ctx.Custom(new SkiaOp(area, c =>
        {
            var r = new SKRect((float)area.Left, (float)area.Top, (float)area.Right, (float)area.Bottom);
            using var mottle = new SKPaint
            {
                Shader = SKShader.CreatePerlinNoiseFractalNoise(0.0035f, 0.0035f, 3, 7),
                ColorFilter = SKColorFilter.CreateBlendMode(new SKColor(0x6b, 0x4a, 0x1c, (byte)(30 * strength)), SKBlendMode.SrcIn),
            };
            c.DrawRect(r, mottle);
            using var tooth = new SKPaint
            {
                Shader = SKShader.CreatePerlinNoiseFractalNoise(0.85f, 0.85f, 2, 3),
                ColorFilter = SKColorFilter.CreateBlendMode(new SKColor(0x3a, 0x28, 0x10, (byte)(22 * strength)), SKBlendMode.SrcIn),
            };
            c.DrawRect(r, tooth);
        }));
    }

    /// <summary>Everything outside <paramref name="hole"/> darkened with a soft edge (the "rest of the level is in shadow" layer).</summary>
    public static void Shadow(DrawingContext ctx, Rect area, Rect hole, double opacity, double blur)
    {
        ctx.Custom(new SkiaOp(area, c =>
        {
            using var path = new SKPath { FillType = SKPathFillType.EvenOdd };
            path.AddRect(new SKRect((float)area.Left, (float)area.Top, (float)area.Right, (float)area.Bottom));
            path.AddRect(new SKRect((float)hole.Left, (float)hole.Top, (float)hole.Right, (float)hole.Bottom));
            using var paint = new SKPaint
            {
                Color = new SKColor(0x24, 0x17, 0x0c, (byte)(255 * opacity)),
                MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, (float)blur),
                IsAntialias = true,
            };
            c.DrawPath(path, paint);
        }));
    }
}
