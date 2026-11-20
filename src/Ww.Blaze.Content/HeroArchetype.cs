namespace Ww.Blaze.Content;

public enum Attribute { Might, Agility, Mind }

/// <summary>A class power: gained at <paramref name="Level"/> (classes.md / level-progression.md schedule), built by <paramref name="Configure"/>.
/// <paramref name="Id"/> is the power's stable id, <c>class.power-name</c> (null for the generic archetypes' plain slots).</summary>
public sealed record PowerSlot(string? Id, int Level, AttackKind Kind, Action<AttackSpec>? Configure);

public sealed record HeroAttributes(int Might, int Agility, int Mind)
{
    public int Get(Attribute a) => a switch
    {
        Attribute.Might => Might,
        Attribute.Agility => Agility,
        Attribute.Mind => Mind,
        _ => throw new ArgumentOutOfRangeException(nameof(a))
    };

    public int Sum => Might + Agility + Mind;
    public override string ToString() => $"Might {Might}, Agility {Agility}, Mind {Mind}";
}

/// <summary>
/// A class preset for generated heroes: its attribute order, armor family, attack attributes and HP profile.
/// The armor family pair of attributes is the archetype's primary and second attribute; the third one is left out.
/// </summary>
public sealed record HeroArchetype(
    string Name,
    Attribute Primary,
    Attribute Second,
    Attribute Third,
    ArmorFamily Armor,
    int HitPointAdjustment,
    AttackKind BasicKind,
    IReadOnlyDictionary<AttackKind, Attribute> AttackAttribute,
    bool ImplementWeapon,
    IReadOnlyList<PowerSlot> DefaultPowers,
    bool Shield = true,
    IReadOnlyList<(int Level, string Id)>? Passives = null)
{
    /// <summary>Stable id: the lower-case name.</summary>
    public string Id => Name;

    public static (Attribute, Attribute) ArmorPair(ArmorFamily family) => family switch
    {
        ArmorFamily.Heavy => (Attribute.Might, Attribute.Agility),
        ArmorFamily.Light => (Attribute.Agility, Attribute.Mind),
        _ => (Attribute.Mind, Attribute.Might)
    };

    /// <summary>Fighter: Might primary, heavy armor, sturdy, melee.</summary>
    public static HeroArchetype Fighter { get; } = new(
        "fighter", Attribute.Might, Attribute.Agility, Attribute.Mind, ArmorFamily.Heavy, +10, AttackKind.Melee,
        new Dictionary<AttackKind, Attribute>
        {
            [AttackKind.Melee] = Attribute.Might, [AttackKind.Ranged] = Attribute.Agility,
            [AttackKind.Close] = Attribute.Might, [AttackKind.Area] = Attribute.Might
        },
        ImplementWeapon: false,
        DefaultPowers: [new(null, 1, AttackKind.Melee, null)]);

    /// <summary>Mage: Mind primary, cloth armor, frail, ranged basic attack through a class-provided implement.</summary>
    public static HeroArchetype Mage { get; } = new(
        "mage", Attribute.Mind, Attribute.Might, Attribute.Agility, ArmorFamily.Cloth, -10, AttackKind.Ranged,
        new Dictionary<AttackKind, Attribute>
        {
            [AttackKind.Melee] = Attribute.Mind, [AttackKind.Ranged] = Attribute.Mind,
            [AttackKind.Close] = Attribute.Mind, [AttackKind.Area] = Attribute.Mind
        },
        ImplementWeapon: true,
        DefaultPowers: [new(null, 1, AttackKind.Area, a => a.Area(radius: 1, within: 10))]);

    /// <summary>Rogue: Agility primary, light armor, standard HP, finesse melee.</summary>
    public static HeroArchetype Rogue { get; } = new(
        "rogue", Attribute.Agility, Attribute.Mind, Attribute.Might, ArmorFamily.Light, 0, AttackKind.Melee,
        new Dictionary<AttackKind, Attribute>
        {
            [AttackKind.Melee] = Attribute.Agility, [AttackKind.Ranged] = Attribute.Agility,
            [AttackKind.Close] = Attribute.Agility, [AttackKind.Area] = Attribute.Agility
        },
        ImplementWeapon: false,
        DefaultPowers: [new(null, 1, AttackKind.Melee, a => a.WithOngoing())]);
}
