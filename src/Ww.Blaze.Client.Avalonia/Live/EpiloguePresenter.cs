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
    private readonly UiCommand _ui;

    public EpiloguePresenter(GameClient client)
    {
        _client = client;
        _ui = new UiCommand(n => Notice = n, () => Changed?.Invoke(), announceStart: true);
    }

    public event Action? Changed;

    public string? Notice { get; private set; }

    public Task WhenIdleAsync() => _ui.WhenIdleAsync();

    public void LeaveClicked()
    {
        if (_ui.Busy) return;
        Notice = null;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(q => new LeaveEpilogueCmd(q));
            await _client.FlushAsync();
            if (!result.Ok) Notice = $"Not allowed: {result.Refusal}.";
        });
    }

    private Task Run(Func<Task> op) => _ui.RunAsync(op);

    public EpilogueModel? BuildModel() => _client.Epilogue is { } s ? new EpilogueModel(s, Notice, _ui.Busy) : null;

    public TopBarModel BuildTopBar() => new("After the last boss");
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
