namespace Ww.Blaze.Content;

public enum AuraSide { Ally, Enemy }

/// <summary>An aura option of a race (docs/blaze/races.md 3). Effects are not simulated yet (step 3); only the name is carried.</summary>
public sealed record AuraOption(string Name, AuraSide Side);

/// <summary>
/// A race: the attribute pair its point goes into (races.md 2), speed, and two aura options of which the player picks one.
/// The race point is part of the level's point pool (rules.md 5.2), so it changes no attribute total here; the check is only
/// that a hero's attributes leave room for it. Speed is the one number a race changes before auras are simulated.
/// </summary>
public sealed record Race(string Name, Attribute First, Attribute Second, int Speed, AuraOption Ally, AuraOption Enemy)
{
    /// <summary>Stable id: the lower-case name.</summary>
    public string Id => Name;

    public AuraOption Aura(AuraSide side) => side == AuraSide.Ally ? Ally : Enemy;

    public static Race Human { get; } = new("human", Attribute.Might, Attribute.Agility, 6, new("Rally", AuraSide.Ally), new("Provoke", AuraSide.Enemy));
    public static Race Sylvaren { get; } = new("sylvaren", Attribute.Might, Attribute.Agility, 6, new("Verdant Calm", AuraSide.Ally), new("Thornbark", AuraSide.Enemy));
    public static Race Elf { get; } = new("elf", Attribute.Agility, Attribute.Mind, 7, new("Keen Aim", AuraSide.Ally), new("Moonlit Veil", AuraSide.Enemy));
    public static Race Gnome { get; } = new("gnome", Attribute.Agility, Attribute.Mind, 5, new("Trickery", AuraSide.Ally), new("Befuddling Haze", AuraSide.Enemy));
    public static Race Dwarf { get; } = new("dwarf", Attribute.Mind, Attribute.Might, 5, new("Stout", AuraSide.Ally), new("Grind", AuraSide.Enemy));
    public static Race Drakin { get; } = new("drakin", Attribute.Mind, Attribute.Might, 6, new("Scales", AuraSide.Ally), new("Dread Presence", AuraSide.Enemy));

    public static IReadOnlyList<Race> All { get; } = [Human, Sylvaren, Elf, Gnome, Dwarf, Drakin];

    public static Race Parse(string name) =>
        All.FirstOrDefault(r => r.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"Unknown race '{name}' ({string.Join(", ", All.Select(r => r.Name))}).");
}
