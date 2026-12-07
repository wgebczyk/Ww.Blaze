using Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>Puts the level result on the screen (M3.7): the board keeps the party rail on the left with one centred panel beside it.</summary>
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
        _shell.SetRail(_presenter.BuildRail());
        _shell.SetRailVisible(_screen.Model.Heroes.All(h => h.Xp is null));   // the XP rows are the party (board XpResult)
        _shell.SetTopBar(_presenter.BuildResultTopBar());
    }
}
