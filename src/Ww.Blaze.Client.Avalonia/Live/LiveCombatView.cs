using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// Puts the live presenter on the screen: the combat screen in the shell's screen host, rebuilt whenever the presenter says something changed (cheap: one screen),
/// the party rail and top bar refreshed with it, and only the grid redrawn while the pointer moves. Keys: 1-6 powers, M move, E end turn, A auras, Enter confirm, Esc cancel.
/// </summary>
public sealed class LiveCombatView : ContentControl
{
    private readonly CombatPresenter _presenter;
    private readonly AppShell _shell;
    private BzCombatScreen? _screen;
    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromMilliseconds(150) };

    public LiveCombatView(CombatPresenter presenter, AppShell shell)
    {
        _presenter = presenter;
        _shell = shell;
        Focusable = true;
        presenter.Changed += Rebuild;
        presenter.GridChanged += () => { if (_screen is not null) _screen.GridControl.State = presenter.BuildGrid(); };
        _poll.Tick += (_, _) => _ = presenter.PollAsync();
        AttachedToVisualTree += (_, _) => _poll.Start();
        DetachedFromVisualTree += (_, _) => _poll.Stop();
        Rebuild();
    }

    public BzCombatScreen? Screen => _screen;

    private void Rebuild()
    {
        _screen = new BzCombatScreen(_presenter.BuildScreen(), _presenter);
        Content = _screen;
        _shell.SetRail(_presenter.BuildRail());
        _shell.SetTopBar(_presenter.BuildTopBar());
    }

    /// <summary>The key bindings; the window forwards its key presses here.</summary>
    public bool HandleKey(Key key)
    {
        switch (key)
        {
            case >= Key.D1 and <= Key.D6: _presenter.PowerClicked(key - Key.D1 + 1); return true;
            case Key.M: _presenter.MoveClicked(); return true;
            case Key.E: _presenter.EndTurnClicked(); return true;
            case Key.A: _presenter.AurasToggled(); return true;
            case Key.Enter: _presenter.ConfirmClicked(); return true;
            case Key.Escape: _presenter.CancelClicked(); return true;
            default: return false;
        }
    }
}
