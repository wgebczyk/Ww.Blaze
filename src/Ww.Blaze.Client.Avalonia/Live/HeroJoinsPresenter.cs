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
    private readonly UiCommand _ui;

    public HeroJoinsPresenter(GameClient client)
    {
        _client = client;
        _ui = new UiCommand(n => Notice = n, () => Changed?.Invoke(), announceStart: true);
    }

    public event Action? Changed;

    public string? Notice { get; private set; }

    public Task WhenIdleAsync() => _ui.WhenIdleAsync();

    public void ContinueClicked()
    {
        if (_ui.Busy) return;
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
        if (_ui.Busy) return;
        Notice = null;
        _ = Run(async () =>
        {
            var result = await _client.CommandAsync(q => new WelcomeHeroCmd(q));
            if (result.Ok) result = await _client.CommandAsync(q => new LeaveLevelUpCmd(q));
            await _client.FlushAsync();
            if (!result.Ok) Notice = $"Not allowed: {result.Refusal}.";
        });
    }

    private Task Run(Func<Task> op) => _ui.RunAsync(op);

    public HeroJoinsModel? BuildModel() => _client.HeroJoins is { } s ? new HeroJoinsModel(s, Notice, _ui.Busy) : null;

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
