# A1: splitting `PlayerSession` — analysis and proposal

Review item: [code-review-2026-12-07.md](code-review-2026-12-07.md) §3.1 A1 (also independent review M2, S4, S6, W4).
Status: step 0 done (`tests/Ww.Blaze.Server.Tests/SessionRouteTests.cs`, golden files in `golden/session-routes/`); step 1 done (`Server/Outbox.cs`); step 2 done (`Server/FightController.cs`); step 3 done (`Server/SessionSaves.cs`); steps 4 and 5 done together (`Server/SessionState.cs`, `Server/ScreenRenderer.cs`; the renderer needs the state; `SessionContext` waits for step 6, where the handlers need it); step 6 done (`Server/SessionContext.cs`, `Server/Handlers/`: menu, sandbox, town, progress, dungeon, fight, overlay; `PlayerSession` is the actor and a flat dispatch); steps 7, 8 and 9 done in one change with A2 (`Server/SessionRoutes.cs`, `Outcome`/`CommitAndReply` in `SessionContext`, `Protocol/WireNames.cs` `Refusals`). **Done.**

---

## 1. What the class does today (924 lines)

| # | Responsibility | Lines | State it owns |
|---|---|---|---|
| 1 | **Actor shell**: inbox, `Work` records, loop, connect/takeover/detach, idle eviction, `Send`/`Next` | 21–188 | `_inbox`, `_gate`, `_idle*`, `_conn`, `_seq` |
| 2 | **Failure recovery**: `Recover`, `Reload`, the stale flag | 104–121 | `_stale` |
| 3 | **Dispatch**: one 100-line `switch` over message types, then the fight fallback | 190–293 | — |
| 4 | **Sandbox** (dev only): encounter, level, campaign | 295–338, 529–556 | — |
| 5 | **Menu**: world summary, new game, hero options/preview, create hero | 256–277, 665–715 | — |
| 6 | **Between levels**: town moves and fees, runes, forge, respec preview, level-up, hero joins, epilogue, hero sheet | 363–526 | `_feePaid` |
| 7 | **Level entry**: world map → level, town → quest, `BeginLevel` | 569–618 | — |
| 8 | **Dungeon map**: moves, boss, surges, leave, boss warning, `Continue` from the result | 749–857 | `_savedVersion` |
| 9 | **Fight**: engine commands and queries, event streaming, XP events, snapshot, reaction timer | 873–923 | `_fight`, `_sentEvents`, `_generation`, `_timer*` |
| 10 | **Persistence**: `Commit`, `Checkpoint`, `ResumeLevel`, combat log, 4 direct `SaveWorld` calls | 561–566, 637–662, 727–735, 860–869 | `_savedVersion`, `_loggedSeed` |
| 11 | **Rendering**: `Mode`, `CampaignMode`, `SendCurrent`, `DungeonMessage`, `WorldSummary` | 346–360, 665–680, 738–747, 812–818 | — |
| 12 | **Mode sync**: `SyncCampaign` keeps `CampaignState.Mode` in step with dungeon/fight | 621–634 | — |

Twelve responsibilities, 15 mutable fields, all shared by every handler.

## 2. Root causes (why it keeps growing)

**R1. The session state is a sum type stored as nullable fields.** `_fight`, `_dungeon`, `_campaign`, `_party`, `_level` together encode
"menu / campaign between levels / level on map / level over / fight (dungeon or sandbox)". The real mode is derived **twice**:
`Mode()` (wire string) and `SyncCampaign()` (`GameMode`), from the same fields with separate code. Illegal combinations are representable
(a campaign in `Town` mode with a `_dungeon` set), so every handler re-checks them by hand, and `_party!` appears 16 times because the
compiler cannot know "campaign ⇒ party".

**R2. Mode guards are written per handler, in three different shapes.** The same "wrong mode" is answered as:

| Shape | Handlers |
|---|---|
| `Refused(..., "WrongMode", mode)` | `ForgeQuery`, `RespecPreviewQuery`, town commands, `EnterLevelCmd`, `EnterQuestCmd`, dungeon commands |
| `CommandResult(false, "WrongMode", mode)` | `LeaveEpilogueCmd`, level-up commands, rune commands |
| other code | `NoCampaign`, `NoLevel`, `NoFight`, `NoBossWarning`, `HasParty`, `NothingToContinue` |

Clients have to handle both shapes. This is a protocol inconsistency, not just a code smell (see §6, step 9).

**R3. The "machine step" pattern is hand-written ~9 times**: guard → `Armory.Ensure` → call `CampaignMachine`/`Armory` → if refused reply →
`Commit` → reply OK → `SendCurrent`. Two result types meet here (`R.CampaignStep` with an enum refusal, `Armory.Change` with a string), and
`RespecCmd` converts one into the other with `Enum.TryParse` (line 498).

**R4. Loadouts are normalized lazily.** `Armory.Ensure` is called in 12 places. `CampaignLoadouts.Ensure` is not just "fill missing": it
advances loadouts to the heroes' levels. The queries (`HeroSheetQuery`, `ForgeQuery`, `RespecPreviewQuery`) assign its result to `_campaign`
without saving, so memory quietly runs ahead of the store — against the class's own invariant ("memory never runs ahead of the store").

**R5. Persistence knowledge is spread.** `SaveWorld` is called directly in `StartLevel`, `BeginLevel`, `Commit`, `Checkpoint` and the
sandbox branch of `OnContinue` (which builds a `WorldSave` by hand with `CatalogBuilder.Build().Version`). The stale flag is set and cleared
inline in `Checkpoint`.

**R6. One handler spans three modes.** `OnContinue` handles "fight over → map", "level over in a campaign → next screen" and
"sandbox level over → menu".

## 3. Why not per-mode handler interfaces as the review suggests

`ITownHandler` / `IDungeonHandler` / `IFightHandler` keyed by mode does not fit the message set well:

- About a third of the messages are **cross-mode**: `HeroSheetQuery` (every campaign mode, reads the live run), `WorldSummaryQuery`,
  `NewGameCmd`, hero options, the three sandbox starts, `ContinueCmd` (fight and result).
- The mode is derived (R1), not stored, so "which handler is active" is itself logic.

Keying the table **by message type**, each route carrying a mode predicate, gives the same "allowed messages per mode" table
(it can be printed from the routes) without duplicating cross-mode handlers.

## 4. Options

| Option | What | Fixes | Cost | Verdict |
|---|---|---|---|---|
| A. Partial classes | Move handler groups to `PlayerSession.Town.cs` etc. | Length only | XS | Cosmetic: the 15 shared fields and R1–R5 stay. Useful only as a first mechanical step. |
| **B. Context + components + route table** | Explicit state, extracted fight/persistence/rendering, handler groups over a context, routes with guards | R1 (partly), R2–R6 | M (3–4 days) | **Recommended.** |
| C. Full state machine | `SessionState` as a closed record hierarchy (`Menu`, `BetweenLevels`, `OnMap`, `InFight`…), one handler object per state | R1 fully | L | Not now. `DungeonState` and `Encounter` are mutable engine objects and sandbox paths cross states; wait for E1 (fight as data). B leaves the door open. |

## 5. Proposed design (option B)

```
PlayerSession            actor shell: inbox, loop, attach/detach/takeover, idle eviction, error → Recover      ~200 lines
 ├─ SessionState         the fields of R1 + derived SessionMode (one enum) + typed accessors                 ~80
 ├─ SessionContext       what a handler gets: State, Out (reply helpers), Save, Fight, Screen               ~60
 ├─ Outbox               Next/Send, Ok(seq), Refuse(seq, code, detail), Fail(seq, code, detail)              ~40
 ├─ SessionSaves         Commit, SaveRun/Checkpoint, SaveMenu, Delete, Load (ResumeLevel), stale, combat log ~140
 ├─ FightController      fight, events cursor, generation, reaction timer, Start/Apply/Snapshot/End         ~130
 ├─ ScreenRenderer       Mode → wire, SendCurrent, DungeonMessage, WorldSummary (pure: state → message)      ~110
 ├─ Routes               Dictionary<Type, Route>: guard, refusal shape, handler                             ~80
 └─ Handlers/
     MenuHandlers        summary, new game, hero options/preview, create hero
     SandboxHandlers     the three starts, one Development guard
     TownHandlers        town moves/fees/cure/respec/forge rune, runes, forge query, respec preview
     ProgressHandlers    level-up, hero joins, epilogue, enter level, enter quest, BeginLevel
     DungeonHandlers     map commands, boss warning, continue-from-result
     FightHandlers       engine commands and queries, continue-from-fight
     OverlayHandlers     hero sheet
```

### 5.1 State

```csharp
enum SessionMode { Menu, World, Town, Temple, PartyHall, Forge, Stash, LevelUp, HeroJoins, Epilogue, Dungeon, Result, Combat }

sealed class SessionState
{
    public PartySpec? Party; public LevelSpec? Level; public R.CampaignState? Campaign; public R.DungeonState? Dungeon;
    public double FeePaid;
    public SessionMode Mode { get; }                 // the one derivation; Wire maps it to WireModes, SyncCampaign maps it to GameMode
    public bool BetweenLevels => Campaign is not null && Dungeon is null && !InFight;
    public bool InTownScreen  => BetweenLevels && Campaign!.Mode is Town or Temple or PartyHall or Forge or Stash;
    public (R.CampaignState C, PartySpec P) RequireCampaign();   // ends the `_party!`s; throws if the invariant is broken (→ Recover)
}
```

The fight lives in `FightController` (it is the owner of the timer and generation); `SessionState.InFight` asks it.

As built: `SessionState.RequireCampaign()` gives the campaign and its party to every campaign handler and to the renderer's campaign screens; it throws with the mode in the message if a route ever lets a campaign message through without one (the loop answers InternalError and reloads). No `_s.Campaign!` or `_s.Party!` is left in the handlers.

### 5.2 Routes and guards

```csharp
Route<GoToTownCmd>   (When.BetweenLevels,  Refusal.AsRefused,       Town.GoToTown);
Route<SocketRuneCmd> (When.InTownScreen,   Refusal.AsCommandResult, Town.Rune);
Route<HeroSheetQuery>(When.HasCampaign,    Refusal.NoCampaign,      Overlay.HeroSheet);
...
// fallback: no route → FightHandlers (engine command / query) or NoFight / UnknownMessage, as today
```

Each route reproduces today's code and shape **exactly** (§2 R2 table). Normalizing them is a protocol change and comes last.

As built (steps 7–9): `SessionRoutes.Table` maps every `ClientMessage` type to a `Route(Kind, Guard, Handle, Detail)`. A guard returns null or a refusal code; the dispatch turns a failed guard away with **one shape**: a command gets `CommandResult(false, code, mode)`, any other message `Refused(code, mode)` (`SessionContext.TurnAway`). A machine-level `WrongMode` gets the mode as detail too (`SessionContext.Fail`), and `CampaignRefused` from `Continue` is a `CommandResult`. The fight is no longer a fallback: its commands and queries have routes with the `InFight` guard, and a type with no route is `Refused UnknownMessage`. `SessionRouteTableTests` checks that every message has a route and that commands are routed as commands.
A unit test can dump the route table as the "allowed messages per mode" matrix the review asks for.

### 5.3 One commit path

```csharp
readonly record struct Outcome(R.CampaignState State, string? Refusal, PartySpec? Party = null) { public bool Ok => Refusal is null; }
// Outcome.From(R.CampaignStep), Outcome.From(Armory.Change)   — removes the Enum.TryParse at line 498

void CommitAndReply(long seq, Outcome o, After after = After.Current);   // refuse | Save.Commit → Out.Ok → Screen.SendCurrent
```

`SessionSaves.Commit` runs `Armory.Ensure` **before** saving, and `Load` runs it once after reading. Handlers stop calling `Ensure`;
queries stop mutating the campaign (fixes R4).

As built (step 8): `SessionContext.Commit` ensures the loadouts, then saves; `SessionSaves.Load` ensures them on both load paths. The only `Ensure` left in a handler is `Continue`, where hero levels change before a hero joins. The town, rune, level-up, hero-joins and epilogue handlers reply through `CommitAndReply(seq, outcome, show, committed)`; the respec `Enum.TryParse` is gone.

### 5.4 Fight controller

As built: the generation moves on whenever the fight on screen changes (`Start`, `Drop`) instead of at five hand-picked places in the session; a stale timeout still never matches, because every place that used to bump it either drops the fight or has none on screen. `Apply` does not arm the timer: the session does, after the level's checkpoint, as before.

Moves `_fight`, `_sentEvents`, `_generation`, `_timerPrompt`, `_timer`, `Apply`, `SendSnapshot`, `ArmTimeout`, `CancelTimer`, the
opening-events/XP logic. It takes an `Action<int,int>` to post the timeout back to the inbox, so it does not know the actor.
`AfterDungeonFight` becomes a callback into `SessionSaves.Checkpoint` + combat log. This is also the seam E1 (fight as data, timeouts on the
hand-over) will work behind.

## 6. Migration plan (each step keeps all ~158 server socket tests green)

| Step | Change | Risk |
|---|---|---|
| 0 ✅ | **Characterization test**: for each session mode reachable in tests, send every client message type and record reply type + code + detail into a golden file. This pins R2's shapes before routing moves. | none |
| 1 ✅ | Extract `Outbox` (`Next`, `Send`, reply helpers). Mechanical. | low |
| 2 ✅ | Extract `FightController` (fight, timer, events). | medium: timer generation |
| 3 ✅ | Extract `SessionSaves` (Commit, Checkpoint, Load, stale, combat log, the hand-built `WorldSave`). | medium: S2 ordering |
| 4 ✅ | Extract `ScreenRenderer`; one `SessionMode` derivation used by both `Mode()` and `SyncCampaign`. | low |
| 5 ✅ | Introduce `SessionState` + `SessionContext`; move the remaining fields. | low |
| 6 ✅ | Move handlers into the six groups (one commit per group). Split `OnContinue` into fight/result handlers. | low |
| 7 ✅ | Replace the `OnMessage` switch with the route table. Golden file from step 0 must not change. | medium |
| 8 ✅ | `Outcome` + `CommitAndReply`; `Ensure` on commit/load only. | medium: loadouts now saved on first commit |
| 9 ✅ | With A2: `Refusals` constants in `Protocol`, then **one** wrong-mode shape. Golden file changes on purpose; client (`GameClient`, presenters) updated in the same change. | protocol change |

Steps 1–8 change no wire behavior. Effort: steps 0–8 about 3 days, step 9 half a day plus client.

As built: steps 7–9 went in together, so the golden files changed once. All 469 changed lines keep their refusal code: 189 move from `Refused` to `CommandResult` with the same detail, 126 move and gain the mode as detail, 97 requests and 57 command results only gain the mode. No other line changed. `Refusals` lists every name of the rules' refusal enums (campaign, dungeon, sockets, forge, fight engine) plus the session's and the connection's own codes; a test checks the enums against it. The string codes of Rules and Content, which cannot see the protocol, are constants too (`Rules.LoadoutCodes`, `Content.HeroCreationCodes`), and a test checks them against `Refusals` as well. Server, `GameClient`, `HeadlessLevelPlayer` and the presenters use the constants.

### 5.5 Saves, as built (step 3)

`SessionSaves` owns the stale flag, the stored checkpoint version and the combat-log dedupe; every `ISaveStore` call of the session goes through it
(`SaveCampaign`, `StartRun`, `Checkpoint`, `EndRun`, `SaveMenu`, `Delete`, `LogFight`, `Load`). `Commit` and `SyncCampaign` stay in the session: they
touch session state. One edge changed on purpose: a save that cannot be read is now loaded all or nothing. Before, a run that resumed but whose
campaign record then threw left the run in memory without its campaign.

## 7. Things found along the way (fix separately or inside the matching step)

- ✅ **Fixed** (`CampaignMachine.LeaveTown` now refuses outside the square; rules test `Leaving_the_town_works_only_from_the_square`). **Bug (found by step 0): `LeaveTownCmd` is accepted on the level-up, hero-joins and epilogue screens** and goes straight to the world map
  (`golden/session-routes/levelUp.txt`, `heroJoins.txt`, `epilogue.txt`). `CampaignMachine.LeaveTown` checks the source mode only for the
  quests rule, and `Go` allows LevelUp/HeroJoins/Epilogue → World because their own Finish moves use that edge. So a client can skip a
  pending upgrade screen, a joiner's level-up, or (in the prologue) the hero joining at all, and land on the world map instead of the
  town. Fix in Rules: `LeaveTown` refuses unless `Mode == Town` (the session already closes a town screen first); then regenerate those
  three golden files.

- ✅ **Done with A4.** `CampaignState` has `Seed` and `Entries`; `EnterLevel`/`EnterQuest` count the entry and `BeginLevel` uses `LevelSeed` = `Rng.Derive(Seed, Level, Entries)`. A world without a seed (new, sandbox, or saved before A4) gets one in `SessionSaves.Normalize`, on commit and on load: the one random draw left in the session.
- `OnTownCommand` re-checks `_dungeon`/`_fight` but not the campaign mode; it relies on `CampaignMachine` to refuse. Fine, but the route
  guard should say "between levels" so the intent is visible.
- ✅ **Fixed.** `SessionSaves.Delete` (a new game) resets `_loggedSeed`, so the first fight of a new world is logged even if its seed matches the old world's last one.
- `StartLevel` saves before dropping the old run but after `DungeonSaves.Start`; if the save throws, the old fight is kept and nothing is
  stale — correct, keep the order when moving it.
