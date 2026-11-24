using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Controls;

internal static class HeroParts
{
    /// <summary>Kit .kv row with a change: "was" in soft ink, the new value green when better, rubric when worse (kit .up .down .was).</summary>
    public static Control Change(string label, string was, string now, int dir = 0)
    {
        var v = new TextBlock { FontSize = 15, FontWeight = FontWeight.Bold };
        v.Inlines!.Add(new Run(was + " to ") { FontWeight = FontWeight.Normal, Foreground = CardUi.Res("InkSoft") });
        v.Inlines.Add(new Run(now) { Foreground = dir > 0 ? CardUi.Res("Verdigris") : dir < 0 ? CardUi.Res("Rubric") : CardUi.Res("Ink") });
        return new Border
        {
            BorderBrush = CardUi.Res("RuleSoft"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 5),
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text(label, 15, 22), CardUi.Place(v, 1) } },
        };
    }

    /// <summary>An attribute row with "was", a stepper and an optional delta (kit: stepper in a Level 1 frame).</summary>
    public static Control Attribute(string name, string voice, int value, string? was = null, string? delta = null)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"), ColumnSpacing = 12 };
        g.Children.Add(new StackPanel { Children = { CardUi.Text(name, 16, 20, null, FontWeight.Bold, title: true), CardUi.Text(voice, 13, 17, CardUi.Res("InkSoft"), style: FontStyle.Italic) } });
        if (was is not null) g.Children.Add(CardUi.Place(CardUi.Text(was, 13, 17, CardUi.Res("InkSoft")).With(t => t.VerticalAlignment = VerticalAlignment.Center), 1));
        g.Children.Add(CardUi.Place(new BzStepper { Value = value, Minimum = 2, Maximum = 30, VerticalAlignment = VerticalAlignment.Center }, 2));
        if (delta is not null) g.Children.Add(CardUi.Place(CardUi.Text(delta, 15, 19, CardUi.Res("Verdigris"), FontWeight.Bold).With(t => t.VerticalAlignment = VerticalAlignment.Center), 3));
        return new BzFrame { Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(11, 7), Content = g };
    }

    public static Control Note(string bold, string text, bool good)
    {
        var t = new TextBlock { FontSize = 14, LineHeight = 19, TextWrapping = TextWrapping.Wrap };
        t.Inlines!.Add(new Run(bold + " ") { FontWeight = FontWeight.Bold });
        t.Inlines.Add(new Run(text));
        return new Border { Background = new SolidColorBrush(Color.Parse(good ? "#3f6b4e" : "#9e2a1f"), good ? 0.11 : 0.09), Padding = new Thickness(12, 8), Child = t };
    }
}

/// <summary>The Party hall respec (kit screen "Party hall · Respec"): attribute steppers and the upgrade pick on the left, the change and cost on
/// the right. <paramref name="withDialog"/> adds the preview dialog (kit "Respec preview"). Mock content.</summary>
public sealed class BzRespec : UserControl
{
    public BzRespec(bool withDialog = false)
    {
        var left = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    Children = { TownParts.Title("Respec", "Move attribute points and the upgrade pick. Only in town."), CardUi.Place(Patterns.Tabs([("Brann", null), ("Isolde", null), ("Kess", null), ("Orm", null)], 1), 1) },
                },
                TownParts.Heading("Attributes", "free points 0 of 12"),
                Patterns.Detail("All 12 free points are placed. Race and class points are fixed: +1 Mind from the Elf, +2 Mind or Might from the Wizard. You can move the 12 free points and the class points."),
                HeroParts.Attribute("Mind", "Wizard pair · attack and Will", 14, "was 13", "+1"),
                Patterns.Detail("Mind sets Will and the attack of every power you use. The floor is 7 at level 10."),
                HeroParts.Attribute("Might", "Wizard pair · Fortitude", 11, "was 12"),
                HeroParts.Note("Might below 11 takes the robe off.", "The cloth robe (tier 4) would go to the stash and Armor Class fall from 16 to 10 until you wear gear that fits.", good: false),
                HeroParts.Attribute("Agility", "Off pair · Reflex, your weak save", 11),
                TownParts.Heading("Upgrade pick"),
                new BzFrame
                {
                    Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(11, 8),
                    Content = new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12,
                        Children = { CardUi.Text("Level 8 upgrade: Gravity Well, +1 socket", 15, 20, wrap: true), CardUi.Place(new BzButton { Content = "Move to another power", Size = ButtonSize.Small }, 1) },
                    },
                },
            },
        };

        var right = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                TownParts.Heading("After the change"),
                new StackPanel
                {
                    Children =
                    {
                        HeroParts.Change("Fortitude", "22", "21", -1), HeroParts.Change("Reflex", "21", "21"), HeroParts.Change("Will", "23", "24", 1),
                        HeroParts.Change("Armor Class", "16", "16"), HeroParts.Change("Attack", "+14", "+15", 1), HeroParts.Change("Damage", "13", "13"),
                    },
                },
                CardUi.Text("Gear check: the cloth robe still fits (Might 11).", 14, 19, CardUi.Res("Verdigris")),
                TownParts.Heading("Cost"),
                Parts.Kv("Respec Isolde", "54", total: true),
                Patterns.Detail("Whole party: 216 loot. Respec costs 1.5 times the creature cost for each hero; a party of four costs 6 times."),
                HeroParts.Note("Free undo for the last level-up.", "The 3 points of your last level-up can be moved again until you enter the next room. After that any change costs loot. Class, race, powers and passives never change.", good: true),
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0),
                    Children = { new BzButton { Content = "Cancel" }, new BzButton { Content = "Respec Isolde, 54 loot", Kind = ButtonKind.Primary } },
                },
            },
        };

        var main = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,520"), ColumnSpacing = 16, Margin = new Thickness(20, 16) };
        main.Children.Add(new BzTownNav(2));
        main.Children.Add(CardUi.Place(Patterns.Panel(left, double.NaN), 1));
        main.Children.Add(CardUi.Place(Patterns.Panel(right, double.NaN), 2));
        if (!withDialog) { Content = main; return; }

        Control Two(string a, params Control[] rows)
        {
            var s = new StackPanel { Children = { TownParts.Heading(a) } };
            foreach (var r in rows) s.Children.Add(r);
            return s;
        }
        var dialog = new BzFrame
        {
            Level = 3, State = FrameState.Current, Width = 760, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(33, 30, 33, 24),
            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    CardUi.Caps("Party hall", 11, "Rubric"),
                    Parts.Title("Respec Isolde?", 30),
                    CardUi.Text("Review the changes. Nothing is spent until you confirm.", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic),
                    new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 28,
                        Children =
                        {
                            Two("Attributes", HeroParts.Change("Mind", "13", "14", 1), HeroParts.Change("Might", "12", "11", -1), HeroParts.Change("Agility", "12", "12")),
                            CardUi.Place(Two("After the change", HeroParts.Change("Fortitude", "22", "21", -1), HeroParts.Change("Will", "23", "24", 1), HeroParts.Change("Attack", "+14", "+15", 1), HeroParts.Change("Armor Class", "16", "16")), 1),
                        },
                    },
                    HeroParts.Note("Gear check.", "The cloth robe (tier 4) still fits at Might 11. Nothing goes to the stash.", good: true),
                    Parts.Kv("Cost, 1.5 times the creature cost", "54", total: true),
                    CardUi.Text("You have 1,186. After: 1,132.", 13, 17, CardUi.Res("InkSoft")),
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right,
                        Children = { new BzButton { Content = "Go back" }, new BzButton { Content = "Confirm respec, 54 loot", Kind = ButtonKind.Primary } },
                    },
                },
            },
        };
        var root = new Grid();
        root.Children.Add(main);
        root.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#0a0705"), 0.55), Child = dialog });
        Content = root;
    }
}

/// <summary>Level up (kit screen "Level up"): the class path with the current level marked, the upgrade pick, attribute points and what changes,
/// with Confirm as the one primary. Mock content.</summary>
public sealed class BzLevelUp : UserControl
{
    public BzLevelUp()
    {
        var head = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 16,
            Children =
            {
                Parts.Portrait(64, "#2f4a7a"),
                CardUi.Place(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text("Isolde reaches level 8", 30, 36, CardUi.Res("TableTitle"), FontWeight.Bold, title: true), CardUi.Text("Elf Wizard. This level brings an upgrade and 3 attribute points.", 15, 20, CardUi.Res("TableMuted"), style: FontStyle.Italic) } }, 1),
                CardUi.Place(new Border { Background = CardUi.Res("PanelGradient"), Padding = new Thickness(8, 4, 8, 0), VerticalAlignment = VerticalAlignment.Center, Child = Patterns.Tabs([("Isolde", "8"), ("Brann", "9"), ("Kess", "9"), ("Orm", "9")], 0) }, 2),
            },
        };

        var steps = new[] { (1, "Thunderclap, Binding Mist, Spell Focus", 0), (3, "Shimmering Barrier, passive", 0), (5, "Gravity Well, attack", 0), (8, "Upgrade: +1 socket on a power", 1),
            (10, "Withering Wave, attack", 2), (12, "Upgrade", 3), (15, "Spell Mastery, passive", 3), (18, "Upgrade", 3), (20, "Reality Warp, attack", 3), (23, "Upgrade", 3), (26, "Singularity, attack", 3), (29, "Greater Barrier, passive", 3) };
        var track = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", steps.Select(_ => "*"))) };
        var line = new Border { Height = 1.5, Background = CardUi.Res("InkFaint"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(60, 22, 60, 0) };
        Grid.SetColumnSpan(line, steps.Length);
        track.Children.Add(line);
        for (var i = 0; i < steps.Length; i++)
        {
            var (lv, text, state) = steps[i];
            var medal = new Grid
            {
                Width = 44, Height = 44, HorizontalAlignment = HorizontalAlignment.Center, Opacity = state == 3 ? 0.7 : 1,
                Children = { new BzMedallion { Diameter = 44, IconBrush = CardUi.Res(state == 1 ? "GiltInk" : "Ink") }, CardUi.Text(lv.ToString(), 20, 24, CardUi.Res(state == 1 ? "GiltInk" : "Ink"), FontWeight.Bold, title: true).WithCentered() },
            };
            var cell = new StackPanel { Spacing = 4, Margin = new Thickness(4, 0), Children = { medal, CardUi.Text(text, 12, 15, null, state == 1 ? FontWeight.Bold : FontWeight.Normal, wrap: true).WithCentered() } };
            track.Children.Add(CardUi.Place(cell, i));
        }
        var path = new BzFrame
        {
            Level = 2, Padding = new Thickness(18, 14),
            Content = new StackPanel { Spacing = 10, Children = { new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 16, Children = { CardUi.Text("Wizard path", 21, 24, null, FontWeight.Bold, title: true), CardUi.Place(CardUi.Text("Powers are fixed by your class, so you can see the whole path.", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic).With(t => t.VerticalAlignment = VerticalAlignment.Bottom), 1) } }, track } },
        };

        Control Pick(string name, string sub, int sockets, int filled, bool disabled = false, bool gain = false)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
            g.Children.Add(new StackPanel { Children = { CardUi.Text(name, 16, 20, null, FontWeight.Bold, title: true), CardUi.Text(sub, 13, 17, CardUi.Res("InkSoft")) } });
            var runes = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            for (var i = 0; i < sockets; i++) runes.Children.Add(TownParts.Rune(i < filled, i < filled && gain ? "Gilt" : "Lapis"));
            g.Children.Add(CardUi.Place(runes, 1));
            return new BzFrame { Level = 1, State = disabled ? FrameState.Locked : FrameState.Normal, Margin = new Thickness(4, 0), Padding = new Thickness(11, 7), Content = g };
        }
        var upgrade = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                TownParts.Heading("Upgrade", "pick one power: +1 socket, up to 6"),
                Pick("Thunderclap", "At-will, Close blast 3, 1 socket", 1, 0), Pick("Binding Mist", "Encounter, Area burst 1, 1 socket", 1, 0),
                Pick("Gravity Well", "Encounter, Area burst 2, 1 socket", 2, 2, gain: true),
                Pick("Force Dart", "The basic attack has no sockets", 0, 0, disabled: true), Pick("Spell Focus", "Passives have no sockets", 0, 0, disabled: true),
                Patterns.Detail("Gilt diamond: the socket you gain. More sockets only matter if you have runes and essence for them."),
            },
        };
        var points = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                TownParts.Heading("Attribute points", "3 to spend"),
                HeroParts.Attribute("Mind", "primary; cloth needs 8 at tier 3", 10, delta: "+1"),
                HeroParts.Attribute("Might", "second of the Mage pair", 9, delta: "+1"),
                HeroParts.Attribute("Agility", "off pair; floor rises to 6", 8, delta: "+1"),
                Patterns.Detail("You can move these points again, free, until you enter the next room. After that a respec in town costs loot."),
            },
        };
        var changes = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                TownParts.Heading("What changes"),
                new StackPanel
                {
                    Children =
                    {
                        HeroParts.Change("Hit points", "40", "45", 1), HeroParts.Change("Fortitude", "19", "20", 1), HeroParts.Change("Reflex, weak save", "18", "19", 1),
                        HeroParts.Change("Will", "20", "21", 1), HeroParts.Change("Attack, ranged", "+11", "+12", 1), HeroParts.Change("Gravity Well sockets", "1", "2", 1),
                    },
                },
                Patterns.Detail("Armor Class stays 13: cloth tier 3 until level 10. Weapon tier D2 until 10."),
                new BzFrame
                {
                    Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(11, 8),
                    Content = new StackPanel { Spacing = 2, Children = { CardUi.Caps("Coming at level 10"), CardUi.Text("Withering Wave, tier 2. Cloth armor tier 4, +3 armor, needs Mind and Might 11. Aura radius grows from 4 to 5 squares.", 14, 19, wrap: true) } },
                },
            },
        };

        var cols = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 16, Height = 440 };
        cols.Children.Add(Patterns.Panel(upgrade, double.NaN));
        cols.Children.Add(CardUi.Place(Patterns.Panel(points, double.NaN), 1));
        cols.Children.Add(CardUi.Place(Patterns.Panel(changes, double.NaN), 2));

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Right,
            Children = { new BzButton { Content = "Decide later", Kind = ButtonKind.Ghost, OnTable = true }, new BzButton { Content = "Confirm level 8", Kind = ButtonKind.Primary, OnTable = true } },
        };
        Content = new StackPanel { Margin = new Thickness(20, 14), Spacing = 14, Children = { head, path, cols, buttons } };
    }
}
