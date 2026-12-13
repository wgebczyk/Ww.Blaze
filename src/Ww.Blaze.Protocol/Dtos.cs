namespace Ww.Blaze.Protocol;

/// <summary>One part of a number: where it came from and how much it added (explain data).</summary>
public sealed record PartDto(string Source, int Value);

public sealed record DoorDto(string Side, int Offset, int Width);

/// <summary>The field. <paramref name="Rows"/>: one string per row from the top, '.' floor, '#' wall, 'r' rubble. <paramref name="LayoutId"/> names the layout in the content's pool (-1 = not from it).
/// The wall ring is drawn around the field; <paramref name="Doors"/> are the gaps in it.</summary>
public sealed record MapDto(int Size, IReadOnlyList<string> Rows, int LayoutId, IReadOnlyList<DoorDto> Doors);

public sealed record DefensesDto(int ArmorClass, int Fortitude, int Reflex, int Will);

public sealed record UnitStatusDto(string Status, int? Source, bool Brief);
public sealed record UnitOngoingDto(string Kind, int Value, int Source);
public sealed record UnitBuffDto(string Kind, int Value, int Turns, int Source);

/// <summary>A creature in the fight. <paramref name="Id"/> is its number in the fight (heroes first), used by every command and event;
/// <paramref name="DefinitionId"/> names it in the catalog.</summary>
public sealed record UnitDto(int Id, bool IsHero, string DefinitionId, string Name, int Level, Square Pos, int Hp, int MaxHp, bool Alive, bool Bloodied, int Speed, DefensesDto Defenses,
    IReadOnlyList<string> Passives, IReadOnlyList<UnitStatusDto> Statuses, IReadOnlyList<UnitOngoingDto> Ongoing, IReadOnlyList<UnitBuffDto> Buffs, bool CounterArmed, bool ReactionSpent, int Actions = 1,
    IReadOnlyList<UnitAttackDto>? Attacks = null, string ClassId = "", string RaceId = "", bool Known = false, AttackIconsDto? AttackIcons = null);

/// <summary>Attack-type icon flags revealed for a monster token (null when not yet revealed).</summary>
public sealed record AttackIconsDto(bool Support, bool Magic, bool Melee, bool Ranged);

/// <summary>An attack or power of a creature as its card shows it (M5.6 follow-up): what it is, the defense it hits, its numbers and a line of text. <paramref name="Damage"/> is the hit damage (0 when it has none).</summary>
public sealed record UnitAttackDto(string Id, string? PowerId, string Name, string Kind, string Usage, bool Basic, bool Minor, string Defense, int AttackBonus, int Damage, int? Range, int? Radius, string Text);

/// <summary>A creature as the fight started (the event's copy of <see cref="UnitDto"/>).</summary>
public sealed record UnitStartDto(int Id, bool IsHero, string DefinitionId, string Name, Square Pos, int Hp, int MaxHp);

/// <summary>What is left of the current hero's turn.</summary>
public sealed record TurnDto(int Actor, int SpeedLeft, bool StandardUsed, bool MinorUsed, bool Moved, bool SurgeAvailable);

/// <summary>A reaction that waits for the player (decision D7). Answer with React (same reactor and reaction id) or Decline; an unanswered prompt times out to Decline (M2.8).
/// <paramref name="Trigger"/>: "attack" (the d20 is in <paramref name="D20"/>), "move" or "damage".</summary>
public sealed record ReactionPromptDto(int Id, int Reactor, string ReactionId, string Trigger, int? Attacker, int? Target, string? AttackId, int? D20);

public sealed record AuraZoneDto(int Unit, string Aura, string Side, int Radius, IReadOnlyList<Square> Tiles, IReadOnlyList<int> Covered);

// ---- query replies

/// <summary>A square the hero can reach: the cost of the cheapest way and the square it comes from (null at the hero's own square). <paramref name="CanStop"/> false: an ally holds it.</summary>
public sealed record MoveTileDto(Square Pos, int Cost, Square? From, bool CanStop);

/// <summary>One creature an attack would touch. <paramref name="LineOfSight"/> false: it cannot be seen from the origin, so it is not hit.</summary>
public sealed record AffectedDto(int Unit, bool LineOfSight, double HitChance, int DamageMin, int DamageMax, int Ongoing, IReadOnlyList<string> Statuses);

/// <summary>One way to aim a power: a target, an origin (blast corner or area centre) or neither (burst).</summary>
public sealed record PowerOptionDto(int? Target, Square? Origin, bool Valid, IReadOnlyList<AffectedDto> Affected);

/// <summary>A power of the current hero and whether it can be used now (<paramref name="WhyNot"/> names the refusal when not). <paramref name="Verb"/> is the one word its Confirm button shows ("Cast", "Smite").</summary>
public sealed record PowerStateDto(string AttackId, string? PowerId, string Name, string Kind, string Usage, bool Minor, bool Usable, string? WhyNot, int Sockets = 0, IReadOnlyList<RuneDto>? Runes = null, string? Verb = null);

// ---- the catalog: display data generated from Content (architecture 4). Behaviour is never in it.

/// <summary>Everything a client shows by name. <paramref name="Version"/> is the hash of the rest: saves and the connection record it, so a client knows when its copy is stale.</summary>
public sealed record CatalogDto(string Version, IReadOnlyList<CatalogEntryDto> Dungeons, IReadOnlyList<CatalogCreatureDto> Creatures, IReadOnlyList<CatalogClassDto> Classes,
    IReadOnlyList<CatalogEntryDto> Races, IReadOnlyList<CatalogEntryDto> Statuses, IReadOnlyList<CatalogEntryDto> Passives);

/// <summary>An id with its display name, a one-line description and, where the content has one, a flavour line.</summary>
public sealed record CatalogEntryDto(string Id, string Name, string Description, string? Flavour = null);

public sealed record CatalogAttackDto(string Id, string? PowerId, string Name, string Kind, string Usage, bool Basic, bool Minor, int? Range, int? Radius, string Description);

/// <summary>A monster or boss. Numbers are the base of its level (levels vary by room, so none are listed here but the dungeon's levels).</summary>
public sealed record CatalogCreatureDto(string Id, string Name, string Role, string Dungeon, string? Flavour, bool Boss);

/// <summary>A class: its passives by level and its powers.</summary>
public sealed record CatalogClassDto(string Id, string Name, IReadOnlyList<CatalogPassiveDto> Passives, IReadOnlyList<CatalogAttackDto> Powers);

public sealed record CatalogPassiveDto(int Level, string Id);

// ---- the dungeon (M3.4)

/// <summary>A room the player may see. <paramref name="Kind"/> ("start", "easy", "normal", "hard", "boss") is null for a room only next to a visited one (drawn as "?"); <paramref name="Visibility"/>
/// is "visited" or "seen". <paramref name="CanEnter"/>: the party can walk in now (next to it, and for the boss room with the door open; the boss room is entered with EnterBoss).</summary>
public sealed record MapRoomDto(string Id, int Col, int Row, string? Kind, string Visibility, bool Cleared, bool HasParty, bool CanEnter, RoomLookDto? Look = null);

/// <summary>The authored look of a visited room, turned to the side the party comes in by: <paramref name="Rows"/> is the drawing as it lies on the map (first row at the top), its <paramref name="Name"/> is shown under the room; each character
/// named in <paramref name="Legend"/> (character to tile: "floor", "wall" or "rubble"). The client chooses how to draw its <paramref name="Name"/> is shown under the room; each character.</summary>
public sealed record RoomLookDto(string Theme, string Id, string Name, IReadOnlyList<string> Rows, IReadOnlyDictionary<string, string> Legend);

public sealed record MapLinkDto(string A, string B);

public sealed record DungeonMapDto(int Columns, int Rows, IReadOnlyList<MapRoomDto> Rooms, IReadOnlyList<MapLinkDto> Links);

/// <summary>A hero between fights. <paramref name="Id"/> is the same number as in combat. Max HP already has the Wounds taken off.</summary>
public sealed record HeroStateDto(int Id, string DefinitionId, string Name, int Hp, int MaxHp, int Wounds, bool Out, int NewWounds = 0, int Level = 0, string ClassId = "", string RaceId = "");

/// <summary>How a level ended: "Completed", "WipedInRoom", "WipedAtBoss", "Exhausted" or "Left". <paramref name="KeptLoot"/> is what the party keeps (all when completed, otherwise half).
/// <paramref name="CureCost"/> is the price to cure the Wounds the party has now, <paramref name="VisitFee"/> what a town visit costs on top of it. For the result screens (M3.7): <paramref name="RoomLoot"/> and
/// <paramref name="BossReward"/> add up to <paramref name="Loot"/>; <paramref name="BossRewardFactor"/> is 3 for a level boss and 5 for a final boss; <paramref name="FellIn"/> is the kind of room of the last fight.
/// Each hero's own new Wounds are in <see cref="HeroStateDto.NewWounds"/>.</summary>
public sealed record LevelResultDto(string End, double Loot, double KeptLoot, int RoomsCleared, int WoundsGained, int Downs, double CureCost,
    double RoomLoot = 0, double BossReward = 0, double BossRewardFactor = 3, double VisitFee = 0, int WoundCap = 3, string Dungeon = "", int LevelInDungeon = 1, int LevelsInDungeon = 1,
    string? FellIn = null, bool FinalBoss = false, bool NextLevelExists = true, int PartyWounds = 0,
    double Essence = 0, double KeptEssence = 0, double BossEssence = 0, bool Replay = false, IReadOnlyList<HeroGainDto>? Gains = null);

/// <summary>One hero's XP from the level that ended (M6.8), before Continue banks it. <paramref name="Level"/>, <paramref name="Xp"/> and <paramref name="ToNext"/> (0: top level) are where it takes them;
/// <paramref name="Rate"/> ("full", "strong", "weak") and <paramref name="Percent"/> are for the level just played.</summary>
public sealed record HeroGainDto(int Hero, int Kills, int Bonus, int FromLevel, int Level, int Xp, int ToNext, string Rate, int Percent);

// ---- the hero sheet (M4.5)

public sealed record RuneDto(int Serial, string Def, string Name, string Category, int Tier, string Text, int Price, int Refund);

public sealed record SheetNumberDto(string Name, int Total, IReadOnlyList<PartDto> Parts);

/// <summary><paramref name="Worn"/> false: the piece does not fit the hero (<paramref name="Problem"/> says why) and counts for nothing.</summary>
public sealed record ArmorPieceDto(string Slot, string Family, int Tier, int ArmorClass, bool Worn, string? Problem, RuneDto? Rune);

public sealed record ShieldDto(int Tier, int ArmorClass, bool Worn, string? Problem);

public sealed record WeaponDto(string Type, int Tier, int Damage, int Accuracy, bool Worn, string? Problem, RuneDto? Rune, IReadOnlyList<string> RuneList);

/// <summary>A rune in the stash and whether it fits the socket asked about (<paramref name="WhyNot"/> says why not).</summary>
public sealed record StashRuneDto(RuneDto Rune, bool Fits, string? WhyNot);

/// <summary>A class power with its sockets: its plain numbers and the numbers with its runes.</summary>
public sealed record PowerSheetDto(string Id, string Name, string Kind, string Usage, int GainedLevel, int Tier, int Upgrades, int Sockets, IReadOnlyList<RuneDto> Runes, int PlainHit, int PlainBonus, int Hit, int Bonus, string Effect = "");

public sealed record GearProblemDto(string Item, string Code, string Detail);

/// <summary>Everything the hero sheet shows (three columns: who, what they wear, what they can do). All numbers are computed by the rules; <paramref name="CanChangeRunes"/> is true in the town.</summary>
public sealed record HeroSheetDto(int Hero, string Name, string ClassId, string? Race, string? Aura, bool AuraAlly, int Speed, int Level, int Hp, int MaxHp, int Wounds,
    int Might, int Agility, int Mind, int Pool, string ArmorPair, int ArmorRequirement,
    SheetNumberDto ArmorClass, SheetNumberDto Fortitude, SheetNumberDto Reflex, SheetNumberDto Will, SheetNumberDto Resist, SheetNumberDto Attack, SheetNumberDto BasicDamage,
    IReadOnlyList<ArmorPieceDto> Armor, ShieldDto? Shield, WeaponDto? Weapon, IReadOnlyList<StashRuneDto> Stash, IReadOnlyList<PowerSheetDto> Powers,
    string Target, int UpgradesEarned, int UpgradesUsed, int? NextUpgradeLevel, IReadOnlyList<string> Passives, IReadOnlyList<GearProblemDto> Problems, bool CanChangeRunes, double Essence, HeroXpDto? Progress = null);

/// <summary>A hero's XP for the sheet (M6.6). <paramref name="Xp"/> is banked inside <paramref name="Level"/>; <paramref name="ToNext"/> is 0 at the top level. <paramref name="Gain"/> is what the dungeon level in progress has earned,
/// not yet banked, and <paramref name="ReadyLevel"/> the level it would bring (the same as <paramref name="Level"/> when none). <paramref name="Rate"/> ("full", "strong", "weak") and <paramref name="Percent"/> are for the dungeon level
/// in progress, else the next one. <paramref name="Unspent"/> attribute points wait to be placed; <paramref name="CanSpend"/> is false during a dungeon level.</summary>
public sealed record HeroXpDto(int Level, int Xp, int ToNext, int Gain, int ReadyLevel, string Rate, int Percent, int Unspent, bool CanSpend, int Floor = 0);

/// <summary>One number of the sheet before and after a respec.</summary>
public sealed record RespecChangeDto(string Name, int Was, int Now);

/// <summary>
/// A respec before it is confirmed (M4.6). <c>Might</c>, <c>Agility</c> and <c>Mind</c> are the hero's now, <c>New*</c> the ones asked about; <paramref name="Roles"/> says what each does for this class (Might, Agility, Mind order).
/// <paramref name="Changes"/> are the sheet's numbers (Fortitude, Reflex, Will, Armor Class, Attack, Damage); <paramref name="Problems"/> is what would not fit afterwards, <paramref name="NewProblems"/> only what fits now and would stop.
/// <paramref name="Price"/> is what confirming costs (0 when <paramref name="Free"/>, or when nothing moves); <paramref name="FreeUndo"/> is the points of the last level-up still free to move.
/// </summary>
public sealed record RespecPreviewDto(int Hero, string Name, string ClassId, int Level, int Pool, int Floor, int Might, int Agility, int Mind, int NewMight, int NewAgility, int NewMind,
    IReadOnlyList<string> Roles, bool Valid, string? WhyNot, int Moved, int FreeUndo, bool Free, double Price, double Loot, bool CanPay,
    IReadOnlyList<RespecChangeDto> Changes, IReadOnlyList<GearProblemDto> Problems, IReadOnlyList<GearProblemDto> NewProblems, int SuggestedMight = 0, int SuggestedAgility = 0, int SuggestedMind = 0);

/// <summary>One tier of a rune on the forge's list: its price, what the refund of breaking it is, and what it does.</summary>
public sealed record ForgeTierDto(int Tier, int Price, int Refund, string Text);

/// <summary>A rune kind on the forge's list. <paramref name="Category"/> is lower case ("damage", "status", "guard" ...); <paramref name="Defense"/> runes fit armor, the others powers and weapons.</summary>
public sealed record ForgeItemDto(string Def, string Name, string Category, bool Defense, int Weight, bool EncounterOnly, bool NotOnArea, bool NeedsMovement, IReadOnlyList<ForgeTierDto> Tiers);

public sealed record ForgeDto(double Essence, IReadOnlyList<RuneDto> Stash, IReadOnlyList<ForgeItemDto> Catalog);

// ---- the world map (M4.2)

/// <summary><paramref name="State"/>: "done" (every level cleared), "current" (holds the next level), "open" (reachable, but the next level is elsewhere: not produced while only the next level can be entered) or "locked"
/// (the final boss before it has not fallen). <paramref name="Cleared"/> counts the levels of this dungeon the party has cleared.</summary>
/// <summary><paramref name="HeroFrom"/> to <paramref name="HeroTo"/>: the hero levels the dungeon is made for (rounded expected level of its first and last floor).</summary>
public sealed record WorldDungeonDto(string Id, string Name, string Flavour, int FirstLevel, int LastLevel, string State, int Cleared, int HeroFrom = 0, int HeroTo = 0);

/// <summary>A hero on the world map: his Wounds and his max HP with them (the party rail shows it).</summary>
/// <summary>A hero whose XP is cut in a dungeon level: "strong" or "weak" for the level, and the percent kept.</summary>
public sealed record XpCutDto(int Hero, string Name, int Level, string Rate, int Percent);

/// <summary>What entering a dungeon level means for XP: the hero level it expects and the heroes whose XP is cut there (none: everyone earns in full).</summary>
public sealed record LevelXpDto(int Level, int Expected, IReadOnlyList<XpCutDto> Cuts);

/// <summary>One hero's part of a kill. <paramref name="Percent"/> is 100 and <paramref name="Rate"/> "full" when nothing is cut.</summary>
public sealed record XpShareDto(int Hero, int Xp, string Rate, int Percent);

public sealed record HeroWoundsDto(int Id, string DefinitionId, string Name, int Wounds, int MaxHp = 0, string ClassId = "", int Level = 0, string RaceId = "");

/// <summary>A hero in the town: his Wounds, his max HP now and without them, and what curing him costs.</summary>
public sealed record TownHeroDto(int Id, string DefinitionId, string Name, int Wounds, int MaxHp, int CuredMaxHp, double CureCost, string ClassId = "", int Level = 0, string RaceId = "");

// ---- hero creation (M5.2). Attributes are named "Might", "Agility", "Mind"; the aura side "Ally" or "Enemy".

public sealed record HeroPickDto(string Class, string Race, string Aura, string RacePoint, string ClassPoint, string Name);

public sealed record AuraOptionDto(string Name, string Side, string Text);

public sealed record RaceOptionDto(string Id, string Name, string First, string Second, int Speed, AuraOptionDto Ally, AuraOptionDto Enemy);

public sealed record ClassPowerDto(string Name, string Line);

/// <summary><paramref name="Armor"/>: "heavy", "light" or "cloth". <paramref name="Primary"/> and <paramref name="Second"/> are the two attributes its two points may go to.</summary>
public sealed record ClassOptionDto(string Id, string Name, string Armor, string Primary, string Second, string Hp, string Summary, IReadOnlyList<ClassPowerDto> Powers);

public sealed record HeroNumbersDto(string Name, int Might, int Agility, int Mind, int Hp, int ArmorClass, int Fortitude, int Reflex, int Will, int Attack, string AttackLabel, int Speed);

// ---- level up (M5.3)

/// <summary>A step of the class path. <paramref name="State"/>: "done" (reached), "now" (this level) or "later".</summary>
public sealed record LevelUpStepDto(int Level, string Text, string State);

/// <summary>A class power as the upgrade pick lists it: its sockets now, and whether it can take one more (with the reason when it cannot).</summary>
public sealed record LevelUpPowerDto(string Id, string Name, string Line, int Sockets, bool CanUpgrade, string? Why);

/// <summary><paramref name="UpgradeOpen"/>: an upgrade is earned and not yet picked. <paramref name="Gains"/> is what this level brings, in words.</summary>
public sealed record LevelUpHeroDto(int Id, string Name, string ClassId, string ClassName, int Level, string Gains, IReadOnlyList<LevelUpStepDto> Path, int UpgradesEarned, int UpgradesPicked,
    bool UpgradeOpen, IReadOnlyList<LevelUpPowerDto> Powers, int FreeUndo, int FromLevel = 0, int Xp = 0, int ToNext = 0, bool Joined = false, string? Milestone = null);

// ---- the epilogue (M5.5)

public sealed record EpilogueHeroDto(string Name, string ClassName, string RaceName);
