namespace Ww.Blaze.Rules;

/// <summary>Who decides a hero's reactions (decision D7).</summary>
public enum HeroReactionMode
{
    /// <summary>The engine takes every legal reaction itself (the simulator, and the fights played by <see cref="Encounter.Run"/> without a player).</summary>
    Automatic,
    /// <summary>Each time a hero's reaction can happen the fight stops with a <see cref="ReactionPrompt"/> and waits for <see cref="ReactCommand"/> or <see cref="DeclineCommand"/>.</summary>
    Ask
}

/// <summary>
/// A reaction that is legal right now and waits for the player. <paramref name="Trigger"/> is what set it off: "attack" (an attack roll, the d20 is
/// in <paramref name="D20"/>), "move" (a creature ended a move), or "damage" (a hit point change such as a downed ally). Creatures are indexes in <see cref="Encounter.Combatants"/>.
/// </summary>
public sealed record ReactionPrompt(int Id, int Reactor, string ReactionId, string Trigger, int? Attacker, int? Target, string? AttackId, int? D20);

/// <summary>Take the pending reaction. Names the hero and the reaction so that a late or doubled answer cannot be taken for another prompt.</summary>
public sealed record ReactCommand(int Reactor, string ReactionId) : Command;

/// <summary>Do not take the pending reaction. Nothing is spent; the same reaction can be offered again for a later trigger.</summary>
public sealed record DeclineCommand : Command;

/// <summary>The fight stopped and asks a hero's player (the prompt as it appears in the event list and in snapshots).</summary>
public sealed record ReactionOffered(ReactionPrompt Prompt) : GameEvent;

/// <summary>The answer to a prompt.</summary>
public sealed record ReactionAnswered(int Reactor, string ReactionId, bool Taken) : GameEvent;

public sealed partial class Encounter
{
    private const string IronCounterId = "iron-counter";

    private HeroReactionMode _reactionMode;
    private ReactionPrompt? _pending;
    private int _promptSeq;
    private ReactionPrompt? _trigger;   // what is happening now; becomes the context of the next prompt

    /// <summary>Set before the fight starts. Automatic by default.</summary>
    public HeroReactionMode HeroReactions
    {
        get => _reactionMode;
        set
        {
            if (_started) throw new InvalidOperationException("The reaction mode is set before the fight starts.");
            _reactionMode = value;
        }
    }

    /// <summary>The reaction that waits for an answer (null when none). While it is set only <see cref="ReactCommand"/> and <see cref="DeclineCommand"/> are accepted.</summary>
    public ReactionPrompt? PendingReaction { get { EnsureStarted(); return _pending; } }

    /// <summary>The engine threw: the fight is half applied and must be thrown away.</summary>
    public bool Failed { get; private set; }

    private void Note(string trigger, int? attacker, int? target, string? attackId = null, int? d20 = null) =>
        _trigger = new ReactionPrompt(0, -1, "", trigger, attacker, target, attackId, d20);

    /// <summary>The answer to the pending prompt: the frame that asked goes on (see <see cref="OfferFrame"/>).</summary>
    private CommandResult Answer(Command command, ReactionPrompt p)
    {
        if (Failed) throw new InvalidOperationException("The fight failed earlier.");
        bool taken;
        switch (command)
        {
            case ReactCommand r when r.Reactor == p.Reactor && r.ReactionId == p.ReactionId: taken = true; break;
            case ReactCommand: return new CommandResult(Refusal.BadTarget, [], "the pending reaction is " + p.ReactionId + " of " + p.Reactor);
            case DeclineCommand: taken = false; break;
            default: return new CommandResult(Refusal.ReactionPending, [], "answer " + p.ReactionId + " of " + p.Reactor + " first");
        }
        _pendingFrom = _events.Count;
        _answer = taken;
        _pending = null;
        Pump();
        return new CommandResult(Refusal.None, _recording ? _events.Skip(_pendingFrom).ToArray() : []);
    }
}
