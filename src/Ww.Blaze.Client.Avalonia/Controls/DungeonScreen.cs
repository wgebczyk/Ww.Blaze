using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

using Ww.Blaze.Client.Avalonia.Text;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The Dungeon level screen in the Try 2 layout (board P2Level, "the zoom step above the room"): the level is one inked map that fills the screen and can be panned and zoomed; rooms are small floor plans, halls small
/// chambers, corridors join them, and everything but the room the party stands in lies in shade. Over it float the level strip (level, boss door progress, a hint) at the top, the party at the left and the zoom buttons;
/// docked at the right is the level panel (where you are, loot and essence, the surge pool, the room types, Leave level). The shell hides its top bar and rail for it, as for the combat screen.
/// </summary>
public sealed class BzDungeonScreen : UserControl
{
    private const double DesignWidth = 1500, DesignHeight = 860, PartyLeft = 18, StripTop = 14, ZoomStep = 1.15;

    private readonly Grid _root = new() { Background = new SolidColorBrush(Color.Parse("#e8dbbb")) };
    private readonly Grid _mapHost = new() { ClipToBounds = true };
    private readonly List<(LayoutTransformControl Wrap, Thickness Margin)> _scaled = [];
    private readonly LevelView _view = new();
    private readonly BzLevelMap _map;
    private readonly BzLevelLabels _labels;
    private readonly BzRoomShade _shade = new() { Strength = 0.45 };
    private double _scale = 1;
    private Point? _downAt, _lastAt;
    private Point _focusAtDown;
    private bool _dragged;

    public BzDungeonScreen(DungeonScreenModel m, IDungeonActions? actions = null, PartyRailModel? rail = null, Action? menu = null)
    {
        Model = m;
        Actions = actions;
        _view.State = m.Map.Map;
        _view.CentreOnParty();
        _map = new BzLevelMap(_view);
        _labels = new BzLevelLabels(_view);

        // the map layers, then a clear layer that takes the pointer (pan, zoom, click a room)
        var input = new Border { Background = Brushes.Transparent };
        input.PointerPressed += OnDown; input.PointerMoved += OnMove; input.PointerReleased += OnUp; input.PointerWheelChanged += OnWheel;
        _mapHost.Children.Add(_map); _mapHost.Children.Add(_shade); _mapHost.Children.Add(_labels); _mapHost.Children.Add(input);
        MapInput = input;
        _mapHost.SizeChanged += (_, _) => Apply();
        _root.Children.Add(_mapHost);

        // the controls over the map
        Float(Strip(m), HorizontalAlignment.Center, VerticalAlignment.Top, new Thickness(0, StripTop, BzDock.Width, 0));
        if (m.Notice is not null)
            Float(new TextBlock { Text = m.Notice, Width = 600, FontSize = 15, Foreground = ShellRes.Brush("Rubric"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
                HorizontalAlignment.Center, VerticalAlignment.Top, new Thickness(0, 88, BzDock.Width, 0));
        if (rail is not null) Float(new BzPartyPanel(rail), HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(PartyLeft, 150, 0, 0));
        Float(BzMapButton.ZoomStack(() => ZoomBy(ZoomStep), () => ZoomBy(1 / ZoomStep), Recenter, "Centre on the party (C)"), HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, BzDock.Width + 18, 30));
        Float(Dock(m, actions, menu), HorizontalAlignment.Right, VerticalAlignment.Stretch, default);

        if (m.Gate is { } gate)
            _root.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#0a0705"), 0.55), Child = new BzGateBoss(gate, actions) });
        SizeChanged += (_, e) => Layout(e.NewSize);
        Content = _root;
    }

    public DungeonScreenModel Model { get; }
    public IDungeonActions? Actions { get; }
    public BzLevelMap Map => _map;
    public LevelView View => _view;
    public Control MapInput { get; }
    public BzButton SpendButton { get; private set; } = null!;
    public BzButton LeaveButton { get; private set; } = null!;

    private LayoutTransformControl Float(Control c, HorizontalAlignment h, VerticalAlignment v, Thickness margin)
    {
        var wrap = new LayoutTransformControl { Child = c, HorizontalAlignment = h, VerticalAlignment = v };
        _scaled.Add((wrap, margin));
        _root.Children.Add(wrap);
        return wrap;
    }

    private void Layout(Size size)
    {
        if (size.Width <= 0 || size.Height <= 0) return;
        _scale = Math.Max(0.5, Math.Min(ViewSettings.UiScale, Math.Min(size.Width / DesignWidth, size.Height / DesignHeight)));
        foreach (var (wrap, m) in _scaled)
        {
            wrap.LayoutTransform = new ScaleTransform(_scale, _scale);
            wrap.Margin = new Thickness(m.Left * _scale, m.Top * _scale, m.Right * _scale, m.Bottom * _scale);
        }
        _mapHost.Margin = new Thickness(0, 0, BzDock.Width * _scale, 0);
    }

    /// <summary>Redraws the map layers for the view and puts the shade's clear patch round the party's room.</summary>
    private void Apply()
    {
        _view.Size = _mapHost.Bounds.Size;
        _view.ClampFocus();
        _map.Refresh();
        _labels.Refresh();
        _shade.Width = _view.Size.Width; _shade.Height = _view.Size.Height;
        if (_view.PartyRoom is { } party)
        {
            var hole = _view.ToScreenRect(LevelView.BoxRect(party)).Inflate(16 * _view.Zoom);
            _shade.CornerRadius = 22 * _view.Zoom;
            _shade.Set([hole], 20 * _view.Zoom);
        }
    }

    // -- pan, zoom and click -------------------------------------------------------------------------------------------------------

    private void OnDown(object? s, PointerPressedEventArgs e)
    {
        var p = e.GetCurrentPoint(MapInput);
        if (!p.Properties.IsLeftButtonPressed && !p.Properties.IsMiddleButtonPressed) return;
        _downAt = _lastAt = p.Position; _focusAtDown = _view.Focus; _dragged = false;
        e.Pointer.Capture(MapInput);
    }

    private void OnMove(object? s, PointerEventArgs e)
    {
        var at = e.GetPosition(MapInput);
        if (_downAt is not { } down)
        {
            MapInput.Cursor = _view.RoomAt(_view.ToMap(at)) is { CanEnter: true } ? new Cursor(StandardCursorType.Hand) : null;
            return;
        }
        if (!_dragged && Math.Abs(at.X - down.X) + Math.Abs(at.Y - down.Y) < 5) return;
        _dragged = true;
        MapInput.Cursor = new Cursor(StandardCursorType.SizeAll);
        _view.Focus = new Point(_focusAtDown.X - (at.X - down.X) / _view.Zoom, _focusAtDown.Y - (at.Y - down.Y) / _view.Zoom);
        Apply();
    }

    private void OnUp(object? s, PointerReleasedEventArgs e)
    {
        if (_downAt is null) return;
        var at = e.GetPosition(MapInput);
        _downAt = null;
        e.Pointer.Capture(null);
        MapInput.Cursor = null;
        if (_dragged) return;
        if (_view.RoomAt(_view.ToMap(at)) is { } room && room.Visibility != RoomVisibility.Revealed) Actions?.RoomClicked(room.Id);
    }

    private void OnWheel(object? s, PointerWheelEventArgs e)
    {
        ZoomAt(e.GetPosition(MapInput), e.Delta.Y > 0 ? ZoomStep : 1 / ZoomStep);
        e.Handled = true;
    }

    /// <summary>Zooms about a point of the view, so the map point under it stays under it.</summary>
    private void ZoomAt(Point at, double factor)
    {
        var before = _view.ToMap(at);
        _view.Zoom = Math.Clamp(_view.Zoom * factor, LevelView.MinZoom, LevelView.MaxZoom);
        var after = _view.ToMap(at);
        _view.Focus = new Point(_view.Focus.X + before.X - after.X, _view.Focus.Y + before.Y - after.Y);
        Apply();
    }

    /// <summary>Puts the party's room in the middle of the map again.</summary>
    public void Recenter()
    {
        _view.CentreOnParty();
        Apply();
    }

    public void ZoomBy(double factor) => ZoomAt(new Point(_view.Size.Width / 2, _view.Size.Height / 2), factor);

    // -- the level strip ----------------------------------------------------------------------------------------------------------

    private static Control Strip(DungeonScreenModel m)
    {
        var title = (FontFamily)Application.Current!.FindResource("BzTitleFont")!;
        Control Rule() => new Border { Width = 1, Height = 30, Background = ShellRes.Brush("Rule") };
        var door = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                PanelText.Caps("Boss door"),
                new BzPips { Total = m.BossDoor.Needed, Filled = Math.Min(m.BossDoor.Cleared, m.BossDoor.Needed), Shape = PipShape.Diamond, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = $"{m.BossDoor.Cleared} / {m.BossDoor.Needed} rooms cleared", FontSize = 14, LineHeight = 18, VerticalAlignment = VerticalAlignment.Center },
            },
        };
        Hover.SetTip(door, "dungeon.bossdoor");
        var hint = new TextBlock { FontSize = 14, LineHeight = 19, Foreground = ShellRes.Brush("InkSoft"), VerticalAlignment = VerticalAlignment.Center };
        hint.Inlines!.Add(new global::Avalonia.Controls.Documents.Run("Click a tile next to you, or press "));
        hint.Inlines.Add(new global::Avalonia.Controls.Documents.Run("W A S D") { FontWeight = FontWeight.Bold, Foreground = ShellRes.Brush("Ink") });
        hint.Inlines.Add(new global::Avalonia.Controls.Documents.Run(". Scroll to zoom."));
        return new Border
        {
            Padding = new Thickness(20, 8), BorderBrush = ShellRes.Brush("Ink"), BorderThickness = new Thickness(0, 1),
            Background = new SolidColorBrush(Color.Parse("#efe3c6")),
            BoxShadow = BoxShadows.Parse("inset 0 0 40 0 #40783E1E, 0 6 18 0 #593C2814"),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 18,
                Children =
                {
                    new TextBlock { Text = m.LevelLabel ?? m.Map.Title, FontFamily = title, FontWeight = FontWeight.Bold, FontSize = 22, LineHeight = 28, VerticalAlignment = VerticalAlignment.Center },
                    Rule(), door,
                },
            }.With(p => { if (m.ShowHint) { p.Children.Add(Rule()); p.Children.Add(hint); } }),   // the hint shows until the first move (V8)
        };
    }

    // -- the level panel ----------------------------------------------------------------------------------------------------------

    private Control Dock(DungeonScreenModel m, IDungeonActions? actions, Action? menu)
    {
        var title = (FontFamily)Application.Current!.FindResource("BzTitleFont")!;
        IBrush rule = ShellRes.Brush("Rule"), soft = ShellRes.Brush("RuleSoft"), ink = ShellRes.Brush("Ink");
        Border Section(Control c, Thickness pad, bool bottom = true) => new() { Padding = pad, BorderBrush = rule, BorderThickness = new Thickness(0, 0, 0, bottom ? 1 : 0), Child = c };
        TextBlock Kit(string t, double size, double line, bool bold = true, bool serif = true) =>
            new() { Text = t, FontSize = size, LineHeight = line, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, FontFamily = serif ? title : TextBlock.FontFamilyProperty.GetDefaultValue(typeof(TextBlock)) as FontFamily, Foreground = ink };

        // you are here: a medal with the room's icon, the room and what it is
        var hereKind = m.Map.Map.Rooms.FirstOrDefault(r => r.HasParty)?.Kind ?? RoomKind.Normal;
        var medal = new Border
        {
            Width = 36, Height = 36, CornerRadius = new CornerRadius(18), BorderBrush = ShellRes.Brush("Gilt"), BorderThickness = new Thickness(1.5), Margin = new Thickness(0, 0, 0, 0),
            BoxShadow = BoxShadows.Parse("0 0 8 0 #80C99628"), Background = new SolidColorBrush(Color.Parse("#efe3c6")),
            Child = CardUi.Icon(BzDungeonMap.IconPathFor(hereKind), 18, ShellRes.Brush("GiltInk"), 1.8).WithCentered(),
        };
        var here = new StackPanel { Spacing = 0 };
        var caption = PanelText.Caps("You are here", "GiltInk");
        here.Children.Add(caption);
        here.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 4, 0, 6), Children = { medal, Kit(m.HereTitle, 21, 36).With(t => t.VerticalAlignment = VerticalAlignment.Center) } });
        here.Children.Add(new TextBlock { Text = m.HereText, TextWrapping = TextWrapping.Wrap, FontSize = 15, LineHeight = 20, Foreground = ink });

        // loot and essence of this level, then the surge pool and Spend
        Control Kv(string k, string v)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 0) };
            g.Children.Add(new TextBlock { Text = k, FontSize = 15, LineHeight = 20, VerticalAlignment = VerticalAlignment.Center });
            var val = new TextBlock { Text = v, FontSize = 15, LineHeight = 20, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(val, 1);
            g.Children.Add(val);
            return new Border { Padding = new Thickness(0, 5), BorderBrush = soft, BorderThickness = new Thickness(0, 0, 0, 1), Child = g };
        }
        var poolHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 8, 0, 0) };
        poolHead.Children.Add(Kit("Surge pool", 16, 22));
        var left = new TextBlock { Text = $"{m.Surges.Left} / {m.Surges.Max} left", FontSize = 14, LineHeight = 20, VerticalAlignment = VerticalAlignment.Bottom };
        Grid.SetColumn(left, 1);
        poolHead.Children.Add(left);
        SpendButton = new BzButton
        {
            Kind = ButtonKind.Secondary, Size = ButtonSize.Small, OnTable = true, Height = 30,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6,
                Children = { CardUi.Icon("M8 1 C11 6 13 9 13 12 A5 5 0 0 1 3 12 C3 9 5 6 8 1 Z", 15, ShellRes.Brush("Lapis"), 1.6, grid: 16), new TextBlock { Text = "Spend", FontSize = 14, VerticalAlignment = VerticalAlignment.Center } },
            },
        };
        if (actions is not null) SpendButton.Click += (_, _) => actions.SpendSurgesToggled();
        Hover.SetTip(SpendButton, "dungeon.spend");
        var spendRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        spendRow.Children.Add(new TextBlock { Text = m.Surges.Note, Classes = { "tip-detail" }, FontSize = 13, LineHeight = 17, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(SpendButton, 1);
        spendRow.Children.Add(SpendButton);
        var pool = new StackPanel
        {
            Children =
            {
                Kv("Loot this floor", m.Loot.ToString()), Kv("Essence this floor", m.Essence.ToString()), poolHead,
                new BzBar { Fraction = m.Surges.Max <= 0 ? 0 : (double)m.Surges.Left / m.Surges.Max, Fill = ShellRes.Brush("Lapis"), Margin = new Thickness(0, 4), HorizontalAlignment = HorizontalAlignment.Stretch },
                spendRow,
            },
        };
        Hover.SetTip(pool.Children[2], "dungeon.surges");

        // the room types, or the hero picker while Spend is open
        Control lower = m.SurgeHeroes is { } heroes ? Picker(heroes, actions) : Legend(m);
        var scroll = new ScrollViewer { Content = new Border { Padding = new Thickness(18, 10), Child = lower }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        // the footer: what Leave keeps, and Leave level
        LeaveButton = new BzButton
        {
            Kind = ButtonKind.Ghost, Size = ButtonSize.Small, OnTable = true, VerticalAlignment = VerticalAlignment.Center,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6,
                Children =
                {
                    CardUi.Icon("M9 4 H5 V20 H9 M14 8 L18 12 L14 16 M18 12 H9", 16, ShellRes.Brush("Rubric"), 1.7),
                    new TextBlock { Text = m.LeaveArmed ? "Leave now" : Words.LeaveFloor, FontFamily = title, FontWeight = FontWeight.Bold, FontSize = 15, Foreground = ShellRes.Brush("Rubric"), TextDecorations = TextDecorations.Underline, VerticalAlignment = VerticalAlignment.Center },
                },
            },
        };
        if (actions is not null) LeaveButton.Click += (_, _) => actions.LeaveClicked();
        Hover.SetTip(LeaveButton, "dungeon.leave");
        var note = new TextBlock { FontSize = 13, LineHeight = 17, TextWrapping = TextWrapping.Wrap, Foreground = ShellRes.Brush("InkSoft"), VerticalAlignment = VerticalAlignment.Center };
        foreach (var part in Regex.Split(m.LeaveNote, @"(\d+ of \d+)"))
            note.Inlines!.Add(new global::Avalonia.Controls.Documents.Run(Regex.IsMatch(part, @"^\d+ of \d+$") ? part.Replace(" ", "\u00A0") : part) { FontWeight = Regex.IsMatch(part, @"^\d+ of \d+$") ? FontWeight.Bold : FontWeight.Normal, Foreground = Regex.IsMatch(part, @"^\d+ of \d+$") ? ink : ShellRes.Brush("InkSoft") });
        var footerRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        footerRow.Children.Add(note);
        Grid.SetColumn(LeaveButton, 1);
        footerRow.Children.Add(LeaveButton);

        var body = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        body.Children.Add(Section(here, new Thickness(18, 12)));
        var poolSection = Section(pool, new Thickness(18, 10));
        Grid.SetRow(poolSection, 1);
        Grid.SetRow(scroll, 2);
        body.Children.Add(poolSection);
        body.Children.Add(scroll);
        return BzDock.Create(menu, m.Map.Title, m.Subtitle, m.Map.Seed.Length > 0 ? $"Seed {m.Map.Seed}" : null, body, BzDock.Footer(footerRow, new Thickness(18, 10, 18, 14)), m.Xp is { } warn ? XpKit.WarningIcon(warn) : null);
    }

    /// <summary>Whether the room legend is unfolded (UI review V8): open until the player folds it, then folded for the rest of the session.</summary>
    public static bool LegendOpen { get; set; } = true;

    private static Control Legend(DungeonScreenModel m)
    {
        var title = (FontFamily)Application.Current!.FindResource("BzTitleFont")!;
        // the legend folds away under its heading (V8); the choice holds for the session
        var head = new Button
        {
            Classes = { "bare" }, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Margin = new Thickness(0, 0, 0, 4), Cursor = new global::Avalonia.Input.Cursor(global::Avalonia.Input.StandardCursorType.Hand),
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { PanelText.Caps("Room types"), PanelText.Caps(LegendOpen ? "▾" : "▸") } },
        };
        var list = new StackPanel { Children = { head } };
        head.Click += (_, _) =>
        {
            LegendOpen = !LegendOpen;
            ((TextBlock)((StackPanel)head.Content!).Children[1]).Text = LegendOpen ? "▾" : "▸";
            for (var i = 1; i < list.Children.Count; i++) list.Children[i].IsVisible = LegendOpen;
        };
        RoomKind[] kinds = [RoomKind.Start, RoomKind.Easy, RoomKind.Normal, RoomKind.Hard, RoomKind.Boss];
        for (var i = 0; i < m.Legend.Count; i++)
        {
            var row = m.Legend[i];
            var kind = i < kinds.Length ? kinds[i] : RoomKind.Normal;
            var medal = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15), BorderBrush = ShellRes.Brush(kind == RoomKind.Boss ? "Rubric" : "Ink"), BorderThickness = new Thickness(1.2), Background = new SolidColorBrush(Color.Parse("#efe3c6")),
                VerticalAlignment = VerticalAlignment.Center,
                Child = CardUi.Icon(BzDungeonMap.IconPathFor(kind), 15, ShellRes.Brush(kind == RoomKind.Boss ? "Rubric" : "Ink"), 1.7).WithCentered(),
            };
            var text = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = row.Name, FontFamily = title, FontWeight = FontWeight.Bold, FontSize = 14, LineHeight = 16 },
                    new TextBlock { Text = row.Text, Classes = { "tip-detail" }, FontSize = 12, LineHeight = 15 },
                },
            };
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
            g.Children.Add(medal);
            Grid.SetColumn(text, 1);
            g.Children.Add(text);
            list.Children.Add(new Border { Padding = new Thickness(0, 4), BorderBrush = ShellRes.Brush("RuleSoft"), BorderThickness = new Thickness(0, 0, 0, 1), Child = g, IsVisible = LegendOpen });
        }
        return list;
    }

    /// <summary>The hero picker that replaces the room types while Spend is open: one row per hero with the HP and a Heal button.</summary>
    private static Control Picker(IReadOnlyList<SurgeHeroModel> heroes, IDungeonActions? actions)
    {
        var list = new StackPanel { Spacing = 6, Children = { PanelText.Caps("Who gets a surge?") } };
        foreach (var h in heroes)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 10 };
            row.Children.Add(CardUi.Text(h.Name, 15, 20, CardUi.Res("Parchment"), FontWeight.Bold));
            row.Children.Add(CardUi.Place(CardUi.Text($"{h.Hp} / {h.MaxHp}{(h.Wounds > 0 ? $" · {h.Wounds} Wound{(h.Wounds > 1 ? "s" : "")}" : "")}", 14, 20, h.Hp <= 0 ? CardUi.Res("Red") : CardUi.Res("Muted")), 1));
            var heal = new BzButton { Content = h.Hp <= 0 ? "Revive" : "Heal", Kind = ButtonKind.Secondary, Size = ButtonSize.Small, IsEnabled = h.CanHeal };
            if (h.Why is not null) Hover.SetTip(heal, h.Why);
            int id = h.Id;
            if (actions is not null) heal.Click += (_, _) => actions.SurgeHeroClicked(id);
            row.Children.Add(CardUi.Place(heal, 2));
            list.Children.Add(row);
        }
        return list;
    }
}
