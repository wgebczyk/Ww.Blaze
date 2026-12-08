using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The hero sheet as an overlay over whatever screen is showing (plan M4.5: "available in every mode"): the sheet beside the party rail (the rail tiles pick the hero).
/// It lives in the shell's overlay layer; Esc or the sheet's own Close takes it away. The top bar keeps Menu (UI review S3, plan M7.3).
/// </summary>
public sealed class LiveHeroSheetView
{
    private readonly HeroSheetPresenter _presenter;
    private readonly AppShell _shell;

    public LiveHeroSheetView(HeroSheetPresenter presenter, AppShell shell)
    {
        _presenter = presenter;
        _shell = shell;
        presenter.Changed += Rebuild;
    }

    public BzHeroSheet? Sheet { get; private set; }

    public void Rebuild()
    {
        if (!_presenter.IsOpen || _presenter.Sheet is null)
        {
            _shell.SetOverlay(null);
            _shell.SetRailPick(-1, null);
            Sheet = null;
            return;
        }
        var model = _presenter.Build();
        Sheet = new BzHeroSheet(model, _presenter);

        // as on the board (ScreenHeroSheet): the sheet sits in the normal shell, the party rail picks the hero, the breadcrumb ends in the hero's name
        var bar = _shell.TopBar with { Breadcrumb = $"{_shell.TopBar.Breadcrumb} / {model.Name}" };
        _shell.SetRailPick(_presenter.Hero, _presenter.HeroPicked);
        // the table under the sheet is opaque, so the screen behind it does not show through
        _shell.SetOverlay(new Border { Background = ShellRes.Brush("Table"), Child = new Panel { Children = { new LinenTable(), Sheet } } }, bar);
    }
}
