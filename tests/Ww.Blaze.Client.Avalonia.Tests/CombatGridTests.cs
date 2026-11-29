using TUnit.Core.Executors;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Gallery;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Avalonia.Models;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class CombatGridTests
{
    private static Color Pixel(WriteableBitmap bmp, int x, int y)
    {
        using var fb = bmp.Lock();
        var px = new byte[4];
        System.Runtime.InteropServices.Marshal.Copy(fb.Address + y * fb.RowBytes + x * 4, px, 0, 4);
        return Color.FromArgb(px[3], px[0], px[1], px[2]);
    }

    private static bool Close(Color a, Color b, int tol = 8) =>
        Math.Abs(a.R - b.R) <= tol && Math.Abs(a.G - b.G) <= tol && Math.Abs(a.B - b.B) <= tol;

    private static WriteableBitmap Render(GridMode mode, string name, double tile = 32)
    {
        var window = new Window { Width = 18 * tile, Height = 18 * tile, Content = new BzCombatGrid { State = MockCombatGrid.Create(mode), TileSize = tile }, Background = Brushes.Black };
        window.Show();
        var frame = window.CaptureRenderedFrame()!;
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
        return frame;
    }

    [Test]
    public async Task Room_is_16_by_16_inside_an_18_by_18_ring()
    {
        await Assert.That(MockCombatGrid.Room.Length).IsEqualTo(16);
        foreach (var row in MockCombatGrid.Room) await Assert.That(row.Length).IsEqualTo(16);
        var s = MockCombatGrid.Create(GridMode.Plain);
        await Assert.That(s.Columns).IsEqualTo(18);
        await Assert.That(s.Rows).IsEqualTo(18);
        await Assert.That(Enumerable.Range(0, 18).SelectMany(c => Enumerable.Range(0, 18).Select(r => (c, r))).Count(p => s.IsPlayable(p.c, p.r))).IsEqualTo(16 * 16);
    }

    [Test]
    public async Task Doors_sit_in_the_ring_only_and_four_wide()
    {
        var s = MockCombatGrid.Create(GridMode.Plain);
        var doors = Enumerable.Range(0, 18).SelectMany(c => Enumerable.Range(0, 18).Select(r => (c, r))).Where(p => s.Terrain[p.c, p.r] == Terrain.Door).ToList();
        await Assert.That(doors.Count).IsEqualTo(12);
        foreach (var d in doors) await Assert.That(s.IsPlayable(d.c, d.r)).IsFalse();
        await Assert.That(doors.Count(d => d.c == 0)).IsEqualTo(4);
        await Assert.That(s.EntryDoors.Count).IsEqualTo(4);
        foreach (var d in s.EntryDoors) await Assert.That(d.Col).IsEqualTo(0);
    }

    [Test]
    public async Task Nobody_stands_in_a_door_wall_or_pillar()
    {
        var s = MockCombatGrid.Create(GridMode.Plain);
        foreach (var u in s.Units)
        {
            await Assert.That(s.IsPlayable(u.Col, u.Row)).IsTrue();
            await Assert.That(s.Blocks(u.Col, u.Row)).IsFalse();
        }
    }

    [Test]
    public async Task Attack_area_has_lit_and_hidden_squares_and_hidden_ones_have_no_line_of_sight()
    {
        var s = MockCombatGrid.Create(GridMode.Attack);
        var cells = Enumerable.Range(0, 18).SelectMany(c => Enumerable.Range(0, 18).Select(r => (c, r))).ToList();
        await Assert.That(cells.Any(p => s.Overlays[p.c, p.r].HasFlag(CellOverlay.Area))).IsTrue();
        await Assert.That(cells.Any(p => s.Overlays[p.c, p.r].HasFlag(CellOverlay.NoLos))).IsTrue();
        foreach (var (c, r) in cells.Where(p => s.Overlays[p.c, p.r].HasFlag(CellOverlay.NoLos)))
            await Assert.That(MockCombatGrid.LineOfSight(s, 12, 6, c, r)).IsFalse();
        await Assert.That(s.Attack).IsNotNull();
    }

    [Test]
    public async Task Move_reach_costs_two_over_rubble_and_the_path_numbers_the_steps()
    {
        var s = MockCombatGrid.Create(GridMode.Move);
        await Assert.That(s.Path).IsNotNull();
        var steps = s.Path!.Steps;
        for (var i = 1; i < steps.Count; i++)
            await Assert.That(s.StepNumbers[steps[i].Col, steps[i].Row] > s.StepNumbers[steps[i - 1].Col, steps[i - 1].Row]).IsTrue();
        await Assert.That(s.StepNumbers[steps[^1].Col, steps[^1].Row] <= 6).IsTrue();
        // Every reachable rubble square is marked x2.
        for (var r = 0; r < 18; r++)
            for (var c = 0; c < 18; c++)
                if (s.Overlays[c, r].HasFlag(CellOverlay.Reach) && s.Terrain[c, r] == Terrain.Rubble)
                    await Assert.That(s.Labels[c, r]).IsEqualTo("x2");
    }

    [Test]
    public async Task Auras_overlap_without_hiding_each_other()
    {
        var s = MockCombatGrid.Create(GridMode.Aura);
        var both = Enumerable.Range(0, 18).SelectMany(c => Enumerable.Range(0, 18).Select(r => (c, r)))
            .Count(p => s.Overlays[p.c, p.r].HasFlag(CellOverlay.AllyAura) && s.Overlays[p.c, p.r].HasFlag(CellOverlay.EnemyAura));
        await Assert.That(both > 0).IsTrue();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Tile_size_sets_the_size_of_the_control()
    {
        var grid = new BzCombatGrid { State = MockCombatGrid.Create(GridMode.Plain), TileSize = 32 };
        grid.Measure(Size.Infinity);
        await Assert.That(grid.DesiredSize.Width).IsEqualTo(576);
        grid.TileSize = 48;
        grid.Measure(Size.Infinity);
        await Assert.That(grid.DesiredSize.Width).IsEqualTo(864);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Plain_grid_draws_ring_door_and_floor()
    {
        var bmp = Render(GridMode.Plain, "grid-plain.png");
        await Assert.That(Close(Pixel(bmp, 10 * 32 + 10, 9 * 32 + 10), Color.Parse("#ece0c0"), 20)).IsTrue().Because("vellum floor");
        await Assert.That(Close(Pixel(bmp, 3, 3), Color.Parse("#ece0c0"), 6)).IsFalse().Because("the wall ring is hatched, not floor");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    [Arguments(GridMode.Attack)]
    [Arguments(GridMode.Move)]
    [Arguments(GridMode.Aura)]
    public void Modes_render_to_png(GridMode mode) => Render(mode, $"grid-{mode.ToString().ToLowerInvariant()}.png");

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Grid_page_renders_to_png()
    {
        var window = new Window { Width = 1920, Height = 660, Content = new CombatGridPage() };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "grid-page.png"), PngBitmapEncoderOptions.Default);
    }
}
public class CombatGridTiltTests
{
    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Tilt_starts_at_the_option_and_the_option_defaults_to_30()
    {
        await Assert.That(ViewSettings.DefaultTilt).IsEqualTo(30);
        var grid = new BzCombatGrid { State = MockCombatGrid.Create(GridMode.Plain), TileSize = 32 };
        await Assert.That(grid.Tilt).IsEqualTo(ViewSettings.Tilt);
        grid.Tilt = 99;
        await Assert.That(grid.Tilt).IsEqualTo(40);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    [Arguments(0.0)]
    [Arguments(30.0)]
    [Arguments(40.0)]
    public async Task The_pointer_finds_the_square_whose_floor_it_is_over_at_any_tilt(double tilt)
    {
        var grid = new BzCombatGrid { State = MockCombatGrid.Create(GridMode.Plain), TileSize = 32, Tilt = tilt };
        foreach (var (c, r) in new[] { (1, 1), (8, 9), (16, 16) })
            await Assert.That(grid.SquareAt(grid.SquareRect(c, r).Center)).IsEqualTo((c, r));
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public void Tilted_grid_renders_to_png()
    {
        foreach (var mode in new[] { GridMode.Attack, GridMode.Move })
        {
            var window = new Window { Width = 18 * 32 + 40, Height = 18 * 32 + 40, Content = new BzCombatGrid { State = MockCombatGrid.Create(mode), TileSize = 32, Tilt = 30, Margin = new Thickness(20) }, Background = Brushes.Black };
            window.Show();
            var dir = Path.Combine(AppContext.BaseDirectory, "renders");
            Directory.CreateDirectory(dir);
            window.CaptureRenderedFrame()!.Save(Path.Combine(dir, $"grid-tilt-{mode.ToString().ToLowerInvariant()}.png"), PngBitmapEncoderOptions.Default);
        }
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_options_dialog_slider_runs_from_0_to_40_and_sets_the_tilt()
    {
        var m = new BzMainMenu(new MainMenuModel(false, "", "", "", "", "", "Connected", true, "", ShowOptions: true), null);
        var saved = ViewSettings.Tilt;
        try
        {
            await Assert.That(m.TiltSlider!.Minimum).IsEqualTo(0);
            await Assert.That(m.TiltSlider.Maximum).IsEqualTo(40);
            m.TiltSlider.Value = 15;
            await Assert.That(ViewSettings.Tilt).IsEqualTo(15);
        }
        finally { ViewSettings.Tilt = saved; }
    }
}
