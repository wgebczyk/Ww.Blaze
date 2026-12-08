using Ww.Blaze.Protocol;
using Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>Puts the live town square or temple on the screen (M4.3), whichever the server's snapshot names. The party rail stays on the left, as on the boards.</summary>
public sealed class LiveTownView : ContentControl
{
    private readonly TownPresenter _presenter;
    private readonly PartyHallPresenter _hall;
    private readonly ForgePresenter _forge;
    private readonly AppShell _shell;

    public LiveTownView(TownPresenter presenter, PartyHallPresenter hall, ForgePresenter forge, AppShell shell)
    {
        _presenter = presenter;
        _hall = hall;
        _forge = forge;
        _shell = shell;
        presenter.Changed += () => { if (Current) Rebuild(); };
        hall.Changed += () => { if (Current) Rebuild(); };
        forge.Changed += () => { if (Current) Rebuild(); };
    }

    public bool Current { get; set; }
    public BzTown? Hub { get; private set; }
    public BzTemple? Temple { get; private set; }
    public BzRespec? PartyHall { get; private set; }
    public BzForge? Forge { get; private set; }

    public void Rebuild()
    {
        Hub = null; Temple = null; PartyHall = null; Forge = null;
        if (!_presenter.InPartyHall) _hall.Reset();
        if (!_presenter.InForge) _forge.Reset();
        if (_presenter.InPartyHall)
        {
            _hall.EnsureLoaded();
            if (_hall.BuildModel() is { } model) { PartyHall = new BzRespec(model, _hall); Content = PartyHall; }
            else Content = new global::Avalonia.Controls.Border();   // the preview is on its way
        }
        else if (_presenter.InForge)
        {
            _forge.EnsureLoaded();
            if (_forge.BuildModel() is { } model) { Forge = new BzForge(model, _forge, _presenter.Snapshot!.Screen == WireScreens.Stash ? 3 : 1); Content = Forge; }
            else if (Content is null) Content = new global::Avalonia.Controls.Border();   // the list is on its way: the screen before stays up until it arrives, one swap and no blank frame
        }
        else if (_presenter.InTemple) { Temple = new BzTemple(_presenter.BuildTemple(), _presenter); Content = Temple; }
        else { Hub = new BzTown(_presenter.BuildHub(), _presenter); Content = Hub; }
        _shell.SetRail(_presenter.BuildRail());
        _shell.SetRailVisible(true);
        _shell.SetTopBar(_presenter.BuildTopBar());
    }
}
