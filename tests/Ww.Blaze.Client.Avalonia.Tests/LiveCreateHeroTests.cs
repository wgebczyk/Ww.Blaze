using Avalonia.Controls;
using Avalonia.Headless;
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
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using Xunit;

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

    private static void Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    [AvaloniaFact]
    public async Task A_new_game_opens_the_new_hero_screen_and_Recruit_waits_for_every_step()
    {
        await using var server = await Start();
        await using var g = await Open(server);

        g.View.Menu.NewGameClicked();                               // no world: no question
        await g.SettleAsync();
        Assert.True(g.View.CreateOpen);
        var screen = g.View.CreateView.Screen!;
        Assert.False(screen.Recruit.IsEnabled);
        Save(g.Window, "live-create-hero-empty.png");

        var c = g.View.Create;
        c.RacePicked("elf");
        c.ArmorTabPicked("cloth");
        c.ClassPicked("wizard");
        await g.SettleAsync();
        Assert.Equal("Agility", c.State.RacePoint);                 // the first of the race's pair
        Assert.Equal("Mind", c.State.ClassPoint);                   // the class's primary
        Assert.NotNull(c.Numbers);                                  // attributes show before the aura is chosen
        Assert.False(g.View.CreateView.Screen!.Recruit.IsEnabled);

        c.AuraPicked("Ally");
        c.RacePointPicked("Mind");
        await g.SettleAsync();
        Assert.Equal((2, 2, 5), (c.Numbers!.Might, c.Numbers.Agility, c.Numbers.Mind));   // 6 floor + 1 race + 2 class, both on Mind
        Assert.Equal(9, c.Numbers.Might + c.Numbers.Agility + c.Numbers.Mind);
        Assert.Equal(7, c.Numbers.Speed);
        Assert.Equal(15, c.Numbers.Will);

        var box = g.View.CreateView.Screen!.NameBox;
        Assert.False(g.View.CreateView.Screen.Recruit.IsEnabled);   // no name yet
        box.Text = "Isolde";
        Assert.True(g.View.CreateView.Screen.Recruit.IsEnabled);
        Assert.Contains("Isolde", g.View.CreateView.Screen.Recruit.Content!.ToString());
        Save(g.Window, "live-create-hero.png");
    }

    [AvaloniaFact]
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

        Assert.False(g.View.CreateOpen);
        Assert.False(g.View.MenuOpen);
        Assert.Equal(ClientScreen.World, g.View.Current);
        Assert.Equal("Brum", g.Client.World!.Heroes.Single().Name);

        // levels 1 to 5 are the prologue: the road to town replaces the world map (M5.4)
        Assert.Null(g.View.WorldView.Screen);
        var intro = g.View.WorldView.Prologue!;
        Assert.NotNull(intro);
        Assert.Equal("Begin level 1", intro.Begin.Content);
        Assert.True(intro.Begin.IsEnabled);
        Assert.Equal("Prologue / Level 1 of 5", g.View.World.BuildTopBar().Breadcrumb);
        Save(g.Window, "live-prologue.png");

        await g.View.ShowMenuAsync();
        await g.SettleAsync();
        Assert.True(g.View.Menu.Summary!.HasWorld);
        Assert.StartsWith("The Undercroft", g.View.Menu.Summary.Title);
    }

    [AvaloniaFact]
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
        Assert.True(g.View.CreateOpen);
        Assert.Contains("letters", c.Notice ?? "(no notice)");
    }

    [AvaloniaFact]
    public void The_hero_joins_screen_shows_the_new_hero_and_the_party_so_far()
    {
        var snap = new HeroJoinsSnapshot(1, 0, 3, 3, "scout", "Scout", "Gnome", "Befuddling Haze",
            new HeroNumbersDto("Kess", 2, 5, 4, 25, 14, 12, 15, 14, 8, "Melee basic attack", 5), [new ClassPowerDto("a", "x"), new ClassPowerDto("b", "y")], ["Isolde", "Brann", "Kess"]);
        var screen = new BzHeroJoinsScreen(new HeroJoinsModel(snap, null, false), null);
        var window = new Window { Width = 1600, Height = 900, Content = new AppShell(new Models.TopBarModel("Prologue"), new Models.PartyRailModel(3, [], new Models.RailFooterModel("", ""))) };
        ((AppShell)window.Content).ScreenHost.Content = screen;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Continue to level 3", screen.Continue.Content);
        Assert.True(screen.Continue.IsEnabled);
        Save(window, "hero-joins-live.png");
        window.Close();
    }
}
