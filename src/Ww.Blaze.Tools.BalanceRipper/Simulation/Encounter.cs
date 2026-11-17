using Ww.Blaze.Tools.BalanceRipper.Model;

namespace Ww.Blaze.Tools.BalanceRipper.Simulation;

public enum Outcome { HeroesWin, EnemiesWin, Draw }

public sealed record FightResult(Outcome Outcome, int Rounds, IReadOnlyList<Combatant> Combatants);

/// <summary>
/// One fight on an empty 16x16 grid (no LOS, no obstacles). Heroes start in the first column,
/// enemies in the last one. Every creature gets 1 move (up to speed, Chebyshev) and 1 attack per turn.
/// </summary>
public sealed class Encounter
{
    private readonly Random _rng;
    private readonly List<Combatant> _all = new();

    /// <summary>Called before every turn (positions and who is alive change): sets the combatants' modifiers, e.g. from auras.
    /// Null = no modifiers at all, the pre-race behavior.</summary>
    public Action<IReadOnlyList<Combatant>>? RefreshModifiers { get; set; }

    /// <param name="heroHp">Optional starting hit points per hero (dungeon runs carry damage between fights; 0 = down).</param>
    public Encounter(IReadOnlyList<CreatureDefinition> heroes, IReadOnlyList<CreatureDefinition> enemies, Random rng,
        IReadOnlyList<int>? heroHp = null)
    {
        _rng = rng;
        Place(heroes, isHero: true, column: 0, heroHp);
        Place(enemies, isHero: false, column: Rules.GridSize - 1, null);
        if (_all.Any(c => c.Def.Aura is not null)) RefreshModifiers = AuraEngine.Refresh;
    }

    private void Place(IReadOnlyList<CreatureDefinition> defs, bool isHero, int column, IReadOnlyList<int>? startHp)
    {
        for (int i = 0; i < defs.Count; i++)
        {
            int row = (i + 1) * Rules.GridSize / (defs.Count + 1); // spread evenly over the column
            _all.Add(new Combatant(defs[i], isHero, new Pos(column, row), startHp?[i]));
        }
    }

    public FightResult Run()
    {
        foreach (var c in _all) c.Initiative = _rng.Next(1, 21) * 100 + _rng.Next(0, 100); // d20, random tiebreak
        var order = _all.OrderByDescending(c => c.Initiative).ToArray();

        int round = 0;
        while (round < Rules.MaxRounds)
        {
            round++;
            foreach (var c in order)
            {
                if (!c.Alive) continue;
                RefreshModifiers?.Invoke(_all);
                c.ApplyStartOfTurnEffects();
                if (c.Alive) c.TickOngoing();
                if (c.Alive) TakeTurn(c);
                if (c.Alive) c.SaveAgainstOngoing(_rng);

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

        for (int dx = -speed; dx <= speed; dx++)
        for (int dy = -speed; dy <= speed; dy++)
        {
            var dest = new Pos(self.Pos.X + dx, self.Pos.Y + dy);
            if (dest.X < 0 || dest.Y < 0 || dest.X >= Rules.GridSize || dest.Y >= Rules.GridSize) continue;
            if (dx != 0 || dy != 0)
            {
                bool occupied = false;
                foreach (var o in _all)
                    if (o != self && o.Alive && o.Pos == dest) { occupied = true; break; }
                if (occupied) continue;
            }

            int nearest = int.MaxValue;
            foreach (var f in foes) nearest = Math.Min(nearest, dest.DistanceTo(f.Pos));

            double score = -nearest; // no attack possible from here: just get closer
            int atk = -1, mask = 0;

            for (int a = 0; a < attacks.Length; a++)
            {
                var (s, m) = BestTargets(attacks[a], self.Def.Reach, dest, foes, value, a);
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
        for (int f = 0; f < foes.Length; f++)
            if ((bestMask & (1 << f)) != 0) Resolve(self, attack, foes[f]);
    }

    /// <summary>Best target set (bitmask over foes) and its summed value for an attack used from <paramref name="from"/>.</summary>
    private static (double Score, int Mask) BestTargets(AttackDefinition atk, int reach, Pos from, Combatant[] foes, double[,] value, int a)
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
                    if (from.DistanceTo(foes[f].Pos) <= range && value[a, f] > best) { best = value[a, f]; mask = 1 << f; }
                return mask == 0 ? (0, 0) : (best, mask);
            }
            case AttackKind.Area:
                return BestArea(atk, from, foes, value, a);
            default:
                return atk.CloseAttackKind == CloseShape.Burst ? BestBurst(atk, from, foes, value, a) : BestBlast(atk, from, foes, value, a);
        }
    }

    /// <summary>Area: a burst of radius <c>AreaRadius</c> centred on any square within <c>Range</c> of the attacker.</summary>
    private static (double, int) BestArea(AttackDefinition atk, Pos from, Combatant[] foes, double[,] value, int a)
    {
        int within = atk.Range!.Value, radius = atk.AreaRadius!.Value;
        double bestSum = 0; int bestMask = 0;
        for (int cx = Math.Max(0, from.X - within); cx <= Math.Min(Rules.GridSize - 1, from.X + within); cx++)
        for (int cy = Math.Max(0, from.Y - within); cy <= Math.Min(Rules.GridSize - 1, from.Y + within); cy++)
        {
            var center = new Pos(cx, cy);
            double sum = 0; int mask = 0;
            for (int f = 0; f < foes.Length; f++)
                if (center.DistanceTo(foes[f].Pos) <= radius) { sum += value[a, f]; mask |= 1 << f; }
            if (mask != 0 && sum > bestSum) { bestSum = sum; bestMask = mask; }
        }
        return (bestSum, bestMask);
    }

    private static (double, int) BestBurst(AttackDefinition atk, Pos from, Combatant[] foes, double[,] value, int a)
    {
        int range = atk.Range!.Value;
        double sum = 0; int mask = 0;
        for (int f = 0; f < foes.Length; f++)
            if (from.DistanceTo(foes[f].Pos) <= range) { sum += value[a, f]; mask |= 1 << f; }
        return (sum, mask);
    }

    private static (double, int) BestBlast(AttackDefinition atk, Pos from, Combatant[] foes, double[,] value, int a)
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
                if (p.X >= x0 && p.X < x0 + n && p.Y >= y0 && p.Y < y0 + n) { sum += value[a, f]; mask |= 1 << f; }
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
            if (r.Kind == ResultKind.Damage) direct += r.Value;
            else ongoing += Math.Max(0, r.Value - target.OngoingValue(r.DamageKind ?? "")) * Rules.OngoingTicks;
        }
        double expected = Math.Min(p * (direct + ongoing), target.Hp);
        if (direct >= target.Hp) expected += p * Rules.KillBonus;
        return expected;
    }

    private void Resolve(Combatant self, AttackDefinition atk, Combatant target)
    {
        int roll = _rng.Next(1, 21);
        var ctx = new AttackContext(self, target, atk, self.Pos.DistanceTo(target.Pos));
        bool hit = roll == 20 || (roll != 1 && roll + Combatant.AttackRoll(ctx) >= Combatant.DefenseValue(ctx));
        if (!hit) return;
        foreach (var r in atk.Results)
        {
            if (r.Kind == ResultKind.Damage) target.TakeDamage(Math.Max(0, r.Value - target.DamageReduction), self);
            else target.ApplyOngoing(r.DamageKind ?? "", r.Value, self);
            if (!target.Alive) break;
        }
    }
}
