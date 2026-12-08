using TUnit.Core.Executors;
using System.IO;
using Avalonia.Controls;
using Avalonia.Headless;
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
using System.Threading.Tasks;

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
        public GameClient Client => client;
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

    private static async Task Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task H_opens_the_sheet_on_the_world_map_read_only_and_Esc_closes_it()
    {
        await using var server = await Start();
        await using var g = await Open(server, ["guard:1", "slowed:1"]);
        await Assert.That(g.Shell.OverlayShown).IsFalse();

        await Assert.That(g.View.HandleKey(Key.H)).IsTrue();
        await g.SettleAsync();
        await Assert.That(g.Shell.OverlayShown).IsTrue();
        var sheet = g.View.SheetView.Sheet;
        await Assert.That(sheet).IsNotNull();
        await Assert.That(g.Shell.Rail.Tiles.Count).IsEqualTo(4);                              // the rail picks the hero
        await Assert.That(g.Shell.Rail.Tiles[0].Model.IsActive).IsTrue();
        await Assert.That(g.Shell.TopBarControl.MenuButton.Content).IsEqualTo("Menu");             // Menu never turns into Close (UI review S3)
        await Assert.That(sheet!.CloseButton.Content).IsEqualTo("Close");                           // the sheet closes from its own button
        await Assert.That(sheet.CloseButton.IsEnabled).IsTrue();
        var dto = g.View.Sheet.Sheet!;
        await Assert.That(dto.Level).IsEqualTo(10);
        await Assert.That(dto.CanChangeRunes).IsFalse();
        foreach (var b in sheet!.Buttons) await Assert.That(b.IsEnabled).IsFalse();             // runes are changed in town only
        var model = g.View.Sheet.Build();
        await Assert.That(model.Items.Count(i => i.SocketId?.StartsWith("armor:") == true)).IsEqualTo(3);
        await Assert.That(model.Stash.Count).IsEqualTo(2);
        await Assert.That(model.Numbers.Any(n => n.Label.StartsWith("Armor class"))).IsTrue();
        await Assert.That(model.Numbers.Single(n => n.Label.StartsWith("Armor class")).Value).IsEqualTo(dto.ArmorClass.Total.ToString());
        await Save(g.Window, "live-hero-sheet.png");

        await Assert.That(g.View.HandleKey(Key.Escape)).IsTrue();
        await g.SettleAsync();
        await Assert.That(g.Shell.OverlayShown).IsFalse();

        // the sheet's own Close does what Esc does
        await Assert.That(g.View.HandleKey(Key.H)).IsTrue();
        await g.SettleAsync();
        g.View.SheetView.Sheet!.CloseButton.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(global::Avalonia.Controls.Button.ClickEvent));
        await g.SettleAsync();
        await Assert.That(g.Shell.OverlayShown).IsFalse();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Points_left_after_a_level_up_are_placed_from_the_sheet()
    {
        await using var server = await Start();
        await using var g = await Open(server, []);
        var ct = TestContext.Current!.Execution.CancellationToken;
        // the sandbox party is one XP short of a level: any kill brings one, and "later" leaves its points
        for (int attempt = 0; g.Client.World!.Heroes.All(h => h.Level == 10); attempt++)
        {
            await Assert.That(attempt).IsLessThan(5);
            int level = g.Client.World!.NextLevel;
            await Assert.That((await g.Client.CommandAsync(q => new Ww.Blaze.Protocol.EnterLevelCmd(q, level), ct)).Ok).IsTrue();
            await g.Client.FlushAsync(ct);
            await new HeadlessLevelPlayer(g.Client, new Random(attempt)).PlayLevelAsync(level, "default", 10, attempt, ct: ct);
            await g.Client.FlushAsync(ct);
            if (g.Client.Screen == ClientScreen.LevelUp) await g.Client.CommandAsync(q => new Ww.Blaze.Protocol.LeaveLevelUpCmd(q), ct);
            await g.Client.FlushAsync(ct);
            await g.SettleAsync();
        }
        int hero = g.Client.World!.Heroes.First(h => h.Level > 10).Id;
        var p = g.View.Sheet;
        p.Open(hero);
        await g.SettleAsync();
        var before = p.Sheet!;
        await Assert.That(before.Progress!.Unspent).IsGreaterThan(0);
        await Assert.That(before.Progress.CanSpend).IsTrue();
        await Assert.That(p.Build().Xp!.Bar.Level).IsEqualTo(before.Level);

        p.SpendClicked();
        for (int i = 0; i <= before.Progress.Unspent; i++) p.SpendStepClicked(0, 1);   // one click too many does nothing
        await Assert.That(p.Build().Xp!.Rows![0].Value).IsEqualTo(before.Might + before.Progress.Unspent);
        await Save(g.Window, "live-hero-sheet-spend.png");
        p.SpendConfirmClicked();
        await g.SettleAsync();

        await Assert.That(p.Notice).IsNull();
        await Assert.That(p.Sheet!.Might).IsEqualTo(before.Might + before.Progress.Unspent);
        await Assert.That(p.Sheet.Progress!.Unspent).IsEqualTo(0);
        await Assert.That(p.Build().Xp!.Unspent).IsNull();
        await Assert.That(g.Shell.OverlayShown).IsTrue();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task In_the_town_the_player_picks_a_socket_puts_a_rune_in_moves_it_and_breaks_it()
    {
        await using var server = await Start();
        await using var g = await Open(server, ["guard:1", "slowed:1", "ongoing:2", "dazed:1"]);
        g.View.World.TownClicked();
        await g.SettleAsync();
        g.View.Town.HeroSheetsClicked();
        await g.SettleAsync();
        var p = g.View.Sheet;
        await Assert.That(p.Sheet!.CanChangeRunes).IsTrue();
        double ac = p.Sheet.ArmorClass.Total;

        // pick the body armor: Guard fits, Slowed does not
        p.TargetClicked("armor:body");
        await g.SettleAsync();
        var model = p.Build();
        await Assert.That(model.Stash.Single(r => r.Rune.Name.StartsWith("Guard")).Fits).IsTrue();
        var slowed = model.Stash.Single(r => r.Rune.Name.StartsWith("Slowed"));
        await Assert.That(slowed.Fits).IsFalse();
        await Assert.That(slowed.WhyNot).IsEqualTo("Armor takes only defense runes.");
        await Assert.That(g.View.SheetView.Sheet!.Buttons.Any(b => b.IsEnabled && "Socket".Equals(b.Content))).IsTrue();

        p.SocketClicked(model.Stash.Single(r => r.Rune.Name.StartsWith("Guard")).Rune.Serial);
        await g.SettleAsync();
        await Assert.That(p.Sheet!.ArmorClass.Total).IsEqualTo(ac + 1);
        await Assert.That(p.Notice).IsNull();

        // a power with sockets: Ongoing goes in, Dazed is refused because Slowed holds Status
        string power = p.Sheet.Powers.First(x => x.Sockets >= 2).Id;
        p.TargetClicked("power:" + power);
        await g.SettleAsync();
        p.SocketClicked(p.Sheet!.Stash.Single(r => r.Rune.Def == "slowed").Rune.Serial);
        await g.SettleAsync();
        var after = p.Build();
        await Assert.That(after.Stash.Single(r => r.Rune.Name.StartsWith("Dazed")).WhyNot).IsEqualTo("Dazed already fills Status".Replace("Dazed", "Slowed"));
        await Assert.That(after.Powers.Single(x => x.Id == power).Filled).IsEqualTo(1);
        await Assert.That(after.Detail!.Sockets.Count == 0 ? 0 : after.Detail.Sockets.Count(sk => true)).IsEqualTo(2);   // as many socket rows as the power has
        await Save(g.Window, "live-hero-sheet-town.png");

        // move it to the weapon, then break it
        int serial = p.Sheet.Powers.Single(x => x.Id == power).Runes.Single().Serial;
        p.MoveClicked(serial);
        await Assert.That(p.Build().MoveHint).IsEqualTo("Pick the socket to move the rune to.");
        p.TargetClicked("weapon");
        await g.SettleAsync();
        await Assert.That(p.Notice).IsNull();
        await Assert.That(p.Sheet!.Weapon!.Rune!.Serial).IsEqualTo(serial);

        p.BreakClicked(serial);
        await g.SettleAsync();
        await Assert.That(p.Sheet!.Weapon!.Rune).IsNull();
        await Assert.That(p.Sheet.Essence).IsEqualTo(102);                                       // Slowed tier I: 4 / 2

        // another hero
        p.HeroPicked(2);
        await g.SettleAsync();
        await Assert.That(p.Sheet!.Hero).IsEqualTo(2);
        p.CloseClicked();
        await Assert.That(g.Shell.OverlayShown).IsFalse();
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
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
        await Assert.That(p.Notice).IsEqualTo("Defense runes fit only armor.");
        await Assert.That(p.Sheet!.Stash).HasSingleItem();
    }
}