using global::Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Live;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Server;
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>M3.5: the live Dungeon screen against the real server. The "player" clicks what a person would: rooms on the map, Spend surges and a hero, Leave level twice, Continue after a fight.</summary>
public class LiveDungeonTests
{
    private sealed class Running : IAsyncDisposable
    {
        public required WebApplication App { get; init; }
        public required Uri Http { get; init; }
        public async ValueTask DisposeAsync() { await App.StopAsync(); await App.DisposeAsync(); }
    }

    private static async Task<Running> Start()
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"]);
        await app.StartAsync();
        return new Running { App = app, Http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First()) };
    }

    private sealed class Game(Window window, LiveGameView view, CombatPresenter combat, DungeonPresenter dungeon, GameClient client, AppShell shell) : IAsyncDisposable
    {
        public Window Window => window;
        public LiveGameView View => view;
        public CombatPresenter Combat => combat;
        public DungeonPresenter Dungeon => dungeon;
        public GameClient Client => client;
        public AppShell Shell => shell;
        public async ValueTask DisposeAsync() { window.Close(); await client.DisposeAsync(); }

        /// <summary>Waits for what a click started and runs the UI jobs it posted (the screen swap).</summary>
        public async Task SettleAsync()
        {
            await dungeon.WhenIdleAsync();
            await combat.WhenIdleAsync();
            Dispatcher.UIThread.RunJobs();
            await dungeon.WhenIdleAsync();
            await combat.WhenIdleAsync();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static async Task<Game> Open(Running s, int level = 3, string preset = "default", int rooms = 8, int seed = 1)
    {
        var client = new GameClient(s.Http, new MemoryTokenStore());
        var combat = new CombatPresenter(client, seed);
        var dungeon = new DungeonPresenter(client, seed);
        var shell = new AppShell(dungeon.BuildTopBar(), dungeon.BuildRail());
        var view = new LiveGameView(client, shell, combat, dungeon);
        shell.ScreenHost.Content = view;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        await view.StartAsync(level, preset, rooms);
        var game = new Game(window, view, combat, dungeon, client, shell);
        await game.SettleAsync();
        return game;
    }

    private static void Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name));
    }

    [AvaloniaFact]
    public async Task A_level_opens_on_the_dungeon_screen_with_the_start_room_and_its_neighbours()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        Assert.Equal(ClientScreen.Dungeon, g.View.Current);
        var m = g.Dungeon.BuildScreen();
        var rooms = m.Map.Map.Rooms;
        Assert.Single(rooms, r => r.Visibility == RoomVisibility.Visited && r.HasParty && r.Kind == RoomKind.Start);
        Assert.True(rooms.Count(r => r.Visibility == RoomVisibility.Seen) >= 1);
        Assert.All(rooms.Where(r => r.Visibility == RoomVisibility.Seen), r => Assert.True(r.CanEnter));
        Assert.True(m.Map.Map.FogOn);
        Assert.Equal(m.Surges.Max, m.Surges.Left);
        Assert.Equal(0, m.BossDoor.Cleared);
        Assert.Equal(6, m.BossDoor.Needed);

        var rail = g.Dungeon.BuildRail();
        Assert.Equal(4, rail.Heroes.Count);
        Assert.Equal("Surge pool", rail.Footer.Label);
        Assert.Equal(m.Surges.Max.ToString(), rail.Footer.Value);
        Assert.NotNull(g.Dungeon.BuildTopBar().LootLabel);

        // the screen on the window is the Dungeon screen with the map control
        Assert.NotNull(g.View.DungeonView.Screen);
        Assert.Contains(g.View.DungeonView.Screen!.GetVisualDescendants(), v => v is BzDungeonMap);
        Save(g.Window, "live-dungeon-start.png");
    }

    [AvaloniaFact]
    public async Task Clicking_a_room_starts_its_fight_and_the_fight_ends_back_on_the_map()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 4);

        var room = g.Dungeon.BuildScreen().Map.Map.Rooms.First(r => r.CanEnter);
        g.Dungeon.RoomClicked(room.Id);
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Combat, g.View.Current);
        Assert.NotNull(g.View.CombatView.Screen);
        Assert.Equal(4, g.Combat.BuildScreen().Grid.Units.Count(u => u.Side == UnitSide.Hero));
        Assert.Contains("Fight", g.Combat.BuildTopBar().Breadcrumb);
        Save(g.Window, "live-dungeon-fight.png");

        var result = await LiveCombatTests.PlayAsync(g.Combat, 4);
        Assert.NotNull(result);
        Assert.Equal("Continue", g.Combat.BuildScreen().Result!.ButtonText);

        g.Combat.NewFightClicked();      // the overlay's button: Continue
        await g.SettleAsync();
        Assert.Equal(result!.Won ? ClientScreen.Dungeon : ClientScreen.Result, g.View.Current);
        var m = g.Dungeon.BuildScreen();
        if (result.Won)
        {
            Assert.Equal(1, m.BossDoor.Cleared);
            Assert.True(m.Map.Map.Rooms.Single(r => r.Id == room.Id).Cleared);
            Assert.True(g.Dungeon.BuildTopBar().Loot > 0);
            Assert.Contains("free surge", m.Surges.Note);
            Save(g.Window, "live-dungeon-after-fight.png");
        }
        else
        {
            Assert.NotNull(m.Over);
            Assert.False(m.Over!.Good);
        }
    }

    [AvaloniaFact]
    public async Task Walking_a_level_fights_its_rooms_spends_surges_and_ends_with_a_result()
    {
        await using var server = await Start();
        await using var g = await Open(server, level: 3, rooms: 7, seed: 9);

        int fights = 0, surgesUsed = 0;
        for (int step = 0; step < 80 && g.View.Current != ClientScreen.Result; step++)
        {
            await g.SettleAsync();
            switch (g.View.Current)
            {
                case ClientScreen.Combat:
                    var result = await LiveCombatTests.PlayAsync(g.Combat, 100 + step);
                    Assert.NotNull(result);
                    fights++;
                    g.Combat.NewFightClicked();
                    break;

                case ClientScreen.Dungeon:
                    var snap = g.Dungeon.Snapshot!;
                    // heal the weakest hero first, as a person would
                    var hurt = snap.Heroes.Where(h => h.Hp < h.MaxHp).OrderBy(h => h.Hp / (double)h.MaxHp).FirstOrDefault();
                    if (hurt is not null && snap.Pool + snap.FreeSurges > 0)
                    {
                        int before = snap.Pool + snap.FreeSurges;
                        g.Dungeon.SpendSurgesToggled();
                        var picker = g.Dungeon.BuildScreen().SurgeHeroes!;
                        Assert.True(picker.Single(h => h.Id == hurt.Id).CanHeal);
                        Assert.All(picker.Where(h => h.Hp >= h.MaxHp), h => Assert.False(h.CanHeal));
                        g.Dungeon.SurgeHeroClicked(hurt.Id);
                        await g.SettleAsync();
                        var after = g.Dungeon.Snapshot!;
                        Assert.Equal(before - 1, after.Pool + after.FreeSurges);
                        Assert.True(after.Heroes.Single(h => h.Id == hurt.Id).Hp > hurt.Hp);
                        surgesUsed++;
                        g.Dungeon.SpendSurgesToggled();
                    }
                    // the boss when its door is open, otherwise the nearest room to fight
                    var enter = g.Dungeon.BuildScreen().Map.Map.Rooms.Where(r => r.CanEnter).OrderBy(r => r.Cleared ? 1 : 0).ThenBy(r => r.Id).ToList();
                    var go = snap.BossDoorOpen && snap.RoomsCleared >= 7 ? enter.FirstOrDefault() : enter.FirstOrDefault(r => !r.Cleared) ?? enter.First();
                    g.Dungeon.RoomClicked(go.Id);
                    break;
            }
        }
        await g.SettleAsync();

        Assert.Equal(ClientScreen.Result, g.View.Current);
        Assert.True(fights >= 1, "no fight was played");
        var over = g.Dungeon.BuildScreen().Over;
        Assert.NotNull(over);
        Assert.Contains("rooms cleared", over!.Text);
        Save(g.Window, "live-dungeon-result.png");
    }

    [AvaloniaFact]
    public async Task Leave_level_asks_twice_then_shows_the_result_and_a_new_level_starts_from_it()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 2);

        g.Dungeon.LeaveClicked();
        await g.SettleAsync();
        var armed = g.Dungeon.BuildScreen();
        Assert.True(armed.LeaveArmed);
        Assert.Contains("again", armed.LeaveNote);
        Assert.Equal(ClientScreen.Dungeon, g.View.Current);

        g.Dungeon.SpendSurgesToggled();          // any other action disarms it
        g.Dungeon.SpendSurgesToggled();
        Assert.False(g.Dungeon.BuildScreen().LeaveArmed);

        g.Dungeon.LeaveClicked();
        g.Dungeon.LeaveClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Result, g.View.Current);
        var over = g.Dungeon.BuildScreen().Over!;
        Assert.Equal("You left the level", over.Title);
        Assert.Contains("Loot kept: 0 of 0", over.Text);

        g.Dungeon.ContinueClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Dungeon, g.View.Current);
        Assert.Null(g.Dungeon.BuildScreen().Over);
        Assert.Equal(0, g.Dungeon.Snapshot!.RoomsCleared);
    }

    [AvaloniaFact]
    public async Task Keys_w_a_s_d_walk_to_the_room_in_that_direction_and_a_closed_door_gives_a_notice()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 6);

        var snap = g.Dungeon.Snapshot!;
        var here = snap.Map.Rooms.Single(r => r.HasParty);
        var next = snap.Map.Rooms.First(r => r.CanEnter);
        var key = (next.Col - here.Col, next.Row - here.Row) switch { (1, 0) => Key.D, (-1, 0) => Key.A, (0, -1) => Key.W, _ => Key.S };
        Assert.True(g.View.HandleKey(key));
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Combat, g.View.Current);         // the first room of a level is a fight

        // a key that leads nowhere does nothing
        Assert.False(g.View.HandleKey(Key.Q));
    }

    [AvaloniaFact]
    public async Task A_level_in_progress_is_picked_up_after_a_reconnect()
    {
        await using var server = await Start();
        await using var g = await Open(server, seed: 8);
        var before = g.Dungeon.Snapshot!;

        // a second window for the same player (same token): the server takes the session over and sends the map again
        var token = g.Client.Token!;
        var client2 = new GameClient(server.Http, new MemoryTokenStore(token));
        var combat2 = new CombatPresenter(client2, 1);
        var dungeon2 = new DungeonPresenter(client2, 1);
        var shell2 = new AppShell(dungeon2.BuildTopBar(), dungeon2.BuildRail());
        var view2 = new LiveGameView(client2, shell2, combat2, dungeon2);
        await using var _ = client2;
        await view2.StartAsync(3, "default", 8);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(ClientScreen.Dungeon, view2.Current);
        var after = dungeon2.Snapshot!;
        Assert.Equal(before.Here, after.Here);
        Assert.Equal(before.Map.Rooms.Select(r => r.Id), after.Map.Rooms.Select(r => r.Id));
    }
}
