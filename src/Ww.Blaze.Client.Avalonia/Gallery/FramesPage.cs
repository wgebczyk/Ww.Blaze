using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Gallery;

/// <summary>Gallery for M1.4: the 12 cells of the DSFrames board (3 levels × 4 states). Sample text is made up, as on the board.</summary>
public sealed class FramesPage : UserControl
{
    private static readonly (int Level, string Title, string Note, double Width, Thickness Padding)[] Levels =
    [
        (1, "Level 1 · Line", "Small things you scan: list and table rows, inputs, tooltips, log rows. One quiet line, tight corner.", 300, new Thickness(12, 8)),
        (2, "Level 2 · Filet", "The workhorse. Cards, tiles, nodes, side panels. Double line, scooped corners, diamonds.", 330, new Thickness(18, 10)),
        (3, "Level 3 · Grand", "Moments. Dialogs, results, level up, menu, epilogue. Triple line, large scoop, ornament on the top edge.", 400, new Thickness(26, 20)),
    ];

    public FramesPage()
    {
        var root = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 24, Margin = new Thickness(48, 36) };
        foreach (var (level, title, note, width, padding) in Levels)
        {
            var col = new StackPanel { Spacing = 3 }; // each frame brings its own reserved outset (BzFrame.Outset) as space between rows
            var head = new StackPanel { Margin = new Thickness(76 + BzFrame.Outset.Left, 0, 0, 0), Width = width, Height = 100 };
            head.Children.Add(new TextBlock { Text = title, FontFamily = (FontFamily)Application.Current!.FindResource("BzTitleFont")!, FontWeight = FontWeight.Bold, FontSize = 23, LineHeight = 27, Foreground = (IBrush)Application.Current!.FindResource("BzTableTitleBrush")! });
            head.Children.Add(new TextBlock { Text = note, Classes = { "voice" }, TextWrapping = TextWrapping.Wrap, FontStyle = FontStyle.Normal, Foreground = (IBrush)Application.Current!.FindResource("BzTableMutedBrush")! });
            col.Children.Add(head);

            foreach (var state in Enum.GetValues<FrameState>())
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
                row.Children.Add(new TextBlock { Text = state.ToString().ToUpperInvariant(), Classes = { "caption" }, Width = 62, VerticalAlignment = VerticalAlignment.Center, Foreground = (IBrush)Application.Current!.FindResource("BzTableMutedBrush")! });
                row.Children.Add(new BzFrame { Level = level, State = state, Width = width, Padding = padding, Content = Sample(level, state) });
                col.Children.Add(row);
            }
            root.Children.Add(col);
        }
        Background = (IBrush)Application.Current!.FindResource("BzTableBrush")!;
        Content = root;
    }

    private static Control Sample(int level, FrameState state)
    {
        if (level == 1)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            g.Children.Add(new TextBlock { Text = "Hollow Mine", });
            var r = new TextBlock { Text = "levels 11 to 14", Classes = { "voice" }, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(r, 1);
            g.Children.Add(r);
            return g;
        }
        var s = new StackPanel();
        s.Children.Add(new TextBlock { Text = level == 2 ? "Cinder Vault" : "Gate boss", Classes = { "frame-title" } });
        s.Children.Add(new TextBlock { Text = level == 2 ? $"{state} · levels 6 to 10" : $"{state} · the way is guarded", Classes = { "voice" }, FontSize = 14 });
        return s;
    }
}
