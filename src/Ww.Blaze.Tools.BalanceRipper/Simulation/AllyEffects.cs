namespace Ww.Blaze.Tools.BalanceRipper.Simulation;

/// <summary>What a power does for the hero's side when it hits (class pages: "allies in the burst get +2 attack", "one ally regains the heal amount").</summary>
public enum AllyEffectKind
{
    /// <summary>+Value to attack rolls until the end of the ally's next turn.</summary>
    AttackBonus,
    /// <summary>+Value to AC until the end of the ally's next turn.</summary>
    ArmorClassBonus,
    /// <summary>+Value to all defenses until the end of the ally's next turn.</summary>
    AllDefensesBonus,
    /// <summary>Resist Value to all damage until the end of the ally's next turn.</summary>
    Resist,
    /// <summary>Allies deal +Value damage to the target until the end of the user's next turn (0 = the +5/+10 step).</summary>
    DamageOnTarget,
    /// <summary>Regain Value hit points (0 = the heal amount of the user's level).</summary>
    Heal,
    /// <summary>The ally makes a basic attack against the same target, if it can reach it from where it stands.</summary>
    BasicAttack
}

public enum AllyScope { Self, OneAlly, TwoAllies, Burst, AllAllies }

/// <param name="Range">OneAlly and TwoAllies: allies within this many squares of the user; Burst: within this radius of the user.</param>
public sealed record AllyEffect(AllyEffectKind Kind, int Value, AllyScope Scope, int Range);

public static class AllyEffects
{
    /// <summary>Tool switch <c>--nobuffs</c>: powers give their side no buffs, heals or ally attacks (the baseline for measuring them).</summary>
    public static bool Enabled { get; set; } = true;

    /// <summary>Tool switch <c>--stackbuffs</c>: bonuses of the same kind from different sources add up. Default: the highest one counts
    /// (class-balance-review.md 2 proposes this rule).</summary>
    public static bool Stack { get; set; }
}
