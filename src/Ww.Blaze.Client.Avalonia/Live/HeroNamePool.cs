namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>The suggested hero names of the New hero screen (names.md 4, M5.7): eight per race. A suggestion fills the empty name box; the player can type over it.</summary>
public static class HeroNamePool
{
    private static readonly Dictionary<string, string[]> Pool = new()
    {
        ["human"] = ["Isolde", "Corwin", "Maren", "Tobias", "Edda", "Alaric", "Linnea", "Garrick"],
        ["sylvaren"] = ["Alder", "Wren", "Rowan", "Sorrel", "Fenn", "Bryony", "Tamsin", "Ivo"],
        ["elf"] = ["Aelindra", "Erevan", "Naivara", "Caelynn", "Taeril", "Ilvanor", "Seraphe", "Vaeril"],
        ["gnome"] = ["Pip", "Fizzwick", "Tolliver", "Wimble", "Zinnia", "Bodkin", "Quill", "Merrin"],
        ["dwarf"] = ["Brunna", "Dorgan", "Gudrik", "Hildra", "Korvin", "Magda", "Rurik", "Torvald"],
        ["drakin"] = ["Kazrim", "Vyrax", "Tharsa", "Dorix", "Zaliah", "Ignar", "Kethra", "Rhazul"],
    };

    public static bool IsSuggestion(string name) => Pool.Values.Any(p => p.Contains(name));

    /// <summary>The next name of the race after <paramref name="current"/> (the first when it is not in the list or the race has none).</summary>
    public static string Suggest(string race, string? current)
    {
        if (!Pool.TryGetValue(race, out var names)) return "";
        int i = current is null ? -1 : Array.IndexOf(names, current);
        return names[(i + 1) % names.Length];
    }
}
