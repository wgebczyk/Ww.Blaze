namespace Ww.Blaze.Client.Avalonia.Models;

/// <summary>State of one action chip in the turn bar. Used actions are struck out; Unavailable ones (no minor action power) are dim.</summary>
public enum ActionChipState { Ready, Used, Unavailable }

public enum ActionKind { Move, Standard, Minor, Reaction }

public enum PowerSlotState { Available, Selected, Used }

/// <summary>A power slot 1-4 of the turn bar: the icon path (24 px grid), state and rune sockets (filled = socketed).</summary>
public sealed record PowerSlotModel(int Number, string IconPath, PowerSlotState State, int Sockets, int SocketsFilled, string HoverId, bool UseCard = false, string? Label = null, Controls.PowerIconEntry? Icon = null);

/// <summary>The hero whose turn it is, as the Room layout's bottom bar names them: name, a line (class, level), HP, Wounds and the move left (null: none shown).</summary>
public sealed record HeroBarModel(string Name, string Line, int Hp, int MaxHp, int Wounds, int? MoveLeft);

/// <summary>Everything the turn bar shows (TurnBar and TurnBarStates boards). A plain object; the live one comes from the server's legal actions (M2.10).</summary>
public sealed record TurnBarModel(
    string HeroLetter,
    string HeroTint,
    ActionChipState Move,
    ActionChipState Standard,
    ActionChipState Minor,
    ActionChipState Reaction,
    IReadOnlyList<PowerSlotModel> Powers,
    bool SurgeAvailable,
    int SurgesLeft,
    string? LostTitle = null,
    string? LostText = null,
    bool MoveAvailable = true,
    HeroBarModel? Hero = null);

/// <summary>One creature in the aimed area as a small chip: its token and a short <paramref name="Short"/> (hit chance, or a dash without a line of sight). <paramref name="Name"/> and <paramref name="Text"/> are the hover text.</summary>
public sealed record TargetRowModel(string Name, string Text, bool HasLineOfSight, string Short = "");

/// <summary>The targeting panel: the creatures in the aimed area with hit chance, or "no line of sight"; Cancel and Confirm.</summary>
/// <paramref name="Note"/> is the line or two of explanation under the chips (damage of the one target, why it is out of reach).
public sealed record TargetsModel(string Heading, IReadOnlyList<TargetRowModel> Rows, bool CanConfirm = true, string ConfirmText = "Confirm", string? Note = null);

public enum LogTone { Hit, Miss, Hurt, Note, Good }

public sealed record LogRowModel(string Text, string Result, LogTone Tone, string HoverId, string? Power = null, bool RoundDivider = false, XpLogModel? Xp = null);

/// <summary>The combat log: rows of one round, newest last; the dice go in the tip, the consequence in the long hover.</summary>
public sealed record CombatLogModel(int Round, IReadOnlyList<LogRowModel> Rows);

/// <summary>A reaction the player is asked about (ReactionPrompt board).</summary>
public sealed record ReactionPromptModel(string HeroName, string ReactionName, string Situation);

/// <summary>The simple result overlay (M2.10) until the real result screens of M3: won or lost, and the way to a new fight.</summary>
public sealed record FightResultModel(bool Won, string Title, string Text, string ButtonText = "New fight");

public enum InitiativeState { Waiting, Acting, Done }

/// <summary>A creature in the turn order: a hero's letter and tint, or a skull for a creature; waiting, acting now, or already acted this round.</summary>
public sealed record InitiativeTokenModel(string Letter, string Tint, bool IsHero, InitiativeState State, string Name);

/// <summary>The turn order bar (CombatIlluminated board): the round and the creatures in the order set by initiative.</summary>
public sealed record InitiativeModel(int Round, IReadOnlyList<InitiativeTokenModel> Tokens);

public sealed record CombatScreenModel(
    int Round,
    string RoomLabel,
    TurnBarModel TurnBar,
    CombatGridState Grid,
    TargetsModel? Targets,
    CombatLogModel Log,
    ReactionPromptModel? Reaction = null,
    FightResultModel? Result = null,
    string? Notice = null,
    InitiativeModel? Initiative = null,
    string? RoomSubtitle = null,
    XpWarningModel? Xp = null,
    int? Loot = null,
    int? Essence = null);   // this floor's loot and essence in the dock head (board P2Room, plan M7.3); null outside a dungeon
