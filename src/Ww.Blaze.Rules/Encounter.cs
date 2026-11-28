using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

public enum Outcome { HeroesWin, EnemiesWin, Draw }

public sealed record FightResult(Outcome Outcome, int Rounds, IReadOnlyList<Combatant> Combatants);

/// <summary>
/// One fight on a <see cref="BattleMap"/>. Rooms mode (default): a random layout with walls, rubble and line of sight; heroes enter on the
/// west side, enemies start on random open squares of the east half. Empty mode (<c>--map empty</c>): the legacy empty grid, heroes in the
/// first column, enemies in the last, no line of sight rules. Every creature gets 1 move (up to speed) and 1 attack per turn.
/// </summary>
public sealed class SurgeBudget { public int Left; public int Used; }

public sealed partial class Encounter
{
    private readonly Rng _rng;
    private readonly RulesConfig _config;
    private readonly BattleMap _map;

    /// <summary>The door of the wall ring the party came in by (decision D17); the heroes start next to it and the enemies in the far half. Ignored on a fixed layout.</summary>
    public DoorSide Entry { get; }

    /// <summary>The party's surge pool for this fight (null = no in-fight surges).</summary>
    public SurgeBudget? Surges { get; set; }

    private readonly List<Combatant> _all = new();
    private readonly FightClock _clock = new();
    /// <summary>Called before every turn (positions and who is alive change): sets the combatants' modifiers, e.g. from auras.
    /// Null = no modifiers at all, the pre-race behavior.</summary>
    public Action<IReadOnlyList<Combatant>>? RefreshModifiers { get; set; }

    /// <param name="heroHp">Optional starting hit points per hero (dungeon runs carry damage between fights; 0 = down).</param>
    public Encounter(IReadOnlyList<CreatureDefinition> heroes, IReadOnlyList<CreatureDefinition> enemies, Rng rng, RulesConfig config,
        IReadOnlyList<int>? heroHp = null, FightLayout? layout = null, DoorSide entry = DoorSide.West)
    {
        _rng = rng;
        _config = config;
        _map = layout?.Map ?? BattleMap.Pick(rng, config);
        Entry = entry;
        if (layout is not null)
        {
            Place(heroes, isHero: true, layout.HeroSquares.ToList(), heroHp);
            Place(enemies, isHero: false, layout.EnemySquares.ToList(), null);
        }
        else if (_map.HasObstacles)
        {
            var heroSquares = Shuffled(_map.HeroSpawns(heroes.Count, entry));
            Place(heroes, isHero: true, heroSquares, heroHp);
            Place(enemies, isHero: false, Shuffled(_map.EnemySpawns(entry).Except(heroSquares).ToList()), null);
        }
        else
        {
            Place(heroes, isHero: true, Column(heroes.Count, 0), heroHp);
            Place(enemies, isHero: false, Column(enemies.Count, _map.Size - 1), null);
        }
        if (_all.Any(c => c.Def.Aura is not null)) RefreshModifiers = AuraEngine.Refresh;
    }

    /// <summary>Legacy placement: spread evenly over one column.</summary>
    private List<Pos> Column(int count, int column) =>
        Enumerable.Range(0, count).Select(i => new Pos(column, (i + 1) * _map.Size / (count + 1))).ToList();

    private List<Pos> Shuffled(List<Pos> squares)
    {
        for (int i = squares.Count - 1; i > 0; i--)
        {
            int j = _rng.Next(i + 1);
            (squares[i], squares[j]) = (squares[j], squares[i]);
        }
        return squares;
    }

    private void Place(IReadOnlyList<CreatureDefinition> defs, bool isHero, List<Pos> squares, IReadOnlyList<int>? startHp)
    {
        if (squares.Count < defs.Count) throw new InvalidOperationException($"Map has room for {squares.Count} of {defs.Count} creatures.");
        for (int i = 0; i < defs.Count; i++)
            _all.Add(new Combatant(defs[i], isHero, squares[i], startHp?[i]) { Field = _all, Clock = _clock, Config = _config, Index = _all.Count, ReactionGate = OfferReaction });
    }

    private Outcome? Check()
    {
        bool heroes = _all.Any(c => c.IsHero && c.Alive);
        bool enemies = _all.Any(c => !c.IsHero && c.Alive);
        if (heroes && enemies) return null;
        if (heroes) return Outcome.HeroesWin;
        if (enemies) return Outcome.EnemiesWin;
        return Outcome.Draw;
    }

    // ---------------------------------------------------------------- bot (greedy heuristic)

    /// <summary>What the bot has decided for one action of a creature: where to stand, which attack, against whom. Not yet done.</summary>
    private sealed class TurnPlan
    {
        public required Combatant Self { get; init; }
        public required AttackDefinition[] Attacks { get; init; }
        public required Combatant[] Foes { get; init; }
        public required double[,] Value { get; init; }
        public required bool Dazed { get; init; }
        public required int Speed { get; init; }
        public Pos Dest { get; set; }
        public int DestCost { get; set; }
        public int Attack { get; set; } = -1;
        public int Mask { get; set; }
        public Pos? Origin { get; set; }
        public bool Mastery { get; set; }
    }

    /// <summary>A monster's action: decide, then do it (heroes are driven through commands, see <see cref="BotCommand"/>).</summary>
    private void TakeTurn(Combatant self, bool extraAction = false, bool minorOnly = false)
    {
        var plan = PlanTurn(self, extraAction, minorOnly);
        if (plan is not null) ExecuteTurn(plan);
    }

    /// <summary>The bot's decision for one action: the best square within reach and the best attack from it (null = nobody to fight or nothing to use).</summary>
    private TurnPlan? PlanTurn(Combatant self, bool extraAction, bool minorOnly)
    {
        var foes = _all.Where(c => c.Alive && c.IsHero != self.IsHero).ToArray();
        if (foes.Length == 0) return null;

        var attacks = self.Def.Attacks.Where(self.CanUse).Where(a => !HoldHeal(self, a, foes[0])).Where(a => minorOnly ? a.MinorAction : !a.MinorAction || !self.CanUse(a) ).ToArray();
        if (attacks.Length == 0) return null;

        // value[a, f] = expected value of attack a on foe f (independent of where we stand)
        var value = new double[attacks.Length, foes.Length];
        for (int a = 0; a < attacks.Length; a++)
            for (int f = 0; f < foes.Length; f++)
                value[a, f] = ExpectedValue(new AttackContext(self, foes[f], attacks[a], self.Pos.DistanceTo(foes[f].Pos)), engage: false);   // the engaged penalty is judged per destination below

        int speed = extraAction ? 0 : self.Speed; // an extra action (a boss's second attack) does not move
        if (speed > 1 && IsHeld(self)) speed = 1;  // engagement experiment: held by an adjacent enemy, only a shift
        double bestScore = double.NegativeInfinity;
        Pos bestDest = self.Pos;
        int bestCost = 0;
        int bestAttack = -1;
        int bestMask = 0;
        Pos? bestOrigin = null;
        bool bestMastery = false;
        bool dazed = self.HasStatus(Status.Dazed);
        var screen = Screen(self);

        // a shift before the attack (Skirmish Shot) lets the hero stand up to that many squares further away for that attack
        int shiftMax = 0;
        foreach (var a in attacks) shiftMax = Math.Max(shiftMax, a.ShiftBefore);
        int reach = speed + shiftMax;
        // Spell Mastery: once per fight one Close or Area attack is one size larger; the bot spends it the first time it hits more enemies that way
        bool masteryReady = self.Has(PassiveIds.SpellMastery) && !self.UsedInFight(PassiveIds.SpellMastery);

        // rooms: walking cost to every square within reach (walls, rubble, living enemies in the way) and the walking distance to the enemy
        int[]? costs = null, toFoe = null;
        if (GraphMoves)
        {
            costs = _map.MoveCosts(self.Pos, reach, FoeBlocked(self), StopMask(self), flat: IsHeld(self), diag: Diag());   // engaged: one step of any terrain
            toFoe = _map.DistanceField(foes.Select(f => f.Pos), Diag());
        }

        for (int dx = -reach; dx <= reach; dx++)
        for (int dy = -reach; dy <= reach; dy++)
        {
            var dest = new Pos(self.Pos.X + dx, self.Pos.Y + dy);
            if (!_map.InBounds(dest.X, dest.Y)) continue;
            int cost = costs is null ? Math.Max(Math.Abs(dx), Math.Abs(dy)) : costs[_map.Index(dest)];
            if (cost == int.MaxValue) continue;
            if (dx != 0 || dy != 0)
            {
                bool occupied = false;
                foreach (var o in _all)
                    if (o != self && o.Alive && o.Pos == dest) { occupied = true; break; }
                if (occupied) continue;
            }

            int nearest = int.MaxValue;
            foreach (var f in foes) nearest = Math.Min(nearest, dest.DistanceTo(f.Pos));

            // no attack possible from here: just get closer (by walking distance around walls, in rooms); only squares within speed count as a plain move
            double score = cost > speed ? double.NegativeInfinity : toFoe is null ? -nearest : -toFoe[_map.Index(dest)];
            int atk = -1, mask = 0;
            Pos? origin = null;
            bool mast = false;

            for (int a = 0; a < attacks.Length; a++)
            {
                // dazed: move or attack, not both (a shift that belongs to the attack is still allowed)
                int shift = attacks[a].ShiftBefore;
                bool allowed = dazed ? cost == 0 || (shift > 0 && cost <= shift) : cost <= speed + shift;
                if (!allowed) continue;

                var (s, m, o) = BestTargets(_map, attacks[a], self.Def.Reach, dest, foes, value, a, screen);
                bool useMastery = false;
                if (masteryReady && attacks[a].Kind is AttackKind.Close or AttackKind.Area)
                {
                    var (s2, m2, o2) = BestTargets(_map, Enlarged(attacks[a]), self.Def.Reach, dest, foes, value, a, screen);
                    if (m2 != 0 && s2 > s + 1) { s = s2; m = m2; o = o2; useMastery = true; }
                }
                if (m == 0) continue;
                if (self.EngagedPenalty(attacks[a], dest) is > 0 and var pen) s *= Math.Max(0, 1 - 0.083 * pen);   // each -1 to hit is about -5 % of the hits (of about 60 %)
                double tie = attacks[a].Kind == AttackKind.Ranged
                    ? 0.01 * nearest                                   // ranged: kite, keep distance
                    : -0.001 * dest.DistanceTo(self.Pos);              // others: don't walk more than needed
                // any attack scores > 0 and beats "no attack" (score <= 0); among attacks take the best
                // ties: with _config.PreferPowers a class power beats the basic attack when they are worth the same (a player uses the at-will with the rider)
                bool better = atk < 0 || s + tie > score || (_config.PreferPowers && !attacks[a].IsBasic && attacks[atk].IsBasic && s + tie >= score - 1e-6);
                if (better) { score = s + tie; atk = a; mask = m; origin = o; mast = useMastery; }
            }

            score -= AuraEngine.FormationPenalty(self, dest, _all);

            if (score > bestScore)
            {
                bestScore = score; bestDest = dest; bestCost = cost; bestAttack = atk; bestMask = mask; bestOrigin = origin; bestMastery = mast;
            }
        }

        return new TurnPlan
        {
            Self = self, Attacks = attacks, Foes = foes, Value = value, Dazed = dazed, Speed = speed,
            Dest = bestDest, DestCost = bestCost, Attack = bestAttack, Mask = bestMask, Origin = bestOrigin, Mastery = bestMastery
        };
    }

    /// <summary>Does what a monster's plan says: walk, let Evasive Roll react, attack.</summary>
    private void ExecuteTurn(TurnPlan plan)
    {
        var (self, attacks, foes, value) = (plan.Self, plan.Attacks, plan.Foes, plan.Value);
        var from = self.Pos;
        int bestAttack = plan.Attack, bestMask = plan.Mask;
        bool bestMastery = plan.Mastery;
        Pos? bestOrigin = plan.Origin;

        if (plan.Dest != from)
        {
            bool shifted = MoveCreature(self, plan.Dest, null, plan.DestCost, "walk");
            if (shifted && bestAttack >= 0)
            {
                (bestAttack, bestMask, bestMastery, bestOrigin) = (-1, 0, false, null);
                double best = 0;
                for (int a = 0; a < attacks.Length && !plan.Dazed; a++)
                {
                    var (s, m, o) = BestTargets(_map, attacks[a], self.Def.Reach, plan.Dest, foes, value, a, Screen(self));
                    if (m != 0 && (bestAttack < 0 || s > best)) { best = s; bestAttack = a; bestMask = m; bestOrigin = o; }
                }
            }
        }
        if (bestAttack < 0) return;
        ApplyPower(self, attacks[bestAttack], foes, bestMask, bestMastery, bestOrigin);
    }

    /// <summary>Puts a creature on a square, then lets enemies react to it: Evasive Roll (Scout, level 29): when an enemy ends its move next to the Scout, the Scout shifts 2
    /// (once per round). Returns true when a creature shifted (the mover may then have lost its target).</summary>
    private bool MoveCreature(Combatant self, Pos dest, IReadOnlyList<Pos>? path, int cost, string kind)
    {
        var from = self.Pos;
        self.Pos = dest;
        Note("move", self.Index, null);
        if (_recording) Emit(new UnitMoved(self.Index, path ?? PathForEvent(from, dest, self), cost, kind));
        bool shifted = false;
        foreach (var f in _all)
            if (f.Alive && f.IsHero != self.IsHero && f.Has(PassiveIds.EvasiveRoll) && !f.LosesTurn && dest.DistanceTo(f.Pos) <= 1)
            {
                var square = SafestSquare(f, 2);
                if (square != f.Pos && f.TryUseReaction(PassiveIds.EvasiveRoll))
                {
                    var was = f.Pos;
                    f.Pos = square; shifted = true;
                    if (_recording) { Emit(new Triggered(f.Index, PassiveIds.EvasiveRoll, "shifts away from " + self.Index)); Emit(new UnitMoved(f.Index, PathForEvent(was, square, f), 2, "shift")); }
                }
            }
        return shifted;
    }

    /// <summary>Spends the attack and resolves it against the foes of the mask, then the ally effects, the counter and the shift after.</summary>
    private void ApplyPower(Combatant self, AttackDefinition attack, Combatant[] foes, int mask, bool mastery, Pos? origin)
    {
        self.MarkUsed(attack);
        if (mastery) self.TryUseOncePerFight(PassiveIds.SpellMastery);
        if (_recording)
            Emit(new PowerUsed(self.Index, attack.Id, attack.PowerId, foes.Where((_, f) => (mask & (1 << f)) != 0).Select(x => x.Index).ToArray(), origin, mastery, attack.MinorAction ? "minor" : "standard"));
        Combatant? firstHit = null;
        for (int f = 0; f < foes.Length; f++)
            if ((mask & (1 << f)) != 0 && Resolve(self, attack, foes[f])) firstHit ??= foes[f];
        if (firstHit is not null && attack.AllyEffects is not null) ApplyAllyEffects(self, attack, firstHit);
        if (attack.CounterBasic && self.Alive) self.ArmCounter();
        if (attack.ShiftAfter > 0 && self.Alive)
        {
            var was = self.Pos;
            self.Pos = SafestSquare(self, attack.ShiftAfter); // Vanishing Strike
            if (_recording && self.Pos != was) Emit(new UnitMoved(self.Index, PathForEvent(was, self.Pos, self), attack.ShiftAfter, "shift"));
        }
    }

    /// <summary>A path for a move event: the cheapest one that exists (heroes give their own).</summary>
    private IReadOnlyList<Pos> PathForEvent(Pos from, Pos to, Combatant mover)
    {
        if (from == to) return [];
        if (GraphMoves) return _map.PathTo(from, to, 99, FoeBlocked(mover), StopMask(mover), flat: from == mover.Pos && IsHeld(mover), diag: Diag()) ?? [to];
        return BattleMap.OpenPath(from, to);
    }

    /// <summary>Movement is walked on the square graph (costs per step) on rooms maps, and on the empty field too when a diagonal step costs extra (roadmap step 10).</summary>
    private bool GraphMoves => _map.HasObstacles || _config.DiagonalExtra > 0;

    /// <summary>The diagonal rule of this fight; <paramref name="k"/> is the diagonals walked since the last one that paid (a hero's earlier moves this turn).</summary>
    private Diagonals Diag(int k = 0) => new(_config.DiagonalExtra, _config.DiagonalEvery, k);

    // ---------------------------------------------------------------- positioning: shifts and Spell Mastery

    /// <summary>Engagement experiment: a creature next to an enemy that holds it can only shift 1 square (instead of walking its whole speed).</summary>
    private bool IsHeld(Combatant c)
    {
        if (_config.Engage == "none") return false;
        if (c.IsHero && !_config.EngageHeroes) return false;
        foreach (var f in _all)
            if (f.Alive && f.IsHero != c.IsHero && !f.LosesTurn && c.Pos.DistanceTo(f.Pos) <= 1 && f.HoldsInPlace()) return true;
        return false;
    }

    /// <summary>Engagement experiment: squares next to an enemy that holds <paramref name="c"/>. Walking onto one ends the move (null = no such rule, or no obstacles map).</summary>
    private bool[]? StopMask(Combatant c)
    {
        if (_config.Engage == "none" || !_config.EngageStop || !_map.HasObstacles || (c.IsHero && !_config.EngageHeroes)) return null;
        var mask = new bool[_map.Size * _map.Size];
        foreach (var f in _all)
        {
            if (!f.Alive || f.IsHero == c.IsHero || f.LosesTurn || !f.HoldsInPlace()) continue;
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (_map.InBounds(f.Pos.X + dx, f.Pos.Y + dy)) mask[_map.Index(new Pos(f.Pos.X + dx, f.Pos.Y + dy))] = true;
        }
        return mask;
    }

    /// <summary>Targeting: the squares of the enemies of <paramref name="c"/>, which block a single-target or Area line (null when the rule is off). Allies never block.</summary>
    private bool[]? Screen(Combatant c)
    {
        if (!_config.EnemiesScreen) return null;
        var screen = new bool[_map.Size * _map.Size];
        foreach (var f in _all)
            if (f.Alive && f.IsHero != c.IsHero) screen[_map.Index(f.Pos)] = true;
        return screen;
    }

    /// <summary>Squares that hold an enemy of <paramref name="c"/> (they cannot be walked through).</summary>
    private bool[] FoeBlocked(Combatant c)
    {
        var blocked = new bool[_map.Size * _map.Size];
        foreach (var f in _all)
            if (f.Alive && f.IsHero != c.IsHero) blocked[_map.Index(f.Pos)] = true;
        return blocked;
    }

    /// <summary>Squares <paramref name="c"/> can shift to: up to <paramref name="n"/> squares, around walls, rubble costing 2, not through enemies, not onto a creature.</summary>
    private List<Pos> ShiftSquares(Combatant c, int n)
    {
        var squares = new List<Pos>();
        var costs = GraphMoves ? _map.MoveCosts(c.Pos, n, FoeBlocked(c), diag: Diag()) : null;
        for (int dx = -n; dx <= n; dx++)
        for (int dy = -n; dy <= n; dy++)
        {
            var p = new Pos(c.Pos.X + dx, c.Pos.Y + dy);
            if ((dx == 0 && dy == 0) || !_map.InBounds(p.X, p.Y)) continue;
            if (costs is not null && costs[_map.Index(p)] == int.MaxValue) continue;
            if (_all.Any(o => o != c && o.Alive && o.Pos == p)) continue;
            squares.Add(p);
        }
        return squares;
    }

    /// <summary>The square within <paramref name="n"/> squares where the creature is least threatened: an adjacent enemy counts 3, an enemy that can see it within 8 squares counts 1.
    /// Stays put unless a square is strictly better. Bot approximation of a retreat (Vanishing Strike, Evasive Roll, a ranged ally pushed out of melee).</summary>
    private Pos SafestSquare(Combatant c, int n)
    {
        var foes = c.Foes().ToArray();
        double Threat(Pos p) => foes.Sum(f => p.DistanceTo(f.Pos) <= 1 ? 3 : p.DistanceTo(f.Pos) <= 8 && _map.HasLos(p, f.Pos) ? 1 : 0);
        var best = c.Pos;
        double bestThreat = Threat(best);
        foreach (var p in ShiftSquares(c, n))
        {
            double t = Threat(p);
            if (t < bestThreat) { best = p; bestThreat = t; }
        }
        return best;
    }

    /// <summary>Directing Strike: an ally shifts. A melee ally not yet in contact closes in on the nearest enemy; a ranged ally that has an enemy next to it steps away.</summary>
    private void ShiftAlly(Combatant ally, int n)
    {
        var foes = ally.Foes().ToArray();
        if (foes.Length == 0 || ally.LosesTurn || ally.HasStatus(Status.Immobilized) || BasicAttackOf(ally) is not { } basic) return;
        bool inContact = foes.Any(f => ally.Pos.DistanceTo(f.Pos) <= 1);
        if (basic.Kind != AttackKind.Melee)
        {
            if (inContact) ShiftAllyTo(ally, SafestSquare(ally, n));
            return;
        }
        if (inContact) return;
        var field = GraphMoves ? _map.DistanceField(foes.Select(f => f.Pos), Diag()) : null;
        int Distance(Pos p) => field is null ? foes.Min(f => p.DistanceTo(f.Pos)) : field[_map.Index(p)];
        var best = ally.Pos;
        int bestDistance = Distance(best);
        foreach (var p in ShiftSquares(ally, n))
        {
            int d = Distance(p);
            if (d < bestDistance) { best = p; bestDistance = d; }
        }
        ShiftAllyTo(ally, best);
    }

    private void ShiftAllyTo(Combatant ally, Pos square)
    {
        if (square == ally.Pos) return;
        var was = ally.Pos;
        ally.Pos = square;
        if (_recording) Emit(new UnitMoved(ally.Index, PathForEvent(was, square, ally), 0, "shift"));
    }

    /// <summary>--smartheals: true when the attack has a heal for allies that would restore less than one full heal now and the fight is young.</summary>
    private bool HoldHeal(Combatant self, AttackDefinition atk, Combatant foe)
    {
        if (!_config.SmartHeals || atk.AllyEffects is null || _clock.Round >= 5) return false;
        double potential = 0;
        bool hasHeal = false;
        foreach (var e in atk.AllyEffects)
        {
            if (e.Kind != AllyEffectKind.Heal || e.Scope == AllyScope.Self) continue;
            hasHeal = true;
            int amount = HealOf(e, self);
            foreach (var t in AllyTargets(self, e, foe)) potential += Math.Min(amount, t.MaxHp - t.Hp);
            if (potential >= amount) return false;
        }
        return hasHeal;
    }

    /// <summary>Spell Mastery: the attack one size larger (a burst or blast one more, an Area burst one more radius).</summary>
    private static AttackDefinition Enlarged(AttackDefinition a) => a.Kind switch
    {
        AttackKind.Area => a with { AreaRadius = a.AreaRadius + 1 },
        AttackKind.Close => a with { Range = a.Range + 1 },
        _ => a
    };

    /// <summary>Whether a basic attack of <paramref name="a"/> reaches <paramref name="target"/> from where they stand (range or reach, and line of sight).</summary>
    private bool InReach(Combatant a, AttackDefinition basic, Combatant target)
    {
        int range = basic.Kind == AttackKind.Melee ? a.Def.Reach : basic.Range ?? 0;
        return a.Pos.DistanceTo(target.Pos) <= range && _map.HasLos(a.Pos, target.Pos, Screen(a));
    }

    // ---------------------------------------------------------------- ally effects (buffs, heals, ally attacks)

    /// <summary>The allies an effect goes to, best first: the most hurt for heals and resist, the best attacker (or the one with the best
    /// attack against the target) for the rest. Heals only go to hurt allies; ally attacks only to allies that can reach the target.</summary>
    private static List<Combatant> AllyTargets(Combatant self, AllyEffect e, Combatant foe)
    {
        if (e.Scope == AllyScope.Self) return [self];
        IEnumerable<Combatant> pool = self.Allies();
        pool = e.Scope switch
        {
            AllyScope.Burst or AllyScope.OneAlly or AllyScope.TwoAllies => pool.Where(a => a.Pos.DistanceTo(self.Pos) <= e.Range),
            _ => pool
        };
        Func<Combatant, double> score;
        switch (e.Kind)
        {
            case AllyEffectKind.Heal:
                pool = pool.Where(a => a.Hp < a.MaxHp);
                score = a => a.MaxHp - a.Hp;
                break;
            case AllyEffectKind.Resist:
                score = a => a.MaxHp - a.Hp;
                break;
            case AllyEffectKind.BasicAttack:
                pool = pool.Where(a => !a.LosesTurn && BasicAttackOf(a) is { } b && a.Pos.DistanceTo(foe.Pos) <= (b.Kind == AttackKind.Melee ? a.Def.Reach : b.Range!.Value));
                score = a => ExpectedValue(new AttackContext(a, foe, BasicAttackOf(a)!, a.Pos.DistanceTo(foe.Pos)));
                break;
            default:
                score = a => a.Def.Attacks.Max(x => x.Results.Where(r => r.Kind == ResultKind.Damage).Sum(r => r.Value));
                break;
        }
        var ordered = pool.OrderByDescending(score);
        return (e.Scope switch { AllyScope.OneAlly => ordered.Take(1), AllyScope.TwoAllies => ordered.Take(2), _ => ordered }).ToList();
    }

    private static AttackDefinition? BasicAttackOf(Combatant c) => c.Def.Attacks.FirstOrDefault(a => a.IsBasic);

    private static int HealOf(AllyEffect e, Combatant user) => (int)Math.Round((e.Value > 0 ? e.Value : Passives.HealAmount(user.Def.Level)) * e.Scale * user.Config.HealMultiplier);

    /// <summary>Value of the ally effects of an attack for the bot, in damage: heals count what they restore, bonuses and resist what the power
    /// paid for them (a +2 is worth 2 per ally, resist 10 is worth 2), a damage mark half its size per ally, an ally attack its expected damage.</summary>
    private static double AllyValue(in AttackContext c)
    {
        if (c.Attack.AllyEffects is null) return 0;
        var (user, foe) = (c.Attacker, c.Target); // locals: an 'in' parameter cannot be captured by the lambdas below
        double v = 0;
        foreach (var e in c.Attack.AllyEffects)
        {
            var ts = AllyTargets(user, e, foe);
            v += e.Kind switch
            {
                AllyEffectKind.Heal => ts.Sum(t => Math.Min(HealOf(e, user), t.MaxHp - t.Hp)),
                AllyEffectKind.AttackBonus or AllyEffectKind.ArmorClassBonus or AllyEffectKind.AllDefensesBonus => e.Value * ts.Count,
                AllyEffectKind.Resist => e.Value / 5.0 * ts.Count,
                AllyEffectKind.Shift => 0.5 * ts.Count,
                AllyEffectKind.DamageOnTarget => (e.Value > 0 ? e.Value : Passives.Step(user.Def.Level)) * 0.5 * ts.Count,
                _ => ts.Sum(t => ExpectedValue(new AttackContext(t, foe, BasicAttackOf(t)!, t.Pos.DistanceTo(foe.Pos))))
            };
        }
        return v;
    }

    private void ApplyAllyEffects(Combatant self, AttackDefinition attack, Combatant foe)
    {
        foreach (var e in attack.AllyEffects!)
        {
            if (e.Kind == AllyEffectKind.DamageOnTarget) { foe.AddFocus(self, e.Value > 0 ? e.Value : Passives.Step(self.Def.Level)); continue; }
            foreach (var t in AllyTargets(self, e, foe))
                switch (e.Kind)
                {
                    case AllyEffectKind.Heal:
                    {
                        int before = t.Hp;
                        t.Heal(HealOf(e, self), "power:" + attack.Id);
                        if (Diagnostics.Tracks(self)) { Diagnostics.Add($"heal {attack.Id}: allies healed (any HP)", t.Hp > before ? 1 : 0); Diagnostics.Add($"heal {attack.Id}: HP restored", t.Hp - before); Diagnostics.Add($"heal {attack.Id}: HP wasted (full)", HealOf(e, self) - (t.Hp - before)); }
                        break;
                    }
                    case AllyEffectKind.Shift: ShiftAlly(t, e.Value > 0 ? e.Value : 2); break;
                    case AllyEffectKind.BasicAttack:
                        if (foe.Alive && BasicAttackOf(t) is { } basic) Resolve(t, basic, foe);
                        break;
                    default:
                        // Lasting Refrain: a Bard's attack and defense bonuses last one more round
                        bool bonus = e.Kind != AllyEffectKind.Resist;
                        int buffValue = e.Kind == AllyEffectKind.Resist ? (int)Math.Round(e.Value * self.Config.ResistMultiplier) : e.Value, buffTurns = bonus && self.Has(PassiveIds.LastingRefrain) ? 2 : 1;
                        t.AddBuff(e.Kind, buffValue, buffTurns, self);
                        if (_recording) Emit(new BuffApplied(t.Index, e.Kind.ToString(), buffValue, buffTurns, self.Index));
                        if (Diagnostics.Tracks(self)) Diagnostics.Add($"buff {e.Kind}: allies given");
                        break;
                }
        }
    }

    /// <summary>Best target set (bitmask over foes) and its summed value for an attack used from <paramref name="from"/>.</summary>
    private static (double Score, int Mask, Pos? Origin) BestTargets(BattleMap map, AttackDefinition atk, int reach, Pos from, Combatant[] foes, double[,] value, int a, bool[]? screen = null)
    {
        switch (atk.Kind)
        {
            case AttackKind.Melee:
            case AttackKind.Ranged:
            {
                // melee uses the creature's reach (dragon: 2), ranged its range; single target
                int range = atk.Kind == AttackKind.Melee ? reach : atk.Range!.Value;
                double best = double.NegativeInfinity; int mask = 0;
                for (int f = 0; f < foes.Length; f++)
                    if (from.DistanceTo(foes[f].Pos) <= range && value[a, f] > best && map.HasLos(from, foes[f].Pos, screen)) { best = value[a, f]; mask = 1 << f; }
                return mask == 0 ? (0, 0, null) : (best, mask, null);
            }
            case AttackKind.Area:
                return BestArea(map, atk, from, foes, value, a, screen);
            default:
                return atk.CloseAttackKind == CloseShape.Burst ? BestBurst(map, atk, from, foes, value, a) : BestBlast(map, atk, from, foes, value, a);
        }
    }

    /// <summary>Area: a burst of radius <c>AreaRadius</c> centred on any open square within <c>Range</c> that the attacker can see;
    /// it hits the enemies in the radius that the centre can see.</summary>
    private static (double, int, Pos?) BestArea(BattleMap map, AttackDefinition atk, Pos from, Combatant[] foes, double[,] value, int a, bool[]? screen)
    {
        int within = atk.Range!.Value, radius = atk.AreaRadius!.Value;
        double bestSum = 0; int bestMask = 0; Pos? bestCenter = null;
        for (int cx = Math.Max(0, from.X - within); cx <= Math.Min(map.Size - 1, from.X + within); cx++)
        for (int cy = Math.Max(0, from.Y - within); cy <= Math.Min(map.Size - 1, from.Y + within); cy++)
        {
            var center = new Pos(cx, cy);
            if (!map.Walkable(center) || !map.HasLos(from, center, screen)) continue;
            double sum = 0; int mask = 0;
            for (int f = 0; f < foes.Length; f++)
                if (center.DistanceTo(foes[f].Pos) <= radius && map.HasLos(center, foes[f].Pos)) { sum += value[a, f]; mask |= 1 << f; }
            if (mask != 0 && sum > bestSum) { bestSum = sum; bestMask = mask; bestCenter = center; }
        }
        return (bestSum, bestMask, bestCenter);
    }

    private static (double, int, Pos?) BestBurst(BattleMap map, AttackDefinition atk, Pos from, Combatant[] foes, double[,] value, int a)
    {
        int range = atk.Range!.Value;
        double sum = 0; int mask = 0;
        for (int f = 0; f < foes.Length; f++)
            if (from.DistanceTo(foes[f].Pos) <= range && map.HasLos(from, foes[f].Pos)) { sum += value[a, f]; mask |= 1 << f; }
        return (sum, mask, null);
    }

    private static (double, int, Pos?) BestBlast(BattleMap map, AttackDefinition atk, Pos from, Combatant[] foes, double[,] value, int a)
    {
        int n = atk.Range!.Value;
        double bestSum = 0; int bestMask = 0; Pos? bestCorner = null;
        // an n x n square that touches (is adjacent to) the attacker's square
        for (int x0 = from.X - n; x0 <= from.X + 1; x0++)
        for (int y0 = from.Y - n; y0 <= from.Y + 1; y0++)
        {
            int ddx = Math.Max(Math.Max(x0 - from.X, 0), from.X - (x0 + n - 1));
            int ddy = Math.Max(Math.Max(y0 - from.Y, 0), from.Y - (y0 + n - 1));
            if (Math.Max(ddx, ddy) != 1) continue;

            double sum = 0; int mask = 0;
            for (int f = 0; f < foes.Length; f++)
            {
                var p = foes[f].Pos;
                if (p.X >= x0 && p.X < x0 + n && p.Y >= y0 && p.Y < y0 + n && map.HasLos(from, p)) { sum += value[a, f]; mask |= 1 << f; }
            }
            if (mask != 0 && sum > bestSum) { bestSum = sum; bestMask = mask; bestCorner = new Pos(x0, y0); }
        }
        return (bestSum, bestMask, bestCorner);
    }

    /// <summary>Value of an attack for the bot. Distance-dependent modifiers are judged from where the attacker stands now,
    /// not from the square it will move to (an approximation; the roll in <see cref="Resolve"/> uses the real distance).</summary>
    private static double ExpectedValue(AttackContext c, bool engage = true)
    {
        var (atk, target) = (c.Attack, c.Target);
        double p = Rules.HitChance(Combatant.AttackRoll(c, engage), Combatant.DefenseValue(c));
        double direct = 0, ongoing = 0;
        foreach (var r in atk.Results)
        {
            if (r.Kind == ResultKind.Damage) direct += r.Value + Passives.Damage(c, consume: false);
            else ongoing += Math.Max(0, r.Value - target.OngoingValue(r.DamageKind ?? "")) * (r.EndOn == "EndOfNextTurn" ? 1 : Rules.OngoingTicks);
        }
        double expected = Math.Min(p * (direct + ongoing), target.Hp);
        foreach (var r in atk.Results)
            if (r.Kind == ResultKind.Status && Enum.Parse<Status>(r.DamageKind!) is var s && !target.HasStatus(s)) expected += p * Statuses.Value(c.Attacker.Config, s, r.EndOn == "EndOfNextTurn", c.Attacker.Def.Level);
        expected += p * AllyValue(c);
        if (atk.CounterBasic && BasicAttackOf(c.Attacker) is { } counter)
            expected += 0.7 * Rules.HitChance(Combatant.AttackRoll(new AttackContext(c.Attacker, target, counter, 1)), Combatant.DefenseValue(new AttackContext(c.Attacker, target, counter, 1)))
                * counter.Results.Where(r => r.Kind == ResultKind.Damage).Sum(r => r.Value); // Iron Counter: some enemy attacks the user, within reach, before its next turn in about 70 % of the cases (bot guess)
        expected += p * Passives.ComboValue(c);
        if (direct >= target.Hp) expected += p * Rules.KillBonus;
        return expected;
    }

    /// <summary>Resolves one attack. If the target has Iron Counter armed it then makes a basic attack against the attacker (the first enemy that attacks it),
    /// when the attacker is within its reach; the reaction itself cannot trigger another one.</summary>
    private bool Resolve(Combatant self, AttackDefinition atk, Combatant target, bool reaction = false)
    {
        int dealt0 = self.DamageDealt;
        bool hit = ResolveRoll(self, atk, target);
        if (Diagnostics.Tracks(self))
        {
            Diagnostics.Add($"attack {atk.Id}: rolls");
            if (hit) Diagnostics.Add($"attack {atk.Id}: hits");
            Diagnostics.Add($"attack {atk.Id}: damage", self.DamageDealt - dealt0);
        }
        if (!reaction && target.CounterArmed)
        {
            target.DisarmCounter();   // fires once: a declined counter is gone too
            if (target.Alive && !target.LosesTurn && self.Alive && BasicAttackOf(target) is { } basic && InReach(target, basic, self)
                && target.OfferReaction(IronCounterId))
                Resolve(target, basic, self, reaction: true);
        }
        return hit;
    }

    private bool ResolveRoll(Combatant self, AttackDefinition atk, Combatant target)
    {
        int roll = _rng.Next(1, 21);
        var ctx = new AttackContext(self, target, atk, self.Pos.DistanceTo(target.Pos));
        bool hit = roll == 20 || (roll != 1 && roll + Combatant.AttackRoll(ctx) >= Combatant.DefenseValue(ctx));
        bool deflected = false;
        Note("attack", self.Index, target.Index, atk.Id, roll);
        if (hit && roll != 20 && Passives.TryDeflect(ctx, Combatant.AttackRoll(ctx) + roll - Combatant.DefenseValue(ctx))) { hit = false; deflected = true; }
        if (_recording) EmitRoll(ctx, roll, hit, deflected);
        if (!hit) { Passives.OnMiss(ctx); return false; }
        target.NoteHit(self);
        int extra = Passives.Damage(ctx, consume: true);
        foreach (var r in atk.Results)
        {
            if (r.Kind == ResultKind.Damage)
            {
                int hitDamage = r.Value + extra;
                var parts = _recording ? new List<Part> { new("hit", r.Value) } : null;
                if (extra != 0) parts?.Add(new Part("package", extra));
                if (roll == 20 && self.Config.CritMultiplier > 1)   // a natural 20: the hit's damage is multiplied (rolled before Weakened and resist)
                {
                    parts?.Add(new Part("critical", hitDamage * (self.Config.CritMultiplier - 1)));
                    hitDamage *= self.Config.CritMultiplier;
                }
                if (self.HasStatus(Status.Weakened)) { parts?.Add(new Part(nameof(Status.Weakened), hitDamage / 2 - hitDamage)); hitDamage /= 2; }
                int dmg = Math.Max(0, hitDamage - target.DamageReduction);
                int hpBefore = target.Hp;
                int applied = Passives.ReduceHit(target, dmg);
                target.TakeDamage(applied, self);
                if (_recording) Emit(new DamageDealt(self.Index, target.Index, atk.Id, parts!, hitDamage - applied, Math.Max(0, hpBefore - target.Hp), target.Hp));
                extra = 0; // the package is added once, to the attack's damage
            }
            else if (r.Kind == ResultKind.Status) target.ApplyStatus(Enum.Parse<Status>(r.DamageKind!), self, atk.Usage == AttackUsage.AtWill, brief: r.EndOn == "EndOfNextTurn", savePenalty: r.Value);
            else target.ApplyOngoing(r.DamageKind ?? "", r.Value + Passives.OngoingBonus(self), self, atk.Usage == AttackUsage.AtWill, brief: r.EndOn == "EndOfNextTurn");
            if (!target.Alive) break;
        }
        if (atk.Forced is { } forced && target.Alive) ForceMove(self, target, forced);
        return true;
    }

    // ---------------------------------------------------------------- forced movement (push, pull, slide)

    /// <summary>Moves a hit target up to the rune's distance (it may be moved less, or not at all), around walls (rubble costs 2), not through its enemies, not onto a creature.
    /// Push only to squares farther from the attacker than now, pull only nearer. The bot moves the target only where it gains something: a square from which the target
    /// cannot reach any of the attacker's side next turn (its walk is longer than its speed plus its reach or range) is worth 10, every hero that can attack the target
    /// there without moving is worth 1, and the target stays put unless a square is better than where it stands. This is all a sim without terrain effects can value.</summary>
    private void ForceMove(Combatant by, Combatant target, ForcedMove fm)
    {
        var foes = target.Foes().ToArray();
        var field = GraphMoves ? _map.DistanceField(foes.Select(f => f.Pos), Diag()) : null;
        int Walk(Pos p) => field is null ? foes.Min(f => p.DistanceTo(f.Pos)) : field[_map.Index(p)];
        int Away(Pos p) => p.DistanceTo(by.Pos);
        int now = Away(target.Pos);
        int targetReach = BasicAttackOf(target) is { } tb ? (tb.Kind == AttackKind.Melee ? target.Def.Reach : tb.Range ?? 1) : 1;

        double Value(Pos p)
        {
            double v = Walk(p) > target.Speed + targetReach ? 10 : 0;
            foreach (var h in foes)
                if (BasicAttackOf(h) is { } hb && p.DistanceTo(h.Pos) <= (hb.Kind == AttackKind.Melee ? h.Def.Reach : hb.Range ?? 1) && _map.HasLos(h.Pos, p)) v += 1;
            return v;
        }

        var best = target.Pos;
        double bestValue = Value(best);
        foreach (var p in ShiftSquares(target, fm.Distance))
        {
            if (fm.Kind == ForcedKind.Push && Away(p) <= now) continue;
            if (fm.Kind == ForcedKind.Pull && Away(p) >= now) continue;
            double v = Value(p);
            if (v > bestValue) { bestValue = v; best = p; }
        }
        if (best != target.Pos)
        {
            var was = target.Pos;
            target.Pos = best;
            if (_recording) Emit(new UnitMoved(target.Index, PathForEvent(was, best, target), 0, "forced"));
        }
    }
}
