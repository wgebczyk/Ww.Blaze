namespace Ww.Blaze.Content;

public enum Distribution
{
    /// <summary>Primary L + 3, second L + 2, third L + 1.</summary>
    Balanced,
    /// <summary>Primary at the soft cap (L + 5), the rest shared evenly.</summary>
    StackedPrimary,
    /// <summary>Both attributes of the armor pair high, the third at the floor.</summary>
    StackedPair,
    /// <summary>Explicit values given with <see cref="GenericHero.Attributes"/>.</summary>
    Custom
}

/// <summary>A generated hero together with the choices that made it, for drift reporting.</summary>
public sealed record HeroBuild(
    CreatureDefinition Definition,
    HeroArchetype Archetype,
    Distribution Distribution,
    HeroAttributes Attributes,
    ArmorFamily ArmorFamily,
    int ArmorTier,
    bool Shield,
    int WeaponTier,
    Race? Race = null,
    AuraOption? Aura = null)
{
    public HeroDrift Drift => HeroDrift.For(this);
}

/// <summary>
/// Builds a hero of a given level from <see cref="Baseline"/> sources: attributes (a spent pool), armor and weapon (gear),
/// class archetype. There is no automatic level bonus.
/// <code>
/// var hero = GenericHero.AtLevel(10).As(HeroArchetype.Fighter).DefaultPowers().Build();
/// Console.WriteLine(hero.Drift);
/// </code>
/// </summary>
public sealed class GenericHero
{
    private readonly int _level;
    private readonly List<AttackSpec> _powers = new();
    private HeroArchetype _archetype = HeroArchetype.Fighter;
    private Distribution _distribution = Distribution.Balanced;
    private HeroAttributes? _custom;
    private bool _shield = true;
    private string? _name;
    private Race? _race;
    private AuraSide _auraSide = AuraSide.Ally;

    private readonly RulesConfig _config;

    private GenericHero(int level, RulesConfig config)
    {
        _config = config;
        Baseline.CheckLevel(level);
        _level = level;
    }

    public static GenericHero AtLevel(int level, RulesConfig config) => new(level, config);

    public GenericHero As(HeroArchetype archetype) { _archetype = archetype; _shield = archetype.Shield; return this; }
    /// <summary>Race: sets speed and records the chosen aura (not simulated yet). Attribute totals are unchanged: the race point is in the pool.</summary>
    public GenericHero Race(Race race, AuraSide aura = AuraSide.Ally) { _race = race; _auraSide = aura; return this; }
    public GenericHero Named(string name) { _name = name; return this; }
    public GenericHero NoShield() { _shield = false; return this; }

    private (int Damage, int Accuracy)? _weaponOverride;
    /// <summary>The worn weapon's damage and accuracy, instead of the best tier the attributes allow (a hero built from a loadout wears what the loadout says).</summary>
    public GenericHero WeaponOverride(int damage, int accuracy) { _weaponOverride = (damage, accuracy); return this; }

    /// <summary>Changes a power the archetype gave (by its id), for example to add the effect of a rune.</summary>
    public GenericHero Tune(string powerId, Action<AttackSpec> configure)
    {
        configure(_powers.FirstOrDefault(p => p.PowerId == powerId) ?? throw new ArgumentException($"The hero has no power '{powerId}'.", nameof(powerId)));
        return this;
    }

    private Action<AttackSpec>? _basicConfigure;
    /// <summary>Rune measurement only: configures the basic attack (the rules give it no sockets).</summary>
    public GenericHero Basic(Action<AttackSpec> configure) { _basicConfigure = configure; return this; }

    public GenericHero Balanced() { _distribution = Distribution.Balanced; return this; }
    public GenericHero StackedPrimary() { _distribution = Distribution.StackedPrimary; return this; }
    public GenericHero StackedPair() { _distribution = Distribution.StackedPair; return this; }

    /// <summary>Explicit attributes: must add up to the pool of the level and respect the floor.</summary>
    public GenericHero Attributes(int might, int agility, int mind)
    {
        _custom = new HeroAttributes(might, agility, mind);
        _distribution = Distribution.Custom;
        return this;
    }

    /// <summary>Non-basic attack. Attack bonus and damage come from the hero's attribute and weapon.</summary>
    public GenericHero Attack(AttackKind kind, Action<AttackSpec>? configure = null)
    {
        var spec = new AttackSpec(kind, isBasic: false, _config);
        configure?.Invoke(spec);
        _powers.Add(spec);
        return this;
    }

    /// <summary>Adds the archetype's preset attacks that the hero has at its level.</summary>
    public GenericHero DefaultPowers()
    {
        foreach (var slot in _archetype.DefaultPowers.Where(p => p.Level <= _level))
        {
            Attack(slot.Kind, slot.Configure);
            _powers[^1].PowerId = slot.Id;
            if (slot.Id is not null) _powers[^1].Named(ContentIds.PowerName(slot.Id));   // shown as "Thunderclap", not as the attack's id ("close-1")
        }
        return this;
    }

    public HeroBuild Build()
    {
        var attrs = ResolveAttributes();
        int floor = Baseline.AttributeFloor(_level);
        foreach (var a in Enum.GetValues<Attribute>())
            if (attrs.Get(a) < floor)
                throw new ArgumentException($"{a} {attrs.Get(a)} is below the floor {floor} at level {_level}.");
        if (attrs.Sum > Baseline.AttributePool(_level))   // fewer is a hero with points still to place (M6.3)
            throw new ArgumentException($"Attributes add up to {attrs.Sum}, the pool at level {_level} is {Baseline.AttributePool(_level)}.");

        // armor: the best tier whose requirement both attributes of the family pair meet
        var (p1, p2) = HeroArchetype.ArmorPair(_archetype.Armor);
        int armorTier = 0;
        for (int k = _config.LevelGateGear ? Baseline.ArmorTierForLevel(_level) : 10; k >= 1; k--)
            if (attrs.Get(p1) >= Baseline.ArmorRequirement(_config, k) && attrs.Get(p2) >= Baseline.ArmorRequirement(_config, k)) { armorTier = k; break; }
        int armor = armorTier == 0 ? 0 : Baseline.ArmorValue(_archetype.Armor, armorTier);
        int ac = 10 + armor + (_shield && armorTier > 0 ? Baseline.ShieldValue : 0);

        // weapon: a class-provided implement follows the level; otherwise the best tier the attributes allow
        var basicAttribute = _archetype.AttackAttribute[_archetype.BasicKind];
        int weaponTier = 0;
        if (_archetype.ImplementWeapon) weaponTier = Baseline.WeaponTierForLevel(_level);
        else
        {
            int main = attrs.Get(basicAttribute);
            int other = Enum.GetValues<Attribute>().Where(a => a != basicAttribute).Max(attrs.Get);
            for (int t = _config.LevelGateGear ? Baseline.WeaponTierForLevel(_level) : 6; t >= 1; t--)
                if (main >= Baseline.WeaponPrimaryRequirement(_config, t) && other >= Baseline.WeaponSecondaryRequirement(_config, t)) { weaponTier = t; break; }
        }
        int weaponDamage = Baseline.WeaponDamage(weaponTier);
        int accuracy = Baseline.WeaponAccuracy(weaponTier);
        if (_config.WeaponProfiles.TryGetValue(_archetype.Name, out var profile))
        {
            weaponDamage += profile.Damage;
            accuracy += profile.Accuracy;
            if (!profile.Shield) { _shield = false; ac = 10 + armor; }
        }

        if (_weaponOverride is { } worn) { weaponDamage = worn.Damage; accuracy = worn.Accuracy; }

        // attacks: the basic one first, then the powers
        var basicSpec = new AttackSpec(_archetype.BasicKind, isBasic: true, _config);
        _basicConfigure?.Invoke(basicSpec);
        if (ContentIds.BasicAttackName(_archetype.Name) is { } basicName) basicSpec.Named(basicName);
        var specs = new List<AttackSpec> { basicSpec };
        specs.AddRange(_powers);
        var attacks = new List<AttackDefinition>();
        var counters = new Dictionary<(AttackKind, bool), int>();
        foreach (var spec in specs)
        {
            var key = (spec.Kind, spec.IsBasic);
            counters[key] = counters.GetValueOrDefault(key) + 1;
            string id = $"{(spec.IsBasic ? "basic-" : "")}{spec.Kind.ToString().ToLowerInvariant()}-{counters[key]}";
            int bonus = attrs.Get(_archetype.AttackAttribute[spec.Kind]) + accuracy;
            attacks.Add(spec.Build(_level, id, _ => bonus, weaponDamage));
        }

        var def = new CreatureDefinition(
            Id: $"{(_race is null ? "" : _race.Name + "-")}{_archetype.Name}-L{_level}-{_distribution.ToString().ToLowerInvariant()}",
            Name: _name ?? $"{(_race is null ? "" : char.ToUpperInvariant(_race.Name[0]) + _race.Name[1..] + " ")}{char.ToUpperInvariant(_archetype.Name[0])}{_archetype.Name[1..]} L{_level} ({_distribution})",
            Level: _level,
            Cost: Baseline.Cost(_level),
            HitPoints: Baseline.AdjustedHp(_config, _level, _archetype.HitPointAdjustment),
            Defenses: new Defenses(ac, 10 + attrs.Might, 10 + attrs.Agility, 10 + attrs.Mind),
            Movement: new Movement(_race?.Speed ?? Baseline.DefaultSpeed),
            Attacks: attacks,
            Aura: _race?.Aura(_auraSide),
            Passives: _config.PassivesEnabled ? _archetype.Passives?.Where(p => p.Level <= _level).Select(p => p.Id).ToArray() : null,
            ClassId: _archetype.Name,
            RaceId: _race?.Name);

        return new HeroBuild(def, _archetype, _distribution, attrs, _archetype.Armor, armorTier, _shield && armorTier > 0, weaponTier, _race, _race?.Aura(_auraSide));
    }

    private HeroAttributes ResolveAttributes()
    {
        int L = _level, pool = Baseline.AttributePool(L), floor = Baseline.AttributeFloor(L);
        int primary, second, third;
        switch (_distribution)
        {
            case Distribution.Custom:
                return _custom!;
            case Distribution.StackedPrimary:
            {
                primary = Math.Min(Baseline.AttributeSoftCap(L), pool - 2 * floor);
                int rest = pool - primary;
                second = (rest + 1) / 2;
                third = rest / 2;
                break;
            }
            case Distribution.StackedPair:
            {
                third = floor;
                int rest = pool - floor;
                primary = (rest + 1) / 2;
                second = rest / 2;
                break;
            }
            default:
                (primary, second, third) = Baseline.BalancedAttributes(L);
                break;
        }

        int Value(Attribute a) => a == _archetype.Primary ? primary : a == _archetype.Second ? second : third;
        return new HeroAttributes(Value(Attribute.Might), Value(Attribute.Agility), Value(Attribute.Mind));
    }
}
