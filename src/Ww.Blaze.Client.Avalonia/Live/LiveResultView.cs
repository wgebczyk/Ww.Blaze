using Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>Puts the level result on the screen (M3.7): the result boards have the top bar over one centred panel and no party rail, so the rail is hidden while this view shows.</summary>
public sealed class LiveResultView : ContentControl
{
    private readonly DungeonPresenter _presenter;
    private readonly AppShell _shell;
    private BzLevelResult? _screen;

    public LiveResultView(DungeonPresenter presenter, AppShell shell)
    {
        _presenter = presenter;
        _shell = shell;
    }

    public BzLevelResult? Screen => _screen;

    public void Rebuild()
    {
        _screen = new BzLevelResult(_presenter.BuildResult(), _presenter);
        Content = _screen;
        _shell.SetRailVisible(false);
        _shell.SetTopBar(_presenter.BuildResultTopBar());
    }
}
