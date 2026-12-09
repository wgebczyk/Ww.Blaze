namespace Ww.Blaze.Client.Avalonia.Text;

/// <summary>
/// The glossary and the shared labels (UI review 2.3, C1; plan M7.2, decision D24). Every screen takes these words from here, so the same thing is always
/// called the same. The texts live in <see cref="UiStrings"/> under <c>word.*</c> ids (D16).
/// <list type="bullet">
/// <item>A dungeon level is a <b>floor</b>; "level" means a hero's level only.</item>
/// <item>Dismissing: <b>Cancel</b> abandons a change, <b>Later</b> defers a decision, <b>Leave</b> navigates away, <b>Pass</b> declines a reaction.</item>
/// </list>
/// </summary>
public static class Words
{
    private static readonly (string Id, string Text)[] Defaults =
    [
        ("word.cancel", "Cancel"),
        ("word.later", "Later"),
        ("word.leave", "Leave"),
        ("word.pass", "Pass"),
        ("word.close", "Close"),
        ("word.menu", "Menu"),
        ("word.floor", "Floor {0}"),
        ("word.floor-of", "Floor {0} of {1}"),
        ("word.floor-lower", "floor {0}"),
        ("word.floor-of-lower", "floor {0} of {1}"),
        ("word.play-again", "Play again"),
        ("word.enter-floor", "Enter floor {0}"),
        ("word.replay-floor", "Replay floor {0}"),
        ("word.leave-floor", "Leave floor"),
        ("word.floor-bonus", "Floor bonus"),
        ("word.floor-cleared", "Floor {0} cleared"),
        ("word.floor-result", "Floor result"),
        ("word.next-floor", "Next floor"),
        ("word.for-heroes", "for heroes {0}–{1}"),
        ("word.back-to-map", "Back to the map"),
        ("word.not-possible", "That is not possible right now."),
        ("word.at-will", "At-will"),
        ("word.encounter", "Encounter"),
        ("word.armor-class", "Armor Class"),
        ("word.minimum", "minimum"),
    ];

    static Words()
    {
        foreach (var (id, text) in Defaults)
            if (!UiStrings.Has(id)) UiStrings.Set(id, text);
    }

    private static string W(string id) => UiStrings.Get(id);

    public static string Cancel => W("word.cancel");
    public static string Later => W("word.later");
    public static string Leave => W("word.leave");
    public static string Pass => W("word.pass");
    /// <summary>Takes an overlay away (the hero sheet). The top bar's Menu never turns into it (UI review S3).</summary>
    public static string Close => W("word.close");
    public static string Menu => W("word.menu");
    public static string LeaveFloor => W("word.leave-floor");
    public static string FloorBonus => W("word.floor-bonus");
    public static string FloorResult => W("word.floor-result");
    public static string NextFloor => W("word.next-floor");
    public static string BackToMap => W("word.back-to-map");
    public static string NotPossible => W("word.not-possible");
    public static string AtWill => W("word.at-will");
    public static string Encounter => W("word.encounter");
    /// <summary>A power's usage as the server names it ("AtWill", "atwill", "Encounter", ...) in the one wording every screen shows (P59).</summary>
    public static string Usage(string usage) => usage.Replace("-", "").ToLowerInvariant() switch { "atwill" => AtWill, "encounter" => Encounter, "" => "", var u => char.ToUpperInvariant(u[0]) + u[1..] };
    public static string ArmorClass => W("word.armor-class");
    public static string Minimum => W("word.minimum");

    /// <summary>"Floor 3"; <paramref name="floor"/> counts inside its dungeon.</summary>
    public static string Floor(int floor) => string.Format(W("word.floor"), floor);

    /// <summary>"Floor 3 of 5", or "Floor 3" when the count is unknown (0).</summary>
    public static string Floor(int floor, int floors) => floors > 0 ? string.Format(W("word.floor-of"), floor, floors) : Floor(floor);

    /// <summary>"floor 3", inside a sentence.</summary>
    public static string FloorInText(int floor) => string.Format(W("word.floor-lower"), floor);

    /// <summary>"floor 3 of 5", inside a sentence.</summary>
    public static string FloorInText(int floor, int floors) => floors > 0 ? string.Format(W("word.floor-of-lower"), floor, floors) : FloorInText(floor);

    public static string PlayAgain => W("word.play-again");

    public static string EnterFloor(int floor) => string.Format(W("word.enter-floor"), floor);
    public static string ReplayFloor(int floor) => string.Format(W("word.replay-floor"), floor);
    public static string FloorCleared(int floor) => string.Format(W("word.floor-cleared"), floor);

    /// <summary>"for heroes 6–10"; empty when the range is unknown.</summary>
    public static string ForHeroes(int from, int to) => from <= 0 ? "" : string.Format(W("word.for-heroes"), from, to);
}
