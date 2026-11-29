using TUnit.Core.Executors;
using System.IO;
using Avalonia.Media.Imaging;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Avalonia.Input;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Avalonia.Models;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class DungeonTests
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
    public async Task A_corridor_can_be_clicked_anywhere_on_its_tile_not_only_on_its_lines()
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
        await Assert.That(hits > 50).IsTrue().Because($"hits {hits}, misses {misses}");
        await Assert.That(misses).IsEqualTo(0);                                  // every point of the corridor's tile reaches the map
    }

    [Test]
    public async Task Fog_on_shows_only_visited_rooms_and_their_neighbours_as_unseen()
    {
        var m = MockDungeon.Map(fogOn: true);
        await Assert.That(m.Rooms.Any(r => r.Visibility == RoomVisibility.Seen)).IsTrue();
        await Assert.That(m.Rooms.Any(r => r.Visibility == RoomVisibility.Revealed)).IsFalse();
        // Fog by omission: the boss room and far rooms are not in the list at all.
        await Assert.That(m.Find("X")).IsNull();
        await Assert.That(m.Find("E1")).IsNull();
        await Assert.That(m.Rooms.Where(r => r.HasParty)).HasSingleItem();
        await Assert.That(m.Rooms.Single(r => r.HasParty).Id).IsEqualTo("B6");
    }

    [Test]
    public async Task Fog_off_shows_every_room_and_marks_unvisited_ones_revealed()
    {
        var on = MockDungeon.Map(true);
        var off = MockDungeon.Map(false);
        await Assert.That(off.Rooms.Count > on.Rooms.Count).IsTrue();
        await Assert.That(off.Find("X")).IsNotNull();
        await Assert.That(off.Rooms.Any(r => r.Visibility == RoomVisibility.Seen)).IsFalse();
        await Assert.That(off.Rooms.Any(r => r.Visibility == RoomVisibility.Revealed)).IsTrue();
    }

    [Test]
    public async Task Only_rules_backed_room_kinds_are_used()
    {
        var kinds = MockDungeon.Map(false).Rooms.Select(r => r.Kind).Distinct().ToHashSet();
        await Assert.That(kinds).IsSubsetOf(new HashSet<RoomKind> { RoomKind.Hall, RoomKind.Start, RoomKind.Easy, RoomKind.Normal, RoomKind.Hard, RoomKind.Boss });
        await Assert.That(Enum.GetValues<RoomKind>().Length).IsEqualTo(6);
        var legend = MockDungeon.Screen().Legend;
        await Assert.That(legend.Count).IsEqualTo(5); // start, easy, normal, hard, boss
    }

    [Test]
    public async Task Links_only_join_rooms_that_are_shown()
    {
        foreach (var fog in new[] { true, false })
        {
            var m = MockDungeon.Map(fog);
            foreach (var l in m.Links) { await Assert.That(m.Find(l.A)).IsNotNull(); await Assert.That(m.Find(l.B)).IsNotNull(); }
            // No link from an unseen room to another unseen room.
            await Assert.That(m.Links.Any(l => m.Find(l.A)!.Visibility == RoomVisibility.Seen && m.Find(l.B)!.Visibility == RoomVisibility.Seen)).IsFalse();
        }
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Dungeon_screen_fits_the_host_and_shows_the_boss_door_progress()
    {
        var shell = new AppShell(MockShell.TopBar, MockShell.Rail());
        shell.SetImmersive(true);
        var screen = new BzDungeonScreen(MockDungeon.Screen(), null, MockCombatScreen.Rail(), shell.RequestMenu);
        shell.ScreenHost.Content = screen;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        await Assert.That(screen.Bounds.Width <= 1600.5 && screen.Bounds.Height <= 900.5).IsTrue();
        var pips = screen.GetVisualDescendants().OfType<BzPips>().Single(p => p.Total == 6);
        await Assert.That(pips.Total).IsEqualTo(6);
        await Assert.That(pips.Filled).IsEqualTo(4);
        await Assert.That(screen.SpendButton.Kind).IsEqualTo(ButtonKind.Secondary);
        await Assert.That(screen.LeaveButton.Kind).IsEqualTo(ButtonKind.Ghost);
        await Save(window, "dungeon-screen.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Level_map_starts_centred_on_the_party_and_pans_and_zooms()
    {
        var screen = new BzDungeonScreen(MockDungeon.Screen(), null, MockCombatScreen.Rail());
        new Window { Width = 1600, Height = 900, Content = screen }.Show();
        var party = screen.View.PartyRoom!;
        await Assert.That(screen.View.Focus).IsEqualTo(LevelView.CentreOf(party));
        screen.ZoomBy(1.15);
        await Assert.That(screen.View.Zoom > 1).IsTrue();
        screen.View.Focus = new global::Avalonia.Point(0, 0);
        screen.Recenter();
        await Assert.That(screen.View.Focus).IsEqualTo(LevelView.CentreOf(party));
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Map_with_fog_off_renders_to_png()
    {
        var panel = new BzDungeonMapPanel(MockDungeon.Panel(false));
        var window = new Window { Width = 800, Height = 796, Content = panel };
        window.Show();
        await Save(window, "dungeon-map-fog-off.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Map_with_fog_on_renders_to_png()
    {
        var panel = new BzDungeonMapPanel(MockDungeon.Panel(true));
        var window = new Window { Width = 800, Height = 796, Content = panel };
        window.Show();
        await Save(window, "dungeon-map-fog-on.png");
    }
}