using Avalonia.Controls;
using Avalonia.Input;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Live;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Core;

namespace Ww.Blaze.Client.Avalonia;

public partial class MainWindow : Window
{
    private LiveCombatView? _live;
    private LiveGameView? _game;

    public MainWindow() : this(Environment.GetCommandLineArgs()) { }

    /// <summary>
    /// Arguments: <c>--server=http://localhost:5080</c> opens the main menu on that server; with any of the sandbox arguments below it plays a live sandbox fight instead (the server needs <c>--dev</c>): <c>--level=5</c>, <c>--preset=default|duo|solo</c> and
    /// <c>--playback=ms</c> (time between events, 150 by default). By default the server runs a whole sandbox level (the Dungeon screen, then its fights); <c>--mode=fight</c> plays single
    /// sandbox fights instead, and <c>--rooms=10</c> sets the fight rooms of a level, <c>--campaign=true</c> (with <c>--loot=500</c> and <c>--wounds=1,0,2,0</c>, <c>--essence=100</c> and <c>--runes=ongoing:2,guard:1</c> for a start with money, Wounds, essence and runes in the stash; press H for the hero sheet) starts on the world map (the party has cleared the level before <c>--level</c>, at least the prologue), <c>--final=true</c> gives a sandbox level a final boss (and the gate warning). <c>--screen=dungeon</c> shows the Dungeon mock, <c>--screen=gallery</c> a page picker over the gallery pages and story screens. Without <c>--server</c> the M1 mock screens show.
    /// </summary>
    public MainWindow(string[] args)
    {
        InitializeComponent();
        string? Arg(string name) => args.FirstOrDefault(a => a.StartsWith("--" + name + "=", StringComparison.Ordinal))?[(name.Length + 3)..];

        if (Arg("server") is { } levelServer && Arg("mode") != "fight")
        {
            var client = new GameClient(new Uri(levelServer), new FileTokenStore());
            var combat = new CombatPresenter(client) { Playback = TimeSpan.FromMilliseconds(int.TryParse(Arg("playback"), out var ms) ? ms : 150) };
            var dungeon = new DungeonPresenter(client);
            Shell = new AppShell(dungeon.BuildTopBar(), dungeon.BuildRail());
            _game = new LiveGameView(client, Shell, combat, dungeon);
            Shell.ScreenHost.Content = _game;
            KeyDown += (_, e) => e.Handled = _game.HandleKey(e.Key);
            _game.Menu.Quit = Close;
            // Normal play starts at the main menu (M5.1). The sandbox start is for development: any of its arguments asks for it.
            bool sandbox = new[] { "level", "preset", "rooms", "final", "campaign", "loot", "wounds", "essence", "runes" }.Any(a => Arg(a) is not null);
            if (!sandbox) Opened += (_, _) => _ = _game.StartMenuAsync();
            else Opened += (_, _) => _ = _game.StartAsync(int.TryParse(Arg("level"), out var lv) ? lv : 5, Arg("preset") ?? "default", int.TryParse(Arg("rooms"), out var rm) ? rm : 10, Arg("final") == "true", Arg("campaign") == "true",
                double.TryParse(Arg("loot"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var loot) ? loot : 0,
                Arg("wounds")?.Split(',').Select(w => int.TryParse(w, out var n) ? n : 0).ToArray(),
                double.TryParse(Arg("essence"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var essence) ? essence : 0,
                Arg("runes")?.Split(','));
            Closing += (_, _) => _ = client.DisposeAsync();
        }
        else if (Arg("server") is { } server)
        {
            var client = new GameClient(new Uri(server), new FileTokenStore());
            var presenter = new CombatPresenter(client) { Playback = TimeSpan.FromMilliseconds(int.TryParse(Arg("playback"), out var ms) ? ms : 150) };
            Shell = new AppShell(presenter.BuildTopBar(), presenter.BuildRail());
            _live = new LiveCombatView(presenter, Shell);
            Shell.ScreenHost.Content = _live;
            KeyDown += (_, e) => e.Handled = _live.HandleKey(e.Key);
            Opened += (_, _) => _ = presenter.StartAsync(int.TryParse(Arg("level"), out var lv) ? lv : 5, Arg("preset") ?? "default", sandbox: true);
            Closing += (_, _) => _ = client.DisposeAsync();
        }
        else if (args.Contains("--screen=gallery"))
        {
            // Review mode: pick any gallery page or story screen from a list.
            Shell = new AppShell(MockCombatScreen.TopBar, MockCombatScreen.Rail());
            Content = new Gallery.GalleryView();
            return;
        }
        else
        {
            var dungeon = args.Contains("--screen=dungeon");
            Shell = dungeon
                ? new AppShell(MockShell.TopBar, MockShell.Rail())
                : new AppShell(MockCombatScreen.TopBar, MockCombatScreen.Rail());
            // Without a server the M1 mock screens show: Combat by default, Dungeon with --screen=dungeon.
            Shell.SetImmersive(true);
            Shell.ScreenHost.Content = dungeon ? new BzDungeonScreen(MockDungeon.Screen(), null, MockCombatScreen.Rail(), Shell.RequestMenu) : new BzCombatScreen(MockCombatScreen.Screen(), null, MockCombatScreen.Rail(), Shell.RequestMenu);
        }
        Content = Shell;
    }

    /// <summary>Top bar, party rail and the screen host.</summary>
    public AppShell Shell { get; }
}
