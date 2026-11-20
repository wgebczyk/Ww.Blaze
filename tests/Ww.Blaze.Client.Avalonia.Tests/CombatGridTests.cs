using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Gallery;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Avalonia.Models;
using Xunit;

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
        frame.Save(Path.Combine(dir, name));
        return frame;
    }

    [Fact]
    public void Room_is_16_by_16_inside_an_18_by_18_ring()
    {
        Assert.Equal(16, MockCombatGrid.Room.Length);
        Assert.All(MockCombatGrid.Room, row => Assert.Equal(16, row.Length));
        var s = MockCombatGrid.Create(GridMode.Plain);
        Assert.Equal(18, s.Columns);
        Assert.Equal(18, s.Rows);
        Assert.Equal(16 * 16, Enumerable.Range(0, 18).SelectMany(c => Enumerable.Range(0, 18).Select(r => (c, r))).Count(p => s.IsPlayable(p.c, p.r)));
    }

    [Fact]
    public void Doors_sit_in_the_ring_only_and_four_wide()
    {
        var s = MockCombatGrid.Create(GridMode.Plain);
        var doors = Enumerable.Range(0, 18).SelectMany(c => Enumerable.Range(0, 18).Select(r => (c, r))).Where(p => s.Terrain[p.c, p.r] == Terrain.Door).ToList();
        Assert.Equal(12, doors.Count);
        Assert.All(doors, d => Assert.False(s.IsPlayable(d.c, d.r)));
        Assert.Equal(4, doors.Count(d => d.c == 0));
        Assert.Equal(4, s.EntryDoors.Count);
        Assert.All(s.EntryDoors, d => Assert.Equal(0, d.Col));
    }

    [Fact]
    public void Nobody_stands_in_a_door_wall_or_pillar()
    {
        var s = MockCombatGrid.Create(GridMode.Plain);
        foreach (var u in s.Units)
        {
            Assert.True(s.IsPlayable(u.Col, u.Row), u.Name);
            Assert.False(s.Blocks(u.Col, u.Row), u.Name);
        }
    }

    [Fact]
    public void Attack_area_has_lit_and_hidden_squares_and_hidden_ones_have_no_line_of_sight()
    {
        var s = MockCombatGrid.Create(GridMode.Attack);
        var cells = Enumerable.Range(0, 18).SelectMany(c => Enumerable.Range(0, 18).Select(r => (c, r))).ToList();
        Assert.Contains(cells, p => s.Overlays[p.c, p.r].HasFlag(CellOverlay.Area));
        Assert.Contains(cells, p => s.Overlays[p.c, p.r].HasFlag(CellOverlay.NoLos));
        foreach (var (c, r) in cells.Where(p => s.Overlays[p.c, p.r].HasFlag(CellOverlay.NoLos)))
            Assert.False(MockCombatGrid.LineOfSight(s, 12, 6, c, r));
        Assert.NotNull(s.Attack);
    }

    [Fact]
    public void Move_reach_costs_two_over_rubble_and_the_path_numbers_the_steps()
    {
        var s = MockCombatGrid.Create(GridMode.Move);
        Assert.NotNull(s.Path);
        var steps = s.Path!.Steps;
        for (var i = 1; i < steps.Count; i++)
            Assert.True(s.StepNumbers[steps[i].Col, steps[i].Row] > s.StepNumbers[steps[i - 1].Col, steps[i - 1].Row]);
        Assert.True(s.StepNumbers[steps[^1].Col, steps[^1].Row] <= 6);
        // Every reachable rubble square is marked x2.
        for (var r = 0; r < 18; r++)
            for (var c = 0; c < 18; c++)
                if (s.Overlays[c, r].HasFlag(CellOverlay.Reach) && s.Terrain[c, r] == Terrain.Rubble)
                    Assert.Equal("x2", s.Labels[c, r]);
    }

    [Fact]
    public void Auras_overlap_without_hiding_each_other()
    {
        var s = MockCombatGrid.Create(GridMode.Aura);
        var both = Enumerable.Range(0, 18).SelectMany(c => Enumerable.Range(0, 18).Select(r => (c, r)))
            .Count(p => s.Overlays[p.c, p.r].HasFlag(CellOverlay.AllyAura) && s.Overlays[p.c, p.r].HasFlag(CellOverlay.EnemyAura));
        Assert.True(both > 0);
    }

    [AvaloniaFact]
    public void Tile_size_sets_the_size_of_the_control()
    {
        var grid = new BzCombatGrid { State = MockCombatGrid.Create(GridMode.Plain), TileSize = 32 };
        grid.Measure(Size.Infinity);
        Assert.Equal(576, grid.DesiredSize.Width);
        grid.TileSize = 48;
        grid.Measure(Size.Infinity);
        Assert.Equal(864, grid.DesiredSize.Width);
    }

    [AvaloniaFact]
    public void Plain_grid_draws_ring_door_and_floor()
    {
        var bmp = Render(GridMode.Plain, "grid-plain.png");
        Assert.True(Close(Pixel(bmp, 16, 120), Color.Parse("#e0604f"), 30) || Close(Pixel(bmp, 1, 120), Color.Parse("#e0604f")), "red ring on the left wall");
        Assert.True(Close(Pixel(bmp, 4, 6 * 32 + 16), Color.Parse("#2d2018")), "entry door");
        Assert.True(Close(Pixel(bmp, 9 * 32 + 10, 9 * 32 + 10), Color.Parse("#1a1510"), 6), "floor");
    }

    [AvaloniaTheory]
    [InlineData(GridMode.Attack)]
    [InlineData(GridMode.Move)]
    [InlineData(GridMode.Aura)]
    public void Modes_render_to_png(GridMode mode) => Render(mode, $"grid-{mode.ToString().ToLowerInvariant()}.png");

    [AvaloniaFact]
    public void Grid_page_renders_to_png()
    {
        var window = new Window { Width = 1920, Height = 660, Content = new CombatGridPage() };
        window.Show();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, "grid-page.png"));
    }
}
