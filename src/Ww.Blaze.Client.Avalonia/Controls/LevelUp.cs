using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Protocol;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>What the level-up screen draws (plan M5.3): the server's snapshot, the hero on show, and the pieces the presenter worked out from the server's preview of the attribute points.</summary>
public sealed record LevelUpModel(LevelUpSnapshot Snapshot, int Hero, IReadOnlyList<RespecAttributeModel> Attributes, string PointsNote, IReadOnlyList<RespecNumberModel> Changes, string? GearLine,
    bool CanConfirm, string? WhyNot, string? Notice, bool Busy);

/// <summary>What the level-up screen's controls do.</summary>
public interface ILevelUpActions
{
    void HeroPicked(int hero);
    void UpgradePicked(int hero, string powerId);
    void AttributeChanged(int attribute, int value);
    void ConfirmClicked();
    void DecideLaterClicked();
}

/// <summary>
/// The level-up screen (<c>LevelUpIlluminated</c>, plan M5.3): the hero's class path with the level marked, the upgrade pick (one socket on a power), the attribute points that can still move free and what changes,
/// with Confirm as the one primary and Decide later beside it. Everything shown comes from the server.
/// </summary>
public sealed class BzLevelUpScreen : UserControl
{
    private static readonly string[] Tints = ["#2f4a7a", "#7a3a2f", "#3f6b4e", "#6b4a7a", "#7a6b2f", "#2f6b6b"];

    public BzLevelUpScreen(LevelUpModel m, ILevelUpActions? actions)
    {
        var hero = m.Snapshot.Heroes[m.Hero];
        string first = CombatPresenterName(hero.Name);

        var tabs = Patterns.Tabs(m.Snapshot.Heroes.Select(h => (CombatPresenterName(h.Name), (string?)h.Level.ToString())), m.Hero, actions is null ? null : i => actions.HeroPicked(i));
        var head = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 16,
            Children =
            {
                Parts.Portrait(64, Tints[m.Hero % Tints.Length]),
                CardUi.Place(new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        CardUi.Text($"{first} reaches level {hero.Level}", 30, 36, CardUi.Res("TableTitle"), FontWeight.Bold, title: true),
                        CardUi.Text($"{hero.ClassName}. {hero.Gains}", 15, 20, CardUi.Res("TableMuted"), style: FontStyle.Italic),
                    },
                }, 1),
                CardUi.Place(new Border { Background = CardUi.Res("PanelGradient"), Padding = new Thickness(8, 4, 8, 0), VerticalAlignment = VerticalAlignment.Center, Child = tabs }, 2),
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
        var points = new StackPanel { Spacing = 8, Children = { TownParts.Heading("Attribute points", m.Attributes.Count == 0 ? "loading" : "3 to move, free") } };
        Steppers = [];
        for (var i = 0; i < m.Attributes.Count; i++)
        {
            int index = i;
            points.Children.Add(HeroParts.AttributeRow(m.Attributes[i], actions is null ? null : v => actions.AttributeChanged(index, v), out var stepper));
            Steppers.Add(stepper);
        }
        points.Children.Add(Patterns.Detail(m.PointsNote));

        // what changes
        var changes = new StackPanel { Spacing = 6, Children = { TownParts.Heading("What changes") } };
        var list = new StackPanel();
        foreach (var c in m.Changes) list.Children.Add(HeroParts.Change(c.Label, c.Was, c.Now, c.Dir));
        changes.Children.Add(list);
        if (m.GearLine is { } gear) changes.Children.Add(Patterns.Detail(gear));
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
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Right, Children = { Later, Confirm } };

        var body = new StackPanel { Margin = new Thickness(10, 10), Spacing = 12, Children = { head, path, cols } };
        var note = m.Notice ?? m.WhyNot;
        if (note is not null) body.Children.Add(CardUi.Text(note, 14, 19, CardUi.Res("Rubric"), wrap: true));
        body.Children.Add(buttons);
        Content = body;
    }

    private static string CombatPresenterName(string name) => Live.CombatPresenter.DisplayName(name).Split(' ').Last();

    public List<BzStepper> Steppers { get; }
    public BzButton Later { get; }
    public BzButton Confirm { get; }
}
