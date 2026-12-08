using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>One attack being valued or resolved: who, against whom, which attack, from how far.</summary>
public readonly record struct AttackContext(Combatant Attacker, Combatant Target, AttackDefinition Attack, int Distance);

/// <summary>
/// A temporary effect on one combatant (an aura's effect, later also statuses). All members are optional and add up with
/// the combatant's other modifiers. The attack and defense hooks are evaluated per attack, so a modifier can look at the
/// attack kind, the defense it targets, the distance, or who the target is.
/// </summary>
public sealed record Modifier(string Source)
{
    /// <summary>The creature whose aura gives this modifier (-1 when not an aura's), and the aura: a saved fight rebuilds the modifier from them.</summary>
    public int Bearer { get; init; } = -1;
    public string? Aura { get; init; }

    /// <summary>Added to this combatant's attack roll when it is the attacker.</summary>
    public Func<AttackContext, int>? Attack { get; init; }
    /// <summary>Added to the defense this combatant is attacked against when it is the target.</summary>
    public Func<AttackContext, int>? Defense { get; init; }
    /// <summary>Added to speed (never below 0 in total).</summary>
    public int Speed { get; init; }
    /// <summary>Taken off every hit's damage (to a minimum of 0).</summary>
    public int DamageReduction { get; init; }
    /// <summary>Taken off every ongoing damage tick (to a minimum of 0).</summary>
    public int ResistOngoing { get; init; }
    /// <summary>Hit points regained at the start of the turn.</summary>
    public int Heal { get; init; }
    /// <summary>Heal only while at or below half hit points.</summary>
    public bool HealOnlyBloodied { get; init; }
    /// <summary>Damage taken at the start of the turn.</summary>
    public int StartDamage { get; init; }
    /// <summary>Statuses the combatant has while it carries this modifier (an aura's status rune, races.md 4): no save, no source, gone when it leaves the aura.</summary>
    public IReadOnlyList<Status>? Statuses { get; init; }
}
