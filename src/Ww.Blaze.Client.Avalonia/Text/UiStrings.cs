namespace Ww.Blaze.Client.Avalonia.Text;

/// <summary>
/// Client string table keyed by id, English only (decision D16): the client builds all text from ids and numbers, so
/// localization stays possible. In M1 the mock view models fill it with the canvas's sample text; that text never moves into
/// rules, content or tests (the canvas text is made up). A missing id returns the id itself and is remembered.
/// </summary>
public static class UiStrings
{
    private static readonly Dictionary<string, string> Table = new();
    private static readonly HashSet<string> MissingIds = new();

    static UiStrings() => MockStrings.Register();

    public static IReadOnlyCollection<string> Missing => MissingIds;

    public static void Set(string id, string text) => Table[id] = text;

    public static bool Has(string id) => Table.ContainsKey(id);

    public static string Get(string id)
    {
        if (Table.TryGetValue(id, out var text)) return text;
        MissingIds.Add(id);
        return id;
    }

    /// <summary>Plain tip line of a hover target; <c>&lt;id&gt;.tip</c>.</summary>
    public static string Tip(string id) => Get(id + ".tip");

    /// <summary>Long-hover details of a hover target, or null when it has none; <c>&lt;id&gt;.detail</c>.</summary>
    public static string? Detail(string id) => Table.TryGetValue(id + ".detail", out var t) ? t : null;
}

/// <summary>Sample texts for the M1 screens, taken from the canvas look (made up; to be replaced by real ones).</summary>
internal static class MockStrings
{
    public static void Register()
    {
        Status("slowed", "Slowed", "Slowed: speed is halved. Save ends.", "Rounds down. Slowed and Immobilized together give speed 0.");
        Status("immobilized", "Immobilized", "Immobilized: cannot move on its own. Save ends.", null);
        Status("dazed", "Dazed", "Dazed: move or attack, not both. Save ends.", null);
        Status("weakened", "Weakened", "Weakened: hits do half damage. Save ends.", "Ongoing damage and healing are not affected.");
        Status("stunned", "Stunned", "Stunned: loses its whole turn. Save ends.", "It cannot take a reaction either.");
        Status("blinded", "Blinded", "Blinded: attacks have a penalty. Save ends.", null);
        Status("dominated", "Dominated", "Dominated: acts for the other side. Save ends.", null);
        Status("marked", "Marked", "Marked: takes a penalty on attacks against others.", "Until the end of the marker's next turn.");
        UiStrings.Set("wounds.tip", "2 Wounds: max HP is lower until cured.");
        UiStrings.Set("wounds.detail", "Each Wound takes 10% of base HP off the maximum. Cure them at the temple, or in town for a fee. A hero holds at most 3.");
    }

    private static void Status(string id, string name, string tip, string? detail)
    {
        UiStrings.Set($"status.{id}.name", name);
        UiStrings.Set($"status.{id}.tip", tip);
        if (detail is not null) UiStrings.Set($"status.{id}.detail", detail);
    }
}
