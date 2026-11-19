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
    /// <summary>Tool switch <c>--statusvalue name=x</c>: the bot values the status at x damage instead (to make it use a status power it would pass over).</summary>
    public static Dictionary<Status, double> Overrides { get; } = new();

    /// <summary>What the bot counts for a status on a hit. A one-turn Stun (ends at the end of the target's next turn, no save; the Stunned rune and Reality Warp, powers-and-runes.md 8.4)
    /// is worth what the rule charges for it: the plain encounter hit of the attacker's level minus the floor of 5.</summary>
    public static double Value(Status s, bool brief, int level) =>
        Overrides.TryGetValue(s, out var o) ? o
        : brief && s == Status.Stunned ? Model.Baseline.WeaponDamage(Model.Baseline.WeaponTierForLevel(level)) + 2 - 5
        : Price0(s);

    public static double Price(Status s) => Overrides.TryGetValue(s, out var o) ? o : Price0(s);

    private static double Price0(Status s) => s switch
    {
        Status.Slowed => 1, Status.Immobilized => 1, Status.Dazed => 2, Status.Weakened => 2,
        Status.Stunned => 3, Status.Blinded => 3, Status.Marked => 1, _ => 7
    };
}
