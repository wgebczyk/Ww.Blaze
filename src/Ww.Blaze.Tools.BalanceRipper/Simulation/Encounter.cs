using Ww.Blaze.Tools.BalanceRipper.Model;

namespace Ww.Blaze.Tools.BalanceRipper.Simulation;

public enum Outcome { HeroesWin, EnemiesWin, Draw }

public sealed record FightResult(Outcome Outcome, int Rounds, IReadOnlyList<Combatant> Combatants);

/// <summary>
/// One fight on a <see cref="BattleMap"/>. Rooms mode (default): a random layout with walls, rubble and line of sight; heroes enter on the
/// west side, enemies start on random open squares of the east half. Empty mode (<c>--map empty</c>): the legacy empty grid, heroes in the
/// first column, enemies in the last, no line of sight rules. Every creature gets 1 move (up to speed) and 1 attack per turn.
/// </summary>
public sealed class Encounter
{
    private readonly Random _rng;
    private readonly BattleMap _map;
    private readonly List<Combatant> _all = new();
    private readonly FightClock _clock = new();

    /// <summary>Called before every turn (positions and who is alive change): sets the combatants' modifiers, e.g. from auras.
    /// Null = no modifiers at all, the pre-race behavior.</summary>
    public Action<IReadOnlyList<Combatant>>? RefreshModifiers { get; set; }

    /// <param name="heroHp">Optional starting hit points per hero (dungeon runs carry damage between fights; 0 = down).</param>
    public Encounter(IReadOnlyList<CreatureDefinition> heroes, IReadOnlyList<CreatureDefinition> enemies, Random rng,
        IReadOnlyList<int>? heroHp = null)
    {
        _rng = rng;
        _map = BattleMap.Pick(rng);
        if (_map.HasObstacles)
        {
            Place(heroes, isHero: true, Shuffled(_map.HeroSpawns(heroes.Count)), heroHp);
            Place(enemies, isHero: false, Shuffled(_map.EnemySpawns()), null);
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
            _all.Add(new Combatant(defs[i], isHero, squares[i], startHp?[i]) { Field = _all, Clock = _clock });
    }

    public FightResult Run()
    {
        foreach (var c in _all) c.Initiative = _rng.Next(1, 21) * 100 + _rng.Next(0, 100); // d20, random tiebreak
        var order = _all.OrderByDescending(c => c.Initiative).ToArray();

        int round = 0;
        while (round < Rules.MaxRounds)
        {
            round++;
            _clock.Round = round;
            foreach (var c in order)
            {
                if (!c.Alive) continue;
                _clock.Seq++;
                RefreshModifiers?.Invoke(_all);
                c.ApplyStartOfTurnEffects();
                if (c.Alive) c.TickOngoing();
                if (c.Alive && !c.LosesTurn) TakeTurn(c);
                c.LastTurnSeq = _clock.Seq;
                if (c.Alive) c.EndTurn();
                if (c.Alive) { c.SaveAgainstOngoing(_rng); c.SaveAgainstStatuses(_rng); }

                var outcome = Check();
                if (outcome is not null) return new FightResult(outcome.Value, round, _all);
            }
        }
        return new FightResult(Outcome.Draw, round, _all);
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

    private void TakeTurn(Combatant self)
    {
        var foes = _all.Where(c => c.Alive && c.IsHero != self.IsHero).ToArray();
        if (foes.Length == 0) return;

        var attacks = self.Def.Attacks.Where(self.CanUse).ToArray();

        // value[a, f] = expected value of attack a on foe f (independent of where we stand)
        var value = new double[attacks.Length, foes.Length];
        for (int a = 0; a < attacks.Length; a++)
            for (int f = 0; f < foes.Length; f++)
                value[a, f] = ExpectedValue(new AttackContext(self, foes[f], attacks[a], self.Pos.DistanceTo(foes[f].Pos)));

        int speed = self.Speed;
        double bestScore = double.NegativeInfinity;
        Pos bestDest = self.Pos;
        int bestAttack = -1;
        int bestMask = 0;
        bool dazed = self.HasStatus(Status.Dazed);

        // rooms: walking cost to every square within speed (walls, rubble, living enemies in the way) and the walking distance to the enemy
        int[]? costs = null, toFoe = null;
        if (_map.HasObstacles)
        {
            var blocked = new bool[_map.Size * _map.Size];
            foreach (var f in foes) blocked[_map.Index(f.Pos)] = true;
            costs = _map.MoveCosts(self.Pos, speed, blocked);
            toFoe = _map.DistanceField(foes.Select(f => f.Pos));
        }

        for (int dx = -speed; dx <= speed; dx++)
        for (int dy = -speed; dy <= speed; dy++)
        {
            var dest = new Pos(self.Pos.X + dx, self.Pos.Y + dy);
            if (!_map.InBounds(dest.X, dest.Y)) continue;
            if (costs is not null && costs[_map.Index(dest)] == int.MaxValue) continue;
            if (dx != 0 || dy != 0)
            {
                bool occupied = false;
                foreach (var o in _all)
                    if (o != self && o.Alive && o.Pos == dest) { occupied = true; break; }
                if (occupied) continue;
            }

            int nearest = int.MaxValue;
            foreach (var f in foes) nearest = Math.Min(nearest, dest.DistanceTo(f.Pos));

            // no attack possible from here: just get closer (by walking distance around walls, in rooms)
            double score = toFoe is null ? -nearest : -toFoe[_map.Index(dest)];
            int atk = -1, mask = 0;
            bool dazedMove = dazed && (dx != 0 || dy != 0); // dazed: move or attack, not both

            for (int a = 0; a < attacks.Length && !dazedMove; a++)
            {
                var (s, m) = BestTargets(_map, attacks[a], self.Def.Reach, dest, foes, value, a);
                if (m == 0) continue;
                double tie = attacks[a].Kind == AttackKind.Ranged
                    ? 0.01 * nearest                                   // ranged: kite, keep distance
                    : -0.001 * dest.DistanceTo(self.Pos);              // others: don't walk more than needed
                // any attack scores > 0 and beats "no attack" (score <= 0); among attacks take the best
                if (atk < 0 || s + tie > score) { score = s + tie; atk = a; mask = m; }
            }

            score -= AuraEngine.FormationPenalty(self, dest, _all);

            if (score > bestScore)
            {
                bestScore = score; bestDest = dest; bestAttack = atk; bestMask = mask;
            }
        }

        self.Pos = bestDest;
        if (bestAttack < 0) return;

        var attack = attacks[bestAttack];
        self.MarkUsed(attack);
        Combatant? firstHit = null;
        for (int f = 0; f < foes.Length; f++)
            if ((bestMask & (1 << f)) != 0 && Resolve(self, attack, foes[f])) firstHit ??= foes[f];
        if (firstHit is not null && attack.AllyEffects is not null) ApplyAllyEffects(self, attack, firstHit);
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

    private static int HealOf(AllyEffect e, Combatant user) => e.Value > 0 ? e.Value : Passives.HealAmount(user.Def.Level);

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
                    case AllyEffectKind.Heal: t.Heal(HealOf(e, self)); break;
                    case AllyEffectKind.BasicAttack:
                        if (foe.Alive && BasicAttackOf(t) is { } basic) Resolve(t, basic, foe);
                        break;
                    default:
                        // Lasting Refrain: a Bard's attack and defense bonuses last one more round
                        bool bonus = e.Kind != AllyEffectKind.Resist;
                        t.AddBuff(e.Kind, e.Value, bonus && self.Has(Passives.LastingRefrain) ? 2 : 1, self);
                        break;
                }
        }
    }

    /// <summary>Best target set (bitmask over foes) and its summed value for an attack used from <paramref name="from"/>.</summary>
    private static (double Score, int Mask) BestTargets(BattleMap map, AttackDefinition atk, int reach, Pos from, Combatant[] foes, double[,] value, int a)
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
                    if (from.DistanceTo(foes[f].Pos) <= range && value[a, f] > best && map.HasLos(from, foes[f].Pos)) { best = value[a, f]; mask = 1 << f; }
                return mask == 0 ? (0, 0) : (best, mask);
            }
            case AttackKind.Area:
                return BestArea(map, atk, from, foes, value, a);
            default:
                return atk.CloseAttackKind == CloseShape.Burst ? BestBurst(map, atk, from, foes, value, a) : BestBlast(map, atk, from, foes, value, a);
        }
    }

    /// <summary>Area: a burst of radius <c>AreaRadius</c> centred on any open square within <c>Range</c> that the attacker can see;
    /// it hits the enemies in the radius that the centre can see.</summary>
    private static (double, int) BestArea(BattleMap map, AttackDefinition atk, Pos from, Combatant[] foes, double[,] value, int a)
    {
        int within = atk.Range!.Value, radius = atk.AreaRadius!.Value;
        double bestSum = 0; int bestMask = 0;
        for (int cx = Math.Max(0, from.X - within); cx <= Math.Min(map.Size - 1, from.X + within); cx++)
        for (int cy = Math.Max(0, from.Y - within); cy <= Math.Min(map.Size - 1, from.Y + within); cy++)
        {
            var center = new Pos(cx, cy);
            if (!map.Walkable(center) || !map.HasLos(from, center)) continue;
            double sum = 0; int mask = 0;
            for (int f = 0; f < foes.Length; f++)
                if (center.DistanceTo(foes[f].Pos) <= radius && map.HasLos(center, foes[f].Pos)) { sum += value[a, f]; mask |= 1 << f; }
            if (mask != 0 && sum > bestSum) { bestSum = sum; bestMask = mask; }
        }
        return (bestSum, bestMask);
    }

    private static (double, int) BestBurst(BattleMap map, AttackDefinition atk, Pos from, Combatant[] foes, double[,] value, int a)
    {
        int range = atk.Range!.Value;
        double sum = 0; int mask = 0;
        for (int f = 0; f < foes.Length; f++)
            if (from.DistanceTo(foes[f].Pos) <= range && map.HasLos(from, foes[f].Pos)) { sum += value[a, f]; mask |= 1 << f; }
        return (sum, mask);
    }

    private static (double, int) BestBlast(BattleMap map, AttackDefinition atk, Pos from, Combatant[] foes, double[,] value, int a)
    {
        int n = atk.Range!.Value;
        double bestSum = 0; int bestMask = 0;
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
            if (mask != 0 && sum > bestSum) { bestSum = sum; bestMask = mask; }
        }
        return (bestSum, bestMask);
    }

    /// <summary>Value of an attack for the bot. Distance-dependent modifiers are judged from where the attacker stands now,
    /// not from the square it will move to (an approximation; the roll in <see cref="Resolve"/> uses the real distance).</summary>
    private static double ExpectedValue(AttackContext c)
    {
        var (atk, target) = (c.Attack, c.Target);
        double p = Rules.HitChance(Combatant.AttackRoll(c), Combatant.DefenseValue(c));
        double direct = 0, ongoing = 0;
        foreach (var r in atk.Results)
        {
            if (r.Kind == ResultKind.Damage) direct += r.Value + Passives.Damage(c, consume: false);
            else ongoing += Math.Max(0, r.Value - target.OngoingValue(r.DamageKind ?? "")) * Rules.OngoingTicks;
        }
        double expected = Math.Min(p * (direct + ongoing), target.Hp);
        foreach (var r in atk.Results)
            if (r.Kind == ResultKind.Status && Enum.Parse<Status>(r.DamageKind!) is var s && !target.HasStatus(s)) expected += p * Statuses.Price(s);
        expected += p * AllyValue(c);
        expected += p * Passives.ComboValue(c);
        if (direct >= target.Hp) expected += p * Rules.KillBonus;
        return expected;
    }

    private bool Resolve(Combatant self, AttackDefinition atk, Combatant target)
    {
        int roll = _rng.Next(1, 21);
        var ctx = new AttackContext(self, target, atk, self.Pos.DistanceTo(target.Pos));
        bool hit = roll == 20 || (roll != 1 && roll + Combatant.AttackRoll(ctx) >= Combatant.DefenseValue(ctx));
        if (hit && roll != 20 && Passives.TryDeflect(ctx, Combatant.AttackRoll(ctx) + roll - Combatant.DefenseValue(ctx))) hit = false;
        if (!hit) { Passives.OnMiss(ctx); return false; }
        target.NoteHit(self);
        int extra = Passives.Damage(ctx, consume: true);
        foreach (var r in atk.Results)
        {
            if (r.Kind == ResultKind.Damage)
            {
                int hitDamage = r.Value + extra;
                if (self.HasStatus(Status.Weakened)) hitDamage /= 2;
                int dmg = Math.Max(0, hitDamage - target.DamageReduction);
                target.TakeDamage(Passives.ReduceHit(target, dmg), self);
                extra = 0; // the package is added once, to the attack's damage
            }
            else if (r.Kind == ResultKind.Status) target.ApplyStatus(Enum.Parse<Status>(r.DamageKind!), self, atk.Usage == AttackUsage.AtWill);
            else target.ApplyOngoing(r.DamageKind ?? "", r.Value + Passives.OngoingBonus(self), self, atk.Usage == AttackUsage.AtWill);
            if (!target.Alive) break;
        }
        return true;
    }
}
