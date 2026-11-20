namespace Ww.Blaze.Content;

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
    BasicAttack,
    /// <summary>The ally shifts up to Value squares (Directing Strike): a melee ally closes in on the enemy, a ranged ally in melee steps away.</summary>
    Shift
}

public enum AllyScope { Self, OneAlly, TwoAllies, Burst, AllAllies }

/// <param name="Range">OneAlly and TwoAllies: allies within this many squares of the user; Burst: within this radius of the user.</param>
/// <param name="Scale">Heal only: multiplies the heal amount (the Cleric's heal powers heal twice the heal amount, decided 2026-11-18).</param>
public sealed record AllyEffect(AllyEffectKind Kind, int Value, AllyScope Scope, int Range, double Scale = 1);

public static class AllyEffects
{

}
