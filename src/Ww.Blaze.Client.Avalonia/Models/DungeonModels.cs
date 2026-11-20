namespace Ww.Blaze.Client.Avalonia.Models;

/// <summary>Room kinds that have rules behind them (decision D8): the start stairs, easy, normal and hard fights, the boss room; halls only connect.</summary>
public enum RoomKind { Hall, Start, Easy, Normal, Hard, Boss }

/// <summary>How much of a room the player knows: Seen (next to a visited room, drawn as "?"), Visited, or Revealed (fog off, never visited).</summary>
public enum RoomVisibility { Seen, Visited, Revealed }

public sealed record MapRoom(string Id, int Col, int Row, RoomKind Kind, RoomVisibility Visibility, bool Cleared = false, bool HasParty = false);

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

public sealed record DungeonScreenModel(
    MapPanelModel Map,
    SurgePoolModel Surges,
    BossDoorModel BossDoor,
    string HereTitle,
    string HereText,
    IReadOnlyList<LegendRow> Legend,
    string LeaveNote);
