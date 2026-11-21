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

    public LiveGameView(GameClient client, AppShell shell, CombatPresenter combat, DungeonPresenter dungeon)
    {
        _client = client;
        _combat = combat;
        _dungeon = dungeon;
        combat.LevelMode = true;
        _combatView = new LiveCombatView(combat, shell);
        _dungeonView = new LiveDungeonView(dungeon, shell);
        Content = _dungeonView;
        client.ScreenChanged += s => Dispatcher.UIThread.Post(() => Show(s));
        client.DungeonChanged += _ => Dispatcher.UIThread.Post(dungeon.Refresh);
    }

    public ClientScreen Current { get; private set; } = ClientScreen.None;
    public LiveCombatView CombatView => _combatView;
    public LiveDungeonView DungeonView => _dungeonView;

    /// <summary>Connects, and starts a sandbox level when the server has none for this player (a level in progress is picked up where its last checkpoint left it).</summary>
    public async Task StartAsync(int level, string preset, int rooms = 10, bool finalBoss = false)
    {
        await _combat.StartAsync(level, preset, sandbox: false);       // connects, loads the catalog
        if (_client.Welcome?.Mode == "menu") await _dungeon.StartLevelAsync(level, preset, rooms, finalBoss);
        await _client.FlushAsync();
        Show(_client.Screen);
    }

    public void Show(ClientScreen screen)
    {
        if (screen == Current && screen != ClientScreen.Combat) { if (screen != ClientScreen.None) _dungeonView.Rebuild(); return; }
        Current = screen;
        switch (screen)
        {
            case ClientScreen.Combat:
                Content = _combatView;
                _ = _combat.AttachAsync();
                break;
            case ClientScreen.Dungeon or ClientScreen.Result:
                Content = _dungeonView;
                _dungeonView.Rebuild();
                break;
        }
    }

    /// <summary>Forwards a key to the screen that is showing: 1-6, M, E, A, Enter, Esc in a fight; W, A, S, D on the map.</summary>
    public bool HandleKey(Key key) => Current == ClientScreen.Combat ? _combatView.HandleKey(key) : _dungeonView.HandleKey(key);
}
