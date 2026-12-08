using TUnit.Core.Executors;
using System.IO;
using Avalonia.Headless;
using Avalonia.Controls;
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
using System.Threading.Tasks;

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

    private static async Task Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_player_without_a_world_sees_New_game_as_the_one_primary_and_no_Continue()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        await Assert.That(g.View.MenuOpen).IsTrue();
        var m = g.View.MenuView.Screen!;
        await Assert.That(m.Continue).IsNull();
        await Assert.That(m.NewGame.Kind).IsEqualTo(ButtonKind.Primary);
        await Assert.That(m.Options.IsEnabled).IsTrue();                           // opens the map tilt slider (the full Options screen is M5.8)
        await Assert.That(g.View.Menu.BuildModel() is { HasWorld: false, Connection: "Connected" }).IsTrue();
        await Save(g.Window, "live-menu-new.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Continue_opens_the_world_where_the_server_has_it_and_the_Menu_button_comes_back()
    {
        await using var server = await Start();
        string token;
        await using (var first = await Open(server, campaign: true)) token = first.Client.Token!;
        await using var g = await Open(server, token);

        await Assert.That(g.View.MenuOpen).IsTrue();
        var m = g.View.MenuView.Screen!;
        await Assert.That(m.Continue).IsNotNull();
        await Assert.That(m.Continue!.Kind).IsEqualTo(ButtonKind.Primary);
        await Assert.That(m.NewGame.Kind).IsEqualTo(ButtonKind.Secondary);
        var model = g.View.Menu.BuildModel();
        await Assert.That(model.Title).IsEqualTo("Mossgrave Barrows, floor 5 of 5");
        await Assert.That(model.Wounds).IsEqualTo("1");
        await Assert.That(model.Loot).IsEqualTo("700");
        await Assert.That(model.Essence).IsEqualTo("40");
        await Save(g.Window, "live-menu.png");

        g.View.Menu.ContinueClicked();
        await g.SettleAsync();
        await Assert.That(g.View.MenuOpen).IsFalse();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.World);

        await g.View.ShowMenuAsync();                               // the top bar's Menu button
        await g.SettleAsync();
        await Assert.That(g.View.MenuOpen).IsTrue();
        await Assert.That(g.View.Menu.BuildTopBar().Breadcrumb).IsEqualTo("Main menu");
        await Assert.That(global::Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(g.Window).OfType<BzTopBar>().Single().MenuButton.IsVisible).IsFalse();         // no Menu link on the menu itself (UI review S7)
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task New_game_asks_first_and_replaces_the_world_only_when_confirmed()
    {
        await using var server = await Start();
        await using var g = await Open(server, campaign: true);
        await g.View.ShowMenuAsync();
        await g.SettleAsync();

        g.View.Menu.NewGameClicked();
        await g.SettleAsync();
        await Assert.That(g.View.Menu.ConfirmingNew).IsTrue();
        var dialog = g.View.MenuView.Screen!;
        await Assert.That(dialog.ReplaceWorld).IsNotNull();
        await Save(g.Window, "live-menu-confirm.png");

        g.View.Menu.NewGameCancelled();                             // keep it
        await g.SettleAsync();
        await Assert.That(g.View.Menu.Summary!.HasWorld).IsTrue();
        await Assert.That(g.View.MenuView.Screen!.Continue).IsNotNull();

        g.View.Menu.NewGameClicked();
        g.View.Menu.NewGameConfirmed();
        await g.SettleAsync();
        await Assert.That(g.View.Menu.ConfirmingNew).IsFalse();
        await Assert.That(g.View.Menu.Summary!.HasWorld).IsFalse();
        await Assert.That(g.View.CreateOpen).IsTrue();                             // a new world starts with its first hero (M5.2)
        await Assert.That(g.Client.Screen).IsEqualTo(ClientScreen.None);
        await Assert.That(g.Client.World).IsNull();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_device_that_was_taken_over_says_so_and_Continue_takes_the_world_back()
    {
        await using var server = await Start();
        await using var one = await Open(server, campaign: true);
        await using var two = await Open(server, one.Client.Token);   // the same world on another device: the first socket is closed
        await one.SettleAsync();

        await Assert.That(one.Client.Connected).IsFalse();
        var model = one.View.Menu.BuildModel();
        await Assert.That(model.Connection).IsEqualTo("Open on another device");
        await Assert.That(model.Good).IsFalse();
        await Assert.That(one.View.MenuOpen).IsTrue();                             // the closed device goes to its menu

        one.View.Menu.ContinueClicked();
        await one.SettleAsync();
        await Assert.That(one.Client.Connected).IsTrue();
        await Assert.That(one.View.MenuOpen).IsFalse();
        await Assert.That(one.View.Current).IsEqualTo(ClientScreen.World);
        await two.SettleAsync();
        await Assert.That(two.Client.Connected).IsFalse();                          // and now the other one is closed
    }
}