using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Gallery;
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class FrameTests
{
    private static Color Brush(string name) => ((SolidColorBrush)Application.Current!.FindResource($"Bz{name}Brush")!).Color;

    private static (Window Window, WriteableBitmap Frame) Render(BzFrame frame, double w = 200, double h = 100)
    {
        frame.Width = w; frame.Height = h;
        var host = new Border { Background = new SolidColorBrush(Color.Parse("#000000")), Padding = new Thickness(20), Child = frame };
        var window = new Window { Width = w + 40, Height = h + 40, Content = host };
        window.Show();
        return (window, window.CaptureRenderedFrame()!);
    }

    private static Color Pixel(WriteableBitmap bmp, int x, int y)
    {
        using var fb = bmp.Lock();
        var px = new byte[4]; // RGBA
        System.Runtime.InteropServices.Marshal.Copy(fb.Address + y * fb.RowBytes + x * 4, px, 0, 4);
        return Color.FromArgb(px[3], px[0], px[1], px[2]);
    }

    private static bool Close(Color a, Color b, int tol = 6) =>
        Math.Abs(a.R - b.R) <= tol && Math.Abs(a.G - b.G) <= tol && Math.Abs(a.B - b.B) <= tol;

    [AvaloniaTheory]
    [InlineData(1, 1)]
    [InlineData(2, 5)]
    [InlineData(3, 9)]
    public void Content_inset_follows_the_level(int level, double inset)
    {
        var f = new BzFrame { Level = level, Padding = new Thickness(3) };
        Assert.Equal(inset + 3, f.InnerPadding.Left);
        Assert.Equal(inset, BzFrame.InsetOf(level));
    }

    [AvaloniaFact]
    public void Level2_normal_has_gold_line_gap_and_gold_line_filet()
    {
        var (_, bmp) = Render(new BzFrame { Level = 2 });
        // Mid-height, left edge: x = 20 is the frame's left edge. Layers: 1 px gold, 3 px gap, 1 px gold line, then fill.
        Assert.True(Close(Pixel(bmp, 20, 70), Brush("Gold")), "outer line");
        Assert.True(Close(Pixel(bmp, 22, 70), Brush("FrameGap")), "gap");
        Assert.True(Close(Pixel(bmp, 24, 70), Brush("GoldLine")), "inner filet");
    }

    [AvaloniaFact]
    public void Corners_are_scooped_out()
    {
        var (_, bmp) = Render(new BzFrame { Level = 2 });
        // The corner pixel is inside the cut-out circle: nothing of the frame is drawn there.
        Assert.True(Close(Pixel(bmp, 21, 21), Color.Parse("#000000"), 2));
    }

    [AvaloniaFact]
    public void State_changes_line_colour_only()
    {
        var current = Render(new BzFrame { Level = 2, State = FrameState.Current }).Frame;
        var danger = Render(new BzFrame { Level = 2, State = FrameState.Danger }).Frame;
        var locked = Render(new BzFrame { Level = 2, State = FrameState.Locked }).Frame;
        Assert.True(Close(Pixel(current, 20, 70), Brush("Ember")));
        Assert.True(Close(Pixel(danger, 20, 70), Brush("Red")));
        Assert.True(Close(Pixel(locked, 20, 70), Brush("Line")));
        Assert.True(Close(Pixel(locked, 40, 70), Brush("LockedFill"), 3), "locked has a flat fill");
    }

    [AvaloniaFact]
    public void Frames_page_renders_to_png()
    {
        var window = new Window { Width = 1560, Height = 720, Content = new FramesPage() };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "frames-page.png"));
    }
}
