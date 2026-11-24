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

public class KitTests
{
    private static Color Res(string name) => ((SolidColorBrush)Application.Current!.FindResource($"Bz{name}Brush")!).Color;

    private static WriteableBitmap Render(Control c, double w, double h)
    {
        var host = new Border { Background = Brushes.Black, Padding = new Thickness(10), Child = c };
        var window = new Window { Width = w + 20, Height = h + 20, Content = host };
        window.Show();
        return window.CaptureRenderedFrame()!;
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

    [Theory]
    [InlineData(0.8, "Verdigris")]
    [InlineData(0.45, "GiltInk")]
    [InlineData(0.15, "Rubric")]
    public void Bar_colour_follows_the_fraction(double fraction, string colour) =>
        Assert.Equal(colour, BzBar.HealthColour(fraction));

    [AvaloniaFact]
    public void Bar_draws_box_fill_and_ticks()
    {
        var bmp = Render(new BzBar { Fraction = 0.5, Width = 200, Height = 12 }, 200, 12);
        Assert.True(Close(Pixel(bmp, 10 + 100, 10), Res("Ink")), "box top line");
        var empty = Pixel(bmp, 10 + 190, 10 + 6);
        Assert.True(empty.R > 60, "empty part is pale paper over the host");
        Assert.True(Pixel(bmp, 10 + 100, 10 + 6).R < empty.R, "tick at 50 % is darker than the empty part");
    }

    [AvaloniaFact]
    public void Button_kinds_have_their_outline_and_fill()
    {
        foreach (var (kind, line) in new[] { (ButtonKind.Secondary, "Ink"), (ButtonKind.Danger, "Rubric") })
        {
            var bmp = Render(new BzButton { Content = "X", Kind = kind, Width = 120 }, 120, 42);
            Assert.True(Close(Pixel(bmp, 10, 10 + 21), Res(line)) || Close(Pixel(bmp, 11, 10 + 21), Res(line)), $"{kind} outline");
        }
        var primary = Render(new BzButton { Content = "X", Kind = ButtonKind.Primary, Width = 120 }, 120, 42);
        Assert.True(Close(Pixel(primary, 14, 31), Res("Ink")), "primary slab");
        var off = Render(new BzButton { Content = "X", Width = 120, IsEnabled = false }, 120, 42);
        Assert.True(Enumerable.Range(0, 12).Any(i => !Close(Pixel(off, 10 + 40 + i, 10 + 1), Colors.Black, 2)), "disabled outline is dashed");
    }

    [AvaloniaFact]
    public void Button_size_sets_height()
    {
        Assert.Equal(42, new BzButton().Height);
        Assert.Equal(34, new BzButton { Size = ButtonSize.Small }.Height);
    }

    [AvaloniaFact]
    public void Pips_measure_and_fill()
    {
        var pips = new BzPips { Total = 5, Filled = 3 };
        pips.Measure(Size.Infinity);
        Assert.Equal(5 * 11 + 4 * 4, pips.DesiredSize.Width);
        var bmp = Render(new BzPips { Total = 5, Filled = 3 }, 60, 11);
        Assert.True(Close(Pixel(bmp, 10 + 5, 10 + 5), Res("Lapis")), "filled pip");
        Assert.True(Close(Pixel(bmp, 10 + 4 * 15 + 5, 10 + 5), Colors.Black, 2), "free pip is hollow");
    }

    [AvaloniaFact]
    public void Medallion_has_gold_ring()
    {
        var bmp = Render(new BzMedallion { Diameter = 52 }, 52, 52);
        Assert.True(Close(Pixel(bmp, 10 + 26, 10 + 1), Res("Ink"), 40), "ring");
        Assert.True(Close(Pixel(bmp, 10 + 26, 10 + 26), Res("Paper"), 4), "centre");
    }

    [AvaloniaFact]
    public void Portrait_has_an_ink_edge()
    {
        var bmp = Render(new BzPortrait(), 58, 58);
        Assert.True(Close(Pixel(bmp, 10 + 29, 10), Res("Ink"), 10), "edge");
    }

    [AvaloniaFact]
    public void Stepper_respects_limits()
    {
        var s = new BzStepper { Value = 3, Minimum = 2, Maximum = 4 };
        s.Step(-1); s.Step(-1);
        Assert.Equal(2, s.Value);
        Assert.False(s.CanDecrease);
        s.Step(5); s.Step(1);
        Assert.Equal(4, s.Value);
        Assert.False(s.CanIncrease);
    }

    [AvaloniaFact]
    public void Kit_page_renders_to_png()
    {
        var window = new Window { Width = 1500, Height = 720, Content = new KitPage() };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "kit-page.png"), PngBitmapEncoderOptions.Default);
    }
}
