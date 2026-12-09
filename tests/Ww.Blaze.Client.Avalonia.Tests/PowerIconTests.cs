using System.Globalization;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using TUnit.Core.Executors;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>The power icons of the Try 4 design: every one of the 99 can be found by its name or id and draws, and a sheet per class is rendered for the side by side check with the design boards.</summary>
public class PowerIconTests
{
    private sealed class Sheet(int first, int count) : Control
    {
        protected override Size MeasureOverride(Size available) => new(1600, 1120);

        public override void Render(DrawingContext ctx)
        {
            ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#e8dbbb")), null, new Rect(0, 0, 1600, 1120));
            var entries = PowerIconData.All.Skip(first).Take(count).ToArray();
            for (var i = 0; i < entries.Length; i++)
            {
                int col = i / 11, row = i % 11;
                double x = 56 + col * 520, y = 120 + row * 78 + (row >= 7 ? 40 : 0);
                var e = entries[i];
                PowerIcons.Draw(ctx, new Rect(x, y, 56, 56), e);
                var name = new FormattedText(e.Name, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Georgia", FontStyle.Normal, FontWeight.Bold), 17, new SolidColorBrush(Color.Parse("#2b2118")));
                ctx.DrawText(name, new Point(x + 90, y + 14));
                var sub = new FormattedText(e.Frame.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Georgia"), 13, new SolidColorBrush(Color.Parse("#5a4a38")));
                ctx.DrawText(sub, new Point(x + 90, y + 36));
            }
        }
    }

    /// <summary>Four icons at 3x, to set beside the same four from the design page.</summary>
    private sealed class Zoom : Control
    {
        protected override Size MeasureOverride(Size available) => new(1000, 260);

        public override void Render(DrawingContext ctx)
        {
            ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#e8dbbb")), null, new Rect(0, 0, 1000, 260));
            string[] names = ["Marking Strike", "Pinning Thrust", "Riposte", "Iron Counter"];
            for (var i = 0; i < names.Length; i++)
            {
                double x = 54 + i * 246, y = 54;
                using (ctx.PushTransform(Matrix.CreateScale(3, 3) * Matrix.CreateTranslation(x, y)))
                    PowerIcons.Draw(ctx, new Rect(0, 0, 56, 56), PowerIcons.Find(names[i])!);
            }
        }
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Zoomed_icons_render()
    {
        var window = new Window { Width = 1000, Height = 260, Content = new Zoom() };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "power-icons-zoom.png"), PngBitmapEncoderOptions.Default);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    [Arguments("fighter", 0)]
    [Arguments("rogue", 33)]
    [Arguments("mage", 66)]
    public async Task Class_sheet_renders(string name, int first)
    {
        var window = new Window { Width = 1600, Height = 1120, Content = new Sheet(first, 33) };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, $"power-icons-{name}.png"), PngBitmapEncoderOptions.Default);
    }

    [Test]
    public async Task Every_design_power_is_found_by_name_or_id()
    {
        await Assert.That(PowerIconData.All.Length).IsEqualTo(99);
        foreach (var e in PowerIconData.All)
        {
            await Assert.That(PowerIcons.Find(e.Name)).IsEqualTo(e);
            await Assert.That(PowerIcons.Find("x.y", "duelist." + e.Name.ToLowerInvariant().Replace(' ', '-'))).IsEqualTo(e);
        }
    }

    /// <summary>M7.6: inside each class (33 powers: Fighter, Rogue, Mage) no encounter power reuses another power's glyph. At-wills may share the basic glyph.</summary>
    [Test]
    public async Task Every_encounter_power_has_a_glyph_of_its_own()
    {
        for (var first = 0; first < 99; first += 33)
        {
            var cls = PowerIconData.All.Skip(first).Take(33).ToArray();
            foreach (var e in cls.Where(e => e.Frame == PowerFrame.Encounter))
                await Assert.That(cls.Count(o => o.Glyph == e.Glyph)).IsEqualTo(1).Because(e.Name);
        }
    }

    /// <summary>M7.6: the Movement badge is light lapis, apart from the Status violet, and no badge still uses the old lapis.</summary>
    [Test]
    public async Task Movement_badges_are_light_lapis()
    {
        var colours = PowerIconData.All.SelectMany(e => e.Badges).Select(b => b.Colour).Distinct().ToArray();
        await Assert.That(colours).Contains(PowerBadges.Movement);
        await Assert.That(PowerBadges.Movement).IsEqualTo("#5a86bf");
        await Assert.That(colours).DoesNotContain("#2f4a7a");
    }
}
