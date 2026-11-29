using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Poc.ParchmentRoom;

/// <summary>Try 2 "Room · move" at 1600 x 900: the map on the left 1240 px with its HUD floating over it, the log docked on the right.
/// Panels are plain Avalonia controls (Border + BoxShadows for the paper look); only the map is custom-drawn.</summary>
internal sealed class RoomScreen : UserControl
{
    public const double W = 1600, H = 900, MapWidth = 1240;
    static readonly Color Ink = Color.Parse("#2b2118"), InkSoft = Color.Parse("#5a4a38"), Dim = Color.Parse("#8a7b63"), Paper = Color.Parse("#efe3c6"),
        Blue = Color.Parse("#2f4a7a"), Red = Color.Parse("#9e2a1f"), Green = Color.Parse("#3f6b4e"), Gilt = Color.Parse("#a8801f"), Rule = Color.Parse("#b5a583");

    public RoomMap Map { get; } = new();
    private readonly TextBlock _keys = Body("", 12, Dim, italic: true);

    public RoomScreen()
    {
        Focusable = true;
        Width = W; Height = H;
        var map = new Border { Width = MapWidth, Height = H, ClipToBounds = true, Background = B("#e8dbbb"), Child = Map, HorizontalAlignment = HorizontalAlignment.Left };
        var hud = new Canvas { Width = MapWidth, Height = H, IsHitTestVisible = true };
        Place(hud, TurnStrip(), 0, 14, MapWidth);
        Place(hud, PartyPanel(), 18, 150);
        Place(hud, ActionBar(), 0, 744, MapWidth);

        var dock = Dock();
        Canvas.SetLeft(dock, MapWidth);
        var root = new Canvas { Width = W, Height = H, Background = B("#2b2118") };
        root.Children.Add(map);
        root.Children.Add(hud);
        root.Children.Add(dock);
        Content = root;

        Map.PropertyChanged += (_, e) => { if (e.Property == RoomMap.TiltProperty || e.Property == RoomMap.ShadowProperty || e.Property == RoomMap.WallHeightProperty) Keys(); };
        KeyDown += (_, e) =>
        {
            double d = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -5 : 5;
            if (e.Key == Key.T) Map.Tilt = Math.Clamp(Map.Tilt + d, 0, 40);
            if (e.Key == Key.P) Map.PowerMode = !Map.PowerMode;
            if (e.Key == Key.H) Map.WallHeight = Math.Clamp(Map.WallHeight + d * 0.4, 0, 24);
            if (e.Key == Key.S) Map.Shadow = Math.Clamp(Map.Shadow + d, 0, 85);
        };
        AttachedToVisualTree += (_, _) => Focus();
        Keys();
    }

    private void Keys() => _keys.Text = $"Tilt {Map.Tilt:0}° (T) · Walls {Map.WallHeight:0} px (H) · P power · Shadow {Map.Shadow:0}% (S) · hover a tile";

    // ───────── helpers ─────────

    static IBrush B(string hex, double a = 1) => new SolidColorBrush(Color.Parse(hex), a);
    static IBrush B(Color c, double a = 1) => new SolidColorBrush(c, a);
    static FontFamily Title => (FontFamily)Application.Current!.FindResource("BzTitleFont")!;
    static FontFamily BodyFont => (FontFamily)Application.Current!.FindResource("BzBodyFont")!;

    static TextBlock Body(string s, double size, Color c, bool bold = false, bool italic = false) => new()
    {
        Text = s, FontSize = size, Foreground = B(c), FontFamily = BodyFont,
        FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, FontStyle = italic ? FontStyle.Italic : FontStyle.Normal,
    };

    static TextBlock Head(string s, double size, Color c) => new() { Text = s, FontSize = size, Foreground = B(c), FontFamily = Title, FontWeight = FontWeight.Bold, LineHeight = size * 1.25 };

    static void Place(Canvas c, Control child, double x, double y, double? width = null)
    {
        if (width is { } w) child.Width = w;
        Canvas.SetLeft(child, x); Canvas.SetTop(child, y);
        c.Children.Add(child);
    }

    /// <summary>The board's `.paper`: cream sheet, ink rule top and bottom, a gilt-lit inner edge, warm inner glow and a soft drop.</summary>
    static Border PaperPanel(Control child, Thickness pad, bool dock = false) => new()
    {
        Background = B(Paper),
        BorderBrush = B(Ink), BorderThickness = dock ? new Thickness(1, 0, 0, 0) : new Thickness(0, 1),
        Padding = pad, Child = child,
        BoxShadow = BoxShadows.Parse(dock
            ? "inset 0 0 40 0 #40783E1E, -6 0 18 0 #593C2814"
            : "inset 0 3 0 -2 #efe3c6, inset 0 0 40 0 #40783E1E, 0 6 18 0 #593C2814"),
    };

    static Control Chip(string letter, Side side, Color edge, bool active = false, double size = 34)
    {
        if (side == Side.Enemy)
            return new Border
            {
                Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = B(Red), BorderBrush = B(Ink), BorderThickness = new Thickness(1.5),
                Child = new Avalonia.Controls.Shapes.Path
                {
                    Data = Geometry.Parse("M12 2 C12 2 5 9 5 14 a7 7 0 0 0 14 0 C19 9 12 2 12 2 Z"), Fill = B("#f3e6c4"), Stretch = Stretch.Uniform,
                    Width = size * .46, Height = size * .56, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            };
        var inner = new Border
        {
            CornerRadius = new CornerRadius(4), Margin = new Thickness(active ? 2.5 : 2.5), BorderThickness = new Thickness(1),
            BorderBrush = active ? B(Paper) : B(Ink, .18),
            Child = new TextBlock { Text = letter, FontFamily = Title, FontWeight = FontWeight.Bold, FontSize = size * .5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = B(active ? "#f7ecd2" : "#5a4a38") },
        };
        return new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(7), Background = B(active ? Blue : Paper),
            BorderBrush = B(active ? Ink : edge), BorderThickness = new Thickness(1.5), Child = inner,
        };
    }

    static Control VRule(double h = 30) => new Border { Width = 1, Height = h, Background = B(Rule), VerticalAlignment = VerticalAlignment.Center };

    // ───────── top: turn order ─────────

    private Control TurnStrip()
    {
        Control Entry(string name, string letter, Side side, Color edge, bool active = false, bool done = false)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Opacity = done ? .45 : 1 };
            row.Children.Add(Chip(letter, side, edge, active));
            row.Children.Add(new TextBlock { Text = name, FontSize = 13, FontFamily = BodyFont, FontWeight = active ? FontWeight.Bold : FontWeight.Normal, Foreground = B(active ? Ink : done ? Dim : InkSoft), VerticalAlignment = VerticalAlignment.Center });
            return row;
        }
        Control Arrow() => new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M2 1 L8 7 L2 13"), Stroke = B(Dim), StrokeThickness = 1.5, Width = 10, Height = 14, VerticalAlignment = VerticalAlignment.Center };

        var strip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        strip.Children.Add(Head("Round 2", 22, Ink));
        strip.Children.Add(VRule());
        strip.Children.Add(Entry("Orm", "O", Side.Ally, Gilt, done: true)); strip.Children.Add(Arrow());
        strip.Children.Add(Entry("Cinder Brute", "", Side.Enemy, Red, done: true)); strip.Children.Add(Arrow());
        strip.Children.Add(Entry("Isolde", "I", Side.Ally, Blue, active: true)); strip.Children.Add(Arrow());
        strip.Children.Add(Entry("Ash Acolyte", "", Side.Enemy, Red)); strip.Children.Add(Arrow());
        strip.Children.Add(Entry("Brann", "B", Side.Ally, Gilt)); strip.Children.Add(Arrow());
        strip.Children.Add(Entry("Kess", "K", Side.Ally, Green));
        strip.Children.Add(VRule());
        strip.Children.Add(new TextBlock { Text = "ROUND 3", FontSize = 11, FontWeight = FontWeight.Bold, LetterSpacing = 1.2, Foreground = B(Dim), VerticalAlignment = VerticalAlignment.Center, FontFamily = BodyFont });
        var p = PaperPanel(strip, new Thickness(18, 8));
        p.HorizontalAlignment = HorizontalAlignment.Center;
        return new Grid { Children = { p } };
    }

    // ───────── left: party ─────────

    private Control PartyPanel()
    {
        Control Pips(int wounds)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < 3; i++) s.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = i < wounds ? B(Red) : null, Stroke = B(i < wounds ? Red : Dim), StrokeThickness = 1.2 });
            return s;
        }
        Control Bar(double frac) => new Grid
        {
            Height = 5, Margin = new Thickness(0, 4, 0, 0),
            Children = { new Border { Background = B(Ink, .14) }, new Border { Background = B(Blue), HorizontalAlignment = HorizontalAlignment.Left, Width = 160 * frac } },
        };
        Control Status(string s) => new Border { BorderBrush = B(Ink, .5), BorderThickness = new Thickness(1), Padding = new Thickness(5, 0), Margin = new Thickness(0, 4, 4, 0), Child = Body(s, 11.5, InkSoft) };

        Control Hero(string name, string letter, string cls, int hp, int max, Color edge, int wounds, bool active, params string[] st)
        {
            var info = new StackPanel { Spacing = 1 };
            var line1 = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            line1.Children.Add(Body(name, 15, Ink, bold: true));
            var pips = Pips(wounds); Grid.SetColumn(pips, 1); line1.Children.Add(pips);
            var line2 = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            line2.Children.Add(Body(cls, 12.5, InkSoft, italic: true));
            var hpText = new TextBlock { FontFamily = BodyFont, FontSize = 14, FontWeight = FontWeight.Bold, Foreground = B(Ink), Inlines = { new Avalonia.Controls.Documents.Run($"{hp}"), new Avalonia.Controls.Documents.Run($"/{max}") { FontWeight = FontWeight.Normal, Foreground = B(InkSoft), FontSize = 12 } } };
            Grid.SetColumn(hpText, 1); line2.Children.Add(hpText);
            info.Children.Add(line1); info.Children.Add(line2); info.Children.Add(Bar((double)hp / max));
            if (st.Length > 0) { var w = new WrapPanel(); foreach (var s in st) w.Children.Add(Status(s)); info.Children.Add(w); }
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10, Margin = new Thickness(0, 0, 0, 0) };
            var chip = Chip(letter, Side.Ally, edge, active); chip.VerticalAlignment = VerticalAlignment.Top;
            g.Children.Add(chip); Grid.SetColumn(info, 1); g.Children.Add(info);
            return new Border { Padding = new Thickness(6, 6), Background = active ? B(Blue, .08) : null, BorderBrush = active ? B(Blue, .55) : Brushes.Transparent, BorderThickness = new Thickness(1), Child = g };
        }

        var list = new StackPanel { Spacing = 8 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 4) };
        head.Children.Add(Head("Party", 14, Ink)); head.Children.Add(Body("4 heroes · level 10", 12.5, Dim, italic: true));
        list.Children.Add(head);
        list.Children.Add(Hero("Brann", "B", "Duelist", 49, 68, Gilt, 1, false, "Weakened"));
        list.Children.Add(Hero("Isolde", "I", "Wizard · her turn", 41, 55, Blue, 0, true));
        list.Children.Add(Hero("Kess", "K", "Scout", 38, 52, Green, 0, false, "Slowed", "Marked"));
        list.Children.Add(Hero("Orm", "O", "Marshal", 55, 75, Gilt, 0, false));
        return PaperPanel(list, new Thickness(14, 14, 14, 16)).With(b => b.Width = 240);
    }

    // ───────── bottom: action bar ─────────

    private Control ActionBar()
    {
        Control Pill(string label, string? num, bool spent)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
            s.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = spent ? null : B(Gilt), Stroke = B(spent ? Dim : Gilt), StrokeThickness = 1.2, VerticalAlignment = VerticalAlignment.Center });
            s.Children.Add(Body(label, 13, spent ? Dim : Ink, bold: !spent));
            if (num is not null) s.Children.Add(Body(num, 13, Blue, bold: true));
            return s;
        }
        Control Power(string n, string label, int runes, bool locked = false)
        {
            var pips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center };
            for (int i = 0; i < runes; i++) pips.Children.Add(Rune(i == 0));
            var btn = new Border
            {
                Width = 56, Height = 56, Background = B(locked ? "#ddd3bd" : "#efe3c6"), BorderThickness = new Thickness(1.5), BorderBrush = locked ? B(Dim) : B(Ink),
                BoxShadow = BoxShadows.Parse(locked ? "none" : "inset 0 0 0 3 #efe3c6, inset 0 0 0 4 #2b211820"), Cursor = new Cursor(StandardCursorType.Hand),
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center, Spacing = 2, Opacity = locked ? .55 : 1,
                    Children = { new TextBlock { Text = n, FontFamily = Title, FontWeight = FontWeight.Bold, FontSize = 22, Foreground = B(Blue), HorizontalAlignment = HorizontalAlignment.Center }, pips },
                },
            };
            if (n == "3")   // Withering Wave: click to hold it, as P does
            {
                btn.PointerPressed += (_, _) => Map.PowerMode = !Map.PowerMode;
                Map.PropertyChanged += (_, e) => { if (e.Property == RoomMap.PowerModeProperty) { btn.BorderBrush = B(Map.PowerMode ? Blue : Ink); btn.BorderThickness = new Thickness(Map.PowerMode ? 2.5 : 1.5); btn.Background = B(Map.PowerMode ? "#dfe0cf" : "#efe3c6"); } };
            }
            return new StackPanel { Spacing = 4, Width = 92, Children = { btn.With(x => x.HorizontalAlignment = HorizontalAlignment.Center), Body(label, 12.5, locked ? Dim : InkSoft).With(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; }) } };
        }
        Control Rune(bool on) => new Border { Width = 7, Height = 7, RenderTransform = new RotateTransform(45), Background = on ? B(Gilt) : null, BorderBrush = B(Gilt), BorderThickness = new Thickness(1) };

        var hero = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        var hi = new StackPanel { Spacing = 2, Width = 210 };
        hi.Children.Add(Head("Isolde", 21, Ink));
        hi.Children.Add(Body("Wizard · Level 10 · her turn", 12.5, InkSoft, italic: true));
        var hpRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        hpRow.Children.Add(new Grid { Height = 6, VerticalAlignment = VerticalAlignment.Center, Children = { new Border { Background = B(Ink, .14) }, new Border { Background = B(Blue), HorizontalAlignment = HorizontalAlignment.Left, Width = 150 * 41 / 55.0 } } });
        var hp = Body("41 / 55", 14, Ink, bold: true); Grid.SetColumn(hp, 1); hpRow.Children.Add(hp);
        hi.Children.Add(hpRow);
        hero.Children.Add(Chip("I", Side.Ally, Blue, true, 52)); hero.Children.Add(hi);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, Children = { Pill("Move", "7", false), Pill("Standard", null, false), Pill("Minor", null, false), Pill("Reaction", null, false) } };
        var powers = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { Power("1", "Basic attack", 0), Power("2", "Thunderclap", 2), Power("3", "Withering Wave", 2), Power("4", "Encounter used", 1, locked: true) } };
        var mid = new StackPanel { Spacing = 8, Children = { actions, powers } };

        var end = new BzButton { Content = "End turn", Kind = ButtonKind.Primary };
        var surge = new BzButton { Content = "Surge · 14 left", Kind = ButtonKind.Secondary };
        var right = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Children = { surge, end, Body("Space ends the turn", 12, Dim, italic: true).With(t => t.HorizontalAlignment = HorizontalAlignment.Center) } };

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, Children = { hero, VRule(110), mid, VRule(110), right } };
        var bar = PaperPanel(row, new Thickness(22, 12));
        bar.HorizontalAlignment = HorizontalAlignment.Center;
        return new Grid { Children = { bar } };
    }

    // ───────── right: docked log ─────────

    private Control Dock()
    {
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 12) };
        top.Children.Add(Head("Blaze", 22, Ink));
        var menu = new BzButton { Content = "Menu", Kind = ButtonKind.Ghost, Size = ButtonSize.Small }; Grid.SetColumn(menu, 1); top.Children.Add(menu);

        var room = new StackPanel { Margin = new Thickness(0, 0, 0, 14), Children = { Head("Barracks", 24, Ink), Body("Cinder Vault · Level 5 of 5", 13.5, InkSoft, italic: true) } };

        var logHead = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 6) };
        logHead.Children.Add(Head("Combat log", 17, Ink));
        var hint = Body("hover a row", 12.5, Dim, italic: true); hint.VerticalAlignment = VerticalAlignment.Bottom; Grid.SetColumn(hint, 1); logHead.Children.Add(hint);

        var rows = new StackPanel();
        void Round(string t)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 10, Margin = new Thickness(0, 8, 0, 4) };
            g.Children.Add(new Border { Height = 1, Background = B(Rule), VerticalAlignment = VerticalAlignment.Center });
            var c = new TextBlock { Text = t.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeight.Bold, LetterSpacing = 1.2, Foreground = B(InkSoft), FontFamily = BodyFont }; Grid.SetColumn(c, 1); g.Children.Add(c);
            var l = new Border { Height = 1, Background = B(Rule), VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(l, 2); g.Children.Add(l);
            rows.Children.Add(g);
        }
        void Row(string who, string power, string res, bool old = false, bool miss = false)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10, Opacity = old ? .62 : 1 };
            var w = new TextBlock { FontFamily = BodyFont, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = B(Ink), Inlines = { new Avalonia.Controls.Documents.Run(who), new Avalonia.Controls.Documents.Run(" · " + power) { FontStyle = FontStyle.Italic, Foreground = B(InkSoft) } } };
            var r = Body(res, 13.5, miss ? Dim : res.StartsWith("hit") ? Red : Green, bold: !miss, italic: miss); Grid.SetColumn(r, 1);
            g.Children.Add(w); g.Children.Add(r);
            rows.Children.Add(new Border { BorderBrush = B(Rule, .7), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 5), Child = g });
        }
        Round("Round 1");
        Row("Isolde → Cinder Brute", "Thunderclap", "hit, 9", true);
        Row("Cinder Brute → Kess", "Cinder Slam", "hit, 8 · ongoing", true);
        Row("Kess", "save", "ongoing ends", true);
        Row("Ash Acolyte → Orm", "basic attack", "miss", true, true);
        Round("Round 2");
        Row("Cinder Brute → Brann", "basic attack", "hit, 15");
        Row("Orm → Cinder Brute", "Iron Counter", "hit, 13");
        Row("Kess → Ash Acolyte", "basic attack", "miss", miss: true);
        Row("Brann", "Provoke", "used");
        Row("Ash Acolyte → Isolde", "vs Reflex", "hit, 11");
        Row("Isolde", "save", "Dazed ends");

        var scroll = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var foot = new StackPanel { Spacing = 3, Children = { Body("Newest at the bottom · scroll up for earlier rounds", 12, Dim, italic: true), _keys } };

        var col = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto") };
        void Add(Control c, int r) { Grid.SetRow(c, r); col.Children.Add(c); }
        Add(top, 0); Add(room, 1); Add(logHead, 2); Add(scroll, 3); Add(foot, 4);
        var dock = PaperPanel(col, new Thickness(20, 16, 20, 14), dock: true);
        dock.Width = W - MapWidth; dock.Height = H;
        return dock;
    }
}

internal static class Fluent
{
    public static T With<T>(this T c, Action<T> a) { a(c); return c; }
}
