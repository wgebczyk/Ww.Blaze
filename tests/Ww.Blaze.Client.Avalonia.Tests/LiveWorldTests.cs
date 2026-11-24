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
                await view.Town.WhenIdleAsync();
                await view.Sheet.WhenIdleAsync();
                Dispatcher.UIThread.RunJobs();
            }
        }
    }

    private static async Task<Game> Open(Running s, int level = 6, double loot = 0, int[]? wounds = null, double essence = 0, string[]? runes = null)
    {
        var client = new GameClient(s.Http, new MemoryTokenStore(null));
        var combat = new CombatPresenter(client, 1);
        var dungeon = new DungeonPresenter(client, 1);
        var shell = new AppShell(dungeon.BuildTopBar(), dungeon.BuildRail());
        var view = new LiveGameView(client, shell, combat, dungeon);
        shell.ScreenHost.Content = view;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        await view.StartAsync(level, "default", campaign: true, loot: loot, wounds: wounds, essence: essence, runes: runes);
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
        Assert.True(screen.Town.IsEnabled);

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

    [AvaloniaFact]
    public async Task The_party_goes_to_town_pays_the_fee_and_cures_in_the_temple()
    {
        await using var server = await Start();
        await using var g = await Open(server, loot: 1000, wounds: [1, 0, 2, 0]);
        Assert.True(g.View.WorldView.Screen!.Town.IsEnabled);
        Assert.Contains("Wounds", g.View.World.BuildScreen().Panel.Warning);

        g.View.World.TownClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.Town, g.View.Current);
        var hub = g.View.TownView.Hub;
        Assert.NotNull(hub);
        Assert.Equal(1, hub!.Nav.Tiles.Count(t => t.Opacity == 1));       // only the temple is built
        Assert.Equal("Town", g.View.Town.BuildTopBar().Breadcrumb);
        Assert.True(g.View.Town.Snapshot!.FeePaid > 0);
        Assert.Equal(1000 - g.View.Town.Snapshot!.FeePaid, g.View.Town.Snapshot.Loot);

        g.View.Town.TempleClicked();
        await g.SettleAsync();
        var temple = g.View.TownView.Temple;
        Assert.NotNull(temple);
        Assert.Equal(2, temple!.CureButtons.Count);                      // two hurt heroes
        Assert.All(temple.CureButtons, b => Assert.True(b.IsEnabled));
        Assert.True(temple.CureAll.IsEnabled);
        var m = g.View.Town.BuildTemple();
        Assert.Equal(4, m.Heroes.Count);
        Assert.Equal(3, m.Heroes.Sum(h => h.Wounds));
        Save(g.Window, "live-temple.png");

        g.View.Town.CureClicked(0);
        await g.SettleAsync();
        Assert.Equal(2, g.View.Town.Snapshot!.PartyWounds);
        Assert.Single(g.View.TownView.Temple!.CureButtons);

        g.View.Town.CureAllClicked();                                    // asks first
        await g.SettleAsync();
        Assert.NotNull(g.View.Town.BuildTemple().Dialog);
        Assert.NotNull(g.View.TownView.Temple!.DialogConfirm);
        Save(g.Window, "live-temple-dialog.png");
        g.View.Town.CureAllDismissed();
        await g.SettleAsync();
        Assert.Equal(2, g.View.Town.Snapshot!.PartyWounds);

        g.View.Town.CureAllClicked();
        g.View.Town.CureAllConfirmed();
        await g.SettleAsync();
        Assert.Equal(0, g.View.Town.Snapshot!.PartyWounds);
        Assert.False(g.View.TownView.Temple!.CureAll.IsEnabled);

        g.View.Town.LeaveTownClicked();
        await g.SettleAsync();
        Assert.Equal(ClientScreen.World, g.View.Current);
        Assert.Null(g.View.World.BuildScreen().Panel.Warning);           // no Wounds any more
    }

    [AvaloniaFact]
    public async Task A_party_that_cannot_pay_sees_Cure_disabled_with_the_reason()
    {
        await using var server = await Start();
        await using var g = await Open(server, loot: 0, wounds: [3, 3, 3, 3]);
        g.View.World.TownClicked();
        await g.SettleAsync();
        g.View.Town.TempleClicked();
        await g.SettleAsync();

        var m = g.View.Town.BuildTemple();
        Assert.False(m.CanCureAll);
        Assert.Contains("curing everyone costs", m.CureAllWhyNot);
        Assert.All(m.Heroes, h => { Assert.False(h.CanCure); Assert.NotNull(h.WhyNot); });
        Assert.All(g.View.TownView.Temple!.CureButtons, b => Assert.False(b.IsEnabled));
        Assert.False(g.View.TownView.Temple.CureAll.IsEnabled);
    }
}
