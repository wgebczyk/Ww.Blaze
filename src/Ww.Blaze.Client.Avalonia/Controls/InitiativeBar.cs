using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>The little marks of the legend: a hero is a rounded square with a letter, a creature a rubric circle with a skull.</summary>
internal static class InitiativeBadge
{
    private static readonly Geometry Skull = Geometry.Parse("M12 3C7 3 5 7 5 10C5 13 7 14 8 15V19H16V15C17 14 19 13 19 10C19 7 17 3 12 3Z");

    /// <summary>Draws a token of <paramref name="size"/> px at <paramref name="at"/>. <paramref name="tint"/> is the hero's colour.</summary>
    public static void Draw(DrawingContext ctx, bool hero, Point at, double size, Color paper, Color ink, Color rubric, Color? tint = null, string? letter = null, bool acting = false, bool done = false)
    {
        var k = size / 34;
        using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(at.X, at.Y)))
        {
            var inkBrush = new SolidColorBrush(ink);
            if (hero)
            {
                var r = new RoundedRect(new Rect(0.75, 0.75, 32.5, 32.5), 7);
                if (acting)
                {
                    var c = tint ?? Colors.Gray;
                    ctx.DrawRectangle(new SolidColorBrush(c), new Pen(inkBrush, 1.2), r);
                    ctx.DrawRectangle(null, new Pen(new SolidColorBrush(paper), 1), new RoundedRect(new Rect(3.5, 3.5, 27, 27), 5));
                }
                else
                {
                    ctx.DrawRectangle(new SolidColorBrush(paper), new Pen(new SolidColorBrush(tint ?? Colors.Gray, 0.6), 1.5), r);
                }
                if (letter is not null)
                {
                    var family = Application.Current!.FindResource("BzTitleFont") as FontFamily ?? FontFamily.Default;
                    var f = new FormattedText(letter, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyle.Normal, FontWeight.Bold), 17,
                        new SolidColorBrush(acting ? Color.Parse("#f7ecd2") : Color.Parse("#5a4a38")));
                    ctx.DrawText(f, new Point((34 - f.Width) / 2, (34 - f.Height) / 2));
                }
            }
            else
            {
                ctx.DrawEllipse(new SolidColorBrush(rubric), new Pen(inkBrush, 1.5), new Point(17, 17), 16.25, 16.25);
                using (ctx.PushTransform(Matrix.CreateScale(0.7, 0.7) * Matrix.CreateTranslation(8.6, 8.6)))
                    ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#f7ecd2")), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Skull);
            }
        }
    }
}

/// <summary>One creature in the turn order (kit "Initiative bar"): a 34 px token (hero: rounded square with a letter; creature: rubric
/// circle with a skull) and the name beside it. The one acting now is solid with a paper ring and a bold name; one that has acted this
/// round fades.</summary>
public sealed class BzInitiativeToken : Control
{
    public BzInitiativeToken(InitiativeTokenModel m)
    {
        Model = m;
        Height = 34;
    }

    public InitiativeTokenModel Model { get; }

    private FormattedText NameText()
    {
        var family = Application.Current!.FindResource("BzBodyFont") as FontFamily ?? FontFamily.Default;
        var acting = Model.State == InitiativeState.Acting;
        return new FormattedText(Model.Name, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(family, FontStyle.Normal, acting ? FontWeight.Bold : FontWeight.Normal), 13,
            new SolidColorBrush(Model.State == InitiativeState.Done ? this.ColorOf("InkFaint") : this.ColorOf("Ink")));
    }

    protected override Size MeasureOverride(Size available) => new(34 + 8 + NameText().Width, 34);

    public override void Render(DrawingContext ctx)
    {
        var m = Model;
        bool acting = m.State == InitiativeState.Acting, done = m.State == InitiativeState.Done;
        using (done ? ctx.PushOpacity(0.45) : default)
        {
            InitiativeBadge.Draw(ctx, m.IsHero, default, 34, this.ColorOf("Paper"), this.ColorOf("Ink"), this.ColorOf("Rubric"),
                m.IsHero ? Pigments.For(m.Tint) : Color.Parse("#9e2a1f"), m.Letter, acting, done);
            var name = NameText();
            ctx.DrawText(name, new Point(34 + 8, (34 - name.Height) / 2));
        }
    }
}

/// <summary>The turn order bar on top of the Combat screen (CombatIlluminated): "Round N", the creatures in order with chevrons between, and the Hero / Creature legend.</summary>
public sealed class BzInitiativeBar : UserControl
{
    public const double BarWidth = 1264;

    private sealed class Chevron : Control
    {
        private static readonly Geometry Path = Geometry.Parse("M2 2L8 8L2 14");
        public Chevron() { Width = 10; Height = 16; VerticalAlignment = VerticalAlignment.Center; }
        public override void Render(DrawingContext ctx) => ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#8a7b63")), 1.5, lineCap: PenLineCap.Round), Path);
    }

    private sealed class LegendItem : StackPanel
    {
        private sealed class Dot(bool hero) : Control
        {
            protected override Size MeasureOverride(Size available) => new(16, 16);
            // the hero mark is a filled tile with the paper inner rule (the acting token's look), so it cannot read as an empty checkbox (C6)
            public override void Render(DrawingContext ctx) => InitiativeBadge.Draw(ctx, hero, default, 16, this.ColorOf("Paper"), this.ColorOf("Ink"), this.ColorOf("Rubric"), this.ColorOf("Gilt"), acting: hero);
        }

        public LegendItem(bool hero)
        {
            Orientation = Orientation.Horizontal; Spacing = 6; VerticalAlignment = VerticalAlignment.Center;
            Children.Add(new Dot(hero) { VerticalAlignment = VerticalAlignment.Center });
            Children.Add(new TextBlock { Text = hero ? "Hero" : "Creature", FontSize = 13, Foreground = ShellRes.Brush("InkSoft"), VerticalAlignment = VerticalAlignment.Center });
        }
    }

    /// <param name="width">The bar's width; NaN sizes it to its content (the floating strip of the Room layout).</param>
    public BzInitiativeBar(InitiativeModel m, double width = BarWidth)
    {
        Model = m;
        Width = width;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new TextBlock
        {
            Text = $"Round {m.Round}", FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, FontSize = 22, LineHeight = 28, FontWeight = FontWeight.Bold,
            Foreground = ShellRes.Brush("Ink"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
        });
        for (int i = 0; i < m.Tokens.Count; i++)
        {
            if (i > 0) row.Children.Add(new Chevron());
            row.Children.Add(new BzInitiativeToken(m.Tokens[i]) { VerticalAlignment = VerticalAlignment.Center });
        }

        // a rule and a gap keep the legend clear of the last name in the order
        var legend = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 16, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0),
            Children = { new Border { Width = 1, Height = 30, Background = ShellRes.Brush("Rule") }, new LegendItem(true), new LegendItem(false) },
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = 52 };
        grid.Children.Add(row);
        Grid.SetColumn(legend, 1);
        grid.Children.Add(legend);

        // DSUsage: the initiative strip is Level 1 (the board draws one gold-line frame, padding 8 x 18).
        var frame = new Border
        {
            Width = width, Padding = new Thickness(18, 8), Child = grid, Background = ShellRes.Brush("PanelGradient"),
            BorderBrush = ShellRes.Brush("Ink"), BorderThickness = new Thickness(0, 1), Margin = new Thickness(4, 0),
        };
        Hover.SetTip(frame, "initiative");
        Content = frame;
    }

    public InitiativeModel Model { get; }
}
