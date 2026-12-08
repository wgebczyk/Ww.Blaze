namespace Ww.Blaze.Protocol;

// The words on the wire, for both sides. They stay plain strings in the JSON (a JavaScript client reads them as they are).

/// <summary>What the player is doing (<see cref="Welcome.Mode"/>).</summary>
public static class WireModes
{
    public const string Menu = "menu", Dungeon = "dungeon", Combat = "combat", Result = "result", World = "world", LevelUp = "levelUp", HeroJoins = "heroJoins", Epilogue = "epilogue";
    public const string Town = WireScreens.Town, Temple = WireScreens.Temple, PartyHall = WireScreens.PartyHall, Forge = WireScreens.Forge, Stash = WireScreens.Stash;
}

/// <summary>The town's places: what <see cref="OpenTownScreenCmd"/> asks for, <c>"town"</c> being the square.</summary>
public static class WireScreens
{
    public const string Town = "town", Temple = "temple", PartyHall = "partyHall", Forge = "forge", Stash = "stash";
}

/// <summary>Where a level stands (<see cref="DungeonSnapshot.Phase"/>).</summary>
public static class WirePhases
{
    public const string Map = "map", Fight = "fight", Result = "result";
}
