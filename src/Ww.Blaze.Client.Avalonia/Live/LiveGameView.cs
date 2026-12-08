using Ww.Blaze.Protocol;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Core;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The screen the shell hosts when a server is used (plan M3.5): it shows what the server says the player is doing, the dungeon map (or the level result) or a fight of the
/// level, and swaps between the two views as the server's snapshots arrive. Both views keep their own presenter; this class only decides which one is on screen.
/// </summary>
public sealed class LiveGameView : ContentControl
{
    private readonly GameClient _client;
    private readonly CombatPresenter _combat;
    private readonly DungeonPresenter _dungeon;
    private readonly LiveCombatView _combatView;
    private readonly LiveDungeonView _dungeonView;
    private readonly LiveResultView _resultView;
    private readonly LiveWorldView _worldView;
    private readonly LiveTownView _townView;
    private readonly LiveHeroSheetView _sheetView;
    private readonly LiveMenuView _menuView;
    private readonly LiveCreateHeroView _createView;
    private readonly LiveLevelUpView _levelUpView;
    private readonly LiveHeroJoinsView _joinsView;
    private readonly LiveEpilogueView _epilogueView;
    private readonly AppShell _shell;

    public LiveGameView(GameClient client, AppShell shell, CombatPresenter combat, DungeonPresenter dungeon)
    {
        HorizontalContentAlignment = global::Avalonia.Layout.HorizontalAlignment.Stretch; VerticalContentAlignment = global::Avalonia.Layout.VerticalAlignment.Stretch;
        _client = client;
        _shell = shell;
        _combat = combat;
        _dungeon = dungeon;
        combat.LevelMode = true;
        _combatView = new LiveCombatView(combat, shell);
        _dungeonView = new LiveDungeonView(dungeon, shell);
        _resultView = new LiveResultView(dungeon, shell);
        World = new WorldPresenter(client);
        _worldView = new LiveWorldView(World, shell);
        Town = new TownPresenter(client);
        Hall = new PartyHallPresenter(client, Town);
        Forge = new ForgePresenter(client, Town);
        _townView = new LiveTownView(Town, Hall, Forge, shell);
        Sheet = new HeroSheetPresenter(client);
        _sheetView = new LiveHeroSheetView(Sheet, shell);
        World.OpenSheet = Town.OpenSheet = () => Sheet.Open(0);
        Sheet.OpenForge = Town.OpenForgeFromSheet;
        Menu = new MenuPresenter(client) { OpenWorld = OpenWorldAsync };
        _menuView = new LiveMenuView(Menu, shell);
        Epilogue = new EpiloguePresenter(client);
        _epilogueView = new LiveEpilogueView(Epilogue, shell);
        Joins = new HeroJoinsPresenter(client);
        _joinsView = new LiveHeroJoinsView(Joins, shell);
        LevelUp = new LevelUpPresenter(client);
        _levelUpView = new LiveLevelUpView(LevelUp, shell);
        Create = new CreateHeroPresenter(client) { Back = () => Dispatcher.UIThread.Post(() => _ = ShowMenuAsync()), Recruited = OpenWorldAsync };
        _createView = new LiveCreateHeroView(Create, shell);
        Menu.WorldReplaced = () => { _dungeon.Campaign = false; Current = ClientScreen.None; Dispatcher.UIThread.Post(() => _ = ShowCreateHeroAsync()); };
        shell.MenuRequested += () => Dispatcher.UIThread.Post(() => _ = ShowMenuAsync());
        client.Disconnected += why => Dispatcher.UIThread.Post(() => _ = ShowMenuAsync());
        Content = _dungeonView;
        client.ScreenChanged += s => Dispatcher.UIThread.Post(() => Show(s));
        client.DungeonChanged += _ => Dispatcher.UIThread.Post(dungeon.Refresh);
        client.WorldChanged += _ => Dispatcher.UIThread.Post(World.Refresh);
        client.TownChanged += _ => Dispatcher.UIThread.Post(Town.Refresh);
    }

    public ClientScreen Current { get; private set; } = ClientScreen.None;
    public LiveCombatView CombatView => _combatView;
    public LiveDungeonView DungeonView => _dungeonView;
    public LiveResultView ResultView => _resultView;
    public LiveWorldView WorldView => _worldView;
    public WorldPresenter World { get; }
    public LiveTownView TownView => _townView;
    public TownPresenter Town { get; }
    public PartyHallPresenter Hall { get; }
    public ForgePresenter Forge { get; }
    public HeroSheetPresenter Sheet { get; }
    public LiveHeroSheetView SheetView => _sheetView;
    public MenuPresenter Menu { get; }
    public CreateHeroPresenter Create { get; }
    public LevelUpPresenter LevelUp { get; }
    public HeroJoinsPresenter Joins { get; }
    public EpiloguePresenter Epilogue { get; }
    public LiveEpilogueView EpilogueView => _epilogueView;
    public LiveHeroJoinsView JoinsView => _joinsView;
    public LiveLevelUpView LevelUpView => _levelUpView;
    public LiveCreateHeroView CreateView => _createView;

    /// <summary>Shows the new hero screen (a new game starts here, M5.2).</summary>
    public async Task ShowCreateHeroAsync()
    {
        _menuView.Current = true;                  // nothing the server sends may take the screen away meanwhile
        _createView.Current = true;
        Content = _createView;
        await Create.OpenAsync();
        _createView.Rebuild();
    }
    public LiveMenuView MenuView => _menuView;

    /// <summary>True while the main menu is on screen: the server's snapshots keep arriving, but they do not take the screen away until Continue.</summary>
    public bool MenuOpen => _menuView.Current;

    public bool CreateOpen => _createView.Current;

    /// <summary>Connects and shows the main menu: normal play (the sandbox start below is for development).</summary>
    public async Task StartMenuAsync()
    {
        // the menu goes up before connecting: the server's saved screen arrives first and would flash by until Continue is on screen
        _menuView.Current = true;
        _createView.Current = false;
        Content = _menuView;
        await _combat.StartAsync(5, "default", sandbox: false);        // connects, loads the catalog; a world on the server is picked up but not shown yet
        await _client.FlushAsync();
        await ShowMenuAsync();
    }

    /// <summary>Puts the menu on screen and asks the server for the world card.</summary>
    public async Task ShowMenuAsync()
    {
        if (Sheet.IsOpen) Sheet.CloseClicked();
        _menuView.Current = true;
        _createView.Current = false;
        _townView.Current = false;
        _worldView.Current = false;
        Content = _menuView;
        _menuView.Rebuild();
        await Menu.RefreshAsync();
    }

    private async Task OpenWorldAsync()
    {
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            _menuView.Current = false;
            _createView.Current = false;
            Current = ClientScreen.None;               // whatever screen the server has is shown afresh
            Show(_client.Screen);
        });
    }

    /// <summary>Connects, and starts a sandbox level when the server has none for this player (a level in progress is picked up where its last checkpoint left it).</summary>
    public async Task StartAsync(int level, string preset, int rooms = 10, bool finalBoss = false, bool campaign = false, double loot = 0, int[]? wounds = null, double essence = 0, string[]? runes = null)
    {
        await _combat.StartAsync(level, preset, sandbox: false);       // connects, loads the catalog
        if (_client.Welcome?.Mode == WireModes.Menu)
        {
            if (campaign) await World.StartCampaignAsync(preset, Math.Max(preset == "default" ? 5 : 1, level - 1), loot, wounds, essence, runes);   // --level is the level to enter first
            else await _dungeon.StartLevelAsync(level, preset, rooms, finalBoss);
        }
        await _client.FlushAsync();
        Show(_client.Screen);
    }

    public void Show(ClientScreen screen)
    {
        if (_menuView.Current) return;                                // the menu stays until the player says Continue
        if (screen == Current && screen != ClientScreen.Combat) { Rebuild(screen); return; }
        bool enteringLevelUp = screen == ClientScreen.LevelUp;
        Current = screen;
        _levelUpView.Current = enteringLevelUp;
        _joinsView.Current = screen == ClientScreen.HeroJoins;
        _epilogueView.Current = screen == ClientScreen.Epilogue;
        _dungeon.Campaign = _dungeon.Campaign || screen is ClientScreen.World or ClientScreen.Town or ClientScreen.LevelUp or ClientScreen.HeroJoins or ClientScreen.Epilogue;
        _townView.Current = screen == ClientScreen.Town;
        _worldView.Current = screen == ClientScreen.World;
        _shell.SetImmersive(screen is ClientScreen.Combat or ClientScreen.Dungeon);
        _shell.SetRailVisible(screen is not (ClientScreen.LevelUp or ClientScreen.HeroJoins or ClientScreen.Epilogue));
        _shell.DefaultRailPick = screen is ClientScreen.World or ClientScreen.Town ? hero => Sheet.Open(hero) : null;   // a rail tile opens that hero's sheet
        switch (screen)
        {
            case ClientScreen.Combat:
                Content = _combatView;
                _ = _combat.AttachAsync();
                break;
            case ClientScreen.Dungeon:
                Content = _dungeonView;
                _dungeonView.Rebuild();
                break;
            case ClientScreen.Town:
                Content = _townView;
                _townView.Rebuild();
                break;
            case ClientScreen.World:
                Content = _worldView;
                _worldView.Rebuild();
                break;
            case ClientScreen.Result:
                Content = _resultView;
                _resultView.Rebuild();
                break;
            case ClientScreen.Epilogue:
                Content = _epilogueView;
                _epilogueView.Rebuild();
                break;
            case ClientScreen.HeroJoins:
                Content = _joinsView;
                _joinsView.Rebuild();
                break;
            case ClientScreen.LevelUp:
                Content = _levelUpView;
                LevelUp.Reset();                                    // fresh drafts: the numbers of the first hero with a new level are asked
                _levelUpView.Rebuild();
                break;
        }
    }

    private void Rebuild(ClientScreen screen)
    {
        if (screen == ClientScreen.Dungeon) _dungeonView.Rebuild();
        else if (screen == ClientScreen.Result) _resultView.Rebuild();
        else if (screen == ClientScreen.World) _worldView.Rebuild();
        else if (screen == ClientScreen.Town) _townView.Rebuild();
        else if (screen == ClientScreen.LevelUp) _levelUpView.Rebuild();
        else if (screen == ClientScreen.HeroJoins) _joinsView.Rebuild();
        else if (screen == ClientScreen.Epilogue) _epilogueView.Rebuild();
    }

    /// <summary>Forwards a key to the screen that is showing: 1-6, M, E, A, Enter, Esc in a fight; W, A, S, D on the map.</summary>
    public bool HandleKey(Key key)
    {
        if (MenuOpen) return false;
        if (Sheet.IsOpen)
        {
            if (key == Key.Escape) Sheet.CloseClicked();
            return true;                                          // the sheet takes every key while it is open
        }
        if (key == Key.H && _client.World is not null) { Sheet.Open(0); return true; }
        return HandleScreenKey(key);
    }

    private bool HandleScreenKey(Key key) => Current == ClientScreen.Combat ? _combatView.HandleKey(key) : _dungeonView.HandleKey(key);
}
