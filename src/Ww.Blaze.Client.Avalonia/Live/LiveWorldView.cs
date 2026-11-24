using Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>Puts the live world map on the screen (M4.2): the map and its panel under the top bar, no party rail (the board has none).</summary>
public sealed class LiveWorldView : ContentControl
{
    private readonly WorldPresenter _presenter;
    private readonly AppShell _shell;

    public LiveWorldView(WorldPresenter presenter, AppShell shell)
    {
        _presenter = presenter;
        _shell = shell;
        presenter.Changed += () => { if (Current) Rebuild(); };
    }

    /// <summary>True while this view is the one on screen.</summary>
    public bool Current { get; set; }

    public BzWorldMap? Screen { get; private set; }

    public void Rebuild()
    {
        Screen = new BzWorldMap(_presenter.BuildScreen(), _presenter);
        Content = Screen;
        _shell.SetRailVisible(false);
        _shell.SetTopBar(_presenter.BuildTopBar());
    }
}
