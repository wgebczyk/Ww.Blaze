using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>The town navigation (kit pattern "town nav"): a Level 2 tile per place, the open one Current, and Leave town on the table.</summary>
public sealed class BzTownNav : UserControl
{
    public BzTownNav(int current)
    {
        Width = 276;
        var places = new[] { ("Temple", "Cure Wounds for loot", "M12 3 V21 M7 8 H17"), ("Forge", "Forge, move and break runes", "M4 8 H16 L20 4 V10 H4 Z M8 10 V16 H16 V10 M6 20 H18"),
            ("Party hall", "Hero sheets, gear, respec", "M12 4 a3 3 0 1 0 .01 0 M5 20 C5 14 19 14 19 20"), ("Stash", "Runes not in a power", "M4 9 H20 V20 H4 Z M4 9 L6 4 H18 L20 9 M10 13 H14") };
        var list = new StackPanel { Spacing = 16 };
        for (var i = 0; i < places.Length; i++)
        {
            var (name, voice, icon) = places[i];
            var medal = new Grid
            {
                Width = 40, Height = 40,
                Children = { new BzMedallion { Diameter = 40, Icon = Geometry.Parse(icon), IconBrush = CardUi.Res(i == current ? "GiltInk" : "Ink") } },
            };
            list.Children.Add(new BzFrame
            {
                Level = 2, State = i == current ? FrameState.Current : FrameState.Normal, Padding = new Thickness(10, 9),
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 12,
                    Children = { medal, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text(name, 18, 21, null, FontWeight.Bold, title: true), CardUi.Text(voice, 13, 16, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true) } } },
                },
            });
        }
        list.Children.Add(new BzButton { Content = "Leave town", Kind = ButtonKind.Secondary, OnTable = true, HorizontalAlignment = HorizontalAlignment.Stretch });
        Content = list;
    }
}

/// <summary>The Temple (kit screen "Town · Temple"): a Level 2 panel with a hero table (Wounds, max HP, price, Cure), the visit-fee note
/// and Cure all as the one primary. Mock numbers from the canvas; the real cost comes from the rules in M4.3.</summary>
public sealed class BzTemple : UserControl
{
    public BzTemple(bool withDialog = false)
    {
        const string Columns = "220,*,150,80,120";
        Control Header()
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(Columns), ColumnSpacing = 12, Margin = new Thickness(14, 0, 14, 4) };
            var i = 0;
            foreach (var h in new[] { "Hero", "Wounds", "Max HP", "Price", "" }) g.Children.Add(CardUi.Place(CardUi.Caps(h), i++));
            return g;
        }

        Control Row(string letter, string tint, string name, string cls, int wounds, string woundText, string hp, string hpNote, string price)
        {
            var who = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center,
                Children = { CardUi.HeroLetter(letter, tint, 40), new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text(name, 18, 21, null, FontWeight.Bold, title: true), CardUi.Text(cls, 13, 16, CardUi.Res("InkSoft"), style: FontStyle.Italic) } } },
            };
            var pips = new BzPips { Total = 3, Filled = wounds, Shape = PipShape.Drop, VerticalAlignment = VerticalAlignment.Center };
            var w = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center, Children = { pips, CardUi.Text(woundText, 14, 19, null, wrap: true).With(t => t.MaxWidth = 300) } };
            var h = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text(hp, 15, 19, null, FontWeight.Bold), CardUi.Text(hpNote, 12, 15, CardUi.Res("InkSoft")) } };
            var p = CardUi.Text(price, 18, 22, null, FontWeight.Bold).With(t => t.VerticalAlignment = VerticalAlignment.Center);
            Control action = wounds > 0 ? new BzButton { Content = "Cure", Size = ButtonSize.Small, HorizontalAlignment = HorizontalAlignment.Right }
                : CardUi.Text("Healthy", 14, 18, CardUi.Res("InkSoft"), style: FontStyle.Italic).With(t => { t.HorizontalAlignment = HorizontalAlignment.Right; t.VerticalAlignment = VerticalAlignment.Center; });
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(Columns), ColumnSpacing = 12 };
            for (var c = 0; c < 5; c++) g.Children.Add(CardUi.Place(new Control[] { who, w, h, p, action }[c], c));
            return new BzFrame { Level = 1, State = wounds > 0 ? FrameState.Normal : FrameState.Locked, Padding = new Thickness(13, 8), Content = g };
        }

        var rows = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                Row("B", "#a8801f", "Brann", "Duelist 10", 1, "1 Wound. Max HP is 10 per cent lower.", "68 to 75", "Max HP 68. Cured, it is 75.", "18"),
                Row("I", "#2f4a7a", "Isolde", "Wizard 10", 0, "No Wounds.", "55", "Max HP 55. Nothing to cure.", "—"),
                Row("K", "#3f6b4e", "Kess", "Scout 10", 2, "2 Wounds. Max HP is 20 per cent lower.", "52 to 65", "Max HP 52. Cured, it is 65.", "36"),
                Row("O", "#8a4a12", "Orm", "Marshal 10", 0, "No Wounds.", "75", "Max HP 75. Nothing to cure.", "—"),
            },
        };

        var fee = new BzFrame
        {
            Level = 1, Padding = new Thickness(13, 9), VerticalAlignment = VerticalAlignment.Stretch,
            Content = new StackPanel
            {
                Spacing = 3,
                Children =
                {
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text("Visit fee paid", 17, 21, null, FontWeight.Bold, title: true), CardUi.Place(CardUi.Text("54 loot", 17, 21, null, FontWeight.Bold), 1) } },
                    CardUi.Text("You paid 54 loot to enter town. The fee is the same however many Wounds you cure. It is why a trip home is a real choice.", 13, 17, CardUi.Res("InkSoft"), wrap: true),
                },
            },
        };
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
                            new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text("Cure all", 17, 21, null, FontWeight.Bold, title: true), CardUi.Place(CardUi.Text("54 loot", 17, 21, null, FontWeight.Bold), 1) } },
                            CardUi.Text("3 Wounds. Leaves 1,132 loot.", 13, 17, CardUi.Res("InkSoft")),
                        },
                    },
                    CardUi.Place(new BzButton { Content = "Cure all Wounds", Kind = ButtonKind.Primary, VerticalAlignment = VerticalAlignment.Center }, 1),
                },
            },
        };
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 16, Margin = new Thickness(0, 8, 0, 0) };
        foot.Children.Add(fee);
        foot.Children.Add(CardUi.Place(cureAll, 1));

        var panel = new BzFrame
        {
            Level = 2, Padding = new Thickness(21, 17),
            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    new StackPanel { Children = { CardUi.Text("Temple", 23, 27, null, FontWeight.Bold, title: true), CardUi.Text("Curing costs 18 loot per Wound. A Wound is 10 per cent of base HP; a hero holds up to 3 and can gain one per fight.", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true) } },
                    Header(), rows, foot,
                },
            },
        };

        var main = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 24, Margin = new Thickness(20, 16) };
        main.Children.Add(new BzTownNav(0));
        main.Children.Add(CardUi.Place(panel, 1));

        if (!withDialog) { Content = main; return; }
        var dialog = new BzFrame
        {
            Level = 3, State = FrameState.Current, Width = 560, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(33, 30, 33, 24),
            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    CardUi.Caps("Temple", 11, "Rubric"),
                    Parts.Title("Cure all Wounds?", 30),
                    CardUi.Text("Each Wound takes 10% of a hero's base hit points until it is cured.", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true),
                    new StackPanel { Children = { CardUi.Caps("Wounds to cure"), Parts.Kv("Brann", "1 Wound"), Parts.Kv("Kess", "2 Wounds") } },
                    new StackPanel { Children = { Parts.Kv("Visit fee", "54"), Parts.Kv("3 Wounds at 18", "54"), Parts.Kv("Total", "108", total: true) } },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0),
                        Children = { new BzButton { Content = "Not now" }, new BzButton { Content = "Cure all, 108 loot", Kind = ButtonKind.Primary } },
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
