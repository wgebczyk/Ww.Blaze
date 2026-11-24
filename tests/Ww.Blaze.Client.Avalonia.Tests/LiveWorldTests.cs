using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Controls;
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

/// <summary>M4.2: the live world map against the real server: the campaign opens on it, Enter starts the next level, and a level's result leads back to it.</summary>
public class LiveWorldTests
{
    private sealed class Running : IAsyncDisposable
    {
        public required WebApplication App { get; init; }
        public required Uri Http { get; init; }
        public async ValueTask DisposeAsync() { await App.StopAsync(); await App.DisposeAsync(); }
    }

    private static async Task<Running> Start()
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"], null);
        await app.StartAsync();
        return new Running { App = app, Http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First()) };
    }

    private sealed class Game(Window window, LiveGameView view, DungeonPresenter dungeon, GameClient client, AppShell shell) : IAsyncDisposable
    {
        public Window Window => window;
        public LiveGameView View => view;
        public DungeonPresenter Dungeon => dungeon;
        public AppShell Shell => shell;
        public async ValueTask DisposeAsync() { window.Close(); await client.DisposeAsync(); }

        public async Task SettleAsync()
        {
            for (int i = 0; i < 2; i++)
            {
                await dungeon.WhenIdleAsync();
                await view.World.WhenIdleAsync();
                Dispatcher.UIThread.RunJobs();
            }
        }
    }

    private static async Task<Game> Open(Running s, int level = 6)
    {
        var client = new GameClient(s.Http, new MemoryTokenStore(null));
        var combat = new CombatPresenter(client, 1);
        var dungeon = new DungeonPresenter(client, 1);
        var shell = new AppShell(dungeon.BuildTopBar(), dungeon.BuildRail());
        var view = new LiveGameView(client, shell, combat, dungeon);
        shell.ScreenHost.Content = view;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        await view.StartAsync(level, "default", campaign: true);
        var game = new Game(window, view, dungeon, client, shell);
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
    public async Task The_campaign_opens_on_the_world_map_with_the_next_level_ready()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        Assert.Equal(ClientScreen.World, g.View.Current);
        var screen = g.View.WorldView.Screen;
        Assert.NotNull(screen);
        Assert.Contains(g.View.WorldView.GetVisualDescendants(), v => v is BzWorldMap);
        Assert.Equal("Enter level 6", screen!.Enter.Content);
        Assert.True(screen.Enter.IsEnabled);
        Assert.False(screen.Town.IsEnabled);                       // the town comes with M4.3

        var m = g.View.World.BuildScreen();
        Assert.Equal(6, m.Nodes.Count);                            // the town and five dungeons
        Assert.Equal(WorldNodeState.Current, m.Nodes[1].State);
        Assert.All(m.Nodes.Skip(2), n => Assert.Equal(WorldNodeState.Locked, n.State));
        Assert.Equal("Dungeon 1 of 5 · levels 6 to 10", m.Panel.Eyebrow);
        Assert.Equal(5, m.Panel.Levels);
        Assert.Equal(0, m.Panel.Cleared);
        Assert.Null(m.Panel.Warning);                              // no Wounds yet

        var bar = g.View.World.BuildTopBar();
        Assert.Equal("World", bar.Breadcrumb);
        Assert.Equal("Essence", bar.EssenceLabel);
        Save(g.Window, "live-world.png");
    }

    [AvaloniaFact]
    public async Task Enter_starts_the_next_level_and_its_result_leads_back_to_the_world_map()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        g.View.World.EnterLevelClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Dungeon, g.View.Current);
        Assert.Equal(6, g.Dungeon.Snapshot!.Level);

        g.Dungeon.LeaveClicked();                                  // asks first
        await g.SettleAsync();
        g.Dungeon.LeaveClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Result, g.View.Current);

        var result = g.Dungeon.BuildResult();
        Assert.Equal("Back to the world map", result.PrimaryButton);
        Assert.Null(result.SecondaryButton);

        g.Dungeon.PrimaryClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.World, g.View.Current);
        Assert.Equal(5, g.View.World.Snapshot!.HighestCleared);    // left, not cleared
        Assert.Equal("Enter level 6", g.View.WorldView.Screen!.Enter.Content);
    }
}
