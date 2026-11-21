using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>
/// What the player (or the hero bot) can ask of the current hero. A command never names the actor: it is always the hero whose turn it is
/// (<see cref="Encounter.CurrentActor"/>). Creatures are named by their index in <see cref="Encounter.Combatants"/>, powers by the id of the attack
/// (<see cref="AttackDefinition.Id"/>, for class powers also <see cref="AttackDefinition.PowerId"/>). These records become the protocol's combat commands in M2.7.
/// </summary>
public abstract record Command;

/// <summary>Walk: the squares after the current one, in order. Each step is to an adjacent square (diagonals allowed, no corner cutting), rubble costs 2,
/// enemies cannot be passed, the last square must be free, and the total cost must fit in the speed that is left this turn.
/// <paramref name="ShiftForPower"/>: the walk includes the shift before the attack of that power (the Scout's Skirmish Shot), so the budget is the speed left plus that shift.
/// <paramref name="Dash"/>: the walk spends the standard action for a second move, so the budget is the speed left plus a whole speed again (rules.md, "Dash"). Once per turn, not with an attack or a surge, not after a shift that waits for its power.</summary>
public sealed record MoveCommand(IReadOnlyList<Pos> Path, string? ShiftForPower = null, bool Dash = false) : Command;

/// <summary>Use an attack power. One target for a Melee or Ranged attack (<paramref name="Target"/>); a Close burst needs neither; a Close blast needs the corner of
/// its square (<paramref name="Origin"/>, the square nearest the top left); an Area attack needs the centre (<paramref name="Origin"/>). The engine works out who is hit.
/// <paramref name="Mastery"/>: the hero's once-per-fight Spell Mastery makes a Close or Area attack one size larger.</summary>
public sealed record UsePowerCommand(string AttackId, int? Target = null, Pos? Origin = null, bool Mastery = false) : Command;

/// <summary>Spend one pool surge during the fight (decided 2026-11-20: as the standard action, once per hero per fight, heals a part of max HP).
/// <paramref name="Revive"/>: an adjacent downed ally instead of the hero itself (only when the rules switch allows it).</summary>
public sealed record UseSurgeCommand(int? Revive = null) : Command;

/// <summary>End the turn: end-of-turn effects and saving throws happen, then the next creature plays.</summary>
public sealed record EndTurnCommand : Command;

/// <summary>Why a command was refused. The state is unchanged after a refusal.</summary>
public enum Refusal
{
    None,
    FightOver,
    NotAHeroTurn,
    UnknownPower,
    PowerUsed,
    ActionSpent,
    NoMovementLeft,
    BadPath,
    TooFar,
    BadTarget,
    NoTargets,
    NoLineOfSight,
    NoSurge,
    Dazed,
    NotAllowed,
    /// <summary>A reaction waits for an answer; only React or Decline are accepted.</summary>
    ReactionPending,
    /// <summary>React or Decline without a pending reaction.</summary>
    NoReactionPending
}

/// <summary>The answer to a command: accepted with the events it caused (empty unless the fight records events), or refused with a reason.</summary>
public sealed record CommandResult(Refusal Refusal, IReadOnlyList<GameEvent> Events, string? Detail = null)
{
    public bool Ok => Refusal == Refusal.None;
}

/// <summary>What is left of the current hero's turn.</summary>
public sealed record TurnStatus(int Actor, int SpeedLeft, bool StandardUsed, bool MinorUsed, bool Moved, bool SurgeAvailable);
