using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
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
    public void Level2_normal_has_ink_rule_open_gap_and_inner_rule()
    {
        var (_, bmp) = Render(new BzFrame { Level = 2 });
        // Mid-height, left edge: x = 20 is the frame's left edge. Layers: 1 px ink rule, 3 px gap (the table shows through), 1 px rule, paper.
        Assert.True(Close(Pixel(bmp, 20, 70), Brush("Ink")), "outer rule");
        Assert.True(Close(Pixel(bmp, 22, 70), Color.Parse("#000000"), 2), "gap shows what is behind");
        Assert.True(Close(Pixel(bmp, 40, 70), Brush("Paper"), 40), "paper inside");
    }

    [AvaloniaFact]
    public void Corners_carry_fleurons_outside_the_frame()
    {
        var (_, bmp) = Render(new BzFrame { Level = 2 });
        // The frame sits 20 px (host padding) + its reserved outset from the window corner; the fleuron centre is 6 px outside its corner.
        var corner = (X: 20 + BzFrame.Outset.Left, Y: 20 + BzFrame.Outset.Top);
        Assert.False(Close(Pixel(bmp, (int)corner.X - 3, (int)corner.Y - 3), Color.Parse("#000000"), 2), "a fleuron hangs outside the corner");
    }

    [AvaloniaFact]
    public void Frames_of_every_level_share_their_main_border_side_by_side_and_stacked()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var column = new StackPanel();
        var frames = new List<BzFrame>();
        for (var level = 1; level <= 3; level++)
        {
            frames.Add(new BzFrame { Level = level, Width = 120, Height = 60 });
            row.Children.Add(frames[^1]);
            var stacked = new BzFrame { Level = level, Width = 120, Height = 60 };
            frames.Add(stacked);
            column.Children.Add(stacked);
        }
        var window = new Window { Width = 800, Height = 600, Content = new StackPanel { Children = { row, column } } };
        window.Show();
        var inRow = frames.Where((_, i) => i % 2 == 0).ToList();
        var inColumn = frames.Where((_, i) => i % 2 == 1).ToList();
        Assert.Single(inRow.Select(f => f.Bounds.Top).Distinct());
        Assert.Single(inRow.Select(f => f.Bounds.Height).Distinct());
        Assert.Single(inColumn.Select(f => f.Bounds.Left).Distinct());
        // The gap between neighbours is the same whichever levels meet.
        Assert.Single(inRow.Zip(inRow.Skip(1), (a, b) => b.Bounds.Left - a.Bounds.Right).Distinct());
        Assert.Single(inColumn.Zip(inColumn.Skip(1), (a, b) => b.Bounds.Top - a.Bounds.Bottom).Distinct());
        window.Close();
    }

    [AvaloniaFact]
    public void A_parent_sized_to_its_frame_does_not_clip_the_ornaments()
    {
        foreach (var level in new[] { 1, 2, 3 })
        {
            var frame = new BzFrame { Level = level, Width = 120, Height = 60 };
            var parent = new Border { Child = frame, ClipToBounds = true };
            parent.Measure(Size.Infinity);
            Assert.True(parent.DesiredSize.Width >= 120 + BzFrame.Outset.Left + BzFrame.Outset.Right);
            Assert.True(parent.DesiredSize.Height >= 60 + BzFrame.Outset.Top + BzFrame.Outset.Bottom);
        }
    }

    [AvaloniaFact]
    public void State_changes_line_colour_only()
    {
        var current = Render(new BzFrame { Level = 2, State = FrameState.Current }).Frame;
        var danger = Render(new BzFrame { Level = 2, State = FrameState.Danger }).Frame;
        var locked = Render(new BzFrame { Level = 2, State = FrameState.Locked }).Frame;
        Assert.True(Close(Pixel(current, 20, 70), global::Avalonia.Media.Color.Parse("#7a5410"), 12), "Current: the kit draws the outer line in dark gilt (.f2.is-current)");
        Assert.True(Close(Pixel(danger, 20, 70), Brush("Rubric")));
        Assert.True(Close(Pixel(locked, 40, 70), Brush("PaperFaded"), 12), "locked has faded paper");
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
        frame!.Save(Path.Combine(dir, "frames-page.png"), PngBitmapEncoderOptions.Default);
    }
}
