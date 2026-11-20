using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Mock;

namespace Ww.Blaze.Client.Avalonia.Gallery;

/// <summary>Gallery for M1.8: the combat grid in its modes (attack, move, aura) with the plain room beside them.</summary>
public sealed class CombatGridPage : UserControl
{
    public CombatGridPage(double tileSize = 32)
    {
        var row = new WrapPanel { Margin = new Thickness(24) };
        foreach (var (title, mode) in new[] { ("Attack", GridMode.Attack), ("Move", GridMode.Move), ("Aura", GridMode.Aura) })
        {
            var col = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 24, 16) };
            col.Children.Add(new TextBlock { Text = title, Classes = { "kit-heading" } });
            col.Children.Add(new BzCombatGrid { State = MockCombatGrid.Create(mode), TileSize = tileSize, Margin = new Thickness(0, 0, 40, 0) });
            row.Children.Add(col);
        }
        Background = (IBrush)Application.Current!.FindResource("BzGroundBrush")!;
        Content = row;
    }
}
