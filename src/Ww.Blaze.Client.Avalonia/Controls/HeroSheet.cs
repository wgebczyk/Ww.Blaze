using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Models;

using Ww.Blaze.Client.Avalonia.Text;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>What the player can do on the hero sheet (M4.5). The control raises these and knows nothing else; the live presenter implements them.</summary>
public interface IHeroSheetActions
{
    /// <summary>An armor piece, the weapon (a socket id) or a power (<c>power:id</c>) was picked: it becomes the target of Socket, and the place a rune being moved goes to.</summary>
    void TargetClicked(string socketId);

    /// <summary>Socket on a stash row: the rune goes into the selected target.</summary>
    void SocketClicked(int serial);

    /// <summary>Move on a socketed rune: the next target picked is where it goes.</summary>
    void MoveClicked(int serial);

    /// <summary>To stash on a socketed rune.</summary>
    void ToStashClicked(int serial);

    /// <summary>Break on a rune (socketed or in the stash).</summary>
    void BreakClicked(int serial);

    /// <summary>Open forge: closes the sheet and opens the forge (town only).</summary>
    void OpenForgeClicked();

    /// <summary>Spend points: the attributes get their steppers (M6.6).</summary>
    void SpendClicked();

    /// <summary>Points more (+) or back (−) on Might, Agility or Mind (0 to 2); kept within the free points.</summary>
    void SpendStepClicked(int attribute, int step);

    /// <summary>The placed points become the hero's.</summary>
    void SpendConfirmClicked();

    void SpendCancelClicked();

    /// <summary>Close the sheet.</summary>
    void CloseClicked();
}

/// <summary>
/// The hero sheet (kit screen "Hero sheet"): three columns, who the hero is, what they wear and what is in the stash, and the powers with their sockets. Built from a <see cref="HeroSheetModel"/>; the parameterless form
/// shows the mock content. Runes change only in town (<see cref="HeroSheetModel.CanChange"/>); elsewhere the buttons are disabled.
/// </summary>
public sealed class BzHeroSheet : UserControl
{
    public BzButton OpenForge { get; private set; } = null!;
    public BzXpBlock? Xp { get; private set; }

    public BzHeroSheet() : this(MockHeroSheet.Model, null) { }

    public List<BzButton> Buttons { get; } = [];
    public List<Control> Targets { get; } = [];

    public BzHeroSheet(HeroSheetModel m, IHeroSheetActions? actions)
    {
        Control Stat(string cap, string v) => new StackPanel { Spacing = 0, Children = { CardUi.Caps(cap, 10).WithCentered(), CardUi.Text(v, 24, 28, null, FontWeight.Bold).WithCentered() } };
        var attrs = new Grid();
        for (int i = 0; i < m.Attributes.Count; i++)
        {
            attrs.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            attrs.Children.Add(CardUi.Place(Stat(m.Attributes[i].Label, m.Attributes[i].Value), i));
        }

        var raceFrame = m.AuraName is null ? null : new BzFrame
        {
            Level = 1, State = FrameState.Current, Margin = new Thickness(4, 0), Padding = new Thickness(11, 7),
            Content = new StackPanel
            {
                Children =
                {
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { CardUi.Text(m.AuraName, 16, 20, null, FontWeight.Bold), CardUi.Chip(m.AuraAlly ? "Ally aura" : "Enemy aura", m.AuraAlly ? TagKind.AllyAura : TagKind.EnemyAura) } },
                    CardUi.Text(m.AuraText, 13, 17, CardUi.Res("InkSoft"), wrap: true),
                },
            },
        };

        var who = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 14,
                    Children = { CardUi.HeroLetter(m.Letter, m.Tint, 80), new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { CardUi.Text(m.Name, 30, 34, null, FontWeight.Bold, title: true), CardUi.Text(m.Line, 15, 20, CardUi.Res("InkSoft"), style: FontStyle.Italic), CardUi.Text(m.Descriptor, 14, 19, CardUi.Res("InkSoft")) } } },
                },
                new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 10, Children = { new BzBar { Fraction = m.HpFraction, Fill = CardUi.Res("Verdigris"), VerticalAlignment = VerticalAlignment.Center }, CardUi.Place(CardUi.Text(m.HpText, 15, 19, null, FontWeight.Bold), 1), CardUi.Place(CardUi.Text(m.WoundText, 14, 19, CardUi.Res("InkSoft"), style: FontStyle.Italic), 2) } },
                TownParts.Heading("Race and aura", "chosen at creation"),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { CardUi.Text(m.RaceName, 16, 20, null, FontWeight.Bold), CardUi.Text(m.RaceNote, 14, 19, CardUi.Res("InkSoft")) } },
            },
        };
        if (m.Xp is { } xp) who.Children.Insert(1, Xp = new BzXpBlock(xp, actions));   // under name, level and class
        if (raceFrame is not null) who.Children.Add(raceFrame);
        if (m.OtherAura is not null) who.Children.Add(Patterns.Detail(m.OtherAura));
        who.Children.Add(TownParts.Heading("Attributes", m.AttributePoints));
        who.Children.Add(attrs);
        who.Children.Add(Patterns.Detail(m.AttributeNote));
        who.Children.Add(TownParts.Heading("Combat numbers"));
        var numbers = new StackPanel();
        foreach (var n in m.Numbers) numbers.Children.Add(Parts.Kv(n.Label, n.Value));
        who.Children.Add(numbers);

        BzButton Button(string text, ButtonKind kind, Action? click, bool enabled = true)
        {
            var b = new BzButton { Content = text, Kind = kind, Size = ButtonSize.Small, IsEnabled = enabled && click is not null && (actions is null || m.CanChange) };
            if (click is not null && actions is not null) b.Click += (_, _) => click();
            Buttons.Add(b);
            return b;
        }

        Control Tile(string name, string note, SheetRuneModel? rune, bool empty, bool selected, string? socketId, string? problem)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 10 };
            g.Children.Add(new BzMedallion { Diameter = 36, Icon = Geometry.Parse("M5 6 H19 V20 H5 Z M9 6 V3 H15 V6") });
            g.Children.Add(CardUi.Place(new StackPanel { Children = { CardUi.Text(name, 16, 20, null, FontWeight.Bold, title: true), CardUi.Text(problem ?? note, 13, 17, CardUi.Res(problem is null ? "InkSoft" : "Rubric"), wrap: true) } }, 1));
            if (socketId is not null)
            {
                g.Children.Add(CardUi.Place(TownParts.Rune(rune is not null), 2));
                g.Children.Add(CardUi.Place(CardUi.Text(rune?.Name ?? "empty", 13, 17, CardUi.Res("InkSoft")).With(t => t.VerticalAlignment = VerticalAlignment.Center), 3));
            }
            var tile = new BzFrame { Level = 1, State = empty || problem is not null ? FrameState.Locked : selected ? FrameState.Current : FrameState.Normal, Margin = new Thickness(4, 0), Padding = new Thickness(11, 6), Content = g };
            if (socketId is not null && actions is not null)
            {
                tile.Cursor = new Cursor(StandardCursorType.Hand);
                tile.PointerPressed += (_, _) => actions.TargetClicked(socketId);
                Targets.Add(tile);
            }
            return tile;
        }

        // the armor rules are the heading's tip, not a paragraph under the pieces (V15)
        var wears = new StackPanel { Spacing = 6, Children = { TownParts.Heading("Equipment", m.EquipmentNote).With(h => ToolTip.SetTip(h, m.EquipmentText)) } };
        foreach (var it in m.Items) wears.Children.Add(Tile(it.Name, it.Note, it.Rune, it.Empty, it.Selected, it.SocketId, it.Problem));
        OpenForge = new BzButton { Content = "Open forge", Kind = ButtonKind.Ghost, Size = ButtonSize.Small, IsEnabled = actions is not null && m.CanChange };
        if (actions is not null) OpenForge.Click += (_, _) => actions.OpenForgeClicked();
        wears.Children.Add(TownParts.Heading("Stash", m.StashNote));
        foreach (var st in m.Stash)
        {
            // the rune's text takes the whole width; the buttons sit on their own row beneath it (UI review L7)
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 10, RowSpacing = 4, Opacity = st.Fits ? 1 : 0.65 };
            g.Children.Add(TownParts.Rune(true));
            g.Children.Add(CardUi.Place(new StackPanel { Children = { CardUi.Text(st.Rune.Name, 16, 20, null, FontWeight.Bold, title: true), CardUi.Text(st.Rune.Detail, 13, 17, CardUi.Res("InkSoft"), wrap: true) } }, 1));
            var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            if (st.Fits) tools.Children.Add(Button("Socket", ButtonKind.Secondary, () => actions!.SocketClicked(st.Rune.Serial)));
            else tools.Children.Add(CardUi.Text(st.WhyNot ?? "", 12, 15, CardUi.Res("InkSoft"), style: FontStyle.Italic, wrap: true).With(t => { t.MaxWidth = 170; t.VerticalAlignment = VerticalAlignment.Center; }));
            tools.Children.Add(Button("Break", ButtonKind.Ghost, () => actions!.BreakClicked(st.Rune.Serial)));
            Grid.SetRow(tools, 1); Grid.SetColumn(tools, 1);
            g.Children.Add(tools);
            wears.Children.Add(new Border { BorderBrush = CardUi.Res("RuleSoft"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(4, 5), Child = g });   // plain rows with a rule, as on the board
        }
        wears.Children.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Children = { Patterns.Detail(m.MoveHint ?? m.StashText), CardUi.Place(OpenForge, 1) },
        });

        Control PowerRow(SheetPowerRowModel p)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
            g.Children.Add(new StackPanel { Children = { CardUi.Text(p.Name, 16, 20, null, FontWeight.Bold, title: true), CardUi.Text(p.Sub, 13, 17, CardUi.Res("InkSoft"), wrap: true) } });   // wraps rather than cuts (L1)
            var runes = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            for (var i = 0; i < p.Sockets; i++) runes.Children.Add(TownParts.Rune(i < p.Filled));
            if (p.Sockets == 0) runes.Children.Add(CardUi.Text("no sockets", 13, 17, CardUi.Res("InkSoft")));
            g.Children.Add(CardUi.Place(runes, 1));
            var row = new BzFrame { Level = 1, State = p.Selected ? FrameState.Current : FrameState.Normal, Margin = new Thickness(4, 0), Padding = new Thickness(11, 7), Content = g };
            if (actions is not null && p.Sockets > 0)
            {
                row.Cursor = new Cursor(StandardCursorType.Hand);
                row.PointerPressed += (_, _) => actions.TargetClicked("power:" + p.Id);
                Targets.Add(row);
            }
            return row;
        }

        // the socket legend is the heading's tip (V15)
        var powers = new StackPanel { Spacing = 6, Children = { TownParts.Heading("Powers").With(h => ToolTip.SetTip(h, m.PowersNote)) } };
        foreach (var p in m.Powers) powers.Children.Add(PowerRow(p));
        powers.Children.Add(Patterns.Detail(m.PowersText));
        if (m.Detail is { } d)
        {
            var det = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Background = Brushes.Transparent, Children = { CardUi.Text(d.Name, 23, 27, null, FontWeight.Bold, title: true), CardUi.Chip(d.Usage, d.Usage == "Encounter" ? TagKind.Encounter : TagKind.Plain) } }
                        .With(h => ToolTip.SetTip(h, d.Note)),   // the rune rules are the title's tip
                    Patterns.Detail(d.Text),
                    // one damage number, the one a fight uses; what the runes changed is its tip (UI review N3)
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal, Spacing = 10, Background = Brushes.Transparent,
                        Children = { CardUi.Text(d.WithHit, 17, 22, null, FontWeight.Bold), CardUi.Text(d.WithBonus, 14, 22, CardUi.Res("InkSoft")) },
                    }.With(n => ToolTip.SetTip(n, d.PlainHit == d.WithHit && d.PlainBonus == d.WithBonus
                        ? $"No runes change it: {d.WithHit}, {d.WithBonus}."
                        : $"Without runes: {d.PlainHit}, {d.PlainBonus}.\nWith its runes: {d.WithHit}, {d.WithBonus}.")),
                },
            };
            foreach (var sock in d.Sockets)
            {
                if (sock.Rune is { } r)
                {
                    // The column is narrow: the rune and its text on top, the three buttons on their own row beneath so nothing leaves the frame.
                    var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 8, RowSpacing = 4 };
                    g.Children.Add(TownParts.Rune(true));
                    g.Children.Add(CardUi.Place(new StackPanel { Children = { CardUi.Text(r.Name, 15, 19, null, FontWeight.Bold), CardUi.Text(r.Detail, 13, 17, CardUi.Res("InkSoft"), wrap: true) } }, 1));
                    var btns = new StackPanel
                    {
                        Orientation = Orientation.Horizontal, Spacing = 6,
                        Children =
                        {
                            Button("Move", ButtonKind.Ghost, () => actions!.MoveClicked(r.Serial)),
                            Button("Stash", ButtonKind.Ghost, () => actions!.ToStashClicked(r.Serial)),
                            Button("Break", ButtonKind.Ghost, () => actions!.BreakClicked(r.Serial)),
                        },
                    };
                    Grid.SetRow(btns, 1); Grid.SetColumn(btns, 1);
                    g.Children.Add(btns);
                    det.Children.Add(g);
                }
                else det.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { TownParts.Rune(false), CardUi.Text("Empty. Pick a rune in the stash.", 13, 17, CardUi.Res("InkSoft")) } });
            }
            powers.Children.Add(new BzFrame { Level = 1, Margin = new Thickness(4, 0), Padding = new Thickness(13, 10), Content = det });
        }
        if (m.Notice is not null) powers.Children.Add(CardUi.Text(m.Notice, 14, 19, CardUi.Res("Rubric"), wrap: true));

        var row3 = new Grid { ColumnDefinitions = new ColumnDefinitions("380,400,*"), ColumnSpacing = 16, Margin = new Thickness(20, 4, 20, 16) };
        static Control Scroll(Control c) => new ScrollViewer { VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = new Border { Padding = new Thickness(0, 0, 8, 0), Child = c } };
        static Control Book(Control c) => new BzFrame { Level = 2, Padding = new Thickness(18, 16), VerticalAlignment = VerticalAlignment.Stretch, Content = Scroll(c) };
        row3.Children.Add(Book(who));
        row3.Children.Add(CardUi.Place(Book(wears), 1));
        row3.Children.Add(CardUi.Place(Book(powers), 2));
        // Close in the sheet itself, top right above the powers column (no board draws it yet: problems.md P58); Menu stays in the top bar
        CloseButton = new BzButton { Content = Words.Close, Kind = ButtonKind.Ghost, Size = ButtonSize.Small, OnTable = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 24, 0), IsEnabled = actions is not null };
        if (actions is not null) CloseButton.Click += (_, _) => actions.CloseClicked();
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        root.Children.Add(CloseButton);
        Grid.SetRow(row3, 1);
        root.Children.Add(row3);
        Content = root;
    }

    public BzButton CloseButton { get; }
}
