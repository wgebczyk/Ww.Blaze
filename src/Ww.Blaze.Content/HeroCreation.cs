namespace Ww.Blaze.Content;

/// <summary>What the player picks for a new hero (plan M5.2): race with its aura side and the attribute the race point goes to, class with the attribute its two points go to, and a name.</summary>
public sealed record HeroPick(string Class, string Race, AuraSide Aura, Attribute RacePoint, Attribute ClassPoint, string Name);

/// <summary>The words <see cref="HeroCreation"/> refuses a pick with; the protocol lists each of them (a server test checks it).</summary>
public static class HeroCreationCodes
{
    public const string BadClassPoint = "BadClassPoint", BadRacePoint = "BadRacePoint", NameCharacters = "NameCharacters", NameEmpty = "NameEmpty", NameTooLong = "NameTooLong", UnknownClass = "UnknownClass", UnknownRace = "UnknownRace";
}

/// <summary>
/// Creating a hero at level 1 (rules.md 5.2): the pool is 9 points, the floor takes 2 in each attribute, the race gives 1 to either attribute of its pair and the class 2 to one of its two armor attributes.
/// The hero is stored as a party entry (<c>class:race:aura:might-agility-mind:name</c>, read by <c>DungeonFactory.Party</c>), never as numbers (architecture 1, principle 6).
/// </summary>
public static class HeroCreation
{
    public const int NameMax = 20;
    public const int RacePoints = 1, ClassPoints = 2;

    /// <summary>Why the pick is not allowed, or null.</summary>
    public static string? WhyNot(HeroPick p)
    {
        var arch = HeroClasses.All.FirstOrDefault(a => a.Id == p.Class);
        if (arch is null) return HeroCreationCodes.UnknownClass;
        var race = Race.All.FirstOrDefault(r => r.Id == p.Race);
        if (race is null) return HeroCreationCodes.UnknownRace;
        if (p.RacePoint != race.First && p.RacePoint != race.Second) return HeroCreationCodes.BadRacePoint;
        if (p.ClassPoint != arch.Primary && p.ClassPoint != arch.Second) return HeroCreationCodes.BadClassPoint;
        return NameProblem(p.Name);
    }

    /// <summary>A name is 1 to 20 letters, spaces, hyphens or apostrophes (no colons: it lives in a party entry).</summary>
    public static string? NameProblem(string name)
    {
        string n = name.Trim();
        if (n.Length == 0) return HeroCreationCodes.NameEmpty;
        if (n.Length > NameMax) return HeroCreationCodes.NameTooLong;
        return n.All(c => char.IsLetter(c) || c is ' ' or '-' or '\'') ? null : HeroCreationCodes.NameCharacters;
    }

    /// <summary>The attributes at level 1: the floor, the race point and the class points.</summary>
    public static HeroAttributes Attributes(HeroPick p)
    {
        int floor = Baseline.AttributeFloor(1);
        var v = new Dictionary<Attribute, int> { [Attribute.Might] = floor, [Attribute.Agility] = floor, [Attribute.Mind] = floor };
        v[p.RacePoint] += RacePoints;
        v[p.ClassPoint] += ClassPoints;
        return new HeroAttributes(v[Attribute.Might], v[Attribute.Agility], v[Attribute.Mind]);
    }

    /// <summary>The party entry for a valid pick.</summary>
    public static string Entry(HeroPick p)
    {
        var a = Attributes(p);
        return new HeroEntry(p.Class, p.Race, p.Aura, $"{a.Might}-{a.Agility}-{a.Mind}", p.Name.Trim()).ToString();
    }

    /// <summary>The hero the pick makes, for the starting numbers.</summary>
    public static HeroBuild Build(HeroPick p, RulesConfig? rules = null)
    {
        var a = Attributes(p);
        return GenericHero.AtLevel(1, rules ?? new RulesConfig()).As(HeroClasses.All.First(c => c.Id == p.Class)).Race(Race.Parse(p.Race), p.Aura)
            .Attributes(a.Might, a.Agility, a.Mind).Named(p.Name.Trim()).DefaultPowers().Build();
    }
}
