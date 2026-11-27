using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Live;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Server;
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>M5.1: the main menu against the real server: it opens first, Continue opens the world, New game asks and then replaces it, and a takeover shows.</summary>
public class LiveMenuTests
{
    private sealed class Running : IAsyncDisposable
    {
        public required WebApplication App { get; init; }
        public required Uri Http { get; init; }
        public async ValueTask DisposeAsync() { await App.StopAsync(); await App.DisposeAsync(); }
    }

    private static async Task<Running> Start(bool development = true)
    {
        var app = ServerHost.Build(new ServerOptions { Development = development, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"], null);
        await app.StartAsync();
        return new Running { App = app, Http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First()) };
    }

    private sealed class Game(Window window, LiveGameView view, GameClient client, DungeonPresenter dungeon) : IAsyncDisposable
    {
        public Window Window => window;
        public LiveGameView View => view;
        public GameClient Client => client;
        public async ValueTask DisposeAsync() { window.Close(); await client.DisposeAsync(); }

        public async Task SettleAsync()
        {
            for (int i = 0; i < 3; i++)
            {
                await view.Menu.WhenIdleAsync();
                await dungeon.WhenIdleAsync();
                await view.World.WhenIdleAsync();
                Dispatcher.UIThread.RunJobs();
            }
        }
    }

    private static async Task<Game> Open(Running s, string? token = null, bool campaign = false)
    {
        var client = new GameClient(s.Http, new MemoryTokenStore(token));
        var combat = new CombatPresenter(client, 1);
        var dungeon = new DungeonPresenter(client, 1);
        var shell = new AppShell(dungeon.BuildTopBar(), dungeon.BuildRail());
        var view = new LiveGameView(client, shell, combat, dungeon);
        shell.ScreenHost.Content = view;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        if (campaign) await view.StartAsync(10, "default", campaign: true, loot: 700, wounds: [1, 0, 0, 0], essence: 40);
        else await view.StartMenuAsync();
        var game = new Game(window, view, client, dungeon);
        await game.SettleAsync();
        return game;
    }

    private static void Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    [AvaloniaFact]
    public async Task A_player_without_a_world_sees_New_game_as_the_one_primary_and_no_Continue()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        Assert.True(g.View.MenuOpen);
        var m = g.View.MenuView.Screen!;
        Assert.Null(m.Continue);
        Assert.Equal(ButtonKind.Primary, m.NewGame.Kind);
        Assert.False(m.Options.IsEnabled);                          // not designed yet (M5.8)
        Assert.True(g.View.Menu.BuildModel() is { HasWorld: false, Connection: "Connected" });
        Save(g.Window, "live-menu-new.png");
    }

    [AvaloniaFact]
    public async Task Continue_opens_the_world_where_the_server_has_it_and_the_Menu_button_comes_back()
    {
        await using var server = await Start();
        string token;
        await using (var first = await Open(server, campaign: true)) token = first.Client.Token!;
        await using var g = await Open(server, token);

        Assert.True(g.View.MenuOpen);
        var m = g.View.MenuView.Screen!;
        Assert.NotNull(m.Continue);
        Assert.Equal(ButtonKind.Primary, m.Continue!.Kind);
        Assert.Equal(ButtonKind.Secondary, m.NewGame.Kind);
        var model = g.View.Menu.BuildModel();
        Assert.Equal("Mossgrave Barrows, level 5 of 5", model.Title);
        Assert.Equal("1", model.Wounds);
        Assert.Equal("700", model.Loot);
        Assert.Equal("40", model.Essence);
        Save(g.Window, "live-menu.png");

        g.View.Menu.ContinueClicked();
        await g.SettleAsync();
        Assert.False(g.View.MenuOpen);
        Assert.Equal(ClientScreen.World, g.View.Current);

        await g.View.ShowMenuAsync();                               // the top bar's Menu button
        await g.SettleAsync();
        Assert.True(g.View.MenuOpen);
        Assert.Equal("Main menu", g.View.Menu.BuildTopBar().Breadcrumb);
    }

    [AvaloniaFact]
    public async Task New_game_asks_first_and_replaces_the_world_only_when_confirmed()
    {
        await using var server = await Start();
        await using var g = await Open(server, campaign: true);
        await g.View.ShowMenuAsync();
        await g.SettleAsync();

        g.View.Menu.NewGameClicked();
        await g.SettleAsync();
        Assert.True(g.View.Menu.ConfirmingNew);
        var dialog = g.View.MenuView.Screen!;
        Assert.NotNull(dialog.ReplaceWorld);
        Save(g.Window, "live-menu-confirm.png");

        g.View.Menu.NewGameCancelled();                             // keep it
        await g.SettleAsync();
        Assert.True(g.View.Menu.Summary!.HasWorld);
        Assert.NotNull(g.View.MenuView.Screen!.Continue);

        g.View.Menu.NewGameClicked();
        g.View.Menu.NewGameConfirmed();
        await g.SettleAsync();
        Assert.False(g.View.Menu.ConfirmingNew);
        Assert.False(g.View.Menu.Summary!.HasWorld);
        Assert.True(g.View.CreateOpen);                             // a new world starts with its first hero (M5.2)
        Assert.Equal(ClientScreen.None, g.Client.Screen);
        Assert.Null(g.Client.World);
    }

    [AvaloniaFact]
    public async Task A_device_that_was_taken_over_says_so_and_Continue_takes_the_world_back()
    {
        await using var server = await Start();
        await using var one = await Open(server, campaign: true);
        await using var two = await Open(server, one.Client.Token);   // the same world on another device: the first socket is closed
        await one.SettleAsync();

        Assert.False(one.Client.Connected);
        var model = one.View.Menu.BuildModel();
        Assert.Equal("Open on another device", model.Connection);
        Assert.False(model.Good);
        Assert.True(one.View.MenuOpen);                             // the closed device goes to its menu

        one.View.Menu.ContinueClicked();
        await one.SettleAsync();
        Assert.True(one.Client.Connected);
        Assert.False(one.View.MenuOpen);
        Assert.Equal(ClientScreen.World, one.View.Current);
        await two.SettleAsync();
        Assert.False(two.Client.Connected);                          // and now the other one is closed
    }
}
