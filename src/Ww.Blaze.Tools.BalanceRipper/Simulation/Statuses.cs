namespace Ww.Blaze.Tools.BalanceRipper.Simulation;

/// <summary>
/// Statuses of powers-and-runes.md 3.1. The docs price them but do not define them, so the effects below are **sim proposals**:
/// Slowed: half speed. Immobilized: speed 0. Dazed: move or attack in a turn, not both. Weakened: hit damage dealt is halved.
/// Stunned: loses the turn. Blinded: -5 on attack rolls. Dominated: approximated as Stunned (the dominator's use of the creature is not modelled).
/// All end with a saving throw at the end of the afflicted creature's turn (d20 of 10 or more, like ongoing damage).
/// </summary>
public enum Status { Slowed, Immobilized, Dazed, Weakened, Stunned, Blinded, Dominated }

public static class Statuses
{
    /// <summary>Tool switch <c>--nostatuses</c>: powers apply no statuses (the baseline for measuring them).</summary>
    public static bool Enabled { get; set; } = true;

    public const int BlindedPenalty = 5;

    /// <summary>The bot values a status at the damage the power gave up for it (the design price, powers-and-runes.md 3.1), so it is neutral about a status power.</summary>
    public static double Price(Status s) => s switch
    {
        Status.Slowed => 1, Status.Immobilized => 1, Status.Dazed => 2, Status.Weakened => 2,
        Status.Stunned => 3, Status.Blinded => 3, _ => 7
    };
}
