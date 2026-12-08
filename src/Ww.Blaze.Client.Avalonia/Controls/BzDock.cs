using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The right dock of the Try 2 screens (boards P2Room, P2Level): 360 wide, full height, a tan wash over the linen (the board's ".bz-table.linen aside"), with a header (the game mark and Menu, then the screen's name, a
/// line under it and a small caption on the right), a body that takes the rest of the height, and an optional footer. The combat log and the level panel are bodies of it.
/// </summary>
public static class BzDock
{
    public const double Width = 360;

    /// <param name="counters">Loot and essence of this floor, right of the name (board P2Room); the floor panel shows them in its body instead.</param>
    public static Control Create(Action? menu, string title, string? subtitle, string? caption, Control body, Control? footer = null, Control? badge = null, (int Loot, int Essence)? counters = null)
    {
        var font = (FontFamily)Application.Current!.FindResource("BzTitleFont")!;
        var menuIcon = new global::Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M4 7 H20 M4 12 H20 M4 17 H20"), Stroke = ShellRes.Brush("Ink"), StrokeThickness = 1.8, StrokeLineCap = PenLineCap.Round,
            Width = 16, Height = 16, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center,
        };
        var menuButton = new BzButton
        {
            Kind = ButtonKind.Ghost, Size = ButtonSize.Small, VerticalAlignment = VerticalAlignment.Center,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6,
                Children = { menuIcon, new TextBlock { Text = "Menu", FontFamily = font, FontWeight = FontWeight.Bold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, TextDecorations = TextDecorations.Underline } },
            },
        };
        if (menu is not null) menuButton.Click += (_, _) => menu();
        var mark = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        mark.Children.Add(new TextBlock { Text = "Blaze", FontFamily = font, FontWeight = FontWeight.Bold, FontSize = 26, LineHeight = 30, Foreground = ShellRes.Brush("Rubric"), VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(menuButton, 1);
        mark.Children.Add(menuButton);

        var name = new StackPanel();
        name.Children.Add(new TextBlock { Text = title, FontFamily = font, FontWeight = FontWeight.Bold, FontSize = 19, LineHeight = 22, Foreground = ShellRes.Brush("Ink") });
        if (subtitle is not null) name.Children.Add(new TextBlock { Text = subtitle, Classes = { "voice" }, FontSize = 13, LineHeight = 16 });
        var nameRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        nameRow.Children.Add(name);
        if (badge is not null)   // beside the name, left of the caption: the XP warning (M6.7)
        {
            nameRow.ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto");
            nameRow.ColumnSpacing = 8;
            Grid.SetColumn(badge, 1);
            nameRow.Children.Add(badge);
        }
        if (counters is { } c)
        {
            static TextBlock Num(int v) => new() { Text = v.ToString(), FontWeight = FontWeight.Bold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, Foreground = ShellRes.Brush("Ink") };
            static Control Cap(string t) { var x = PanelText.Caps(t); x.VerticalAlignment = VerticalAlignment.Center; return x; }
            var nums = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Children = { Cap("Loot"), Num(c.Loot), new Border { Width = 8 }, Cap("Essence"), Num(c.Essence) } };
            nameRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            Grid.SetColumn(nums, nameRow.ColumnDefinitions.Count - 1);
            nameRow.Children.Add(nums);
        }
        if (caption is not null)
        {
            var cap = PanelText.Caps(caption);
            cap.VerticalAlignment = VerticalAlignment.Bottom;
            Grid.SetColumn(cap, badge is null ? 1 : 2);
            nameRow.Children.Add(cap);
        }

        // the header's closing rule: ink, a light edge under it, then the soft rule (board: border-bottom + 0 1px #efe3c6, 0 2px rule)
        var header = new StackPanel
        {
            Children =
            {
                new Border { Padding = new Thickness(18, 14, 18, 12), Child = new StackPanel { Spacing = 10, Children = { mark, nameRow } } },
                new Border { Height = 1, Background = ShellRes.Brush("Ink") },
                new Border { Height = 1, Background = new SolidColorBrush(Color.Parse("#efe3c6")) },
                new Border { Height = 1, Background = ShellRes.Brush("Rule") },
            },
        };

        var col = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        Grid.SetRow(body, 1);
        col.Children.Add(header);
        col.Children.Add(body);
        if (footer is not null) { Grid.SetRow(footer, 2); col.Children.Add(footer); }

        return new Border
        {
            Width = Width, VerticalAlignment = VerticalAlignment.Stretch,
            // board: ".bz-table.linen aside" washes the dock with rgba(150,126,92,.35) to .15 top to bottom over the linen (#cbb894), so it is tan, not paper
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#b8a480"), 0), new GradientStop(Color.Parse("#c3af8a"), 1) },
            },
            BorderBrush = ShellRes.Brush("Ink"), BorderThickness = new Thickness(1, 0, 0, 0),
            BoxShadow = BoxShadows.Parse("-6 0 18 0 #593C2814"),
            Child = new Grid
            {
                Children =
                {
                    new Border { IsHitTestVisible = false, Background = LinenTable.LoadNoise(), Opacity = 0.5 },
                    new Border { IsHitTestVisible = false, BoxShadow = BoxShadows.Parse("inset 0 0 40 0 #40783E1E") },   // the paper's darkened edge
                    col,
                },
            },
        };
    }

    /// <summary>A footer line with a rule above it (the combat log's hint, the level panel's Leave row).</summary>
    public static Border Footer(Control content, Thickness padding) =>
        new() { Padding = padding, BorderBrush = ShellRes.Brush("Rule"), BorderThickness = new Thickness(0, 1, 0, 0), Child = content };
}
