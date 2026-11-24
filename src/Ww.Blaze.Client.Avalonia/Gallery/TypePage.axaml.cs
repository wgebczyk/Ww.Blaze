using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Ww.Blaze.Client.Avalonia.Gallery;

public partial class TypePage : UserControl
{
    /// <summary>The named colours of the Parchment kit (Foundations board).</summary>
    public static readonly string[] ColourNames =
        ["Paper", "PaperDeep", "PaperFaded", "Ink", "InkSoft", "InkFaint", "Rubric", "Gilt", "GiltInk", "Lapis", "Verdigris", "Umber", "Violet", "Table", "TableLine", "TableText", "TableMuted", "GiltBright"];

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
                    new Border { Height = 44, Background = brush, BorderBrush = (IBrush)Application.Current!.FindResource("BzInkFaintBrush")!, BorderThickness = new Thickness(1) },
                    new TextBlock { Text = name, FontWeight = FontWeight.Bold, FontSize = 14 },
                },
            });
        }
    }
}
