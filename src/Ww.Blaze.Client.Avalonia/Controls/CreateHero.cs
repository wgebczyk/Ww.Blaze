using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;
using Ww.Blaze.Protocol;

using Ww.Blaze.Client.Avalonia.Text;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>What the player has picked so far on the new hero screen. Null means not chosen yet.</summary>
public sealed record NewHeroState(string? Race, string? Aura, string Armor, string? Class, string? RacePoint, string? ClassPoint, string Name);

/// <summary>What the new hero screen draws: the options from the server, the picks, the starting numbers the server computed for them and a notice.</summary>
public sealed record NewHeroModel(HeroOptionsReply Options, NewHeroState State, HeroNumbersDto? Numbers, string? Notice = null, bool Busy = false);

/// <summary>What the new hero screen's controls do.</summary>
public interface INewHeroActions
{
    void RacePicked(string id);
    void AuraPicked(string side);
    void ArmorTabPicked(string armor);
    void ClassPicked(string id);
    void RacePointPicked(string attribute);
    void ClassPointPicked(string attribute);
    /// <summary>The name changed; the screen is not rebuilt (the field would lose the cursor).</summary>
    void NameChanged(string name);
    void RecruitClicked();
    void BackClicked();
}

/// <summary>
/// The new hero screen (<c>CreateHeroIlluminated</c>, plan M5.2): four Level 2 steps (race, aura, class, attributes) and a Level 1 bar with the name and the one primary.
/// A picked option is the Current Level 1 frame. Recruit is disabled until every step is done. All numbers come from the server.
/// </summary>
public sealed class BzCreateHero : UserControl
{
    private static readonly (string Armor, string Tab)[] Tabs = [("heavy", "Fighter"), ("light", "Rogue"), ("cloth", "Mage")];

    private static string PairCaption(string a, string b) => (a, b) switch
    {
        ("Might", "Agility") => "Might + Agility · front line",
        ("Agility", "Mind") => "Agility + Mind · range and trickery",
        _ => "Mind + Might · durability",
    };

    public BzCreateHero(NewHeroModel m, INewHeroActions? actions)
    {
        var o = m.Options;
        var st = m.State;
        var race = o.Races.FirstOrDefault(r => r.Id == st.Race);
        var cls = o.Classes.FirstOrDefault(c => c.Id == st.Class);

        // 1 Race, grouped by attribute pair
        var raceCol = new StackPanel { Spacing = 10, Children = { Patterns.StepHeader(1, "Race", "Speed and one aura") } };
        foreach (var pair in o.Races.GroupBy(r => (r.First, r.Second)))
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 4 };
            foreach (var r in pair)
            {
                var id = r.Id;
                g.Children.Add(CardUi.Place(Patterns.Choice(r.Name, $"Speed {r.Speed}", selected: r.Id == st.Race, onClick: actions is null ? null : () => actions.RacePicked(id)), g.Children.Count));
            }
            raceCol.Children.Add(new StackPanel { Spacing = 4, Children = { CardUi.Caps(PairCaption(pair.Key.First, pair.Key.Second)), g } });
        }
        raceCol.Children.Add(Patterns.Detail($"A race gives {1} attribute point (either attribute of its pair), speed and an aura. Any race can take any class."));

        // 2 Aura
        var auraCol = new StackPanel { Spacing = 8, Children = { Patterns.StepHeader(2, "Aura", "Pick one, it cannot change") } };
        if (race is null) auraCol.Children.Add(Patterns.Detail("Pick a race first."));
        else
            foreach (var a in new[] { race.Ally, race.Enemy })
            {
                var side = a.Side;
                auraCol.Children.Add(Patterns.Choice(a.Name, sub: a.Text, selected: side == st.Aura, chip: side == "Ally" ? ("Ally aura", TagKind.AllyAura) : ("Enemy aura", TagKind.EnemyAura),
                    onClick: actions is null ? null : () => actions.AuraPicked(side)));
            }
        auraCol.Children.Add(Patterns.Detail("Radius 3 now, 4 from level 4, 5 from level 10, 6 from level 20."));

        // 3 Class
        var classCol = new StackPanel { Spacing = 8, Children = { Patterns.StepHeader(3, "Class", "Archetype sets pair and armor") } };
        classCol.Children.Add(Patterns.Tabs(Tabs.Select(t => (t.Tab, (string?)t.Armor)), Math.Max(0, Array.FindIndex(Tabs, t => t.Armor == st.Armor)),
            actions is null ? null : i => actions.ArmorTabPicked(Tabs[i].Armor)));
        foreach (var c in o.Classes.Where(c => c.Armor == st.Armor))
        {
            var id = c.Id;
            classCol.Children.Add(Patterns.Choice(c.Name, sub: c.Summary, selected: c.Id == st.Class, onClick: actions is null ? null : () => actions.ClassPicked(id)));
        }
        if (cls is not null)
        {
            var powers = new StackPanel { Spacing = 3, Children = { CardUi.Caps($"{cls.Name} at level 1") } };
            foreach (var p in cls.Powers)
                powers.Children.Add(new StackPanel { Children = { CardUi.Text(p.Name, 15, 19, null, FontWeight.Bold), CardUi.Text(p.Line, 13, 17, CardUi.Res("InkSoft"), wrap: true) } });
            classCol.Children.Add(powers);
        }

        // 4 Attributes
        var attrCol = new StackPanel { Spacing = 8, Children = { Patterns.StepHeader(4, "Attributes", $"{o.Points} points at level 1") } };
        if (race is null || cls is null) attrCol.Children.Add(Patterns.Detail("Pick a race and a class to place the points."));
        else
        {
            string[] racePair = [race.First, race.Second], classPair = [cls.Primary, cls.Second];
            int rp = Math.Max(0, Array.IndexOf(racePair, st.RacePoint)), cp = Math.Max(0, Array.IndexOf(classPair, st.ClassPoint));
            attrCol.Children.Add(new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Caps("Where the points go"), CardUi.Place(CardUi.Text($"{3 * o.Floor} {Words.Minimum}, 1 race, 2 class", 13, 17, CardUi.Res("InkSoft")), 1) } },
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text($"{race.Name} point", 15, 30), CardUi.Place(Patterns.Seg(racePair, rp, actions is null ? null : i => actions.RacePointPicked(racePair[i])), 1) } },
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text("Class points", 15, 30), CardUi.Place(Patterns.Seg(classPair.Select(a => $"{a} +2"), cp, actions is null ? null : i => actions.ClassPointPicked(classPair[i])), 1) } },
                },
            });
            foreach (var (name, value) in new[] { ("Might", m.Numbers?.Might), ("Agility", m.Numbers?.Agility), ("Mind", m.Numbers?.Mind) })
                attrCol.Children.Add(new BzFrame
                {
                    Level = 1, Padding = new Thickness(11, 3), Margin = new Thickness(4, 0),
                    Content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text(name, 16, 22, null, FontWeight.Bold, title: true), CardUi.Place(CardUi.Text(value?.ToString() ?? "", 18, 22, null, FontWeight.Bold), 1) } },
                });
            if (m.Numbers is { } n)
                attrCol.Children.Add(new StackPanel
                {
                    Children =
                    {
                        CardUi.Caps("Starting numbers"),
                        Parts.Kv($"Fortitude · from Might {n.Might}", n.Fortitude.ToString()), Parts.Kv("Reflex · from Agility " + n.Agility, n.Reflex.ToString()), Parts.Kv($"Will · from Mind {n.Mind}", n.Will.ToString()),
                        Parts.Kv("Armor Class", n.ArmorClass.ToString()), Parts.Kv(n.AttackLabel, (n.Attack >= 0 ? "+" : "") + n.Attack), Parts.Kv("Hit points", n.Hp.ToString()),
                    },
                });
        }

        var panels = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 12, Height = 700 };
        var col = 0;
        foreach (var p in new Control[] { raceCol, auraCol, classCol, attrCol }) panels.Children.Add(CardUi.Place(Patterns.Panel(p, double.NaN), col++));

        // the bar: name, summary, Recruit
        NameBox = new TextBox { Text = st.Name, MaxLength = 20, PlaceholderText = "Name your hero", FontSize = 20, FontWeight = FontWeight.Bold, BorderThickness = new Thickness(0, 0, 0, 1.5), Background = Brushes.Transparent, Foreground = CardUi.Res("Ink"), Padding = new Thickness(0, 2) };
        // The default text box theme turns dark when hovered or focused; on paper the field stays an ink line on the bar in every state.
        foreach (var key in new[] { "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused", "TextControlBackgroundDisabled" })
            NameBox.Resources[key] = Brushes.Transparent;
        foreach (var key in new[] { "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused" })
            NameBox.Resources[key] = CardUi.Res("Ink");
        foreach (var key in new[] { "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused" })
            NameBox.Resources[key] = CardUi.Res("Ink");
        NameBox.Resources["TextControlPlaceholderForeground"] = CardUi.Res("InkSoft");
        NameBox.Resources["TextControlPlaceholderForegroundPointerOver"] = CardUi.Res("InkSoft");
        NameBox.Resources["TextControlPlaceholderForegroundFocused"] = CardUi.Res("InkSoft");
        string RecruitText(string name) => cls is null || race is null ? "Recruit" : $"Recruit {(name.Trim().Length > 0 ? name.Trim() : "your hero")}, {race.Name} {cls.Name}";
        bool Ready(string name) => race is not null && cls is not null && st.Aura is not null && st.RacePoint is not null && st.ClassPoint is not null && name.Trim().Length > 0 && !m.Busy;
        Recruit = new BzButton { Content = RecruitText(st.Name), Kind = ButtonKind.Primary, IsEnabled = Ready(st.Name) };
        if (actions is not null) Recruit.Click += (_, _) => actions.RecruitClicked();
        NameBox.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty) return;
            string t = NameBox.Text ?? "";
            Recruit.Content = RecruitText(t);
            Recruit.IsEnabled = Ready(t);
            actions?.NameChanged(t);
        };
        string summary = race is null || cls is null ? "Pick a race, an aura, a class and the attribute points." : $"{race.Name} {cls.Name}" + (st.Aura is null ? "" : " · " + (st.Aura == "Ally" ? race.Ally.Name : race.Enemy.Name)) + (m.Numbers is { } nn ? $" · {nn.Hp} HP" : "");
        var left = new StackPanel { Spacing = 2, Width = 300, Children = { CardUi.Caps("Name"), NameBox } };
        var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2, Children = { CardUi.Text(summary, 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic) } };
        if (m.Notice is { } notice) middle.Children.Add(CardUi.Text(notice, 13, 17, CardUi.Res("Rubric"), wrap: true));
        Back = new BzButton { Content = Words.Cancel, Kind = ButtonKind.Ghost };
        if (actions is not null) Back.Click += (_, _) => actions.BackClicked();
        var bar = new BzFrame
        {
            Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(18, 10),
            Content = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 24,
                Children = { left, CardUi.Place(middle, 1), CardUi.Place(Back, 2), CardUi.Place(Recruit, 3) },
            },
        };
        Content = new StackPanel { Margin = new Thickness(10, 10), Spacing = 10, Children = { panels, bar } };
    }

    public TextBox NameBox { get; }
    public BzButton Recruit { get; }
    public BzButton Back { get; }
}
