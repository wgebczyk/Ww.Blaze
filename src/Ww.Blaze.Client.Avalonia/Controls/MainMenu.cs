using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>What the main menu shows (plan M5.1). <paramref name="HasWorld"/> false hides Continue and the world card text; New game is then the primary.
/// <paramref name="Connection"/> is the Level 1 row ("Connected", "Taken over", "Not connected"), <paramref name="Good"/> colours its dot.</summary>
public sealed record MainMenuModel(bool HasWorld, string Title, string Line, string Wounds, string Loot, string Essence, string Connection, bool Good, string ConnectionNote,
    string? Notice = null, bool ConfirmNew = false, bool Busy = false, bool ShowOptions = false);

/// <summary>What the main menu's buttons do.</summary>
public interface IMainMenuActions
{
    void ContinueClicked();
    void NewGameClicked();
    /// <summary>"Replace it" in the confirm dialog.</summary>
    void NewGameConfirmed();
    /// <summary>"Keep my world" in the confirm dialog.</summary>
    void NewGameCancelled();
    void OptionsClicked();
    /// <summary>"Done" in the options dialog.</summary>
    void OptionsClosed();
    void QuitClicked();
}

/// <summary>The main menu (kit screen "Main menu"): one Level 3 frame, the title and menu on the left and "Your world" on the right (Level 2). New game asks first in a dialog.
/// The parameterless forms show the canvas's placeholder text (gallery and render tests).</summary>
public sealed class BzMainMenu : UserControl
{
    public BzMainMenu(bool hasWorld = true) : this(Mock(hasWorld), null) { }

    private const string Saved = "Your world is saved on the server. Progress is saved when a room is cleared, a level ends, and when you enter town or level up. If the game closes mid-fight you resume from the last save.";

    private static MainMenuModel Mock(bool hasWorld) => hasWorld
        ? new MainMenuModel(true, "Cinder Vault, level 5 of 5", "Party level 10. The final boss of the dungeon is next.", "3", "1,240", "86", "Connected", true, Saved)
        : new MainMenuModel(false, "", "", "", "", "", "Connected", true, Saved);

    public BzMainMenu(MainMenuModel m, IMainMenuActions? actions)
    {
        BzButton Button(string text, ButtonKind kind, Action? click, bool enabled = true)
        {
            var b = new BzButton { Content = text, Kind = kind, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = text is "Options" or "Quit" ? HorizontalAlignment.Center : HorizontalAlignment.Left, IsEnabled = enabled && !m.Busy };   // the kit left-aligns the two big buttons
            if (click is not null) b.Click += (_, _) => click();
            return b;
        }

        var buttons = new StackPanel { Spacing = 18, Width = 420 };
        if (m.HasWorld)
        {
            Continue = Button("Continue", ButtonKind.Primary, actions is null ? null : actions.ContinueClicked);
            buttons.Children.Add(new StackPanel
            {
                Spacing = 4,
                Children = { Continue, CardUi.Text("Opens your world where you left it. If it is open on another device, that one is closed and this one takes over.", 13, 17, CardUi.Res("InkSoft"), wrap: true) },
            });
        }
        NewGame = Button("New game", m.HasWorld ? ButtonKind.Secondary : ButtonKind.Primary, actions is null ? null : actions.NewGameClicked);
        buttons.Children.Add(new StackPanel
        {
            Spacing = 4,
            Children =
            {
                NewGame,
                CardUi.Text(m.HasWorld ? "Start a new world. You keep one world; starting a new game replaces it, and you will be asked to confirm." : "Start a new world.", 13, 17, CardUi.Res("InkSoft"), wrap: true),
            },
        });
        Options = Button("Options", ButtonKind.Secondary, actions is null ? null : actions.OptionsClicked);   // only the map tilt so far; the full Options screen is M5.8
        Quit = Button("Quit", ButtonKind.Ghost, actions is null ? null : actions.QuitClicked);
        buttons.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12, Children = { Options, CardUi.Place(Quit, 1) } });
        if (m.Notice is { } notice) buttons.Children.Add(CardUi.Text(notice, 13, 17, CardUi.Res("Rubric"), wrap: true));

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

        var world = new StackPanel { Spacing = 6, Children = { CardUi.Caps("Your world") } };
        if (m.HasWorld)
        {
            world.Children.Add(CardUi.Text(m.Title, 23, 27, null, FontWeight.Bold, title: true, wrap: true));
            world.Children.Add(CardUi.Text(m.Line, 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true));
            world.Children.Add(Parts.Journey(("Wounds", m.Wounds), ("Loot", m.Loot), ("Essence", m.Essence)));
        }
        else world.Children.Add(CardUi.Text("No world yet. Start a new game to begin.", 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true));
        world.Children.Add(new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 8,
                    Children = { new Ellipse { Width = 9, Height = 9, Fill = CardUi.Res(m.Good ? "Verdigris" : "Rubric") }, CardUi.Text(m.Connection, 15, 20, null, FontWeight.Bold) },
                },
                CardUi.Text(m.ConnectionNote, 13, 17, CardUi.Res("InkSoft"), wrap: true),
            },
        });

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 56 };
        row.Children.Add(left);
        row.Children.Add(CardUi.Place(new BzFrame { Level = 2, Width = 400, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(14, 12), Content = world }, 1));
        var main = new BzFrame
        {
            Level = 3, Width = 1060, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(47, 43, 47, 37), Content = row,
        };
        if (m.ShowOptions)
        {
            var value = CardUi.Text($"{ViewSettings.Tilt:0}°", 15, 20, null, FontWeight.Bold);
            var slider = new Slider { Minimum = 0, Maximum = ViewSettings.MaxTilt, Value = ViewSettings.Tilt, TickFrequency = 5, IsSnapToTickEnabled = true, Width = 320 };
            slider.ValueChanged += (_, e) => { ViewSettings.Tilt = e.NewValue; value.Text = $"{ViewSettings.Tilt:0}°"; };
            TiltSlider = slider;
            var scaleValue = CardUi.Text($"{ViewSettings.UiScale:0.#}x", 15, 20, null, FontWeight.Bold);
            var scaleSlider = new Slider { Minimum = 1, Maximum = 2, TickFrequency = 0.5, IsSnapToTickEnabled = true, Value = ViewSettings.UiScale, Width = 320 };
            scaleSlider.ValueChanged += (_, e) => { ViewSettings.UiScale = e.NewValue; scaleValue.Text = $"{ViewSettings.UiScale:0.#}x"; };
            UiScaleSlider = scaleSlider;
            var done = new BzButton { Content = "Done", Kind = ButtonKind.Primary, HorizontalAlignment = HorizontalAlignment.Right };
            if (actions is not null) done.Click += (_, _) => actions.OptionsClosed();
            var options = new BzFrame
            {
                Level = 3, Width = 560, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(33, 30, 33, 24),
                Content = new StackPanel
                {
                    Spacing = 12,
                    Children =
                    {
                        CardUi.Caps("Options", 11, "Rubric"),
                        Parts.Title("Combat screen", 30),
                        new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 14, Children = { CardUi.Text("Tilt", 15, 20, null, FontWeight.Bold), CardUi.Place(slider, 1), CardUi.Place(value, 2) } },
                        CardUi.Text("How far the map leans back like a tabletop: 0 is flat and top-down, 40 is the most. Default 30.", 13, 17, CardUi.Res("InkSoft"), wrap: true),
                        new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 14, Children = { CardUi.Text("UI scale", 15, 20, null, FontWeight.Bold), CardUi.Place(scaleSlider, 1), CardUi.Place(scaleValue, 2) } },
                        CardUi.Text("How big the bars around the map are: 1x, 1.5x or 2x. A small window shows them smaller, so they never cover the whole map.", 13, 17, CardUi.Res("InkSoft"), wrap: true),
                        done,
                    },
                },
            };
            var oroot = new Grid();
            oroot.Children.Add(main);
            oroot.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#0a0705"), 0.55), Child = options });
            Content = oroot;
            return;
        }
        if (!m.ConfirmNew) { Content = main; return; }

        KeepWorld = new BzButton { Content = "Keep my world", Kind = ButtonKind.Secondary };
        ReplaceWorld = new BzButton { Content = "Replace it", Kind = ButtonKind.Danger };
        if (actions is not null) { KeepWorld.Click += (_, _) => actions.NewGameCancelled(); ReplaceWorld.Click += (_, _) => actions.NewGameConfirmed(); }
        var dialog = new BzFrame
        {
            Level = 3, State = FrameState.Danger, Width = 560, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(33, 30, 33, 24),
            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    CardUi.Caps("New game", 11, "Rubric"),
                    Parts.Title("Replace your world?", 30),
                    CardUi.Text(m.HasWorld ? $"{m.Title} and everything your party has won is deleted. This cannot be undone." : "Your world is deleted. This cannot be undone.", 15, 20, CardUi.Res("InkSoft"), wrap: true),
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right, Children = { KeepWorld, ReplaceWorld } },
                },
            },
        };
        var root = new Grid();
        root.Children.Add(main);
        root.Children.Add(new Border { Background = new SolidColorBrush(Color.Parse("#0a0705"), 0.55), Child = dialog });
        Content = root;
    }

    public BzButton? Continue { get; }
    public BzButton NewGame { get; }
    public BzButton Options { get; }
    public BzButton Quit { get; }
    public Slider? TiltSlider { get; }
    public Slider? UiScaleSlider { get; }
    public BzButton? KeepWorld { get; }
    public BzButton? ReplaceWorld { get; }
}
