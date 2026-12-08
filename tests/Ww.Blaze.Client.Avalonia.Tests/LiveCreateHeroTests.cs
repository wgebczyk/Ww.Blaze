using TUnit.Core.Executors;
using System.IO;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Live;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>M5.2: the new hero screen against the real server: the picks fill in the starting numbers, Recruit is disabled until every step is done, and the hero lands on the world map.</summary>
public class LiveCreateHeroTests
{
    private sealed class Running : IAsyncDisposable
    {
        public required WebApplication App { get; init; }
        public required Uri Http { get; init; }
        public async ValueTask DisposeAsync() { await App.StopAsync(); await App.DisposeAsync(); }
    }

    private static async Task<Running> Start()
    {
        var app = ServerHost.Build(new ServerOptions { Development = false, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"], null);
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
                await view.Create.WhenIdleAsync();
                await dungeon.WhenIdleAsync();
                await view.World.WhenIdleAsync();
                Dispatcher.UIThread.RunJobs();
            }
        }
    }

    private static async Task<Game> Open(Running s)
    {
        var client = new GameClient(s.Http, new MemoryTokenStore(null));
        var combat = new CombatPresenter(client, 1);
        var dungeon = new DungeonPresenter(client, 1);
        var shell = new AppShell(dungeon.BuildTopBar(), dungeon.BuildRail());
        var view = new LiveGameView(client, shell, combat, dungeon);
        shell.ScreenHost.Content = view;
        var window = new Window { Width = 1600, Height = 900, Content = shell };
        window.Show();
        await view.StartMenuAsync();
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
    public async Task A_new_game_opens_the_new_hero_screen_and_Recruit_waits_for_every_step()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        g.View.Menu.NewGameClicked();                               // no world: no question
        await g.SettleAsync();
        await Assert.That(g.View.CreateOpen).IsTrue();
        var screen = g.View.CreateView.Screen!;
        await Assert.That(screen.Recruit.IsEnabled).IsFalse();
        await Save(g.Window, "live-create-hero-empty.png");

        var c = g.View.Create;
        c.RacePicked("elf");
        c.ArmorTabPicked("cloth");
        c.ClassPicked("wizard");
        await g.SettleAsync();
        await Assert.That(c.State.RacePoint).IsEqualTo("Agility");                 // the first of the race's pair
        await Assert.That(c.State.ClassPoint).IsEqualTo("Mind");                   // the class's primary
        await Assert.That(c.Numbers).IsNotNull();                                  // attributes show before the aura is chosen
        await Assert.That(g.View.CreateView.Screen!.Recruit.IsEnabled).IsFalse();

        c.AuraPicked("Ally");
        c.RacePointPicked("Mind");
        await g.SettleAsync();
        await Assert.That((c.Numbers!.Might, c.Numbers.Agility, c.Numbers.Mind)).IsEqualTo((2, 2, 5));   // 6 floor + 1 race + 2 class, both on Mind
        await Assert.That(c.Numbers.Might + c.Numbers.Agility + c.Numbers.Mind).IsEqualTo(9);
        await Assert.That(c.Numbers.Speed).IsEqualTo(7);
        await Assert.That(c.Numbers.Will).IsEqualTo(15);

        var box = g.View.CreateView.Screen!.NameBox;
        await Assert.That(box.Text).IsNotEmpty();                                   // picking the race suggested a name (M5.7), so every step is done
        await Assert.That(g.View.CreateView.Screen.Recruit.IsEnabled).IsTrue();
        box.Text = "";
        await Assert.That(g.View.CreateView.Screen.Recruit.IsEnabled).IsFalse();   // no name: Recruit waits
        box.Text = "Isolde";
        await Assert.That(g.View.CreateView.Screen.Recruit.IsEnabled).IsTrue();
        await Assert.That(g.View.CreateView.Screen.Recruit.Content!.ToString()).Contains("Isolde");
        await Save(g.Window, "live-create-hero.png");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Recruiting_puts_the_hero_on_the_world_map_and_the_world_is_there_after_a_reconnect()
    {
        await using var server = await Start();
        await using var g = await Open(server);
        g.View.Menu.NewGameClicked();
        await g.SettleAsync();

        var c = g.View.Create;
        c.RacePicked("dwarf"); c.AuraPicked("Enemy"); c.ClassPicked("duelist"); c.ClassPointPicked("Agility");
        await g.SettleAsync();
        c.NameChanged("Brum");
        c.RecruitClicked();
        await g.SettleAsync();

        await Assert.That(g.View.CreateOpen).IsFalse();
        await Assert.That(g.View.MenuOpen).IsFalse();
        await Assert.That(g.View.Current).IsEqualTo(ClientScreen.World);
        await Assert.That(g.Client.World!.Heroes.Single().Name).IsEqualTo("Brum");

        // levels 1 to 5 are the prologue: the road to town replaces the world map (M5.4)
        await Assert.That(g.View.WorldView.Screen).IsNull();
        var intro = g.View.WorldView.Prologue!;
        await Assert.That(intro).IsNotNull();
        await Assert.That(intro.Begin.Content).IsEqualTo("Begin floor 1");
        await Assert.That(intro.Begin.IsEnabled).IsTrue();
        await Assert.That(g.View.World.BuildTopBar().Breadcrumb).IsEqualTo("Prologue / Floor 1 of 5");
        await Save(g.Window, "live-prologue.png");

        await g.View.ShowMenuAsync();
        await g.SettleAsync();
        await Assert.That(g.View.Menu.Summary!.HasWorld).IsTrue();
        await Assert.That(g.View.Menu.Summary.Title).StartsWith("The Undercroft");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task A_bad_name_is_refused_with_a_message()
    {
        await using var server = await Start();
        await using var g = await Open(server);
        g.View.Menu.NewGameClicked();
        await g.SettleAsync();
        var c = g.View.Create;
        c.RacePicked("human"); c.AuraPicked("Ally"); c.ClassPicked("duelist");
        c.NameChanged("Bad:Name");
        await g.SettleAsync();
        c.RecruitClicked();
        await g.SettleAsync();
        await Assert.That(g.View.CreateOpen).IsTrue();
        await Assert.That(c.Notice ?? "(no notice)").Contains("letters");
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_hero_joins_screen_shows_the_new_hero_and_the_party_so_far()
    {
        var snap = new HeroJoinsSnapshot(1, 0, 3, 3, "scout", "Scout", "Gnome", "Befuddling Haze",
            new HeroNumbersDto("Kess", 2, 5, 4, 25, 14, 12, 15, 14, 8, "Melee basic attack", 5), [new ClassPowerDto("a", "x"), new ClassPowerDto("b", "y")], ["Isolde", "Brann", "Kess"]);
        var screen = new BzHeroJoinsScreen(new HeroJoinsModel(snap, null, false), null);
        var window = new Window { Width = 1600, Height = 900, Content = new AppShell(new Models.TopBarModel("Prologue"), new Models.PartyRailModel(3, [], new Models.RailFooterModel("", ""))) };
        ((AppShell)window.Content).ScreenHost.Content = screen;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        await Assert.That(screen.Continue.Content).IsEqualTo("Continue");
        await Assert.That(screen.Continue.IsEnabled).IsTrue();
        await Save(window, "hero-joins-live.png");

        // a joiner above level 1: the level, why, and the points waiting (M6.8)
        var late = new BzHeroJoinsScreen(new HeroJoinsModel(snap with { HeroLevel = 6, FreePoints = 9, ToNext = 600, Milestone = "Mossgrave Barrows, level 10 cleared" }, null, false), null);
        ((AppShell)window.Content).ScreenHost.Content = late;
        Dispatcher.UIThread.RunJobs();
        await Assert.That(late.Continue.Content).IsEqualTo("Spend 9 points");
        await Assert.That(late.Later).IsNotNull();
        await Save(window, "hero-joins-xp.png");
        window.Close();
    }
}