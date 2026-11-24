using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>Small kit parts shared by the story and town screens (kit "Patterns": stamps, notes, value rows, art placeholders).</summary>
internal static class Parts
{
    private static FontFamily TitleFont => (FontFamily)Application.Current!.FindResource("BzTitleFont")!;

    /// <summary>Kit .stamp: the state of the content itself ("Placeholder", "Undecided"), dashed and tilted a little.</summary>
    public static Control Stamp(string text, bool gilt = false)
    {
        var brush = CardUi.Res(gilt ? "GiltInk" : "Rubric");
        return new Grid
        {
            RenderTransform = new RotateTransform(-1.5), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
            Children =
            {
                new Rectangle { Stroke = brush, StrokeThickness = 1.5, StrokeDashArray = [3, 2] },
                new TextBlock { Text = text.ToUpperInvariant(), FontFamily = TitleFont, FontWeight = FontWeight.Bold, FontSize = 12, LineHeight = 16, LetterSpacing = 1, Foreground = brush, Margin = new Thickness(8, 1) },
            },
        };
    }

    /// <summary>Kit .note.open: a deep-paper box with a dashed gilt outline for an open question.</summary>
    public static Control OpenNote(string title, string text)
    {
        var t = new TextBlock { FontSize = 14, LineHeight = 19, TextWrapping = TextWrapping.Wrap };
        t.Inlines!.Add(new global::Avalonia.Controls.Documents.Run(title + " ") { FontWeight = FontWeight.Bold });
        t.Inlines.Add(new global::Avalonia.Controls.Documents.Run(text));
        return new Grid
        {
            Children =
            {
                new Rectangle { Fill = CardUi.Res("PaperDeep"), Stroke = CardUi.Res("Gilt"), StrokeThickness = 1, StrokeDashArray = [3, 2] },
                new StackPanel { Margin = new Thickness(12, 8), Spacing = 4, Children = { Stamp("Undecided", true), t } },
            },
        };
    }

    /// <summary>Kit .kv row: label left, bold tabular value right, a soft rule underneath.</summary>
    public static Control Kv(string label, string value, bool total = false) => new Border
    {
        BorderBrush = CardUi.Res(total ? "Rule" : "RuleSoft"), BorderThickness = total ? new Thickness(0, 1, 0, 0) : new Thickness(0, 0, 0, 1), Padding = new Thickness(0, total ? 8 : 5),
        Child = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Children =
            {
                CardUi.Text(label, total ? 18 : 15, 22, null, total ? FontWeight.Bold : FontWeight.Normal, title: total),
                CardUi.Place(CardUi.Text(value, total ? 24 : 15, 28, null, FontWeight.Bold), 1),
            },
        },
    };

    /// <summary>Kit art placeholder: an ink-ruled box with faint hatching and a caption.</summary>
    public static Control ArtPlaceholder(double w, double h, string tint) => new BzFrame
    {
        Level = 1, Width = w, Height = h,
        Content = new Grid
        {
            Background = new SolidColorBrush(Color.Parse(tint), 0.12),
            Children = { new TextBlock { Text = "ART PLACEHOLDER", FontWeight = FontWeight.Bold, FontSize = 11, LetterSpacing = 1.2, Foreground = CardUi.Res("InkSoft"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } },
        },
    };

    /// <summary>A paper portrait with a class tint (kit: portrait frame, 2 px mat).</summary>
    public static Control Portrait(double size, string tint) => new BzPortrait { Size = size, ClassBrush = new SolidColorBrush(Color.Parse(tint)) };

    public static Control Journey(params (string Label, string Value)[] items)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", items.Select(_ => "*"))) };
        for (var i = 0; i < items.Length; i++)
            g.Children.Add(CardUi.Place(new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Children = { CardUi.Caps(items[i].Label, 10).WithCentered(), CardUi.Text(items[i].Value, 19, 24, null, FontWeight.Bold).WithCentered() },
            }, i));
        return new Border { BorderBrush = CardUi.Res("Rule"), BorderThickness = new Thickness(0, 1), Padding = new Thickness(0, 10), Child = g };
    }

    public static Control Title(string text, double size = 36) =>
        CardUi.Text(text, size, size + 6, null, FontWeight.Bold, title: true, wrap: true);

    public static Control Body(string text, double size = 17) =>
        CardUi.Text(text, size, size + 8, CardUi.Res("InkSoft"), wrap: true);

    public static Control Rule() => new BzDivider { StyleKind = DividerStyle.Ornate };
}

/// <summary>The main menu (kit screen "Main menu"): one Level 3 frame, the title and menu on the left and "Your world" on the right.
/// Text is the canvas's placeholder; the data comes from the save when M5.1 wires it.</summary>
public sealed class BzMainMenu : UserControl
{
    public BzMainMenu(bool hasWorld = true)
    {
        var buttons = new StackPanel { Spacing = 18, Width = 420 };
        if (hasWorld)
            buttons.Children.Add(new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new BzButton { Content = "Continue", Kind = ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Stretch },
                    CardUi.Text("Opens your world where you left it. If it is open on another device, that one is closed and this one takes over.", 13, 17, CardUi.Res("InkSoft"), wrap: true),
                },
            });
        buttons.Children.Add(new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new BzButton { Content = "New game", Kind = hasWorld ? ButtonKind.Secondary : ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Stretch },
                CardUi.Text("Start a new world. You keep one world; starting a new game replaces it, and you will be asked to confirm.", 13, 17, CardUi.Res("InkSoft"), wrap: true),
            },
        });
        buttons.Children.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12,
            Children = { new BzButton { Content = "Options", HorizontalAlignment = HorizontalAlignment.Stretch }, CardUi.Place(new BzButton { Content = "Quit", Kind = ButtonKind.Ghost, HorizontalAlignment = HorizontalAlignment.Stretch }, 1) },
        });

        var left = new StackPanel
        {
            Spacing = 26, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        CardUi.Text("Blaze", 84, 90, CardUi.Res("Rubric"), FontWeight.Bold, title: true),
                        CardUi.Text("A party, a dungeon, and nothing heals for free.", 19, 25, CardUi.Res("InkSoft"), style: FontStyle.Italic),
                    },
                },
                new BzDivider { StyleKind = DividerStyle.Ornate, Width = 360, HorizontalAlignment = HorizontalAlignment.Left },
                buttons,
            },
        };

        var world = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                CardUi.Caps("Your world"),
                CardUi.Text("Cinder Vault, level 5 of 5", 23, 27, null, FontWeight.Bold, title: true, wrap: true),
                CardUi.Text("Party level 10. The final boss of the dungeon is next.", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true),
                Parts.Journey(("Wounds", "3"), ("Loot", "1,240"), ("Essence", "86")),
                new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal, Spacing = 8,
                            Children = { new Ellipse { Width = 9, Height = 9, Fill = CardUi.Res("Verdigris") }, CardUi.Text("Connected", 15, 20, null, FontWeight.Bold) },
                        },
                        CardUi.Text("Your world is saved on the server. Progress is saved when a room is cleared, a level ends, and when you enter town or level up. If the game closes mid-fight you resume from the last save.", 13, 17, CardUi.Res("InkSoft"), wrap: true),
                    },
                },
            },
        };

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 56 };
        row.Children.Add(left);
        row.Children.Add(CardUi.Place(new BzFrame { Level = 2, Width = 400, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(14, 12), Content = world }, 1));
        Content = new BzFrame
        {
            Level = 3, Width = 1060, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(47, 43, 47, 37), Content = row,
        };
    }
}

/// <summary>"A hero joins" (kit screen): Level 3 Current frame, art placeholder, the scene text and the new hero's card.</summary>
public sealed class BzHeroJoins : UserControl
{
    public BzHeroJoins()
    {
        var party = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var (l, c, on) in new[] { ("B", "#a8801f", false), ("I", "#2f4a7a", false), ("K", "#3f6b4e", true) })
            party.Children.Add(on
                ? new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(7), Background = CardUi.Hex(c), BorderBrush = CardUi.Res("Ink"), BorderThickness = new Thickness(1.2), Child = CardUi.Text(l, 15, 18, CardUi.Res("PaperHighlight"), FontWeight.Bold, title: true).WithCentered() }
                : CardUi.HeroLetter(l, c, 30));
        party.Children.Add(new Grid { Children = { new Rectangle { Width = 30, Height = 30, RadiusX = 7, RadiusY = 7, Stroke = CardUi.Res("InkFaint"), StrokeThickness = 1.5, StrokeDashArray = [3, 2] } } });

        var card = new BzFrame
        {
            Level = 1, Padding = new Thickness(11, 9),
            Content = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 14,
                Children =
                {
                    Parts.Portrait(58, "#3f6b4e"),
                    CardUi.Place(new StackPanel
                    {
                        Children =
                        {
                            CardUi.Text("Kess", 20, 24, null, FontWeight.Bold, title: true),
                            CardUi.Text("Gnome Scout, level 3", 14, 18, CardUi.Res("InkSoft"), style: FontStyle.Italic),
                            CardUi.Text("25 HP · 2 attacks · 1 passive · Aura Befuddling Haze", 13, 17, CardUi.Res("InkSoft")),
                        },
                    }, 1),
                },
            },
        };

        var text = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                CardUi.Caps("Level 3 begins", 11, "Rubric"),
                Parts.Title("Kess joins the party", 40),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { CardUi.Caps("Story"), Parts.Stamp("Placeholder") } },
                Parts.Body("[Short scene: how Kess meets the party and why she comes along. Not written yet.]"),
                Parts.Rule(),
                card,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { CardUi.Caps("Party"), party, CardUi.Text("3 of 4", 15, 20, null, FontWeight.Bold) } },
                Parts.OpenNote("Open question", "Does the player choose who joins? Here the next hero is fixed. A choice of two or three recruits would replace this card."),
                new BzButton { Content = "Continue to level 3", Kind = ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) },
            },
        };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 34 };
        row.Children.Add(Parts.ArtPlaceholder(400, 480, "#3f6b4e"));
        row.Children.Add(CardUi.Place(text, 1));
        Content = new BzFrame
        {
            Level = 3, State = FrameState.Current, Width = 1100, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(45, 43), Content = row,
        };
    }
}

/// <summary>The epilogue (kit screen, a placeholder until decision D14): closing text, two undecided choices, the journey numbers and the party.</summary>
public sealed class BzEpilogue : UserControl
{
    public BzEpilogue()
    {
        Control Choice(string name, string text) => new BzFrame
        {
            Level = 1, Padding = new Thickness(14, 12),
            Content = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { CardUi.Text(name, 18, 22, null, FontWeight.Bold, title: true), CardUi.Place(Parts.Stamp("Undecided", true), 1) } },
                    CardUi.Text(text, 13, 17, CardUi.Res("InkSoft"), wrap: true),
                },
            },
        };
        var choices = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 16 };
        choices.Children.Add(Choice("Keep exploring", "Return to the world map with the dungeons open. What changes in the world, if anything, is not decided."));
        choices.Children.Add(CardUi.Place(Choice("A new run", "Start again with a new party. Whether anything carries over is not decided."), 1));

        var party = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 12 };
        var heroes = new[] { ("Brann", "Human Duelist", "#a8801f"), ("Isolde", "Elf Wizard", "#2f4a7a"), ("Kess", "Gnome Scout", "#3f6b4e"), ("Orm", "Dwarf Marshal", "#8a4a12") };
        for (var i = 0; i < 4; i++)
            party.Children.Add(CardUi.Place(new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 10,
                Children =
                {
                    Parts.Portrait(44, heroes[i].Item3),
                    new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text(heroes[i].Item1, 17, 20, null, FontWeight.Bold, title: true), CardUi.Text(heroes[i].Item2 + ", level 30", 13, 16, CardUi.Res("InkSoft"), style: FontStyle.Italic) } },
                },
            }, i));

        var body = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, Children = { CardUi.Caps("Epilogue", 11, "Rubric"), Parts.Stamp("Not written"), Parts.Stamp("Placeholder") } },
                Parts.Title("The Ember Throne falls", 46).WithCentered(),
                Parts.Body("[Closing scene. What the party does after the last boss. Text and art to be written.]", 18).WithCentered().Max(680),
                new BzDivider { StyleKind = DividerStyle.Ornate, Width = 360, HorizontalAlignment = HorizontalAlignment.Center },
                choices,
                CardUi.Caps("Your journey"),
                Parts.Journey(("Dungeons cleared", "5 of 5"), ("Party level", "30"), ("Wounds taken", "27"), ("Rooms cleared", "214")),
                CardUi.Caps("The party"),
                party,
            },
        };
        Content = new BzFrame
        {
            Level = 3, State = FrameState.Current, Width = 1040, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(35, 43, 35, 37), Content = body,
        };
    }
}

internal static class ControlSizing
{
    public static T Max<T>(this T c, double width) where T : Control { c.MaxWidth = width; return c; }
    public static Control WithCentered(this Control c) { c.HorizontalAlignment = HorizontalAlignment.Center; if (c is TextBlock t) t.TextAlignment = TextAlignment.Center; return c; }
}
