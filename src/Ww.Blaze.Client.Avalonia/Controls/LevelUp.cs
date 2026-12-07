using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>What the level-up screen draws (plan M5.3): the server's snapshot, the hero on show, and the pieces the presenter worked out from the server's preview of the attribute points.</summary>
public sealed record LevelUpModel(LevelUpSnapshot Snapshot, int Hero, IReadOnlyList<RespecAttributeModel> Attributes, string PointsNote, IReadOnlyList<RespecNumberModel> Changes, string? GearLine,
    bool CanConfirm, string? WhyNot, string? Notice, bool Busy, int Free = 0, int Left = 0, IReadOnlyList<int>? Added = null, bool CanSuggest = false, bool CanReset = false);

/// <summary>What the level-up screen's controls do.</summary>
public interface ILevelUpActions
{
    void HeroPicked(int hero);
    void UpgradePicked(int hero, string powerId);
    void AttributeChanged(int attribute, int value);
    void SuggestClicked();
    void ResetClicked();
    void ConfirmClicked();
    void DecideLaterClicked();
}

/// <summary>
/// The level-up screen (<c>LevelUpIlluminated</c>, plan M5.3): the hero's class path with the level marked, the upgrade pick (one socket on a power), the attribute points that can still move free and what changes,
/// with Confirm as the one primary and Decide later beside it. The points take one or five at a time, with a ladder of the free points, "Spend as suggested" and Reset (board <c>XpLevelUp</c>, plan M6.8). Everything shown comes from the server.
/// </summary>
public sealed class BzLevelUpScreen : UserControl
{
    private static readonly string[] Tints = ["#2f4a7a", "#7a3a2f", "#3f6b4e", "#6b4a7a", "#7a6b2f", "#2f6b6b"];

    public BzLevelUpScreen(LevelUpModel m, ILevelUpActions? actions)
    {
        var hero = m.Snapshot.Heroes[m.Hero];
        string first = CombatPresenterName(hero.Name);

        var tabs = Patterns.Tabs(m.Snapshot.Heroes.Select(h => (CombatPresenterName(h.Name), (string?)(Went(h) ? $"{h.FromLevel} → {h.Level}" : h.Level.ToString()))), m.Hero, actions is null ? null : i => actions.HeroPicked(i));
        var head = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 16,
            Children =
            {
                Parts.Portrait(64, Tints[m.Hero % Tints.Length]),
                CardUi.Place(new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        CardUi.Text(Went(hero) ? $"{first} · Level {hero.FromLevel} → {hero.Level}" : $"{first} · Level {hero.Level}", 30, 36, CardUi.Res("TableTitle"), FontWeight.Bold, title: true),
                        CardUi.Text(hero.Joined ? $"{hero.ClassName}. Joined at level {hero.Level}{(hero.Milestone is { } why ? $": {why}" : "")}. {hero.Gains}" : $"{hero.ClassName}. {hero.Gains}", 15, 20, CardUi.Res("TableMuted"), style: FontStyle.Italic),
                    },
                }, 1),
                CardUi.Place(new Border
                {
                    Background = CardUi.Res("PanelGradient"), Padding = new Thickness(10, 6), VerticalAlignment = VerticalAlignment.Center,
                    Child = XpKit.Bar(new XpBarModel(hero.Level, hero.Xp, hero.ToNext, "", FromLevel: Went(hero) ? hero.FromLevel : 0), XpBarSize.S, 260),
                }, 2),
                CardUi.Place(new Border { Background = CardUi.Res("PanelGradient"), Padding = new Thickness(8, 4, 8, 0), VerticalAlignment = VerticalAlignment.Center, Child = tabs }, 3),
            },
        };

        // the class path
        var steps = hero.Path;
        var track = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", steps.Select(_ => "*"))) };
        var line = new Border { Height = 1.5, Background = CardUi.Res("InkFaint"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(60, 22, 60, 0) };
        Grid.SetColumnSpan(line, steps.Count);
        track.Children.Add(line);
        for (var i = 0; i < steps.Count; i++)
        {
            var st = steps[i];
            bool now = st.State == "now";
            var medal = new Grid
            {
                Width = 44, Height = 44, HorizontalAlignment = HorizontalAlignment.Center,   // opaque: the line behind the path must not show through
                Children = { new BzMedallion { Diameter = 44, IconBrush = CardUi.Res(now ? "GiltInk" : "Ink") }, CardUi.Text(st.Level.ToString(), 20, 24, CardUi.Res(now ? "GiltInk" : st.State == "later" ? "InkSoft" : "Ink"), FontWeight.Bold, title: true).WithCentered() },
            };
            track.Children.Add(CardUi.Place(new StackPanel { Spacing = 4, Margin = new Thickness(4, 0), Children = { medal, CardUi.Text(st.Text, 12, 15, null, now ? FontWeight.Bold : FontWeight.Normal, wrap: true).WithCentered() } }, i));
        }
        var path = new BzFrame
        {
            Level = 2, Padding = new Thickness(18, 14),
            Content = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 16, Children = { CardUi.Text($"{hero.ClassName} path", 21, 24, null, FontWeight.Bold, title: true),
                        CardUi.Place(CardUi.Text("Powers are fixed by your class, so you can see the whole path.", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic).With(t => t.VerticalAlignment = VerticalAlignment.Bottom), 1) } },
                    track,
                },
            },
        };

        // the upgrade pick
        var upgrade = new StackPanel { Spacing = 6 };
        if (hero.UpgradeOpen)
        {
            upgrade.Children.Add(TownParts.Heading("Upgrade", "pick one power: +1 socket, up to 6"));
            foreach (var p in hero.Powers)
            {
                var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
                g.Children.Add(new StackPanel { Children = { CardUi.Text(p.Name, 16, 20, null, FontWeight.Bold, title: true), CardUi.Text(p.Why ?? p.Line, 13, 17, CardUi.Res("InkSoft")) } });
                var runes = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
                for (var i = 0; i < p.Sockets; i++) runes.Children.Add(TownParts.Rune(false, "Lapis"));
                if (p.CanUpgrade) runes.Children.Add(TownParts.Rune(true, "Gilt"));
                g.Children.Add(CardUi.Place(runes, 1));
                string id = p.Id;
                var frame = new BzFrame { Level = 1, State = p.CanUpgrade ? FrameState.Normal : FrameState.Locked, Margin = new Thickness(4, 0), Padding = new Thickness(11, 7), Content = g };
                if (actions is not null && p.CanUpgrade)
                {
                    frame.Cursor = new global::Avalonia.Input.Cursor(global::Avalonia.Input.StandardCursorType.Hand);
                    frame.PointerPressed += (_, _) => actions.UpgradePicked(hero.Id, id);
                }
                upgrade.Children.Add(frame);
            }
            upgrade.Children.Add(Patterns.Detail("Gilt diamond: the socket you gain. More sockets only matter if you have runes and essence for them."));
        }
        else
        {
            upgrade.Children.Add(TownParts.Heading("Upgrade", hero.UpgradesEarned > 0 ? $"{hero.UpgradesPicked} of {hero.UpgradesEarned} picked" : "none yet"));
            int nextAt = hero.Path.Where(s => s.State == "later" && s.Text.StartsWith("Upgrade")).Select(s => s.Level).DefaultIfEmpty(0).Min();
            upgrade.Children.Add(Patterns.Detail(hero.UpgradesEarned > 0 && hero.Path.Any(s => s.State == "now" && s.Text.StartsWith("Upgrade"))
                ? "The upgrade is picked. Sockets on a power hold runes from the forge."
                : nextAt > 0 ? $"No upgrade at this level. The next one comes at level {nextAt}." : "No more upgrades on this path."));
            foreach (var p in hero.Powers.Where(p => p.Sockets > 0).Take(8))
            {
                var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
                g.Children.Add(new StackPanel { Children = { CardUi.Text(p.Name, 16, 20, null, FontWeight.Bold, title: true), CardUi.Text(p.Line, 13, 17, CardUi.Res("InkSoft")) } });
                var runes = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
                for (var i = 0; i < p.Sockets; i++) runes.Children.Add(TownParts.Rune(false, "Lapis"));
                g.Children.Add(CardUi.Place(runes, 1));
                upgrade.Children.Add(new BzFrame { Level = 1, State = FrameState.Locked, Margin = new Thickness(4, 0), Padding = new Thickness(11, 7), Content = g });
            }
        }

        // the attribute points
        var points = new StackPanel { Spacing = 5, Children = { TownParts.Heading("Attribute points", m.Attributes.Count == 0 ? "loading" : m.Free > 0 ? $"{m.Free} free to place" : "all placed") } };
        if (m.Free > 0) points.Children.Add(Counter(m, hero));
        Rows = [];
        var added = m.Added ?? [];
        for (var i = 0; i < m.Attributes.Count; i++)
        {
            int index = i;
            var attr = m.Attributes[i];
            int more = i < added.Count ? added[i] : 0;
            BzButton Step(string label, int value, bool enabled)
            {
                var b = new BzButton { Content = label, Kind = ButtonKind.Secondary, Size = ButtonSize.Small, MinWidth = 40, IsEnabled = enabled && !m.Busy };
                if (actions is not null) b.Click += (_, _) => actions.AttributeChanged(index, value);
                return b;
            }
            var less = Step("−", attr.Value - 1, attr.Value > attr.Min);
            var one = Step("+1", attr.Value + 1, attr.Value < attr.Max);
            var five = Step("+5", Math.Min(attr.Max, attr.Value + 5), attr.Value < attr.Max);
            Rows.Add((less, one, five));
            var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { CardUi.Text(attr.Name, 16, 20, null, FontWeight.Bold, title: true) } }, CardUi.Text(attr.Voice, 13, 17, CardUi.Res("InkSoft"), style: FontStyle.Italic) } };
            if (more is > 0 and <= 8) ((StackPanel)name.Children[0]).Children.Add(Diamonds(more, more).With(d => d.VerticalAlignment = VerticalAlignment.Center));   // more would crowd the name; the number says it
            var value = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Children = { CardUi.Text(attr.Value.ToString(), 20, 24, null, FontWeight.Bold).With(t => t.HorizontalAlignment = HorizontalAlignment.Right) },
            };
            if (more != 0) value.Children.Add(CardUi.Text((more > 0 ? "+" : "−") + Math.Abs(more), 13, 16, CardUi.Hex(XpKit.GiltInk), FontWeight.Bold).With(t => t.HorizontalAlignment = HorizontalAlignment.Right));
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8 };
            row.Children.Add(name);
            row.Children.Add(CardUi.Place(value, 1));
            row.Children.Add(CardUi.Place(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { less, one, five } }, 2));
            points.Children.Add(new BzFrame { Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(10, 3), Content = row });
        }
        Suggest = new BzButton { Content = "Spend as suggested", Kind = ButtonKind.Secondary, Size = ButtonSize.Small, IsEnabled = m.CanSuggest && !m.Busy };
        Reset = new BzButton { Content = "Reset", Kind = ButtonKind.Ghost, Size = ButtonSize.Small, IsEnabled = m.CanReset && !m.Busy };
        if (actions is not null) { Suggest.Click += (_, _) => actions.SuggestClicked(); Reset.Click += (_, _) => actions.ResetClicked(); }
        points.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { Suggest, Reset } });
        points.Children.Add(Patterns.Detail(m.PointsNote));

        // what changes
        var changes = new StackPanel { Spacing = 6, Children = { TownParts.Heading("What changes") } };
        var list = new StackPanel();
        foreach (var c in m.Changes) list.Children.Add(HeroParts.Change(c.Label, c.Was, c.Now, c.Dir));
        changes.Children.Add(list);
        if (m.GearLine is { } gear) changes.Children.Add(Patterns.Detail(gear));
        var gained = hero.Path.Where(s => s.State == "now").ToList();
        if (gained.Count > 0)
        {
            var got = new StackPanel { Spacing = 2, Children = { CardUi.Caps(gained.Count == 1 && !(hero.Level - hero.FromLevel > 1) ? "Gained with this level" : "Gained with these levels") } };
            foreach (var s in gained) got.Children.Add(CardUi.Text($"Level {s.Level} · {s.Text}", 14, 19, wrap: true));
            changes.Children.Add(got);
        }
        if (hero.Path.FirstOrDefault(s => s.State == "later") is { } next)
            changes.Children.Add(new BzFrame
            {
                Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(11, 8),
                Content = new StackPanel { Spacing = 2, Children = { CardUi.Caps($"Coming at level {next.Level}"), CardUi.Text(next.Text + ".", 14, 19, wrap: true) } },
            });

        var cols = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 14, Height = 472 };
        cols.Children.Add(Patterns.Panel(upgrade, double.NaN));
        cols.Children.Add(CardUi.Place(Patterns.Panel(points, double.NaN), 1));
        cols.Children.Add(CardUi.Place(Patterns.Panel(changes, double.NaN), 2));

        Later = new BzButton { Content = "Decide later", Kind = ButtonKind.Ghost, OnTable = true, IsEnabled = !m.Busy };
        Confirm = new BzButton { Content = $"Confirm level {hero.Level}", Kind = ButtonKind.Primary, OnTable = true, IsEnabled = m.CanConfirm && !m.Busy };
        if (actions is not null) { Later.Click += (_, _) => actions.DecideLaterClicked(); Confirm.Click += (_, _) => actions.ConfirmClicked(); }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Right, Children = { Later } };
        // the next hero who went up, after this one
        var waiting = Enumerable.Range(1, m.Snapshot.Heroes.Count - 1).Select(i => (m.Hero + i) % m.Snapshot.Heroes.Count).Where(i => Went(m.Snapshot.Heroes[i])).ToList();
        if (waiting.Count > 0)
        {
            int to = waiting[0];
            Next = new BzButton { Content = $"Next hero · {CombatPresenterName(m.Snapshot.Heroes[to].Name)}", Kind = ButtonKind.Secondary, OnTable = true, IsEnabled = !m.Busy };
            if (actions is not null) Next.Click += (_, _) => actions.HeroPicked(to);
            buttons.Children.Add(Next);
        }
        buttons.Children.Add(Confirm);

        var body = new StackPanel { Margin = new Thickness(10, 10), Spacing = 12, Children = { head, path, cols } };
        var note = m.Notice ?? m.WhyNot;
        if (note is not null) body.Children.Add(CardUi.Text(note, 14, 19, CardUi.Res("Rubric"), wrap: true));
        body.Children.Add(buttons);
        Content = body;
    }

    private static bool Went(LevelUpHeroDto h) => h.FromLevel > 0 && h.Level > h.FromLevel;

    private static Control Diamonds(int filled, int of)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        for (var i = 0; i < of; i++)
            row.Children.Add(new global::Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse("M5 0.6 L9.4 5 L5 9.4 L0.6 5 Z"), Width = 10, Height = 10, Stroke = CardUi.Hex(XpKit.GiltInk), StrokeThickness = 0.8, Fill = i < filled ? CardUi.Hex(XpKit.Gilt) : null,
            });
        return row;
    }

    /// <summary>"7 of 15 left" and the ladder: three diamonds a group, one group per level when the free points are exactly the levels' points. Past 20 the number alone.</summary>
    private static Control Counter(LevelUpModel m, LevelUpHeroDto hero)
    {
        var number = new StackPanel
        {
            MinWidth = 80,
            Children =
            {
                CardUi.Text(m.Left.ToString(), 26, 30, CardUi.Hex(XpKit.GiltInk), FontWeight.Bold).With(t => t.HorizontalAlignment = HorizontalAlignment.Center),
                CardUi.Caps($"of {m.Free} left").With(t => t.HorizontalAlignment = HorizontalAlignment.Center),
            },
        };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12, Children = { number } };
        if (m.Free <= 20)
        {
            bool perLevel = m.Free == 3 * (hero.Level - hero.FromLevel);
            var ladder = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            int spent = Math.Clamp(m.Free - m.Left, 0, m.Free);
            for (var at = 0; at < m.Free; at += 3)
            {
                var group = new StackPanel { Spacing = 2, Margin = new Thickness(0, 2, 8, 2), Children = { Diamonds(Math.Clamp(spent - at, 0, 3), Math.Min(3, m.Free - at)) } };
                if (perLevel) group.Children.Add(CardUi.Text((hero.FromLevel + 1 + at / 3).ToString(), 11, 14, CardUi.Res("InkSoft")).With(t => t.HorizontalAlignment = HorizontalAlignment.Center));
                ladder.Children.Add(group);
            }
            row.Children.Add(CardUi.Place(ladder, 1));
        }
        return new Border { Padding = new Thickness(10, 3), BorderThickness = new Thickness(1), BorderBrush = CardUi.Res("Ink"), Background = new SolidColorBrush(Color.Parse(XpKit.Gilt), 0.08), Child = row };
    }

    private static string CombatPresenterName(string name) => Live.CombatPresenter.DisplayName(name).Split(' ').Last();

    public List<(BzButton Less, BzButton One, BzButton Five)> Rows { get; }
    public BzButton Suggest { get; }
    public BzButton Reset { get; }
    public BzButton? Next { get; }
    public BzButton Later { get; }
    public BzButton Confirm { get; }
}
