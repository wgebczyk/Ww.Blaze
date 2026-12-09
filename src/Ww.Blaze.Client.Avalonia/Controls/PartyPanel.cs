using Avalonia;
using Avalonia.Controls;

using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The party on the Room combat screen (board P2Room, "Party"): one paper panel, 240 px wide, with a header and a row per hero, and thin diamond rules between them.
/// A row is the hero's letter chip (the one acting solid lapis with a gilt glow and a gilt arrow at the left), name with Wound pips, class and HP numbers, a thin HP bar and the statuses.
/// </summary>
public sealed class BzPartyPanel : UserControl
{
    public const double PanelWidth = 240;

    private static Color C(string hex) => Color.Parse(hex);
    private static IBrush B(string hex, double a = 1) => new SolidColorBrush(C(hex), a);
    private static FontFamily Title => (FontFamily)Application.Current!.FindResource("BzTitleFont")!;

    public BzPartyPanel(PartyRailModel m)
    {
        Width = PanelWidth;
        var rows = new StackPanel { Spacing = 12 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(20, 0, 0, 2) };
        head.Children.Add(new TextBlock { Text = "PARTY", FontFamily = Title, FontWeight = FontWeight.Bold, FontSize = 14, LetterSpacing = 1, Foreground = B(Palette.Hex.Ink), VerticalAlignment = VerticalAlignment.Bottom });
        head.Children.Add(new TextBlock { Text = $"{m.Heroes.Count} heroes · level {m.PartyLevel}", FontSize = 13, FontStyle = FontStyle.Italic, Foreground = B(Palette.Hex.InkSoft), VerticalAlignment = VerticalAlignment.Bottom });
        rows.Children.Add(head);

        for (int i = 0; i < m.Heroes.Count; i++)
        {
            if (i > 0) rows.Children.Add(Rule());
            rows.Children.Add(Row(m.Heroes[i]));
        }

        Content = new Border
        {
            Background = B(Palette.Hex.Paper), BorderBrush = B(Palette.Hex.Ink), BorderThickness = new Thickness(0, 1),
            Padding = new Thickness(20, 16, 18, 18),
            BoxShadow = BoxShadows.Parse("inset 0 3 0 -2 #efe3c6, inset 0 -3 0 -2 #efe3c6, inset 0 0 40 0 #40783E1E, 0 6 18 0 #593C2814"),
            Child = rows,
        };
    }

    /// <summary>Thin line, diamond, thin line, in from the chip column (the board's divider between two heroes).</summary>
    private static Control Rule()
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 6, Margin = new Thickness(58, 0, 0, 0) };
        g.Children.Add(new Border { Height = 1, Background = B(Palette.Hex.Hairline), VerticalAlignment = VerticalAlignment.Center });
        var d = new global::Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M5 0 L10 5 L5 10 L0 5 Z"), Fill = B(Palette.Hex.InkSoft), Width = 8, Height = 8, Stretch = Stretch.Uniform };
        Grid.SetColumn(d, 1);
        g.Children.Add(d);
        var l = new Border { Height = 1, Background = B(Palette.Hex.Hairline), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(l, 2);
        g.Children.Add(l);
        return g;
    }

    private static Control Chip(HeroTileModel h)
    {
        var letter = h.Name.Length > 0 ? char.ToUpperInvariant(h.Name[0]).ToString() : "?";
        var tint = Pigments.For(h.PortraitColour);
        var inner = new Border
        {
            Width = 46, Height = 46, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(h.IsActive ? 1.2 : 1.5),
            // the same pigment and look as the hero's token on the board: solid tint when acting, paper with a tinted rim otherwise
            Background = h.IsActive ? new SolidColorBrush(tint) : B(Palette.Hex.Paper),
            BorderBrush = h.IsActive ? B(Palette.Hex.Ink) : new SolidColorBrush(Color.FromArgb(153, tint.R, tint.G, tint.B)),
            BoxShadow = BoxShadows.Parse(h.IsActive ? "inset 0 0 0 3 #00000000, inset 0 0 0 4 #efe3c6" : "none"),
            Opacity = h.IsDown ? .5 : 1,
            Child = new TextBlock
            {
                Text = letter, FontFamily = Title, FontWeight = FontWeight.Bold, FontSize = 23, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Foreground = B(h.IsActive ? Palette.Hex.Ink : Palette.Hex.InkSoft),   // dark ink on the solid tint, as on the board token
            },
        };
        return new Border
        {
            CornerRadius = new CornerRadius(9), VerticalAlignment = VerticalAlignment.Top, Child = inner,
            BoxShadow = BoxShadows.Parse(h.IsActive ? "0 0 0 2 #efe3c6, 0 0 0 3.5 #a8801f, 0 0 12 0 #B3C99628" : "0 0 0 3 #eadcbc"),
        };
    }

    private static Control Row(HeroTileModel h)
    {
        var name = new TextBlock { Text = h.Name, FontFamily = Title, FontWeight = FontWeight.Bold, FontSize = 17, LineHeight = 21, Foreground = B(h.IsActive ? Palette.Hex.GiltInk : Palette.Hex.Ink), TextTrimming = TextTrimming.CharacterEllipsis };
        var pips = new BzWoundPip { Total = 3, Filled = h.Wounds, VerticalAlignment = VerticalAlignment.Center };
        var line1 = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
        line1.Children.Add(name);
        Grid.SetColumn(pips, 1);
        line1.Children.Add(pips);

        var cls = new TextBlock { Text = h.ClassName, FontSize = 13, LineHeight = 15, FontStyle = FontStyle.Italic, Foreground = B(Palette.Hex.InkSoft), VerticalAlignment = VerticalAlignment.Center };
        var hp = new TextBlock { FontSize = 13, LineHeight = 15, VerticalAlignment = VerticalAlignment.Center };
        if (h.IsDown) hp.Inlines!.Add(new global::Avalonia.Controls.Documents.Run("Down") { FontWeight = FontWeight.Bold, Foreground = B(Palette.Hex.Rubric) });
        else
        {
            hp.Inlines!.Add(new global::Avalonia.Controls.Documents.Run(h.Hp.ToString()) { FontWeight = FontWeight.Bold, Foreground = B(Palette.Hex.Ink) });
            hp.Inlines.Add(new global::Avalonia.Controls.Documents.Run(" / " + h.MaxHp) { Foreground = B(Palette.Hex.InkSoft) });
        }
        var line2 = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
        line2.Children.Add(cls);
        Grid.SetColumn(hp, 1);
        line2.Children.Add(hp);

        var info = new StackPanel { Spacing = 3, Margin = new Thickness(0, 1, 0, 0) };
        info.Children.Add(line1);
        info.Children.Add(line2);
        info.Children.Add(new BzBar { Fraction = h.IsDown ? 0 : h.HpFraction, Height = 5 });
        if (h.Statuses.Count > 0) info.Children.Add(new BzStatusRow { Statuses = h.Statuses, Margin = new Thickness(0, 2, 0, 0) });

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12 };
        row.Children.Add(Chip(h));
        Grid.SetColumn(info, 1);
        row.Children.Add(info);
        if (h.IsActive)
            row.Children.Add(new global::Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse("M1 1 L11 7 L1 13 Z"), Fill = B(Palette.Hex.Gilt), Stroke = B(Palette.Hex.GiltInk), StrokeThickness = 1, Width = 12, Height = 14,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-15, 16, 0, 0),
            });
        return row;
    }
}
