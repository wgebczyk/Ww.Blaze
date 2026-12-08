using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;

using Ww.Blaze.Client.Avalonia.Text;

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

    /// <summary>An attribute row for the live respec: the stepper is limited to the floor and to what the free points allow, and reports its new value.</summary>
    public static Control AttributeRow(RespecAttributeModel a, Action<int>? changed, out BzStepper stepper)
    {
        var step = new BzStepper { Value = a.Value, Minimum = a.Min, Maximum = a.Max, VerticalAlignment = VerticalAlignment.Center };
        if (changed is not null) step.ValueChanged += (_, _) => changed(step.Value);
        stepper = step;
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"), ColumnSpacing = 12 };
        g.Children.Add(new StackPanel { Children = { CardUi.Text(a.Name, 16, 20, null, FontWeight.Bold, title: true), CardUi.Text(a.Voice, 13, 17, CardUi.Res("InkSoft"), style: FontStyle.Italic) } });
        if (a.Was is not null) g.Children.Add(CardUi.Place(CardUi.Text(a.Was, 13, 17, CardUi.Res("InkSoft")).With(t => t.VerticalAlignment = VerticalAlignment.Center), 1));
        g.Children.Add(CardUi.Place(step, 2));
        g.Children.Add(CardUi.Place(CardUi.Text(a.Delta ?? "", 15, 19, CardUi.Res("Verdigris"), FontWeight.Bold).With(t => { t.VerticalAlignment = VerticalAlignment.Center; t.MinWidth = 26; }), 3));
        return new BzFrame { Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(11, 7), Content = g };
    }

    public static Control Note(string bold, string text, bool? good)
    {
        var t = new TextBlock { FontSize = 14, LineHeight = 19, TextWrapping = TextWrapping.Wrap };
        t.Inlines!.Add(new Run(bold + " ") { FontWeight = FontWeight.Bold });
        t.Inlines.Add(new Run(text));
        return new Border { Background = new SolidColorBrush(Color.Parse(good is null ? "#3a2a14" : good.Value ? "#3f6b4e" : "#9e2a1f"), good is null ? 0.07 : good.Value ? 0.11 : 0.09), Padding = new Thickness(12, 8), Child = t };
    }
}

/// <summary>What the party hall's buttons do (plan M4.6). The town navigation on the left is the town's own (<see cref="ITownActions"/>).</summary>
public interface IPartyHallActions : ITownActions
{
    /// <summary>A hero's tab.</summary>
    void HeroPicked(int hero);

    /// <summary>A stepper moved: the attribute (0 Might, 1 Agility, 2 Mind) and its new value.</summary>
    void AttributeChanged(int attribute, int value);

    /// <summary>Cancel: the hero's attributes go back to what they are now.</summary>
    void CancelClicked();

    /// <summary>The primary button: opens the preview dialog.</summary>
    void ConfirmClicked();

    /// <summary>The dialog's Go back.</summary>
    void DialogBack();

    /// <summary>The dialog's Confirm respec.</summary>
    void DialogConfirmed();
}

/// <summary>The Party hall respec (kit screen "Party hall · Respec"): attribute steppers and the upgrade pick on the left, the change and cost on
/// the right. The dialog is the kit's "Respec preview". The parameterless form shows the mock content.</summary>
public sealed class BzRespec : UserControl
{
    public BzRespec(bool withDialog = false) : this(MockRespec.Model(withDialog), null) { }

    public BzRespec(PartyHallModel m, IPartyHallActions? actions)
    {
        Control Tabs()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
            for (var i = 0; i < m.Tabs.Count; i++)
            {
                var on = i == m.Selected;
                var hero = i;
                var tab = new Border
                {
                    Height = 36, Padding = new Thickness(14, 0), BorderBrush = on ? CardUi.Res("Rubric") : Brushes.Transparent, BorderThickness = new Thickness(0, 0, 0, 2), Background = Brushes.Transparent,
                    Child = CardUi.Text(m.Tabs[i], 15, 20, CardUi.Res(on ? "Ink" : "InkSoft"), FontWeight.Bold, title: true).With(t => t.VerticalAlignment = VerticalAlignment.Center),
                };
                if (actions is not null) { tab.Cursor = new Cursor(StandardCursorType.Hand); tab.PointerPressed += (_, _) => actions.HeroPicked(hero); }
                row.Children.Add(tab);
                HeroTabs.Add(tab);
            }
            return new Border { BorderBrush = CardUi.Res("Rule"), BorderThickness = new Thickness(0, 0, 0, 1), Child = row };
        }

        var left = new StackPanel { Spacing = 8 };
        left.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { TownParts.Title(m.Title, m.Voice), CardUi.Place(Tabs(), 1) } });
        left.Children.Add(TownParts.Heading("Attributes", m.PointsNote));
        left.Children.Add(Patterns.Detail(m.Intro));
        for (var i = 0; i < m.Attributes.Count; i++)
        {
            var attribute = i;
            var row = HeroParts.AttributeRow(m.Attributes[i], v => actions?.AttributeChanged(attribute, v), out var stepper);
            Steppers.Add(stepper);
            left.Children.Add(row);
        }
        if (m.UpgradeText is { } up)
        {
            left.Children.Add(TownParts.Heading("Upgrade pick"));
            Move = new BzButton { Content = "Move to another power", Size = ButtonSize.Small, IsEnabled = false };
            ToolTip.SetTip(Move, "Moving an upgrade pick is not built yet.");
            left.Children.Add(new BzFrame
            {
                Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(11, 8),
                Content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Children = { CardUi.Text(up, 15, 20, wrap: true), CardUi.Place(Move, 1) } },
            });
        }

        var changes = new StackPanel();
        foreach (var n in m.Numbers) changes.Children.Add(HeroParts.Change(n.Label, n.Was, n.Now, n.Dir));
        Cancel = new BzButton { Content = "Cancel" };
        Confirm = new BzButton { Content = m.ConfirmText, Kind = ButtonKind.Primary, IsEnabled = m.CanConfirm };
        if (!m.CanConfirm && m.WhyNot is { } why) ToolTip.SetTip(Confirm, why);
        if (actions is not null) { Cancel.Click += (_, _) => actions.CancelClicked(); Confirm.Click += (_, _) => actions.ConfirmClicked(); }
        var right = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                TownParts.Heading("After the change"), changes, HeroParts.Note(m.Gear.Bold, m.Gear.Text, m.Gear.Good),
                TownParts.Heading("Cost"),
                Parts.Kv(m.CostLabel, m.CostValue, total: true),
                Patterns.Detail(m.CostDetail),
                HeroParts.Note(m.Undo.Bold, m.Undo.Text, m.Undo.Good),
            },
        };
        var rightButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0), Children = { Cancel, Confirm } };
        if (m.GearAlready is { } already) right.Children.Insert(3, Patterns.Detail(already));
        if (m.Notice is { } notice) right.Children.Add(CardUi.Text(notice, 13, 17, CardUi.Res("Rubric"), wrap: true));

        var cols = new Grid { ColumnDefinitions = new ColumnDefinitions("*,520"), ColumnSpacing = 16 };
        Nav = new BzTownNav(2, actions, 0, 1, 2, 3);
        cols.Children.Add(Patterns.Panel(left, double.NaN));
        cols.Children.Add(CardUi.Place(Patterns.Panel(BzTownNav.Docked(right, rightButtons), double.NaN), 1));
        var main = BzTownNav.Frame(Nav, cols);
        if (m.Dialog is not { } d) { Content = main; return; }

        Control Two(string a, IEnumerable<RespecNumberModel> rows)
        {
            var s = new StackPanel { Children = { TownParts.Heading(a) } };
            foreach (var r in rows) s.Children.Add(HeroParts.Change(r.Label, r.Was, r.Now, r.Dir));
            return s;
        }
        DialogBack = new BzButton { Content = d.BackText };
        DialogConfirm = new BzButton { Content = d.ConfirmText, Kind = ButtonKind.Primary };
        if (actions is not null) { DialogBack.Click += (_, _) => actions.DialogBack(); DialogConfirm.Click += (_, _) => actions.DialogConfirmed(); }
        var dialog = new BzFrame
        {
            Level = 3, State = FrameState.Current, Width = 760, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(33, 30, 33, 24),
            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    CardUi.Caps("Party hall", 11, "Rubric"),
                    Parts.Title(d.Title, 30),
                    CardUi.Text("Review the changes. Nothing is spent until you confirm.", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic),
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 28, Children = { Two("Attributes", d.Attributes), CardUi.Place(Two("After the change", d.Numbers), 1) } },
                    HeroParts.Note(d.Gear.Bold, d.Gear.Text, d.Gear.Good),
                    Parts.Kv(d.CostLabel, d.CostValue, total: true),
                    CardUi.Text(d.LootLine, 13, 17, CardUi.Res("InkSoft")),
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right, Children = { DialogBack, DialogConfirm } },
                },
            },
        };
        var root = new Grid();
        root.Children.Add(main);
        root.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#0a0705"), 0.55), Child = dialog });
        Content = root;
    }

    public BzTownNav? Nav { get; }
    public List<Border> HeroTabs { get; } = [];
    public List<BzStepper> Steppers { get; } = [];
    public BzButton Cancel { get; }
    public BzButton Confirm { get; }
    public BzButton? Move { get; }
    public BzButton? DialogBack { get; }
    public BzButton? DialogConfirm { get; }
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
            Children = { new BzButton { Content = Words.Later, Kind = ButtonKind.Ghost, OnTable = true }, new BzButton { Content = "Confirm level 8", Kind = ButtonKind.Primary, OnTable = true } },
        };
        Content = new StackPanel { Margin = new Thickness(20, 14), Spacing = 14, Children = { head, path, cols, buttons } };
    }
}
