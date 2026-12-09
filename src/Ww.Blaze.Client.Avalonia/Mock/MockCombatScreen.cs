using Ww.Blaze.Client.Avalonia.Models;

using Ww.Blaze.Client.Avalonia.Controls;

namespace Ww.Blaze.Client.Avalonia.Mock;

public enum TurnBarCase { Start, Moved, Attacked, SurgeUsed, Stunned, Dazed, Down }

/// <summary>Mock view models for the Combat screen (decision D1). Names and numbers are the canvas's sample, made up.</summary>
public static class MockCombatScreen
{
    private const string P1 = "M4 20 L16 8 M14 4 V10 M11 7 H17 M19 14 V18 M17 16 H21";
    private const string P2 = "M4 20 C10 22 12 14 18 16 C22 17 22 10 20 7 M20 7 L17 9 M20 7 L22 10";
    private const string P3 = "M12 3 V8 M12 16 V21 M3 12 H8 M16 12 H21 M6 6 L9.5 9.5 M14.5 14.5 L18 18 M18 6 L14.5 9.5 M9.5 14.5 L6 18 M10 12 a2 2 0 1 0 4 0 a2 2 0 1 0 -4 0";
    private const string P4 = "M12 3 V21 M4.2 7.5 L19.8 16.5 M4.2 16.5 L19.8 7.5";

    public static TopBarModel TopBar { get; } = new("Cinder Vault / Level 5 of 5 / Barracks");

    public static PartyRailModel Rail() => new(10, MockShell.Rail(activeIndex: 1).Heroes, new RailFooterModel("Round", "2"));

    public static TurnBarModel TurnBar(TurnBarCase c = TurnBarCase.Start)
    {
        var powers = new[]
        {
            new PowerSlotModel(1, P1, PowerSlotState.Available, 0, 0, "power.1", Label: "Basic attack"),
            new PowerSlotModel(2, P2, PowerSlotState.Available, 1, 1, "power.2", Label: "Thunderclap"),
            new PowerSlotModel(3, P3, PowerSlotState.Selected, 2, 1, "power.3", Label: "Withering Wave"),
            new PowerSlotModel(4, P4, PowerSlotState.Used, 1, 0, "power.4", Label: "Encounter used"),
        };
        var ready = ActionChipState.Ready;
        var used = ActionChipState.Used;
        var na = ActionChipState.Unavailable;
        return (TurnBarModel)(c switch
        {
            TurnBarCase.Moved => new("I", Palette.Hex.BrightLapis, used, ready, na, ready, powers, true, 14),
            TurnBarCase.Attacked => new("I", Palette.Hex.BrightLapis, used, used, na, ready, powers, true, 14),
            TurnBarCase.SurgeUsed => new("I", Palette.Hex.BrightLapis, ready, ready, na, ready, powers, false, 14),
            TurnBarCase.Stunned => new("I", Palette.Hex.BrightLapis, used, used, na, used, powers, true, 14, "Stunned", "Isolde loses this turn: no move, attack, minor action or reaction."),
            TurnBarCase.Dazed => new("I", Palette.Hex.BrightLapis, ready, ready, na, ready, powers, true, 14),
            TurnBarCase.Down => new("I", Palette.Hex.BrightLapis, used, used, na, used, powers, true, 14, "Down", "Isolde is at 0 HP. She stays down for this fight and needs a surge afterwards."),
            _ => new("I", Palette.Hex.BrightLapis, ready, ready, na, ready, powers, true, 14),
        }) with { Hero = new HeroBarModel("Isolde", "Wizard · level 10", 41, 55, 0, 7) };
    }

    public static TargetsModel Targets { get; } = new("Targets in the area",
    [
        new TargetRowModel("Cinder Brute", "75% to hit", true, "75%"),
        new TargetRowModel("Cinder Acolyte", "no line of sight", false, "—"),
    ], true, "Cast", "Hover a creature for its hit chance and damage.");

    public static CombatLogModel Log { get; } = new(2,
    [
        new LogRowModel("Round 1", "", LogTone.Note, "", RoundDivider: true),
        new LogRowModel("Isolde → Cinder Brute", "hit, 9", LogTone.Good, "log.a", "Thunderclap"),
        new LogRowModel("Cinder Brute → Kess", "hit, 8 · ongoing", LogTone.Hurt, "log.b", "Cinder Slam"),
        new LogRowModel("Kess", "ongoing ends", LogTone.Good, "log.c", "save"),
        new LogRowModel("Ash Acolyte → Orm", "miss", LogTone.Miss, "log.d", "basic attack"),
        new LogRowModel("Round 2", "", LogTone.Note, "", RoundDivider: true),
        new LogRowModel("Cinder Brute → Brann", "hit, 15", LogTone.Hurt, "log.1", "basic attack"),
        new LogRowModel("Orm → Cinder Brute", "hit, 13", LogTone.Good, "log.2", "Iron Counter"),
        new LogRowModel("Kess → Cinder Acolyte", "miss", LogTone.Miss, "log.3", "basic attack"),
        new LogRowModel("Brann", "used", LogTone.Note, "log.4", "Provoke"),
        new LogRowModel("Cinder Acolyte → Isolde", "hit, 11", LogTone.Hurt, "log.5", "vs Reflex"),
        new LogRowModel("Isolde", "Dazed ends", LogTone.Good, "log.6", "save"),
    ]);

    public static ReactionPromptModel Reaction { get; } =
        new("Orm", "Iron Counter", "Brann is hit by the Cinder Brute for 15. Orm may strike back at the Brute.");

    public static CombatScreenModel Screen(TurnBarCase turn = TurnBarCase.Start, bool withReaction = false) =>
        new(2, "Barracks", TurnBar(turn), MockCombatGrid.Create(GridMode.Attack), Targets, Log, withReaction ? Reaction : null, Initiative: Initiative, RoomSubtitle: "Cinder Vault · Level 5 of 5");

    public static InitiativeModel Initiative { get; } = new(2,
    [
        new InitiativeTokenModel("", "", false, InitiativeState.Done, "Cinder Brute"),
        new InitiativeTokenModel("O", Palette.Hex.StatusOrange, true, InitiativeState.Done, "Orm"),
        new InitiativeTokenModel("I", Palette.Hex.BrightLapis, true, InitiativeState.Acting, "Isolde"),
        new InitiativeTokenModel("", "", false, InitiativeState.Waiting, "Ash Acolyte"),
        new InitiativeTokenModel("B", Palette.Hex.GiltBright, true, InitiativeState.Waiting, "Brann"),
        new InitiativeTokenModel("K", Palette.Hex.BrightVerdigris, true, InitiativeState.Waiting, "Kess"),
    ]);
}
