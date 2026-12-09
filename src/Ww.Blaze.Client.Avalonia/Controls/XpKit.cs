using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;
using Path = Avalonia.Controls.Shapes.Path;

using Ww.Blaze.Client.Avalonia.Text;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>The XP kit (board <c>XpKit</c>, plan M6.6): the bar between its two level badges, the rate chip, the icon-only XP coin and the tooltip. XP is never shown on tokens, combat tiles or the party rail.</summary>
public static class XpKit
{
    internal const string Ink = Palette.Hex.Ink, Paper = Palette.Hex.Paper, Gilt = Palette.Hex.Gilt, GiltInk = Palette.Hex.GiltInk, Soft = Palette.Hex.InkSoft, Faint = Palette.Hex.InkFaint;

    private static (double Badge, double Font, double Bar, double Text, double Width) Sizes(XpBarSize s) => s switch
    {
        XpBarSize.L => (30, 15, 12, 15, 300),
        XpBarSize.M => (26, 13, 10, 13, 270),
        _ => (22, 11, 8, 12, 240),
    };

    private enum Badge { Current, Next, Ready, Max, Old }

    private static Control LevelBadge(string text, Badge kind, double px, double font)
    {
        var label = CardUi.Text(text, kind == Badge.Max ? font * 0.72 : font, font + 3, CardUi.Hex(kind switch { Badge.Max => Paper, Badge.Ready => GiltInk, Badge.Current => Ink, _ => Soft }), FontWeight.Bold, title: true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;
        var grid = new Grid { Width = px, Height = px, VerticalAlignment = VerticalAlignment.Center };
        if (kind == Badge.Next) grid.Children.Add(new Rectangle { RadiusX = 6, RadiusY = 6, Stroke = CardUi.Hex(Faint), StrokeThickness = 1, StrokeDashArray = [3, 2] });
        else grid.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(kind is Badge.Current or Badge.Ready ? 1.5 : 1),
            BorderBrush = CardUi.Hex(kind switch { Badge.Ready => Gilt, Badge.Old => Faint, _ => Ink }),
            Background = kind == Badge.Max ? CardUi.Hex(Ink) : kind == Badge.Old ? Brushes.Transparent : CardUi.Hex(Paper),
            BoxShadow = kind == Badge.Ready ? BoxShadows.Parse("0 0 8 0 #99c99628") : default,
        });
        if (kind is Badge.Current or Badge.Ready)
            grid.Children.Add(new Border { Margin = new Thickness(3), CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = kind == Badge.Ready ? CardUi.Hex(Gilt) : new SolidColorBrush(Color.Parse(Ink), 0.25) });
        grid.Children.Add(label);
        return grid;
    }

    private static Control Diamond() => new Path { Data = Geometry.Parse("M5 0.6 L9.4 5 L5 9.4 L0.6 5 Z"), Width = 10, Height = 10, Fill = CardUi.Hex(Gilt), Stroke = CardUi.Hex(GiltInk), StrokeThickness = 0.8, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>The bar with its badges and the two lines under it.</summary>
    public static Control Bar(XpBarModel m, XpBarSize size, double? width = null)
    {
        var (px, font, barHeight, text, w) = Sizes(size);
        var row = new Grid { ColumnSpacing = 7 };
        void Add(Control c, GridLength? star = null)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition(star ?? GridLength.Auto));
            row.Children.Add(CardUi.Place(c, row.ColumnDefinitions.Count - 1));
        }
        double lead = px + 7;
        if (m.FromLevel > 0 && m.FromLevel < m.Level)
        {
            double old = px - 5;
            Add(LevelBadge(m.FromLevel.ToString(), Badge.Old, old, font - 3));
            var diamonds = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
            for (int i = m.FromLevel; i < m.Level; i++) diamonds.Children.Add(Diamond());
            Add(diamonds);
            lead += old + 14 + (m.Level - m.FromLevel) * 12;
        }
        Add(LevelBadge(m.Level.ToString(), Badge.Current, px, font));
        double full = m.Max || m.Ready ? 1 : (double)m.Xp / m.ToNext;
        double gain = m.Max || m.ToNext == 0 ? 0 : Math.Min(full, (double)m.Gain / m.ToNext);
        Add(new BzXpTrack { Height = barHeight, Fill = full - gain, Gain = gain, Ready = m.Ready, Spent = m.Max, VerticalAlignment = VerticalAlignment.Center }, new GridLength(1, GridUnitType.Star));
        Add(LevelBadge(m.Max ? "MAX" : (m.Level + 1).ToString(), m.Max ? Badge.Max : m.Ready ? Badge.Ready : Badge.Next, px, font));

        var left = CardUi.Text(m.Max ? "Max level" : $"{Math.Min(m.Xp, m.ToNext)} / {m.ToNext} XP", text, text + 3, null, FontWeight.Bold);
        var right = CardUi.Text(m.Note, text, text + 3, CardUi.Hex(m.Ready ? GiltInk : Soft), m.Ready ? FontWeight.Bold : FontWeight.Normal, style: m.Ready ? FontStyle.Normal : FontStyle.Italic);
        right.HorizontalAlignment = HorizontalAlignment.Right;
        var under = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(lead, 0, px + 7, 0), Children = { left, CardUi.Place(right, 1) } };
        var panel = new StackPanel { Spacing = 4, Children = { row, under } };
        if (width is { } fixedWidth) panel.Width = fixedWidth;
        else panel.MinWidth = Math.Min(w, 240);
        return panel;
    }

    private static Control Arrow(XpRateKind rate) => new Path
    {
        Data = Geometry.Parse(rate == XpRateKind.Strong ? "M6 20 V4 M0 10 L6 4 L12 10" : "M6 4 V20 M0 14 L6 20 L12 14"),
        Width = 9, Height = 12, Stretch = Stretch.Uniform, Stroke = CardUi.Hex(GiltInk), StrokeThickness = 1.6, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>The rate as a chip: "Reduced XP" with an arrow (up: the hero is above the level), or a plain "Full XP".</summary>
    public static Control Chip(XpRateKind rate)
    {
        bool cut = rate != XpRateKind.Full;
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
        if (cut) content.Children.Add(Arrow(rate));
        content.Children.Add(CardUi.Text(cut ? "Reduced XP" : "Full XP", 13, 17, CardUi.Hex(cut ? GiltInk : Soft), FontWeight.Bold));
        return new Border
        {
            Height = 24, CornerRadius = new CornerRadius(12), Padding = new Thickness(cut ? 8 : 10, 0, 10, 0), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            BorderBrush = cut ? CardUi.Hex(GiltInk) : new SolidColorBrush(Color.Parse(Ink), 0.35), Background = cut ? CardUi.Hex(Palette.Hex.GiltWash) : Brushes.Transparent, Child = content,
        };
    }

    /// <summary>The icon-only form: an XP coin with an arrow badge on its edge (up: above the level, top; down: below, bottom; none: in range).</summary>
    public static Control Coin(XpRateKind rate, double height = 21)
    {
        var canvas = new Canvas { Width = 30, Height = 24 };
        void Circle(double cx, double cy, double r, IBrush? fill, IBrush stroke, double thickness)
        {
            var e = new Ellipse { Width = 2 * r + thickness, Height = 2 * r + thickness, Fill = fill, Stroke = stroke, StrokeThickness = thickness };
            Canvas.SetLeft(e, cx - r - thickness / 2); Canvas.SetTop(e, cy - r - thickness / 2);
            canvas.Children.Add(e);
        }
        Circle(11.5, 12, 10, CardUi.Hex(Palette.Hex.CoinPaper), CardUi.Hex(GiltInk), 1.6);
        Circle(11.5, 12, 7.6, null, new SolidColorBrush(Color.Parse(GiltInk), 0.55), 0.7);
        var label = CardUi.Text("XP", 9.6, 12, CardUi.Hex(GiltInk), FontWeight.Bold, title: true);
        label.Width = 23; label.TextAlignment = TextAlignment.Center;
        Canvas.SetTop(label, 6);
        canvas.Children.Add(label);
        if (rate != XpRateKind.Full)
        {
            double cy = rate == XpRateKind.Strong ? 6.8 : 17.2;
            Circle(23.5, cy, 5.9, CardUi.Hex(GiltInk), CardUi.Hex(Palette.Hex.CoinPaper), 1.4);
            canvas.Children.Add(new Path
            {
                Data = Geometry.Parse(rate == XpRateKind.Strong ? "M23.5 10.3 V3.6 M20.9 6.2 L23.5 3.6 L26.1 6.2" : "M23.5 13.7 V20.4 M20.9 17.8 L23.5 20.4 L26.1 17.8"),
                Stroke = CardUi.Hex(Palette.Hex.PaperLight), StrokeThickness = 1.9, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round,
            });
        }
        return new Viewbox { Height = height, Width = height * 30 / 24, Child = canvas };
    }

    /// <summary>Cause, then effect.</summary>
    public static (string Title, string Text) Explain(XpRateKind rate, int percent) => rate switch
    {
        XpRateKind.Strong => ("Stronger than this floor expects.", $"Kills give about {percent}% XP."),
        XpRateKind.Weak => ("Weaker than this floor expects.", $"Kills give about {percent}% XP."),
        _ => ("In range of this floor.", "Kills give full XP."),
    };

    /// <summary>The server's warning for a level as the screens' model; null when nobody's XP is cut.</summary>
    public static XpWarningModel? Warning(Ww.Blaze.Protocol.LevelXpDto? level) => level is not { Cuts.Count: > 0 } ? null
        : new XpWarningModel(level.Expected, level.Cuts.Select(c => new XpCutModel(Live.CombatPresenter.DisplayName(c.Name).Split(' ').Last(), c.Level, Rate(c.Rate), c.Percent)).ToArray());

    public static XpRateKind Rate(string word) => word switch { "strong" => XpRateKind.Strong, "weak" => XpRateKind.Weak, _ => XpRateKind.Full };

    public static string Why(XpRateKind rate) => rate == XpRateKind.Strong ? "too strong" : "too weak";

    /// <summary>The list behind a warning icon: who, how far from the level, and what their kills give.</summary>
    public static Control CutsTooltip(XpWarningModel m)
    {
        var list = new StackPanel { Width = 320, Spacing = 4, Children = { CardUi.Text($"Reduced XP for {m.Cuts.Count} hero{(m.Cuts.Count == 1 ? "" : "es")}", 14, 19, null, FontWeight.Bold) } };
        foreach (var c in m.Cuts)
            list.Children.Add(new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8,
                Children = { Coin(c.Rate, 20), CardUi.Place(CardUi.Text($"{c.Name} · level {c.Level}, this floor expects level {m.Expected}. Kills give about {c.Percent}% XP.", 13, 18, wrap: true), 1) },
            });
        return list;
    }

    /// <summary>The icon-only warning: the coin on its pill, with the list on hover.</summary>
    public static Control WarningIcon(XpWarningModel m)
    {
        var icon = new Border
        {
            Height = 28, Padding = new Thickness(6, 0), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), BorderBrush = CardUi.Hex(GiltInk), Background = CardUi.Hex(Palette.Hex.GiltWash),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = Coin(m.Icon),
        };
        ToolTip.SetTip(icon, CutsTooltip(m));
        return icon;
    }

    /// <summary>Under a kill row: "+12 XP · Brann +5", with the coin when a share was cut. The summary form is the row that ends a fight; under it, why each
    /// cut share was cut.</summary>
    public static Control LogLine(XpLogModel m)
    {
        var each = CardUi.Text(m.Each, 13, 17, CardUi.Hex(GiltInk), FontWeight.Bold);
        each.VerticalAlignment = VerticalAlignment.Center;
        if (m.Summary is not { } title)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 1, 6, 3), Children = { each } };
            if (m.Cut != XpRateKind.Full) line.Children.Add(Coin(m.Cut, 18));
            return line;
        }
        each.HorizontalAlignment = HorizontalAlignment.Right;
        var rows = new StackPanel
        {
            Children =
            {
                new Border
                {
                    Margin = new Thickness(0, 6, 0, 0), Padding = new Thickness(8, 6), BorderBrush = CardUi.Hex(Ink), BorderThickness = new Thickness(0, 1, 0, 1), Background = new SolidColorBrush(Color.Parse(Gilt), 0.08),
                    Child = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Children = { CardUi.Text(title, 15, 20, null, FontWeight.Bold, title: true), CardUi.Place(each, 1) } },
                },
            },
        };
        if (m.CutLine is { } cut)
            rows.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 6, Margin = new Thickness(8, 3, 8, 0), Children = { Coin(m.Cut, 18), CardUi.Place(CardUi.Text(cut, 13, 17, CardUi.Hex(Soft), wrap: true), 1) } });
        return rows;
    }

    /// <summary>The tooltip's content (also shown as it is on the gallery page).</summary>
    public static Control Tooltip(XpRateKind rate, int percent)
    {
        var (title, text) = Explain(rate, percent);
        return new StackPanel { Width = 280, Spacing = 2, Children = { CardUi.Text(title, 14, 19, null, FontWeight.Bold, wrap: true), CardUi.Text(text, 13, 18, CardUi.Hex(Soft), wrap: true) } };
    }
}

/// <summary>The XP bar's track: Gilt ink fill, a hatched lighter part for what this dungeon level earned, and the kit's only glow when a level-up waits.</summary>
public sealed class BzXpTrack : Control
{
    public double Fill { get; init; }
    public double Gain { get; init; }
    public bool Ready { get; init; }
    public bool Spent { get; init; }

    public override void Render(DrawingContext ctx)
    {
        var all = new Rect(Bounds.Size);
        ctx.DrawRectangle(CardUi.Hex(XpKit.Paper), null, new RoundedRect(all), Ready ? BoxShadows.Parse("0 0 9 1 #a6c99628") : default);
        double fill = all.Width * Math.Clamp(Fill, 0, 1), gain = all.Width * Math.Clamp(Gain, 0, 1);
        if (fill > 0) ctx.FillRectangle(CardUi.Hex(Spent ? XpKit.Soft : XpKit.GiltInk), new Rect(0, 0, fill, all.Height));
        if (gain > 0)
        {
            var part = new Rect(fill, 0, gain, all.Height);
            ctx.FillRectangle(CardUi.Hex(Palette.Hex.XpFill), part);
            using (ctx.PushClip(part))
            {
                var stripe = new Pen(CardUi.Hex(Palette.Hex.XpStripe), 3);
                for (double x = part.X; x < part.Right + all.Height; x += 8) ctx.DrawLine(stripe, new Point(x, 0), new Point(x - all.Height, all.Height));
            }
            ctx.DrawLine(new Pen(CardUi.Hex(XpKit.Ink), 1), new Point(fill, 0), new Point(fill, all.Height));
        }
        ctx.DrawRectangle(null, new Pen(CardUi.Hex(Ready ? XpKit.Gilt : XpKit.Ink), 1), all.Deflate(0.5));
    }
}

/// <summary>The XP block of the hero sheet (board <c>XpHeroSheet</c>): the bar, this level's rate, a waiting level-up, and the points still to place.</summary>
public sealed class BzXpBlock : UserControl
{
    public BzButton? Spend { get; }
    public BzButton? Confirm { get; }

    /// <summary>The steppers while points are being placed: Might, Agility, Mind.</summary>
    public List<BzStepper> Steppers { get; } = [];

    public BzXpBlock(SheetXpModel m, IHeroSheetActions? actions)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(XpKit.Bar(m.Bar, XpBarSize.L));

        // no rate chip at full rate or at the top level: plain words, so the chip only ever appears as a warning
        Control rate;
        if (m.Bar.Max) rate = CardUi.Text("none at max level", 14, 19, null, FontWeight.Bold);
        else if (m.Rate == XpRateKind.Full) rate = CardUi.Text("full rate", 14, 19, null, FontWeight.Bold);
        else
        {
            rate = XpKit.Chip(m.Rate);
            ToolTip.SetTip(rate, XpKit.Tooltip(m.Rate, m.Percent));
        }
        rate.HorizontalAlignment = HorizontalAlignment.Right;
        panel.Children.Add(new Border
        {
            BorderBrush = CardUi.Res("RuleSoft"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 5, 0, 0),
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Children = { CardUi.Text(m.Bar.Gain > 0 ? $"XP this floor +{m.Bar.Gain}" : "XP this floor", 14, 19, CardUi.Res("InkSoft"), style: FontStyle.Italic), CardUi.Place(rate, 1) } },
        });

        if (m.Waiting is { } waiting)
            panel.Children.Add(new Border
            {
                Padding = new Thickness(10, 6), BorderThickness = new Thickness(1), BorderBrush = CardUi.Hex(XpKit.Gilt), Background = new SolidColorBrush(Color.Parse(XpKit.Gilt), 0.08),
                Child = CardUi.Text(waiting, 14, 19, wrap: true),
            });

        BzButton Small(string text, ButtonKind kind, Action click, bool enabled = true)
        {
            var b = new BzButton { Content = text, Kind = kind, Size = ButtonSize.Small, IsEnabled = enabled && actions is not null };
            if (actions is not null) b.Click += (_, _) => click();
            return b;
        }

        if (m.Rows is { } rows)
        {
            panel.Children.Add(CardUi.Text(m.Unspent ?? "", 14, 19, null, FontWeight.Bold));
            for (int i = 0; i < rows.Count; i++)
            {
                int attribute = i;
                var r = rows[i];
                var step = new BzStepper { Value = r.Value, Was = r.Value - r.Added, Minimum = r.Value - r.Added, Maximum = r.Value + r.Left, IsEnabled = actions is not null, VerticalAlignment = VerticalAlignment.Center };
                if (actions is not null) step.ValueChanged += (_, _) => actions.SpendStepClicked(attribute, step.Value - r.Value);
                Steppers.Add(step);
                panel.Children.Add(new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8,
                    Children = { CardUi.Text(r.Label, 15, 20).With(t => t.VerticalAlignment = VerticalAlignment.Center), CardUi.Place(step, 1) },
                });
            }
            Confirm = Small("Place the points", ButtonKind.Primary, () => actions!.SpendConfirmClicked(), rows.Any(r => r.Added > 0));
            panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { Confirm, Small(Words.Cancel, ButtonKind.Ghost, () => actions!.SpendCancelClicked()) } });
        }
        else if (m.Unspent is { } unspent)
        {
            Spend = Small("Spend points", ButtonKind.Secondary, () => actions!.SpendClicked(), m.WhyNotSpend is null);
            panel.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10, Children = { CardUi.Text(unspent, 14, 19, null, FontWeight.Bold).With(t => t.VerticalAlignment = VerticalAlignment.Center), CardUi.Place(Spend, 1) } });
            if (m.WhyNotSpend is { } why) panel.Children.Add(CardUi.Text(why, 13, 17, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true));
        }
        Content = panel;
    }
}
