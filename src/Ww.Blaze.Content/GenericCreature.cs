namespace Ww.Blaze.Content;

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
    private (Defense Strong, Defense Weak, int Step)? _profile;

    private readonly RulesConfig _config;

    private GenericCreature(int level, RulesConfig config)
    {
        _config = config;
        Baseline.CheckCreatureLevel(level);
        _level = level;
    }

    public static GenericCreature AtLevel(int level, RulesConfig config) => new(level, config);

    public GenericCreature Named(string name) { _name = name; return this; }
    public GenericCreature Speed(int speed, bool canFly = false) { _speed = speed; _canFly = canFly; return this; }
    public GenericCreature Reach(int reach) { _reach = reach; return this; }

    /// <summary>A defense profile: one defense <paramref name="step"/> above the baseline and one below it, so that aiming at the weak one is worth a choice (the others stay at the baseline).</summary>
    public GenericCreature Profile(Defense strong, Defense weak, int step = 3)
    {
        if (strong == weak) throw new ArgumentException("The strong and the weak defense differ.", nameof(weak));
        _profile = (strong, weak, step);
        return this;
    }

    /// <summary>Basic attack: at-will, versus AC. Melee by default; Ranged takes a range (default 10).</summary>
    public GenericCreature Basic(AttackKind kind = AttackKind.Melee, Action<AttackSpec>? configure = null)
    {
        if (kind is not (AttackKind.Melee or AttackKind.Ranged))
            throw new ArgumentException("A basic attack is Melee or Ranged.", nameof(kind));
        var spec = new AttackSpec(kind, isBasic: true, _config);
        configure?.Invoke(spec);
        _attacks.Add(spec);
        return this;
    }

    /// <summary>Non-basic attack. Defaults: Encounter use; versus Reflex for Close and Area, versus AC otherwise.</summary>
    public GenericCreature Attack(AttackKind kind, Action<AttackSpec>? configure = null)
    {
        var spec = new AttackSpec(kind, isBasic: false, _config);
        configure?.Invoke(spec);
        _attacks.Add(spec);
        return this;
    }

    private Defenses Shaped(int ac, int save)
    {
        int Of(Defense d, int baseline) => baseline + (_profile is not { } p ? 0 : d == p.Strong ? p.Step : d == p.Weak ? -p.Step : 0);
        return new Defenses(Of(Defense.ArmorClass, ac), Of(Defense.Fortitude, save), Of(Defense.Reflex, save), Of(Defense.Will, save));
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
            Defenses: Shaped(Baseline.ArmorClass(_level), save),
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
    private bool _counter, _minor;
    private int _runeHit, _runeBonus;
    private (int Value, int Hit, int Bonus)? _runeOngoing;
    private readonly List<(Status Status, int SavePenalty)> _statuses = new();
    private readonly List<AllyEffect> _ally = new();

    internal AttackSpec(AttackKind kind, bool isBasic, RulesConfig config)
    {
        Config = config;
        Kind = kind;
        IsBasic = isBasic;
    }

    /// <summary>The rules config the attack is built under (power lambdas read their experiment switches from it).</summary>
    public RulesConfig Config { get; }

    public AttackKind Kind { get; }
    public bool IsBasic { get; }

    /// <summary>Stable id of the class power this attack was built from (<c>class.power-name</c>); null for basic attacks and ad-hoc attacks.</summary>
    public string? PowerId { get; set; }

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
    /// <param name="savePenalty">Penalty on the target's saving throw against this status (a tier III status rune); carried in the result's value.</param>
    public AttackSpec Status(Status status, int savePenalty = 0) { _statuses.Add((status, savePenalty)); return this; }

    /// <summary>The attack does something for the user's side when it hits (buff, heal, ally attack). Its price is already in <see cref="HitDamage"/>; ignored with <c>--nobuffs</c>.</summary>
    public AttackSpec Ally(AllyEffectKind kind, int value, AllyScope scope, int range = 5, double scale = 1) { _ally.Add(new AllyEffect(kind, value, scope, range, scale)); return this; }

    /// <summary>The user shifts up to <paramref name="squares"/> before the attack (a shift does not use up the move). Its price is already in <see cref="HitDamage"/>.</summary>
    public AttackSpec ShiftBefore(int squares) { _shiftBefore = squares; return this; }

    /// <summary>The user shifts up to <paramref name="squares"/> after the attack. Its price is already in <see cref="HitDamage"/>.</summary>
    public AttackSpec ShiftAfter(int squares) { _shiftAfter = squares; return this; }

    /// <summary>Until the start of the user's next turn it makes a basic attack against the first enemy that attacks it (Iron Counter). Priced in <see cref="HitDamage"/>.</summary>
    /// <summary>Minor action (powers-and-runes.md 3.1 usage rune): an encounter power used in addition to the standard action of the turn, without moving.</summary>
    public AttackSpec Minor() { _minor = true; return this; }
    public AttackSpec CounterAttack() { _counter = true; return this; }

    /// <summary>Multi-attack approximated as one attack with n times the damage (same expected damage, more variance).</summary>
    public AttackSpec Multi(int attacks) { _multi = attacks; return this; }

    // ---- shape runes (powers-and-runes.md 3): the rune's hit cost and bonus adjustment are applied to the power it sits in ----

    private ForcedMove? _forced;
    private bool _floorHit;
    private bool _ongoingBrief;

    /// <summary>The ongoing damage of this attack ends at the end of the target's next turn with no save (one tick).</summary>
    public AttackSpec BriefOngoing() { _ongoingBrief = true; return this; }

    /// <summary>The power's hit damage is the floor of 5 (the price of the Stunned rune, powers-and-runes.md 8.4).</summary>
    public AttackSpec FloorHit() { _floorHit = true; return this; }
    private readonly List<Status> _briefStatuses = new();

    /// <summary>The attack adds a status on a hit that ends at the end of the target's next turn, with no save (a one-turn Stun).</summary>
    public AttackSpec StatusBrief(Status status) { _briefStatuses.Add(status); return this; }

    /// <summary>Movement rune: the target that is hit is pushed, pulled or slid up to <paramref name="distance"/> squares.</summary>
    public AttackSpec Forced(ForcedKind kind, int distance) { _forced = new ForcedMove(kind, distance); return this; }

    /// <summary>Raw price: hit damage minus <paramref name="hit"/>, attack bonus plus <paramref name="bonus"/> (a negative hit cost is a damage bonus; used to calibrate).</summary>
    public AttackSpec Pay(int hit, int bonus = 0) { _runeHit += hit; _runeBonus += bonus; return this; }

    /// <summary>Ongoing rune: ongoing damage of <paramref name="value"/>, save ends, for the given hit cost and bonus adjustment.</summary>
    public AttackSpec RuneOngoing(int value, int hit, int bonus) { _runeOngoing = (value, hit, bonus); return this; }

    /// <summary>Heal rune: on a hit the most hurt ally within 5 regains <paramref name="amount"/>.</summary>
    public AttackSpec RuneHeal(int amount, int hit, int bonus) { Ally(AllyEffectKind.Heal, amount, AllyScope.OneAlly); return Pay(hit, bonus); }

    /// <summary>Multi-attack rune: two attacks, each with the reduced hit damage (modelled as one attack with double damage).</summary>
    public AttackSpec RuneMulti(int hit, int bonus) { _multi = 2; return Pay(hit, bonus); }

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
        if (range is { } r && Kind is AttackKind.Ranged or AttackKind.Area && Config.RangeScale != 1) range = Math.Max(1, (int)Math.Round(r * Config.RangeScale, MidpointRounding.AwayFromZero));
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

        if (_floorHit) damage = 5;
        damage -= _runeHit;
        bonus += _runeBonus;
        if (_runeOngoing is { } ro) { ongoing = ro.Value; damage -= ro.Hit; bonus += ro.Bonus; }

        var results = new List<AttackResult> { new(ResultKind.Damage, Math.Max(5, damage) * _multi) };
        if (_ongoing || _runeOngoing is not null) results.Add(new AttackResult(ResultKind.OngoingDamage, ongoing, _ongoingKind, _ongoingBrief ? "EndOfNextTurn" : "SavingThrow"));
        if (Config.StatusesEnabled)
            foreach (var (s, penalty) in _statuses) results.Add(new AttackResult(ResultKind.Status, penalty, s.ToString(), "SavingThrow"));
        if (Config.StatusesEnabled)
            foreach (var s in _briefStatuses) results.Add(new AttackResult(ResultKind.Status, 0, s.ToString(), "EndOfNextTurn"));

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
            AllyEffects: Config.AllyEffectsEnabled && _ally.Count > 0 ? _ally.ToArray() : null,
            ShiftBefore: _shiftBefore,
            ShiftAfter: _shiftAfter,
            CounterBasic: _counter,
            Forced: _forced,
            MinorAction: _minor,
            PowerId: PowerId);
    }
}
