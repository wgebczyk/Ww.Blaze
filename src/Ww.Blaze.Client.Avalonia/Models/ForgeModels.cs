namespace Ww.Blaze.Client.Avalonia.Models;

/// <summary>A rune in the stash: what it is, what it does, and what breaking it returns.</summary>
public sealed record ForgeStashRowModel(int Serial, string Name, string Detail);

/// <summary>A rune on the forge's list at the chosen tier: its name, a line of what it does, and the price.</summary>
public sealed record ForgeItemModel(string Def, string Name, string Sub, string Cost, bool Selected);

public sealed record ForgeGroupModel(string Caption, IReadOnlyList<ForgeItemModel> Items);

/// <summary>
/// The forge and the stash (kit screen "Town · Forge"): the stash on the left, the list of runes to forge by category in the middle (tabs for shape and defense runes, a tier choice), and the selected rune with its price
/// and Forge as the one primary on the right. Forge is disabled with the missing essence in its tip when the party cannot pay.
/// </summary>
public sealed record ForgeModel(string StashVoice, IReadOnlyList<ForgeStashRowModel> Stash, string StashNote, int Tab, int Tier, IReadOnlyList<ForgeGroupModel> Groups,
    string SelectedName, string SelectedText, string SelectedNote, string PriceValue, string PriceText, string Have, string After, string FitNote, string ForgeText, bool CanForge, string? WhyNot, string? Notice, bool ForgeOpen = true);

/// <summary>The M1 canvas content of the forge (made-up text; the gallery shows it).</summary>
public static class MockForge
{
    public static ForgeModel Model() => new(
        "4 runes, not in a power",
        [new(1, "Push II", "Movement, push 2 squares"), new(2, "Heal I", "Healing, heals 5"), new(3, "Guard", "Defense, +1 Armor Class"), new(4, "Slowed", "Status, halves speed")],
        "Breaking a rune returns half of what it cost to forge (6 essence each here). A rune is frozen when forged: it never grows stronger.", 0, 2,
        [
            new("Damage", [new("ongoing", "Ongoing II", "Ongoing 10, save ends", "36", true)]),
            new("Status", [new("slowed", "Slowed", "Speed halved", "12", false), new("immobilized", "Immobilized", "Cannot move", "12", false), new("dazed", "Dazed", "Move or attack, not both", "24", false),
                new("weakened", "Weakened", "Half damage", "24", false), new("blinded", "Blinded", "−5 to attack", "36", false)]),
            new("Movement", [new("push", "Push II", "Push 2 squares", "12", false), new("pull", "Pull", "Pull a square", "24", false)]),
            new("Healing", [new("heal", "Heal II", "Heals 10, encounter powers", "24", false)]),
        ],
        "Ongoing II", "Ongoing damage 10 every turn until the target saves.", "The power hits 6 less and attacks at +2.", "36 essence",
        "Price is a weight times the essence of a fair fight. Ongoing has weight 3. A tier II rune costs weight times 12; tier I weight times 4, tier III weight times 41. Slowed and Push have weight 1.",
        "86", "50", "One rune per category in each power. Fits Withering Wave and Gravity Well.", "Forge Ongoing II, 36 essence", true, null, null);
}
