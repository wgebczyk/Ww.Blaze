using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Gallery;

/// <summary>Gallery for M1.5: the kit of the DSKit board (buttons, chips, bars and pips, dividers, medallions, portrait, stepper).
/// Sample text is made up, as on the board. Status icons come with M1.6.</summary>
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

    private static BzButton Button(string text, ButtonKind kind, ButtonSize size = ButtonSize.Normal, bool enabled = true) =>
        new() { Content = text, Kind = kind, Size = size, IsEnabled = enabled };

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
        foreach (var f in new[] { 0.8, 0.45, 0.15 })
            bars.Children.Add(new BzBar { Fraction = f, Width = 200, HorizontalAlignment = HorizontalAlignment.Left });
        bars.Children.Add(new BzPips { Total = 5, Filled = 3, Shape = PipShape.Diamond, HorizontalAlignment = HorizontalAlignment.Left });
        bars.Children.Add(new BzPips { Total = 3, Filled = 2, Shape = PipShape.Drop, HorizontalAlignment = HorizontalAlignment.Left });

        var dividers = new StackPanel { Spacing = 14, Width = 240 };
        dividers.Children.Add(new BzDivider());
        dividers.Children.Add(new BzDivider { StyleKind = DividerStyle.Ornate });

        Geometry Icon(string d) => Geometry.Parse(d);
        var medallions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        medallions.Children.Add(new BzMedallion { Diameter = 36, Icon = Icon("M3 20 H21 M5 20 V11 M9 20 V11 M15 20 V11 M19 20 V11 M3 11 L12 4 L21 11 Z") });
        medallions.Children.Add(new BzMedallion { Diameter = 48, Icon = Icon("M4 9 H17 C17 12 15 13 13 13 V16 H16 V19 H6 V16 H9 V13 C6 13 4 11 4 9 Z M17 9 H21") });
        medallions.Children.Add(new BzMedallion { Diameter = 64, Icon = Icon("M6 21 V4 M6 5 H18 L15 9 L18 13 H6") });
        medallions.Children.Add(new BzPortrait());

        var stepper = new BzFrame { Level = 1, Width = 260, Padding = new Thickness(12, 6), Content = StepperRow() };

        var left = new StackPanel { Spacing = 22 };
        left.Children.Add(Section(640, "Buttons: cut corners",
            Row(12, Button("Enter level 5", ButtonKind.Primary), Button("Go to town first", ButtonKind.Secondary), Button("Abandon", ButtonKind.Danger), Button("Locked", ButtonKind.Secondary, enabled: false)),
            Row(12, Button("Cure", ButtonKind.Secondary, ButtonSize.Small), Button("Cancel", ButtonKind.Ghost, ButtonSize.Small), Button("Confirm respec", ButtonKind.Primary, ButtonSize.Small))));
        left.Children.Add(Section(420, "Chips", chips));
        left.Children.Add(Section(260, "Level 1: stepper, row", stepper));

        var right = new StackPanel { Spacing = 22 };
        right.Children.Add(Section(260, "Bars and pips", bars));
        right.Children.Add(Section(260, "Dividers", dividers));
        right.Children.Add(Section(330, "Medallions and portrait", medallions));

        Background = Res("Table");
        Content = new BzFrame
        {
            Level = 2, Margin = new Thickness(40, 36), Padding = new Thickness(28, 24), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 70, Children = { left, right } },
        };
    }

    private static Control StepperRow()
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        g.Children.Add(new TextBlock { Text = "Might", VerticalAlignment = VerticalAlignment.Center, Foreground = Res("InkSoft") });
        var s = new BzStepper { Value = 12, Maximum = 18, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(s, 1);
        g.Children.Add(s);
        return g;
    }
}
