using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Ww.Blaze.Client.Avalonia.Gallery;

public partial class TypePage : UserControl
{
    /// <summary>The 13 named colours of DSUsage, in board order.</summary>
    public static readonly string[] ColourNames =
        ["Ground", "Panel", "Raised", "Line", "GoldLine", "Gold", "Ember", "Cyan", "Green", "Red", "Text", "Parchment", "Muted"];

    public TypePage()
    {
        InitializeComponent();
        var swatches = this.FindControl<WrapPanel>("Swatches")!;
        foreach (var name in ColourNames)
        {
            var brush = (IBrush)Application.Current!.FindResource($"Bz{name}Brush")!;
            swatches.Children.Add(new StackPanel
            {
                Width = 112,
                Margin = new Thickness(0, 0, 12, 12),
                Children =
                {
                    new Border { Height = 44, Background = brush, BorderBrush = (IBrush)Application.Current.FindResource("BzLineBrush")!, BorderThickness = new Thickness(1) },
                    new TextBlock { Text = name, FontWeight = FontWeight.Bold, FontSize = 14 },
                },
            });
        }
    }
}
