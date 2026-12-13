using System.Text.Json.Serialization;

namespace Ww.Blaze.Protocol;

/// <summary>The wire version. Raised when a message changes in a way an older client cannot read.</summary>
public static class ProtocolInfo
{
    public const int Version = 1;
}

/// <summary>A square of the field: column from the left, row from the top.</summary>
public readonly record struct Square(int X, int Y);

// ===================================================================================== client -> server

/// <summary>
/// Anything the client sends. Every message carries <see cref="Seq"/>, the client's own counter from 1 (the server echoes it as <c>replyTo</c>).
/// JSON: one object with a <c>type</c> discriminator and camelCase names. Creatures are named by <see cref="UnitDto.Id"/>, powers by the attack id.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(Hello), "hello")]
[JsonDerivedType(typeof(StartSandboxEncounter), "startSandboxEncounter")]
[JsonDerivedType(typeof(StartSandboxLevel), "startSandboxLevel")]
[JsonDerivedType(typeof(StartSandboxCampaign), "startSandboxCampaign")]
[JsonDerivedType(typeof(EnterLevelCmd), "enterLevel")]
[JsonDerivedType(typeof(GoToTownCmd), "goToTown")]
[JsonDerivedType(typeof(EnterQuestCmd), "enterQuest")]
[JsonDerivedType(typeof(LeaveTownCmd), "leaveTown")]
[JsonDerivedType(typeof(OpenTownScreenCmd), "openTownScreen")]
[JsonDerivedType(typeof(CureCmd), "cure")]
[JsonDerivedType(typeof(RespecCmd), "respec")]
[JsonDerivedType(typeof(ForgeRuneCmd), "forgeRune")]
[JsonDerivedType(typeof(ForgeQuery), "forge")]
[JsonDerivedType(typeof(RespecPreviewQuery), "respecPreview")]
[JsonDerivedType(typeof(SocketRuneCmd), "socketRune")]
[JsonDerivedType(typeof(UnsocketRuneCmd), "unsocketRune")]
[JsonDerivedType(typeof(MoveRuneCmd), "moveRune")]
[JsonDerivedType(typeof(BreakRuneCmd), "breakRune")]
[JsonDerivedType(typeof(MoveToRoomCmd), "moveToRoom")]
[JsonDerivedType(typeof(EnterBossCmd), "enterBoss")]
[JsonDerivedType(typeof(SpendSurgesCmd), "spendSurges")]
[JsonDerivedType(typeof(LeaveLevelCmd), "leaveLevel")]
[JsonDerivedType(typeof(ContinueCmd), "continue")]
[JsonDerivedType(typeof(MoveCmd), "move")]
[JsonDerivedType(typeof(UsePowerCmd), "usePower")]
[JsonDerivedType(typeof(UseSurgeCmd), "useSurge")]
[JsonDerivedType(typeof(EndTurnCmd), "endTurn")]
[JsonDerivedType(typeof(ReactCmd), "react")]
[JsonDerivedType(typeof(DeclineCmd), "decline")]
[JsonDerivedType(typeof(PreviewMoveQuery), "previewMove")]
[JsonDerivedType(typeof(InspectEnemyMoveQuery), "inspectEnemyMove")]
[JsonDerivedType(typeof(PreviewPowerQuery), "previewPower")]
[JsonDerivedType(typeof(PreviewApproachQuery), "previewApproach")]
[JsonDerivedType(typeof(LegalActionsQuery), "legalActions")]
[JsonDerivedType(typeof(AuraZonesQuery), "auraZones")]
[JsonDerivedType(typeof(BossWarningQuery), "bossWarning")]
[JsonDerivedType(typeof(HeroSheetQuery), "heroSheet")]
[JsonDerivedType(typeof(WorldSummaryQuery), "worldSummary")]
[JsonDerivedType(typeof(NewGameCmd), "newGame")]
[JsonDerivedType(typeof(HeroOptionsQuery), "heroOptions")]
[JsonDerivedType(typeof(HeroPreviewQuery), "heroPreview")]
[JsonDerivedType(typeof(CreateHeroCmd), "createHero")]
[JsonDerivedType(typeof(PickUpgradeCmd), "pickUpgrade")]
[JsonDerivedType(typeof(LeaveLevelUpCmd), "leaveLevelUp")]
[JsonDerivedType(typeof(WelcomeHeroCmd), "welcomeHero")]
[JsonDerivedType(typeof(LeaveEpilogueCmd), "leaveEpilogue")]
public abstract record ClientMessage(long Seq);

/// <summary>The first message of a connection: the device token (M2.8) and the content version the client knows (the hash of its catalog).</summary>
public sealed record Hello(long Seq, string Token, string? ContentVersion = null, int ProtocolVersion = ProtocolInfo.Version) : ClientMessage(Seq);

/// <summary>Development only (decision D12): starts a fight for testing. <paramref name="PartyPreset"/> names a preset party, <paramref name="RoomSeed"/> fixes the room and the dice.
/// <paramref name="Entry"/> is the door the party comes in by ("west", "north", "east", "south"; west when null).</summary>
public sealed record StartSandboxEncounter(long Seq, int Level, string PartyPreset, long RoomSeed, string? Entry = null) : ClientMessage(Seq);

/// <summary>Development only (decision D12): starts a whole dungeon level for testing (M3.4). <paramref name="Seed"/> fixes the map and every roll; <paramref name="Rooms"/> is the number of fight rooms (8 to 12 by the rules).
/// The server answers with a <see cref="DungeonSnapshot"/>.</summary>
public sealed record StartSandboxLevel(long Seq, int Level, string PartyPreset, long Seed, int Rooms = 10, bool FinalBoss = false) : ClientMessage(Seq);

/// <summary>Development only (decision D12): starts a campaign for testing (M4.2): the preset party standing on the world map with <paramref name="HighestCleared"/> levels behind it (the
/// dungeons before it are open) and <paramref name="Loot"/> in hand. The server answers with a <see cref="WorldSnapshot"/>.</summary>
public sealed record StartSandboxCampaign(long Seq, string PartyPreset, int HighestCleared = 5, double Loot = 0, IReadOnlyList<int>? Wounds = null, double Essence = 0, IReadOnlyList<string>? Runes = null, int FreeUndo = 0) : ClientMessage(Seq);

// ---- world commands: on the world map. Answered by CommandResult, then a DungeonSnapshot.

/// <summary>Enter a dungeon level from the world map. Only the next level of an open dungeon is allowed (refusal <c>LevelNotAvailable</c>).</summary>
public sealed record EnterLevelCmd(long Seq, int Level) : ClientMessage(Seq);

// ---- town commands (M4.3). Answered by CommandResult, then a TownSnapshot (or a WorldSnapshot when the party leaves).

/// <summary>World map to the town. The visit fee is paid on arrival, as far as the loot reaches.</summary>
public sealed record GoToTownCmd(long Seq) : ClientMessage(Seq);

/// <summary>From the town, start the prologue quest that unlocks <paramref name="Place"/> ("temple", "forge" or "partyHall"). Any order; only a place still locked.</summary>
public sealed record EnterQuestCmd(long Seq, string Place) : ClientMessage(Seq);

/// <summary>Town to the world map.</summary>
public sealed record LeaveTownCmd(long Seq) : ClientMessage(Seq);

/// <summary>From the town to one of its screens ("temple", "partyHall", "forge" and "stash" until they are built), or back to the town ("town").</summary>
public sealed record OpenTownScreenCmd(long Seq, string Screen) : ClientMessage(Seq);

/// <summary>In the temple: cure all Wounds of one hero, or of the whole party when <paramref name="Hero"/> is null. Refused with <c>NothingToCure</c> or <c>CannotAfford</c>.</summary>
public sealed record CureCmd(long Seq, int? Hero = null) : ClientMessage(Seq);

// ---- party hall (M4.6): respec. In the party hall only; the preview changes nothing.

/// <summary>What a new distribution of one hero's attribute points would do (an attribute left out stays as it is, so a query with none asks about the hero as he is): the numbers, the gear that would stop fitting, the price. Answered with a <see cref="RespecPreviewReply"/> (refused with <c>WrongMode</c> outside the party hall).</summary>
public sealed record RespecPreviewQuery(long Seq, int Hero, int? Might = null, int? Agility = null, int? Mind = null) : ClientMessage(Seq);

/// <summary>Gives one hero the attributes. Free when his free undo covers every moved point, otherwise the respec price. Refused: <c>WrongMode</c>, <c>UnknownHero</c>, <c>BadAttributes</c>, <c>NothingToChange</c>, <c>CannotAfford</c>.
/// Answered by CommandResult, then a TownSnapshot.</summary>
public sealed record RespecCmd(long Seq, int Hero, int Might, int Agility, int Mind) : ClientMessage(Seq);

// ---- forge and stash (M4.7): in the forge or the stash screen only. Breaking a rune is the M4.5 <see cref="BreakRuneCmd"/>.

/// <summary>The forge's list: every rune with the price of each tier, the stash and the essence. Answered with a <see cref="ForgeReply"/> (refused with <c>WrongMode</c> outside the forge and the stash).</summary>
public sealed record ForgeQuery(long Seq) : ClientMessage(Seq);

/// <summary>Forges a rune of a kind and tier for its price in essence; it lands in the stash. Refused: <c>WrongMode</c>, <c>UnknownRune</c>, <c>BadTier</c>, <c>NotEnoughEssence</c>.
/// Answered by CommandResult, then a TownSnapshot.</summary>
public sealed record ForgeRuneCmd(long Seq, string Def, int Tier) : ClientMessage(Seq);

// ---- rune commands (M4.5): in the town only. Answered by CommandResult; ask for the sheet again to see the result. Targets are socket ids as in <see cref="HeroSheetQuery"/>.

/// <summary>Stash to socket.</summary>
public sealed record SocketRuneCmd(long Seq, int Hero, int Serial, string Target) : ClientMessage(Seq);

/// <summary>Socket to stash.</summary>
public sealed record UnsocketRuneCmd(long Seq, int Hero, int Serial) : ClientMessage(Seq);

/// <summary>Socket to another socket of the same hero. Free.</summary>
public sealed record MoveRuneCmd(long Seq, int Hero, int Serial, string Target) : ClientMessage(Seq);

/// <summary>Break a rune (from the stash, or out of any hero's socket) for half its forge price in essence.</summary>
public sealed record BreakRuneCmd(long Seq, int Serial) : ClientMessage(Seq);

// ---- dungeon commands: between fights, on the map. Answered by CommandResult, then a fresh DungeonSnapshot (or a CombatSnapshot when a fight starts).

/// <summary>Walk into a room next to the current one. An uncleared fight room starts the fight. The boss room is entered with <see cref="EnterBossCmd"/>, so a client can warn first (M3.6).</summary>
public sealed record MoveToRoomCmd(long Seq, string RoomId) : ClientMessage(Seq);

/// <summary>Walk into the boss room next to the current one; refused while the boss door is shut. Before a final boss the server refuses it with <c>BossWarning</c> until the player has seen
/// the gate warning and says <paramref name="Confirmed"/> (milestone M3.6); the warning's facts come from <see cref="BossWarningQuery"/>.</summary>
public sealed record EnterBossCmd(long Seq, bool Confirmed = false) : ClientMessage(Seq);

/// <summary>Spend surges between fights: one for each hero in <paramref name="Heroes"/>, in order (a hero twice gets two). Empty: one surge for the hero with the lowest HP fraction.
/// The free surge of the last fight goes first, then the pool. Stops at the first refusal; what was done stays done.</summary>
public sealed record SpendSurgesCmd(long Seq, IReadOnlyList<int>? Heroes = null) : ClientMessage(Seq);

/// <summary>Leave the level from the map; the party keeps half the loot.</summary>
public sealed record LeaveLevelCmd(long Seq) : ClientMessage(Seq);

/// <summary>Leave a finished fight (the fight view stays until the player does) and go back to the dungeon map, or to the level result; after a level result, back to the menu.</summary>
public sealed record ContinueCmd(long Seq) : ClientMessage(Seq);

// ---- commands: intents that change the fight. Answered by CommandResult, then the events they caused.

/// <summary>Walk: the squares after the current one, in order. <paramref name="ShiftForPower"/>: the walk includes the shift before the attack of that power.</summary>
public sealed record MoveCmd(long Seq, IReadOnlyList<Square> Path, string? ShiftForPower = null, bool Dash = false) : ClientMessage(Seq);

/// <summary>Use a power: <paramref name="Target"/> for a melee or ranged attack, <paramref name="Origin"/> for a blast corner or an area centre, neither for a burst.</summary>
public sealed record UsePowerCmd(long Seq, string AttackId, int? Target = null, Square? Origin = null, bool Mastery = false) : ClientMessage(Seq);

public sealed record UseSurgeCmd(long Seq, int? Revive = null) : ClientMessage(Seq);
public sealed record EndTurnCmd(long Seq) : ClientMessage(Seq);

/// <summary>Take the pending reaction (the hero and the reaction id of the prompt).</summary>
public sealed record ReactCmd(long Seq, int Reactor, string ReactionId) : ClientMessage(Seq);
public sealed record DeclineCmd(long Seq) : ClientMessage(Seq);

// ---- queries: read-only, answered by a reply (architecture 7.3).

/// <summary><paramref name="Dash"/>: where the hero could walk if it also spent the standard action on a second move (the squares past the plain reach are the dash).</summary>
public sealed record PreviewMoveQuery(long Seq, string? ShiftForPower = null, bool Dash = false) : ClientMessage(Seq);
/// <summary>Returns a unit's movement range if revealed (heroes, Known types, or passed Perception).</summary>
public sealed record InspectEnemyMoveQuery(long Seq, int UnitId) : ClientMessage(Seq);
public sealed record PreviewPowerQuery(long Seq, string AttackId, bool Mastery = false) : ClientMessage(Seq);
/// <summary>Where the hero can walk to use a power on the square <paramref name="At"/> (single and area powers). Answered with an <see cref="ApproachPreviewReply"/>.</summary>
public sealed record PreviewApproachQuery(long Seq, string AttackId, Square At) : ClientMessage(Seq);
public sealed record LegalActionsQuery(long Seq) : ClientMessage(Seq);
public sealed record AuraZonesQuery(long Seq) : ClientMessage(Seq);

/// <summary>The hero sheet of one hero (M4.5), with the stash runes marked by whether they fit <paramref name="Target"/> (a socket id: <c>armor:body</c>, <c>armor:helmet</c>, <c>armor:belt</c>, <c>weapon</c>,
/// <c>power:&lt;id&gt;</c>; null: the hero's first power). Answered in every mode of a campaign.</summary>
public sealed record HeroSheetQuery(long Seq, int Hero, string? Target = null) : ClientMessage(Seq);

/// <summary>What the main menu shows about the player's world (M5.1). Answered in every mode.</summary>
public sealed record WorldSummaryQuery(long Seq) : ClientMessage(Seq);

/// <summary>Throws the player's world away (the client asks "are you sure" first): the saved level, the campaign, the party. Answered by CommandResult; the player is in the menu with no world after it.</summary>
public sealed record NewGameCmd(long Seq) : ClientMessage(Seq);

/// <summary>The races and classes a new hero can be made from (M5.2). Answered in every mode.</summary>
public sealed record HeroOptionsQuery(long Seq) : ClientMessage(Seq);

/// <summary>The starting numbers of a hero made from these picks, or why they are not allowed (M5.2).</summary>
public sealed record HeroPreviewQuery(long Seq, HeroPickDto Pick) : ClientMessage(Seq);

/// <summary>Recruits the first hero of a world with no party (M5.2): the world is then on the world map at level 1. Answered by CommandResult (refusals: the pick's problem, "HasParty"), then a WorldSnapshot.</summary>
public sealed record CreateHeroCmd(long Seq, HeroPickDto Pick) : ClientMessage(Seq);

// ---- level up (M5.3). The attribute points are moved with RespecPreviewQuery and RespecCmd (free, the new points only); the snapshot is sent again after every command.

/// <summary>The upgrade pick: one more socket on a class power. Answered by CommandResult, then a fresh <see cref="LevelUpSnapshot"/>.</summary>
public sealed record PickUpgradeCmd(long Seq, int Hero, string PowerId) : ClientMessage(Seq);

/// <summary>Confirm or Decide later: back to the world map. Answered by CommandResult, then a WorldSnapshot.</summary>
public sealed record LeaveLevelUpCmd(long Seq) : ClientMessage(Seq);

/// <summary>The prologue's "a hero joins" screen is read: on to the world map. Answered by CommandResult, then a WorldSnapshot.</summary>
public sealed record WelcomeHeroCmd(long Seq) : ClientMessage(Seq);

/// <summary>Leaves the epilogue for the world map (M5.5). Answered by CommandResult, then a WorldSnapshot.</summary>
public sealed record LeaveEpilogueCmd(long Seq) : ClientMessage(Seq);

/// <summary>The facts of the gate warning (M3.6): what the player is about to walk into. Answered only on the map, next to an open boss door, on a final-boss level.</summary>
public sealed record BossWarningQuery(long Seq) : ClientMessage(Seq);

// ===================================================================================== server -> client

/// <summary>
/// Anything the server sends. <see cref="Seq"/> counts up from 1 over the whole connection (snapshots, events, replies alike), so a client sees a gap at once.
/// A reconnect needs no replay: the server sends a fresh snapshot and the events follow it.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(Welcome), "welcome")]
[JsonDerivedType(typeof(CombatSnapshot), "combatSnapshot")]
[JsonDerivedType(typeof(DungeonSnapshot), "dungeonSnapshot")]
[JsonDerivedType(typeof(WorldSnapshot), "worldSnapshot")]
[JsonDerivedType(typeof(TownSnapshot), "townSnapshot")]
[JsonDerivedType(typeof(LevelUpSnapshot), "levelUpSnapshot")]
[JsonDerivedType(typeof(HeroJoinsSnapshot), "heroJoinsSnapshot")]
[JsonDerivedType(typeof(EpilogueSnapshot), "epilogueSnapshot")]
[JsonDerivedType(typeof(CommandResult), "commandResult")]
[JsonDerivedType(typeof(Refused), "refused")]
[JsonDerivedType(typeof(MovePreviewReply), "movePreview")]
[JsonDerivedType(typeof(EnemyMovePreviewReply), "enemyMovePreview")]
[JsonDerivedType(typeof(PowerPreviewReply), "powerPreview")]
[JsonDerivedType(typeof(ApproachPreviewReply), "approachPreview")]
[JsonDerivedType(typeof(LegalActionsReply), "legalActionsReply")]
[JsonDerivedType(typeof(AuraZonesReply), "auraZonesReply")]
[JsonDerivedType(typeof(BossWarningReply), "bossWarningReply")]
[JsonDerivedType(typeof(HeroSheetReply), "heroSheetReply")]
[JsonDerivedType(typeof(RespecPreviewReply), "respecPreviewReply")]
[JsonDerivedType(typeof(ForgeReply), "forgeReply")]
[JsonDerivedType(typeof(WorldSummaryReply), "worldSummaryReply")]
[JsonDerivedType(typeof(HeroOptionsReply), "heroOptionsReply")]
[JsonDerivedType(typeof(HeroPreviewReply), "heroPreviewReply")]
[JsonDerivedType(typeof(FightStartedEvent), "fightStarted")]
[JsonDerivedType(typeof(RoundStartedEvent), "roundStarted")]
[JsonDerivedType(typeof(TurnStartedEvent), "turnStarted")]
[JsonDerivedType(typeof(TurnSkippedEvent), "turnSkipped")]
[JsonDerivedType(typeof(TurnEndedEvent), "turnEnded")]
[JsonDerivedType(typeof(PerceptionCheckedEvent), "perceptionChecked")]
[JsonDerivedType(typeof(UnitMovedEvent), "unitMoved")]
[JsonDerivedType(typeof(PowerUsedEvent), "powerUsed")]
[JsonDerivedType(typeof(AttackRolledEvent), "attackRolled")]
[JsonDerivedType(typeof(DamageDealtEvent), "damageDealt")]
[JsonDerivedType(typeof(HealedEvent), "healed")]
[JsonDerivedType(typeof(SurgeUsedEvent), "surgeUsed")]
[JsonDerivedType(typeof(UnitDownedEvent), "unitDowned")]
[JsonDerivedType(typeof(XpSharedEvent), "xpShared")]
[JsonDerivedType(typeof(StatusAppliedEvent), "statusApplied")]
[JsonDerivedType(typeof(StatusEndedEvent), "statusEnded")]
[JsonDerivedType(typeof(OngoingAppliedEvent), "ongoingApplied")]
[JsonDerivedType(typeof(OngoingEndedEvent), "ongoingEnded")]
[JsonDerivedType(typeof(BuffAppliedEvent), "buffApplied")]
[JsonDerivedType(typeof(TriggeredEvent), "triggered")]
[JsonDerivedType(typeof(ReactionOfferedEvent), "reactionOffered")]
[JsonDerivedType(typeof(ReactionAnsweredEvent), "reactionAnswered")]
[JsonDerivedType(typeof(FightEndedEvent), "fightEnded")]
public abstract record ServerMessage(long Seq);

/// <summary>The answer to <see cref="Hello"/>: the server's versions. A snapshot follows.</summary>
/// <param name="CatalogStale">The Hello named a content version and it is not this server's: the client fetches <c>/catalog</c> again (review P2).</param>
public sealed record Welcome(long Seq, long ReplyTo, int ProtocolVersion, string ContentVersion, string Mode, bool CatalogStale = false) : ServerMessage(Seq);

/// <summary>A command was accepted (<paramref name="Ok"/>; its events follow) or refused (<paramref name="Refusal"/> names why: the engine's reason, e.g. "TooFar"; nothing changed).</summary>
public sealed record CommandResult(long Seq, long ReplyTo, bool Ok, string? Refusal = null, string? Detail = null) : ServerMessage(Seq);

/// <summary>A query or message that cannot be answered (no hero's turn, unknown power, wrong mode ...).</summary>
public sealed record Refused(long Seq, long ReplyTo, string Reason, string? Detail = null) : ServerMessage(Seq);

// ---- replies to queries

public sealed record MovePreviewReply(long Seq, long ReplyTo, int Actor, int Budget, IReadOnlyList<MoveTileDto> Tiles) : ServerMessage(Seq);
public sealed record EnemyMovePreviewReply(long Seq, long ReplyTo, int UnitId, bool Passed, bool AlreadyChecked, int Roll, int Bonus, int Dc, IReadOnlyList<Square> Tiles) : ServerMessage(Seq);
public sealed record PowerPreviewReply(long Seq, long ReplyTo, string AttackId, string? PowerId, string Shape, bool Usable, string? WhyNot, int Range, int? Radius, bool Mastery,
    IReadOnlyList<PowerOptionDto> Options) : ServerMessage(Seq);
/// <summary>The squares (with their walking cost) the hero can stop on to use the power on <paramref name="At"/>; <paramref name="InRange"/> when he needs none; <paramref name="Short"/> the range missing from the best reachable square when there is none.</summary>
public sealed record ApproachPreviewReply(long Seq, long ReplyTo, string AttackId, Square At, int Range, bool InRange, int Short, int Budget, IReadOnlyList<MoveTileDto> Tiles) : ServerMessage(Seq);
public sealed record LegalActionsReply(long Seq, long ReplyTo, int Actor, int SpeedLeft, bool CanMove, IReadOnlyList<PowerStateDto> Powers, bool CanSurge, string? SurgeWhyNot,
    bool MasteryReady, bool CanDash = false) : ServerMessage(Seq);
public sealed record AuraZonesReply(long Seq, long ReplyTo, IReadOnlyList<AuraZoneDto> Zones) : ServerMessage(Seq);

/// <summary>What the gate warning shows about a final boss: the dungeon and the boss by name, how many attacks it makes a turn, what it cannot be, whether it has a second big area attack,
/// and the reward as a multiple of a room's. The party's HP, Wounds and surges are in the dungeon snapshot.</summary>
/// <summary>The sheet of one hero: see <see cref="HeroSheetDto"/>.</summary>
public sealed record HeroOptionsReply(long Seq, long ReplyTo, IReadOnlyList<RaceOptionDto> Races, IReadOnlyList<ClassOptionDto> Classes, int Points, int Floor) : ServerMessage(Seq);

public sealed record HeroPreviewReply(long Seq, long ReplyTo, string? Problem, HeroNumbersDto? Numbers) : ServerMessage(Seq);

/// <summary>The world card of the main menu. <paramref name="HasWorld"/> is false when there is nothing to continue; the other fields are then empty. <paramref name="Title"/> is the dungeon and the level in it, <paramref name="Line"/> what comes next.</summary>
public sealed record WorldSummaryReply(long Seq, long ReplyTo, bool HasWorld, string Title, string Line, int Wounds, double Loot, double Essence) : ServerMessage(Seq);

public sealed record HeroSheetReply(long Seq, long ReplyTo, HeroSheetDto Sheet) : ServerMessage(Seq);

public sealed record ForgeReply(long Seq, long ReplyTo, ForgeDto Forge) : ServerMessage(Seq);

public sealed record RespecPreviewReply(long Seq, long ReplyTo, RespecPreviewDto Preview) : ServerMessage(Seq);

public sealed record BossWarningReply(long Seq, long ReplyTo, string Dungeon, string Boss, int Actions, bool ImmuneStunned, bool ImmuneDominated, bool SecondAreaAttack, double RewardFactor) : ServerMessage(Seq);

// ---- the snapshot (combat mode): the full state, sent on connect, reconnect and mode change

/// <summary>Everything a client needs to draw the fight and to continue with events. <paramref name="Actor"/> is the hero who waits for a command (null during a prompt in a
/// monster's turn or when the fight is over); <paramref name="Pending"/> is the reaction that waits for an answer.</summary>
public sealed record CombatSnapshot(long Seq, long ReplyTo, MapDto Map, string Entry, int Round, IReadOnlyList<UnitDto> Units, IReadOnlyList<int> Initiative,
    int? Actor, TurnDto? Turn, ReactionPromptDto? Pending, int? SurgesLeft, string? Outcome, IReadOnlyList<AuraZoneDto> Auras, int? TurnOwner = null, IReadOnlyList<ServerMessage>? Opening = null) : ServerMessage(Seq);

// ---- the snapshot (dungeon mode)

/// <summary>
/// The dungeon as the player may know it. Fog is by omission: <paramref name="Map"/> holds only the rooms the party has been in and the rooms next to them, and no room that is not
/// shown is ever sent. <paramref name="Phase"/>: "map" (the party decides), "result" (the level is over; <paramref name="Result"/> is set). While a fight is on the server sends a
/// <see cref="CombatSnapshot"/> instead. <paramref name="Here"/> is the room the party is in.
/// </summary>
public sealed record DungeonSnapshot(long Seq, long ReplyTo, string Phase, int Level, bool FinalBoss, DungeonMapDto Map, string Here, int Pool, int PoolMax, int FreeSurges,
    double Loot, double LootAtStake, int RoomsCleared, int BossDoorNeeded, bool BossDoorOpen, IReadOnlyList<HeroStateDto> Heroes, LevelResultDto? Result, double Essence = 0, LevelXpDto? Xp = null,
    string Dungeon = "", int Floor = 0, int Floors = 0) : ServerMessage(Seq);

// ---- the snapshot (world mode, M4.2)

/// <summary>
/// The world map: the five dungeons after the prologue (plus the prologue), the party's Wounds and what a trip costs. <paramref name="NextLevel"/> is the level "Enter" starts (0 when the campaign is
/// finished). Every level from <paramref name="ReplayFrom"/> to <paramref name="HighestCleared"/> can be played again (0: none). <paramref name="Dungeons"/> are in order; exactly one is the current one (the one holding the next level), unless the campaign is finished.
/// </summary>
public sealed record WorldSnapshot(long Seq, long ReplyTo, int HighestCleared, int NextLevel, bool Finished, double Loot, double Essence, IReadOnlyList<WorldDungeonDto> Dungeons,
    IReadOnlyList<HeroWoundsDto> Heroes, int Rooms, int BossDoorNeeded, int PoolOnEntry, double VisitFee, double CureCost, bool NextIsFinalBoss, int Unlocked = 7, int ReplayFrom = 0, IReadOnlyList<LevelXpDto>? XpLevels = null) : ServerMessage(Seq);

// ---- the snapshot (level-up mode, M5.3)

/// <summary>The party after a completed level: each hero at the level he has reached, his class path, the upgrade pick and the attribute points still free to move.</summary>
public sealed record LevelUpSnapshot(long Seq, long ReplyTo, int Level, IReadOnlyList<LevelUpHeroDto> Heroes, int Focus = 0) : ServerMessage(Seq);

// ---- the snapshot (hero-joins mode, M5.4)

/// <summary>A hero joins the party in the prologue: who he is, what he brings and which level comes next. <paramref name="PartySize"/> counts him.</summary>
public sealed record HeroJoinsSnapshot(long Seq, long ReplyTo, int NextLevel, int PartySize, string ClassId, string ClassName, string RaceName, string AuraName, HeroNumbersDto Hero,
    IReadOnlyList<ClassPowerDto> Powers, IReadOnlyList<string> Party, int HeroLevel = 1, int FreePoints = 0, int ToNext = 0, string? Milestone = null) : ServerMessage(Seq);

// ---- the snapshot (epilogue mode, M5.5)

/// <summary>The ending: the last boss, the party and the numbers of the journey. The text is a placeholder (decision D14).</summary>
public sealed record EpilogueSnapshot(long Seq, long ReplyTo, string Boss, int DungeonsCleared, int DungeonCount, int PartyLevel, int WoundsTaken, int RoomsCleared, double Loot, double Essence,
    IReadOnlyList<EpilogueHeroDto> Party) : ServerMessage(Seq);

// ---- the snapshot (town mode, M4.3)

/// <summary>
/// The town and its screens. <paramref name="Screen"/>: "town", "temple", "partyHall", "forge" or "stash". <paramref name="RespecPrice"/> is what one hero's respec costs. <paramref name="CurePrice"/> is the price of one Wound; a hero's <see cref="TownHeroDto.CureCost"/> is that times his Wounds.
/// <paramref name="CuredMaxHp"/> is the max HP he would have without Wounds. <paramref name="FeePaid"/> is what the arrival cost (the visit fee, as far as the loot reached).
/// </summary>
public sealed record TownSnapshot(long Seq, long ReplyTo, string Screen, double Loot, double Essence, double VisitFee, double FeePaid, double CurePrice, int PartyLevel,
    IReadOnlyList<TownHeroDto> Heroes, int PartyWounds, double CureAllCost, int WoundCap, int WoundPercent, double RespecPrice = 0, int Unlocked = 7, bool CanLeave = true, TownQuestDto? Quest = null) : ServerMessage(Seq);

/// <summary>The prologue quest on offer now (the level the party is at): <paramref name="PartySize"/> heroes, <paramref name="Rooms"/> rooms, a boss with <paramref name="BossActions"/> actions, and whether a hero joins when it is done. Which places are left is in the snapshot's <c>Unlocked</c>.</summary>
public sealed record TownQuestDto(int Level, int PartySize, int Rooms, int BossActions, bool HeroJoins, int QuestsDone);

// ---- events: ordered facts for the animation and the combat log (architecture 7.4). Creatures are unit ids.

public abstract record EventMessage(long Seq) : ServerMessage(Seq);

public sealed record FightStartedEvent(long Seq, IReadOnlyList<UnitStartDto> Units, IReadOnlyList<int> Initiative, int MapSize) : EventMessage(Seq);
public sealed record RoundStartedEvent(long Seq, int Round) : EventMessage(Seq);
public sealed record TurnStartedEvent(long Seq, int Unit, int Round) : EventMessage(Seq);
/// <summary>The turn is lost: "stunned", "dominated" or "down".</summary>
public sealed record TurnSkippedEvent(long Seq, int Unit, string Reason) : EventMessage(Seq);
public sealed record TurnEndedEvent(long Seq, int Unit) : EventMessage(Seq);
public sealed record PerceptionCheckedEvent(long Seq, int Unit, int Target, string Kind, bool Passed, int Roll, int Bonus, int Dc) : EventMessage(Seq);
/// <summary><paramref name="Kind"/>: "walk", "shift" or "forced".</summary>
public sealed record UnitMovedEvent(long Seq, int Unit, IReadOnlyList<Square> Path, int Cost, string Kind) : EventMessage(Seq);
public sealed record PowerUsedEvent(long Seq, int Unit, string AttackId, string? PowerId, IReadOnlyList<int> Targets, Square? Origin, bool Mastery, string Action) : EventMessage(Seq);
/// <summary>d20 + <paramref name="AttackBonus"/> against <paramref name="Defense"/>; the parts add up to the bonus and to the defense (explain data).</summary>
public sealed record AttackRolledEvent(long Seq, int Unit, int Target, string AttackId, int D20, int AttackBonus, IReadOnlyList<PartDto> BonusParts, string DefenseKind, int Defense,
    IReadOnlyList<PartDto> DefenseParts, bool Hit, bool Crit, string? Note) : EventMessage(Seq);
public sealed record DamageDealtEvent(long Seq, int? Source, int Target, string Cause, IReadOnlyList<PartDto> Parts, int Resisted, int Total, int HpAfter) : EventMessage(Seq);
public sealed record HealedEvent(long Seq, int Unit, int Amount, string Cause, int HpAfter) : EventMessage(Seq);
public sealed record SurgeUsedEvent(long Seq, int Unit, int Target, int Amount, int PoolLeft, string Action) : EventMessage(Seq);
public sealed record UnitDownedEvent(long Seq, int Unit, int? By) : EventMessage(Seq);
/// <summary>Follows the fall of a monster in a dungeon fight (M6.7): what it is worth and who gets what. Changes nothing in the fight.</summary>
public sealed record XpSharedEvent(long Seq, int Monster, int Worth, IReadOnlyList<XpShareDto> Shares) : EventMessage(Seq);
public sealed record StatusAppliedEvent(long Seq, int Unit, string Status, int? Source, bool Brief) : EventMessage(Seq);
/// <summary><paramref name="Roll"/> is the saving throw, null when the status simply ran out.</summary>
public sealed record StatusEndedEvent(long Seq, int Unit, string Status, int? Roll) : EventMessage(Seq);
public sealed record OngoingAppliedEvent(long Seq, int Unit, string Kind, int Value, int? Source) : EventMessage(Seq);
public sealed record OngoingEndedEvent(long Seq, int Unit, string Kind, int? Roll) : EventMessage(Seq);
public sealed record BuffAppliedEvent(long Seq, int Unit, string Kind, int Value, int Turns, int Source) : EventMessage(Seq);
public sealed record TriggeredEvent(long Seq, int Unit, string Id, string Detail) : EventMessage(Seq);
public sealed record ReactionOfferedEvent(long Seq, ReactionPromptDto Prompt) : EventMessage(Seq);
public sealed record ReactionAnsweredEvent(long Seq, int Reactor, string ReactionId, bool Taken) : EventMessage(Seq);
public sealed record FightEndedEvent(long Seq, string Outcome, int Rounds) : EventMessage(Seq);
