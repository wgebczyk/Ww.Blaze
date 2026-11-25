using Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>Puts the live town square or temple on the screen (M4.3), whichever the server's snapshot names. No party rail (the boards have none).</summary>
public sealed class LiveTownView : ContentControl
{
    private readonly TownPresenter _presenter;
    private readonly PartyHallPresenter _hall;
    private readonly AppShell _shell;

    public LiveTownView(TownPresenter presenter, PartyHallPresenter hall, AppShell shell)
    {
        _presenter = presenter;
        _hall = hall;
        _shell = shell;
        presenter.Changed += () => { if (Current) Rebuild(); };
        hall.Changed += () => { if (Current) Rebuild(); };
    }

    public bool Current { get; set; }
    public BzTown? Hub { get; private set; }
    public BzTemple? Temple { get; private set; }
    public BzRespec? PartyHall { get; private set; }

    public void Rebuild()
    {
        Hub = null; Temple = null; PartyHall = null;
        if (!_presenter.InPartyHall) _hall.Reset();
        if (_presenter.InPartyHall)
        {
            _hall.EnsureLoaded();
            if (_hall.BuildModel() is { } model) { PartyHall = new BzRespec(model, _hall); Content = PartyHall; }
            else Content = new global::Avalonia.Controls.Border();   // the preview is on its way
        }
        else if (_presenter.InTemple) { Temple = new BzTemple(_presenter.BuildTemple(), _presenter); Content = Temple; }
        else { Hub = new BzTown(_presenter.BuildHub(), _presenter); Content = Hub; }
        _shell.SetRailVisible(false);
        _shell.SetTopBar(_presenter.BuildTopBar());
    }
}
