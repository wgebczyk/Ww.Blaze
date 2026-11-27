using TUnit.Core.Executors;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Gallery;
using System.Threading.Tasks;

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

    [Test]
    [Arguments(0.8, "Verdigris")]
    [Arguments(0.45, "GiltInk")]
    [Arguments(0.15, "Rubric")]
    public async Task Bar_colour_follows_the_fraction(double fraction, string colour) =>
        await Assert.That(BzBar.HealthColour(fraction)).IsEqualTo(colour);

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Bar_draws_box_fill_and_ticks()
    {
        var bmp = Render(new BzBar { Fraction = 0.5, Width = 200, Height = 12 }, 200, 12);
        await Assert.That(Close(Pixel(bmp, 10 + 100, 10), Res("Ink"))).IsTrue().Because("box top line");
        var empty = Pixel(bmp, 10 + 190, 10 + 6);
        await Assert.That(empty.R > 60).IsTrue().Because("empty part is pale paper over the host");
        await Assert.That(Pixel(bmp, 10 + 100, 10 + 6).R < empty.R).IsTrue().Because("tick at 50 % is darker than the empty part");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Button_kinds_have_their_outline_and_fill()
    {
        foreach (var (kind, line) in new[] { (ButtonKind.Secondary, "Ink"), (ButtonKind.Danger, "Rubric") })
        {
            var bmp = Render(new BzButton { Content = "X", Kind = kind, Width = 120 }, 120, 42);
            await Assert.That(Close(Pixel(bmp, 10, 10 + 21), Res(line)) || Close(Pixel(bmp, 11, 10 + 21), Res(line))).IsTrue().Because($"{kind} outline");
        }
        var primary = Render(new BzButton { Content = "X", Kind = ButtonKind.Primary, Width = 120 }, 120, 42);
        await Assert.That(Close(Pixel(primary, 14, 31), Res("Ink"))).IsTrue().Because("primary slab");
        var off = Render(new BzButton { Content = "X", Width = 120, IsEnabled = false }, 120, 42);
        await Assert.That(Enumerable.Range(0, 12).Any(i => !Close(Pixel(off, 10 + 40 + i, 10 + 1), Colors.Black, 2))).IsTrue().Because("disabled outline is dashed");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Button_size_sets_height()
    {
        await Assert.That(new BzButton().Height).IsEqualTo(42);
        await Assert.That(new BzButton { Size = ButtonSize.Small }.Height).IsEqualTo(34);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Pips_measure_and_fill()
    {
        var pips = new BzPips { Total = 5, Filled = 3 };
        pips.Measure(Size.Infinity);
        await Assert.That(pips.DesiredSize.Width).IsEqualTo(5 * 11 + 4 * 4);
        var bmp = Render(new BzPips { Total = 5, Filled = 3 }, 60, 11);
        await Assert.That(Close(Pixel(bmp, 10 + 5, 10 + 5), Res("Lapis"))).IsTrue().Because("filled pip");
        await Assert.That(Close(Pixel(bmp, 10 + 4 * 15 + 5, 10 + 5), Colors.Black, 2)).IsTrue().Because("free pip is hollow");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Medallion_has_gold_ring()
    {
        var bmp = Render(new BzMedallion { Diameter = 52 }, 52, 52);
        await Assert.That(Close(Pixel(bmp, 10 + 26, 10 + 1), Res("Ink"), 40)).IsTrue().Because("ring");
        await Assert.That(Close(Pixel(bmp, 10 + 26, 10 + 26), Res("Paper"), 4)).IsTrue().Because("centre");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Portrait_has_an_ink_edge()
    {
        var bmp = Render(new BzPortrait(), 58, 58);
        await Assert.That(Close(Pixel(bmp, 10 + 29, 10), Res("Ink"), 10)).IsTrue().Because("edge");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Stepper_respects_limits()
    {
        var s = new BzStepper { Value = 3, Minimum = 2, Maximum = 4 };
        s.Step(-1); s.Step(-1);
        await Assert.That(s.Value).IsEqualTo(2);
        await Assert.That(s.CanDecrease).IsFalse();
        s.Step(5); s.Step(1);
        await Assert.That(s.Value).IsEqualTo(4);
        await Assert.That(s.CanIncrease).IsFalse();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Kit_page_renders_to_png()
    {
        var window = new Window { Width = 1500, Height = 720, Content = new KitPage() };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "kit-page.png"), PngBitmapEncoderOptions.Default);
    }
}