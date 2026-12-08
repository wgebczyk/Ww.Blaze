using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

internal static class ShellRes
{
    public static IBrush Brush(string name) => (IBrush)Application.Current!.FindResource($"Bz{name}Brush")!;
}

/// <summary>One hero in the party rail (DungeonIlluminated): a Level 2 frame, Current for the active hero, with portrait, name,
/// class and level, HP bar and numbers, status row and Wound pips.</summary>
public sealed class BzHeroTile : UserControl
{
    public const double TileWidth = 264;

    public BzHeroTile(HeroTileModel m)
    {
        Model = m;
        Width = TileWidth;
        var frame = new BzFrame
        {
            Level = 2,
            State = m.IsDown ? FrameState.Locked : m.IsActive ? FrameState.Current : FrameState.Normal,
            Padding = new Thickness(8, 8, 12, 6),
        };

        var name = new TextBlock { Text = m.Name, Classes = { "frame-title" }, FontSize = 20, LineHeight = 23, TextTrimming = TextTrimming.CharacterEllipsis };
        var cls = new TextBlock { Text = $"{m.ClassName} · level {m.Level}", Classes = { "voice" }, FontSize = 13, LineHeight = 16 };

        // the Wounds sit at the right of the name (Parchment kit "Hero tiles"); a downed hero shows "Down" in rubric where the numbers were
        var pips = new BzPips { Total = 3, Filled = m.Wounds, Shape = PipShape.Drop, VerticalAlignment = VerticalAlignment.Center };
        var nameRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
        nameRow.Children.Add(name);
        Grid.SetColumn(pips, 1);
        nameRow.Children.Add(pips);

        var hpText = new TextBlock { FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
        if (m.IsDown) hpText.Inlines!.Add(new Run("Down") { FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush("Rubric") });
        else
        {
            hpText.Inlines!.Add(new Run(m.Hp.ToString()) { FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush("Parchment") });
            hpText.Inlines.Add(new Run(" / " + m.MaxHp) { Foreground = ShellRes.Brush("Muted") });
        }
        var bar = new BzBar { Fraction = m.IsDown ? 0 : m.HpFraction, Height = 9, VerticalAlignment = VerticalAlignment.Center };
        var hpRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 3, 0, 0), ColumnSpacing = 6 };
        hpRow.Children.Add(bar);
        Grid.SetColumn(hpText, 1);
        hpRow.Children.Add(hpText);

        var text = new StackPanel { Children = { nameRow, cls, hpRow } };
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
        var monogram = CardUi.HeroLetter(m.Name.Length > 0 ? char.ToUpperInvariant(m.Name[0]).ToString() : "?", m.PortraitColour, 46);   // one avatar form on every screen (UI review H1)
        monogram.VerticalAlignment = VerticalAlignment.Center;
        monogram.Opacity = m.IsDown ? 0.45 : 1;
        top.Children.Add(monogram);
        Grid.SetColumn(text, 1);
        top.Children.Add(text);

        var statuses = new BzStatusRow { Statuses = m.Statuses, VerticalAlignment = VerticalAlignment.Bottom };
        var bottom = new Grid { Margin = new Thickness(0, m.Statuses.Count == 0 ? 0 : 6, 0, 0), MinHeight = m.Statuses.Count == 0 ? 0 : 22 };
        bottom.Children.Add(statuses);

        frame.Content = new StackPanel { Children = { top, bottom } };
        Content = frame;
    }

    public HeroTileModel Model { get; }
}

/// <summary>The party rail: header, a tile per hero, empty slots dashed, and a footer row that changes with the mode.</summary>
public sealed class BzPartyRail : UserControl
{
    public const double RailWidth = 288;

    public BzPartyRail(PartyRailModel m, Action<int>? onPick = null)
    {
        Width = RailWidth;
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(4, 0) };
        header.Children.Add(new TextBlock
        {
            Text = "Party",
            FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!,
            FontWeight = FontWeight.Bold, FontSize = 23, LineHeight = 27,
            Foreground = ShellRes.Brush("TableTitle"),
        });
        var level = new TextBlock { Text = $"Level {m.PartyLevel}", Classes = { "voice" }, FontSize = 14, VerticalAlignment = VerticalAlignment.Bottom, Foreground = ShellRes.Brush("TableMuted") };
        Grid.SetColumn(level, 1);
        header.Children.Add(level);

        var tiles = new StackPanel { Spacing = 12 };
        for (int i = 0; i < m.Heroes.Count; i++)
        {
            var tile = new BzHeroTile(m.Heroes[i]);
            if (onPick is not null)
            {
                int hero = i;
                tile.Cursor = new Cursor(StandardCursorType.Hand);
                tile.PointerPressed += (_, _) => onPick(hero);
            }
            Tiles.Add(tile);
            tiles.Children.Add(tile);
        }

        // Parchment kit: the footer is plain text on the table under a rule, not a boxed panel.
        var footer = new Border
        {
            Width = BzHeroTile.TileWidth,
            Padding = new Thickness(4, 10, 4, 0),
            BorderBrush = ShellRes.Brush("ChromeLine"), BorderThickness = new Thickness(0, 1, 0, 0),
            Child = FooterRow(m.Footer),
        };

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"), RowSpacing = 12, Margin = new Thickness(12, 16) };
        root.Children.Add(header);
        Grid.SetRow(tiles, 1);
        root.Children.Add(tiles);
        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        Content = new Border
        {
            Background = ShellRes.Brush("Rail"),
            BorderBrush = ShellRes.Brush("ChromeLine"),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = root,
        };
    }

    public List<BzHeroTile> Tiles { get; } = [];

    private static Control FooterRow(RailFooterModel f)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        g.Children.Add(new TextBlock { Text = f.Label, FontSize = 15, Foreground = ShellRes.Brush("TableMuted"), VerticalAlignment = VerticalAlignment.Center });
        var v = new TextBlock { Text = f.Value, FontSize = 19, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush("TableTitle") };
        Grid.SetColumn(v, 1);
        g.Children.Add(v);
        return g;
    }
}

/// <summary>The top bar: game mark, breadcrumb, loot and essence counters, Menu button. No Journal button (decision D15).</summary>
public sealed class BzTopBar : UserControl
{
    public const double BarHeight = 64;

    public BzTopBar(TopBarModel m, Action? onMenu = null)
    {
        Height = BarHeight;
        var mark = new TextBlock
        {
            Text = "Blaze",
            FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!,
            FontWeight = FontWeight.Bold, FontSize = 28, LineHeight = 34, LetterSpacing = 1.2,
            Foreground = ShellRes.Brush("GiltBright"),
        };
        var crumb = new TextBlock { Text = m.Breadcrumb, FontSize = 16, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3), Foreground = ShellRes.Brush("TopBarText") };
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, VerticalAlignment = VerticalAlignment.Center, Children = { mark, crumb } };

        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 28, VerticalAlignment = VerticalAlignment.Center };
        if (m.LootLabel is not null) right.Children.Add(Counter(m.LootLabel, Coin(), m.Loot));
        if (m.EssenceLabel is not null) right.Children.Add(Counter(m.EssenceLabel, EssenceGem(), m.Essence));
        MenuButton = new BzButton { Content = m.ActionLabel ?? "Menu", Kind = ButtonKind.Ghost, Size = ButtonSize.Small, OnTable = true, OnDark = true };
        if (onMenu is not null) MenuButton.Click += (_, _) => onMenu();
        right.Children.Add(MenuButton);

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(48, 0) };
        row.Children.Add(left);
        Grid.SetColumn(right, 1);
        row.Children.Add(right);

        Content = new Border
        {
            Background = ShellRes.Brush("TopBar"),
            BorderBrush = ShellRes.Brush("TopBarLine"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = row,
        };
    }

    public BzButton MenuButton { get; }

    private static Control Counter(string label, Control icon, int value) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center,
        Children =
        {
            new TextBlock { Text = label, FontSize = 17, Foreground = ShellRes.Brush("TopBarMuted"), VerticalAlignment = VerticalAlignment.Center },
            icon,
            new TextBlock { Text = value.ToString(), FontSize = 17, FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush("TopBarText"), VerticalAlignment = VerticalAlignment.Center },
        },
    };

    /// <summary>Loot: a gold ring, 18 px (circle r 6.5 on a 16 grid, stroke 2).</summary>
    private static Control Coin() => new Ellipse
    {
        Width = 14.6, Height = 14.6, Margin = new Thickness(1.7), StrokeThickness = 2.25,
        Stroke = ShellRes.Brush("GiltBright"), VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>Essence: a cyan diamond, 18 px.</summary>
    private static Control EssenceGem() => new Polygon
    {
        Width = 18, Height = 18, Fill = ShellRes.Brush("Lapis"), Stroke = ShellRes.Brush("TopBarMuted"), StrokeThickness = 1, VerticalAlignment = VerticalAlignment.Center,
        Points = [new Point(9, 1.1), new Point(15.75, 9), new Point(9, 16.9), new Point(2.25, 9)],
    };
}

/// <summary>
/// The shell: fills the window (min 1280 × 720); the screen area is laid out at its design size and scaled uniformly to the space beside the rail. Top bar over a party rail
/// and the screen host. Screens go into <see cref="ScreenHost"/>.
/// </summary>
public sealed class AppShell : UserControl
{
    /// <summary>The design size of the screen area beside the rail (1600 − 288 wide, 900 − 64 high); the screens are laid out at this size and scaled to the real area.</summary>
    public const double HostWidth = 1600 - BzPartyRail.RailWidth;
    public const double HostHeight = 900 - BzTopBar.BarHeight;
    public const double FullHostWidth = 1600;

    private readonly Grid _grid;
    private readonly Viewbox _hostBox;
    private BzTopBar _topBar;
    private BzPartyRail _rail;
    private TopBarModel _topBarModel;
    private PartyRailModel _railModel;
    private int _railSelected = -1;
    private Action<int>? _railPick;
    private TopBarModel? _overlayBar;
    private Action? _overlayAction;

    public AppShell(TopBarModel topBar, PartyRailModel rail)
    {
        ScreenHost = new ContentControl { Width = HostWidth, Height = HostHeight, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        // The shell fills the window: top bar across the top, rail down the left at their real size, and the screen area takes the rest.
        // Only the screen area scales (uniformly, centred), so no frame edge is ever left empty.
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions($"{BzTopBar.BarHeight},*"),
            ColumnDefinitions = new ColumnDefinitions($"{BzPartyRail.RailWidth},*"),
        };
        _grid = grid;
        grid.SizeChanged += (_, _) => FitHost();
        _topBarModel = topBar;
        _railModel = rail;
        _topBar = new BzTopBar(topBar, TopBarClicked);
        Grid.SetColumnSpan(_topBar, 2);
        grid.Children.Add(_topBar);
        _rail = new BzPartyRail(rail);
        Grid.SetRow(_rail, 1);
        grid.Children.Add(_rail);
        _hostBox = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, Child = ScreenHost };
        Grid.SetRow(_hostBox, 1);
        Grid.SetColumn(_hostBox, 1);
        grid.Children.Add(_hostBox);

        Content = new Border
        {
            Background = ShellRes.Brush("Table"),
            [TextElement.ForegroundProperty] = ShellRes.Brush("TableText"),
            Child = new Panel { Children = { new LinenTable(), grid } },
        };
    }

    public ContentControl ScreenHost { get; }

    private Control? _overlay;
    private Viewbox? _overlayBox;

    /// <summary>The layer over the whole screen, party rail and top bar included (the hero sheet, M4.5). Null takes it away.</summary>
    public void SetOverlay(Control? overlay, TopBarModel? topBar = null, Action? onTopBarAction = null)
    {
        // an overlay may bring its own top bar (the hero sheet: its breadcrumb and a "Close sheet" button); screens that rebuild meanwhile only change what comes back afterwards
        _overlayBar = overlay is null ? null : topBar;
        _overlayAction = onTopBarAction;
        if (_overlayBox is not null) _grid.Children.Remove(_overlayBox);
        _overlay = overlay;
        _overlayBox = null;
        ApplyChrome();   // an overlay brings the top bar and rail back for as long as it is up
        DrawTopBar();
        if (overlay is null) return;
        // Laid out at 1600 x 836 (the whole area under the top bar) and scaled to fit, like the screens.
        // With the rail on screen the overlay sits beside it, like the boards' hero sheet; without it, it takes the whole width.
        bool beside = _rail.IsVisible;
        _overlayBox = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, Child = new Border { Width = beside ? HostWidth : FullHostWidth, Height = HostHeight, Child = overlay } };
        Grid.SetRow(_overlayBox, 1);
        Grid.SetColumn(_overlayBox, beside ? 1 : 0);
        Grid.SetColumnSpan(_overlayBox, beside ? 1 : 2);
        _grid.Children.Add(_overlayBox);
    }

    /// <summary>The top bar's Menu button was clicked (M5.1).</summary>
    public event Action? MenuRequested;

    public bool OverlayShown => _overlay is not null;

    public bool RailVisible => _rail.IsVisible;

    /// <summary>The result screens have no party rail (the boards show the top bar over one centred panel): hides it and lets the screen host take the whole width.</summary>
    public void SetRailVisible(bool visible)
    {
        _railWanted = visible;
        ApplyChrome();
    }

    private bool _immersive, _railWanted = true;

    /// <summary>The combat screen (Try 2 "Room") fills the whole 1600 x 900: no top bar, no rail; its own controls float over the map. Off again for every other screen, and while an overlay is up.</summary>
    public void SetImmersive(bool on)
    {
        _immersive = on;
        ApplyChrome();
    }

    private void FitHost()
    {
        bool imm = _immersive && _overlay is null;
        bool rail = _railWanted && !imm;
        if (imm) { ScreenHost.Width = _grid.Bounds.Width; ScreenHost.Height = _grid.Bounds.Height; }
        else { ScreenHost.Width = rail ? HostWidth : FullHostWidth; ScreenHost.Height = HostHeight; }
    }

    private void ApplyChrome()
    {
        bool imm = _immersive && _overlay is null;
        bool rail = _railWanted && !imm;
        _topBar.IsVisible = !imm;
        _rail.IsVisible = rail;
        Grid.SetRow(_hostBox, imm ? 0 : 1);
        Grid.SetRowSpan(_hostBox, imm ? 2 : 1);
        Grid.SetColumn(_hostBox, rail ? 1 : 0);
        Grid.SetColumnSpan(_hostBox, rail ? 1 : 2);
        // immersive: the host is drawn at its real size (no scaling) and follows the window; otherwise it has its design size and the Viewbox scales it
        _hostBox.Stretch = imm ? Stretch.None : Stretch.Uniform;
        Grid.SetRowSpan(_hostBox, imm ? 2 : 1);
        FitHost();
    }

    /// <summary>The Menu button of a screen that has no top bar.</summary>
    public void RequestMenu() => MenuRequested?.Invoke();

    /// <summary>Replaces the party rail (the live screens change it as the fight goes on).</summary>
    public void SetRail(PartyRailModel rail)
    {
        _railModel = rail;
        DrawRail();
    }

    /// <summary>Makes the rail tiles pickable and marks one as the current hero (the hero sheet); <c>-1</c> and null put the rail back to plain.</summary>
    public void SetRailPick(int selected, Action<int>? onPick)
    {
        _railSelected = selected;
        _railPick = onPick;
        DrawRail();
    }

    /// <summary>What a rail tile does when no sheet has taken the rail over (the town and the world map open the hero sheet).</summary>
    public Action<int>? DefaultRailPick
    {
        get => _defaultRailPick;
        set { _defaultRailPick = value; DrawRail(); }
    }
    private Action<int>? _defaultRailPick;

    private void DrawRail()
    {
        _grid.Children.Remove(_rail);
        bool visible = _rail.IsVisible;
        var model = _railSelected < 0 ? _railModel : _railModel with { Heroes = [.. _railModel.Heroes.Select((h, i) => h with { IsActive = i == _railSelected })] };
        _rail = new BzPartyRail(model, _railPick ?? _defaultRailPick) { IsVisible = visible };
        Grid.SetRow(_rail, 1);
        _grid.Children.Add(_rail);
    }

    public TopBarModel TopBar => _topBarModel;

    public BzPartyRail Rail => _rail;

    public BzTopBar TopBarControl => _topBar;

    public void SetTopBar(TopBarModel topBar)
    {
        _topBarModel = topBar;
        DrawTopBar();
    }

    private void DrawTopBar()
    {
        _grid.Children.Remove(_topBar);
        _topBar = new BzTopBar(_overlayBar ?? _topBarModel, TopBarClicked);
        _topBar.IsVisible = !(_immersive && _overlay is null);
        Grid.SetColumnSpan(_topBar, 2);
        _grid.Children.Add(_topBar);
    }

    private void TopBarClicked()
    {
        if (_overlayBar is not null) _overlayAction?.Invoke();
        else MenuRequested?.Invoke();
    }
}
