namespace Ww.Blaze.Tools.BalanceRipper.Model;

/// <summary>
/// Builds a typical creature of a given level from <see cref="Baseline"/>.
/// <code>
/// var def = GenericCreature.AtLevel(7)
///     .Basic()
///     .Attack(AttackKind.Close, a => a.Blast(5).Encounter().WithOngoing())
///     .Build();
/// </code>
/// </summary>
public sealed class GenericCreature
{
    private readonly int _level;
    private readonly List<AttackSpec> _attacks = new();
    private string? _name;
    private int? _speed;
    private int? _reach;
    private bool _canFly;

    private GenericCreature(int level)
    {
        Baseline.CheckLevel(level);
        _level = level;
    }

    public static GenericCreature AtLevel(int level) => new(level);

    public GenericCreature Named(string name) { _name = name; return this; }
    public GenericCreature Speed(int speed, bool canFly = false) { _speed = speed; _canFly = canFly; return this; }
    public GenericCreature Reach(int reach) { _reach = reach; return this; }

    /// <summary>Basic attack: at-will, versus AC. Melee by default; Ranged takes a range (default 10).</summary>
    public GenericCreature Basic(AttackKind kind = AttackKind.Melee, Action<AttackSpec>? configure = null)
    {
        if (kind is not (AttackKind.Melee or AttackKind.Ranged))
            throw new ArgumentException("A basic attack is Melee or Ranged.", nameof(kind));
        var spec = new AttackSpec(kind, isBasic: true);
        configure?.Invoke(spec);
        _attacks.Add(spec);
        return this;
    }

    /// <summary>Non-basic attack. Defaults: Encounter use; versus Reflex for Close and Area, versus AC otherwise.</summary>
    public GenericCreature Attack(AttackKind kind, Action<AttackSpec>? configure = null)
    {
        var spec = new AttackSpec(kind, isBasic: false);
        configure?.Invoke(spec);
        _attacks.Add(spec);
        return this;
    }

    public CreatureDefinition Build()
    {
        var save = Baseline.Save(_level);
        var attacks = new List<AttackDefinition>();
        var counters = new Dictionary<(AttackKind, bool), int>();
        foreach (var spec in _attacks)
        {
            var key = (spec.Kind, spec.IsBasic);
            counters[key] = counters.GetValueOrDefault(key) + 1;
            string id = $"{(spec.IsBasic ? "basic-" : "")}{spec.Kind.ToString().ToLowerInvariant()}-{counters[key]}";
            attacks.Add(spec.Build(_level, id));
        }

        return new CreatureDefinition(
            Id: $"generic-L{_level}",
            Name: _name ?? $"Generic L{_level}",
            Level: _level,
            Cost: Baseline.Cost(_level),
            HitPoints: Baseline.HitPoints(_level),
            Defenses: new Defenses(Baseline.ArmorClass(_level), save, save, save),
            Movement: new Movement(_speed ?? Baseline.DefaultSpeed, _canFly),
            Attacks: attacks,
            Traits: _reach is null ? null : new Traits(_reach.Value));
    }
}

public sealed class AttackSpec
{
    private AttackUsage? _usage;
    private Defense? _defense;
    private int? _range;
    private CloseShape? _shape;
    private int? _radius;
    private bool _ongoing;
    private string? _ongoingKind;
    private string? _name;
    private int? _hitOffset;
    private int _bonusAdjust;
    private int _multi = 1;
    private int _shiftBefore, _shiftAfter;
    private bool _counter;
    private readonly List<Simulation.Status> _statuses = new();
    private readonly List<Simulation.AllyEffect> _ally = new();

    internal AttackSpec(AttackKind kind, bool isBasic)
    {
        Kind = kind;
        IsBasic = isBasic;
    }

    public AttackKind Kind { get; }
    public bool IsBasic { get; }

    public AttackSpec Named(string name) { _name = name; return this; }
    public AttackSpec AtWill() { _usage = AttackUsage.AtWill; return this; }
    public AttackSpec Encounter() { _usage = AttackUsage.Encounter; return this; }
    public AttackSpec Versus(Defense defense) { _defense = defense; return this; }

    /// <summary>Ranged: range in squares.</summary>
    public AttackSpec Range(int squares) { _range = squares; return this; }

    /// <summary>Close blast: a square of this size next to the attacker.</summary>
    public AttackSpec Blast(int size) { _shape = CloseShape.Blast; _range = size; return this; }

    /// <summary>Close burst: radius around the attacker.</summary>
    public AttackSpec Burst(int radius) { _shape = CloseShape.Burst; _range = radius; return this; }

    /// <summary>Area: burst of <paramref name="radius"/> centred on a square within <paramref name="within"/> of the attacker.</summary>
    public AttackSpec Area(int radius, int within) { _radius = radius; _range = within; return this; }

    /// <summary>Adds ongoing damage (level-typical value); hit damage is reduced and the bonus raised to pay for it.</summary>
    public AttackSpec WithOngoing(string? damageKind = null) { _ongoing = true; _ongoingKind = damageKind; return this; }

    /// <summary>Class-page pricing: the final hit damage as an offset from the base damage (W), replacing the automatic kind and usage
    /// adjustments. Not used together with <see cref="WithOngoing"/>, whose pricing is automatic and matches the class pages.</summary>
    public AttackSpec HitDamage(int offsetFromBase) { _hitOffset = offsetFromBase; return this; }

    /// <summary>Added to the attack bonus (class pages: attack +1, -2 and so on).</summary>
    public AttackSpec Bonus(int adjust) { _bonusAdjust = adjust; return this; }

    /// <summary>The attack adds a status on a hit (save ends). Its price is already in <see cref="HitDamage"/>; ignored with <c>--nostatuses</c>.</summary>
    public AttackSpec Status(Simulation.Status status) { _statuses.Add(status); return this; }

    /// <summary>The attack does something for the user's side when it hits (buff, heal, ally attack). Its price is already in <see cref="HitDamage"/>; ignored with <c>--nobuffs</c>.</summary>
    public AttackSpec Ally(Simulation.AllyEffectKind kind, int value, Simulation.AllyScope scope, int range = 5, double scale = 1) { _ally.Add(new Simulation.AllyEffect(kind, value, scope, range, scale)); return this; }

    /// <summary>The user shifts up to <paramref name="squares"/> before the attack (a shift does not use up the move). Its price is already in <see cref="HitDamage"/>.</summary>
    public AttackSpec ShiftBefore(int squares) { _shiftBefore = squares; return this; }

    /// <summary>The user shifts up to <paramref name="squares"/> after the attack. Its price is already in <see cref="HitDamage"/>.</summary>
    public AttackSpec ShiftAfter(int squares) { _shiftAfter = squares; return this; }

    /// <summary>Until the start of the user's next turn it makes a basic attack against the first enemy that attacks it (Iron Counter). Priced in <see cref="HitDamage"/>.</summary>
    public AttackSpec CounterAttack() { _counter = true; return this; }

    /// <summary>Multi-attack approximated as one attack with n times the damage (same expected damage, more variance).</summary>
    public AttackSpec Multi(int attacks) { _multi = attacks; return this; }

    /// <param name="baseBonus">Attack bonus before pricing, by target defense. Default: the level baseline.</param>
    /// <param name="baseDamage">Hit damage before pricing. Default: the level's basic damage.</param>
    internal AttackDefinition Build(int level, string id, Func<Defense, int>? baseBonus = null, int? baseDamage = null)
    {
        var usage = _usage ?? (IsBasic ? AttackUsage.AtWill : AttackUsage.Encounter);
        var defense = _defense ?? (Kind is AttackKind.Close or AttackKind.Area ? Defense.Reflex : Defense.ArmorClass);

        if (IsBasic && usage != AttackUsage.AtWill)
            throw new InvalidOperationException("A basic attack is at-will.");
        if (Kind != AttackKind.Close && _shape is not null)
            throw new InvalidOperationException($"Blast/Burst only apply to Close attacks, not {Kind}.");
        if (Kind != AttackKind.Area && _radius is not null)
            throw new InvalidOperationException($"Area(...) only applies to Area attacks, not {Kind}.");
        if (Kind == AttackKind.Melee && _range is not null)
            throw new InvalidOperationException("A melee attack has no range.");

        int? range = Kind switch
        {
            AttackKind.Melee => null,
            AttackKind.Ranged => _range ?? 10,
            AttackKind.Close => _range ?? 3,
            _ => _range ?? 10
        };
        CloseShape? shape = Kind == AttackKind.Close ? _shape ?? CloseShape.Blast : null;
        int? radius = Kind == AttackKind.Area ? _radius ?? 1 : null;

        int bonus = baseBonus?.Invoke(defense) ?? Baseline.AttackBonus(level, Kind, defense);
        int damage = (baseDamage ?? Baseline.BasicDamage(level))
                     + Baseline.KindDamageAdjustment(Kind)
                     + Baseline.UsageDamageAdjustment(usage);
        if (_hitOffset is not null) damage = (baseDamage ?? Baseline.BasicDamage(level)) + _hitOffset.Value;
        bonus += _bonusAdjust;

        int ongoing = 0;
        if (_ongoing)
        {
            ongoing = Baseline.OngoingDamage(level);
            damage -= Baseline.OngoingHitCost(ongoing);
            bonus += Baseline.OngoingBonusAdjustment(usage);
        }

        var results = new List<AttackResult> { new(ResultKind.Damage, Math.Max(5, damage) * _multi) };
        if (_ongoing) results.Add(new AttackResult(ResultKind.OngoingDamage, ongoing, _ongoingKind, "SavingThrow"));
        if (Simulation.Statuses.Enabled)
            foreach (var s in _statuses) results.Add(new AttackResult(ResultKind.Status, 0, s.ToString(), "SavingThrow"));

        return new AttackDefinition(
            Id: id,
            Name: _name ?? id,
            Kind: Kind,
            Usage: usage,
            AttackHit: new AttackHit(bonus, defense),
            Results: results,
            IsBasic: IsBasic,
            Range: range,
            CloseAttackKind: shape,
            AreaRadius: radius,
            Hits: _multi,
            AllyEffects: Simulation.AllyEffects.Enabled && _ally.Count > 0 ? _ally.ToArray() : null,
            ShiftBefore: _shiftBefore,
            ShiftAfter: _shiftAfter,
            CounterBasic: _counter);
    }
}
