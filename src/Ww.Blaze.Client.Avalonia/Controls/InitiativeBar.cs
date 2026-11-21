using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>The little round badge on a turn order token and in the legend: a cyan shield for a hero, a red chevron for a creature (CombatIlluminated board).</summary>
internal static class InitiativeBadge
{
    private static readonly Geometry Shield = Geometry.Parse("M5.5 5H14.5V10C14.5 13 12 14.5 10 15.5C8 14.5 5.5 13 5.5 10Z");
    private static readonly Geometry Chevron = Geometry.Parse("M6 6L10 14L14 6");

    public static void Draw(DrawingContext ctx, bool hero, Point at, double size)
    {
        var k = size / 20;
        var colour = Color.Parse(hero ? "#5fb8cf" : "#e0604f");
        ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#14110f")), new Pen(new SolidColorBrush(colour), 2 * k), new Point(at.X + size / 2, at.Y + size / 2), size / 2 - k, size / 2 - k);
        using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(at.X, at.Y)))
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(colour), hero ? 1.8 : 2), hero ? Shield : Chevron);
    }
}

/// <summary>One creature in the turn order: a chamfered 52 px token with the hero's letter or a skull, a 3 px border (ember and glowing for the one acting now, dimmed with a check once it has acted) and the hero or creature badge.</summary>
public sealed class BzInitiativeToken : Control
{
    private static readonly Geometry Skull = Geometry.Parse("M12 3C7 3 5 7 5 10C5 13 7 14 8 15V19H16V15C17 14 19 13 19 10C19 7 17 3 12 3Z");
    private static readonly Geometry Check = Geometry.Parse("M4 11.5L9 16L18 6");

    public BzInitiativeToken(InitiativeTokenModel m)
    {
        Model = m;
        Width = 52; Height = 52;
    }

    public InitiativeTokenModel Model { get; }

    private static StreamGeometry Chamfer(double x, double y, double w, double h, double c)
    {
        var g = new StreamGeometry();
        using var gc = g.Open();
        gc.BeginFigure(new Point(x + c, y), true);
        foreach (var p in new[] { new Point(x + w - c, y), new Point(x + w, y + c), new Point(x + w, y + h - c), new Point(x + w - c, y + h), new Point(x + c, y + h), new Point(x, y + h - c), new Point(x, y + c) })
            gc.LineTo(p);
        gc.EndFigure(true);
        return g;
    }

    public override void Render(DrawingContext ctx)
    {
        var m = Model;
        var ember = Color.Parse("#e8833a");
        bool acting = m.State == InitiativeState.Acting, done = m.State == InitiativeState.Done;
        if (acting)
            foreach (var (grow, alpha) in new[] { (5.0, 40), (3.0, 70) })
                ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)alpha, 232, 131, 58)), grow), Chamfer(0, 0, 52, 52, 9));

        using (done ? ctx.PushOpacity(0.55) : default)
        {
            ctx.DrawGeometry(new SolidColorBrush(acting ? ember : Color.Parse("#8a6d2f")), null, Chamfer(0, 0, 52, 52, 9));
            ctx.DrawGeometry(new SolidColorBrush(Color.Parse(m.IsHero ? m.Tint : "#8c2f26")), null, Chamfer(3, 3, 46, 46, 7));
            if (m.IsHero)
            {
                var family = Application.Current!.FindResource("BzTitleFont") as FontFamily ?? FontFamily.Default;
                var f = new FormattedText(m.Letter, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(family, FontStyle.Normal, FontWeight.Bold), 22, new SolidColorBrush(Color.Parse("#14110f")));
                ctx.DrawText(f, new Point((52 - f.Width) / 2, (52 - f.Height) / 2));
            }
        }
        if (!m.IsHero)
            using (ctx.PushTransform(Matrix.CreateTranslation(14, 14)))
                ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#efe6d6")), 2), Skull);
        if (done)
            using (ctx.PushTransform(Matrix.CreateTranslation(15, 15)))
                ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#e2b857")), 3, lineCap: PenLineCap.Round), Check);
        InitiativeBadge.Draw(ctx, m.IsHero, new Point(40, 40), 18);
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
        public override void Render(DrawingContext ctx) => ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.Parse("#8a6d2f")), 2), Path);
    }

    private sealed class LegendItem : StackPanel
    {
        private sealed class Dot(bool hero) : Control
        {
            protected override Size MeasureOverride(Size available) => new(16, 16);
            public override void Render(DrawingContext ctx) => InitiativeBadge.Draw(ctx, hero, default, 16);
        }

        public LegendItem(bool hero)
        {
            Orientation = Orientation.Horizontal; Spacing = 6; VerticalAlignment = VerticalAlignment.Center;
            Children.Add(new Dot(hero) { VerticalAlignment = VerticalAlignment.Center });
            Children.Add(new TextBlock { Text = hero ? "Hero" : "Creature", FontSize = 14, Foreground = ShellRes.Brush("Muted"), VerticalAlignment = VerticalAlignment.Center });
        }
    }

    public BzInitiativeBar(InitiativeModel m)
    {
        Model = m;
        Width = BarWidth;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new TextBlock
        {
            Text = $"Round {m.Round}", FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, FontSize = 24, LineHeight = 30, FontWeight = FontWeight.Bold,
            Foreground = ShellRes.Brush("Parchment"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
        });
        for (int i = 0; i < m.Tokens.Count; i++)
        {
            if (i > 0) row.Children.Add(new Chevron());
            row.Children.Add(new BzInitiativeToken(m.Tokens[i]) { VerticalAlignment = VerticalAlignment.Center });
        }

        var legend = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, VerticalAlignment = VerticalAlignment.Center, Children = { new LegendItem(true), new LegendItem(false) } };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = 52 };
        grid.Children.Add(row);
        Grid.SetColumn(legend, 1);
        grid.Children.Add(legend);

        // DSUsage: the initiative strip is Level 1 (the board draws one gold-line frame, padding 8 x 18).
        var frame = new BzFrame { Level = 1, Width = BarWidth, Padding = new Thickness(18 - 1, 8 - 1), Content = grid };
        Hover.SetTip(frame, "initiative");
        Content = frame;
    }

    public InitiativeModel Model { get; }
}
