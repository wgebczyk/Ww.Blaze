using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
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

/// <summary>M4.5: the hero sheet overlay against the real server: it opens in every mode, shows the rules' numbers, and in the town it moves runes.</summary>
public class LiveHeroSheetTests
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

    private sealed class Game(Window window, LiveGameView view, GameClient client, AppShell shell) : IAsyncDisposable
    {
        public Window Window => window;
        public LiveGameView View => view;
        public AppShell Shell => shell;
        public async ValueTask DisposeAsync() { window.Close(); await client.DisposeAsync(); }

        public async Task SettleAsync()
        {
            for (int i = 0; i < 3; i++)
            {
                await view.World.WhenIdleAsync();
                await view.Town.WhenIdleAsync();
                await view.Sheet.WhenIdleAsync();
                Dispatcher.UIThread.RunJobs();
            }
        }
    }

    private static async Task<Game> Open(Running s, string[] runes)
    {
        var client = new GameClient(s.Http, new MemoryTokenStore(null));
        var combat = new CombatPresenter(client, 1);
        var dungeon = new DungeonPresenter(client, 1);
        var shell = new AppShell(dungeon.BuildTopBar(), dungeon.BuildRail());
        var view = new LiveGameView(client, shell, combat, dungeon);
        shell.ScreenHost.Content = view;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        await view.StartAsync(10, "default", campaign: true, loot: 1000, essence: 100, runes: runes);
        var game = new Game(window, view, client, shell);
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
    public async Task H_opens_the_sheet_on_the_world_map_read_only_and_Esc_closes_it()
    {
        await using var server = await Start();
        await using var g = await Open(server, ["guard:1", "slowed:1"]);
        Assert.False(g.Shell.OverlayShown);

        Assert.True(g.View.HandleKey(Key.H));
        await g.SettleAsync();
        Assert.True(g.Shell.OverlayShown);
        var sheet = g.View.SheetView.Sheet;
        Assert.NotNull(sheet);
        Assert.Equal(4, g.Shell.Rail.Tiles.Count);                              // the rail picks the hero
        Assert.True(g.Shell.Rail.Tiles[0].Model.IsActive);
        Assert.Equal("Close sheet", g.Shell.TopBarControl.MenuButton.Content);
        Assert.Contains("Hero sheet", g.Shell.TopBarControl.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).First(t => t?.Contains("Hero sheet") == true));
        var dto = g.View.Sheet.Sheet!;
        Assert.Equal(10, dto.Level);
        Assert.False(dto.CanChangeRunes);
        Assert.All(sheet!.Buttons, b => Assert.False(b.IsEnabled));             // runes are changed in town only
        var model = g.View.Sheet.Build();
        Assert.Equal(3, model.Items.Count(i => i.SocketId?.StartsWith("armor:") == true));
        Assert.Equal(2, model.Stash.Count);
        Assert.Contains(model.Numbers, n => n.Label.StartsWith("Armor class"));
        Assert.Equal(dto.ArmorClass.Total.ToString(), model.Numbers.Single(n => n.Label.StartsWith("Armor class")).Value);
        Save(g.Window, "live-hero-sheet.png");

        Assert.True(g.View.HandleKey(Key.Escape));
        await g.SettleAsync();
        Assert.False(g.Shell.OverlayShown);
    }

    [AvaloniaFact]
    public async Task In_the_town_the_player_picks_a_socket_puts_a_rune_in_moves_it_and_breaks_it()
    {
        await using var server = await Start();
        await using var g = await Open(server, ["guard:1", "slowed:1", "ongoing:2", "dazed:1"]);
        g.View.World.TownClicked();
        await g.SettleAsync();
        g.View.Town.HeroSheetsClicked();
        await g.SettleAsync();
        var p = g.View.Sheet;
        Assert.True(p.Sheet!.CanChangeRunes);
        double ac = p.Sheet.ArmorClass.Total;

        // pick the body armor: Guard fits, Slowed does not
        p.TargetClicked("armor:body");
        await g.SettleAsync();
        var model = p.Build();
        Assert.True(model.Stash.Single(r => r.Rune.Name.StartsWith("Guard")).Fits);
        var slowed = model.Stash.Single(r => r.Rune.Name.StartsWith("Slowed"));
        Assert.False(slowed.Fits);
        Assert.Equal("Armor takes only defense runes.", slowed.WhyNot);
        Assert.Contains(g.View.SheetView.Sheet!.Buttons, b => b.IsEnabled && "Socket".Equals(b.Content));

        p.SocketClicked(model.Stash.Single(r => r.Rune.Name.StartsWith("Guard")).Rune.Serial);
        await g.SettleAsync();
        Assert.Equal(ac + 1, p.Sheet!.ArmorClass.Total);
        Assert.Null(p.Notice);

        // a power with sockets: Ongoing goes in, Dazed is refused because Slowed holds Status
        string power = p.Sheet.Powers.First(x => x.Sockets >= 2).Id;
        p.TargetClicked("power:" + power);
        await g.SettleAsync();
        p.SocketClicked(p.Sheet!.Stash.Single(r => r.Rune.Def == "slowed").Rune.Serial);
        await g.SettleAsync();
        var after = p.Build();
        Assert.Equal("Dazed already fills Status".Replace("Dazed", "Slowed"), after.Stash.Single(r => r.Rune.Name.StartsWith("Dazed")).WhyNot);
        Assert.Equal(1, after.Powers.Single(x => x.Id == power).Filled);
        Assert.Equal(2, after.Detail!.Sockets.Count == 0 ? 0 : after.Detail.Sockets.Count(sk => true));   // as many socket rows as the power has
        Save(g.Window, "live-hero-sheet-town.png");

        // move it to the weapon, then break it
        int serial = p.Sheet.Powers.Single(x => x.Id == power).Runes.Single().Serial;
        p.MoveClicked(serial);
        Assert.Equal("Pick the socket to move the rune to.", p.Build().MoveHint);
        p.TargetClicked("weapon");
        await g.SettleAsync();
        Assert.Null(p.Notice);
        Assert.Equal(serial, p.Sheet!.Weapon!.Rune!.Serial);

        p.BreakClicked(serial);
        await g.SettleAsync();
        Assert.Null(p.Sheet!.Weapon!.Rune);
        Assert.Equal(102, p.Sheet.Essence);                                       // Slowed tier I: 4 / 2

        // another hero
        p.HeroPicked(2);
        await g.SettleAsync();
        Assert.Equal(2, p.Sheet!.Hero);
        p.CloseClicked();
        Assert.False(g.Shell.OverlayShown);
    }

    [AvaloniaFact]
    public async Task A_refusal_is_shown_as_a_notice_and_changes_nothing()
    {
        await using var server = await Start();
        await using var g = await Open(server, ["guard:1"]);
        g.View.World.TownClicked();
        await g.SettleAsync();
        g.View.Town.HeroSheetsClicked();
        await g.SettleAsync();
        var p = g.View.Sheet;
        p.TargetClicked("weapon");
        await g.SettleAsync();
        p.SocketClicked(p.Sheet!.Stash.Single().Rune.Serial);                      // Guard on the weapon: the server says no
        await g.SettleAsync();
        Assert.Equal("Defense runes fit only armor.", p.Notice);
        Assert.Single(p.Sheet!.Stash);
    }
}
