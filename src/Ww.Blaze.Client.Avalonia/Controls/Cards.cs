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
        var t = new TextBlock { Text = text, FontSize = size, LineHeight = line, FontWeight = weight, FontStyle = style, LetterSpacing = spacing, Foreground = brush ?? Res("Ink") };
        if (title) t.FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!;
        if (wrap) t.TextWrapping = TextWrapping.Wrap;
        return t;
    }

    /// <summary>Kit caption (.cap): 11 px bold caps, +.11 em.</summary>
    public static TextBlock Caps(string text, double size = 11, string colour = "InkSoft", double spacing = 1.2, string? hex = null) =>
        Text(text.ToUpperInvariant(), size, size + 3, hex is null ? Res(colour) : Hex(hex), FontWeight.Bold, spacing: spacing);

    /// <summary>Kit heading (.t-kit): Alegreya SC 15, +.08 em, rubric.</summary>
    public static TextBlock KitHeading(string text, string colour = "Rubric") =>
        Text(text.ToUpperInvariant(), 15, 20, Res(colour), FontWeight.Bold, title: true, spacing: 1.2);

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

    /// <summary>Chip colour by kind (kit .chip): encounter umber, boss gilt ink, ally verdigris, enemy rubric, otherwise ink soft.</summary>
    public static string ChipColour(TagKind k) => k switch
    {
        TagKind.Encounter => "Umber",
        TagKind.Boss => "GiltInk",
        TagKind.AllyAura => "Verdigris",
        TagKind.EnemyAura => "Rubric",
        _ => "InkSoft",
    };

    /// <summary>A chip: italic 14 with a rule underneath (kit .chip).</summary>
    public static Control Chip(string text, TagKind kind)
    {
        var brush = Res(ChipColour(kind));
        return new Border
        {
            BorderBrush = brush, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(2, 0),
            Child = Text(text, 14, 20, brush, style: FontStyle.Italic),
        };
    }

    /// <summary>The pin button: a ghost button with a pin icon; pinned fills the pin in gilt.</summary>
    public static Control Pin(bool pinned) => new Border
    {
        Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Top, Tag = "pin", Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand),
        Child = Icon("M9 3 H15 L14 9 L18 13 H6 L10 9 Z M12 13 V21", 18, pinned ? Res("GiltInk") : Res("InkSoft"), 1.6, pinned ? Res("Gilt") : null),
    };

    /// <summary>The "hold to expand" line: a 1 px wait line filling in gilt, and a caption row (kit .tip-wait).</summary>
    public static Control HoldHint(double wait, Control right) => new StackPanel
    {
        Spacing = 6,
        Children =
        {
            new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children = { Text("hold to expand", 13, 16, Res("InkSoft"), style: FontStyle.Italic), Place(right, 1) },
            },
            new Border
            {
                Height = 1, Background = new SolidColorBrush(Palette.Ink, 0.08), ClipToBounds = true,
                Child = new Border { Height = 1, Background = new SolidColorBrush(Palette.Gilt, 0.45), HorizontalAlignment = HorizontalAlignment.Left, Width = 250 * Math.Clamp(wait, 0, 1) },
            },
        },
    };

    public static T Place<T>(T c, int column) where T : Control { Grid.SetColumn(c, column); return c; }

    /// <summary>The tier caption and pips of a creature card (kit: caption, pips 0 to 3, frame state).</summary>
    public static Control TierLine(string caption, int pips, string colour)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(Caps(caption, 11, colour));
        for (var i = 0; i < pips; i++)
            row.Children.Add(new Polygon { Width = 9, Height = 9, Fill = Res(colour), VerticalAlignment = VerticalAlignment.Center, Points = [new Point(4.5, 0), new Point(9, 4.5), new Point(4.5, 9), new Point(0, 4.5)] });
        return row;
    }

    /// <summary>A small hero or creature token as the initiative bar draws them (hero: rounded square with a letter).</summary>
    public static Control HeroLetter(string letter, string tint, double size = 34) => new Border
    {
        Width = size, Height = size, CornerRadius = new CornerRadius(7), Background = Res("Paper"),
        BorderBrush = new SolidColorBrush(Color.Parse(tint), 0.7), BorderThickness = new Thickness(1.5),
        Child = Text(letter, size * 0.5, size * 0.6, Res("InkSoft"), FontWeight.Bold, title: true).WithCentered(),
    };
}

/// <summary>The creature card (kit "Cards"): a Level 2 paper frame. The tier shows three ways: a caption, pips (0 to 3) and the frame
/// state (regular and elite ink, level boss gilt, final boss rubric). Compact on hover, expanded after a hold, pinned.</summary>
public sealed class BzCreatureCard : UserControl
{
    private sealed record Tier(string Caption, int Pips, string CaptionColour, FrameState State, string Bar, double HpH, int[] Markers, string PowersTitle);

    private static readonly Dictionary<CreatureTier, Tier> Tiers = new()
    {
        [CreatureTier.Regular] = new("", 0, "InkSoft", FrameState.Normal, "Rubric", 12, [], "Powers"),
        [CreatureTier.Elite] = new("Elite", 1, "GiltInk", FrameState.Normal, "Rubric", 12, [50], "Elite powers"),
        [CreatureTier.LevelBoss] = new("Floor boss", 2, "GiltInk", FrameState.Current, "GiltInk", 12, [50], "Boss powers"),
        [CreatureTier.FinalBoss] = new("Final boss", 3, "Rubric", FrameState.Danger, "GiltInk", 12, [33, 66], "Final boss powers"),
    };

    public BzCreatureCard(CreatureCardModel m)
    {
        Model = m;
        ClipToBounds = false; // the frame's corner fleurons hang 6 px outside its edge
        var t = Tiers[m.Tier];
        var expanded = m.View == CardView.Expanded;
        Width = expanded ? 380 : 300;

        // Header: tier line, name, subtitle, known badge, pin.
        var titles = new StackPanel { Spacing = 1 };
        if (t.Caption != "" || m.Known)
        {
            var topRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            if (t.Caption != "") topRow.Children.Add(CardUi.TierLine(t.Caption, t.Pips, t.CaptionColour));
            if (m.Known) topRow.Children.Add(CardUi.Chip("Known", TagKind.AllyAura));
            titles.Children.Add(topRow);
        }
        titles.Children.Add(CardUi.Text(m.Name, 21, 24, null, FontWeight.Bold, title: true, wrap: true));
        titles.Children.Add(CardUi.Text(m.Subtitle, 14, 18, CardUi.Res("InkSoft"), style: FontStyle.Italic));
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(titles);
        header.Children.Add(CardUi.Place(CardUi.Pin(m.Pinned), 1));

        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(header);
        body.Children.Add(HpBlock(m, t));
        if (m.Statuses is { Count: > 0 } statuses) body.Children.Add(new BzStatusRow { Statuses = statuses });   // what is on it now (immobilized, marked...), compact or expanded

        if (!expanded)
        {
            var line = new TextBlock { FontSize = 13, LineHeight = 17, Foreground = CardUi.Res("InkSoft") };
            line.Inlines!.Add(new Run("AC "));
            line.Inlines.Add(new Run(m.Ac.ToString()) { FontWeight = FontWeight.Bold, Foreground = CardUi.Res("Ink") });
            line.Inlines.Add(new Run(" · Speed "));
            line.Inlines.Add(new Run(m.Speed.ToString()) { FontWeight = FontWeight.Bold, Foreground = CardUi.Res("Ink") });
            body.Children.Add(CardUi.HoldHint(m.Wait, line));
        }
        else
        {
            body.Children.Add(StatGrid(m));
            var traits = new WrapPanel { ItemSpacing = 8, LineSpacing = 4 };
            foreach (var tr in m.Traits)
            {
                var text = new TextBlock { FontSize = 14, LineHeight = 20, FontStyle = FontStyle.Italic, Foreground = CardUi.Res("InkSoft") };
                text.Inlines!.Add(new Run(tr.Name + (tr.Value.Length > 0 ? " " : "")));
                if (tr.Value.Length > 0) text.Inlines.Add(new Run(tr.Value) { FontWeight = FontWeight.Bold, FontStyle = FontStyle.Normal, Foreground = CardUi.Res("Ink") });
                traits.Children.Add(new Border { BorderBrush = CardUi.Res("InkSoft"), BorderThickness = new Thickness(0, 0, 0, 1), Child = text });
            }
            if (m.Traits.Count > 0) body.Children.Add(new StackPanel { Spacing = 4, Children = { CardUi.KitHeading("Traits"), traits } });   // empty sections hide (V19)

            var attacks = new StackPanel { Spacing = 8 };
            attacks.Children.Add(CardUi.KitHeading("Attacks"));
            foreach (var a in m.Attacks) attacks.Children.Add(AbilityRow(a));
            body.Children.Add(attacks);

            if (m.Powers.Count > 0)
            {
                var powers = new StackPanel { Spacing = 8 };
                powers.Children.Add(CardUi.KitHeading(t.PowersTitle, t.CaptionColour == "InkSoft" ? "Rubric" : t.CaptionColour));
                foreach (var p in m.Powers) powers.Children.Add(AbilityRow(p));
                body.Children.Add(powers);
            }

            if (m.Threat.Count > 0) body.Children.Add(Threat(m));
            if (m.Effects is not ("" or "none")) body.Children.Add(CardUi.Text("Effects: " + m.Effects, 14, 18, CardUi.Res("InkSoft"), style: FontStyle.Italic));
        }

        Content = new BzFrame
        {
            Level = 2, State = m.Pinned ? FrameState.Current : t.State, Padding = Space.Row, Content = body,
        };
    }

    public CreatureCardModel Model { get; }

    private static Control HpBlock(CreatureCardModel m, Tier t)
    {
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        top.Children.Add(CardUi.Caps("Hit points"));
        var hp = new TextBlock { VerticalAlignment = VerticalAlignment.Bottom };
        hp.Inlines!.Add(new Run($"{m.Hp} / {m.HpMax}") { FontSize = 14, FontWeight = FontWeight.Bold });
        top.Children.Add(CardUi.Place(hp, 1));

        var track = new Grid { Height = t.HpH };
        track.Children.Add(new BzBar { Fraction = m.HpMax <= 0 ? 0 : (double)m.Hp / m.HpMax, Fill = CardUi.Res(t.Bar), Height = t.HpH });
        foreach (var mk in t.Markers)
        {
            var cols = new Grid { ColumnDefinitions = new ColumnDefinitions($"{mk}*,2,{100 - mk}*") };
            cols.Children.Add(CardUi.Place(new Border { Background = CardUi.Res("Ink") }, 1));
            track.Children.Add(cols);
        }
        return new StackPanel { Spacing = 4, Children = { top, track } };
    }

    private static Control StatGrid(CreatureCardModel m)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*"), ColumnSpacing = 6 };
        var items = new[] { ("AC", m.Ac), ("Fort", m.Fort), ("Ref", m.Ref), ("Will", m.Will), ("Spd", m.Speed) };
        for (var i = 0; i < items.Length; i++)
            g.Children.Add(CardUi.Place(new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2),
                Children = { CardUi.Caps(items[i].Item1, 11).WithCentered(), CardUi.Text(items[i].Item2.ToString(), 21, 25, null, FontWeight.Bold).WithCentered() },
            }, i));
        return new Border { BorderBrush = CardUi.Res("RuleSoft"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 6, 0, 0), Child = g };
    }

    /// <summary>An attack or power: its icon in ink, the name in Alegreya SC, chips, and the text.</summary>
    private static Control AbilityRow(CreatureAbility a)
    {
        // a hero's power shows its tile of the icon design (frame, glyph, badges); anything else the plain icon
        Control icon = a.Icon is { } entry ? new BzPowerTile(entry, 40) : CardUi.Icon(a.IconPath, 24, CardUi.Res(a.Accent ? "Umber" : "Ink"), 1.8);
        icon.VerticalAlignment = VerticalAlignment.Top;
        var head = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 8, LineSpacing = 2 };
        head.Children.Add(new TextBlock { Text = a.Name, FontSize = 16, LineHeight = 22, FontWeight = FontWeight.Bold, FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, VerticalAlignment = VerticalAlignment.Center });
        foreach (var tg in a.Tags) head.Children.Add(CardUi.Chip(tg.Text, tg.Kind));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
        row.Children.Add(icon);
        row.Children.Add(CardUi.Place(new StackPanel { Spacing = 2, Children = { head, CardUi.Text(a.Text, 15, 20, null, wrap: true) } }, 1));
        return row;
    }

    private static Control Threat(CreatureCardModel m)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", m.Threat.Select(_ => "*"))), ColumnSpacing = 8 };
        var heroes = (m.ThreatLetters ?? ["B", "I", "K", "O"]).Select((l, i) => (l, Pigments.Heroes[i % Pigments.Heroes.Count])).ToArray();
        int hottest = m.Threat.Count == 0 ? -1 : Array.IndexOf(m.Threat.ToArray(), m.Threat.Max());
        for (var i = 0; i < m.Threat.Count; i++)
        {
            var hot = i == hottest;
            g.Children.Add(CardUi.Place(new StackPanel
            {
                Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    CardUi.HeroLetter(heroes[i].Item1, heroes[i].Item2),
                    // the most likely hit is rubric on a rubric underline, so the colour is not the only sign (N6)
                    new Border { BorderBrush = hot ? CardUi.Res("Rubric") : Brushes.Transparent, BorderThickness = new Thickness(0, 0, 0, 2), HorizontalAlignment = HorizontalAlignment.Center,
                        Child = CardUi.Text($"{m.Threat[i]}%", 16, 20, hot ? CardUi.Res("Rubric") : null, FontWeight.Bold).WithCentered() },
                },
            }, i));
        }
        return new StackPanel { Spacing = 6, Children = { CardUi.Caps("Basic attack hit chance against your party"), g } };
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

/// <summary>The power card (kit "Cards"): a Level 2 paper frame with the archetype shown by its icon colour, chips, numbers, effect,
/// sockets and pricing. Green or verdigris and rubric chips mark race auras.</summary>
public sealed class BzPowerCard : UserControl
{
    public BzPowerCard(PowerCardModel m)
    {
        ClipToBounds = false; // the frame's corner fleurons hang 6 px outside its edge
        Model = m;
        var expanded = m.View == CardView.Expanded;
        Width = expanded ? 360 : 300;
        var tint = PigmentFor(m.Tint);

        var glyph = CardUi.Icon(m.IconPath, 22, tint, 1.9);
        glyph.HorizontalAlignment = HorizontalAlignment.Center;
        glyph.VerticalAlignment = VerticalAlignment.Center;
        // the Parchment kit sets the glyph in a ringed medal
        var icon = new Grid
        {
            Width = 40, Height = 40, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new global::Avalonia.Controls.Shapes.Ellipse { Stroke = CardUi.Res("Ink"), StrokeThickness = 1.2, Margin = new Thickness(1) },
                new global::Avalonia.Controls.Shapes.Ellipse { Stroke = CardUi.Res("InkFaint"), StrokeThickness = 0.8, Margin = new Thickness(4) },
                glyph,
            },
        };
        var titles = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { CardUi.Text(m.Name, 21, 24, null, FontWeight.Bold, title: true, wrap: true), CardUi.Text(m.Subtitle, 14, 18, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true) },
        };
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 9 };
        // a power of the icon design shows its tile (frame, glyph, badges) in place of the medal
        header.Children.Add(m.Icon is { } entry ? new BzPowerTile(entry) { VerticalAlignment = VerticalAlignment.Center } : icon);
        header.Children.Add(CardUi.Place(titles, 1));
        header.Children.Add(CardUi.Place(CardUi.Pin(m.Pinned), 2));

        var chips = new WrapPanel { ItemSpacing = 8, LineSpacing = 2 };
        foreach (var c in m.Chips) chips.Children.Add(CardUi.Chip(c.Text, c.Kind));

        var stats = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 6 };
        for (var i = 0; i < m.Stats.Count; i++)
            stats.Children.Add(CardUi.Place(new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2),
                Children = { CardUi.Caps(m.Stats[i].Label, 11).WithCentered(), CardUi.Text(m.Stats[i].Value, 16, 20, null, FontWeight.Bold, wrap: true).WithCentered() },
            }, i));

        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(header);
        body.Children.Add(chips);
        body.Children.Add(new Border { BorderBrush = CardUi.Res("RuleSoft"), BorderThickness = new Thickness(0, 1, 0, 1), Padding = new Thickness(0, 4), Child = stats });
        body.Children.Add(CardUi.Text(m.Effect, 16, 22, null, wrap: true));

        if (expanded && (m.Sockets.Count > 0 || m.SocketNote.Length > 0 || m.Pricing.Length > 0))
        {
            var sockets = new StackPanel { Spacing = 6 };
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            head.Children.Add(CardUi.KitHeading("Sockets"));
            head.Children.Add(CardUi.Place(CardUi.Text(m.SocketNote, 13, 16, CardUi.Res("InkSoft"), style: FontStyle.Italic), 1));
            sockets.Children.Add(head);
            foreach (var k in m.Sockets) sockets.Children.Add(SocketRow(k));
            body.Children.Add(sockets);
            body.Children.Add(new Border
            {
                BorderBrush = CardUi.Res("RuleSoft"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 8, 0, 0),
                Child = new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        CardUi.KitHeading("How it is priced"),
                        CardUi.Text(m.Pricing, 14, 18, CardUi.Res("InkSoft"), wrap: true),
                        CardUi.Text(m.Gained, 14, 18, CardUi.Res("InkSoft"), wrap: true),
                    },
                },
            });
        }
        else
        {
            var filled = m.Sockets.Count(s => s.Filled);
            body.Children.Add(CardUi.HoldHint(m.Wait, CardUi.Text(m.Sockets.Count > 0 ? $"{filled} / {m.Sockets.Count} sockets" : m.SocketNote.Length > 0 ? "no sockets" : "", 13, 16, CardUi.Res("InkSoft"))));
        }

        // the archetype band: 4 px of the class colour along the top edge inside the frame (Parchment kit "Cards")
        var band = new Border { Height = 4, Background = tint, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(5, 5, 5, 0), IsHitTestVisible = false };
        var framed = new BzFrame { Level = 2, State = m.Pinned ? FrameState.Current : FrameState.Normal, Padding = Space.Row, Content = body };
        // a power with an icon of the Try 4 design carries its identity in the icon: no coloured band over the frame
        Content = m.Icon is null ? new Grid { Children = { framed, band } } : framed;
    }

    public PowerCardModel Model { get; }

    /// <summary>The archetype colours of the model, in the kit's pigments (the same hue, darker for paper).</summary>
    private static IBrush PigmentFor(string hex)
    {
        var c = Color.Parse(hex);
        // Dark pigments read on paper: scale the bright dark-theme colour down while keeping its hue.
        return new SolidColorBrush(Color.FromRgb((byte)(c.R * 0.55), (byte)(c.G * 0.55), (byte)(c.B * 0.55)));
    }

    private static Control SocketRow(SocketModel k)
    {
        var lapis = CardUi.Res("Lapis");
        var diamond = k.Filled
            ? CardUi.Icon("M7 0.5 L13.5 7 L7 13.5 L0.5 7 Z", 14, lapis, 1.4, lapis, 14)
            : CardUi.Icon("M7 1.6 L12.4 7 L7 12.4 L1.6 7 Z", 14, CardUi.Res("InkFaint"), 1.4, null, 14);
        var text = new TextBlock { FontSize = 15, LineHeight = 20, TextWrapping = TextWrapping.Wrap };
        text.Inlines!.Add(new Run(k.Name) { FontWeight = FontWeight.Bold });
        text.Inlines.Add(new Run(" " + k.Note) { Foreground = CardUi.Res("InkSoft") });
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10, MinHeight = 24 };
        diamond.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(diamond);
        text.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(CardUi.Place(text, 1));
        return new BzFrame { Level = 1, State = k.Filled ? FrameState.Normal : FrameState.Locked, Padding = Space.Tight, Content = row };
    }
}

/// <summary>A pinned card folded to a strip (kit "Cards: strips"): a Level 1 row with a creature token, name and level, HP, chevron.</summary>
public sealed class BzCardStrip : UserControl
{
    public BzCardStrip(CardStripModel m)
    {
        Width = 380; Height = 44;
        var token = new Border
        {
            Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = CardUi.Res("Rubric"),
            BorderBrush = CardUi.Res("Ink"), BorderThickness = new Thickness(1.5), VerticalAlignment = VerticalAlignment.Center,
        };
        var names = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center,
            Children = { CardUi.Text(m.Name, 17, 21, null, FontWeight.Bold, title: true), CardUi.Text(m.Level, 14, 18, CardUi.Res("InkSoft"), style: FontStyle.Italic) },
        };
        var hp = new StackPanel
        {
            Width = 56, Spacing = 2, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                CardUi.Text(m.Hp.ToString(), 13, 14, null, FontWeight.Bold).Right(),
                new BzBar { Fraction = m.HpFraction, Fill = CardUi.Res("Rubric"), Height = 7 },
            },
        };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 10, Margin = new Thickness(2, 0, 0, 0) };
        row.Children.Add(token);
        row.Children.Add(CardUi.Place(names, 1));
        row.Children.Add(CardUi.Place(hp, 2));
        var chevron = CardUi.Icon("M3 5 L7 9 L11 5", 14, CardUi.Res("InkSoft"), 1.8, null, 14);
        chevron.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(CardUi.Place(chevron, 3));
        Content = new BzFrame { Level = 1, Height = 44, State = FrameState.Normal, Padding = Space.Tight, Content = row };
        Cursor = new Cursor(StandardCursorType.Hand);
    }
}

internal static class CardExt2
{
    public static TextBlock Right(this TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Right; return t; }
}
