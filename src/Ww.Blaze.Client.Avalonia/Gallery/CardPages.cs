using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Gallery;

internal static class PageParts
{
    public static Control Col(string title, string note, double width, Control card)
    {
        var p = new StackPanel { Spacing = 8, Width = width, Margin = new Thickness(0, 0, 40, 24) };
        p.Children.Add(new TextBlock { Text = title, Classes = { "heading" }, FontSize = 23, LineHeight = 29 });
        p.Children.Add(new TextBlock { Text = note, Classes = { "voice" }, FontStyle = FontStyle.Normal, Foreground = (IBrush)Application.Current!.FindResource("BzTextSoftBrush")!, TextWrapping = TextWrapping.Wrap, MinHeight = 60 });
        card.HorizontalAlignment = HorizontalAlignment.Left;
        p.Children.Add(card);
        return p;
    }

    public static UserControl Page(Control content) => new() { Background = (IBrush)Application.Current!.FindResource("BzGroundBrush")!, Content = new Border { Padding = new Thickness(48, 40), Child = content } };
}

/// <summary>M1.10 gallery: hover, hold and pinned states of the creature card (CreatureCardStates).</summary>
public static class CreatureCardStatesPage
{
    public static UserControl Create()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0 };
        row.Children.Add(PageParts.Col("1 Hover", "A small card with the numbers needed at a glance. A thin bar fills while the pointer rests.", 280, new BzCreatureCard(MockCards.Creature(CreatureTier.Regular, CardView.Compact))));
        row.Children.Add(PageParts.Col("2 Hold for 2.5 s", "The card grows in place and adds powers and the threat to your party.", 380, new BzCreatureCard(MockCards.Creature(CreatureTier.Regular))));
        row.Children.Add(PageParts.Col("3 Pinned", "The pin keeps the card on screen without hovering. It docks in a tray beside the grid.", 380, new BzCreatureCard(MockCards.Creature(CreatureTier.Regular, pinned: true))));
        return PageParts.Page(row);
    }
}

/// <summary>M1.10 gallery: the four tiers, compact and expanded (CreatureCardTiers).</summary>
public static class CreatureCardTiersPage
{
    private static readonly (CreatureTier Tier, string Title, string Note)[] Tiers =
    [
        (CreatureTier.Regular, "Regular", "The rank and file. Plain frame, red token."),
        (CreatureTier.Elite, "Elite", "One per encounter. Violet frame, 1 pip, bloodied tick on the HP bar."),
        (CreatureTier.LevelBoss, "Level boss", "Ends the level. Gold frame, bigger token, 2 pips. Acts twice, cannot be dominated."),
        (CreatureTier.FinalBoss, "Final boss", "Last fight of a dungeon. Double crimson frame with glow, 3 pips. Cannot be stunned or dominated."),
    ];

    public static UserControl Create()
    {
        var compact = new StackPanel { Orientation = Orientation.Horizontal };
        var expanded = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (tier, title, note) in Tiers)
        {
            compact.Children.Add(PageParts.Col(title, note, 380, new BzCreatureCard(MockCards.Creature(tier, CardView.Compact))));
            expanded.Children.Add(PageParts.Col(title, "", 380, new BzCreatureCard(MockCards.Creature(tier))));
        }
        return PageParts.Page(new StackPanel { Children = { compact, expanded } });
    }
}

/// <summary>M1.10 gallery: the pinned tray with folded strips and an expanded pinned card (CreatureCardContext).</summary>
public static class PinnedTrayPage
{
    public static UserControl Create()
    {
        var tray = new StackPanel { Spacing = 6, Margin = new Thickness(25, 0, 0, 0) };
        foreach (var s in MockCards.Strips) tray.Children.Add(new BzCardStrip(s));
        tray.Children.Add(new BzCreatureCard(MockCards.Creature(CreatureTier.Regular, pinned: true)));

        var panel = new Border
        {
            Width = 470, Padding = new Thickness(16), CornerRadius = new CornerRadius(10),
            Background = (IBrush)Application.Current!.FindResource("BzPanelBrush")!, BorderBrush = (IBrush)Application.Current!.FindResource("BzLineBrush")!, BorderThickness = new Thickness(1),
            Child = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    new TextBlock { Text = "PINNED CARDS", Classes = { "caption" } },
                    new TextBlock { Text = "Older pins fold to a strip. Click a strip to open it.", FontSize = 14, LineHeight = 18, Foreground = (IBrush)Application.Current!.FindResource("BzTextSoftBrush")! },
                    tray,
                },
            },
        };
        return PageParts.Page(panel);
    }
}

/// <summary>M1.10 gallery: five power cards, compact and expanded (PowerCards).</summary>
public static class PowerCardsPage
{
    public static UserControl Create()
    {
        var compact = new StackPanel { Orientation = Orientation.Horizontal };
        var expanded = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var key in MockCards.PowerKeys)
        {
            compact.Children.Add(PageParts.Col(key == "withering" ? "Hover" : "", key == "withering" ? "Same behaviour as the creature card. The top edge takes the archetype tint, green or red for race auras." : "", 300, new BzPowerCard(MockCards.Power(key, CardView.Compact))));
            expanded.Children.Add(PageParts.Col(key == "withering" ? "Expanded" : "", key == "withering" ? "Numbers, effect, sockets and pricing. Passives have no sockets." : "", 360, new BzPowerCard(MockCards.Power(key))));
        }
        return PageParts.Page(new StackPanel { Children = { compact, expanded } });
    }
}
