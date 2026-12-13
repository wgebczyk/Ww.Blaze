using TUnit.Core.Executors;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Input;
using Avalonia.Input.Raw;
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
        window.CaptureRenderedFrame()!.Save(Path.Combine(dir, "grid-page.png"), PngBitmapEncoderOptions.Default);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Move_grid_square_fades_in_and_out_over_half_a_second_on_hover()
    {
        var state = MockCombatGrid.Create(GridMode.Move);
        (int Col, int Row)? reach = null;
        for (var r = 0; r < state.Rows && reach is null; r++)
            for (var c = 0; c < state.Columns && reach is null; c++)
                if (state.Overlays[c, r].HasFlag(CellOverlay.Reach) && state.Units.All(u => u.Col != c || u.Row != r))
                    reach = (c, r);

        await Assert.That(reach).IsNotNull();
        var (rc, rr) = reach!.Value;

        var grid = new BzCombatGrid { State = state, TileSize = 32, Tilt = 0 };
        var window = new Window { Width = 18 * 32, Height = 18 * 32, Content = grid };
        window.Show();

        var center = grid.SquareRect(rc, rr).Center;
        var before = Pixel(window.CaptureRenderedFrame()!, (int)center.X, (int)center.Y);

        window.MouseMove(center);
        await Assert.That(grid.HoverFade(rc, rr)).IsEqualTo(0.0);

        grid.AdvanceHoverFade(0.25);
        await Assert.That(grid.HoverFade(rc, rr)).IsEqualTo(0.5).Within(0.01);

        grid.AdvanceHoverFade(0.25);
        await Assert.That(grid.HoverFade(rc, rr)).IsEqualTo(1.0).Within(0.01);

        var hovered = Pixel(window.CaptureRenderedFrame()!, (int)center.X, (int)center.Y);
        await Assert.That(hovered).IsNotEqualTo(before);

        // Moving to a wall square fades the previous move square out over 0.5s without highlighting the wall.
        window.MouseMove(grid.SquareRect(0, 0).Center);
        await Assert.That(grid.HoverFade(0, 0)).IsEqualTo(0.0);

        grid.AdvanceHoverFade(0.25);
        await Assert.That(grid.HoverFade(rc, rr)).IsEqualTo(0.5).Within(0.01);

        grid.AdvanceHoverFade(0.25);
        await Assert.That(grid.HoverFade(rc, rr)).IsEqualTo(0.0).Within(0.01);

        var after = Pixel(window.CaptureRenderedFrame()!, (int)center.X, (int)center.Y);
        await Assert.That(after).IsEqualTo(before);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Plain_floor_square_also_fades_in_and_out_on_hover()
    {
        var state = MockCombatGrid.Create(GridMode.Plain);
        var grid = new BzCombatGrid { State = state, TileSize = 32, Tilt = 0 };
        var window = new Window { Width = 18 * 32, Height = 18 * 32, Content = grid };
        window.Show();

        var center = grid.SquareRect(8, 8).Center;
        var before = Pixel(window.CaptureRenderedFrame()!, (int)center.X, (int)center.Y);

        window.MouseMove(center);
        grid.AdvanceHoverFade(0.5);
        await Assert.That(grid.HoverFade(8, 8)).IsEqualTo(1.0).Within(0.01);

        var hovered = Pixel(window.CaptureRenderedFrame()!, (int)center.X, (int)center.Y);
        await Assert.That(hovered).IsNotEqualTo(before);

        window.MouseMove(grid.SquareRect(0, 0).Center);
        grid.AdvanceHoverFade(0.5);
        await Assert.That(grid.HoverFade(8, 8)).IsEqualTo(0.0).Within(0.01);
        await Assert.That(Pixel(window.CaptureRenderedFrame()!, (int)center.X, (int)center.Y)).IsEqualTo(before);
    }
}
public class CombatGridTiltTests
{
    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Tilt_starts_at_the_option_and_the_option_defaults_to_30()
    {
        var defaultTilt = ViewSettings.DefaultTilt;      // a local: the analyzer refuses an assertion on a constant
        await Assert.That(defaultTilt).IsEqualTo(30);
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

public class CombatScreenWindowTests
{
    private static BzCombatScreen Open(double w, double h, out Window window)
    {
        var shell = new AppShell(MockCombatScreen.TopBar, MockCombatScreen.Rail());
        shell.SetImmersive(true);
        var screen = new BzCombatScreen(MockCombatScreen.Screen(), null, MockCombatScreen.Rail());
        shell.ScreenHost.Content = screen;
        window = new Window { Width = w, Height = h, Content = shell };
        window.Show();
        return screen;
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_screen_fills_the_window_at_its_real_size_and_the_bars_keep_their_size()
    {
        var saved = ViewSettings.UiScale;
        try
        {
            ViewSettings.UiScale = 1;
            var big = Open(2400, 1300, out _);
            await Assert.That(big.Bounds.Width).IsEqualTo(2400).Within(1);
            await Assert.That(big.Bounds.Height).IsEqualTo(1300).Within(1);
            await Assert.That(big.UiScale).IsEqualTo(1);
            await Assert.That(big.TurnBar.Bounds.Height).IsEqualTo(172).Within(1);   // fixed size, not scaled with the window
            var small = Open(1280, 720, out _);
            await Assert.That(small.UiScale < 1 && small.UiScale >= 0.5).IsTrue().Because("a small window shrinks the bars so they cannot cover the map");
        }
        finally { ViewSettings.UiScale = saved; }
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    [Arguments(1.0)]
    [Arguments(1.5)]
    [Arguments(2.0)]
    public async Task The_ui_scale_grows_the_bars_as_far_as_the_window_allows(double scale)
    {
        var saved = ViewSettings.UiScale;
        try
        {
            ViewSettings.UiScale = scale;
            var s = Open(3200, 1800, out _);
            await Assert.That(s.UiScale).IsEqualTo(scale);
            var small = Open(1600, 900, out _);
            await Assert.That(small.UiScale <= 1600 / BzCombatScreen.DesignWidth + 0.001).IsTrue();
        }
        finally { ViewSettings.UiScale = saved; }
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Ctrl_drag_pans_the_map_and_C_puts_it_back()
    {
        var s = Open(1600, 900, out var window);
        var grid = s.GridControl;
        double x0 = Canvas.GetLeft(grid), y0 = Canvas.GetTop(grid);
        var from = new Point(700, 300);
        window.MouseDown(from, MouseButton.Left, RawInputModifiers.Control);
        window.MouseMove(new Point(760, 340), RawInputModifiers.Control | RawInputModifiers.LeftMouseButton);
        window.MouseUp(new Point(760, 340), MouseButton.Left, RawInputModifiers.Control);
        await Assert.That(Canvas.GetLeft(grid)).IsEqualTo(x0 + 60).Within(1);
        await Assert.That(Canvas.GetTop(grid)).IsEqualTo(y0 + 40).Within(1);
        s.Recenter();
        await Assert.That(Canvas.GetLeft(grid)).IsEqualTo(x0).Within(1);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_options_dialog_has_a_ui_scale_slider_from_1_to_2_in_halves()
    {
        var m = new BzMainMenu(new MainMenuModel(false, "", "", "", "", "", "Connected", true, "", ShowOptions: true), null);
        var saved = ViewSettings.UiScale;
        try
        {
            await Assert.That(m.UiScaleSlider!.Minimum).IsEqualTo(1);
            await Assert.That(m.UiScaleSlider.Maximum).IsEqualTo(2);
            m.UiScaleSlider.Value = 1.5;
            await Assert.That(ViewSettings.UiScale).IsEqualTo(1.5);
        }
        finally { ViewSettings.UiScale = saved; }
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Monster_token_renders_with_attack_icons_without_error()
    {
        var state = new CombatGridState(8, 8);
        state.Units.Add(new GridUnit(2, 2, UnitSide.Hero, "A", "lapis", 1.0, true, "Hero"));
        state.Units.Add(new GridUnit(5, 5, UnitSide.Monster, "", "", 0.75, false, "Goblin",
            new TokenAttackIcons(Support: true, Magic: true, Melee: true, Ranged: true)));

        var grid = new BzCombatGrid { State = state, Width = 500, Height = 500 };
        var window = new Window { Width = 520, Height = 520, Content = grid };
        window.Show();
        try
        {
            grid.Measure(new Size(500, 500));
            grid.Arrange(new Rect(0, 0, 500, 500));
            using var rtb = new global::Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(500, 500));
            rtb.Render(grid);
            await Assert.That(grid.State!.Units.Count).IsEqualTo(2);
        }
        finally { window.Close(); }
    }
}
