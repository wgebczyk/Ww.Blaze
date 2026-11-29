namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>Display options the player can change (Options on the main menu). In memory only for now; the combat screen reads them when it is built.</summary>
public static class ViewSettings
{
    public const double DefaultTilt = 30, MaxTilt = 40;
    private static double _tilt = DefaultTilt;
    private static double _uiScale = 1;

    /// <summary>How far the combat map leans back like a tabletop, in degrees: 0 (flat, top-down) to 40.</summary>
    public static double Tilt
    {
        get => _tilt;
        set => _tilt = Math.Clamp(Math.Round(value), 0, MaxTilt);
    }

    /// <summary>How big the controls around the combat map are drawn: 1, 1.5 or 2 times their design size (never more than the window can hold).</summary>
    public static double UiScale
    {
        get => _uiScale;
        set => _uiScale = Math.Round(Math.Clamp(value, 1, 2) * 2) / 2;
    }
}
