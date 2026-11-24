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

        var rewards = new StackPanel { Children = { CardUi.Text("Rewards", 22, 26, CardUi.Res("Ink"), FontWeight.Bold, title: true) } };
        var rows = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        foreach (var r in m.Rewards)
        {
            if (r.DividerBefore) rows.Children.Add(new Border { Height = 1, Background = ShellRes.Brush("Rule"), Margin = new Thickness(0, 4, 0, 0) });
            var row = new Border { BorderBrush = ShellRes.Brush("RuleSoft"), BorderThickness = new Thickness(0, 0, 0, r.DividerBefore ? 0 : 1), Padding = new Thickness(0, 5) };
            var cells = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            row.Child = cells;
            cells.Children.Add(CardUi.Text(r.Label, 16, 22, CardUi.Res("Ink")));
            cells.Children.Add(CardUi.Place(Coin(r.Value, r.Big ? 24 : 18), 1));
            if (r.TipId is not null) Interaction.Hover.SetTip(row, r.TipId);
            rows.Children.Add(row);
        }
        rewards.Children.Add(rows);

        var wounds = new StackPanel { Spacing = 8, Children = { CardUi.Text("Wounds", 22, 26, CardUi.Res("Ink"), FontWeight.Bold, title: true) } };
        foreach (var h in m.Heroes) wounds.Children.Add(HeroRow(h));
        wounds.Children.Add(CardUi.Text("A hero who drops to 0 HP gains one Wound per fight, up to 3.", 14, 19, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true));

        var columns = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 24, Margin = new Thickness(0, 22, 0, 0), HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                new BzFrame { Level = 1, Width = 470, Padding = new Thickness(20, 14), Content = rewards, VerticalAlignment = VerticalAlignment.Top },
                new BzFrame { Level = 1, Width = 510, Padding = new Thickness(20, 14), Content = wounds, VerticalAlignment = VerticalAlignment.Top },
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
                PanelText.Caps("What is next", "InkSoft"),
                CardUi.Text(m.NextText, 18, 26, CardUi.Res("Ink"), wrap: true),
            },
        };
        if (m.NextNote is not null) text.Children.Add(CardUi.Text(m.NextNote, 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true));
        var nextGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 30 };
        nextGrid.Children.Add(text);
        nextGrid.Children.Add(CardUi.Place(buttons, 1));
        var next = new Border { Width = 1034, Padding = new Thickness(4, 14, 4, 0), BorderBrush = ShellRes.Brush("RuleSoft"), BorderThickness = new Thickness(0, 1, 0, 0), Child = nextGrid, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0) };

        var body = new StackPanel
        {
            Width = 1034,
            Children =
            {
                PanelText.Caps("Level result").With(t => t.HorizontalAlignment = HorizontalAlignment.Center),
                new TextBlock
                {
                    Text = m.Title, FontSize = 46, LineHeight = 52, FontWeight = FontWeight.Bold, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center,
                    FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, Foreground = CardUi.Res("Ink"),
                },
                CardUi.Text(m.Subtitle, 17, 22, CardUi.Res("InkSoft"), style: FontStyle.Italic).With(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 2, 0, 10); }),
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
            new global::Avalonia.Controls.Shapes.Ellipse { Width = 14.6, Height = 14.6, Margin = new Thickness(1.7), StrokeThickness = 2.25, Stroke = ShellRes.Brush("GiltInk"), VerticalAlignment = VerticalAlignment.Center },
            CardUi.Text(value, size, size + 6, CardUi.Res("Ink"), FontWeight.Bold),
        },
    };

    private static Control HeroRow(ResultHeroModel h)
    {
        string status = h.NewWounds == 0 ? "no new Wound" : h.NewWounds == 1 ? "new Wound" : $"{h.NewWounds} new Wounds";
        if (h.NewWounds > 0 && h.AtLimit) status += ", at the limit";
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        row.Children.Add(CardUi.HeroLetter(h.Name.Length > 0 ? h.Name[..1] : "?", h.Tint, 32));
        var name = CardUi.Text(h.Name, 18, 22, CardUi.Res("Ink"), FontWeight.Bold, title: true);
        name.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(name, 1);
        row.Children.Add(name);
        var text = CardUi.Text(status, 16, 22, h.NewWounds > 0 ? CardUi.Res("Rubric") : CardUi.Res("InkSoft"), style: FontStyle.Italic);
        text.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(text, 2);
        row.Children.Add(text);
        return new Border { Width = 470, Padding = new Thickness(2, 4), Child = row, Opacity = h.NewWounds > 0 ? 1 : 0.7 };
    }

    /// <summary>The kit divider: a rule either side of a rubric diamond.</summary>
    private static Control Rule(bool failed) => new BzDivider { StyleKind = DividerStyle.Ornate, Width = 360, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
}

internal static class ControlExtensions
{
    public static T With<T>(this T c, Action<T> set) { set(c); return c; }
}
