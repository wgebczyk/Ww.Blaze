namespace Ww.Blaze.Client.Avalonia.Controls;

/// <summary>Display options the player can change (Options on the main menu). In memory only for now; the combat grid reads <see cref="Tilt"/> when it is created.</summary>
public static class ViewSettings
{
    public const double DefaultTilt = 30, MaxTilt = 40;
    private static double _tilt = DefaultTilt;

    /// <summary>How far the combat map leans back like a tabletop, in degrees: 0 (flat, top-down) to 40.</summary>
    public static double Tilt
    {
        get => _tilt;
        set => _tilt = Math.Clamp(Math.Round(value), 0, MaxTilt);
    }
}
