using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The level result (LevelResultIlluminated, LevelFailedIlluminated): one Level 3 frame (the Danger state when the party fell) with the title, the Rewards panel (Level 2), the Wounds panel (Level 2 with
/// Level 1 hero rows: gold for a new Wound, dim for the rest) and the next-step bar (Level 1) whose primary button is the next step in the flow. The top bar and no party rail are the shell's.
/// </summary>
public sealed class BzLevelResult : UserControl
{
    public BzLevelResult(LevelResultScreenModel m, ILevelResultActions? actions = null)
    {
        Model = m;
        bool failed = m.Tone == ResultTone.Failed;

        var rewards = new StackPanel { Children = { CardUi.Text("Rewards", 22, 26, CardUi.Res("Parchment"), FontWeight.Bold, title: true) } };
        var rows = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        foreach (var r in m.Rewards)
        {
            if (r.DividerBefore) rows.Children.Add(new Border { Height = 1, Background = ShellRes.Brush("Line"), Margin = new Thickness(0, 4) });
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 5) };
            row.Children.Add(CardUi.Text(r.Label, 16, 22, CardUi.Res("Muted")));
            row.Children.Add(CardUi.Place(Coin(r.Value, r.Big ? 26 : 19), 1));
            if (r.TipId is not null) Interaction.Hover.SetTip(row, r.TipId);
            rows.Children.Add(row);
        }
        rewards.Children.Add(rows);

        var wounds = new StackPanel { Spacing = 8, Children = { CardUi.Text("Wounds", 22, 26, CardUi.Res("Parchment"), FontWeight.Bold, title: true) } };
        foreach (var h in m.Heroes) wounds.Children.Add(HeroRow(h));
        wounds.Children.Add(CardUi.Text("A hero who drops to 0 HP gains one Wound per fight, up to 3.", 14, 19, CardUi.Res("Muted"), style: FontStyle.Italic, wrap: true));

        var columns = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 24, Margin = new Thickness(0, 22, 0, 0), HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                new BzFrame { Level = 2, Width = 470, Padding = new Thickness(20, 14), Content = rewards, VerticalAlignment = VerticalAlignment.Top },
                new BzFrame { Level = 2, Width = 510, Padding = new Thickness(20, 14), Content = wounds, VerticalAlignment = VerticalAlignment.Top },
            },
        };

        SecondaryButton = m.SecondaryButton is null ? null : new BzButton { Content = m.SecondaryButton, Kind = ButtonKind.Secondary };
        PrimaryButton = new BzButton { Content = m.PrimaryButton, Kind = ButtonKind.Primary };
        if (actions is not null)
        {
            if (SecondaryButton is not null) SecondaryButton.Click += (_, _) => actions.SecondaryClicked();
            PrimaryButton.Click += (_, _) => actions.PrimaryClicked();
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, VerticalAlignment = VerticalAlignment.Center };
        if (SecondaryButton is not null) buttons.Children.Add(SecondaryButton);
        buttons.Children.Add(PrimaryButton);

        var text = new StackPanel
        {
            Children =
            {
                PanelText.Caps("What is next", "Muted"),
                CardUi.Text(m.NextText, 18, 26, CardUi.Res("Parchment"), wrap: true),
            },
        };
        if (m.NextNote is not null) text.Children.Add(CardUi.Text(m.NextNote, 15, 20, CardUi.Res("Muted"), style: FontStyle.Italic, wrap: true));
        var nextGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 30 };
        nextGrid.Children.Add(text);
        nextGrid.Children.Add(CardUi.Place(buttons, 1));
        var next = new BzFrame { Level = 1, Width = 1034, Padding = new Thickness(18, 12), Content = nextGrid, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0) };

        var body = new StackPanel
        {
            Width = 1034,
            Children =
            {
                new TextBlock
                {
                    Text = m.Title, FontSize = 46, LineHeight = 52, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center,
                    FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, Foreground = failed ? CardUi.Hex("#f0a79a") : CardUi.Res("Parchment"),
                },
                CardUi.Text(m.Subtitle, 17, 22, CardUi.Res("Muted"), style: FontStyle.Italic).With(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 2, 0, 10); }),
                Rule(failed),
                columns, next,
            },
        };
        Content = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 30, 0, 0),
            Child = new BzFrame { Level = 3, State = failed ? FrameState.Danger : FrameState.Normal, Width = 1100, Padding = new Thickness(36, 34, 36, 30), Content = body },
        };
    }

    public LevelResultScreenModel Model { get; }
    public BzButton? SecondaryButton { get; }
    public BzButton PrimaryButton { get; }

    private static Control Coin(string value, double size) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center,
        Children =
        {
            new global::Avalonia.Controls.Shapes.Ellipse { Width = 14.6, Height = 14.6, Margin = new Thickness(1.7), StrokeThickness = 2.25, Stroke = ShellRes.Brush("Gold"), VerticalAlignment = VerticalAlignment.Center },
            CardUi.Text(value, size, size + 6, CardUi.Res("Parchment"), FontWeight.Bold),
        },
    };

    private static Control HeroRow(ResultHeroModel h)
    {
        string status = h.NewWounds == 0 ? "no new Wound" : h.NewWounds == 1 ? "new Wound" : $"{h.NewWounds} new Wounds";
        if (h.NewWounds > 0 && h.AtLimit) status += ", at the limit";
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        row.Children.Add(new BzPortrait { Size = 38, ClassBrush = CardUi.Hex(h.Tint), VerticalAlignment = VerticalAlignment.Center });
        var name = CardUi.Text(h.Name, 19, 24, CardUi.Res("Parchment"), FontWeight.Bold, title: true);
        name.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(name, 1);
        row.Children.Add(name);
        var text = CardUi.Text(status, 16, 22, h.NewWounds > 0 ? CardUi.Res("Red") : CardUi.Res("Muted"), style: FontStyle.Italic);
        text.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(text, 2);
        row.Children.Add(text);
        return new BzFrame { Level = 1, State = h.NewWounds > 0 ? FrameState.Normal : FrameState.Locked, Width = 470, Padding = new Thickness(12, 6), Content = row };
    }

    /// <summary>A thin rule with a diamond in the middle, gold or red.</summary>
    private static Control Rule(bool failed)
    {
        var brush = ShellRes.Brush(failed ? "Red" : "Gold");
        var g = new Grid { Height = 16, ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        g.Children.Add(new Border { Height = 1, Background = brush, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center });
        var d = new global::Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M7 0 L14 7 L7 14 L0 7 Z"), Fill = brush, Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(d, 1);
        g.Children.Add(d);
        var r = new Border { Height = 1, Background = brush, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(r, 2);
        g.Children.Add(r);
        return g;
    }
}

internal static class ControlExtensions
{
    public static T With<T>(this T c, Action<T> set) { set(c); return c; }
}
