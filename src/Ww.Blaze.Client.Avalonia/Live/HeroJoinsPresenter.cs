using Avalonia.Controls;
using Avalonia.Threading;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>The "a hero joins" screen's logic (plan M5.4): the snapshot is the screen, Continue sends <see cref="WelcomeHeroCmd"/> and the joiner's level-up screen follows (M6.4).</summary>
public sealed class HeroJoinsPresenter : IHeroJoinsActions
{
    private readonly GameClient _client;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _running;

    public HeroJoinsPresenter(GameClient client) => _client = client;

    public event Action? Changed;

    public string? Notice { get; private set; }

    public async Task WhenIdleAsync()
    {
        while (Volatile.Read(ref _running) > 0) await Task.Delay(2);
    }

    public void ContinueClicked()
    {
        if (_running > 0) return;
        Notice = null;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(q => new WelcomeHeroCmd(q));
            await _client.FlushAsync();
            if (!result.Ok) Notice = $"Not allowed: {result.Refusal}.";
        });
    }

    /// <summary>Welcomes the hero and leaves their level-up screen at once: the points wait on the hero sheet.</summary>
    public void LaterClicked()
    {
        if (_running > 0) return;
        Notice = null;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(q => new WelcomeHeroCmd(q));
            if (result.Ok) result = await _client.CommandAsync(q => new LeaveLevelUpCmd(q));
            await _client.FlushAsync();
            if (!result.Ok) Notice = $"Not allowed: {result.Refusal}.";
        });
    }

    private async Task Run(Func<Task> op)
    {
        Interlocked.Increment(ref _running);
        Changed?.Invoke();
        await _lock.WaitAsync();
        try { await op(); }
        catch (Exception e) when (e is IOException or InvalidOperationException or TimeoutException or OperationCanceledException or System.Net.WebSockets.WebSocketException)
        {
            Notice = e is TimeoutException ? "The server did not answer." : e.Message;
        }
        finally
        {
            _lock.Release();
            Interlocked.Decrement(ref _running);
        }
        Changed?.Invoke();
    }

    public HeroJoinsModel? BuildModel() => _client.HeroJoins is { } s ? new HeroJoinsModel(s, Notice, _running > 0) : null;

    public TopBarModel BuildTopBar() => new("Prologue / A hero joins");
}

/// <summary>Puts the live "a hero joins" screen on the screen (M5.4): no party rail.</summary>
public sealed class LiveHeroJoinsView : ContentControl
{
    private readonly HeroJoinsPresenter _presenter;
    private readonly AppShell _shell;

    public LiveHeroJoinsView(HeroJoinsPresenter presenter, AppShell shell)
    {
        _presenter = presenter;
        _shell = shell;
        presenter.Changed += () =>
        {
            if (!Current) return;
            if (Dispatcher.UIThread.CheckAccess()) Rebuild(); else Dispatcher.UIThread.Post(Rebuild);
        };
    }

    public bool Current { get; set; }
    public BzHeroJoinsScreen? Screen { get; private set; }

    public void Rebuild()
    {
        if (_presenter.BuildModel() is not { } model) { Content = new Border(); return; }
        Screen = new BzHeroJoinsScreen(model, _presenter);
        Content = Screen;
        _shell.SetRailVisible(false);
        _shell.SetTopBar(_presenter.BuildTopBar());
    }
}
