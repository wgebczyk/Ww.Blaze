using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Models;

/// <summary>One hero row of the temple: who, Wounds, max HP now and after the cure, the price, and whether Cure works (and if not, why).</summary>
public sealed record TempleHeroModel(int Id, string Letter, string Tint, string Name, string Class, int Wounds, string WoundText, string Hp, string HpNote, string Price, bool CanCure, string? WhyNot);

/// <summary>The "Cure all Wounds?" dialog: the heroes with Wounds, the Wounds times the price, and the total.</summary>
public sealed record TempleDialogModel(IReadOnlyList<(string Name, string Wounds)> Lines, string CureLabel, string CureValue, string ButtonText);

/// <summary>The temple: heading text, hero rows, the fee note, and Cure all (disabled with its reason when the party cannot pay).</summary>
/// <summary>The temple. <paramref name="Voice"/> is the header line (the price), <paramref name="VoiceTip"/> the Wound rules behind it; <paramref name="FeeText"/> is the tip of the fee row (UI review V12).</summary>
public sealed record TempleModel(string Voice, IReadOnlyList<TempleHeroModel> Heroes, string FeeValue, string FeeText, string CureAllValue, string CureAllNote, bool CanCureAll, string? CureAllWhyNot,
    TempleDialogModel? Dialog, string? VoiceTip = null);

/// <summary>The town square: what the party has and what it owes, shown beside the town navigation.</summary>
public sealed record TownHubModel(string Voice, IReadOnlyList<(string Label, string Value)> Facts, string Text, IReadOnlyList<QuestRowModel>? Quests = null, QuestBriefModel? Brief = null);

/// <summary>One of the three prologue quests in the town panel: its name, the place it unlocks and whether it is done.</summary>
public sealed record QuestRowModel(string Name, string Place, bool Done);

/// <summary>The briefing of the chosen quest: name, the place it unlocks, a story card (placeholder text), facts and the button text.</summary>
public sealed record QuestBriefModel(string Name, string Place, string Story, IReadOnlyList<(string Label, string Value)> Facts, string Begin);

/// <summary>The M1 canvas content of the temple (made-up text; the gallery shows it).</summary>
public static class MockTemple
{
    public static TempleModel Model(bool withDialog) => new(
        "18 loot per Wound.",
        [
            new(0, "B", Palette.Hex.Gilt, "Brann", "Duelist 10", 1, "1 Wound. Max HP is 10% lower.", "68 to 75", "Max HP 68. Cured, it is 75.", "18", true, null),
            new(1, "I", Palette.Hex.Lapis, "Isolde", "Wizard 10", 0, "No Wounds.", "55", "Max HP 55. Nothing to cure.", "—", false, null),
            new(2, "K", Palette.Hex.Verdigris, "Kess", "Scout 10", 2, "2 Wounds. Max HP is 20% lower.", "52 to 65", "Max HP 52. Cured, it is 65.", "36", true, null),
            new(3, "O", Palette.Hex.Umber, "Orm", "Marshal 10", 0, "No Wounds.", "75", "Max HP 75. Nothing to cure.", "—", false, null),
        ],
        "54 loot", "You paid 54 loot to enter town. The fee is the same however many Wounds you cure. It is why a trip home is a real choice.",
        "54 loot", "3 Wounds. Leaves 1,132 loot.", true, null,
        withDialog ? new TempleDialogModel([("Brann", "1 Wound"), ("Kess", "2 Wounds")], "3 Wounds at 18", "54", "Cure all, 54 loot") : null,
        "A Wound is 10% of base HP. A hero holds up to 3 and can gain one per fight.");
}
