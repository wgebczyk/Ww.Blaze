namespace Ww.Blaze.Client.Avalonia.Models;

/// <summary>An attribute row of the respec and the level up: the stepper's value and limits, the value the hero has now (<paramref name="Was"/>;
/// the stepper shows "was" and the change when they differ), and what the attribute does for this class.</summary>
public sealed record RespecAttributeModel(string Name, string Voice, int Value, int Min, int Max, int Was);

/// <summary>A number before and after (<paramref name="Dir"/> 1 better, -1 worse, 0 the same).</summary>
public sealed record RespecNumberModel(string Label, string Was, string Now, int Dir);

/// <summary>A note under the numbers: bold lead-in, text, and its tone (good = green, bad = red, neither = plain).</summary>
public sealed record RespecNoteModel(string Bold, string Text, bool? Good);

/// <summary>The "Respec Isolde?" dialog: what changes, the gear check, the price and what is left.</summary>
public sealed record RespecDialogModel(string Title, IReadOnlyList<RespecNumberModel> Attributes, IReadOnlyList<RespecNumberModel> Numbers, RespecNoteModel Gear, string CostLabel, string CostValue, string LootLine,
    string BackText, string ConfirmText);

/// <summary>The party hall (respec): hero tabs, the attribute rows, the sheet after the change, the gear check, the cost, the undo note and the buttons. Confirm is disabled with its reason when it cannot work.</summary>
public sealed record PartyHallModel(IReadOnlyList<string> Tabs, int Selected, string Title, string Voice, string PointsNote, string Intro, IReadOnlyList<RespecAttributeModel> Attributes,
    IReadOnlyList<RespecNumberModel> Numbers, RespecNoteModel Gear, string? GearAlready, string CostLabel, string CostValue, string CostDetail, RespecNoteModel Undo, string ConfirmText, bool CanConfirm, string? WhyNot,
    string? UpgradeText, string? Notice, RespecDialogModel? Dialog, string? PointsTip = null, string? CostTip = null, string? UndoTip = null);

/// <summary>The M1 canvas content of the respec (made-up text; the gallery shows it).</summary>
public static class MockRespec
{
    public static PartyHallModel Model(bool withDialog) => new(
        ["Brann", "Isolde", "Kess", "Orm"], 1, "Respec", "Move attribute points and the upgrade pick. Only in town.", "free points 0 / 12",
        "",
        [
            new("Mind", "Wizard pair · attack and Will", 14, 7, 14, 13),
            new("Might", "Wizard pair · Fortitude", 11, 7, 11, 12),
            new("Agility", "Off pair · Reflex, your weak save", 11, 7, 11, 11),
        ],
        [new("Fortitude", "22", "21", -1), new("Reflex", "21", "21", 0), new("Will", "23", "24", 1), new("Armor Class", "16", "16", 0), new("Attack", "+14", "+15", 1), new("Damage", "13", "13", 0)],
        new("Gear check:", "the cloth robe still fits (Might 11).", true), null,
        "Respec Isolde", "54", "Whole party: 216 loot.",
        new("Free undo.", "The last 3 points move free until the next room.", true),
        "Respec Isolde, 54 loot", true, null, "Level 8 upgrade: Gravity Well, +1 socket", null,
        withDialog
            ? new RespecDialogModel("Respec Isolde?", [new("Mind", "13", "14", 1), new("Might", "12", "11", -1), new("Agility", "12", "12", 0)],
                [new("Fortitude", "22", "21", -1), new("Will", "23", "24", 1), new("Attack", "+14", "+15", 1), new("Armor Class", "16", "16", 0)],
                new("Gear check.", "The cloth robe (tier 4) still fits at Might 11. Nothing goes to the stash.", true), "Cost, 1.5 times the creature cost", "54", "You have 1,186. After: 1,132.",
                "Go back", "Confirm respec, 54 loot")
            : null,
        "Move points as you like: none may go below the minimum of 7 at level 10. Race and class points are part of the pool.",
        "Respec costs 1.5 times the creature cost for each hero; a party of four costs 6 times.",
        "After that any change costs loot. Class, race, powers and passives never change.");
}
