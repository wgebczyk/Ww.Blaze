namespace Ww.Blaze.Client.Avalonia.Models;

/// <summary>Room kinds that have rules behind them (decision D8): the start stairs, easy, normal and hard fights, the boss room; halls only connect.</summary>
public enum RoomKind { Hall, Start, Easy, Normal, Hard, Boss }

/// <summary>How much of a room the player knows: Seen (next to a visited room, drawn as "?"), Visited, or Revealed (fog off, never visited).</summary>
public enum RoomVisibility { Seen, Visited, Revealed }

/// <summary>An authored room drawing, as it lies on the map: one string per row, each character a square; <paramref name="Tiles"/> says what the rules see there ('w' wall, 'r' rubble, '.' floor).</summary>
public sealed record MapLook(string Name, IReadOnlyList<string> Rows, IReadOnlyDictionary<char, char> Tiles);

public sealed record MapRoom(string Id, int Col, int Row, RoomKind Kind, RoomVisibility Visibility, bool Cleared = false, bool HasParty = false, bool CanEnter = false, MapLook? Look = null);

/// <summary>A door or passage between two rooms. <see cref="Offset"/> places the door along the shared edge (0-8 of 12 steps, default 4 = centre).</summary>
public sealed record MapLink(string A, string B, double Offset = 4);

/// <summary>
/// What the dungeon map draws (DungeonMap board). Fog is "by omission" (architecture): only rooms the player may see are in the list, and
/// only the links between them. In M1 <c>MockDungeon</c> fills this; in M3 the server's snapshot does.
/// </summary>
public sealed class DungeonMapState
{
    public const int Columns = 10;
    public const int Rows = 8;

    public required IReadOnlyList<MapRoom> Rooms { get; init; }
    public required IReadOnlyList<MapLink> Links { get; init; }
    public bool FogOn { get; init; } = true;

    public MapRoom? Find(string id) => Rooms.FirstOrDefault(r => r.Id == id);
}

public sealed record MapPanelModel(string Title, string Seed, DungeonMapState Map, string FootNote);

public sealed record SurgePoolModel(int Left, int Max, string Note);

public sealed record BossDoorModel(int Cleared, int Needed, string Note);

public sealed record LegendRow(string Name, string Text);

/// <summary>A hero in the surge picker (live Dungeon screen): <paramref name="Why"/> says why a surge cannot go to this hero now.</summary>
public sealed record SurgeHeroModel(int Id, string Name, int Hp, int MaxHp, int Wounds, bool CanHeal, string? Why);

/// <summary>How the level ended, for the frame and the title of the result screen: Cleared (gold), Left (gold, no boss), Failed (Danger).</summary>
public enum ResultTone { Cleared, Left, Failed }

/// <summary>One line of the Rewards panel; <paramref name="Big"/> is the 26 px total, <paramref name="DividerBefore"/> draws the thin rule above it, <paramref name="TipId"/> carries a tip,
/// <paramref name="Essence"/> draws the essence gem instead of the loot coin.</summary>
public sealed record ResultRowModel(string Label, string Value, bool Big = false, bool DividerBefore = false, string? TipId = null, bool Essence = false);

/// <summary>A hero row of the Wounds panel: a gold row for a hero with new Wounds, a dim one for the others. <paramref name="AtLimit"/>: the hero is at the Wound cap.</summary>
public sealed record ResultHeroModel(string Name, string Tint, int NewWounds, bool AtLimit, ResultXpModel? Xp = null, int Wounds = 0, int WoundCap = 3);

/// <summary>A hero's XP on the result screen (M6.8): the bar with what this level added, and where it came from.</summary>
public sealed record ResultXpModel(XpBarModel Bar, int FromLevel, int Level, int Kills, int Bonus, XpRateKind Rate, int Percent);

/// <summary>
/// The level result (LevelResultIlluminated, LevelFailedIlluminated): the title and subtitle, the Rewards rows, the hero rows of the Wounds panel, and the next-step bar (what is next, the cure estimate,
/// an optional secondary button and the primary one).
/// </summary>
public sealed record LevelResultScreenModel(ResultTone Tone, string Title, string Subtitle, IReadOnlyList<ResultRowModel> Rewards, IReadOnlyList<ResultHeroModel> Heroes,
    string NextText, string? NextNote, string? SecondaryButton, string PrimaryButton, string Breadcrumb, int Loot);

/// <summary>One of the three facts on the gate warning (a Level 1 frame): a small label, a bold value, and the tip id that carries its text (tip after 0.15 s, details after 2.5 s).</summary>
public sealed record GateFactModel(string Label, string Value, string TipId);

/// <summary>The gate-boss warning (GateBossIlluminated), shown before a final boss: the eyebrow and title, the warning line, three facts, the party summary (HP with the Wounds taken off, Wounds, surges left) and
/// whether the Leave button has been clicked once.</summary>
public sealed record GateBossModel(string Eyebrow, string Title, string Warning, IReadOnlyList<GateFactModel> Facts, string PartyHp, int Wounds, string SurgesLeft, bool LeaveArmed);

/// <summary>The live parts are optional: the picker (null = closed), the level-over panel, the second click of Leave level, a refusal or hint.</summary>
public sealed record DungeonScreenModel(
    MapPanelModel Map,
    SurgePoolModel Surges,
    BossDoorModel BossDoor,
    string HereTitle,
    string HereText,
    IReadOnlyList<LegendRow> Legend,
    string LeaveNote,
    IReadOnlyList<SurgeHeroModel>? SurgeHeroes = null,
    bool LeaveArmed = false,
    string? Notice = null,
    GateBossModel? Gate = null,
    string? LevelLabel = null,
    string? Subtitle = null,
    int Loot = 0,
    int Essence = 0,
    XpWarningModel? Xp = null,
    bool ShowHint = true);
