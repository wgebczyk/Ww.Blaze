using Ww.Blaze.Client.Avalonia.Models;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Protocol;

using Ww.Blaze.Client.Avalonia.Text;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>One stop of the road to town. <paramref name="Done"/> is a level already won.</summary>
public sealed record PrologueStop(int Level, string Name, string Voice, bool Now, bool Done, bool Group = false);

/// <summary>What the prologue screen draws (plan M5.4). The story text is a placeholder until the story is written.</summary>
public sealed record PrologueModel(int Level, IReadOnlyList<PrologueStop> Stops, string Caption, string Title, string Body, string Rooms, IReadOnlyList<(string Head, string Line, string Detail)> Notes,
    IReadOnlyList<string> Party, string Begin, bool CanBegin, string? Notice);

/// <summary>What the prologue screen's button does.</summary>
public interface IPrologueActions
{
    void BeginClicked();
}

/// <summary>
/// The prologue level intro (<c>PrologueIlluminated</c>, plan M5.4): the road to town as five numbered levels with the current one marked, the story card, the rules notes of the prologue and the party so far, with
/// Begin as the one primary.
/// </summary>
public sealed class BzPrologueScreen : UserControl
{
    public BzPrologueScreen(PrologueModel m, IPrologueActions? actions)
    {
        Control Stop(PrologueStop s)
        {
            var medal = new Grid
            {
                Width = 44, Height = 44, HorizontalAlignment = HorizontalAlignment.Center, Opacity = s.Now ? 1 : s.Done ? 0.85 : 0.7,
                Children = { new BzMedallion { Diameter = 44, IconBrush = CardUi.Res(s.Now ? "GiltInk" : "Ink") }, CardUi.Text(s.Group ? (s.Done ? "✓" : "") : s.Level.ToString(), 20, 24, CardUi.Res(s.Now ? "GiltInk" : "Ink"), FontWeight.Bold, title: true).WithCentered() }   // a quest has no number: the order is the player's,
            };
            return new StackPanel
            {
                Width = s.Group ? 150 : 170, Spacing = 4, Opacity = s.Now ? 1 : 0.7,
                Children = { medal, CardUi.Text(s.Name, 13, 15, null, s.Now ? FontWeight.Bold : FontWeight.Normal).WithCentered() },
            }.With(p => { if (s.Voice.Length > 0) p.Children.Add(CardUi.Text(s.Voice, 13, 16, CardUi.Res("InkSoft"), style: FontStyle.Italic).WithCentered()); });
        }
        var track = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        for (var i = 0; i < m.Stops.Count;)
        {
            if (i > 0) track.Children.Add(new Border { Width = 40, Height = 1.5, Background = CardUi.Res("InkFaint"), Margin = new Thickness(0, 22 + (m.Stops[i].Group ? 14 : 0), 0, 0), VerticalAlignment = VerticalAlignment.Top });
            if (!m.Stops[i].Group) { track.Children.Add(Stop(m.Stops[i++])); continue; }
            // the quests stand side by side in one box, joined to the road once: they can be done in any order
            var group = new StackPanel { Orientation = Orientation.Horizontal };
            while (i < m.Stops.Count && m.Stops[i].Group) group.Children.Add(Stop(m.Stops[i++]));
            track.Children.Add(new BzFrame { Level = 1, Padding = new Thickness(8, 6), Content = new StackPanel { Spacing = 4, Children = { CardUi.Caps("Quests, in any order").WithCentered(), group } } });
        }
        var road = new BzFrame
        {
            Level = 2, Padding = new Thickness(15, 11),
            Content = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text("The road to town", 23, 27, null, FontWeight.Bold, title: true), CardUi.Place(CardUi.Text("The party grows from one hero to four", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic), 1) } },
                    track,
                },
            },
        };

        var story = new BzFrame
        {
            Level = 2, Padding = new Thickness(25, 22), VerticalAlignment = VerticalAlignment.Top,   // sized to its text, not to the column (L6)
            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Caps(m.Caption), CardUi.Place(Parts.Stamp("Placeholder"), 1) } },
                    Parts.Title(m.Title),
                    Parts.Body(m.Body),
                    Parts.Rule(),
                    CardUi.Text(m.Rooms, 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true),
                },
            },
        };

        // a note is its title and one line; the detail is the tip (V3)
        Control Note(string head, string line, string detail) => new BzFrame
        {
            Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(13, 9),
            Content = new StackPanel { Spacing = 2, Children = { CardUi.Text(head, 17, 21, null, FontWeight.Bold, title: true), CardUi.Text(line, 15, 20, wrap: true) } },
        }.With(f => { if (detail.Length > 0) ToolTip.SetTip(f, CardUi.Text(detail, 14, 19, wrap: true).With(t => t.MaxWidth = 340)); });
        var party = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        for (var i = 0; i < m.Party.Count; i++) party.Children.Add(CardUi.HeroLetter(Live.HeroView.Letter(m.Party[i]), Live.HeroView.Tint(i), 30));
        var heroes = new BzFrame
        {
            Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(13, 9),
            Content = new StackPanel
            {
                Spacing = 6,
                Children = { CardUi.Caps("Your party"), party, CardUi.Text(string.Join(", ", m.Party), 14, 18, CardUi.Res("InkSoft"), wrap: true) },
            },
        };
        // the button ends on the frames' border line: their 4 px margin plus the room every frame keeps for its fleurons (UI review L5)
        Begin = new BzButton { Content = m.Begin, Kind = ButtonKind.Primary, OnTable = true, HorizontalAlignment = HorizontalAlignment.Right, IsEnabled = m.CanBegin, Margin = new Thickness(0, 0, 4 + BzFrame.Outset.Right, 0) };
        if (actions is not null) Begin.Click += (_, _) => actions.BeginClicked();
        var right = new StackPanel { Width = 420, Spacing = 16 };
        foreach (var (head, line, detail) in m.Notes) right.Children.Add(Note(head, line, detail));
        right.Children.Add(heroes);
        if (m.Notice is { } notice) right.Children.Add(CardUi.Text(notice, 14, 19, CardUi.Res("Rubric"), wrap: true));
        right.Children.Add(Begin);

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 16 };
        row.Children.Add(story);
        row.Children.Add(CardUi.Place(right, 1));
        Content = new StackPanel { Margin = new Thickness(20, 16), Spacing = 16, Children = { road, row } };
    }

    public BzButton Begin { get; }
}

/// <summary>What the "a hero joins" screen shows.</summary>
public sealed record HeroJoinsModel(HeroJoinsSnapshot Snapshot, string? Notice, bool Busy);

/// <summary>What the "a hero joins" screen's button does.</summary>
public interface IHeroJoinsActions
{
    void ContinueClicked();

    /// <summary>The points stay with the hero, to be placed from the hero sheet (M6.8).</summary>
    void LaterClicked();
}

/// <summary>
/// "A hero joins" (<c>HeroJoinsIlluminated</c>, plan M5.4): a Level 3 Current frame with the art placeholder, the scene text (a placeholder) and the new hero's card. The heroes join in a fixed order (decision D9); the board's
/// open question about choosing is dropped. A joiner above level 1 shows the level, the milestone behind it and the points waiting (board <c>XpRecruit</c>, plan M6.8).
/// </summary>
public sealed class BzHeroJoinsScreen : UserControl
{
    public BzHeroJoinsScreen(HeroJoinsModel m, IHeroJoinsActions? actions)
    {
        var s = m.Snapshot;
        string first = Live.HeroView.ShortName(s.Hero.Name);
        var party = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        for (var i = 0; i < 4; i++)
        {
            if (i >= s.Party.Count) { party.Children.Add(new Grid { Children = { new global::Avalonia.Controls.Shapes.Rectangle { Width = 30, Height = 30, RadiusX = 7, RadiusY = 7, Stroke = CardUi.Res("InkFaint"), StrokeThickness = 1.5, StrokeDashArray = [3, 2] } } }); continue; }
            string letter = Live.HeroView.Letter(s.Party[i]);
            bool on = i == s.Party.Count - 1;
            party.Children.Add(on
                ? new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(7), Background = CardUi.Hex(Live.HeroView.Tint(i)), BorderBrush = CardUi.Res("Ink"), BorderThickness = new Thickness(1.2), Child = CardUi.Text(letter, 15, 18, CardUi.Res("PaperHighlight"), FontWeight.Bold, title: true).WithCentered() }
                : CardUi.HeroLetter(letter, Live.HeroView.Tint(i), 30));
        }

        var card = new BzFrame
        {
            Level = 1, Padding = new Thickness(11, 9),
            Content = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 14,
                Children =
                {
                    CardUi.HeroLetter(Live.HeroView.Letter(s.Hero.Name), Live.HeroView.Tint(s.Party.Count - 1), 58),
                    CardUi.Place(new StackPanel
                    {
                        Children =
                        {
                            CardUi.Text(first, 20, 24, null, FontWeight.Bold, title: true),
                            CardUi.Text($"{s.RaceName} {s.ClassName} · level {s.HeroLevel}", 14, 18, CardUi.Res("InkSoft"), style: FontStyle.Italic),
                            CardUi.Text($"{s.Hero.Hp} HP · {s.Powers.Count} attacks · Aura {s.AuraName}", 13, 17, CardUi.Res("InkSoft")),
                            CardUi.Text($"Armor Class {s.Hero.ArmorClass} · Fortitude {s.Hero.Fortitude} · Reflex {s.Hero.Reflex} · Will {s.Hero.Will}", 13, 17, CardUi.Res("InkSoft")),
                        },
                    }, 1),
                },
            },
        };

        bool levelled = s.HeroLevel > 1;
        Continue = new BzButton { Content = levelled && s.FreePoints > 0 ? $"Spend {s.FreePoints} points" : "Continue", Kind = ButtonKind.Primary, IsEnabled = !m.Busy };
        if (actions is not null) Continue.Click += (_, _) => actions.ContinueClicked();
        var next = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        if (levelled && s.FreePoints > 0)
        {
            Later = new BzButton { Content = Words.Later, Kind = ButtonKind.Secondary, IsEnabled = !m.Busy };
            if (actions is not null) Later.Click += (_, _) => actions.LaterClicked();
            next.Children.Add(Later);
        }
        next.Children.Add(Continue);
        var text = new StackPanel
        {
            Spacing = levelled ? 8 : 12,
            Children =
            {
                CardUi.Caps($"{Words.Floor(s.NextLevel)} begins", 11, "Rubric"),
                Parts.Title($"{first} joins the party", 40),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { CardUi.Caps("Story"), Parts.Stamp("Placeholder") } },
                Parts.Body($"[Short scene: how {first} meets the party and why they come along. Not written yet.]"),
                Parts.Rule(),
                card,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { CardUi.Caps("Party"), party, CardUi.Text($"{s.Party.Count} of 4", 15, 20, null, FontWeight.Bold) } },
            },
        };
        if (levelled)
        {
            var reason = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, Children = { CardUi.Text($"Joins at level {s.HeroLevel}", 24, 28, CardUi.Hex(XpKit.GiltInk), FontWeight.Bold, title: true) } };
            if (s.Milestone is { } milestone) reason.Children.Add(CardUi.Text($"Milestone: {milestone}", 13, 17, CardUi.Res("InkSoft"), style: FontStyle.Italic).With(t => t.HorizontalAlignment = HorizontalAlignment.Right));
            text.Children.Add(reason);
            text.Children.Add(XpKit.Bar(new XpBarModel(s.HeroLevel, 0, s.ToNext, "", FromLevel: 1), XpBarSize.M, 520).With(c => c.HorizontalAlignment = HorizontalAlignment.Left));
            if (s.FreePoints > 0)
                text.Children.Add(new Border
                {
                    Padding = new Thickness(12, 8), BorderThickness = new Thickness(1), BorderBrush = CardUi.Hex(XpKit.Gilt), Background = new SolidColorBrush(Color.Parse(XpKit.Gilt), 0.08),
                    Child = CardUi.Text($"{s.FreePoints} attribute points are waiting. Powers for levels 1 to {s.HeroLevel} come with {first}.", 15, 20, wrap: true),
                });
        }
        if (m.Notice is { } notice) text.Children.Add(CardUi.Text(notice, 14, 19, CardUi.Res("Rubric"), wrap: true));
        text.Children.Add(next);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 34 };
        row.Children.Add(Parts.ArtPlaceholder(400, 480, Live.HeroView.Tint(s.Party.Count - 1)));
        row.Children.Add(CardUi.Place(text, 1));
        Content = new BzFrame
        {
            Level = 3, State = FrameState.Current, Width = 1100, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(45, 43), Content = row,
        };
    }

    public BzButton Continue { get; }
    public BzButton? Later { get; }
}
