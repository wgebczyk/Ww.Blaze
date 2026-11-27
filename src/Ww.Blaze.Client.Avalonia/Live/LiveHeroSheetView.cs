using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// The hero sheet as an overlay over whatever screen is showing (plan M4.5: "available in every mode"): a dim scrim, a strip with one button per hero and Close, and the sheet scaled to fit under it.
/// It lives in the shell's overlay layer, so it covers the party rail and the screen alike; Esc or Close takes it away.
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
    public List<BzButton> Tabs { get; } = [];
    public BzButton? Close { get; private set; }

    public void Rebuild()
    {
        Tabs.Clear();
        if (!_presenter.IsOpen || _presenter.Sheet is null)
        {
            _shell.SetOverlay(null);
            Sheet = null;
            return;
        }
        Sheet = new BzHeroSheet(_presenter.Build(), _presenter);

        var strip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(24, 8, 24, 0), VerticalAlignment = VerticalAlignment.Center };
        strip.Children.Add(CardUi.Text("Hero sheet", 18, 24, CardUi.Res("TableText"), FontWeight.Bold, title: true).With(t => t.VerticalAlignment = VerticalAlignment.Center));
        for (int i = 0; i < _presenter.HeroCount; i++)
        {
            int hero = i;
            var tab = new BzButton { Content = $"Hero {i + 1}", Kind = i == _presenter.Hero ? ButtonKind.Primary : ButtonKind.Secondary, Size = ButtonSize.Small, OnTable = true };
            tab.Click += (_, _) => _presenter.HeroPicked(hero);
            Tabs.Add(tab);
            strip.Children.Add(tab);
        }
        Close = new BzButton { Content = "Close", Kind = ButtonKind.Ghost, Size = ButtonSize.Small, OnTable = true, HorizontalAlignment = HorizontalAlignment.Right };
        Close.Click += (_, _) => _presenter.CloseClicked();
        var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Height = 44 };
        bar.Children.Add(strip);
        bar.Children.Add(CardUi.Place(new Border { Margin = new Thickness(0, 8, 24, 0), Child = Close }, 1));

        var body = new Grid { RowDefinitions = new RowDefinitions("44,*") };
        body.Children.Add(bar);
        body.Children.Add(Sheet);
        Grid.SetRow(Sheet, 1);
        // the table under the sheet is opaque, so the screen behind it does not show through
        _shell.SetOverlay(new Border { Background = ShellRes.Brush("Table"), Child = new Panel { Children = { new LinenTable(), body } } });
    }
}
