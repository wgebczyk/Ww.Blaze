using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>One part of a number: where it came from and how much it added (a bonus from an aura, a passive, a buff, a penalty).</summary>
public sealed record Part(string Source, int Value);

/// <summary>
/// A structured, ordered fact about the fight (architecture 7.4): the client builds the combat log rows and the animation from these.
/// Events carry explain data: the d20, every part of the attack bonus and the defense (auras, buffs, passives, penalties), hit or miss, damage by component.
/// Creatures are named by their index in <see cref="Encounter.Combatants"/>. They exist only when the fight records events (<see cref="Encounter.RecordEvents"/>).
/// </summary>
public abstract record GameEvent
{
    /// <summary>Position in the fight's event list, from 0.</summary>
    public int Seq { get; init; }
}

public sealed record UnitStart(int Unit, bool IsHero, string DefinitionId, string Name, Pos Pos, int Hp, int MaxHp);

public sealed record FightStarted(IReadOnlyList<UnitStart> Units, IReadOnlyList<int> InitiativeOrder, int MapSize) : GameEvent;
public sealed record RoundStarted(int Round) : GameEvent;
public sealed record TurnStarted(int Unit, int Round) : GameEvent;
/// <summary>The turn is lost: the creature is stunned or dominated (or already down after the start-of-turn damage).</summary>
public sealed record TurnSkipped(int Unit, string Reason) : GameEvent;
public sealed record TurnEnded(int Unit) : GameEvent;
public sealed record PerceptionChecked(int Unit, int Target, string Kind, bool Passed, int Roll, int Bonus, int Dc) : GameEvent;

/// <summary><paramref name="Kind"/>: walk (a move), shift (before or after an attack, or a reaction) or forced (push, pull, slide).</summary>
public sealed record UnitMoved(int Unit, IReadOnlyList<Pos> Path, int Cost, string Kind) : GameEvent;

public sealed record PowerUsed(int Unit, string AttackId, string? PowerId, IReadOnlyList<int> Targets, Pos? Origin, bool Mastery, string Action) : GameEvent;

/// <summary>An attack roll. <paramref name="D20"/> + <paramref name="AttackBonus"/> against <paramref name="Defense"/>; the parts add up to the bonus and to the defense (the first part is the attack's or the creature's own value).</summary>
public sealed record AttackRolled(int Unit, int Target, string AttackId, int D20, int AttackBonus, IReadOnlyList<Part> BonusParts,
    string DefenseKind, int Defense, IReadOnlyList<Part> DefenseParts, bool Hit, bool Crit, string? Note) : GameEvent;

/// <summary>Damage to a creature, by component (hit damage, a passive's package, ally focus, halving by Weakened, then the target's resist).</summary>
public sealed record DamageDealt(int? Source, int Target, string Cause, IReadOnlyList<Part> Parts, int Resisted, int Total, int HpAfter) : GameEvent;

public sealed record Healed(int Unit, int Amount, string Cause, int HpAfter) : GameEvent;
public sealed record SurgeUsed(int Unit, int Target, int Amount, int PoolLeft, string Action) : GameEvent;
public sealed record UnitDowned(int Unit, int? By) : GameEvent;

public sealed record StatusApplied(int Unit, string Status, int? Source, bool Brief) : GameEvent;
/// <summary><paramref name="Roll"/> is the saving throw (d20, 10 or more ends it), null when the status simply ran out.</summary>
public sealed record StatusEnded(int Unit, string Status, int? Roll) : GameEvent;
public sealed record OngoingApplied(int Unit, string Kind, int Value, int? Source) : GameEvent;
public sealed record OngoingEnded(int Unit, string Kind, int? Roll) : GameEvent;

/// <summary>A bonus or resist given to an ally by a power (until the end of its next turn, or two with Lasting Refrain).</summary>
public sealed record BuffApplied(int Unit, string Kind, int Value, int Turns, int Source) : GameEvent;

/// <summary>A passive or reaction that fired (Evasive Roll, Last Rite, Adrenaline Rush, a deflected hit ...).</summary>
public sealed record Triggered(int Unit, string Id, string Detail) : GameEvent;

public sealed record FightEnded(Outcome Outcome, int Rounds) : GameEvent;
