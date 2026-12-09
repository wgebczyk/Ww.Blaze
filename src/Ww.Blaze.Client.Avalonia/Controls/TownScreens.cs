using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;

using Ww.Blaze.Client.Avalonia.Text;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>What the player can do in the town and the temple (M4.3). The controls raise these and know nothing else; the live presenter implements them.</summary>
public interface ITownActions
{
    /// <summary>The Temple tile (opens it from the square, or goes back to the square from the temple).</summary>
    void TempleClicked();

    /// <summary>The Party hall tile (opens it from the square or the temple, or goes back to the square from the party hall).</summary>
    void PartyHallClicked();

    /// <summary>The Forge tile (opens it, or goes back to the square from the forge).</summary>
    void ForgeTileClicked();

    /// <summary>The Stash tile (opens it, or goes back to the square from the stash).</summary>
    void StashTileClicked();

    /// <summary>Leave town: back to the world map.</summary>
    void LeaveTownClicked();

    /// <summary>The hero sheets (also the H key): runes are changed here.</summary>
    void HeroSheetsClicked();

    /// <summary>Cure on a hero row: all of his Wounds.</summary>
    void CureClicked(int hero);

    /// <summary>The Cure all Wounds button: opens the confirmation.</summary>
    void CureAllClicked();

    /// <summary>The confirmation's Cure all button.</summary>
    void CureAllConfirmed();

    /// <summary>The confirmation's Not now.</summary>
    void CureAllDismissed();

    /// <summary>The name of the quest that unlocks a place (0 temple, 1 forge, 2 party hall), or null when the place is open. A locked place shows the quest and reacts by choosing it (prologue, dungeon-runs.md 10).</summary>
    string? LockedQuest(int place) => null;

    /// <summary>The locked place whose quest is chosen (shown in the town panel).</summary>
    bool QuestSelected(int place) => false;

    /// <summary>A locked tile: choose its quest.</summary>
    void QuestClicked(int place) { }

    /// <summary>Begin quest on the quest briefing.</summary>
    void BeginQuestClicked() { }

    /// <summary>Not now on the quest briefing.</summary>
    void QuestDismissed() { }

    /// <summary>Why Leave town does not work yet (quests are left), or null.</summary>
    string? LeaveBlocked => null;
}

/// <summary>The town navigation (kit pattern "town nav"): a row of Level 2 tiles across the top of the main area, one per place with the open one Current, then Hero sheets and Leave town on the table. Only the places that are built react (<paramref name="built"/>); the
/// others stay dim until their step (M4.5 to M4.7).</summary>
public sealed class BzTownNav : UserControl
{
    public BzTownNav(int current, ITownActions? actions = null, params int[] built)
    {
        var places = new[]
        {
            ("Temple", "Cure Wounds for loot", "M12 20 C4 14 3 9 6 6.5 C9 4.5 11 6 12 8 C13 6 15 4.5 18 6.5 C21 9 20 14 12 20 Z"),
            ("Forge", "Forge, move and break runes", "M12 3 C9 8 6 11 6 15 a6 6 0 0 0 12 0 C18 11 15 8 12 3 Z"),
            ("Party hall", "Hero sheets, gear, respec", "M7 21 V4 M7 5 H18 L15 9 L18 13 H7"),
            ("Stash", "Runes not in a power", "M9 4 H15 L14 7 C18 9 19 14 18 18 C17 20 7 20 6 18 C5 14 6 9 10 7 Z M12 11 V16"),
        };
        // four equal tiles and a tall Leave town button, as on the boards; the hero sheets open from a party rail tile
        var list = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,Auto"), ColumnSpacing = 12 };
        for (var i = 0; i < places.Length; i++)
        {
            var (name, voice, icon) = places[i];
            string? quest = i < 3 ? actions?.LockedQuest(i) : null;
            bool selected = quest is not null && actions!.QuestSelected(i);
            if (quest is not null) { voice = "Quest: " + quest; icon = "M7 11 V8 a5 5 0 0 1 10 0 V11 M6 11 H18 V20 H6 Z M12 14 V17"; }   // a padlock
            var medal = new Grid
            {
                Width = 40, Height = 40,
                Children = { new BzMedallion { Diameter = 40, Icon = Geometry.Parse(icon), IconBrush = CardUi.Res(i == current ? "GiltInk" : "Ink") } },
            };
            var tile = new BzFrame
            {
                Level = 2, State = i == current || selected ? FrameState.Current : quest is not null ? FrameState.Locked : FrameState.Normal, Padding = new Thickness(10, 9), VerticalAlignment = VerticalAlignment.Stretch,
                Content = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10, VerticalAlignment = VerticalAlignment.Center,
                    Children = { medal, CardUi.Place(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text(name, 18, 21, null, FontWeight.Bold, title: true), CardUi.Text(voice, 13, 16, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true) } }, 1) },
                },
            };
            if (actions is not null)
            {
                if (quest is not null)
                {
                    tile.Cursor = new Cursor(StandardCursorType.Hand);
                    int locked = i;
                    tile.PointerPressed += (_, _) => actions.QuestClicked(locked);
                    ToolTip.SetTip(tile, $"{quest}. Opens when the quest is done.");
                }
                else if (built.Contains(i))
                {
                    tile.Cursor = new Cursor(StandardCursorType.Hand);
                    int place = i;
                    tile.PointerPressed += (_, _) => { if (place == 1) actions.ForgeTileClicked(); else if (place == 2) actions.PartyHallClicked(); else if (place == 3) actions.StashTileClicked(); else actions.TempleClicked(); };
                }
                else tile.Opacity = 0.55;
            }
            list.Children.Add(CardUi.Place(tile, i));
            Tiles.Add(tile);
        }
        Leave = new BzButton { Content = "Leave town", Kind = ButtonKind.Secondary, OnTable = true, VerticalAlignment = VerticalAlignment.Stretch, Padding = new Thickness(22, 0) };
        if (actions is not null) Leave.Click += (_, _) => actions.LeaveTownClicked();
        if (actions?.LeaveBlocked is { } blocked) { Leave.IsEnabled = false; ToolTip.SetTip(Leave, blocked); }
        list.Children.Add(CardUi.Place(Leave, 4));
        Content = list;
    }

    public List<BzFrame> Tiles { get; } = [];
    public BzButton Leave { get; }

    /// <summary>A body with a footer docked to the bottom of its panel (the boards pin the totals and the primary button there).</summary>
    public static Grid Docked(Control body, Control footer)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        g.Children.Add(body);
        Grid.SetRow(footer, 1);
        g.Children.Add(footer);
        return g;
    }

    /// <summary>The layout every town screen shares: the nav row on top and the body under it.</summary>
    public static Grid Frame(BzTownNav nav, Control body)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 16, Margin = new Thickness(20, 16) };
        g.Children.Add(nav);
        Grid.SetRow(body, 1);
        g.Children.Add(body);
        return g;
    }

}

/// <summary>The town square: the navigation beside a Level 2 panel with what the party has and owes.</summary>
public sealed class BzTown : UserControl
{
    public BzTown(TownHubModel m, ITownActions? actions)
    {
        var facts = new StackPanel();
        foreach (var (label, value) in m.Facts) facts.Children.Add(Parts.Kv(label, value));
        BzFrame panel;
        if (m.Brief is { } brief)
        {
            // the chosen quest: story, facts, Begin as the one primary
            var briefFacts = new StackPanel();
            foreach (var (label, value) in brief.Facts) briefFacts.Children.Add(Parts.Kv(label, value));
            Begin = new BzButton { Content = brief.Begin, Kind = ButtonKind.Primary };
            var notNow = new BzButton { Content = Words.Later, Kind = ButtonKind.Ghost };
            if (actions is not null) { Begin.Click += (_, _) => actions.BeginQuestClicked(); notNow.Click += (_, _) => actions.QuestDismissed(); }
            panel = new BzFrame
            {
                Level = 2, State = FrameState.Current, Padding = new Thickness(21, 17), VerticalAlignment = VerticalAlignment.Top, MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left,   // sized to the brief (L6)
                Content = new StackPanel
                {
                    Spacing = 14,
                    Children =
                    {
                        Parts.Title(brief.Name, 30),   // "Unlocks" is a row of the facts below (V5)
                        CardUi.Text(brief.Story, 15, 21, wrap: true), briefFacts,
                        new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { Begin, notNow } },
                    },
                },
            };
        }
        else
        {
            var content = new StackPanel { Spacing = 14, Children = { Parts.Title("Town", 30), CardUi.Text(m.Voice, 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true), facts } };
            if (m.Quests is { Count: > 0 } quests)
            {
                var list = new StackPanel { Spacing = 4 };
                list.Children.Add(CardUi.Text($"{quests.Count(q => q.Done)} / {quests.Count} quests done", 16, 20, null, FontWeight.Bold, title: true));
                foreach (var q in quests) list.Children.Add(Parts.Kv(q.Name, q.Done ? $"Done · {q.Place} open" : $"Open · unlocks the {q.Place}"));
                content.Children.Add(list);
            }
            content.Children.Add(Patterns.Detail(m.Text));
            panel = new BzFrame { Level = 2, Padding = new Thickness(21, 17), Content = content, VerticalAlignment = VerticalAlignment.Top, MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
        }
        Nav = new BzTownNav(-1, actions, 0, 1, 2, 3);
        Content = BzTownNav.Frame(Nav, panel);
    }

    public BzTownNav Nav { get; }

    /// <summary>Begin quest on the briefing (null when no quest is chosen).</summary>
    public BzButton? Begin { get; private set; }
}

/// <summary>The Temple (kit screen "Town · Temple"): a Level 2 panel with a hero table (Wounds, max HP, price, Cure), the visit-fee note
/// and Cure all as the one primary. Built from a <see cref="TempleModel"/>; the parameterless form shows the mock content.</summary>
public sealed class BzTemple : UserControl
{
    public BzTemple(bool withDialog = false) : this(MockTemple.Model(withDialog), null) { }

    public BzTemple(TempleModel m, ITownActions? actions)
    {
        const string Columns = "220,*,150,80,120";
        Control Header()
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(Columns), ColumnSpacing = 12, Margin = new Thickness(14, 0, 14, 4) };
            var i = 0;
            foreach (var h in new[] { "Hero", "Wounds", "Max HP", "Price", "" }) g.Children.Add(CardUi.Place(CardUi.Caps(h), i++));
            return g;
        }

        Control Row(TempleHeroModel r)
        {
            var who = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center,
                Children = { CardUi.HeroLetter(r.Letter, r.Tint, 40), new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text(r.Name, 18, 21, null, FontWeight.Bold, title: true), CardUi.Text(r.Class, 13, 16, CardUi.Res("InkSoft"), style: FontStyle.Italic) } } },
            };
            var pips = new BzWoundPip { Total = 3, Filled = r.Wounds, VerticalAlignment = VerticalAlignment.Center };
            var w = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center, Children = { pips, CardUi.Text(r.WoundText, 14, 19, null, wrap: true).With(t => t.MaxWidth = 170) } };
            var h = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text(r.Hp, 15, 19, null, FontWeight.Bold), CardUi.Text(r.HpNote, 12, 15, CardUi.Res("InkSoft")) } };
            var p = CardUi.Text(r.Price, 18, 22, null, FontWeight.Bold).With(t => t.VerticalAlignment = VerticalAlignment.Center);
            Control action;
            if (r.Wounds > 0)
            {
                var cure = new BzButton { Content = "Cure", Size = ButtonSize.Small, HorizontalAlignment = HorizontalAlignment.Right, IsEnabled = r.CanCure };
                if (actions is not null) cure.Click += (_, _) => actions.CureClicked(r.Id);
                if (!r.CanCure && r.WhyNot is { } why) ToolTip.SetTip(cure, why);
                CureButtons.Add(cure);
                action = cure;
            }
            else action = CardUi.Text("Healthy", 14, 18, CardUi.Res("InkSoft"), style: FontStyle.Italic).With(t => { t.HorizontalAlignment = HorizontalAlignment.Right; t.VerticalAlignment = VerticalAlignment.Center; });
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(Columns), ColumnSpacing = 12 };
            for (var c = 0; c < 5; c++) g.Children.Add(CardUi.Place(new Control[] { who, w, h, p, action }[c], c));
            return new BzFrame { Level = 1, State = r.Wounds > 0 ? FrameState.Normal : FrameState.Locked, Padding = new Thickness(13, 8), Content = g };
        }

        var rows = new StackPanel { Spacing = 8 };
        foreach (var r in m.Heroes) rows.Children.Add(Row(r));

        var fee = new BzFrame
        {
            Level = 1, Padding = new Thickness(13, 9), VerticalAlignment = VerticalAlignment.Stretch,
            Content = new StackPanel
            {
                Spacing = 3,
                Children =
                {
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text("Visit fee paid", 17, 21, null, FontWeight.Bold, title: true), CardUi.Place(CardUi.Text(m.FeeValue, 17, 21, null, FontWeight.Bold), 1) } },
                },
            },
        };
        ToolTip.SetTip(fee, m.FeeText);   // the fee is one line; why it matters is the tip (V12)
        CureAll = new BzButton { Content = "Cure all Wounds", Kind = ButtonKind.Primary, VerticalAlignment = VerticalAlignment.Center, IsEnabled = m.CanCureAll };
        if (actions is not null) CureAll.Click += (_, _) => actions.CureAllClicked();
        var note = CardUi.Text(m.CureAllWhyNot ?? m.CureAllNote, 13, 17, CardUi.Res("InkSoft"), wrap: true);
        var cureAll = new BzFrame
        {
            Level = 1, Padding = new Thickness(13, 9),
            Content = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 14,
                Children =
                {
                    new StackPanel
                    {
                        Children =
                        {
                            new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text("Cure all", 17, 21, null, FontWeight.Bold, title: true), CardUi.Place(CardUi.Text(m.CureAllValue, 17, 21, null, FontWeight.Bold), 1) } },
                            note,
                        },
                    },
                    CardUi.Place(CureAll, 1),
                },
            },
        };
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 16, Margin = new Thickness(0, 8, 0, 0) };
        foot.Children.Add(fee);
        foot.Children.Add(CardUi.Place(cureAll, 1));

        var panel = new BzFrame
        {
            Level = 2, Padding = new Thickness(21, 17),
            Content = BzTownNav.Docked(
                new StackPanel
                {
                    Spacing = 12,
                    Children =
                    {
                        new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 24, Children = { CardUi.Text("Temple", 23, 27, null, FontWeight.Bold, title: true), CardUi.Place(CardUi.Text(m.Voice, 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true).With(t => { t.HorizontalAlignment = HorizontalAlignment.Right; t.TextAlignment = TextAlignment.Right; t.VerticalAlignment = VerticalAlignment.Bottom; if (m.VoiceTip is { } tip) ToolTip.SetTip(t, tip); }), 1) } },
                        Header(), rows,
                    },
                }, foot),
        };

        Nav = new BzTownNav(0, actions, 0, 1, 2, 3);
        var main = BzTownNav.Frame(Nav, panel);

        if (m.Dialog is not { } d) { Content = main; return; }
        var dialog = new BzFrame
        {
            Level = 3, State = FrameState.Current, Width = 560, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(33, 30, 33, 24),
            Content = null,
        };
        var lines = new StackPanel { Children = { CardUi.Caps("Wounds to cure") } };
        foreach (var (name, w) in d.Lines) lines.Children.Add(Parts.Kv(name, w));
        DialogConfirm = new BzButton { Content = d.ButtonText, Kind = ButtonKind.Primary };
        DialogCancel = new BzButton { Content = Words.Cancel };
        if (actions is not null)
        {
            DialogConfirm.Click += (_, _) => actions.CureAllConfirmed();
            DialogCancel.Click += (_, _) => actions.CureAllDismissed();
        }
        dialog.Content = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                CardUi.Caps("Temple", 11, "Rubric"),
                Parts.Title("Cure all Wounds?", 30),
                lines,
                new StackPanel { Children = { Parts.Kv(d.CureLabel, d.CureValue), Parts.Kv("Total", d.CureValue, total: true) } },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0),
                    Children = { DialogCancel, DialogConfirm },
                },
            },
        };
        var root = new Grid();
        root.Children.Add(main);
        root.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#0a0705"), 0.55), Child = dialog });
        Content = root;
    }

    public BzTownNav Nav { get; }
    public BzButton CureAll { get; }
    public List<BzButton> CureButtons { get; } = [];
    public BzButton? DialogConfirm { get; private set; }
    public BzButton? DialogCancel { get; private set; }
}
