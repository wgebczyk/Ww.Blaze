using Ww.Blaze.Client.Avalonia.Models;

namespace Ww.Blaze.Client.Avalonia.Mock;

/// <summary>
/// Mock dungeon level for M1 (decision D1): the canvas's level layout reduced to the rules-backed room types (D8: start, easy, normal
/// and hard fight, boss; fountain, chest, shrine, trap hall and stairs down are left out). Fog is worked out here from "visited" and
/// "cleared" lists; in M3 the server sends only what the player may see. The names and numbers are the canvas's, made up.
/// </summary>
public static class MockDungeon
{
    private static readonly (string Id, int Col, int Row, RoomKind Kind)[] Nodes =
    [
        ("U", 0, 3, RoomKind.Start), ("B1", 1, 3, RoomKind.Normal), ("J1", 2, 3, RoomKind.Hall), ("G1", 3, 3, RoomKind.Easy), ("J2", 4, 3, RoomKind.Hall),
        ("B2", 5, 3, RoomKind.Normal), ("J3", 6, 3, RoomKind.Hall), ("E1", 7, 3, RoomKind.Hard), ("X", 8, 3, RoomKind.Boss),
        ("J4", 2, 2, RoomKind.Hall), ("G2", 3, 2, RoomKind.Easy), ("J6", 4, 2, RoomKind.Hall), ("B3", 5, 2, RoomKind.Normal),
        ("J7", 2, 4, RoomKind.Hall), ("G3", 1, 4, RoomKind.Easy), ("J8", 2, 5, RoomKind.Hall), ("B6", 3, 4, RoomKind.Normal), ("B5", 3, 5, RoomKind.Normal),
        ("J9", 4, 4, RoomKind.Hall), ("E2", 5, 4, RoomKind.Hard), ("G4", 6, 4, RoomKind.Easy), ("G5", 4, 5, RoomKind.Easy),
        ("K1", 2, 6, RoomKind.Hall), ("G6", 3, 6, RoomKind.Easy), ("K2", 4, 6, RoomKind.Hall), ("B7", 1, 6, RoomKind.Normal), ("B8", 4, 7, RoomKind.Normal),
    ];

    private static readonly (string A, string B, double Offset)[] Edges =
    [
        ("U", "B1", 4), ("B1", "J1", 4), ("J1", "G1", 4), ("G1", "J2", 4), ("J2", "B2", 4), ("B2", "J3", 4), ("J3", "E1", 4), ("E1", "X", 4),
        ("J1", "J4", 4), ("J4", "G2", 4), ("G2", "G1", 4), ("J2", "J6", 4), ("J6", "B3", 4), ("B3", "B2", 4),
        ("J1", "J7", 4), ("J7", "G3", 4), ("J7", "J8", 4), ("J7", "B6", 3), ("B6", "G1", 6), ("B6", "B5", 2), ("J8", "B5", 4), ("J8", "K1", 4),
        ("J9", "J2", 4), ("J9", "E2", 4), ("E2", "B2", 4), ("E2", "G4", 4), ("G4", "J3", 4), ("J9", "G5", 4), ("G5", "B5", 4),
        ("K2", "G5", 4), ("K2", "G6", 4), ("G6", "K1", 4), ("K1", "B7", 4), ("K2", "B8", 4),
    ];

    private static readonly HashSet<string> Visited = ["U", "B1", "J1", "G1", "J2", "J4", "G2", "J7", "G3", "J8", "B6"];
    private static readonly HashSet<string> Cleared = ["B1", "G1", "G2", "G3"];
    private const string Party = "B6";

    public static DungeonMapState Map(bool fogOn = true)
    {
        var neighbours = Nodes.ToDictionary(n => n.Id, _ => new List<string>());
        foreach (var (a, b, _) in Edges) { neighbours[a].Add(b); neighbours[b].Add(a); }

        var mode = new Dictionary<string, RoomVisibility>();
        foreach (var n in Nodes)
        {
            if (!fogOn) mode[n.Id] = Visited.Contains(n.Id) ? RoomVisibility.Visited : RoomVisibility.Revealed;
            else if (Visited.Contains(n.Id)) mode[n.Id] = RoomVisibility.Visited;
        }
        if (fogOn)
            foreach (var id in Visited)
                foreach (var o in neighbours[id])
                    mode.TryAdd(o, RoomVisibility.Seen);

        bool Shown(string a, string b)
        {
            if (!mode.TryGetValue(a, out var ma) || !mode.TryGetValue(b, out var mb)) return false;
            if (ma == RoomVisibility.Seen && mb != RoomVisibility.Visited) return false;
            if (mb == RoomVisibility.Seen && ma != RoomVisibility.Visited) return false;
            return true;
        }

        var rooms = Nodes.Where(n => mode.ContainsKey(n.Id))
            .Select(n => new MapRoom(n.Id, n.Col, n.Row, n.Kind, mode[n.Id], Cleared.Contains(n.Id), n.Id == Party))
            .ToList();
        var links = Edges.Where(e => Shown(e.A, e.B)).Select(e => new MapLink(e.A, e.B, e.Offset)).ToList();
        return new DungeonMapState { Rooms = rooms, Links = links, FogOn = fogOn };
    }

    public static MapPanelModel Panel(bool fogOn = true) => new("Level 5 map", "7F3A21", Map(fogOn),
        fogOn
            ? "You see visited tiles and the tiles their doors lead to. Plain halls have no event. Click an adjacent tile or press WASD to move."
            : "Whole level shown, as after a map scroll or when the level ends. Dashed tiles were never visited.");

    public static DungeonScreenModel Screen(bool fogOn = true) => new(
        Panel(fogOn),
        new SurgePoolModel(14, 20, "About 2 surges per fight."),
        new BossDoorModel(4, 6, "Clear 6 rooms to open the boss door."),
        "Barracks", "Two monsters wait inside. Step in to fight, or go back the way you came.",
        [
            new("Stairs up", "start; leave and keep half the loot"),
            new("Guard post", "easy fight"),
            new("Barracks", "normal fight"),
            new("Elite lair", "hard fight"),
            new("Boss room", "ends the level; door after 6 rooms"),
        ],
        "Leave now and keep half the loot: 42 of 85.",
        LevelLabel: "Level 5 of 5", Subtitle: "Cinder Vault · final boss level", Loot: 85, Essence: 6);
}
