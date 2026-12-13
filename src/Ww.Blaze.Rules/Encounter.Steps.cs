using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>What a fight is made of (plan M2.3: <c>Create(seed, setup)</c>).</summary>
/// <param name="HeroHp">Optional starting hit points per hero (dungeon runs carry damage between fights; 0 = down).</param>
/// <param name="Surges">The party's pool surges available during the fight (null = none).</param>
/// <param name="Entry">The door the party enters by (decision D17); the heroes start next to it, the enemies in the far half. West by default, which is what the simulator measured.</param>
/// <param name="Layout">A fixed field and fixed squares (tests, the combat rooms of M2.6); null = a random layout and random squares from the seed.</param>
public sealed record FightSetup(IReadOnlyList<CreatureDefinition> Heroes, IReadOnlyList<CreatureDefinition> Enemies, RulesConfig Rules,
    IReadOnlyList<int>? HeroHp = null, SurgeBudget? Surges = null, FightLayout? Layout = null, DoorSide Entry = DoorSide.West,
    IReadOnlyDictionary<string, int>? BestiaryKills = null);

/// <summary>A field with the starting squares of every hero and enemy (in the order of the setup's lists).</summary>
public sealed record FightLayout(BattleMap Map, IReadOnlyList<Pos> HeroSquares, IReadOnlyList<Pos> EnemySquares);

/// <summary>
/// The stepped fight. Monsters (and bosses with several actions) are played by the bot inside <see cref="Apply"/>; a hero's turn waits for commands
/// (<see cref="MoveCommand"/>, <see cref="UsePowerCommand"/>, <see cref="UseSurgeCommand"/>, <see cref="EndTurnCommand"/>). The simulator plays the heroes
/// through the same door: <see cref="BotCommand"/> gives the bot's next command for the hero whose turn it is, <see cref="Run"/> applies them until the fight is over.
/// </summary>
public sealed partial class Encounter
{
    private Combatant[] _order = [];
    private int _idx, _round;
    private bool _started;
    private Outcome? _outcome;
    private Combatant? _current;
    private TurnState _turn = new();
    private readonly HashSet<Combatant> _windUsed = new();
    private readonly HashSet<int> _revealedEnemies = new();
    private readonly HashSet<int> _revealedEnemyAttacks = new();
    private IReadOnlyDictionary<string, int>? _bestiaryKills;
    private Rng _perceptionRng = new(0x50455243L);

    private bool _recording;
    private readonly List<GameEvent> _events = new();
    private int _pendingFrom;
    private int _eventBase;   // events before a restore (they are not kept): the numbering goes on from there

    /// <summary>A fight from a seed and a setup. The seed decides the map, the placement, the initiative and every roll.</summary>
    public static Encounter Create(long seed, FightSetup setup) =>
        new(setup.Heroes, setup.Enemies, new Rng(seed), setup.Rules, setup.HeroHp, setup.Layout, setup.Entry) { Surges = setup.Surges, _bestiaryKills = setup.BestiaryKills, _perceptionRng = new Rng(seed ^ 0x50455243L) };

    /// <summary>Record structured events (see <see cref="GameEvent"/>); set before the first command. Off by default: the simulator plays millions of fights.</summary>
    public bool RecordEvents
    {
        get => _recording;
        set
        {
            if (_started) throw new InvalidOperationException("Events are switched on before the fight starts.");
            _recording = value;
        }
    }

    /// <summary>Every event of the fight so far (empty unless <see cref="RecordEvents"/>).</summary>
    public IReadOnlyList<GameEvent> Events => _events;

    public IReadOnlyList<Combatant> Combatants => _all;
    public BattleMap Map => _map;
    public int Round => _round;
    public RulesConfig Config => _config;

    /// <summary>The hero whose turn it is and who waits for a command; null when the fight is over.</summary>
    public Combatant? CurrentActor { get { EnsureStarted(); return _current; } }

    /// <summary>Who plays in which order, as creature numbers (fixed when the fight starts).</summary>
    public IReadOnlyList<int> InitiativeOrder { get { EnsureStarted(); return _order.Select(c => c.Index).ToArray(); } }

    /// <summary>The creature whose turn it is, hero or monster (a monster's turn is only visible while a reaction prompt pauses it); null when over.</summary>
    public int? TurnOwner { get { EnsureStarted(); return _outcome is null && _idx < _order.Length ? _order[_idx].Index : null; } }

    public bool IsOver { get { EnsureStarted(); return _outcome is not null; } }
    public Outcome? FightOutcome { get { EnsureStarted(); return _outcome; } }

    public FightResult Result => IsOver ? new FightResult(_outcome!.Value, _round, _all) : throw new InvalidOperationException("The fight is not over.");

    private sealed class TurnState
    {
        public int Walked;            // speed spent
        public bool Moved;            // a plain walk was made (a dazed hero cannot also attack)
        public bool Attacked;
        public bool StandardUsed, MinorUsed;
        public bool Dashed;           // the standard action was spent on a second move
        public string? PendingShift;  // a walk that included the shift before this power: the power must be used next
        public int BotStage;
        public int DiagK;             // diagonal steps walked since the last one that paid the surcharge (every second diagonal pays)
    }

    /// <summary>Total kills of this enemy type (campaign history plus enemies already slain in this fight).</summary>
    public int EnemyKills(CreatureDefinition def)
    {
        var key = EnemyTypeKey.From(def);
        return Bestiary.KillsOf(_bestiaryKills, def) + _all.Count(c => !c.IsHero && !c.Alive && EnemyTypeKey.From(c.Def) == key);
    }

    /// <summary>True when enough kills of this enemy type have been recorded that its movement range is always visible.</summary>
    public bool IsEnemyKnown(CreatureDefinition def) => Bestiary.IsKnown(EnemyKills(def));

    /// <summary>True when an enemy's attack-type icons have been revealed by a Perception check in this fight.</summary>
    public bool IsEnemyAttacksRevealed(int unitId) => _revealedEnemyAttacks.Contains(unitId);

    /// <summary>Classifies a creature's attacks into the four token icon categories: Support (AllyEffects), Magic (Defense != ArmorClass), Melee (physical Melee), and Ranged (physical Ranged).</summary>
    public static EnemyAttackIcons AttackIconsOf(CreatureDefinition def) => new(
        Support: def.Attacks.Any(a => a.AllyEffects is { Count: > 0 }),
        Magic: def.Attacks.Any(a => a.AttackHit.Defense != Defense.ArmorClass),
        Melee: def.Attacks.Any(a => a.Kind == AttackKind.Melee && a.AttackHit.Defense == Defense.ArmorClass),
        Ranged: def.Attacks.Any(a => a.Kind == AttackKind.Ranged && a.AttackHit.Defense == Defense.ArmorClass));

    /// <summary>Rolls independent Perception checks (Mind + bestiary bonus vs DC) for all living allies against all unrevealed living enemies at hero turn start.</summary>
    internal void RollStartOfTurnPerception()
    {
        var allies = _all.Where(h => h.IsHero && h.Alive).ToArray();
        if (allies.Length == 0) return;
        foreach (var foe in _all)
        {
            if (foe.IsHero || !foe.Alive || IsEnemyKnown(foe.Def)) continue;
            int dc = 10 + foe.Def.Level / 2;
            int bestiary = Bestiary.CheckBonus(EnemyKills(foe.Def));
            if (!_revealedEnemies.Contains(foe.Index) && AnyAllyPasses(allies, foe.Index, "movement", bestiary, dc))
                _revealedEnemies.Add(foe.Index);
            if (!_revealedEnemyAttacks.Contains(foe.Index) && AnyAllyPasses(allies, foe.Index, "attacks", bestiary, dc))
                _revealedEnemyAttacks.Add(foe.Index);
        }
    }

    private bool AnyAllyPasses(Combatant[] allies, int foeIndex, string kind, int bestiaryBonus, int dc)
    {
        foreach (var ally in allies)
        {
            int bonus = (ally.Def.Defenses.Will - 10) + bestiaryBonus;
            int roll = _perceptionRng.Next(1, 21);
            bool passed = roll == 20 || (roll != 1 && roll + bonus >= dc);
            Emit(new PerceptionChecked(ally.Index, foeIndex, kind, passed, roll, bonus, dc));
            if (passed) return true;
        }
        return false;
    }

    /// <summary>Returns reachable movement squares for a living unit if revealed (heroes, Known types, or passed turn-start Perception).</summary>
    public EnemyMoveInspection? InspectEnemyMove(int unitId)
    {
        if (CurrentActor is null) return null;
        var target = _all.FirstOrDefault(u => u.Index == unitId && u.Alive);
        if (target is null) return null;

        bool visible = target.IsHero || IsEnemyKnown(target.Def) || _revealedEnemies.Contains(unitId);
        return new EnemyMoveInspection(unitId, visible, visible, 0, 0, 0, visible ? ReachableTiles(target) : []);
    }

    private List<Pos> ReachableTiles(Combatant target)
    {
        int budget = target.Speed;
        bool held = IsHeld(target);
        if (held && budget > 1) budget = 1;

        var tiles = new List<Pos>();
        var (cost, _) = _map.MoveField(target.Pos, budget, FoeBlocked(target), StopMask(target), flat: held, diag: Diag());
        for (int i = 0; i < cost.Length; i++)
            if (cost[i] != int.MaxValue)
                tiles.Add(_map.At(i));
        return tiles;
    }

    /// <summary>What is left of the current hero's turn (null when no hero is waiting).</summary>
    public TurnStatus? TurnInfo
    {
        get
        {
            var c = CurrentActor;
            if (c is null) return null;
            return new TurnStatus(c.Index, Math.Max(0, c.Speed - _turn.Walked), _turn.StandardUsed, _turn.MinorUsed, _turn.Moved, SurgeAllowed(c) == Refusal.None);
        }
    }

    private void Emit(GameEvent e)
    {
        if (_recording) _events.Add(e with { Seq = _eventBase + _events.Count });
    }

    // ---------------------------------------------------------------- the fight

    private void EnsureStarted()
    {
        if (_started) return;
        _started = true;
        StartFight();
        Push(new TurnLoopFrame());
        Pump();
    }

    private void StartFight()
    {
        if (Diagnostics.Class is not null && _all.Any(Diagnostics.Tracks)) Diagnostics.Add("fights", 1);
        foreach (var c in _all) c.Initiative = _rng.Next(1, 21) * 100 + _rng.Next(0, 100); // d20, random tiebreak
        _order = _all.OrderByDescending(c => c.Initiative).ToArray();
        if (_recording)
        {
            foreach (var c in _all) c.Sink = Emit;
            Emit(new FightStarted(_all.Select(c => new UnitStart(c.Index, c.IsHero, c.Def.Id, c.Def.Name, c.Pos, c.Hp, c.MaxHp)).ToArray(), _order.Select(c => c.Index).ToArray(), _map.Size));
        }
    }

    /// <summary>The end of a creature's turn: buffs run down, saving throws, then the check whether the fight is over.</summary>
    private void EndTurnProcessing(Combatant c)
    {
        c.LastTurnSeq = _clock.Seq;
        if (c.Alive) c.EndTurn();
        if (c.Alive) { c.SaveAgainstOngoing(_rng); c.SaveAgainstStatuses(_rng); }
        Emit(new TurnEnded(c.Index));
        if (Check() is { } outcome) Finish(outcome);
    }

    private void Finish(Outcome outcome)
    {
        _outcome = outcome;
        _current = null;
        Emit(new FightEnded(outcome, _round));
    }

    // ---------------------------------------------------------------- commands

    /// <summary>Applies one command of the current hero. A refused command changes nothing. The events of an accepted command are in the result (when recording).</summary>
    public CommandResult Apply(Command command)
    {
        EnsureStarted();
        if (_outcome is not null) return new CommandResult(Refusal.FightOver, []);
        if (_pending is { } prompt) return Answer(command, prompt);
        if (command is ReactCommand or DeclineCommand) return new CommandResult(Refusal.NoReactionPending, []);
        if (_current is not { } hero) return new CommandResult(Refusal.NotAHeroTurn, []);
        _pendingFrom = _events.Count;

        // A command is checked first (a refused one changes nothing); what it does then runs as frames, which may stop at a reaction prompt (see Answer).
        if (Failed) throw new InvalidOperationException("The fight failed earlier.");
        Frame? work = null;
        string? detail = null;
        var refusal = command switch
        {
            MoveCommand m => DoMove(hero, m, out detail, out work),
            UsePowerCommand u => DoPower(hero, u, out detail, out work),
            UseSurgeCommand s => DoSurge(hero, s, out detail),
            EndTurnCommand => Refusal.None,
            _ => Unknown(out detail)
        };
        if (refusal != Refusal.None) return new CommandResult(refusal, [], detail);
        Push(new AfterCommandFrame(hero, command is EndTurnCommand));
        if (work is not null) Push(work);
        Pump();
        return new CommandResult(Refusal.None, _recording ? _events.Skip(_pendingFrom).ToArray() : []);
    }

    private static Refusal Unknown(out string? detail)
    {
        detail = "unknown command";
        return Refusal.NotAllowed;
    }

    private Refusal DoMove(Combatant c, MoveCommand m, out string? detail, out Frame? work)
    {
        detail = null;
        work = null;
        if (m.Path.Count == 0) { detail = "empty path"; return Refusal.BadPath; }
        if (_turn.PendingShift is not null && m.ShiftForPower is not null) return Refusal.NotAllowed;
        if (m.Dash)
        {
            if (m.ShiftForPower is not null) { detail = "a dash has no shift before a power"; return Refusal.NotAllowed; }
            var why = DashCheck(c);
            if (why != Refusal.None) return why;
        }

        AttackDefinition? shiftPower = null;
        if (m.ShiftForPower is not null)
        {
            shiftPower = FindAttack(c, m.ShiftForPower);
            if (shiftPower is null) return Refusal.UnknownPower;
            if (shiftPower.ShiftBefore <= 0) { detail = "that power has no shift before the attack"; return Refusal.NotAllowed; }
            if (!c.CanUse(shiftPower)) return Refusal.PowerUsed;
            if (SlotUsed(shiftPower)) return Refusal.ActionSpent;
            if (c.HasStatus(Status.Dazed) && _turn.Moved) return Refusal.Dazed;
        }
        else
        {
            if (_turn.PendingShift is not null) { detail = "use " + _turn.PendingShift + " first"; return Refusal.NotAllowed; }
            if (c.HasStatus(Status.Dazed) && _turn.Attacked) return Refusal.Dazed; // dazed: move or attack, not both
        }

        int cost = 0, diagK = _turn.DiagK;
        var prev = c.Pos;
        var foeBlocked = GraphMoves ? FoeBlocked(c) : null;
        var stop = StopMask(c);
        foreach (var p in m.Path)
        {
            if (stop is not null && m.ShiftForPower is null && prev != c.Pos && stop[_map.Index(prev)]) { detail = "the move ends next to an enemy on " + prev; return Refusal.BadPath; } // engagement experiment
            if (!_map.InBounds(p.X, p.Y)) { detail = "square " + p + " is outside the field"; return Refusal.BadPath; }
            int step;
            if (GraphMoves)
            {
                if (_map.StepCost(prev, p, Diag(diagK)) is not { } sc) { detail = "no step from " + prev + " to " + p; return Refusal.BadPath; }
                if (foeBlocked![_map.Index(p)]) { detail = "an enemy stands on " + p; return Refusal.BadPath; } // enemies cannot be passed
                step = IsHeld(c) ? 1 : sc;      // engaged: one step of any terrain (rubble too)
            }
            else
            {
                if (prev.DistanceTo(p) != 1) { detail = "no step from " + prev + " to " + p; return Refusal.BadPath; }
                step = 1;
            }
            cost += step;
            if (GraphMoves && !IsHeld(c)) diagK = BattleMap.DiagonalCountAfter(prev, p, Diag(), diagK);
            prev = p;
        }
        if (_all.Any(o => o != c && o.Alive && o.Pos == prev)) { detail = "the last square " + prev + " is taken"; return Refusal.BadPath; } // the last square must be free

        int shift = shiftPower?.ShiftBefore ?? 0;
        int speedLeft = Math.Max(0, c.Speed - _turn.Walked);
        int dashExtra = m.Dash ? c.Speed : 0;
        if (IsHeld(c)) { speedLeft = Math.Min(speedLeft, Math.Max(0, 1 - _turn.Walked)); dashExtra = 0; } // engagement experiment: held, only a shift
        if (cost > speedLeft + shift + dashExtra) return Refusal.TooFar;

        if (m.Dash) { _turn.StandardUsed = true; _turn.Dashed = true; _turn.Walked -= c.Speed; }   // the second move: a whole speed more, paid with the standard action

        _turn.DiagK = diagK;
        _turn.Walked += Math.Max(0, cost - shift);          // the shift of the power comes first and costs no speed
        if (shiftPower is null) _turn.Moved = true; else _turn.PendingShift = shiftPower.Id;
        work = new MoveFrame(c, prev, m.Path, cost, shiftPower is not null ? "shift" : m.Dash ? "dash" : "walk");
        return Refusal.None;
    }

    /// <summary>Whether the current hero may spend the standard action on a second move now (None), or why not.</summary>
    private Refusal DashCheck(Combatant c)
    {
        if (_turn.StandardUsed) return Refusal.ActionSpent;
        if (_turn.PendingShift is not null) return Refusal.NotAllowed;
        if (IsHeld(c)) return Refusal.NotAllowed;                                                  // engaged: only the 1-square shift out (rules.md 2.0)
        if (c.HasStatus(Status.Dazed) && (_turn.Moved || _turn.Attacked)) return Refusal.Dazed;   // dazed: a move or a standard action, not both
        return Refusal.None;
    }

    private static AttackDefinition? FindAttack(Combatant c, string id) =>
        c.Def.Attacks.FirstOrDefault(a => a.Id == id) ?? c.Def.Attacks.FirstOrDefault(a => a.PowerId == id);

    private bool SlotUsed(AttackDefinition a) => a.MinorAction ? _turn.MinorUsed : _turn.StandardUsed;

    private Refusal DoPower(Combatant c, UsePowerCommand u, out string? detail, out Frame? work)
    {
        detail = null;
        work = null;
        var attack = FindAttack(c, u.AttackId);
        if (attack is null) return Refusal.UnknownPower;
        var check = CheckPower(c, attack, u.Mastery);
        if (check != Refusal.None)
        {
            if (_turn.PendingShift is not null && _turn.PendingShift != attack.Id) detail = "use " + _turn.PendingShift + " first";
            return check;
        }

        var foes = _all.Where(f => f.Alive && f.IsHero != c.IsHero).ToArray();
        var shape = u.Mastery ? Enlarged(attack) : attack;
        var refusal = AffectedFoes(c, shape, foes, u, out int mask);
        if (refusal != Refusal.None) return refusal;

        if (attack.MinorAction) _turn.MinorUsed = true; else _turn.StandardUsed = true;
        _turn.Attacked = true;
        _turn.PendingShift = null;
        work = new PowerFrame(c, attack, foes, mask, u.Mastery, u.Origin);
        return Refusal.None;
    }

    /// <summary>Who an attack hits from where the hero stands: a single target, everyone in a burst, the blast square or the area around the origin.
    /// The mask has a bit for each foe in <paramref name="foes"/>, in order, which is also the order the attacks are rolled in.</summary>
    private Refusal AffectedFoes(Combatant self, AttackDefinition atk, Combatant[] foes, UsePowerCommand u, out int mask)
    {
        mask = 0;
        var from = self.Pos;
        switch (atk.Kind)
        {
            case AttackKind.Melee:
            case AttackKind.Ranged:
            {
                if (u.Target is not { } t) return Refusal.BadTarget;
                int f = Array.FindIndex(foes, x => x.Index == t);
                if (f < 0) return Refusal.BadTarget;
                int range = atk.Kind == AttackKind.Melee ? self.Def.Reach : atk.Range!.Value;
                if (from.DistanceTo(foes[f].Pos) > range) return Refusal.TooFar;
                if (!_map.HasLos(from, foes[f].Pos, Screen(self))) return Refusal.NoLineOfSight;
                mask = 1 << f;
                return Refusal.None;
            }
            case AttackKind.Area:
            {
                if (u.Origin is not { } center) return Refusal.BadTarget;
                int within = atk.Range!.Value, radius = atk.AreaRadius!.Value;
                if (!_map.InBounds(center.X, center.Y) || !_map.Walkable(center)) return Refusal.BadTarget;
                if (Math.Abs(center.X - from.X) > within || Math.Abs(center.Y - from.Y) > within) return Refusal.TooFar;
                if (!_map.HasLos(from, center, Screen(self))) return Refusal.NoLineOfSight;
                for (int f = 0; f < foes.Length; f++)
                    if (center.DistanceTo(foes[f].Pos) <= radius && _map.HasLos(center, foes[f].Pos)) mask |= 1 << f;
                return mask == 0 ? Refusal.NoTargets : Refusal.None;
            }
            default:
                if (atk.CloseAttackKind == CloseShape.Burst)
                {
                    int range = atk.Range!.Value;
                    for (int f = 0; f < foes.Length; f++)
                        if (from.DistanceTo(foes[f].Pos) <= range && _map.HasLos(from, foes[f].Pos)) mask |= 1 << f;
                    return mask == 0 ? Refusal.NoTargets : Refusal.None;
                }
                else
                {
                    if (u.Origin is not { } corner) return Refusal.BadTarget;
                    int n = atk.Range!.Value;
                    // an n x n square that touches (is adjacent to) the attacker's square
                    int ddx = Math.Max(Math.Max(corner.X - from.X, 0), from.X - (corner.X + n - 1));
                    int ddy = Math.Max(Math.Max(corner.Y - from.Y, 0), from.Y - (corner.Y + n - 1));
                    if (Math.Max(ddx, ddy) != 1) return Refusal.BadTarget;
                    for (int f = 0; f < foes.Length; f++)
                    {
                        var p = foes[f].Pos;
                        if (p.X >= corner.X && p.X < corner.X + n && p.Y >= corner.Y && p.Y < corner.Y + n && _map.HasLos(from, p)) mask |= 1 << f;
                    }
                    return mask == 0 ? Refusal.NoTargets : Refusal.None;
                }
        }
    }

    // ---------------------------------------------------------------- surges in a fight (dungeon-runs.md 12)

    private Refusal SurgeAllowed(Combatant c)
    {
        if (_config.WindMode == "off" || Surges is null || Surges.Left <= 0) return Refusal.NoSurge;
        bool minor = _config.WindMode == "minor";
        if (minor ? _turn.MinorUsed : _turn.StandardUsed) return Refusal.ActionSpent;
        if (_windUsed.Contains(c) && !_config.WindRevive) return Refusal.NoSurge;
        return Refusal.None;
    }

    private Refusal DoSurge(Combatant c, UseSurgeCommand s, out string? detail)
    {
        detail = null;
        if (_turn.PendingShift is not null) { detail = "use " + _turn.PendingShift + " first"; return Refusal.NotAllowed; }
        var allowed = SurgeAllowed(c);
        if (allowed != Refusal.None) return allowed;

        Combatant target;
        if (s.Revive is { } r)
        {
            if (!_config.WindRevive) return Refusal.NotAllowed;
            var down = _all.FirstOrDefault(a => a.Index == r);
            if (down is null || !down.IsHero || down.Alive || down.Pos.DistanceTo(c.Pos) > _config.WindReviveRange) return Refusal.BadTarget;
            target = down;
        }
        else
        {
            if (_windUsed.Contains(c)) return Refusal.NoSurge;       // once per hero per fight
            if (c.Hp >= c.MaxHp) return Refusal.NotAllowed;          // nothing to heal
            target = c;
        }

        int amount = Math.Max(1, (int)Math.Ceiling(_config.WindFraction * target.MaxHp));
        if (target == c) _windUsed.Add(c);
        Surges!.Left--; Surges.Used++;
        target.Heal(amount, null);
        string action = _config.WindMode == "minor" ? "minor" : "standard";
        if (_config.WindMode == "minor") _turn.MinorUsed = true; else _turn.StandardUsed = true;
        Emit(new SurgeUsed(c.Index, target.Index, amount, Surges.Left, action));
        Emit(new Healed(target.Index, Math.Min(amount, target.MaxHp), "surge", target.Hp));
        return Refusal.None;
    }

    // ---------------------------------------------------------------- the hero bot, through commands

    private readonly Queue<Command> _botQueue = new();

    /// <summary>The next command the bot would give the current hero (null when no hero waits). Apply it before asking again: the bot plans its next step from the state that results.
    /// The decisions are the greedy bot's of the earlier single loop, command by command: a surge when low, the minor action, then walk and attack, then end the turn.</summary>
    public Command? BotCommand()
    {
        var c = CurrentActor;
        if (_pending is { } p) return new ReactCommand(p.Reactor, p.ReactionId);   // the bot takes every reaction it is offered (what automatic mode does)
        if (c is null) return null;
        if (_botQueue.Count == 0) FillBotQueue(c);
        return _botQueue.Dequeue();
    }

    private void FillBotQueue(Combatant c)
    {
        switch (_turn.BotStage)
        {
            case 0:
                _turn.BotStage = 1;
                if (BotSurge(c) is { } surge)
                {
                    _botQueue.Enqueue(surge);
                    if (_config.WindMode == "standard") { _turn.BotStage = 3; }   // the surge is the turn
                    return;
                }
                goto case 1;
            case 1:
                _turn.BotStage = 2;
                if (c.Def.Attacks.Any(a => a.MinorAction && c.CanUse(a)) && !c.HasStatus(Status.Dominated) && !_turn.MinorUsed)
                {
                    EnqueuePlan(PlanTurn(c, extraAction: true, minorOnly: true));
                    if (_botQueue.Count > 0) return;
                }
                goto case 2;
            case 2:
                _turn.BotStage = 3;
                EnqueuePlan(PlanTurn(c, extraAction: false, minorOnly: false));
                if (_botQueue.Count > 0) return;
                goto default;
            default:
                _botQueue.Enqueue(new EndTurnCommand());
                return;
        }
    }

    /// <summary>The bot's wish to spend a surge (the earlier TryWind): a hero at or below the threshold heals itself once; with the revive switch it brings an adjacent downed ally back.</summary>
    private UseSurgeCommand? BotSurge(Combatant c)
    {
        if (_config.WindMode == "off" || Surges is null || Surges.Left <= 0 || !c.IsHero || !c.Alive) return null;
        if (!_windUsed.Contains(c) && c.Hp <= _config.WindThreshold * c.MaxHp && c.Hp < c.MaxHp) return new UseSurgeCommand();
        if (_config.WindRevive)
        {
            var down = _all.FirstOrDefault(a => a.IsHero && !a.Alive && a.Pos.DistanceTo(c.Pos) <= _config.WindReviveRange);
            if (down is not null) return new UseSurgeCommand(down.Index);
        }
        return null;
    }

    private void EnqueuePlan(TurnPlan? plan)
    {
        if (plan is null) return;
        var self = plan.Self;
        var atk = plan.Attack >= 0 ? plan.Attacks[plan.Attack] : null;
        if (plan.Dest != self.Pos)
        {
            var path = PathForEvent(self.Pos, plan.Dest, self);
            string? shiftFor = atk is { ShiftBefore: > 0 } && plan.DestCost > plan.Speed ? atk.Id : null;
            _botQueue.Enqueue(new MoveCommand(path, shiftFor));
        }
        if (atk is not null)
        {
            int? target = null;
            if (atk.Kind is AttackKind.Melee or AttackKind.Ranged) target = plan.Foes[System.Numerics.BitOperations.TrailingZeroCount(plan.Mask)].Index;
            _botQueue.Enqueue(new UsePowerCommand(atk.Id, target, plan.Origin, plan.Mastery));
        }
    }

    /// <summary>Plays the whole fight with the hero bot through <see cref="Apply"/> (monsters are played by the same bot inside it).</summary>
    public FightResult Run()
    {
        while (!IsOver)
        {
            var result = Apply(BotCommand()!);
            if (!result.Ok) throw new InvalidOperationException($"The hero bot's command was refused: {result.Refusal} {result.Detail}");
        }
        return Result;
    }

    // ---------------------------------------------------------------- explain data

    /// <summary>The attack roll with every part of the bonus and the defense, so the log can say why 14 did not hit 22.</summary>
    private void EmitRoll(in AttackContext c, int d20, bool hit, bool deflected)
    {
        var (self, target, atk) = (c.Attacker, c.Target, c.Attack);
        var bonus = new List<Part> { new("attack", atk.AttackHit.AttackModifier) };
        foreach (var m in self.Modifiers) if (m.Attack?.Invoke(c) is int v and not 0) bonus.Add(new Part(m.Source, v));
        if (self.BuffValue(AllyEffectKind.AttackBonus) is int buff and not 0) bonus.Add(new Part("buff", buff));
        if (Passives.Attack(c) is int pa and not 0) bonus.Add(new Part("passive", pa));
        if (self.HasStatus(Status.Blinded)) bonus.Add(new Part(nameof(Status.Blinded), -Statuses.BlindedPenalty));
        if (self.MarkPenaltyAgainst(target) is int mark and not 0) bonus.Add(new Part(nameof(Status.Marked), -mark));
        if (self.EngagedPenalty(atk) is int engaged and not 0) bonus.Add(new Part("engaged", -engaged));
        if (self.FlankBonus(target, atk) is int flank and not 0) bonus.Add(new Part("flanking", flank));
        int total = Combatant.AttackRoll(c);
        if (bonus.Sum(p => p.Value) != total) bonus.Add(new Part("cap", total - bonus.Sum(p => p.Value)));   // the cap on bonuses from others

        var defKind = atk.AttackHit.Defense;
        var defense = new List<Part> { new(defKind.ToString(), target.Def.Defenses.Get(defKind)) };
        foreach (var m in target.Modifiers) if (m.Defense?.Invoke(c) is int v and not 0) defense.Add(new Part(m.Source, v));
        if (Passives.Defense(c) is int pd and not 0) defense.Add(new Part("passive", pd));
        if (target.BuffValue(AllyEffectKind.AllDefensesBonus) is int bd and not 0) defense.Add(new Part("buff", bd));
        if (defKind == Defense.ArmorClass && target.BuffValue(AllyEffectKind.ArmorClassBonus) is int ba and not 0) defense.Add(new Part("buff", ba));
        int defTotal = Combatant.DefenseValue(c);
        if (defense.Sum(p => p.Value) != defTotal) defense.Add(new Part("other", defTotal - defense.Sum(p => p.Value)));

        Emit(new AttackRolled(self.Index, target.Index, atk.Id, d20, total, bonus, defKind.ToString(), defTotal, defense, hit, d20 == 20, deflected ? "deflected" : null));
    }
}
