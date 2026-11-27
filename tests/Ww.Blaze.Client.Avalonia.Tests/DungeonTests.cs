using Avalonia.Media.Imaging;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Avalonia.Input;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Avalonia.Models;
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class DungeonTests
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
    public void A_corridor_can_be_clicked_anywhere_on_its_tile_not_only_on_its_lines()
    {
        var state = new DungeonMapState
        {
            Rooms = [new("start", 0, 3, RoomKind.Start, RoomVisibility.Visited, true), new("c1", 1, 3, RoomKind.Hall, RoomVisibility.Visited, CanEnter: true), new("r1", 2, 3, RoomKind.Normal, RoomVisibility.Seen)],
            Links = [new("start", "c1"), new("c1", "r1")],
        };
        var map = new BzDungeonMap { State = state, Width = 800, Height = 700 };
        var window = new Window { Width = 800, Height = 700, Content = map };
        window.Show();
        window.UpdateLayout();
        window.CaptureRenderedFrame();                              // hit testing needs a rendered frame
        int hits = 0, misses = 0;
        for (double x = 0; x < 800; x += 5)
            for (double y = 0; y < 700; y += 5)
            {
                if (map.RoomAt(new Point(x, y)) is not { Kind: RoomKind.Hall }) continue;
                if (window.GetInputElementsAt(new Point(x, y)).Any(e => ReferenceEquals(e, map))) hits++; else misses++;
            }
        Assert.True(hits > 50, $"hits {hits}, misses {misses}");
        Assert.Equal(0, misses);                                  // every point of the corridor's tile reaches the map
    }

    [Fact]
    public void Fog_on_shows_only_visited_rooms_and_their_neighbours_as_unseen()
    {
        var m = MockDungeon.Map(fogOn: true);
        Assert.Contains(m.Rooms, r => r.Visibility == RoomVisibility.Seen);
        Assert.DoesNotContain(m.Rooms, r => r.Visibility == RoomVisibility.Revealed);
        // Fog by omission: the boss room and far rooms are not in the list at all.
        Assert.Null(m.Find("X"));
        Assert.Null(m.Find("E1"));
        Assert.Single(m.Rooms, r => r.HasParty);
        Assert.Equal("B6", m.Rooms.Single(r => r.HasParty).Id);
    }

    [Fact]
    public void Fog_off_shows_every_room_and_marks_unvisited_ones_revealed()
    {
        var on = MockDungeon.Map(true);
        var off = MockDungeon.Map(false);
        Assert.True(off.Rooms.Count > on.Rooms.Count);
        Assert.NotNull(off.Find("X"));
        Assert.DoesNotContain(off.Rooms, r => r.Visibility == RoomVisibility.Seen);
        Assert.Contains(off.Rooms, r => r.Visibility == RoomVisibility.Revealed);
    }

    [Fact]
    public void Only_rules_backed_room_kinds_are_used()
    {
        var kinds = MockDungeon.Map(false).Rooms.Select(r => r.Kind).Distinct().ToHashSet();
        Assert.Subset(new HashSet<RoomKind> { RoomKind.Hall, RoomKind.Start, RoomKind.Easy, RoomKind.Normal, RoomKind.Hard, RoomKind.Boss }, kinds);
        Assert.Equal(6, Enum.GetValues<RoomKind>().Length);
        var legend = MockDungeon.Screen().Legend;
        Assert.Equal(5, legend.Count); // start, easy, normal, hard, boss
    }

    [Fact]
    public void Links_only_join_rooms_that_are_shown()
    {
        foreach (var fog in new[] { true, false })
        {
            var m = MockDungeon.Map(fog);
            Assert.All(m.Links, l => { Assert.NotNull(m.Find(l.A)); Assert.NotNull(m.Find(l.B)); });
            // No link from an unseen room to another unseen room.
            Assert.DoesNotContain(m.Links, l => m.Find(l.A)!.Visibility == RoomVisibility.Seen && m.Find(l.B)!.Visibility == RoomVisibility.Seen);
        }
    }

    [AvaloniaFact]
    public void Dungeon_screen_fits_the_host_and_shows_the_boss_door_progress()
    {
        var shell = new AppShell(MockShell.TopBar, MockShell.Rail());
        var screen = new BzDungeonScreen(MockDungeon.Screen());
        shell.ScreenHost.Content = screen;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        Assert.True(screen.Bounds.Width <= 1312.5 && screen.Bounds.Height <= 836.5, screen.Bounds.ToString());
        var pips = screen.GetVisualDescendants().OfType<BzPips>().Single();
        Assert.Equal(6, pips.Total);
        Assert.Equal(4, pips.Filled);
        Assert.Equal(ButtonKind.Secondary, screen.SpendButton.Kind);
        Assert.Equal(ButtonKind.Ghost, screen.LeaveButton.Kind);
        Save(window, "dungeon-screen.png");
    }

    [AvaloniaFact]
    public void Here_panel_uses_the_current_frame()
    {
        var screen = new BzDungeonScreen(MockDungeon.Screen());
        new Window { Width = 1400, Height = 900, Content = screen }.Show();
        var frames = screen.GetVisualDescendants().OfType<BzFrame>().Where(f => f.Level == 2).ToList();
        Assert.Single(frames, f => f.State == FrameState.Current);
    }

    [AvaloniaFact]
    public void Map_with_fog_off_renders_to_png()
    {
        var panel = new BzDungeonMapPanel(MockDungeon.Panel(false));
        var window = new Window { Width = 800, Height = 796, Content = panel };
        window.Show();
        Save(window, "dungeon-map-fog-off.png");
    }

    [AvaloniaFact]
    public void Map_with_fog_on_renders_to_png()
    {
        var panel = new BzDungeonMapPanel(MockDungeon.Panel(true));
        var window = new Window { Width = 800, Height = 796, Content = panel };
        window.Show();
        Save(window, "dungeon-map-fog-on.png");
    }
}
