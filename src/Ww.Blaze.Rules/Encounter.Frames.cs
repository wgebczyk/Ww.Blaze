using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>
/// The step machine (review E1). Everything that can stop to ask a player (a reaction prompt) runs as a stack of frames: plain objects that hold
/// where they are (<see cref="Frame.State"/>) and the values they still need. A frame runs until it is done, pushes a child frame, or asks; a pause
/// is the stack itself plus <see cref="_pending"/>, so no thread waits and nothing lives on a call stack between two commands.
/// Each frame does exactly what the nested call it replaced did, in the same order, so a fight plays the same rolls and events as before
/// (golden/fights.txt, golden/reactions.txt).
/// </summary>
public sealed partial class Encounter
{
    private abstract class Frame
    {
        /// <summary>Where the frame goes on when it runs again.</summary>
        public int State;

        /// <summary>Runs until the frame is done (true), or until it pushed a child frame, replaced itself or asked a player (false); it then runs again from <see cref="State"/>.</summary>
        public abstract bool Step(Encounter e);

        // ---- saving (Encounter.Save.cs): a frame writes its constructor's values and its fields in a fixed order and is read back the same way

        protected abstract string Kind { get; }
        protected abstract void Write(Writer w);
        public Packed Pack() { var w = new Writer(); Write(w); return w.Done(Kind, State); }

        /// <summary>After a load: the frame above this one on the stack, which is the child whose result a waiting frame reads.</summary>
        public virtual void Link(Frame? above) { }

        public static Frame Unpack(Packed p, Encounter e)
        {
            var r = new Reader(p, e);
            Frame f = p.Kind switch
            {
                "offer" => OfferFrame.Read(r),
                "damage" => DamageFrame.Read(r),
                "turns" => TurnLoopFrame.Read(r),
                "start" => StartOfTurnFrame.Read(r),
                "monster" => MonsterTurnFrame.Read(r),
                "after" => AfterCommandFrame.Read(r),
                "action" => ActionFrame.Read(r),
                "move" => MoveFrame.Read(r),
                "power" => PowerFrame.Read(r),
                "allies" => AllyEffectsFrame.Read(r),
                "resolve" => ResolveFrame.Read(r),
                _ => throw new ArgumentException("Unknown frame " + p.Kind)
            };
            f.State = p.State;
            return f;
        }
    }

    private readonly List<Frame> _frames = new();
    private int _ret;        // what an offer left: the index of the reaction taken, -1 when none was
    private bool _answer;    // the player's answer to _pending

    private void Push(Frame f) => _frames.Add(f);

    /// <summary>A tail call: the running frame (the top) is finished and <paramref name="next"/> takes its place.</summary>
    private void Replace(Frame next) => _frames[^1] = next;

    /// <summary>Runs the frames until the stack is empty (a hero waits for a command, or the fight is over) or a player is asked.</summary>
    private void Pump()
    {
        if (Failed) throw new InvalidOperationException("The fight failed earlier.");
        try
        {
            while (_frames.Count > 0 && _pending is null)
            {
                var f = _frames[^1];
                if (f.Step(this)) _frames.RemoveAt(_frames.Count - 1);
            }
        }
        catch
        {
            Failed = true;   // half applied: the fight must be thrown away
            throw;
        }
    }

    // ---------------------------------------------------------------- offers and damage, the two ways a frame can wait

    private bool Asks(Combatant reactor) => _reactionMode == HeroReactionMode.Ask && reactor.IsHero;

    /// <summary>Offers one reaction. False: the answer is known now (the engine decides) and <see cref="_ret"/> holds it (0 taken). True: a player is asked,
    /// and the calling frame reads <see cref="_ret"/> when it runs again (0 taken, -1 declined). A reaction taken is spent.</summary>
    private bool Offer(Reaction r)
    {
        if (!Asks(r.Reactor)) { r.Reactor.Commit(r); _ret = 0; return false; }
        Push(new OfferFrame([r]));
        return true;
    }

    /// <summary>Offers the reactions in order until one is taken; <see cref="_ret"/> is its index, or -1. Returns true when it waits, as <see cref="Offer(Reaction)"/>.</summary>
    private bool Offer(List<Reaction> list)
    {
        if (!Asks(list[0].Reactor)) { list[0].Reactor.Commit(list[0]); _ret = 0; return false; }
        Push(new OfferFrame(list));
        return true;
    }

    /// <summary>Deals damage (<see cref="Combatant.BeginDamage"/>). True when a reaction to it is put to a player: the damage ends when the answer comes and the calling frame runs again.</summary>
    private bool Damage(Combatant target, int amount, Combatant? source)
    {
        if (target.BeginDamage(amount, source) is not { } r) return false;
        if (!Asks(r.Reactor))
        {
            r.Reactor.Commit(r);
            target.EndDamage(r, taken: true, source);
            return false;
        }
        Push(new DamageFrame(target, r, source));
        return true;
    }

    /// <summary>Puts reactions to a player, one by one, until one is taken.</summary>
    private sealed class OfferFrame(List<Reaction> list) : Frame
    {
        private int _i;

        protected override string Kind => "offer";
        protected override void Write(Writer w) { w.Reactions(list); w.Int(_i); }
        public static OfferFrame Read(Reader r) => new(r.Reactions()) { _i = r.Int() };

        public override bool Step(Encounter e)
        {
            while (true)
            {
                switch (State)
                {
                    case 0:
                    {
                        if (_i >= list.Count) { e._ret = -1; return true; }
                        var r = list[_i];
                        if (!e.Asks(r.Reactor)) { r.Reactor.Commit(r); e._ret = _i; return true; }
                        var t = e._trigger;
                        var prompt = new ReactionPrompt(++e._promptSeq, r.Reactor.Index, r.Id, t?.Trigger ?? "damage", t?.Attacker, t?.Target, t?.AttackId, t?.D20);
                        e.Emit(new ReactionOffered(prompt));
                        e._pending = prompt;
                        State = 1;
                        return false;
                    }
                    default:
                    {
                        var r = list[_i];
                        bool taken = e._answer;
                        e.Emit(new ReactionAnswered(r.Reactor.Index, r.Id, taken));
                        if (taken) { r.Reactor.Commit(r); e._ret = _i; return true; }
                        _i++;
                        State = 0;
                        continue;
                    }
                }
            }
        }
    }

    /// <summary>The end of damage that set off a reaction a player decides.</summary>
    private sealed class DamageFrame(Combatant target, Reaction reaction, Combatant? source) : Frame
    {
        protected override string Kind => "damage";
        protected override void Write(Writer w) { w.Unit(target); w.Reactions([reaction]); w.Unit(source); }
        public static DamageFrame Read(Reader r) { var t = r.Unit(); var rs = r.Reactions(); return new(t, rs[0], r.UnitOrNull()); }

        public override bool Step(Encounter e)
        {
            if (State == 0)
            {
                State = 1;
                if (e.Offer(reaction)) return false;
            }
            target.EndDamage(reaction, e._ret >= 0, source);
            return true;
        }
    }

    // ---------------------------------------------------------------- the turn loop

    /// <summary>Plays on until a hero has to decide or the fight ends. A monster's whole turn happens here.</summary>
    private sealed class TurnLoopFrame : Frame
    {
        private Combatant _c = null!;

        protected override string Kind => "turns";
        protected override void Write(Writer w) => w.Unit(_c);
        public static TurnLoopFrame Read(Reader r) => new() { _c = r.UnitOrNull()! };

        public override bool Step(Encounter e)
        {
            while (true)
            {
                switch (State)
                {
                    case 0:
                    {
                        e._current = null;
                        if (e._outcome is not null) return true;
                        if (e._idx >= e._order.Length) e._idx = 0;
                        if (e._idx == 0)
                        {
                            if (e._round >= Rules.MaxRounds) { e.Finish(Outcome.Draw); return true; }
                            e._round++;
                            e._clock.Round = e._round;
                            e.Emit(new RoundStarted(e._round));
                        }
                        var c = e._order[e._idx];
                        if (!c.Alive) { e._idx++; continue; }
                        _c = c;
                        e.Emit(new TurnStarted(c.Index, e._round));
                        c.DisarmCounter(); // Iron Counter lasts until the start of its owner's next turn
                        e._clock.Seq++;
                        e.RefreshModifiers?.Invoke(e._all);
                        State = 1;
                        e.Push(new StartOfTurnFrame(c));
                        return false;
                    }
                    case 1:
                    {
                        var c = _c;
                        if (c.Alive && c.Def.SaveAtStart) c.SaveAgainstStatusesAtStart(e._rng);
                        State = 2;
                        if (c.IsHero)
                        {
                            if (c.Alive && !c.LosesTurn)
                            {
                                e._current = c;
                                e._turn = new TurnState();
                                e.RollStartOfTurnPerception();
                                return true;
                            }
                            e.Emit(new TurnSkipped(c.Index, c.Alive ? (c.HasStatus(Status.Stunned) ? "stunned" : "dominated") : "down"));
                            continue;
                        }
                        bool stunnedBoss = c.Def.Actions > 1 && c.HasStatus(Status.Stunned) && !c.HasStatus(Status.Dominated); // a Stun costs it one action, not the turn
                        if (c.Alive && (!c.LosesTurn || stunnedBoss)) { e.Push(new MonsterTurnFrame(c)); return false; }
                        if (c.Alive) e.Emit(new TurnSkipped(c.Index, c.HasStatus(Status.Stunned) ? "stunned" : "dominated"));
                        continue;
                    }
                    default:
                        e.EndTurnProcessing(_c);
                        e._idx++;
                        State = 0;
                        continue;
                }
            }
        }
    }

    /// <summary>Start of turn: regeneration, damage from start-of-turn effects, then ongoing damage.</summary>
    private sealed class StartOfTurnFrame(Combatant c) : Frame
    {
        private int _i, _tick;
        private (string Kind, int Value, Combatant Source)[] _ongoing = [];

        protected override string Kind => "start";
        protected override void Write(Writer w)
        {
            w.Unit(c); w.Int(_i); w.Int(_tick); w.Int(_ongoing.Length);
            foreach (var o in _ongoing) { w.Str(o.Kind); w.Int(o.Value); w.Unit(o.Source); }
        }
        public static StartOfTurnFrame Read(Reader r)
        {
            var f = new StartOfTurnFrame(r.Unit()) { _i = r.Int(), _tick = r.Int() };
            f._ongoing = new (string, int, Combatant)[r.Int()];
            for (int i = 0; i < f._ongoing.Length; i++) f._ongoing[i] = (r.Str()!, r.Int(), r.Unit());
            return f;
        }

        public override bool Step(Encounter e)
        {
            while (true)
            {
                switch (State)
                {
                    case 0:
                        c.StartOfTurnHeals();
                        State = 1;
                        continue;
                    case 1:   // the next start-of-turn damage
                    {
                        var mods = c.Modifiers;
                        if (_i >= mods.Count || !c.Alive) { State = 3; continue; }
                        if (mods[_i].StartDamage <= 0) { _i++; continue; }
                        State = 2;
                        if (e.Damage(c, mods[_i].StartDamage, null)) return false;
                        continue;
                    }
                    case 2:
                    {
                        var m = c.Modifiers[_i];
                        e.Emit(new DamageDealt(null, c.Index, m.Source, [new Part(m.Source, m.StartDamage)], 0, m.StartDamage, c.Hp));
                        _i++;
                        State = 1;
                        continue;
                    }
                    case 3:
                        if (!c.Alive) return true;
                        _ongoing = c.OngoingSnapshot();
                        _i = 0;
                        State = 4;
                        continue;
                    case 4:   // the next ongoing effect
                    {
                        if (_i >= _ongoing.Length || !c.Alive) return true;
                        _tick = Math.Max(0, _ongoing[_i].Value - c.ResistOngoing);
                        State = 5;
                        if (e.Damage(c, _tick, _ongoing[_i].Source)) return false;
                        continue;
                    }
                    default:
                    {
                        var (kind, value, source) = _ongoing[_i];
                        e.Emit(new DamageDealt(source.Index, c.Index, "ongoing:" + kind, [new Part("ongoing", value)], value - _tick, _tick, c.Hp));
                        _i++;
                        State = 4;
                        continue;
                    }
                }
            }
        }
    }

    /// <summary>A monster's turn: the minor action first (without moving), the action, then a boss's extra actions.</summary>
    private sealed class MonsterTurnFrame(Combatant c) : Frame
    {
        private int _extra = 1;

        protected override string Kind => "monster";
        protected override void Write(Writer w) { w.Unit(c); w.Int(_extra); }
        public static MonsterTurnFrame Read(Reader r) => new(r.Unit()) { _extra = r.Int() };

        public override bool Step(Encounter e)
        {
            switch (State)
            {
                case 0:
                    State = 1;
                    if (c.Def.Attacks.Any(a => a.MinorAction && c.CanUse(a)) && !c.HasStatus(Status.Dominated)) { e.Push(new ActionFrame(c, extraAction: true, minorOnly: true)); return false; }
                    goto case 1;
                case 1:
                    State = 2;
                    e.Push(new ActionFrame(c, extraAction: false, minorOnly: false));
                    return false;
                default:
                    if (_extra < c.Def.Actions && c.Alive && !c.LosesTurn && e.Check() is null)
                    {
                        _extra++;
                        e.Push(new ActionFrame(c, extraAction: true, minorOnly: false));
                        return false;
                    }
                    return true;
            }
        }
    }

    /// <summary>After a hero's accepted command: the turn ends on End Turn, when the hero fell or when the fight is decided; the monsters then play on.</summary>
    private sealed class AfterCommandFrame(Combatant hero, bool endTurn) : Frame
    {
        protected override string Kind => "after";
        protected override void Write(Writer w) { w.Unit(hero); w.Bool(endTurn); }
        public static AfterCommandFrame Read(Reader r) => new(r.Unit(), r.Bool());

        public override bool Step(Encounter e)
        {
            if (!endTurn && hero.Alive && e.Check() is null) return true;
            e._current = null;
            e.EndTurnProcessing(hero);
            e._idx++;
            e.Replace(new TurnLoopFrame());
            return false;
        }
    }

    // ---------------------------------------------------------------- one action: move, attack

    /// <summary>A monster's action: the bot decides, then walks (enemies may react), then attacks (it picks again if a reaction moved someone).</summary>
    private sealed class ActionFrame(Combatant self, bool extraAction, bool minorOnly) : Frame
    {
        private TurnPlan _plan = null!;
        private MoveFrame? _move;
        private int _attack, _mask;
        private bool _mastery;
        private Pos? _origin;

        protected override string Kind => "action";
        protected override void Write(Writer w)
        {
            w.Unit(self); w.Bool(extraAction); w.Bool(minorOnly);
            w.Bool(_plan is not null);
            if (_plan is { } p)
            {
                w.Int(p.Attacks.Length);
                foreach (var a in p.Attacks) w.Attack(self, a);
                w.Units(p.Foes);
                for (int a = 0; a < p.Attacks.Length; a++) for (int f = 0; f < p.Foes.Length; f++) w.Dbl(p.Value[a, f]);
                w.Bool(p.Dazed); w.Int(p.Speed); w.Pos(p.Dest); w.Int(p.DestCost); w.Int(p.Attack); w.Int(p.Mask); w.Pos(p.Origin); w.Bool(p.Mastery);
            }
            w.Int(_attack); w.Int(_mask); w.Bool(_mastery); w.Pos(_origin);
        }
        public static ActionFrame Read(Reader r)
        {
            var self = r.Unit();
            var f = new ActionFrame(self, r.Bool(), r.Bool());
            if (r.Bool())
            {
                var attacks = new AttackDefinition[r.Int()];
                for (int a = 0; a < attacks.Length; a++) attacks[a] = r.Attack(self);
                var foes = r.Units();
                var value = new double[attacks.Length, foes.Length];
                for (int a = 0; a < attacks.Length; a++) for (int x = 0; x < foes.Length; x++) value[a, x] = r.Dbl();
                f._plan = new TurnPlan { Self = self, Attacks = attacks, Foes = foes, Value = value, Dazed = r.Bool(), Speed = r.Int(), Dest = r.Pos(), DestCost = r.Int(), Attack = r.Int(), Mask = r.Int(), Origin = r.PosOrNull(), Mastery = r.Bool() };
            }
            (f._attack, f._mask, f._mastery, f._origin) = (r.Int(), r.Int(), r.Bool(), r.PosOrNull());
            return f;
        }
        public override void Link(Frame? above) => _move = above as MoveFrame;

        public override bool Step(Encounter e)
        {
            switch (State)
            {
                case 0:
                    if (e.PlanTurn(self, extraAction, minorOnly) is not { } plan) return true;
                    _plan = plan;
                    (_attack, _mask, _mastery, _origin) = (plan.Attack, plan.Mask, plan.Mastery, plan.Origin);
                    if (plan.Dest == self.Pos) goto default;
                    _move = new MoveFrame(self, plan.Dest, null, plan.DestCost, "walk");
                    State = 1;
                    e.Push(_move);
                    return false;
                case 1:
                    if (_move!.Shifted && _attack >= 0)
                    {
                        (_attack, _mask, _mastery, _origin) = (-1, 0, false, null);
                        double best = 0;
                        for (int a = 0; a < _plan.Attacks.Length && !_plan.Dazed; a++)
                        {
                            var (s, m, o) = BestTargets(e._map, _plan.Attacks[a], self.Def.Reach, _plan.Dest, _plan.Foes, _plan.Value, a, e.Screen(self));
                            if (m != 0 && (_attack < 0 || s > best)) { best = s; _attack = a; _mask = m; _origin = o; }
                        }
                    }
                    goto default;
                default:
                    if (_attack < 0) return true;
                    e.Replace(new PowerFrame(self, _plan.Attacks[_attack], _plan.Foes, _mask, _mastery, _origin));
                    return false;
            }
        }
    }

    /// <summary>Puts a creature on a square, then lets enemies react to it: Evasive Roll (Scout, level 29): when an enemy ends its move next to the Scout, the Scout shifts 2
    /// (once per round). <see cref="Shifted"/>: a creature shifted (the mover may then have lost its target).</summary>
    private sealed class MoveFrame(Combatant self, Pos dest, IReadOnlyList<Pos>? path, int cost, string kind) : Frame
    {
        public bool Shifted { get; private set; }
        private int _i;
        private Pos _square;

        protected override string Kind => "move";
        protected override void Write(Writer w)
        {
            w.Unit(self); w.Pos(dest); w.Bool(path is not null); w.Path(path ?? []); w.Int(cost); w.Str(kind);
            w.Bool(Shifted); w.Int(_i); w.Pos(_square);
        }
        public static MoveFrame Read(Reader r)
        {
            var self = r.Unit();
            var dest = r.Pos();
            bool hasPath = r.Bool();
            var path = r.Path();
            return new MoveFrame(self, dest, hasPath ? path : null, r.Int(), r.Str()!) { Shifted = r.Bool(), _i = r.Int(), _square = r.Pos() };
        }

        public override bool Step(Encounter e)
        {
            while (true)
            {
                switch (State)
                {
                    case 0:
                    {
                        var from = self.Pos;
                        self.Pos = dest;
                        e.Note("move", self.Index, null);
                        if (e._recording) e.Emit(new UnitMoved(self.Index, path ?? e.PathForEvent(from, dest, self), cost, kind));
                        State = 1;
                        continue;
                    }
                    case 1:   // the next creature that may react
                        for (; _i < e._all.Count; _i++)
                        {
                            var f = e._all[_i];
                            if (!(f.Alive && f.IsHero != self.IsHero && f.Has(PassiveIds.EvasiveRoll) && !f.LosesTurn && dest.DistanceTo(f.Pos) <= 1)) continue;
                            _square = e.SafestSquare(f, 2);
                            if (_square == f.Pos || !f.CanReact(PassiveIds.EvasiveRoll)) continue;
                            State = 2;
                            if (e.Offer(new Reaction(f, PassiveIds.EvasiveRoll, ReactionUse.Round))) return false;
                            break;
                        }
                        if (State == 1) return true;
                        continue;
                    default:
                    {
                        if (e._ret >= 0)
                        {
                            var f = e._all[_i];
                            var was = f.Pos;
                            f.Pos = _square; Shifted = true;
                            if (e._recording) { e.Emit(new Triggered(f.Index, PassiveIds.EvasiveRoll, "shifts away from " + self.Index)); e.Emit(new UnitMoved(f.Index, e.PathForEvent(was, _square, f), 2, "shift")); }
                        }
                        _i++;
                        State = 1;
                        continue;
                    }
                }
            }
        }
    }

    /// <summary>Spends the attack and resolves it against the foes of the mask, then the ally effects, the counter and the shift after.</summary>
    private sealed class PowerFrame(Combatant self, AttackDefinition attack, Combatant[] foes, int mask, bool mastery, Pos? origin) : Frame
    {
        private int _f;
        private ResolveFrame? _resolve;
        private Combatant? _firstHit;

        protected override string Kind => "power";
        protected override void Write(Writer w)
        {
            w.Unit(self); w.Attack(self, attack); w.Units(foes); w.Int(mask); w.Bool(mastery); w.Pos(origin);
            w.Int(_f); w.Unit(_firstHit);
        }
        public static PowerFrame Read(Reader r)
        {
            var self = r.Unit();
            return new PowerFrame(self, r.Attack(self), r.Units(), r.Int(), r.Bool(), r.PosOrNull()) { _f = r.Int(), _firstHit = r.UnitOrNull() };
        }
        public override void Link(Frame? above) => _resolve = above as ResolveFrame;

        public override bool Step(Encounter e)
        {
            while (true)
            {
                switch (State)
                {
                    case 0:
                        self.MarkUsed(attack);
                        if (mastery) self.TryUseOncePerFight(PassiveIds.SpellMastery);
                        if (e._recording)
                            e.Emit(new PowerUsed(self.Index, attack.Id, attack.PowerId, foes.Where((_, f) => (mask & (1 << f)) != 0).Select(x => x.Index).ToArray(), origin, mastery, attack.MinorAction ? "minor" : "standard"));
                        State = 1;
                        continue;
                    case 1:   // the next target
                        for (; _f < foes.Length; _f++)
                            if ((mask & (1 << _f)) != 0)
                            {
                                _resolve = new ResolveFrame(self, attack, foes[_f], reaction: false);
                                State = 2;
                                e.Push(_resolve);
                                return false;
                            }
                        State = 3;
                        continue;
                    case 2:
                        if (_resolve!.Hit) _firstHit ??= foes[_f];
                        _f++;
                        State = 1;
                        continue;
                    case 3:
                        State = 4;
                        if (_firstHit is not null && attack.AllyEffects is not null) { e.Push(new AllyEffectsFrame(self, attack, _firstHit)); return false; }
                        continue;
                    default:
                        if (attack.CounterBasic && self.Alive) self.ArmCounter();
                        if (attack.ShiftAfter > 0 && self.Alive)
                        {
                            var was = self.Pos;
                            self.Pos = e.SafestSquare(self, attack.ShiftAfter); // Vanishing Strike
                            if (e._recording && self.Pos != was) e.Emit(new UnitMoved(self.Index, e.PathForEvent(was, self.Pos, self), attack.ShiftAfter, "shift"));
                        }
                        return true;
                }
            }
        }
    }

    /// <summary>The ally effects of an attack that hit <paramref name="foe"/> (buffs, heals, shifts, an ally's basic attack).</summary>
    private sealed class AllyEffectsFrame(Combatant self, AttackDefinition attack, Combatant foe) : Frame
    {
        private int _e, _t;
        private List<Combatant> _targets = [];

        protected override string Kind => "allies";
        protected override void Write(Writer w) { w.Unit(self); w.Attack(self, attack); w.Unit(foe); w.Int(_e); w.Int(_t); w.Units(_targets); }
        public static AllyEffectsFrame Read(Reader r)
        {
            var self = r.Unit();
            return new AllyEffectsFrame(self, r.Attack(self), r.Unit()) { _e = r.Int(), _t = r.Int(), _targets = [.. r.Units()] };
        }

        public override bool Step(Encounter e)
        {
            var effects = attack.AllyEffects!;
            while (true)
            {
                if (State == 0)   // the next effect
                {
                    if (_e >= effects.Count) return true;
                    var eff = effects[_e];
                    if (eff.Kind == AllyEffectKind.DamageOnTarget) { foe.AddFocus(self, eff.Value > 0 ? eff.Value : Passives.Step(self.Def.Level)); _e++; continue; }
                    _targets = AllyTargets(self, eff, foe);
                    _t = 0;
                    State = 1;
                }
                // the next ally of the effect
                if (_t >= _targets.Count) { _e++; State = 0; continue; }
                var ef = effects[_e];
                var t = _targets[_t++];
                switch (ef.Kind)
                {
                    case AllyEffectKind.Heal:
                    {
                        int before = t.Hp;
                        t.Heal(HealOf(ef, self), "power:" + attack.Id);
                        if (Diagnostics.Tracks(self)) { Diagnostics.Add($"heal {attack.Id}: allies healed (any HP)", t.Hp > before ? 1 : 0); Diagnostics.Add($"heal {attack.Id}: HP restored", t.Hp - before); Diagnostics.Add($"heal {attack.Id}: HP wasted (full)", HealOf(ef, self) - (t.Hp - before)); }
                        break;
                    }
                    case AllyEffectKind.Shift: e.ShiftAlly(t, ef.Value > 0 ? ef.Value : 2); break;
                    case AllyEffectKind.BasicAttack:
                        if (foe.Alive && BasicAttackOf(t) is { } basic) { e.Push(new ResolveFrame(t, basic, foe, reaction: false)); return false; }
                        break;
                    default:
                        // Lasting Refrain: a Bard's attack and defense bonuses last one more round
                        bool bonus = ef.Kind != AllyEffectKind.Resist;
                        int buffValue = ef.Kind == AllyEffectKind.Resist ? (int)Math.Round(ef.Value * self.Config.ResistMultiplier) : ef.Value, buffTurns = bonus && self.Has(PassiveIds.LastingRefrain) ? 2 : 1;
                        t.AddBuff(ef.Kind, buffValue, buffTurns, self);
                        if (e._recording) e.Emit(new BuffApplied(t.Index, ef.Kind.ToString(), buffValue, buffTurns, self.Index));
                        if (Diagnostics.Tracks(self)) Diagnostics.Add($"buff {ef.Kind}: allies given");
                        break;
                }
            }
        }
    }

    /// <summary>Resolves one attack: the roll (a reaction may deflect it, Riposte may answer a miss), the damage package (Inspire Greatness may add to it),
    /// each result (Perfect Parry may reduce the damage), the forced move. If the target has Iron Counter armed it then makes a basic attack against the
    /// attacker (the first enemy that attacks it), when the attacker is within its reach; that reaction cannot trigger another one.</summary>
    private sealed class ResolveFrame(Combatant self, AttackDefinition atk, Combatant target, bool reaction) : Frame
    {
        private const int Damaged = 8, NextResult = 9, Rolled = 10, Countered = 11, Done = 12;

        public bool Hit { get; private set; }
        private int _dealt0, _roll, _extra, _r, _hitDamage, _applied, _hpBefore, _amount;
        private bool _hit, _deflected;
        private AttackContext _ctx;
        private List<Reaction>? _list;
        private List<Part>? _parts;
        private AttackDefinition? _basic;

        protected override string Kind => "resolve";
        protected override void Write(Writer w)
        {
            w.Unit(self); w.Attack(self, atk); w.Unit(target); w.Bool(reaction);
            w.Bool(Hit);
            foreach (var v in (int[])[_dealt0, _roll, _extra, _r, _hitDamage, _applied, _hpBefore, _amount, _ctx.Distance]) w.Int(v);
            w.Bool(_hit); w.Bool(_deflected);
            w.Bool(_list is not null); w.Reactions(_list ?? []);
            w.Bool(_parts is not null); w.Int(_parts?.Count ?? 0);
            foreach (var p in _parts ?? []) { w.Str(p.Source); w.Int(p.Value); }
            w.Bool(_basic is not null);
            if (_basic is not null) w.Attack(target, _basic);
        }
        public static ResolveFrame Read(Reader r)
        {
            var self = r.Unit();
            var atk = r.Attack(self);
            var target = r.Unit();
            var f = new ResolveFrame(self, atk, target, r.Bool()) { Hit = r.Bool() };
            (f._dealt0, f._roll, f._extra, f._r, f._hitDamage, f._applied, f._hpBefore, f._amount) = (r.Int(), r.Int(), r.Int(), r.Int(), r.Int(), r.Int(), r.Int(), r.Int());
            f._ctx = new AttackContext(self, target, atk, r.Int());
            (f._hit, f._deflected) = (r.Bool(), r.Bool());
            bool hasList = r.Bool();
            var list = r.Reactions();
            f._list = hasList ? list : null;
            bool hasParts = r.Bool();
            int n = r.Int();
            var parts = new List<Part>(n);
            for (int i = 0; i < n; i++) parts.Add(new Part(r.Str()!, r.Int()));
            f._parts = hasParts ? parts : null;
            if (r.Bool()) f._basic = r.Attack(target);
            return f;
        }

        public override bool Step(Encounter e)
        {
            while (true)
            {
                switch (State)
                {
                    case 0:
                    {
                        _dealt0 = self.DamageDealt;
                        _roll = e._rng.Next(1, 21);
                        _ctx = new AttackContext(self, target, atk, self.Pos.DistanceTo(target.Pos));
                        _hit = _roll == 20 || (_roll != 1 && _roll + Combatant.AttackRoll(_ctx) >= Combatant.DefenseValue(_ctx));
                        e.Note("attack", self.Index, target.Index, atk.Id, _roll);
                        State = 2;
                        if (_hit && _roll != 20 && Passives.DeflectReactions(_ctx, Combatant.AttackRoll(_ctx) + _roll - Combatant.DefenseValue(_ctx)) is { } list)
                        {
                            _list = list;
                            State = 1;
                            if (e.Offer(list)) return false;
                        }
                        continue;
                    }
                    case 1:   // a deflection was offered
                        if (e._ret >= 0) { _hit = false; _deflected = true; Passives.Deflected(_list![e._ret]); }
                        State = 2;
                        continue;
                    case 2:
                        if (e._recording) e.EmitRoll(_ctx, _roll, _hit, _deflected);
                        if (!_hit)
                        {
                            State = Rolled;
                            if (Passives.RiposteReaction(_ctx) is { } riposte)
                            {
                                State = 3;
                                if (e.Offer(riposte)) return false;
                            }
                            continue;
                        }
                        target.NoteHit(self);
                        _extra = Passives.Damage(_ctx, consume: true);
                        State = 6;
                        if (Passives.InspireReactions(_ctx) is { } inspire)
                        {
                            _list = inspire;
                            State = 5;
                            if (e.Offer(inspire)) return false;
                        }
                        continue;
                    case 3:   // Riposte was offered
                        State = Rolled;
                        if (e._ret < 0) continue;
                        _amount = Passives.RiposteDamage(target);
                        _hpBefore = self.Hp;
                        State = 4;
                        if (e.Damage(self, _amount, target)) return false;
                        continue;
                    case 4:
                        if (e._recording) e.Emit(new DamageDealt(target.Index, self.Index, PassiveIds.Riposte, [new Part(PassiveIds.Riposte, _amount)], _amount - (_hpBefore - self.Hp), _hpBefore - self.Hp, self.Hp));
                        State = Rolled;
                        continue;
                    case 5:   // Inspire Greatness was offered
                        if (e._ret >= 0) _extra += Passives.InspireBonus(_list![e._ret].Reactor);
                        State = 6;
                        continue;
                    case 6:   // the next result of the attack
                    {
                        if (_r >= atk.Results.Count) { Finish(e); continue; }
                        var r = atk.Results[_r];
                        if (r.Kind == ResultKind.Damage)
                        {
                            _hitDamage = r.Value + _extra;
                            _parts = e._recording ? new List<Part> { new("hit", r.Value) } : null;
                            if (_extra != 0) _parts?.Add(new Part("package", _extra));
                            if (_roll == 20 && self.Config.CritMultiplier > 1)   // a natural 20: the hit's damage is multiplied (rolled before Weakened and resist)
                            {
                                _parts?.Add(new Part("critical", _hitDamage * (self.Config.CritMultiplier - 1)));
                                _hitDamage *= self.Config.CritMultiplier;
                            }
                            if (self.HasStatus(Status.Weakened)) { _parts?.Add(new Part(nameof(Status.Weakened), _hitDamage / 2 - _hitDamage)); _hitDamage /= 2; }
                            _applied = Math.Max(0, _hitDamage - target.DamageReduction);
                            _hpBefore = target.Hp;
                            State = 70;
                            if (Passives.ParryReaction(target, _applied) is { } parry)
                            {
                                State = 7;
                                if (e.Offer(parry)) return false;
                            }
                            continue;
                        }
                        if (r.Kind == ResultKind.Status) target.ApplyStatus(Enum.Parse<Status>(r.DamageKind!), self, atk.Usage == AttackUsage.AtWill, brief: r.EndOn == "EndOfNextTurn", savePenalty: r.Value);
                        else target.ApplyOngoing(r.DamageKind ?? "", r.Value + Passives.OngoingBonus(self), self, atk.Usage == AttackUsage.AtWill, brief: r.EndOn == "EndOfNextTurn");
                        State = NextResult;
                        continue;
                    }
                    case 7:   // Perfect Parry was offered
                        if (e._ret >= 0) _applied = Passives.Parried(_applied);
                        goto case 70;
                    case 70:  // the damage itself
                        State = Damaged;
                        if (e.Damage(target, _applied, self)) return false;
                        continue;
                    case Damaged:
                        if (e._recording) e.Emit(new DamageDealt(self.Index, target.Index, atk.Id, _parts!, _hitDamage - _applied, Math.Max(0, _hpBefore - target.Hp), target.Hp));
                        _extra = 0; // the package is added once, to the attack's damage
                        State = NextResult;
                        continue;
                    case NextResult:
                        if (!target.Alive) { Finish(e); continue; }
                        _r++;
                        State = 6;
                        continue;
                    case Rolled:
                        if (Diagnostics.Tracks(self))
                        {
                            Diagnostics.Add($"attack {atk.Id}: rolls");
                            if (Hit) Diagnostics.Add($"attack {atk.Id}: hits");
                            Diagnostics.Add($"attack {atk.Id}: damage", self.DamageDealt - _dealt0);
                        }
                        if (reaction || !target.CounterArmed) return true;
                        target.DisarmCounter();   // fires once: a declined counter is gone too
                        if (!(target.Alive && !target.LosesTurn && self.Alive && BasicAttackOf(target) is { } basic && e.InReach(target, basic, self))) return true;
                        _basic = basic;
                        State = Countered;
                        if (e.Offer(new Reaction(target, IronCounterId, ReactionUse.Free))) return false;
                        continue;
                    case Countered:  // Iron Counter was offered: the counterattack runs as a child, so this frame stays under it (its Hit is read by the power)
                        if (e._ret < 0) return true;
                        State = Done;
                        e.Push(new ResolveFrame(target, _basic!, self, reaction: true));
                        return false;
                    default:
                        return true;
                }
            }
        }

        /// <summary>The results are done: the forced move, then the attack counts as a hit.</summary>
        private void Finish(Encounter e)
        {
            if (atk.Forced is { } forced && target.Alive) e.ForceMove(self, target, forced);
            Hit = true;
            State = Rolled;
        }
    }
}
