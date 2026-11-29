using Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>Puts the live main menu on the screen (M5.1): no party rail, a bare top bar.</summary>
public sealed class LiveMenuView : ContentControl
{
    private readonly MenuPresenter _presenter;
    private readonly AppShell _shell;

    public LiveMenuView(MenuPresenter presenter, AppShell shell)
    {
        _presenter = presenter;
        _shell = shell;
        presenter.Changed += () => { if (Current) Dispatcher_Rebuild(); };
    }

    /// <summary>True while this view is the one on screen.</summary>
    public bool Current { get; set; }

    public BzMainMenu? Screen { get; private set; }

    private void Dispatcher_Rebuild()
    {
        if (global::Avalonia.Threading.Dispatcher.UIThread.CheckAccess()) Rebuild();
        else global::Avalonia.Threading.Dispatcher.UIThread.Post(Rebuild);
    }

    public void Rebuild()
    {
        Screen = new BzMainMenu(_presenter.BuildModel(), _presenter);
        Content = Screen;
        _shell.SetImmersive(false);
        _shell.SetRailVisible(false);
        _shell.SetTopBar(_presenter.BuildTopBar());
    }
}
