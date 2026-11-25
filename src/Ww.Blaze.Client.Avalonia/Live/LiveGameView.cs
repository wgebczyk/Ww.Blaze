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
    private readonly AppShell _shell;

    public LiveGameView(GameClient client, AppShell shell, CombatPresenter combat, DungeonPresenter dungeon)
    {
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

    /// <summary>Connects, and starts a sandbox level when the server has none for this player (a level in progress is picked up where its last checkpoint left it).</summary>
    public async Task StartAsync(int level, string preset, int rooms = 10, bool finalBoss = false, bool campaign = false, double loot = 0, int[]? wounds = null, double essence = 0, string[]? runes = null)
    {
        await _combat.StartAsync(level, preset, sandbox: false);       // connects, loads the catalog
        if (_client.Welcome?.Mode == "menu")
        {
            if (campaign) await World.StartCampaignAsync(preset, Math.Max(5, level - 1), loot, wounds, essence, runes);   // --level is the level to enter first
            else await _dungeon.StartLevelAsync(level, preset, rooms, finalBoss);
        }
        await _client.FlushAsync();
        Show(_client.Screen);
    }

    public void Show(ClientScreen screen)
    {
        if (screen == Current && screen != ClientScreen.Combat) { Rebuild(screen); return; }
        Current = screen;
        _dungeon.Campaign = _dungeon.Campaign || screen is ClientScreen.World or ClientScreen.Town;
        _townView.Current = screen == ClientScreen.Town;
        _worldView.Current = screen == ClientScreen.World;
        _shell.SetRailVisible(screen is not (ClientScreen.Result or ClientScreen.World or ClientScreen.Town));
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
        }
    }

    private void Rebuild(ClientScreen screen)
    {
        if (screen == ClientScreen.Dungeon) _dungeonView.Rebuild();
        else if (screen == ClientScreen.Result) _resultView.Rebuild();
        else if (screen == ClientScreen.World) _worldView.Rebuild();
        else if (screen == ClientScreen.Town) _townView.Rebuild();
    }

    /// <summary>Forwards a key to the screen that is showing: 1-6, M, E, A, Enter, Esc in a fight; W, A, S, D on the map.</summary>
    public bool HandleKey(Key key)
    {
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
