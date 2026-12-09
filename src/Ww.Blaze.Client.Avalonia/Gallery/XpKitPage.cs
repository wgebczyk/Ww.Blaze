using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Gallery;

/// <summary>The XP kit page, after the boards <c>XpKit</c> and <c>XpHeroSheet</c> (the numbers are the boards' made-up ones).</summary>
public static class XpKitPage
{
    private static Control Labelled(string label, Control c) => new StackPanel { Spacing = 6, Children = { CardUi.Caps(label), c } };

    private static Control Row(params Control[] items)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 26 };
        row.Children.AddRange(items);
        return row;
    }

    private static Control Block(string caption, SheetXpModel m) => new BzFrame
    {
        Level = 2, Width = 372, Padding = new Thickness(18, 14), VerticalAlignment = VerticalAlignment.Top,
        Content = new StackPanel { Spacing = 10, Children = { CardUi.Caps(caption), new BzXpBlock(m, null) } },
    };

    public static Control Create()
    {
        XpBarModel[] states =
        [
            new(7, 340, 600, "260 to level 8"), new(7, 600, 600, "level-up waiting"), new(25, 0, 0, "no further XP"), new(1, 0, 100, "100 to level 2"),
        ];
        var page = new StackPanel { Spacing = 22, Margin = new Thickness(30, 24) };
        page.Children.Add(CardUi.KitHeading("Kit · XP"));
        foreach (var (size, width) in new[] { (XpBarSize.L, 300.0), (XpBarSize.M, 270.0), (XpBarSize.S, 240.0) })
            page.Children.Add(Labelled($"Size {size}: normal, ready, max level, empty", Row([.. states.Select(s => XpKit.Bar(s, size, width))])));
        page.Children.Add(Row(
            Labelled("Gain this floor", XpKit.Bar(new(7, 470, 600, "+210 this floor", Gain: 210), XpBarSize.M, 300)),
            Labelled("Several levels at once", XpKit.Bar(new(8, 150, 700, "Level 6 → 8", Gain: 150, FromLevel: 6), XpBarSize.M, 340))));
        page.Children.Add(Row(
            Labelled("Too strong", Row(XpKit.Chip(XpRateKind.Strong), XpKit.Coin(XpRateKind.Strong), XpKit.Coin(XpRateKind.Strong, 55))),
            Labelled("Too weak", Row(XpKit.Chip(XpRateKind.Weak), XpKit.Coin(XpRateKind.Weak), XpKit.Coin(XpRateKind.Weak, 55))),
            Labelled("Full: no chip", Row(CardUi.Text("full rate", 14, 19, null, global::Avalonia.Media.FontWeight.Bold), XpKit.Coin(XpRateKind.Full, 55)))));
        page.Children.Add(Labelled("Tooltips", Row(XpKit.Tooltip(XpRateKind.Strong, 40), XpKit.Tooltip(XpRateKind.Weak, 60))));
        page.Children.Add(Row(
            Labelled("Warning icon", XpKit.WarningIcon(new(8, [new("Brann", 11, XpRateKind.Strong, 40)]))),
            Labelled("Its list", XpKit.CutsTooltip(new(8, [new("Brann", 11, XpRateKind.Strong, 40), new("Kess", 5, XpRateKind.Weak, 60)]))),
            Labelled("Under a kill", new Border { Width = 300, Child = XpKit.LogLine(new("+18 XP · Brann +7", XpRateKind.Strong)) }),
            Labelled("End of a fight", new Border { Width = 300, Child = XpKit.LogLine(new("+30 XP · Brann +12", XpRateKind.Strong, "Brann too strong, about 40%", "Fight won")) })));
        page.Children.Add(Row(
            Block("Mid level", new(new(10, 640, 1100, "", Gain: 120), XpRateKind.Full, 100, null, null, null, null)),
            Block("Level-up waiting", new(new(10, 1100, 1100, "level-up waiting"), XpRateKind.Strong, 40, "Level 11 is waiting. It is applied on the level result screen, with 3 points to spend.", null, null, null)),
            Block("Max level", new(new(25, 0, 0, ""), XpRateKind.Full, 100, null, null, null, null))));
        page.Children.Add(Row(
            Block("Points to spend", new(new(6, 0, 550, ""), XpRateKind.Weak, 60, null, "9 attribute points to spend", null, null)),
            Block("Spending", new(new(6, 0, 550, ""), XpRateKind.Weak, 60, null, "7 attribute points to spend", null,
                [new("Might", 7, 2, 1), new("Agility", 5, 0, 1), new("Mind", 5, 0, 1)]))));
        return page;
    }
}
