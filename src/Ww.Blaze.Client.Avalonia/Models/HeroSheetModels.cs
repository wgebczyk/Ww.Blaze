using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Models;

/// <summary>A rune as the sheet shows it: its name and tier, one line of what it does, and what it costs in the power.</summary>
public sealed record SheetRuneModel(int Serial, string Name, string Detail, string Category);

/// <summary>An armor piece, the shield or the weapon: a tile that is also the socket the player picks as the target of Socket and Move. <paramref name="SocketId"/> is null for a tile with no socket (the shield).</summary>
public sealed record SheetItemModel(string Name, string Note, string? SocketId, SheetRuneModel? Rune, bool Empty, string? Problem, bool Selected);

/// <summary>A stash rune: whether it fits the selected socket, and if not why (shown dim).</summary>
public sealed record SheetStashModel(SheetRuneModel Rune, bool Fits, string? WhyNot);

public sealed record SheetPowerRowModel(string Id, string Name, string Sub, int Sockets, int Filled, bool Selected);

/// <summary>The selected power: its text, its numbers without and with runes, and its sockets (<see cref="SheetSocketModel.Rune"/> null: empty).</summary>
public sealed record SheetPowerDetailModel(string Id, string Name, string Usage, string Text, string PlainHit, string PlainBonus, string WithHit, string WithBonus, IReadOnlyList<SheetSocketModel> Sockets, string Note);

public sealed record SheetSocketModel(SheetRuneModel? Rune);

public sealed record SheetNumberModel(string Label, string Value);

/// <summary>The whole hero sheet: three columns (who, what they wear, what they can do). Text is built by the presenter from the server's numbers.</summary>
public sealed record HeroSheetModel(
    // who
    string Letter, string Tint, string Name, string Line, string Descriptor, double HpFraction, string HpText, string WoundText,
    string RaceName, string RaceNote, string? AuraName, bool AuraAlly, string AuraText, string? OtherAura,
    string AttributePoints, IReadOnlyList<SheetNumberModel> Attributes, string AttributeNote, IReadOnlyList<SheetNumberModel> Numbers,
    // wears
    string EquipmentNote, IReadOnlyList<SheetItemModel> Items, string EquipmentText, string StashNote, IReadOnlyList<SheetStashModel> Stash, string StashText, string? MoveHint,
    // does
    string PowersNote, IReadOnlyList<SheetPowerRowModel> Powers, string PowersText, SheetPowerDetailModel? Detail,
    bool CanChange, string? Notice, SheetXpModel? Xp = null);

/// <summary>The M1 canvas content of the hero sheet (made-up text; the gallery shows it).</summary>
public static class MockHeroSheet
{
    private static SheetRuneModel R(string name, string detail, string cat = "Status") => new(0, name, detail, cat);

    public static HeroSheetModel Model { get; } = new(
        "I", Palette.Hex.Lapis, "Isolde", "Elf Wizard, level 10", "Mage, control, frail: 15% less HP", 1, "55 / 55 HP", "no Wounds",
        "Elf", "Speed 7", "Keen Aim", true, "+3 on Ranged and Area attacks for you and allies within 5 squares. 1 socket, empty.", "Not chosen: Moonlit Veil, enemies in range have −3 on Ranged and Area attacks.",
        "36 / 36 points", [new("Mind", "13"), new("Might", "12"), new("Agility", "11")], "The Wizard pair is Mind and Might. Cloth armor needs both at 11.",
        [new("Fortitude · from Might 12", "22"), new("Reflex · weak save", "21"), new("Will · from Mind 13", "23"), new("Armor Class · cloth robe, +6", "16"), new("Attack · ranged, Mind 13 + staff 1", "+14"), new("Basic damage · ranged, staff D2", "13")],
        "cloth, tier 4",
        [new("Robe", "Body, +2", "armor:body", R("Guard", "+1 Armor Class.", "Guard"), false, null, false), new("Hood", "Helmet, +2", "armor:helmet", null, false, null, false), new("Sash", "Belt, +2", "armor:belt", null, false, null, false),
         new("Shield", "empty, +2 Armor Class", null, null, true, null, false), new("Staff", "Standard type, tier D2", "weapon", null, false, null, false)],
        "Armor holds defense runes: one Guard, one Ward and one Resist at most across the three pieces. The staff socket takes Ongoing or Slowed. Armor +6 in all; needs Mind and Might 11.",
        "4 runes",
        [new(R("Push II", "Movement, hit 0, 2 squares", "Movement"), true, null), new(R("Heal I", "Healing, hit −2, bonus +1", "Healing"), true, null),
         new(R("Dazed", "Status, hit −2"), false, "Weakened already fills Status"), new(R("Pull I", "Movement, hit −1", "Movement"), false, "Push already fills Movement")],
        "Runes are changed in town only. Breaking one returns 50% of its essence.", null,
        "A diamond is a socket; a filled one holds a rune.",
        [new("force-dart", "Force Dart", "Basic, at-will, ranged 10", 0, 0, false), new("thunderclap", "Thunderclap", "At-will, Close blast 3, vs Fortitude", 1, 0, false),
         new("binding-mist", "Binding Mist", "Encounter, Area burst 1, vs Reflex", 1, 0, false), new("gravity-well", "Gravity Well", "Encounter, Area burst 2, vs Fortitude", 2, 1, false),
         new("withering-wave", "Withering Wave", "Encounter, Close blast 4, vs Fortitude", 2, 1, true)],
        "Passives: Spell Focus (level 1), Shimmering Barrier (level 3). Level 8 upgrade: Gravity Well +1 socket; next at level 12.",
        new("withering-wave", "Withering Wave", "Encounter", "Close blast 4, against Fortitude. Gained at level 10: tier 2, so 2 sockets. Built in: weakened, save ends.", "12 damage, weakened", "+12 vs Fortitude", "6 damage, ongoing 10, weakened", "+14 vs Fortitude",
            [new(new SheetRuneModel(0, "Ongoing II", "Ongoing 10, save ends. Hit −6, bonus +2.", "Damage")), new(null)],
            "Runes change shape, not strength. Each pays for its effect in damage or accuracy. One rune per category."),
        false, null);
}
