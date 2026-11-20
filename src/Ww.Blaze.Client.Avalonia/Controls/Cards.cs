using ShapePath = Avalonia.Controls.Shapes.Path;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia;
using Avalonia.Controls;

using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

internal static class CardUi
{
    public static IBrush Hex(string hex) => new SolidColorBrush(Color.Parse(hex));
    public static IBrush Res(string name) => ShellRes.Brush(name);

    public static TextBlock Text(string text, double size, double line, IBrush? brush = null, FontWeight weight = FontWeight.Normal,
        FontStyle style = FontStyle.Normal, bool title = false, double spacing = 0, bool wrap = false)
    {
        var t = new TextBlock { Text = text, FontSize = size, LineHeight = line, FontWeight = weight, FontStyle = style, LetterSpacing = spacing, Foreground = brush ?? Res("Text") };
        if (title) t.FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!;
        if (wrap) t.TextWrapping = TextWrapping.Wrap;
        return t;
    }

    public static TextBlock Caps(string text, double size = 13, string colour = "TextSoft", double spacing = 1.04, string? hex = null) =>
        Text(text.ToUpperInvariant(), size, size + 3, hex is null ? Res(colour) : Hex(hex), FontWeight.Bold, spacing: spacing);

    /// <summary>One-stroke icon on a 24 px grid scaled to <paramref name="px"/>; stroke width scales with it, as in the SVG.</summary>
    public static Control Icon(string path, double px, IBrush stroke, double strokeWidth = 1.8, IBrush? fill = null, double grid = 24) => new Viewbox
    {
        Width = px, Height = px,
        Child = new ShapePath
        {
            Width = grid, Height = grid, Data = Geometry.Parse(path), Stroke = stroke, StrokeThickness = strokeWidth, Fill = fill,
            StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round,
        },
    };

    public static (string Border, string Colour) TagColours(TagKind k, string boss = "#a77fd6", string bossText = "#c9aaf0") => k switch
    {
        TagKind.Encounter => ("#e8833a", "#f2b27a"),
        TagKind.Boss => (boss, bossText),
        TagKind.AllyAura => ("#7fc9a0", "#7fc9a0"),
        TagKind.EnemyAura => ("#e0604f", "#f0a79a"),
        _ => ("#4a4136", "#b3a690"),
    };

    public static Border Tag(CardTag t, string boss = "#a77fd6", string bossText = "#c9aaf0")
    {
        var (b, c) = TagColours(t.Kind, boss, bossText);
        return new Border { BorderBrush = Hex(b), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 0), Child = Text(t.Text, 12, 16, Hex(c)) };
    }

    public static Border Pin(bool pinned) => new()
    {
        Width = 32, Height = 32, CornerRadius = new CornerRadius(8), VerticalAlignment = VerticalAlignment.Top,
        Background = pinned ? new SolidColorBrush(Color.Parse("#e8833a"), 0.16) : null,
        Child = new Grid
        {
            Children =
            {
                Icon("M9 3 H15 L14 9 L18 13 H6 L10 9 Z M12 13 V21", 18, pinned ? Res("Ember") : Res("Dim"), 1.8, pinned ? Res("Ember") : null),
            },
        },
    };

    /// <summary>The "hold to expand" line: a 4 px wait bar and a caption row.</summary>
    public static Control HoldHint(double wait, Control right) => new StackPanel
    {
        Spacing = 6,
        Children =
        {
            new Border
            {
                Height = 4, CornerRadius = new CornerRadius(2), Background = Res("Hairline"), ClipToBounds = true,
                Child = new Border { Height = 4, Background = Res("Ember"), HorizontalAlignment = HorizontalAlignment.Left, Width = 252 * Math.Clamp(wait, 0, 1) },
            },
            new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children = { Text("Hold to expand", 13, 16, Res("TextSoft")), Place(right, 1) },
            },
        },
    };

    public static T Place<T>(T c, int column) where T : Control { Grid.SetColumn(c, column); return c; }

    /// <summary>A rounded box with a dashed outline (Avalonia borders cannot be dashed).</summary>
    public static Control Dashed(Control content, IBrush stroke, IBrush? fill, double radius)
    {
        var g = new Grid();
        g.Children.Add(new Rectangle { RadiusX = radius, RadiusY = radius, Fill = fill, Stroke = stroke, StrokeThickness = 1, StrokeDashArray = [3, 3] });
        g.Children.Add(content);
        return g;
    }
}

/// <summary>The creature card (CreatureCard, CreatureCardTiers boards), built as the canvas shows it today (decision D4): compact on
/// hover, expanded after a hold, pinned. Four tiers differ in frame, header tint, token size, badge, HP bar and the power block.</summary>
public sealed class BzCreatureCard : UserControl
{
    private sealed record Tier(string Badge, string Pips, string HeadBg, string HeadBorder, string TokBg, string TokBorder, double TokBorderW,
        string? TokRing, double TokSize, double NameSize, double FrameW, string Frame, bool Double, bool Glow, double HpH, int[] Markers,
        string PTitle, string PTitleColour, string PRowBg, string PRowBorder, string PTile, string PIcon, string BadgeBg);

    private static readonly Dictionary<CreatureTier, Tier> Tiers = new()
    {
        [CreatureTier.Regular] = new("", "", "#2a1714", "#6b2a22", "#8c2f26", "#e0604f", 2, null, 48, 23, 1, "#4a4136", false, false, 12, [], "Powers", "#b3a690", "#242019", "#3a332a", "#4a4136", "#efe6d6", ""),
        [CreatureTier.Elite] = new("Elite", "◆", "#2a2038", "#a77fd6", "#4a3470", "#a77fd6", 2, null, 52, 24, 2, "#a77fd6", false, false, 14, [50], "Elite powers", "#a77fd6", "#221a2e", "#4a3a66", "#a77fd6", "#c9aaf0", "#a77fd6"),
        [CreatureTier.LevelBoss] = new("Level boss", "◆◆", "#3a2c10", "#e2b857", "#7a5214", "#e2b857", 3, "#e2b857", 56, 25, 2, "#e2b857", false, false, 16, [50], "Boss powers", "#e2b857", "#2e2614", "#6b5520", "#e2b857", "#e2b857", "#e2b857"),
        [CreatureTier.FinalBoss] = new("Final boss", "◆◆◆", "#45160f", "#e0604f", "#b0332a", "#e2b857", 3, "#e0604f", 64, 27, 4, "#e0604f", true, true, 18, [33, 66], "Final boss powers", "#e0604f", "#2e1512", "#7a2a22", "#e0604f", "#f08a7a", "#e0604f"),
    };

    private const string Skull = "M12 3 C7 3 5 7 5 10 C5 13 7 14 8 15 V19 H16 V15 C17 14 19 13 19 10 C19 7 17 3 12 3 Z M9.5 11 H9.6 M14.5 11 H14.6";

    public BzCreatureCard(CreatureCardModel m)
    {
        Model = m;
        var t = Tiers[m.Tier];
        var expanded = m.View == CardView.Expanded;
        Width = expanded ? 380 : 280;

        // Header.
        var token = new Border
        {
            Width = t.TokSize, Height = t.TokSize, CornerRadius = new CornerRadius(10), Background = CardUi.Hex(t.TokBg),
            BorderBrush = CardUi.Hex(t.TokBorder), BorderThickness = new Thickness(t.TokBorderW),
            Child = CardUi.Icon(Skull, 28, CardUi.Res("Text"), 2), VerticalAlignment = VerticalAlignment.Center,
        };
        if (t.TokRing is not null)
            token.BoxShadow = BoxShadows.Parse($"0 0 0 2 #14110f, 0 0 0 {(t.Double ? 4 : 3)} {t.TokRing}");

        var titleBlock = new StackPanel();
        if (t.Badge != "")
        {
            var badge = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            badge.Children.Add(CardUi.Text(t.Badge.ToUpperInvariant(), 12, 17, CardUi.Res("Ground"), FontWeight.Bold, spacing: 1.2));
            for (var i = 0; i < t.Pips.Length; i++)
                badge.Children.Add(new Polygon { Width = 8, Height = 8, Fill = CardUi.Res("Ground"), VerticalAlignment = VerticalAlignment.Center, Points = [new Point(4, 0), new Point(8, 4), new Point(4, 8), new Point(0, 4)] });
            titleBlock.Children.Add(new Border { Background = CardUi.Hex(t.BadgeBg), CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 0), Margin = new Thickness(0, 0, 0, 3), HorizontalAlignment = HorizontalAlignment.Left, Child = badge });
        }
        titleBlock.Children.Add(CardUi.Text(m.Name, t.NameSize, t.NameSize + 3, null, FontWeight.Bold, title: true, wrap: true));
        titleBlock.Children.Add(CardUi.Text(m.Subtitle, 14, 18, CardUi.Hex("#d2c3ab")));

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12, Margin = new Thickness(0) };
        header.Children.Add(token);
        header.Children.Add(CardUi.Place(titleBlock, 1));
        titleBlock.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(CardUi.Place(CardUi.Pin(m.Pinned), 2));
        var headerBox = new Border
        {
            Padding = new Thickness(14, 12), Background = CardUi.Hex(t.HeadBg), BorderBrush = CardUi.Hex(t.HeadBorder), BorderThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(10, 10, 0, 0), Child = header,
        };

        // Body.
        var body = new StackPanel { Spacing = 12, Margin = new Thickness(14) };
        body.Children.Add(HpBlock(m, t));
        body.Children.Add(StatGrid(m));
        var traits = new WrapPanel { };
        foreach (var tr in m.Traits)
        {
            var pill = new Border
            {
                Background = CardUi.Res("Raised"), BorderBrush = CardUi.Res("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 2),
                Margin = new Thickness(0, 0, 6, 6),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 6,
                    Children =
                    {
                        CardUi.Text(tr.Name, 14, 20),
                        CardUi.Text(tr.Value, 14, 20, CardUi.Res("Ember"), FontWeight.Bold),
                    },
                },
            };
            traits.Children.Add(pill);
        }
        var traitBlock = new StackPanel { Spacing = 6 };
        if (expanded) traitBlock.Children.Add(CardUi.Caps("Traits"));
        traitBlock.Children.Add(traits);
        body.Children.Add(traitBlock);

        if (!expanded)
            body.Children.Add(CardUi.HoldHint(m.Wait, CardUi.Icon("M3 5 L7 9 L11 5", 14, CardUi.Res("Dim"), 1.8, null, 14)));
        else
        {
            var attacks = new StackPanel { Spacing = 8 };
            attacks.Children.Add(CardUi.Caps("Attacks"));
            foreach (var a in m.Attacks) attacks.Children.Add(AbilityRow(a, t, false));
            body.Children.Add(attacks);

            var powers = new StackPanel { Spacing = 8 };
            powers.Children.Add(CardUi.Caps(t.PTitle, 13, hex: t.PTitleColour));
            foreach (var p in m.Powers) powers.Children.Add(AbilityRow(p, t, true));
            body.Children.Add(powers);

            body.Children.Add(Threat(m));
            body.Children.Add(CardUi.Text("Effects: none", 14, 18, CardUi.Res("TextSoft")));
        }

        // Frame.
        var inner = new StackPanel { Children = { headerBox, body } };
        Control framed;
        if (m.Pinned)
            framed = new Border { Background = CardUi.Res("Panel"), BorderBrush = CardUi.Res("Ember"), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(12), Child = inner };
        else if (t.Double)
        {
            // CSS "4px double": two 1.33 px lines with a gap.
            var line = CardUi.Hex(t.Frame);
            framed = new Border
            {
                Background = CardUi.Res("Panel"), BorderBrush = line, BorderThickness = new Thickness(1.4), CornerRadius = new CornerRadius(12),
                BoxShadow = BoxShadows.Parse("0 0 28 0 #66e0604f, 0 12 32 0 #8c000000"),
                Child = new Border { Margin = new Thickness(1.2), BorderBrush = line, BorderThickness = new Thickness(1.4), CornerRadius = new CornerRadius(10), Child = inner },
            };
        }
        else
            framed = new Border
            {
                Background = CardUi.Res("Panel"), BorderBrush = CardUi.Hex(t.Frame), BorderThickness = new Thickness(t.FrameW), CornerRadius = new CornerRadius(12),
                BoxShadow = BoxShadows.Parse("0 12 32 0 #8c000000"), Child = inner,
            };
        Content = framed;
    }

    public CreatureCardModel Model { get; }

    private static Control HpBlock(CreatureCardModel m, Tier t)
    {
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        top.Children.Add(CardUi.Caps("HP"));
        var hp = new TextBlock { VerticalAlignment = VerticalAlignment.Bottom };
        hp.Inlines!.Add(new Run($"{m.Hp} ") { FontSize = 22, FontWeight = FontWeight.Bold });
        hp.Inlines.Add(new Run($"/ {m.HpMax}") { FontSize = 16, FontWeight = FontWeight.Medium, Foreground = CardUi.Res("TextSoft") });
        top.Children.Add(CardUi.Place(hp, 1));

        var track = new Grid { Height = t.HpH };
        var bar = new Border { Height = t.HpH, CornerRadius = new CornerRadius(6), Background = CardUi.Res("Hairline"), ClipToBounds = true };
        var fill = new Grid();
        fill.ColumnDefinitions = new ColumnDefinitions($"{Math.Max(0.0001, (double)m.Hp / m.HpMax)}*,{Math.Max(0.0001, 1 - (double)m.Hp / m.HpMax)}*");
        fill.Children.Add(new Border { Background = CardUi.Hex("#e2b857") });
        bar.Child = fill;
        track.Children.Add(bar);
        foreach (var mk in t.Markers)
        {
            var cols = new Grid { ColumnDefinitions = new ColumnDefinitions($"{mk}*,2,{100 - mk}*") };
            cols.Children.Add(CardUi.Place(new Border { Background = CardUi.Res("Ground") }, 1));
            track.Children.Add(cols);
        }
        return new StackPanel { Spacing = 6, Children = { top, track } };
    }

    private static Control StatGrid(CreatureCardModel m)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*"), ColumnSpacing = 6 };
        var items = new[] { ("AC", m.Ac), ("Fort", m.Fort), ("Ref", m.Ref), ("Will", m.Will), ("Spd", m.Speed) };
        for (var i = 0; i < items.Length; i++)
            g.Children.Add(CardUi.Place(new Border
            {
                Background = CardUi.Res("Raised"), CornerRadius = new CornerRadius(8), Padding = new Thickness(2, 6),
                Child = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        CardUi.Text(items[i].Item1.ToUpperInvariant(), 12, 14, CardUi.Res("TextSoft"), FontWeight.Bold, spacing: 0.72),
                        CardUi.Text(items[i].Item2.ToString(), 22, 26, null, FontWeight.Bold),
                    },
                },
            }, i));
        return g;
    }

    private static Control AbilityRow(CreatureAbility a, Tier t, bool power)
    {
        var special = power && t.PRowBg != "#242019";
        var tileBorder = power ? (special ? t.PTile : "#4a4136") : (a.Accent ? "#e8833a" : "#4a4136");
        var tileBg = power ? "#14110f" : (a.Accent ? "#2d2018" : "#242019");
        var iconColour = power ? (special ? t.PIcon : "#efe6d6") : (a.Accent ? "#e8833a" : "#efe6d6");
        var tile = new Border
        {
            Width = 36, Height = 36, CornerRadius = new CornerRadius(8), Background = CardUi.Hex(tileBg), BorderBrush = CardUi.Hex(tileBorder), BorderThickness = new Thickness(1),
            Child = CardUi.Icon(a.IconPath, 22, CardUi.Hex(iconColour), 1.8), VerticalAlignment = VerticalAlignment.Top,
        };
        var tags = new WrapPanel { Orientation = Orientation.Horizontal };
        tags.Children.Add(new TextBlock { Text = a.Name, FontSize = 17, LineHeight = 22, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
        foreach (var tg in a.Tags)
        {
            var b = CardUi.Tag(tg, t.PTile, t.PIcon);
            b.Margin = new Thickness(0, 0, 6, 0);
            tags.Children.Add(b);
        }
        var text = new StackPanel { Children = { tags, CardUi.Text(a.Text, 15, 20, CardUi.Hex("#d2c3ab"), wrap: true) } };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
        row.Children.Add(tile);
        row.Children.Add(CardUi.Place(text, 1));
        if (!power) return row;
        return new Border
        {
            Background = CardUi.Hex(special ? t.PRowBg : "#242019"), BorderBrush = CardUi.Hex(special ? t.PRowBorder : "#3a332a"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8), Padding = new Thickness(8), Child = row,
        };
    }

    private static Control Threat(CreatureCardModel m)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 8 };
        var heroes = new[] { ("B", "#e2b857"), ("I", "#6fb0d6"), ("K", "#7fc9a0"), ("O", "#e2b857") };
        for (var i = 0; i < 4; i++)
        {
            var hot = i == 1;
            g.Children.Add(CardUi.Place(new StackPanel
            {
                Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new Border
                    {
                        Width = 36, Height = 36, CornerRadius = new CornerRadius(8), Background = CardUi.Hex(heroes[i].Item2), BorderBrush = CardUi.Res("Text"), BorderThickness = new Thickness(2),
                        Child = CardUi.Text(heroes[i].Item1, 18, 22, CardUi.Res("Ground"), FontWeight.Bold).WithCentered(),
                    },
                    CardUi.Text($"{m.Threat[i]}%", 16, 20, hot ? CardUi.Res("Red") : null, FontWeight.Bold),
                },
            }, i));
        }
        return new StackPanel { Spacing = 8, Children = { CardUi.Caps("Basic attack hit chance against your party"), g } };
    }
}

internal static class CardExt
{
    public static TextBlock WithCentered(this TextBlock t)
    {
        t.HorizontalAlignment = HorizontalAlignment.Center;
        t.VerticalAlignment = VerticalAlignment.Center;
        t.TextAlignment = TextAlignment.Center;
        return t;
    }
}

/// <summary>The power card (PowerCard, PowerCards boards): archetype tint on the top edge, chips, numbers, effect, sockets and pricing.</summary>
public sealed class BzPowerCard : UserControl
{
    public BzPowerCard(PowerCardModel m)
    {
        Model = m;
        var expanded = m.View == CardView.Expanded;
        Width = expanded ? 360 : 300;
        var tint = CardUi.Hex(m.Tint);

        var icon = new Border
        {
            Width = 44, Height = 44, CornerRadius = new CornerRadius(10), Background = CardUi.Res("Ground"), BorderBrush = tint, BorderThickness = new Thickness(2),
            Child = CardUi.Icon(m.IconPath, 26, tint, 1.9),
        };
        var titles = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { CardUi.Text(m.Name, 22, 25, null, FontWeight.Bold, title: true), CardUi.Text(m.Subtitle, 14, 18, CardUi.Hex("#d2c3ab")) },
        };
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        header.Children.Add(icon);
        header.Children.Add(CardUi.Place(titles, 1));
        header.Children.Add(CardUi.Place(CardUi.Pin(m.Pinned), 2));
        var headerBox = new Border
        {
            Padding = new Thickness(14, 12), BorderBrush = CardUi.Res("Hairline"), BorderThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(8, 8, 0, 0), Child = header,
            Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.FromArgb(10, 255, 255, 255), 0), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) } },
        };

        var chips = new WrapPanel();
        foreach (var c in m.Chips)
        {
            var (b, col) = CardUi.TagColours(c.Kind);
            chips.Children.Add(new Border
            {
                BorderBrush = CardUi.Hex(b), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(9, 1), Margin = new Thickness(0, 0, 6, 6),
                Child = CardUi.Text(c.Text, 14, 20, CardUi.Hex(col)),
            });
        }
        var stats = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 6 };
        for (var i = 0; i < m.Stats.Count; i++)
            stats.Children.Add(CardUi.Place(new Border
            {
                Background = CardUi.Res("Raised"), CornerRadius = new CornerRadius(8), Padding = new Thickness(4, 6),
                Child = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        CardUi.Text(m.Stats[i].Label.ToUpperInvariant(), 12, 14, CardUi.Res("TextSoft"), FontWeight.Bold, spacing: 0.72),
                        CardUi.Text(m.Stats[i].Value, 20, 24, null, FontWeight.Bold, wrap: true).WithCentered(),
                    },
                },
            }, i));

        var body = new StackPanel { Spacing = 12, Margin = new Thickness(14) };
        body.Children.Add(chips);
        body.Children.Add(stats);
        body.Children.Add(CardUi.Text(m.Effect, 16, 22, null, wrap: true));

        if (expanded)
        {
            var sockets = new StackPanel { Spacing = 8 };
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            head.Children.Add(CardUi.Caps("Sockets", 13, "TextSoft", 1.04));
            head.Children.Add(CardUi.Place(CardUi.Text(m.SocketNote, 13, 16, CardUi.Res("TextSoft")), 1));
            sockets.Children.Add(head);
            foreach (var k in m.Sockets) sockets.Children.Add(SocketRow(k));
            body.Children.Add(sockets);
            body.Children.Add(new Border
            {
                BorderBrush = CardUi.Res("Hairline"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 10, 0, 0),
                Child = new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        CardUi.Caps("How it is priced"),
                        CardUi.Text(m.Pricing, 14, 18, CardUi.Res("TextSoft"), wrap: true),
                        CardUi.Text(m.Gained, 14, 18, CardUi.Res("TextSoft"), wrap: true),
                    },
                },
            });
        }
        else
        {
            var filled = m.Sockets.Count(s => s.Filled);
            body.Children.Add(CardUi.HoldHint(m.Wait, CardUi.Text(m.Sockets.Count > 0 ? $"{filled} of {m.Sockets.Count} sockets" : "no sockets", 13, 16, CardUi.Res("TextSoft"))));
        }

        var inner = new StackPanel { Children = { headerBox, body } };
        var cardBorder = new Border
        {
            Background = CardUi.Res("Panel"), CornerRadius = new CornerRadius(12),
            BorderBrush = m.Pinned ? CardUi.Res("Ember") : CardUi.Res("Line"),
            BorderThickness = m.Pinned ? new Thickness(2, 4, 2, 2) : new Thickness(1, 4, 1, 1),
            BoxShadow = m.Pinned ? default : BoxShadows.Parse("0 12 32 0 #8c000000"),
            Child = inner,
        };
        // The top edge takes the archetype tint (4 px), over the card's border.
        var top = new Border { Height = 4, Background = tint, CornerRadius = new CornerRadius(12, 12, 0, 0), VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        var host = new Grid { Children = { cardBorder, top } };
        Content = host;
    }

    public PowerCardModel Model { get; }

    private static Control SocketRow(SocketModel k)
    {
        var diamond = k.Filled
            ? CardUi.Icon("M7 0.5 L13.5 7 L7 13.5 L0.5 7 Z", 14, CardUi.Res("Cyan"), 1.4, CardUi.Res("Cyan"), 14)
            : CardUi.Icon("M7 1.6 L12.4 7 L7 12.4 L1.6 7 Z", 14, CardUi.Res("Faint"), 1.4, null, 14);
        var text = new TextBlock { FontSize = 15, LineHeight = 20, TextWrapping = TextWrapping.Wrap };
        text.Inlines!.Add(new Run(k.Name) { FontWeight = FontWeight.Bold });
        text.Inlines.Add(new Run(" " + k.Note) { Foreground = CardUi.Res("TextSoft") });
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10, Margin = new Thickness(10, 6), MinHeight = 28 };
        diamond.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(diamond);
        text.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(CardUi.Place(text, 1));
        if (k.Filled)
            return new Border { Background = CardUi.Res("Raised"), BorderBrush = CardUi.Res("Cyan"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), MinHeight = 40, Child = row };
        return CardUi.Dashed(row, CardUi.Res("Faint"), CardUi.Res("Panel"), 8);
    }
}

/// <summary>A pinned card folded to a strip (CreatureCardContext): colour edge, token, name and level, HP, chevron.</summary>
public sealed class BzCardStrip : UserControl
{
    public BzCardStrip(CardStripModel m)
    {
        Width = 380; Height = 44;
        var token = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(7), Background = CardUi.Hex("#8c2f26"), BorderBrush = CardUi.Hex(m.Edge), BorderThickness = new Thickness(2), VerticalAlignment = VerticalAlignment.Center };
        var names = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center,
            Children = { CardUi.Text(m.Name, 18, 22, null, FontWeight.Bold, title: true), CardUi.Text(m.Level, 14, 18, CardUi.Res("TextSoft")) },
        };
        var hp = new StackPanel
        {
            Width = 56, Spacing = 2, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                CardUi.Text(m.Hp.ToString(), 13, 14, CardUi.Res("Gold"), FontWeight.Bold).Right(),
                new Border { Height = 5, CornerRadius = new CornerRadius(3), Background = CardUi.Res("Hairline"), ClipToBounds = true, Child = new Border { Height = 5, Width = 56 * m.HpFraction, Background = CardUi.Res("Gold"), HorizontalAlignment = HorizontalAlignment.Left } },
            },
        };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 10, Margin = new Thickness(10, 0, 8, 0) };
        row.Children.Add(token);
        row.Children.Add(CardUi.Place(names, 1));
        row.Children.Add(CardUi.Place(hp, 2));
        var chevron = CardUi.Icon("M3 5 L7 9 L11 5", 14, CardUi.Res("Dim"), 1.8, null, 14);
        chevron.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(CardUi.Place(chevron, 3));
        Content = new Border
        {
            Background = CardUi.Hex(m.Background), BorderBrush = CardUi.Res("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Child = new Border { BorderBrush = CardUi.Hex(m.Edge), BorderThickness = new Thickness(3, 0, 0, 0), CornerRadius = new CornerRadius(8, 0, 0, 8), Margin = new Thickness(-1, -1, 0, -1), Child = row },
        };
        Cursor = new Cursor(StandardCursorType.Hand);
    }
}

internal static class CardExt2
{
    public static TextBlock Right(this TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Right; return t; }
}
