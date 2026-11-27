using Avalonia.Controls;
using Avalonia.Threading;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>Puts the live level-up screen on the screen (M5.3): no party rail.</summary>
public sealed class LiveLevelUpView : ContentControl
{
    private readonly LevelUpPresenter _presenter;
    private readonly AppShell _shell;

    public LiveLevelUpView(LevelUpPresenter presenter, AppShell shell)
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
    public BzLevelUpScreen? Screen { get; private set; }

    public void Rebuild()
    {
        if (_presenter.BuildModel() is not { } model) { Content = new Border(); return; }
        Screen = new BzLevelUpScreen(model, _presenter);
        Content = Screen;
        _shell.SetRailVisible(false);
        _shell.SetTopBar(_presenter.BuildTopBar());
    }
}
