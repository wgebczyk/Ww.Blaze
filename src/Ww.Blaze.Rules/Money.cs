namespace Ww.Blaze.Rules;

/// <summary>
/// Loot and essence are <see cref="decimal"/> (review E4): the prices come from the creature-cost math in <see cref="double"/>, and <see cref="Of"/> is the one place that turns
/// such a figure into money, rounded to <see cref="Places"/> decimals. After it the sums, fees and the halving of a failed run are exact, so a total never drifts by a binary fraction.
/// </summary>
public static class Money
{
    /// <summary>Far below any price the game shows, far above the noise of a double (a cast alone keeps it: 0.1 is 0.1000000000000000055511151231 as decimal).</summary>
    public const int Places = 6;

    /// <summary>A price or reward from the cost math, as money.</summary>
    public static decimal Of(double value) => Math.Round((decimal)value, Places, MidpointRounding.AwayFromZero);
}
