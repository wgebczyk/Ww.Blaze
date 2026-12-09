using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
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
    private bool _attached;
    private readonly MapPan _pan = new();
    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromMilliseconds(150) };

    public LiveCombatView(CombatPresenter presenter, AppShell shell)
    {
        _presenter = presenter;
        _shell = shell;
        Focusable = true;
        HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Stretch;
        presenter.Changed += Rebuild;
        presenter.GridChanged += () => { if (_screen is not null) _screen.GridControl.State = presenter.BuildGrid(); };
        presenter.TargetsChanged += () => { if (_screen is null) return; _screen.SetTargets(presenter.BuildTargetsModel()); _screen.GridControl.State = presenter.BuildGrid(); };
        _unitCards = new Interaction.CardHover((id, view, wait, pinned) => presenter.CreatureCard(id, view, wait) is { } m ? new BzCreatureCard(m with { Pinned = pinned }) : null);
        _powerCards = new Interaction.CardHover((slot, view, wait, pinned) => presenter.PowerCard(slot, view, wait) is { } m ? new BzPowerCard(m with { Pinned = pinned }) : null);
        _unitCards.Above = () => _screen?.TurnBar;   // a creature card stays above the turn bar, so Surge and End turn stay visible (L3)
        _poll.Tick += (_, _) => _ = presenter.PollAsync();
        AttachedToVisualTree += (_, _) => { _attached = true; _poll.Start(); _shell.SetImmersive(true); };
        DetachedFromVisualTree += (_, _) => { _attached = false; _poll.Stop(); _unitCards.ClearPinned(); _powerCards.ClearPinned(); };
        Rebuild();
    }

    public BzCombatScreen? Screen => _screen;

    private readonly Interaction.CardHover _unitCards;
    private readonly Interaction.CardHover _powerCards;

    private void Rebuild()
    {
        _unitCards.Clear();
        _powerCards.Clear();
        _unitCards.Refresh();
        _powerCards.Refresh();
        _screen = new BzCombatScreen(_presenter.BuildScreen(), _presenter, _presenter.BuildRail(), _shell.RequestMenu, _pan);
        // the creature or hero under the pointer shows its card; the power slot under it shows the power
        var grid = _screen.GridControl;
        grid.SquareHovered += sq =>
        {
            if (sq is { } s && _presenter.UnitIdAtDrawn(s.Col, s.Row) is { } id) _unitCards.Set(id, grid, grid.SquareRect(s.Col, s.Row));
            else _unitCards.Leave();
        };
        _screen.TurnBar.PowerHovered += (slot, button) =>
        {
            if (slot is { } n) _powerCards.Set(n, button, new Rect(button.Bounds.Size));
            else _powerCards.Leave();
        };
        Content = _screen;
        if (_attached) _shell.SetImmersive(true);   // the single-fight start (no game view to do it); never while another screen is up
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
            case Key.C: _screen?.Recenter(); return true;
            case Key.Enter: _presenter.ConfirmClicked(); return true;
            case Key.Escape: _presenter.CancelClicked(); return true;
            default: return false;
        }
    }
}
