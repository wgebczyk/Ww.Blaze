using Ww.Blaze.Protocol;
using Avalonia.Controls;
using Avalonia.Input;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>Puts the live Dungeon presenter on the screen: the Dungeon screen in the shell's screen host, rebuilt whenever the presenter says something changed, with the party rail and top bar.</summary>
public sealed class LiveDungeonView : ContentControl
{
    private readonly DungeonPresenter _presenter;
    private readonly AppShell _shell;
    private BzDungeonScreen? _screen;

    public LiveDungeonView(DungeonPresenter presenter, AppShell shell)
    {
        _presenter = presenter;
        _shell = shell;
        Focusable = true;
        presenter.Changed += Rebuild;
        Rebuild();
    }

    public BzDungeonScreen? Screen => _screen;

    public void Rebuild()
    {
        if (_presenter.Snapshot is { Phase: WirePhases.Result }) return;      // the result has its own view (no rail)
        _screen = new BzDungeonScreen(_presenter.BuildScreen(), _presenter, _presenter.BuildRail(), _shell.RequestMenu);
        Content = _screen;
        _shell.SetRail(_presenter.BuildRail());
        _shell.SetTopBar(_presenter.BuildTopBar());
    }

    /// <summary>W, A, S, D walk to the next room.</summary>
    public bool HandleKey(Key key) => _presenter.HandleKey(key);
}
