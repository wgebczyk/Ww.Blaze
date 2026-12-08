using TUnit.Core.Executors;
using System.IO;
using Avalonia.Media.Imaging;
using Avalonia.Controls.Presenters;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class ShellTests
{
    private static async Task Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Rail_shows_four_heroes_with_statuses_and_wounds()
    {
        var window = new MainWindow { Width = 1600, Height = 900 };
        window.Shell.SetImmersive(false);   // the rail itself, not the combat screen's party panel
        window.Show();
        var tiles = window.GetVisualDescendants().OfType<BzHeroTile>().ToList();
        await Assert.That(tiles.Count).IsEqualTo(4);
        await Assert.That(tiles.Select(t => t.Model.Name)).IsEquivalentTo(["Brann", "Isolde", "Kess", "Orm"], CollectionOrdering.Matching);
        var chips = window.GetVisualDescendants().OfType<BzPartyRail>().Single().GetVisualDescendants().OfType<BzStatusChip>().Count(c => c.IsVisible);
        await Assert.That(chips).IsEqualTo(3); // Weakened, Slowed, Marked
        var pips = tiles.SelectMany(t => t.GetVisualDescendants().OfType<BzWoundPip>()).Select(p => p.Filled).ToList();
        await Assert.That(pips).IsEquivalentTo([1, 0, 2, 0], CollectionOrdering.Matching);
        foreach (var t in tiles) await Assert.That(t.Bounds.Width).IsEqualTo(BzHeroTile.TileWidth);
        await Save(window, "shell-1600x900.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Active_hero_gets_the_current_frame()
    {
        var window = new Window { Width = 1600, Height = 900, Content = new AppShell(MockShell.TopBar, MockShell.Rail(activeIndex: 0)) };
        window.Show();
        var frames = window.GetVisualDescendants().OfType<BzFrame>().Where(f => f.Level == 2).ToList();
        await Assert.That(frames[0].State).IsEqualTo(FrameState.Current);
        foreach (var f in frames.Skip(1)) await Assert.That(f.State).IsEqualTo(FrameState.Normal);
        await Save(window, "shell-active.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    [Arguments(1280, 720)]
    [Arguments(2560, 1440)]
    [Arguments(1920, 1200)]
    public async Task Layout_is_the_same_at_every_window_size(int w, int h)
    {
        var window = new MainWindow { Width = w, Height = h };
        window.Shell.SetImmersive(false);   // the combat screen takes the whole 1600 x 900; this test is about the shell with its top bar and rail
        window.Show();
        // The top bar and the rail keep their real size; only the screen area beside them is scaled, uniformly and centred.
        var rail = window.GetVisualDescendants().OfType<BzPartyRail>().Single();
        var host = window.Shell.ScreenHost;
        await Assert.That(host.Bounds.Width).IsEqualTo(AppShell.HostWidth);
        await Assert.That(host.Bounds.Height).IsEqualTo(AppShell.HostHeight);
        await Assert.That(rail.Bounds.Width).IsEqualTo(BzPartyRail.RailWidth);
        double areaW = w - BzPartyRail.RailWidth, areaH = h - BzTopBar.BarHeight;
        var scale = Math.Min(areaW / AppShell.HostWidth, areaH / AppShell.HostHeight);
        var topLeft = host.TranslatePoint(new Point(0, 0), window)!.Value;
        var bottomRight = host.TranslatePoint(new Point(host.Bounds.Width, host.Bounds.Height), window)!.Value;
        await Assert.That(topLeft.X).IsEqualTo(BzPartyRail.RailWidth + (areaW - AppShell.HostWidth * scale) / 2).Within(1);   // layout snaps to whole pixels
        await Assert.That(topLeft.Y).IsEqualTo(BzTopBar.BarHeight + (areaH - AppShell.HostHeight * scale) / 2).Within(1);   // layout snaps to whole pixels
        await Assert.That(bottomRight.X - topLeft.X).IsEqualTo(AppShell.HostWidth * scale).Within(1);   // layout snaps to whole pixels
        await Assert.That(bottomRight.Y - topLeft.Y).IsEqualTo(AppShell.HostHeight * scale).Within(1);   // layout snaps to whole pixels
        await Save(window, $"shell-{w}x{h}.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Top_bar_has_no_journal_button()
    {
        var window = new MainWindow { Width = 1600, Height = 900 };
        window.Show();
        var texts = window.GetVisualDescendants().OfType<ContentPresenter>().Select(c => c.Content as string).Concat(window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text)).Where(t => t is not null).ToList();   // the Menu button holds an icon and a text
        await Assert.That(texts).Contains("Menu");
        await Assert.That(texts).DoesNotContain("Journal");
    }
}