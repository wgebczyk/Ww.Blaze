using Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>Puts the live world map on the screen (M4.2): the map and its panel under the top bar, the party rail beside the map (not on the prologue).</summary>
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

    /// <summary>The prologue intro (M5.4) while the party is on levels 1 to 5; then <see cref="Screen"/> is null.</summary>
    public BzPrologueScreen? Prologue { get; private set; }

    public void Rebuild()
    {
        if (_presenter.BuildPrologue() is { } prologue)
        {
            Screen = null;
            Prologue = new BzPrologueScreen(prologue, _presenter);
            Content = Prologue;
            _shell.SetRailVisible(false);
            _shell.SetTopBar(_presenter.BuildTopBar());
            return;
        }
        Prologue = null;
        Screen = new BzWorldMap(_presenter.BuildScreen(), _presenter);
        Content = Screen;
        _shell.SetRail(_presenter.BuildRail());
        _shell.SetRailVisible(true);
        _shell.SetTopBar(_presenter.BuildTopBar());
    }
}
