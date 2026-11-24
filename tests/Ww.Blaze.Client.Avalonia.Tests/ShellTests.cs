using Avalonia.Media.Imaging;
using Avalonia.Controls.Presenters;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class ShellTests
{
    private static void Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    [AvaloniaFact]
    public void Rail_shows_four_heroes_with_statuses_and_wounds()
    {
        var window = new MainWindow { Width = 1600, Height = 900 };
        window.Show();
        var tiles = window.GetVisualDescendants().OfType<BzHeroTile>().ToList();
        Assert.Equal(4, tiles.Count);
        Assert.Equal(["Brann", "Isolde", "Kess", "Orm"], tiles.Select(t => t.Model.Name));
        var chips = window.GetVisualDescendants().OfType<BzStatusChip>().Count(c => c.IsVisible);
        Assert.Equal(3, chips); // Weakened, Slowed, Marked
        var pips = tiles.SelectMany(t => t.GetVisualDescendants().OfType<BzPips>()).Select(p => p.Filled).ToList();
        Assert.Equal([1, 0, 2, 0], pips);
        Assert.All(tiles, t => Assert.Equal(BzHeroTile.TileWidth, t.Bounds.Width));
        Save(window, "shell-1600x900.png");
    }

    [AvaloniaFact]
    public void Active_hero_gets_the_current_frame()
    {
        var window = new Window { Width = 1600, Height = 900, Content = new AppShell(MockShell.TopBar, MockShell.Rail(activeIndex: 0)) };
        window.Show();
        var frames = window.GetVisualDescendants().OfType<BzFrame>().Where(f => f.Level == 2).ToList();
        Assert.Equal(FrameState.Current, frames[0].State);
        Assert.All(frames.Skip(1), f => Assert.Equal(FrameState.Normal, f.State));
        Save(window, "shell-active.png");
    }

    [AvaloniaTheory]
    [InlineData(1280, 720)]
    [InlineData(2560, 1440)]
    [InlineData(1920, 1200)]
    public void Layout_is_the_same_at_every_window_size(int w, int h)
    {
        var window = new MainWindow { Width = w, Height = h };
        window.Show();
        var scale = Math.Min(w / 1600.0, h / 900.0);
        var rail = window.GetVisualDescendants().OfType<BzPartyRail>().Single();
        var grid = (Panel)window.Shell.ScreenHost.GetVisualParent()!;
        Assert.Equal(1600, grid.Bounds.Width);
        Assert.Equal(900, grid.Bounds.Height);
        Assert.Equal(288, rail.Bounds.Width);
        // Screen position of the rail's right edge follows the uniform scale and letterbox offset.
        var right = rail.TranslatePoint(new Point(rail.Bounds.Width, 0), window)!.Value;
        var offsetX = (w - 1600 * scale) / 2;
        Assert.Equal(offsetX + 288 * scale, right.X, 1);
        Save(window, $"shell-{w}x{h}.png");
    }

    [AvaloniaFact]
    public void Top_bar_has_no_journal_button()
    {
        var window = new MainWindow { Width = 1600, Height = 900 };
        window.Show();
        var texts = window.GetVisualDescendants().OfType<ContentPresenter>().Select(c => c.Content as string).Where(t => t is not null).ToList();
        Assert.Contains("Menu", texts);
        Assert.DoesNotContain("Journal", texts);
    }
}
