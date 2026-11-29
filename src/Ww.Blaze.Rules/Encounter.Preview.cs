using Ww.Blaze.Content;

namespace Ww.Blaze.Rules;

/// <summary>Read-only questions about the current state (architecture 7.2, 7.3). Nothing here rolls a die or changes the fight.</summary>
public sealed partial class Encounter
{
    /// <summary>Where the current hero can walk with the speed it has left. With <paramref name="shiftForPower"/> the shift before that power is added to the budget.</summary>
    public MovePreview? PreviewMove(string? shiftForPower = null, bool dash = false)
    {
        var c = CurrentActor;
        if (c is null) return null;
        int budget = Math.Max(0, c.Speed - _turn.Walked);
        bool held = IsHeld(c);
        if (held) budget = Math.Min(budget, Math.Max(0, 1 - _turn.Walked));                            // engagement experiment: held, only a shift
        if (c.HasStatus(Status.Dazed) && _turn.Attacked && shiftForPower is null) budget = 0;          // dazed: move or attack, not both
        if (shiftForPower is not null && FindAttack(c, shiftForPower) is { ShiftBefore: > 0 } p) budget += p.ShiftBefore;
        if (_turn.PendingShift is not null && shiftForPower is null) budget = 0;
        else if (dash && !held && shiftForPower is null && DashCheck(c) == Refusal.None) budget += c.Speed;       // the standard action buys a whole speed more

        var tiles = new List<MoveTile>();
        bool Taken(Pos q) => _all.Any(o => o != c && o.Alive && o.Pos == q);
        if (GraphMoves)
        {
            var (cost, from) = _map.MoveField(c.Pos, budget, FoeBlocked(c), StopMask(c), flat: held, diag: Diag(_turn.DiagK));
            for (int i = 0; i < cost.Length; i++)
                if (cost[i] != int.MaxValue)
                    tiles.Add(new MoveTile(_map.At(i), cost[i], from[i] < 0 ? null : _map.At(from[i]), !Taken(_map.At(i))));
        }
        else
        {
            for (int dx = -budget; dx <= budget; dx++)
            for (int dy = -budget; dy <= budget; dy++)
            {
                var q = new Pos(c.Pos.X + dx, c.Pos.Y + dy);
                if (!_map.InBounds(q.X, q.Y)) continue;
                int cost = Math.Max(Math.Abs(dx), Math.Abs(dy));
                Pos? via = cost == 0 ? null : BattleMap.OpenPath(c.Pos, q) is { Count: > 1 } way ? way[^2] : c.Pos;      // the way nearest the straight line
                tiles.Add(new MoveTile(q, cost, via, cost == 0 || !Taken(q)));
            }
        }
        return new MovePreview(c.Index, budget, tiles);
    }

    /// <summary>The powers of the current hero and whether each can be used now, the walk, and the surge.</summary>
    public LegalActions? GetLegalActions()
    {
        var c = CurrentActor;
        if (c is null) return null;
        var powers = c.Def.Attacks.Select(a =>
        {
            var why = CheckPower(c, a, mastery: false);
            return new PowerState(a.Id, a.PowerId, a.Name, a.Kind, a.Usage, a.MinorAction, why == Refusal.None, why);
        }).ToArray();
        var move = PreviewMove();
        var surge = SurgeAllowed(c);
        if (surge == Refusal.None && c.Hp >= c.MaxHp) surge = Refusal.NotAllowed;
        return new LegalActions(c.Index, IsHeld(c) ? Math.Min(Math.Max(0, c.Speed - _turn.Walked), Math.Max(0, 1 - _turn.Walked)) : Math.Max(0, c.Speed - _turn.Walked), move is { Tiles.Count: > 1 }, powers, surge == Refusal.None, surge,
            c.Has(PassiveIds.SpellMastery) && !c.UsedInFight(PassiveIds.SpellMastery), DashCheck(c) == Refusal.None && c.Speed > 0);
    }

    /// <summary>Who a power of the current hero would hit, and how likely, for every target or origin it can be aimed at (or can almost be aimed at: out of sight).</summary>
    public PowerPreview? PreviewPower(string attackId, bool mastery = false)
    {
        var c = CurrentActor;
        if (c is null) return null;
        var attack = FindAttack(c, attackId);
        if (attack is null) return null;
        var why = CheckPower(c, attack, mastery);
        var shape = mastery ? Enlarged(attack) : attack;
        var foes = _all.Where(f => f.Alive && f.IsHero != c.IsHero).ToArray();
        var from = c.Pos;
        var options = new List<PowerOption>();

        Affected Describe(Combatant foe, bool los)
        {
            var ctx = new AttackContext(c, foe, attack, from.DistanceTo(foe.Pos));
            double chance = Rules.HitChance(Combatant.AttackRoll(ctx), Combatant.DefenseValue(ctx));
            int hit = 0, ongoing = 0;
            var statuses = new List<string>();
            foreach (var r in attack.Results)
                switch (r.Kind)
                {
                    case ResultKind.Damage: hit += r.Value; break;
                    case ResultKind.OngoingDamage: ongoing += r.Value + Passives.OngoingBonus(c); break;
                    case ResultKind.Status: statuses.Add(r.DamageKind!); break;
                }
            int extra = Passives.Damage(ctx, consume: false);
            int hitDamage = hit + extra;
            if (c.HasStatus(Status.Weakened)) hitDamage /= 2;
            int damage = Math.Max(0, hitDamage - foe.DamageReduction);
            return new Affected(foe.Index, los, los ? chance : 0, los ? damage : 0, los ? damage : 0, los ? ongoing : 0, statuses);
        }

        var screen = Screen(c);
        string name;
        int? radius = null;
        switch (shape.Kind)
        {
            case AttackKind.Melee:
            case AttackKind.Ranged:
            {
                name = "single";
                int range = shape.Kind == AttackKind.Melee ? c.Def.Reach : shape.Range!.Value;
                foreach (var f in foes.Where(f => from.DistanceTo(f.Pos) <= range))
                {
                    bool los = _map.HasLos(from, f.Pos, screen);
                    options.Add(new PowerOption(f.Index, null, los, [Describe(f, los)]));
                }
                break;
            }
            case AttackKind.Area:
            {
                name = "area";
                int within = shape.Range!.Value;
                radius = shape.AreaRadius!.Value;
                for (int cx = Math.Max(0, from.X - within); cx <= Math.Min(_map.Size - 1, from.X + within); cx++)
                for (int cy = Math.Max(0, from.Y - within); cy <= Math.Min(_map.Size - 1, from.Y + within); cy++)
                {
                    var center = new Pos(cx, cy);
                    if (!_map.Walkable(center) || !_map.HasLos(from, center, screen)) continue;
                    var hit = foes.Where(f => center.DistanceTo(f.Pos) <= radius)
                        .Select(f => Describe(f, _map.HasLos(center, f.Pos))).ToArray();
                    options.Add(new PowerOption(null, center, hit.Any(a => a.LineOfSight), hit));
                }
                break;
            }
            default:
                if (shape.CloseAttackKind == CloseShape.Burst)
                {
                    name = "burst";
                    int range = shape.Range!.Value;
                    var hit = foes.Where(f => from.DistanceTo(f.Pos) <= range).Select(f => Describe(f, _map.HasLos(from, f.Pos))).ToArray();
                    options.Add(new PowerOption(null, null, hit.Any(a => a.LineOfSight), hit));
                }
                else
                {
                    name = "blast";
                    int n = shape.Range!.Value;
                    for (int x0 = from.X - n; x0 <= from.X + 1; x0++)
                    for (int y0 = from.Y - n; y0 <= from.Y + 1; y0++)
                    {
                        int ddx = Math.Max(Math.Max(x0 - from.X, 0), from.X - (x0 + n - 1));
                        int ddy = Math.Max(Math.Max(y0 - from.Y, 0), from.Y - (y0 + n - 1));
                        if (Math.Max(ddx, ddy) != 1) continue;
                        var hit = foes.Where(f => f.Pos.X >= x0 && f.Pos.X < x0 + n && f.Pos.Y >= y0 && f.Pos.Y < y0 + n)
                            .Select(f => Describe(f, _map.HasLos(from, f.Pos))).ToArray();
                        options.Add(new PowerOption(null, new Pos(x0, y0), hit.Any(a => a.LineOfSight), hit));
                    }
                }
                break;
        }
        int reach = shape.Kind == AttackKind.Melee ? c.Def.Reach : shape.Range ?? 0;
        return new PowerPreview(attack.Id, attack.PowerId, name, why == Refusal.None, why, reach, radius, mastery, options);
    }

    /// <summary>
    /// Where the current hero can walk, with the speed left, to use a power on <paramref name="at"/> (a creature's square for a single attack, the aimed square for an area power):
    /// the squares he may stop on that are in range of it with a line of sight. <see cref="ApproachPreview.InRange"/> when he can already do it where he stands. Close powers (burst, blast) are asked about a creature's square: it must be inside the burst, or within the blast's size, from where he stops. Null for an unknown power.
    /// <see cref="ApproachPreview.Short"/> says how many squares of range are missing from the best square he can reach when there is none.
    /// </summary>
    public ApproachPreview? PreviewApproach(string attackId, Pos at)
    {
        var c = CurrentActor;
        if (c is null || FindAttack(c, attackId) is not { } attack) return null;
        bool single = attack.Kind is AttackKind.Melee or AttackKind.Ranged;
        bool close = attack.Kind == AttackKind.Close;      // a burst round the hero or a blast beside him: the creature must be inside it from where he stands
        if (!single && !close && attack.Kind != AttackKind.Area) return null;
        int range = attack.Kind == AttackKind.Melee ? c.Def.Reach : attack.Range ?? 0;
        bool blast = close && attack.CloseAttackKind != CloseShape.Burst;
        var screen = Screen(c);
        // a blast starts next to the hero, so a creature on his own square or beyond its size is out of it
        bool Fits(Pos from) => from.DistanceTo(at) <= range && (!blast || from != at) && _map.HasLos(from, at, screen);

        var move = PreviewMove();
        int budget = move?.Budget ?? 0;
        var tiles = new List<MoveTile>();
        int best = int.MaxValue;
        foreach (var t in move?.Tiles ?? [])
        {
            if (!t.CanStop) continue;
            best = Math.Min(best, Math.Max(0, t.Pos.DistanceTo(at) - range));
            if (Fits(t.Pos)) tiles.Add(t);
        }
        bool inRange = Fits(c.Pos);
        return new ApproachPreview(attack.Id, at, range, inRange, inRange || tiles.Count > 0 ? 0 : best == int.MaxValue ? Math.Max(0, c.Pos.DistanceTo(at) - range) : best, budget, tiles);
    }

    /// <summary>The squares each aura on the field reaches and who stands in them. The aura's reach is a number of squares in every direction; walls do not stop it.</summary>
    public IReadOnlyList<AuraZone> GetAuraZones()
    {
        var zones = new List<AuraZone>();
        if (!_config.AurasEnabled) return zones;
        foreach (var bearer in _all)
        {
            if (!bearer.Alive || bearer.Def.Aura is not { } aura || AuraEngine.Effect(aura.Name, bearer) is null) continue;
            int radius = AuraEngine.Radius(_config, bearer.Def.Level);
            var tiles = new List<Pos>();
            for (int x = Math.Max(0, bearer.Pos.X - radius); x <= Math.Min(_map.Size - 1, bearer.Pos.X + radius); x++)
            for (int y = Math.Max(0, bearer.Pos.Y - radius); y <= Math.Min(_map.Size - 1, bearer.Pos.Y + radius); y++)
                if (_map.Walkable(new Pos(x, y))) tiles.Add(new Pos(x, y));
            var covered = _all.Where(t => t.Alive && (aura.Side == AuraSide.Ally ? t.IsHero == bearer.IsHero : t.IsHero != bearer.IsHero)
                                         && bearer.Pos.DistanceTo(t.Pos) <= radius).Select(t => t.Index).ToArray();
            zones.Add(new AuraZone(bearer.Index, aura.Name, aura.Side, radius, tiles, covered));
        }
        return zones;
    }

    /// <summary>Why the current hero cannot use this attack now (None = it can), apart from the target.</summary>
    private Refusal CheckPower(Combatant c, AttackDefinition attack, bool mastery)
    {
        if (!c.CanUse(attack)) return Refusal.PowerUsed;
        if (SlotUsed(attack)) return Refusal.ActionSpent;
        if (_turn.PendingShift is not null && _turn.PendingShift != attack.Id) return Refusal.NotAllowed;
        if (c.HasStatus(Status.Dazed) && _turn.Moved && _turn.PendingShift is null) return Refusal.Dazed;
        if (mastery && !(c.Has(PassiveIds.SpellMastery) && !c.UsedInFight(PassiveIds.SpellMastery) && attack.Kind is AttackKind.Close or AttackKind.Area)) return Refusal.NotAllowed;
        return Refusal.None;
    }
}
