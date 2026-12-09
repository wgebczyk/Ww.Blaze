using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Gallery;

/// <summary>Gallery for M1.5, states per M7.4: buttons with the two off states (Disabled, Spent), chips, bars with "a / b" counts, rune
/// pips and the cracked-heart Wound pips, dividers, medallions, portrait, the one stepper and before/after rows; per M7.5 the tabs, the toggle,
/// the scroll bar and the map's zoom stack. Sample text is made up, as on the board.</summary>
public sealed class KitPage : UserControl
{
    private static IBrush Res(string name) => (IBrush)Application.Current!.FindResource($"Bz{name}Brush")!;

    private static TextBlock Heading(string text) => new() { Text = text, Classes = { "kit-heading" } };

    private static WrapPanel Row(double gap = 12, params Control[] items)
    {
        var p = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var i in items) { i.Margin = new Thickness(0, 0, gap, gap); p.Children.Add(i); }
        return p;
    }

    private static BzButton Button(string text, ButtonKind kind, ButtonSize size = ButtonSize.Normal, bool enabled = true, bool spent = false) =>
        new() { Content = text, Kind = kind, Size = size, IsEnabled = enabled, Spent = spent };

    private static TextBlock Caption(string text) => new() { Text = text, FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Res("InkSoft"), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Kit "Buttons": each kind in Default, Disabled (cannot be used now: dashed rule) and Spent (used this turn: faded, name kept).</summary>
    private static Control Buttons()
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("90,Auto,Auto,Auto"), ColumnSpacing = 14, RowSpacing = 10 };
        string[] heads = ["", "DEFAULT", "DISABLED", "SPENT"];
        for (var c = 1; c < 4; c++) { var h = Caption(heads[c]); Grid.SetColumn(h, c); g.Children.Add(h); }
        var rows = new[] { ("Primary", ButtonKind.Primary, "End turn"), ("Secondary", ButtonKind.Secondary, "Spend surges"), ("Danger", ButtonKind.Danger, "Leave floor"), ("Ghost", ButtonKind.Ghost, "Menu") };
        for (var i = 0; i < rows.Length; i++)
        {
            g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var (name, kind, text) = rows[i];
            Control[] cells = [Caption(name.ToUpperInvariant()), Button(text, kind), Button(text, kind, enabled: false), Button(text, kind, spent: true)];
            for (var c = 0; c < 4; c++) { Grid.SetRow(cells[c], i + 1); Grid.SetColumn(cells[c], c); g.Children.Add(cells[c]); }
        }
        g.RowDefinitions.Insert(0, new RowDefinition(GridLength.Auto));
        return g;
    }

    private static Control Count(string caption, string value, double fraction, IBrush? fill = null) => new StackPanel
    {
        Spacing = 4, Width = 220, HorizontalAlignment = HorizontalAlignment.Left,
        Children =
        {
            new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { Caption(caption), new TextBlock { Text = value, FontWeight = FontWeight.Bold, FontSize = 14, [Grid.ColumnProperty] = 1 } } },
            new BzBar { Fraction = fraction, Fill = fill },
        },
    };

    private static Control Section(double width, string title, params Control[] body)
    {
        var s = new StackPanel { Width = width, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Left };
        s.Children.Add(Heading(title));
        foreach (var b in body) s.Children.Add(b);
        return s;
    }

    public KitPage()
    {
        var chips = new WrapPanel();
        // The real chip (CardUi.Chip): the rule is a border under the whole run, so a glyph from a fallback font (the ✦) cannot shift the underline.
        foreach (var (text, kind) in new[] { ("✦ Encounter", TagKind.Encounter), ("Close blast 4", TagKind.Plain), ("Ally aura", TagKind.AllyAura), ("Enemy aura", TagKind.EnemyAura) })
        {
            var t = CardUi.Chip(text, kind);
            t.Margin = new Thickness(0, 0, 10, 4);
            chips.Children.Add(t);
        }

        var bars = new StackPanel { Spacing = 10 };
        bars.Children.Add(Count("HERO HP", "49 / 68", 49.0 / 68));
        bars.Children.Add(Count("CREATURE · BLOODIED", "31 / 75", 31.0 / 75));
        bars.Children.Add(Count("SURGE POOL", "14 / 20", 0.7, Res("Lapis")));
        bars.Children.Add(Row(10, Caption("RUNES"), new BzPips { Total = 5, Filled = 3, Shape = PipShape.Diamond, VerticalAlignment = VerticalAlignment.Center }));
        var wounds = Row(14, Caption("WOUNDS"));
        for (var w = 0; w <= 3; w++) { var pip = new BzWoundPip { Total = 3, Filled = w, VerticalAlignment = VerticalAlignment.Center }; pip.Margin = new Thickness(0, 0, 14, 0); wounds.Children.Add(pip); }
        bars.Children.Add(wounds);

        var dividers = new StackPanel { Spacing = 14, Width = 240 };
        dividers.Children.Add(new BzDivider());
        dividers.Children.Add(new BzDivider { StyleKind = DividerStyle.Ornate });

        Geometry Icon(string d) => Geometry.Parse(d);
        var medallions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        medallions.Children.Add(new BzMedallion { Diameter = 36, Icon = Icon("M3 20 H21 M5 20 V11 M9 20 V11 M15 20 V11 M19 20 V11 M3 11 L12 4 L21 11 Z") });
        medallions.Children.Add(new BzMedallion { Diameter = 48, Icon = Icon("M4 9 H17 C17 12 15 13 13 13 V16 H16 V19 H6 V16 H9 V13 C6 13 4 11 4 9 Z M17 9 H21") });
        medallions.Children.Add(new BzMedallion { Diameter = 64, Icon = Icon("M6 21 V4 M6 5 H18 L15 9 L18 13 H6") });
        medallions.Children.Add(new BzPortrait());

        var steppers = new StackPanel { Spacing = 6 };
        steppers.Children.Add(StepperRow("Mind", "Wizard pair · attack and Will", 14, 13, 7, 20));   // raised by one, six still free: +5 shows
        steppers.Children.Add(StepperRow("Might", "Wizard pair · Fortitude", 11, 12, 7, 13));   // lowered by one, two free: no +5
        steppers.Children.Add(StepperRow("Agility", "Off pair · Reflex", 11, 11, 7, 11));   // unchanged, none free

        var changes = HeroParts.Changes([new("Will", "23", "24", 1), new("Fortitude", "22", "21", -1), new("Armor Class", "16", "16", 0)]);

        var left = new StackPanel { Spacing = 22 };
        left.Children.Add(Section(640, "Buttons: Default, Disabled, Spent",
            Buttons(),
            Row(12, Button("Cure", ButtonKind.Secondary, ButtonSize.Small), Button("Cancel", ButtonKind.Ghost, ButtonSize.Small), Button("Confirm respec", ButtonKind.Primary, ButtonSize.Small))));
        left.Children.Add(Section(560, "Chips", chips));
        left.Children.Add(Section(560, "Stepper: was, −, value, +, +5, change", steppers));

        var right = new StackPanel { Spacing = 22 };
        right.Children.Add(Section(300, "Bars and Wounds", bars));
        right.Children.Add(Section(300, "Before and after", changes));
        right.Children.Add(Section(260, "Dividers", dividers));
        right.Children.Add(Section(330, "Medallions and portrait", medallions));

        // M7.5 chrome: one tab style, one segmented toggle, the themed scroll bar and the map's zoom stack
        var scrolled = new StackPanel { Spacing = 4 };
        foreach (var r in new[] { "Heal I", "Heal II", "Slowed I", "Slowed II", "Marked I", "Marked II", "Pushed I", "Pushed II" }) scrolled.Children.Add(CardUi.Text(r, 15, 20));
        var chrome = new StackPanel { Spacing = 22 };
        chrome.Children.Add(Section(300, "Tabs: one panel, several views", Patterns.Tabs([("Isolde", "8"), ("Brann", "9"), ("Kess", "9")], 0)));
        chrome.Children.Add(Section(300, "Toggle: one of two or three", Patterns.Seg(["Tier I", "Tier II", "Tier III"], 1)));
        chrome.Children.Add(Section(300, "Scroll bar",
            new Border { BorderBrush = Res("Rule"), BorderThickness = new Thickness(1), Height = 110, Width = 200, HorizontalAlignment = HorizontalAlignment.Left,
                Child = new ScrollViewer { Content = scrolled, Padding = new Thickness(8, 4), VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Visible } }));
        chrome.Children.Add(Section(300, "Map zoom: bottom right", BzMapButton.ZoomStack(() => { }, () => { }, () => { }, "Centre on the party (C)").With(x => x.HorizontalAlignment = HorizontalAlignment.Left)));

        Background = Res("Table");
        Content = new BzFrame
        {
            Level = 2, Margin = new Thickness(40, 36), Padding = new Thickness(28, 24), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 50, Children = { left, right, chrome } },
        };
    }

    private static Control StepperRow(string name, string voice, int value, int was, int min, int max) =>
        HeroParts.AttributeRow(new RespecAttributeModel(name, voice, value, min, max, was), null, out _);
}
