namespace Ww.Blaze.Tools.BalanceRipper.Simulation;

/// <summary>
/// Statuses of powers-and-runes.md 3.1. The docs price them but do not define them, so the effects below are **sim proposals**:
/// Slowed: half speed. Immobilized: speed 0. Dazed: move or attack in a turn, not both. Weakened: hit damage dealt is halved.
/// Stunned: loses the turn. Blinded: -5 on attack rolls. Dominated: approximated as Stunned (the dominator's use of the creature is not modelled).
/// Marked (rules.md 2.1): -2 on attack rolls against anyone but the creature that marked it, one marker at a time (a new mark replaces the old).
/// All but Marked end with a saving throw at the end of the afflicted creature's turn (d20 of 10 or more, like ongoing damage);
/// Marked ends at the end of the afflicted creature's next turn with no save.
/// </summary>
public enum Status { Slowed, Immobilized, Dazed, Weakened, Stunned, Blinded, Dominated, Marked }

public static class Statuses
{
    /// <summary>Tool switch <c>--nostatuses</c>: powers apply no statuses (the baseline for measuring them).</summary>
    public static bool Enabled { get; set; } = true;

    public const int BlindedPenalty = 5;
    public const int MarkedPenalty = 2;

    /// <summary>The bot values a status at the damage the power gave up for it (the design price, powers-and-runes.md 3.1), so it is neutral about a status power.</summary>
    public static double Price(Status s) => s switch
    {
        Status.Slowed => 1, Status.Immobilized => 1, Status.Dazed => 2, Status.Weakened => 2,
        Status.Stunned => 3, Status.Blinded => 3, Status.Marked => 1, _ => 7
    };
}
