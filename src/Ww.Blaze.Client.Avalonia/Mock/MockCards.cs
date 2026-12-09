using Ww.Blaze.Client.Avalonia.Models;

using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Mock;

/// <summary>Mock cards for M1 (decision D1): the canvas's sample creatures and powers. Names, numbers and texts are made up and never
/// move into rules or content; real ones come from Content (M2).</summary>
public static class MockCards
{
    private const string Melee = "M6 18 L18 6 M14 6 H18 V10 M5 15 L9 19 M4 20 L6 18";
    private const string Burst = "M12 3 V6 M12 18 V21 M3 12 H6 M18 12 H21 M5.6 5.6 L7.8 7.8 M16.2 16.2 L18.4 18.4 M18.4 5.6 L16.2 7.8 M7.8 16.2 L5.6 18.4 M12 9.5 a2.5 2.5 0 1 0 0.01 0";
    private const string Rage = "M12 3 C9 7 6 10 7 15 C8 19 16 19 17 15 C18 11 14 9 14 6 C13 8 12 8 12 3 Z";
    private const string Eruption = "M3 20 L8 10 L12 16 L16 8 L21 20 Z M12 3 V6 M8 5 L9.5 7.5 M16 5 L14.5 7.5";
    private const string Heart = "M12 20 C4 14 3 9 6 6 C8.5 4 11 5.5 12 7.5 C13 5.5 15.5 4 18 6 C21 9 20 14 12 20 Z";
    private const string Twice = "M5 5 L12 12 L5 19 M13 5 L20 12 L13 19";

    private static CardTag P(string t) => new(t);
    private static CardTag Enc(string t) => new(t, TagKind.Encounter);
    private static CardTag Boss(string t) => new(t, TagKind.Boss);

    private static CreatureTrait[] Traits(string reach, string resist, string dark, string? tremor = null) =>
        tremor is null
            ? [new("Reach", reach), new("Resist fire", resist), new("Darkvision", dark), new("Fearless", "")]
            : [new("Reach", reach), new("Resist fire", resist), new("Darkvision", dark), new("Tremorsense", tremor), new("Fearless", "")];

    public static CreatureCardModel Creature(CreatureTier tier, CardView view = CardView.Expanded, bool pinned = false, double wait = 0.6) => tier switch
    {
        CreatureTier.Elite => new(tier, "Cinder Captain", "Level 11, Elite Soldier, Fire", 96, 120, 23, 24, 22, 22, 6, Traits("1", "10", "6"),
            [new("Basic attack", [P("At-will"), P("Melee")], "+16 vs AC, 17 damage", Melee, false),
             new("Brand Strike", [Enc("Encounter"), P("Melee")], "+16 vs Fortitude, 12 damage and the target is marked", Melee, true)],
            [new("Rallying presence", [Boss("Elite"), P("Aura 3")], "Allies in the aura gain +2 to attack rolls", Burst, true),
             new("Second wind", [Boss("Elite"), P("Once")], "When first bloodied, heals 15", Heart, true)],
            [65, 95, 80, 65], view, pinned, wait),
        CreatureTier.LevelBoss => new(tier, "Cinder Tyrant", "Level 13, Level boss, Fire", 118, 160, 26, 25, 25, 25, 6, Traits("2", "15", "8", "4"),
            [new("Basic attack", [P("At-will"), P("Melee")], "+18 vs AC, 15 damage", Melee, false),
             new("Scorching Roar", [Enc("Encounter"), P("Close burst 2")], "+18 vs Reflex, 13 damage and ongoing 10 (save ends)", Burst, true)],
            [new("Relentless", [Boss("Boss")], "Two actions each turn. The second one does not move", Twice, true),
             new("Unbowed", [Boss("Boss")], "Saves against statuses at the start of its turn too. Cannot be dominated. A stun costs it one action", Heart, true)],
            [75, 95, 90, 75], view, pinned, wait),
        CreatureTier.FinalBoss => new(tier, "Ember Warden", "Level 13, Final boss, Fire", 238, 288, 26, 25, 25, 25, 6, Traits("3", "20", "10", "6"),
            [new("Basic attack", [P("At-will"), P("Melee")], "+18 vs AC, 15 damage", Melee, false),
             new("Warden’s Decree", [Enc("Encounter"), P("Close burst 2")], "+17 vs Will, 10 damage and dazed (save ends)", Burst, true)],
            [new("Relentless", [Boss("Boss")], "Two actions each turn. The second one does not move", Twice, true),
             new("Cinder Nova", [Boss("Boss"), Enc("Encounter")], "Area burst 2 within sight, +17 vs Reflex, 10 damage and ongoing 10", Eruption, true),
             new("Unbowed", [Boss("Boss")], "Saves against statuses at the start of its turn too. Cannot be stunned or dominated", Heart, true)],
            [85, 95, 95, 85], view, pinned, wait),
        _ => new(tier, "Cinder Brute", "Level 10, Brute, Fire", 52, 75, 21, 22, 22, 22, 6, Traits("2", "10", "6"),
            [new("Basic attack", [P("At-will"), P("Melee")], "+15 vs AC, 15 damage", Melee, false),
             new("Cinder Slam", [Enc("Encounter"), P("Close burst 1")], "+15 vs Fortitude, 8 damage and ongoing 10 (save ends)", Burst, true)],
            [new("Smoldering rage", [P("Passive")], "+5 damage while bloodied", Rage, false)],
            [60, 90, 75, 60], view, pinned, wait),
    };

    public static IReadOnlyList<CardStripModel> Strips { get; } =
    [
        new("Cinder Acolyte", "Lvl 10 Caster", 38, 0.9, Palette.Hex.StatusRed, Palette.Hex.CreatureDark),
        new("Cinder Tyrant", "Lvl 13 Level boss", 118, 0.74, Palette.Hex.GiltBright, Palette.Hex.BossDark),
    ];

    public static readonly string[] PowerKeys = ["withering", "riposte", "battlecry", "keenaim", "provoke"];

    public static PowerCardModel Power(string key, CardView view = CardView.Expanded, bool pinned = false, double wait = 0.6) => key switch
    {
        "riposte" => new("Riposte", "Duelist passive, level 1", Palette.Hex.GiltBright, "M12 3 L19 6 V12 C19 17 16 20 12 21 C8 20 5 17 5 12 V6 Z M12 8 V16",
            [P("Passive"), P("Reaction"), P("Once per round")], [new("Trigger", "A miss"), new("Damage", "10"), new("Range", "Melee")],
            "When a melee attack misses you, the attacker takes 10 damage. 5 below level 9.", [], "No sockets on passives",
            "A flat package of the main rules, so it needs no attack roll. The hook is a missed attack, which the simulator does not model yet.",
            "Gained at level 1.", view, pinned, wait),
        "battlecry" => new("Battle Cry", "Marshal attack, level 1", Palette.Hex.GiltBright, "M6 21 V4 M6 5 H18 L15 9 L18 13 H6",
            [Enc("Encounter"), P("Close burst 2"), P("vs Will"), P("Tier 1")], [new("Attack", "+14"), new("Damage", "12"), new("Allies", "+2 atk")],
            "Allies in the burst get +2 attack until the end of their next turn.", [new(false, "Empty", "Tier 1 power, 1 socket")], "1 socket, tier 1",
            "Close: -3 damage. Encounter: +2. The ally buff is a design price of -2, probably too low for a burst that reaches the whole party.",
            "Gained at level 1. Damage shown at level 10.", view, pinned, wait),
        "keenaim" => new("Keen Aim", "Elf race aura, ally", Palette.Hex.BrightVerdigris, "M12 10 a2 2 0 1 0 0.01 0 M12 4 a8 8 0 1 0 0.01 0 M12 1 a11 11 0 1 0 0.01 0",
            [new("Ally aura", TagKind.AllyAura), P("Radius 5"), P("Passive")], [new("Bonus", "+3"), new("Radius", "5"), new("Applies", "Ranged, Area")],
            "You and allies within 5 squares get +3 on Ranged and Area attacks.", [new(false, "Empty", "Heal, Size, resist forced movement")], "1 socket, proposed",
            "A socketed aura lowers its number a little (+3 to +2). The same aura from two heroes does not stack. Radius grows at levels 4, 10 and 20.",
            "Chosen at creation, against Moonlit Veil.", view, pinned, wait),
        "provoke" => new("Provoke", "Human race aura, enemy", Palette.Hex.StatusRed, "M12 10 a2 2 0 1 0 0.01 0 M12 4 a8 8 0 1 0 0.01 0 M12 1 a11 11 0 1 0 0.01 0",
            [new("Enemy aura", TagKind.EnemyAura), P("Radius 5"), P("Passive")], [new("Penalty", "-2"), new("Radius", "5"), new("Applies", "Attacks")],
            "Enemies within 5 squares have -2 on attacks against anyone but you.", [new(false, "Empty", "Slowed, Immobilized, Ongoing, Push, Pull")], "1 socket, proposed",
            "A soft mark, not a taunt. Close to the Duelist mark, so the two overlap and need a rule for stacking.",
            "Chosen at creation, against Rally.", view, pinned, wait),
        _ => new("Withering Wave", "Wizard attack, level 10", Palette.Hex.BrightLapis, "M3 10 C6 5 9 5 12 10 C15 15 18 15 21 10 M3 17 C6 12 9 12 12 17 C15 22 18 22 21 17",
            [Enc("Encounter"), P("Close blast 4"), P("vs Fortitude"), P("Tier 2")], [new("Attack", "+12"), new("Damage", "12"), new("Area", "Blast 4")],
            "Weakened, save ends. Attack is -2 because the status is paid for in accuracy.",
            [new(true, "Ongoing II", "Damage. Hit -6, bonus +2"), new(false, "Empty", "Movement runes fit, Status is taken")], "2 sockets, tier 2",
            "Wizard Close blast: -3 damage. Encounter: +2. Weakened: -2 damage and -2 attack. With Ongoing II the hit is 6 and the attack +14.",
            "Gained at level 10. Plain: 12 damage, +12.", view, pinned, wait),
    };
}
