using Avalonia.Controls;
using Avalonia.Threading;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>Puts the live new hero screen on the screen (M5.2): no party rail.</summary>
public sealed class LiveCreateHeroView : ContentControl
{
    private readonly CreateHeroPresenter _presenter;
    private readonly AppShell _shell;

    public LiveCreateHeroView(CreateHeroPresenter presenter, AppShell shell)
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
    public BzCreateHero? Screen { get; private set; }

    public void Rebuild()
    {
        if (_presenter.BuildModel() is not { } model) { Content = new Border(); return; }
        // the name field keeps what was typed even though the screen is built again
        Screen = new BzCreateHero(model, _presenter);
        Content = Screen;
        _shell.SetRailVisible(false);
        _shell.SetTopBar(_presenter.BuildTopBar());
    }
}
