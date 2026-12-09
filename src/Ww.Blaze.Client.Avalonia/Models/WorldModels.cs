namespace Ww.Blaze.Client.Avalonia.Models;

public enum WorldNodeState { Normal, Current, Locked }

/// <summary>One medallion of the world map: the town first, then the dungeons in order.</summary>
public sealed record WorldNodeModel(string Name, string Voice, WorldNodeState State, XpWarningModel? Xp = null);

/// <summary>The panel beside the map: the current dungeon's progress and facts, the Wounds warning, and the two buttons.</summary>
public sealed record WorldPanelModel(
    string Eyebrow, string Title, int Levels, int Cleared, string ProgressText, string Rooms, string BossDoor, string Pool,
    string? Warning, string EnterLabel, bool CanEnter, bool CanGoToTown, string TownText,
    string? LevelChoice = null, bool CanEarlier = false, bool CanLater = false,
    string? XpRate = null, XpWarningModel? Xp = null, string? TownTip = null);

public sealed record WorldScreenModel(IReadOnlyList<WorldNodeModel> Nodes, WorldPanelModel Panel);

/// <summary>The M1 canvas content of the world map (made-up text; the gallery shows it).</summary>
public static class MockWorld
{
    public static WorldScreenModel Model { get; } = new(
        [
            new("Town", "temple, forge, party hall", WorldNodeState.Normal),
            new("Cinder Vault", "levels 6 to 10, 4 cleared", WorldNodeState.Current),
            new("Hollow Mine", "levels 11 to 14, locked", WorldNodeState.Locked),
            new("Drowned Crypt", "levels 15 to 19, locked", WorldNodeState.Locked),
            new("Glass Spire", "levels 20 to 24, locked", WorldNodeState.Locked),
            new("Ember Throne", "levels 25 to 30, locked", WorldNodeState.Locked),
        ],
        new("Dungeon 1 of 5 · levels 6 to 10", "Cinder Vault", 5, 4, "Level 5 is next, and it ends in the final boss.", "10", "6 rooms", "20",
            "3 Wounds in the party. Full HP for the final boss is worth a trip to the temple.", "Enter level 5", true, true,
            "Town visit: 54 loot, paid on arrival.", TownTip: "A visit costs 54 loot, plus 18 for each Wound cured. The fee is paid when you arrive. Wounds you do not cure keep your maximum HP lower."));
}
