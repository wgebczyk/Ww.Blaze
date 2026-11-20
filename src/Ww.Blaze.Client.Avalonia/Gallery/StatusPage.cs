using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Gallery;

/// <summary>Gallery for M1.6: the eight status icons and the three overflow cases of the StatusIcons board.</summary>
public sealed class StatusPage : UserControl
{
    private static IBrush Res(string name) => (IBrush)Application.Current!.FindResource($"Bz{name}Brush")!;

    public StatusPage()
    {
        var root = new StackPanel { Spacing = 28, Margin = new Thickness(48, 36) };
        root.Children.Add(new TextBlock { Text = "Status icons", Classes = { "heading" } });

        var legend = new WrapPanel { Width = 1000, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var k in Enum.GetValues<StatusKind>())
            legend.Children.Add(new BzStatusChip { Kind = k, Margin = new Thickness(0, 0, 18, 8) });
        root.Children.Add(legend);

        var cases = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 48 };
        cases.Children.Add(Case("1 · One status", "Icon and name, under the portrait.", StatusKind.Weakened));
        cases.Children.Add(Case("2 · Two fit", "Icon and name while they fit the row.", StatusKind.Slowed, StatusKind.Marked));
        cases.Children.Add(Case("3 · Too many", "The row switches to icons only. Hover an icon for its name.",
            StatusKind.Slowed, StatusKind.Marked, StatusKind.Weakened, StatusKind.Stunned));
        cases.Children.Add(Case("4 · More than six", "The first five icons and +N.", Enum.GetValues<StatusKind>()));
        root.Children.Add(cases);

        Background = Res("Ground");
        Content = root;
    }

    private static Control Case(string title, string note, params StatusKind[] statuses)
    {
        var p = new StackPanel { Width = 220, Spacing = 8 };
        p.Children.Add(new TextBlock { Text = title, Classes = { "kit-heading" } });
        p.Children.Add(new TextBlock { Text = note, Classes = { "voice" }, TextWrapping = TextWrapping.Wrap, Height = 40 });
        var frame = new BzFrame { Level = 2, Padding = new Thickness(10, 8) };
        var inner = new StackPanel { Spacing = 6 };
        inner.Children.Add(new TextBlock { Text = "Brann", Classes = { "frame-title" }, FontSize = 17 });
        inner.Children.Add(new BzStatusRow { Statuses = statuses });
        frame.Content = inner;
        p.Children.Add(frame);
        return p;
    }
}
