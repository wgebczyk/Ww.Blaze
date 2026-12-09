using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Interaction;
using Ww.Blaze.Client.Avalonia.Models;

using Ww.Blaze.Client.Avalonia.Text;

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
        if (m.Heroes.Any(h => h.Xp is not null))
        {
            (SecondaryButton, PrimaryButton) = Buttons(m, actions);
            Content = XpLayout(m, SecondaryButton, PrimaryButton);
            return;
        }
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
            cells.Children.Add(CardUi.Place(Coin(r.Value, r.Big ? 24 : 18, r.Essence), 1));
            if (r.TipId is not null) Interaction.Hover.SetTip(row, r.TipId);
            rows.Children.Add(row);
        }
        rewards.Children.Add(rows);

        // only the heroes with a new Wound are listed; the rule is the heading's tip (V17)
        var wounds = new StackPanel { Spacing = 8, Children = { CardUi.Text("Wounds", 22, 26, CardUi.Res("Ink"), FontWeight.Bold, title: true).With(t => ToolTip.SetTip(t, UiStrings.Get("result.wounds.tip"))) } };
        foreach (var h in m.Heroes.Where(h => h.NewWounds > 0)) wounds.Children.Add(HeroRow(h));
        if (!m.Heroes.Any(h => h.NewWounds > 0)) wounds.Children.Add(CardUi.Text("No new Wounds.", 16, 22, CardUi.Res("InkSoft"), style: FontStyle.Italic));

        var columns = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 24, Margin = new Thickness(0, 22, 0, 0), HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                new BzFrame { Level = 1, Width = 470, Padding = new Thickness(20, 14), Content = rewards, VerticalAlignment = VerticalAlignment.Top },
                new BzFrame { Level = 1, Width = 510, Padding = new Thickness(20, 14), Content = wounds, VerticalAlignment = VerticalAlignment.Top },
            },
        };

        (SecondaryButton, PrimaryButton) = Buttons(m, actions);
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
                PanelText.Caps(Words.FloorResult).With(t => t.HorizontalAlignment = HorizontalAlignment.Center),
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

    private static (BzButton?, BzButton) Buttons(LevelResultScreenModel m, ILevelResultActions? actions)
    {
        var secondary = m.SecondaryButton is null ? null : new BzButton { Content = m.SecondaryButton, Kind = ButtonKind.Secondary };
        var primary = new BzButton { Content = m.PrimaryButton, Kind = ButtonKind.Primary };
        if (actions is not null)
        {
            if (secondary is not null) secondary.Click += (_, _) => actions.SecondaryClicked();
            primary.Click += (_, _) => actions.PrimaryClicked();
        }
        return (secondary, primary);
    }

    /// <summary>The result with XP (board <c>XpResult</c>, plan M6.8): the title with the totals beside it, one row per hero (XP bar, what earned it, level-up and rate marks) and the next step.</summary>
    private static Control XpLayout(LevelResultScreenModel m, BzButton? secondary, BzButton primary)
    {
        var heading = new StackPanel
        {
            Children =
            {
                PanelText.Caps(Words.FloorResult, "InkSoft"),
                CardUi.Text(m.Title, 30, 36, CardUi.Res("Ink"), FontWeight.Bold, title: true),
                CardUi.Text(m.Subtitle, 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true),
                CardUi.Text(string.Join(" · ", m.Rewards.Where(r => !r.Big).Select(r => $"{r.Label} {r.Value}")), 13, 18, CardUi.Res("InkSoft"), wrap: true),
            },
        };
        var totals = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 26, VerticalAlignment = VerticalAlignment.Bottom };
        foreach (var r in m.Rewards.Where(r => r.Big))
            totals.Children.Add(new StackPanel { Children = { PanelText.Caps(r.Label, "InkSoft"), CardUi.Text(r.Value, 22, 28, CardUi.Res("Ink"), FontWeight.Bold).With(t => t.HorizontalAlignment = HorizontalAlignment.Right) } });

        var body = new StackPanel
        {
            Children =
            {
                new Border
                {
                    BorderBrush = CardUi.Res("Ink"), BorderThickness = new Thickness(0, 0, 0, 1.5), Padding = new Thickness(0, 0, 0, 12),
                    Child = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 24, Children = { heading, CardUi.Place(totals, 1) } },
                },
            },
        };
        foreach (var h in m.Heroes) body.Children.Add(XpRow(h));

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text(m.NextText, 15, 20, CardUi.Res("Ink"), wrap: true) } };
        if (m.NextNote is not null) text.Children.Add(CardUi.Text(m.NextNote, 14, 19, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, VerticalAlignment = VerticalAlignment.Center };
        if (secondary is not null) buttons.Children.Add(secondary);
        buttons.Children.Add(primary);
        body.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 24, Margin = new Thickness(0, 16, 0, 0), Children = { text, CardUi.Place(buttons, 1) } });

        return new BzFrame
        {
            Level = 3, State = m.Tone == ResultTone.Failed ? FrameState.Danger : FrameState.Normal, Width = 1200, Padding = new Thickness(32, 28),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Content = body,
        };
    }

    private static Control XpRow(ResultHeroModel h)
    {
        var who = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text(h.Name, 19, 23, CardUi.Res("Ink"), FontWeight.Bold, title: true) } };
        var pips = new BzWoundPip { Total = h.WoundCap, Filled = h.Wounds, HorizontalAlignment = HorizontalAlignment.Left };
        who.Children.Add(pips);
        if (h.NewWounds > 0) who.Children.Add(CardUi.Text(h.NewWounds == 1 ? "new Wound" : $"{h.NewWounds} new Wounds", 13, 17, CardUi.Res("Rubric"), style: FontStyle.Italic));

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("48,150,440,*"), ColumnSpacing = 16 };
        row.Children.Add(CardUi.HeroLetter(h.Name.Length > 0 ? h.Name[..1] : "?", h.Tint, 48));
        row.Children.Add(CardUi.Place(who, 1));
        if (h.Xp is { } x)
        {
            row.Children.Add(CardUi.Place(XpKit.Bar(x.Bar, XpBarSize.M, 440).With(c => c.VerticalAlignment = VerticalAlignment.Center), 2));
            var earned = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, Children = { Earned("Kills", x.Kills) } };
            if (x.Bonus > 0) earned.Children.Add(Earned(Words.FloorBonus, x.Bonus));
            var marks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            if (x.Level > x.FromLevel) marks.Children.Add(new Border
            {
                Height = 26, Padding = new Thickness(10, 0), BorderThickness = new Thickness(1.5), BorderBrush = CardUi.Hex(XpKit.Gilt), Background = CardUi.Hex(XpKit.Paper), BoxShadow = BoxShadows.Parse("0 0 8 0 #8cc99628"),
                Child = CardUi.Text(x.Level - x.FromLevel > 1 ? $"↑ Level {x.FromLevel} → {x.Level}" : $"↑ Level {x.Level}", 14, 18, CardUi.Hex(XpKit.GiltInk), FontWeight.Bold, title: true).With(t => t.VerticalAlignment = VerticalAlignment.Center),
            });
            if (x.Rate != XpRateKind.Full && !x.Bar.Max)   // no rate chip at full rate or at the top level (M7.7)
            {
                var chip = XpKit.Chip(x.Rate);
                ToolTip.SetTip(chip, XpKit.Tooltip(x.Rate, x.Percent));
                marks.Children.Add(chip);
            }
            var right = new StackPanel { Spacing = 5, VerticalAlignment = VerticalAlignment.Center, Children = { earned } };
            if (marks.Children.Count > 0) right.Children.Add(marks);
            row.Children.Add(CardUi.Place(right, 3));
        }
        return new Border { Padding = new Thickness(4, 12), BorderBrush = ShellRes.Brush("Rule"), BorderThickness = new Thickness(0, 0, 0, 1), Child = row };
    }

    private static Control Earned(string label, int xp) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Spacing = 6,
        Children = { PanelText.Caps(label, "InkSoft").With(t => t.VerticalAlignment = VerticalAlignment.Center), CardUi.Text($"+{xp}", 16, 20, CardUi.Res("Ink"), FontWeight.Bold) },
    };

    public LevelResultScreenModel Model { get; }
    public BzButton? SecondaryButton { get; }
    public BzButton PrimaryButton { get; }

    /// <summary>The value after its currency mark: the gilt loot coin, or the essence gem of the top bar (N4).</summary>
    private static Control Coin(string value, double size, bool essence = false) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center,
        Children =
        {
            essence ? BzTopBar.EssenceGem() : new global::Avalonia.Controls.Shapes.Ellipse { Width = 14.6, Height = 14.6, Margin = new Thickness(1.7), StrokeThickness = 2.25, Stroke = ShellRes.Brush("GiltInk"), VerticalAlignment = VerticalAlignment.Center },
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
