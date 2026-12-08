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

/// <summary>
/// Why a message was not taken: <see cref="Refused.Reason"/> and <see cref="CommandResult.Refusal"/> (A2). A command is always answered with a
/// <see cref="CommandResult"/>; any other message with its reply or a <see cref="Refused"/>. A guard (the message does not fit the mode) gives the mode as detail.
/// The codes of the rules are the names of their refusal enums (campaign, dungeon, sockets, forge, fight engine); every one of them is listed here (a test checks it).
/// </summary>
public static class Refusals
{
    // the connection
    public const string HelloTimeout = "HelloTimeout", HelloExpected = "HelloExpected", ProtocolVersion = "ProtocolVersion", BadToken = "BadToken", BadMessage = "BadMessage",
        AlreadyHello = "AlreadyHello", InternalError = "InternalError", UnknownMessage = "UnknownMessage";

    // the session's guards: the message does not fit where the player is
    public const string WrongMode = "WrongMode", NoCampaign = "NoCampaign", NoLevel = "NoLevel", NoFight = "NoFight", NoBossWarning = "NoBossWarning",
        NothingToContinue = "NothingToContinue", HasParty = "HasParty", NotAvailable = "NotAvailable";

    // the session's own checks
    public const string UnknownHero = "UnknownHero", UnknownScreen = "UnknownScreen", PartyNotReady = "PartyNotReady", CampaignRefused = "CampaignRefused",
        BadEntry = "BadEntry", BadLevel = "BadLevel", BadRooms = "BadRooms", UnknownPreset = "UnknownPreset", BadWounds = "BadWounds",
        BadAura = "BadAura", BadRacePoint = "BadRacePoint", BadClassPoint = "BadClassPoint", UnknownClass = "UnknownClass", UnknownRace = "UnknownRace";

    // the campaign's rules
    public const string LevelNotAvailable = "LevelNotAvailable", NothingToCure = "NothingToCure", CannotAfford = "CannotAfford", NothingToChange = "NothingToChange",
        BadAttributes = "BadAttributes", Locked = "Locked", QuestsOpen = "QuestsOpen", BadOutcome = "BadOutcome";

    // the dungeon's rules
    public const string WrongPhase = "WrongPhase", NotNextDoor = "NotNextDoor", BossDoorShut = "BossDoorShut", BossWarning = "BossWarning", NobodyStanding = "NobodyStanding",
        FullHp = "FullHp", NoSurge = "NoSurge", HeroOut = "HeroOut", UnknownRoom = "UnknownRoom", FightRefused = "FightRefused";

    // the loadouts' rules (runes, upgrades, the forge) and a new hero's name
    public const string NoUpgradeToPick = "NoUpgradeToPick", PowerFull = "PowerFull", NotInStash = "NotInStash", NotEnoughEssence = "NotEnoughEssence", NoFreeSocket = "NoFreeSocket",
        CategoryTaken = "CategoryTaken", ItemNotWorn = "ItemNotWorn", NotOnWeaponList = "NotOnWeaponList", NeedsDefenseRune = "NeedsDefenseRune", NeedsMovementKind = "NeedsMovementKind",
        NeedsShapeRune = "NeedsShapeRune", NoSuchTarget = "NoSuchTarget", EncounterOnly = "EncounterOnly", NotOnArea = "NotOnArea", AlreadyOngoing = "AlreadyOngoing",
        UnknownRune = "UnknownRune", BadTier = "BadTier", UnknownTarget = "UnknownTarget", NotSocketed = "NotSocketed", NameEmpty = "NameEmpty", NameTooLong = "NameTooLong", NameCharacters = "NameCharacters";

    // the fight engine's rules
    public const string FightOver = "FightOver", NotAHeroTurn = "NotAHeroTurn", UnknownPower = "UnknownPower", PowerUsed = "PowerUsed", ActionSpent = "ActionSpent",
        NoMovementLeft = "NoMovementLeft", BadPath = "BadPath", TooFar = "TooFar", BadTarget = "BadTarget", NoTargets = "NoTargets", NoLineOfSight = "NoLineOfSight",
        Dazed = "Dazed", NotAllowed = "NotAllowed", ReactionPending = "ReactionPending", NoReactionPending = "NoReactionPending";
}
