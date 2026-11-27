using Avalonia.Controls;
using Avalonia.Threading;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>The epilogue's logic (plan M5.5): the snapshot is the screen, Leave sends <see cref="LeaveEpilogueCmd"/> and the world map follows.</summary>
public sealed class EpiloguePresenter : IEpilogueActions
{
    private readonly GameClient _client;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _running;

    public EpiloguePresenter(GameClient client) => _client = client;

    public event Action? Changed;

    public string? Notice { get; private set; }

    public async Task WhenIdleAsync()
    {
        while (Volatile.Read(ref _running) > 0) await Task.Delay(2);
    }

    public void LeaveClicked()
    {
        if (_running > 0) return;
        Notice = null;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(q => new LeaveEpilogueCmd(q));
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

    public EpilogueModel? BuildModel() => _client.Epilogue is { } s ? new EpilogueModel(s, Notice, _running > 0) : null;

    public TopBarModel BuildTopBar() => _client.Epilogue is { } s
        ? new TopBarModel("Epilogue", "Loot", (int)Math.Round(s.Loot), "Essence", (int)Math.Round(s.Essence))
        : new TopBarModel("Epilogue");
}

/// <summary>Puts the live epilogue on the screen (M5.5): no party rail.</summary>
public sealed class LiveEpilogueView : ContentControl
{
    private readonly EpiloguePresenter _presenter;
    private readonly AppShell _shell;

    public LiveEpilogueView(EpiloguePresenter presenter, AppShell shell)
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
    public BzEpilogueScreen? Screen { get; private set; }

    public void Rebuild()
    {
        if (_presenter.BuildModel() is not { } model) { Content = new Border(); return; }
        Screen = new BzEpilogueScreen(model, _presenter);
        Content = Screen;
        _shell.SetRailVisible(false);
        _shell.SetTopBar(_presenter.BuildTopBar());
    }
}
