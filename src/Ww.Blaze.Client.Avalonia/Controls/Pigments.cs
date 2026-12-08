using Avalonia.Media;

namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>
/// The hero colours of the presenters are the bright ones of the old dark theme; on paper the Parchment kit uses darker pigments (gilt, lapis, verdigris and so on). Tokens on the board, the initiative bar and the turn bar
/// draw the pigment of a colour; any other colour is darkened to about the same depth.
/// </summary>
public static class Pigments
{
    private static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["#e2b857"] = "#a8801f", ["#6fb0d6"] = "#2f4a7a", ["#7fc9a0"] = "#3f6b4e", ["#d98fc7"] = "#7a3a6f", ["#c9a27f"] = "#8a4a12", ["#9a8fe0"] = "#5b3f7a",
        ["#e8833a"] = "#8a4a12",
    };

    /// <summary>The hero colours, in party order (gilt, lapis, verdigris, plum, umber, violet). Never rubric: that is danger. Every screen takes a hero's colour from
    /// <see cref="Live.HeroView.Tint"/>, which reads this list.</summary>
    public static readonly IReadOnlyList<string> Heroes = ["#a8801f", "#2f4a7a", "#3f6b4e", "#7a3a6f", "#8a4a12", "#5b3f7a"];

    public static Color For(string hex)
    {
        if (Map.TryGetValue(hex, out var pigment)) return Color.Parse(pigment);
        if (Heroes.Contains(hex, StringComparer.OrdinalIgnoreCase)) return Color.Parse(hex);
        var c = Color.Parse(hex);
        return Color.FromRgb((byte)(c.R * 0.6), (byte)(c.G * 0.6), (byte)(c.B * 0.6));
    }
}
