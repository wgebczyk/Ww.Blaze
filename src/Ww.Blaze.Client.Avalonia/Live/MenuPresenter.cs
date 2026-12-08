using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The live main menu (plan M5.1): the server's <see cref="WorldSummaryReply"/> becomes the world card, Continue opens the world where the server has it (reconnecting first when
/// the socket is gone, which takes the world over from any other device), and New game asks first, then asks the server to throw the world away. No rules here.
/// </summary>
public sealed class MenuPresenter : IMainMenuActions
{
    public const string TakenOver = "Another connection took over";

    private readonly GameClient _client;
    private readonly UiCommand _ui;
    private WorldSummaryReply? _summary;
    private string? _lostBecause;

    public MenuPresenter(GameClient client)
    {
        _ui = new UiCommand(n => Notice = n, () => Changed?.Invoke(), announceStart: true);
        _client = client;
        client.Disconnected += why => { _lostBecause = why; Changed?.Invoke(); };
    }

    public event Action? Changed;

    /// <summary>Set by the game view: the world was opened (Continue), so the menu goes away.</summary>
    public Func<Task>? OpenWorld { get; set; }

    /// <summary>Set by the game view: a new game was started, so what the screens remember of the old world goes.</summary>
    public Action? WorldReplaced { get; set; }

    /// <summary>Set by the window: Quit.</summary>
    public Action? Quit { get; set; }

    public bool ConfirmingNew { get; private set; }
    public string? Notice { get; private set; }
    public bool Busy => _ui.Busy;
    public WorldSummaryReply? Summary => _summary;

    public Task WhenIdleAsync() => _ui.WhenIdleAsync();

    /// <summary>Asks the server what the world card should say (a lost connection leaves the last answer).</summary>
    public Task RefreshAsync() => Run(LoadAsync);

    private async Task LoadAsync()
    {
        if (!_client.Connected) return;
        _summary = await _client.GetWorldSummaryAsync();
    }

    private Task Run(Func<Task> op) => _ui.RunAsync(op);

    public void ContinueClicked()
    {
        if (_ui.Busy) return;
        Notice = null;
        _ = Run(async () =>
        {
            if (!_client.Connected)
            {
                await _client.ReconnectAsync();            // the server closes any other device's socket: this one takes the world over
                _lostBecause = null;
            }
            await _client.FlushAsync();
            if (OpenWorld is { } open) await open();
        });
    }

    public void NewGameClicked()
    {
        if (_ui.Busy) return;
        Notice = null;
        // nothing to lose when there is no world: no question
        if (_summary is { HasWorld: false }) { NewGameConfirmed(); return; }
        ConfirmingNew = true;
        Changed?.Invoke();
    }

    public void NewGameCancelled()
    {
        ConfirmingNew = false;
        Changed?.Invoke();
    }

    public void NewGameConfirmed()
    {
        if (_ui.Busy) return;
        ConfirmingNew = false;
        Notice = null;
        _ = Run(async () =>
        {
            if (!_client.Connected) { await _client.ReconnectAsync(); _lostBecause = null; }
            var result = await _client.CommandAsync(q => new NewGameCmd(q));
            if (!result.Ok) { Notice = $"Not allowed: {result.Refusal}."; return; }
            await _client.ReconnectAsync();                // a fresh welcome: the mirrored world is gone with the server's
            await _client.FlushAsync();
            WorldReplaced?.Invoke();
            await LoadAsync();
        });
    }

    public bool ShowingOptions { get; private set; }

    public void OptionsClicked() { ShowingOptions = true; Changed?.Invoke(); }

    public void OptionsClosed() { ShowingOptions = false; Changed?.Invoke(); }

    public void QuitClicked() => Quit?.Invoke();

    public MainMenuModel BuildModel()
    {
        var s = _summary;
        bool has = s is { HasWorld: true };
        bool connected = _client.Connected;
        string connection, note;
        if (connected) (connection, note) = ("Connected", "Your world is saved on the server. Progress is saved when a room is cleared, a floor ends, and when you enter town or level up. If the game closes mid-fight you resume from the last save.");
        else if (_lostBecause is { } why && why.Contains("took over", StringComparison.OrdinalIgnoreCase))
            (connection, note) = ("Open on another device", "Your world was opened on another device and this one was closed. Continue takes it back.");
        else (connection, note) = ("Not connected", "The connection to the server was lost. Continue tries again.");
        return new MainMenuModel(has, s?.Title ?? "", s?.Line ?? "", (s?.Wounds ?? 0).ToString(), Math.Round(s?.Loot ?? 0).ToString("N0"), Math.Round(s?.Essence ?? 0).ToString("N0"),
            connection, connected, note, Notice, ConfirmingNew, Busy, ShowingOptions);
    }

    public TopBarModel BuildTopBar() => new("Main menu", ShowMenu: false);   // no Menu link on the menu itself (UI review S7)
}
