# Blaze: independent code review (2026-12-07)

Reviewer stance: senior engineer, independent of other reviews in this folder. Scope: every project under `src/` and `tests/`, compared with
[architecture.md](../blaze/architecture.md). No code was changed. File and line references point at commit `cf69120`.

Classification: **Good** (keep), **Bad** (fix), **Watch** (fine now, a risk later). Severity of a fix: **High / Medium / Low**.

---

## 1. Executive summary

The codebase is in better shape than its size and pace would suggest. The layering promised by the architecture holds where it matters:
the Avalonia client references only `Client.Core`, which references only `Protocol`; the engine is deterministic (xoshiro256** with
saveable state, a 2,400-fight golden test); the server is a clean per-player actor with one inbox, and fog of war is enforced by omission.
The build is warning-free and the test suite drives a real server over real sockets.

The risks are concentrated at the edges, not in the core:

1. **Saves are a serialization of engine records.** `WorldSave` embeds `CampaignState` and `DungeonCheckpoint` from `Rules` directly, the
   migration registry is empty, no frozen old saves are tested, and `ContentVersion` is written but never read. A renamed property in
   `Rules` silently loses data. Procedural levels are regenerated from the seed on resume, so a generator change also breaks saved runs.
2. **Data loss on the client.** `GameClient` re-registers by default when the server says `BadToken` and overwrites the only device token.
   One server start without `--save-file` (which silently uses an in-memory store) wipes every client's access to its world.
3. **Resource exhaustion is unbounded.** Free `/register`, sessions never evicted, unbounded inbound and outbound queues, and one parked
   OS thread per fight in progress. Fine for a hobby server; it will not survive a public one.
4. **Input robustness gaps.** Non-nullable wire fields can arrive as `null` (verified), and a message without a `type` throws
   `NotSupportedException`, which the socket loop does not catch (verified).
5. **Maintainability.** Hot spots of 800 to 1,000 lines (`CombatPresenter`, `PlayerSession`, `CombatScreen`), rules logic that leaked into the
   server (`Armory`), stringly-typed modes and refusals, and a colon-encoded hero identity parsed in six places.
6. **No CI, no Docker, no schema generation**, all of which the architecture names.

None of these block the current single-player, local-server use. Items 1 and 2 should be fixed before anyone keeps a save they care about.

---

## 2. Scorecard

| Area | Grade | One-line verdict |
|---|---|---|
| Architecture and layering | **A-** | Dependency rules hold; game logic has started to leak into `Server` (`Armory`, `PlayerSession`). |
| Rules engine (determinism, correctness) | **A-** | Excellent RNG and golden tests; thread-per-fight reaction design and map generation via `System.Random` are the weak spots. |
| Server concurrency and robustness | **B** | Actor model done right; partial-state on exceptions, no session eviction, unbounded queues. |
| Persistence and save migration | **C+** | Atomic single-row checkpoint is good; schema coupling to engine records, no content-version check, untested real migrations. |
| Security (auth, input, DoS) | **C+** | Hashed tokens, size limit, Hello timeout; unthrottled registration, null-field and missing-discriminator crashes, no backpressure. |
| Protocol design | **B+** | Source-generated JSON, discriminators, completeness test; nullable annotations not enforced, no generated schema. |
| Client core | **B** | Clean, testable; token overwrite, request serialization, leaked waiters on timeout. |
| Avalonia UI structure | **B-** | Presenter + immutable model + code-built controls is testable; very large files, full-screen rebuilds, polling. |
| Maintainability | **B-** | Consistent style and good doc comments; big classes, stringly-typed state, duplicated constants. |
| Tests | **A-** | 474 passing tests, real-socket end-to-end, golden fights, sample-completeness checks; a few timing-based UI tests, no negative protocol fuzzing. |
| Build, tooling, CI | **C** | Central package management, warning-free build; no CI, no analyzers or warnings-as-errors, no deploy assets. |
| Performance | **B+** | Adequate for the scale; LOS precompute and per-call SQLite connections are fine now. |

---

## 3. Findings by area

### 3.1 Architecture and layering

| ID | Class | Sev | Where | Finding | Suggested fix |
|---|---|---|---|---|---|
| A1 | Good | - | `src/Ww.Blaze.Client.Avalonia/Ww.Blaze.Client.Avalonia.csproj`, `src/Ww.Blaze.Client.Core/Ww.Blaze.Client.Core.csproj` | The client never references `Rules` or `Content` (grep finds no `Ww.Blaze.Rules` or `Ww.Blaze.Content` in either client project). Architecture section 3 holds, so the planned JS client is realistic. | Keep. Add an architecture test (reflection over referenced assemblies) so it stays true. |
| A2 | Good | - | `src/Ww.Blaze.Server/Wire.cs:7-11` | One mapping class is the only place that knows engine and wire types. | Keep. |
| A3 | Bad | Medium | `src/Ww.Blaze.Server/Armory.cs:13` (479 lines), `src/Ww.Blaze.Server/PlayerSession.cs:403-466` | Game rules live in the server: upgrade eligibility (`Armory.cs:343-352`), hero joining (`Armory.cs:261-269`), loadout reconciliation (`Armory.cs:28-46`), fee and mode transitions spread through `OnTownCommand`. The simulator cannot exercise them, and the engine is no longer the single source of truth (principle 5). | Move the decisions into `Rules` (for example `CampaignMachine.PickUpgrade`, `CampaignMachine.Join`, `Loadouts.Reconcile`), and keep `Armory` as a DTO mapper only. |
| A4 | Watch | Low | `src/Ww.Blaze.Rules/Ww.Blaze.Rules.csproj` (references Content); `docs/blaze/architecture.md:1-5`, section 4 | The doc says content is "plugged into" the engine and that "nothing is implemented yet"; in code `Rules` depends on `Content`, and `Content` holds rules formulas (`RulesConfig`, `Baseline`). The catalog generator lives in `Server/CatalogBuilder.cs`, not in Content as section 3 says. | Update the doc to the real dependency direction and status. |
| A5 | Watch | Low | `src/Ww.Blaze.Rules/Diagnostics.cs:12-16`, `src/Ww.Blaze.Rules/Encounter.cs:525,647` | A process-wide static, mutable counter set is called from the engine's hot path. It is harmless while only the simulator sets `Class`, but it is hidden global state in a "no IO, deterministic" library. | Pass an optional `IFightObserver` through `FightSetup` instead of a static. |

### 3.2 Rules engine

| ID | Class | Sev | Where | Finding | Suggested fix |
|---|---|---|---|---|---|
| R1 | Good | - | `src/Ww.Blaze.Rules/Rng.cs:12-71` | xoshiro256** with splitmix seeding, unbiased bounded draws, and a saveable `RngState`. Restoring a run continues the same stream (`DungeonState.cs:117-120`). | Keep. |
| R2 | Good | - | `tests/Ww.Blaze.Rules.Tests/FightGoldenTests.cs:8-23`, `tests/Ww.Blaze.Rules.Tests/golden/fights.txt` | 2,400 recorded fights pin engine behaviour; refreshing them is one environment variable. | Keep; also run it in CI. |
| R3 | Good | - | `src/Ww.Blaze.Rules/CampaignState.cs:103-123` | The screen flow is an explicit edge table, and every transition goes through `Go`, which refuses illegal moves. | Keep. |
| R4 | Watch | Medium | `src/Ww.Blaze.Rules/Encounter.Reactions.cs:74-113` | In Ask mode each fight starts a dedicated OS thread (`:87`) that stays parked on a semaphore for the whole fight, waiting for the player, and the caller blocks synchronously (`:97`) on each hand-over. An exception in the job (`:109`) leaves the fight half-applied and still in use. It works, but it costs one thread (about 1 MB of reserved stack) per open fight forever when combined with S3, and it makes the engine harder to reason about. | Short term: dispose fights of sessions idle beyond N minutes (see S3). Long term: make reaction points resumable (an explicit continuation or step state), as `TurnState` in `Encounter.Steps.cs` already does for turns. |
| R5 | Watch | Medium | `src/Ww.Blaze.Rules/BattleMap.cs:344` | Room layouts are generated with seeded `System.Random`. Its seeded algorithm is kept for compatibility, but .NET does not guarantee it, and saves rely on regenerating the same layout. Everything else uses the engine's own `Rng`. | Use `Rng` here too; regenerate `golden/fights.txt` once. |
| R6 | Watch | Low | `src/Ww.Blaze.Rules/CampaignState.cs:34`, `DungeonState.cs:215` | Money (`Loot`, `Essence`) is `double`, persisted and compared (`PlayerSession.cs:411`: `c.Loot > step.State.Loot`). Rounding drift accumulates over a 30-level campaign. | Store integer minor units (or `decimal`); round at the rules boundary. |
| R7 | Watch | Low | `src/Ww.Blaze.Rules/CampaignState.cs:34` | The record is documented as "immutable" but holds `int[] Wounds`, `int[] FreeUndo`, `HeroProgress[]`, whose elements anyone can mutate, and record equality on them is reference equality. | Use `ImmutableArray<T>` (already used for `Loadouts`). |
| R8 | Watch | Low | `src/Ww.Blaze.Rules/Encounter*.cs` (742 + 557 + 219 + 150 lines) | `Encounter` is one partial class of about 1,670 lines that mixes rules, monster AI (`TurnPlan`, `Encounter.cs:95`) and previews. | Extract the monster AI into its own class behind an interface; this also helps balance experiments. |

### 3.3 Server: concurrency and robustness

| ID | Class | Sev | Where | Finding | Suggested fix |
|---|---|---|---|---|---|
| S1 | Good | - | `src/Ww.Blaze.Server/PlayerSession.cs:19-125` | A proper actor: socket events, takeover, disconnect and reaction timeouts all go through one inbox, with a generation counter against stale timers (`:119`) and messages from a replaced socket ignored (`:111`). | Keep. |
| S2 | Good | - | `src/Ww.Blaze.Server/Connection.cs:7-50` | Sends never block the actor; close is idempotent and bounded in time. | Keep. |
| S3 | Bad | Medium | `src/Ww.Blaze.Server/ServerHost.cs:17` | Sessions are added and never removed. Each holds its loop task, the world in memory and, mid-fight, a parked thread (R4). Memory grows with every player who ever connected since start. `GetOrAdd` with a side-effecting factory (`PlayerSession.cs:53` starts `Task.Run`) can also start a second, orphaned loop under a race. | Evict a session after it has been detached and idle for N minutes (checkpoint, dispose the fight, `TryRemove`). Wrap creation in `Lazy<PlayerSession>`. |
| S4 | Bad | Medium | `src/Ww.Blaze.Server/PlayerSession.cs:76-81` with, for example, `:463-464`, `:539-552`, `:775-778` | When a handler throws after it has assigned new state (for example `_campaign = step.State;` and then `SaveWorldMap()` throws on a locked or full disk), the actor logs and replies `InternalError`, but memory has already moved on while the store has not. The client is told "failed" for something that partly happened. | Compute the next state, persist it, and only then assign the fields (a "commit" helper); or reload from the store in the catch. |
| S5 | Bad | Low | `src/Ww.Blaze.Server/PlayerSession.cs:228` | `Wire.Answer(_fight, msg, Next())` uses up a sequence number even when it returns null, so the following `Refused` skips one, and the client flags `Desynced` (`GameClient.cs:208`). | Take `Next()` only when a reply is actually sent. |
| S6 | Watch | Low | `src/Ww.Blaze.Server/PlayerSession.cs:283-297`, `:785` | Modes are strings built in two places (`"menu"` literal at `:785`, while `DungeonSaves.WorldMode` and `DungeonMode` are constants). | Map `GameMode` to its wire name in one function in `Wire`; add `WireModes` constants in `Protocol`. |
| S7 | Watch | Low | `src/Ww.Blaze.Server/PlayerSession.cs:439` | A refusal is turned back into an enum with `Enum.TryParse<CampaignRefusal>(change.Refusal ...)` and falls back to `BadAttributes`, so the string and enum refusal systems round-trip through each other. | Give `Armory.Change` a typed refusal, or keep strings end to end. |
| S8 | Watch | Low | `src/Ww.Blaze.Server/PlayerSession.cs:499` | `PrologueEnd = 5` duplicates `Rules.Prologue.LastLevel` (`Prologue.cs:14`); `"undercroft"` is hard-coded in 6 places (`Wire.cs:162`, `Armory.cs:255-256`, `CatalogBuilder.cs:31`, `ContentIds.cs:88,99,105`). | Use `Prologue.LastLevel` and a `ContentIds.PrologueDungeon` constant. |
| S9 | Watch | Low | `src/Ww.Blaze.Server/DungeonSaves.cs:51-57` | `DungeonSaves.Checkpoint(...)` is called only by tests (`PersistenceTests.cs:98-101`); production uses `PlayerSession.Checkpoint`. Two checkpoint paths with different rules. | Delete it, or make the session use it. |

### 3.4 Persistence and save migration

| ID | Class | Sev | Where | Finding | Suggested fix |
|---|---|---|---|---|---|
| P1 | Good | - | `src/Ww.Blaze.Server/SqliteSaveStore.cs:74-82`, `WorldSave.cs:18` | Campaign and dungeon checkpoint are one row written in one statement, so they cannot disagree after a crash (no double award on a replayed `Continue`). Tokens are stored as SHA-256 hashes (`:44`), and a test checks that the plain token is not in the file. | Keep. |
| P2 | Good | - | `src/Ww.Blaze.Server/WorldSave.cs:27-65`, `tests/Ww.Blaze.Server.Tests/PersistenceTests.cs:116-131` | A raw-JSON migration pipeline (one step per version on a `JsonObject`), which refuses newer saves; the mechanism is tested. | Keep. |
| P3 | Bad | **High** | `src/Ww.Blaze.Server/WorldSave.cs:18` (embeds `Rules.CampaignState`, `Rules.DungeonCheckpoint`), `:33` (`Json` options) | The save format **is** the shape of engine records. Renaming or retyping any property of `CampaignState`, `DungeonCheckpoint`, `Loadout`, `Stash` and the rest changes the file format without a schema bump; System.Text.Json ignores unknown properties and defaults missing ones, so old saves load "successfully" with lost data. Evolution so far has been by appending optional parameters (`DungeonState.cs:45`, 9 optional fields; `CampaignState.cs:34-36`), while `CurrentVersion` is still 1 and the registry is empty (`WorldSave.cs:29-31`). | Introduce save DTOs in `Server` (or a `Rules.Persistence` namespace) separate from engine records, mapped explicitly. Commit golden save files from each schema version under `tests/.../saves/` and assert they load to known values. Turn on `JsonUnmappedMemberHandling.Disallow` for saves. |
| P4 | Bad | Medium | `src/Ww.Blaze.Server/DungeonSaves.cs:44,48,75`; `src/Ww.Blaze.Protocol/Messages.cs:69` | `ContentVersion` is recorded in every save, combat log and Hello, and **never read**. `DungeonState.Restore` (`DungeonState.cs:117-140`) regenerates the level map from the seed with today's generator and then trusts saved room ids (`Here`, `Cleared`, `Visited`). After a generator or content change a resumed run can stand in a room that no longer exists. | On load, compare the content version; if it differs, check saved room ids against the regenerated map and fall back (end the level with kept loot, or restart it) instead of resuming blindly. |
| P5 | Bad | Medium | `src/Ww.Blaze.Server/ServerHost.cs:36`, `src/Ww.Blaze.Server/Program.cs:8-9` | Without `--save-file` the server silently uses `MemorySaveStore`: all players and worlds are gone at restart, with no log line. Combined with C1 this destroys clients' tokens. | Require an explicit `--memory` (or `--dev`) for the in-memory store, and log the store choice at start. |
| P6 | Watch | Low | `src/Ww.Blaze.Server/SqliteSaveStore.cs:20-27` | The database schema uses `CREATE TABLE IF NOT EXISTS` with no `PRAGMA user_version`; a column change later has no migration path. | Track `user_version` and apply ordered DDL steps. |
| P7 | Watch | Low | `src/Ww.Blaze.Server/SqliteSaveStore.cs:19`, every method | `Pooling = false` and one new connection per call, synchronous on the actor thread. Fine at checkpoint frequency; it becomes a thread-pool cost under load. | Enable pooling; consider async methods when `ISaveStore` gets a Postgres sibling. |

### 3.5 Security (authentication, input validation, denial of service)

| ID | Class | Sev | Where | Finding | Suggested fix |
|---|---|---|---|---|---|
| X1 | Good | - | `src/Ww.Blaze.Server/ServerHost.cs:58-85`, `ServerOptions.cs:15-18` | 256-bit random tokens, a Hello timeout, a message size cap (64 KiB), a protocol version check, sandbox commands gated on `Development` (`PlayerSession.cs:234,256,472`). Fog of war by omission (`Wire.cs:103-121`). | Keep. |
| X2 | Bad | Medium | `src/Ww.Blaze.Protocol/ProtocolJson.cs:7`; `src/Ww.Blaze.Server/SqliteSaveStore.cs:57`, `ServerOptions.cs:71` | **Verified with a probe:** `{"type":"hello","seq":1}` deserializes to `Hello { Token = null }` although `Token` is non-nullable; `store.PlayerOf(null)` then throws `NullReferenceException` at `token.Length`, outside any try block (`ServerHost.cs:80`). The same applies to every non-nullable string or `Square` in every message (`PreviewApproachQuery` without `at` reads as square 0,0). Inside the actor these surface as `InternalError`; before it, as an unhandled endpoint exception. | Set `RespectNullableAnnotations = true` and `RespectRequiredConstructorParameters = true` on `JsonSourceGenerationOptions`, so bad input becomes a `JsonException` and therefore `BadMessage`. |
| X3 | Bad | Medium | `src/Ww.Blaze.Server/ServerHost.cs:67`, `:94-99` | **Verified:** a message with no `type` (for example `{"seq":1}`) throws `NotSupportedException`, not `JsonException`; both catch blocks only catch `JsonException`, so the exception escapes the socket loop and the connection is dropped with an unhandled-exception log line instead of `HelloExpected` or `BadMessage`. | Catch `NotSupportedException` too (or wrap `ReadClient` so it always throws `JsonException`). Add negative tests: missing type, unknown type, null token, array payload. |
| X4 | Bad | Medium | `src/Ww.Blaze.Server/ServerHost.cs:43` | `POST /register` is anonymous and unthrottled: one loop can create unlimited player rows. Together with S3 and X5 this is the cheapest denial of service. | Add `AddRateLimiter` (fixed window per IP) on `/register` and `/ws`; cap concurrent sessions. |
| X5 | Bad | Medium | `src/Ww.Blaze.Server/Connection.cs:11`, `PlayerSession.cs:26`, `ServerHost.cs:91-101` | Both queues are unbounded and the receive loop posts without backpressure. A client that floods cheap queries (`previewPower` returns up to 144 options with affected units) and never reads grows server memory without limit. | Use bounded channels (`BoundedChannelFullMode.Wait` for the inbox, so the socket reader slows down; close the connection when the outbound queue exceeds N messages or MB). |
| X6 | Watch | Low | `src/Ww.Blaze.Server/Program.cs:6` | `double.TryParse` without a culture: `--reaction-timeout 0.5` fails on a Polish locale. | Use `CultureInfo.InvariantCulture`, or bind options through `IConfiguration`. |
| X7 | Watch | Low | `src/Ww.Blaze.Client.Core/TokenStore.cs:20,31-35` | The device token is a plaintext file in LocalAppData. Acceptable for now (no accounts), but it is the only credential and the only key to a world. | Document it; later use DPAPI or Keychain via a platform `ITokenStore`. |

### 3.6 Protocol

| ID | Class | Sev | Where | Finding | Suggested fix |
|---|---|---|---|---|---|
| W1 | Good | - | `src/Ww.Blaze.Protocol/ProtocolJson.cs:7-11`, `Messages.cs:19-67` | Source-generated JSON, camelCase, `type` discriminator, server-assigned sequence numbers. | Keep. |
| W2 | Good | - | `tests/Ww.Blaze.Protocol.Tests/ProtocolTests.cs:72-105` | Tests fail when a message type has no sample, and every engine event must have a wire event. | Keep. |
| W3 | Bad | Low | `docs/blaze/architecture.md` section 7.1 vs repository | JSON Schema and TypeScript generation, with CI failing on drift, are specified but absent. Without them the JS client has no contract. | Generate a schema with `JsonSchemaExporter` in a test and compare it to a committed `protocol.schema.json`. |
| W4 | Watch | Low | `src/Ww.Blaze.Client.Core/GameClient.cs:220,255`; `src/Ww.Blaze.Client.Avalonia/Live/DungeonPresenter.cs:278,286,301,311`; `LiveTownView.cs:45` | Modes, phases and screens are magic strings on both sides (`"menu"`, `"result"`, `"map"`, `"stash"`); 15 `"WrongMode"` literals in the server. Wire strings are a deliberate choice for JS, but the C# side has no constants. | Add `static class WireModes`, `WirePhases` and `Refusals` constants in `Protocol` and use them on both sides. |

### 3.7 Client core

| ID | Class | Sev | Where | Finding | Suggested fix |
|---|---|---|---|---|---|
| C1 | Bad | **High** | `src/Ww.Blaze.Client.Core/GameClient.cs:108-119,149` | `ReregisterOnBadToken` defaults to `true`: on `BadToken` the client registers a new player and **overwrites the stored token**. A server started once with the wrong database or no `--save-file` (P5) makes every client discard the key to its real world; tokens are hashed on the server, so the world can never be reached again. | Default to `false` and ask the user; or keep the old token (rename the file to `device-token.<date>.bak`) before saving a new one. |
| C2 | Bad | Medium | `src/Ww.Blaze.Client.Core/GameClient.cs:157-167` | `_sendLock` is held while waiting for the reply (up to 30 s), so only one request is in flight: a hover preview waits behind any slow command. On timeout the waiter is never removed from `_waiting` (leak), and a late reply completes nothing. | Hold the lock only around `SendAsync`; remove the entry in a `finally`. |
| C3 | Watch | Low | `src/Ww.Blaze.Client.Core/GameClient.cs:199` | The read loop catches only four exception types; a `NotSupportedException` from `ReadServer` (a server message without a type) ends the loop without `Disconnected` and leaves every waiter hanging for 30 s. | Catch `Exception` at the loop boundary and report it as a disconnect. |
| C4 | Good | - | `src/Ww.Blaze.Client.Core/EventPlayer.cs:10-73` | Event queue with "snapshot supersedes queue", stepping one event at a time; UI-agnostic and directly testable. | Keep. |

### 3.8 Avalonia UI structure

| ID | Class | Sev | Where | Finding | Suggested fix |
|---|---|---|---|---|---|
| U1 | Good | - | `src/Ww.Blaze.Client.Avalonia/Live/*Presenter.cs`, `Models/*.cs`, `Live/LiveGameView.cs:60-69` | Presenters build plain model records and views render them; socket events are marshalled with `Dispatcher.UIThread.Post`. This makes the screens testable headless (`tests/Ww.Blaze.Client.Avalonia.Tests`). | Keep. |
| U2 | Bad | Medium | `Live/CombatPresenter.cs` (965 lines), `Controls/CombatScreen.cs` (805 lines, 11 types), `Controls/BzCombatGrid.cs` (661), `Controls/TownScreens2.cs` (world map and forge in a file named after the town) | The combat presenter mixes command flow, preview caching, log formatting (`:404-491`) and model building (`:575-700`). Several files hold unrelated controls. | Split `CombatPresenter` into `CombatFlow`, `CombatLogBuilder` and `CombatModelBuilder`; one public control per file; rename `TownScreens2.cs`. |
| U3 | Watch | Low | `Live/LiveCombatView.cs:45-68` | Every `Changed` rebuilds the whole `BzCombatScreen` and re-subscribes its handlers; during playback that is once per event. Fine at 12 by 12, and the grid already has a separate fast path (`:30`). | Keep the screen and push new models into it (`screen.Update(model)`), as the grid already does. |
| U4 | Watch | Low | `Live/LiveCombatView.cs:21,34`; `Live/CombatPresenter.cs:118-121` | A 150 ms `DispatcherTimer` polls for server-initiated events, and `WhenIdleAsync` spins with `Task.Delay(2)`. | Raise an event from `EventPlayer.Enqueue` (marshalled) instead of polling; use a `TaskCompletionSource` for idle. |
| U5 | Watch | Low | `src/Ww.Blaze.Client.Avalonia/MainWindow.axaml.cs:22-76`; folders `Mock/`, `Gallery/` | Four start-up modes are parsed from raw arguments in the window constructor, and the mock and gallery screens ship in the release assembly. | Move argument parsing to `Program`, with an options record; put mocks behind `#if DEBUG` or in a separate gallery project. |
| U6 | Watch | Low | `Controls/Shell.cs:14`, `Gallery/KitPage.cs:14`, `Gallery/StatusPage.cs:12`, `Controls/PartyPanel.cs:20` | Resource lookup by string name (`$"Bz{name}Brush"`) with `!`, duplicated in several files; a typo is a runtime crash. | One `Theme` class with typed properties. |

### 3.9 Maintainability

| ID | Class | Sev | Where | Finding | Suggested fix |
|---|---|---|---|---|---|
| M1 | Bad | Medium | `src/Ww.Blaze.Content/HeroCreation.cs:47-51`; parsed at `Rules/DungeonFactory.cs:28`, `Server/Armory.cs:18,22,53,472`, `Server/DungeonSaves.cs:27`, `Rules/Prologue.cs:59,61` | A hero's identity is the persisted string `class:race:aura:m-a-m:name`, split on `:` in six production places with slightly different options (`TrimEntries` or not). `Armory.Join` writes `"{cls}:{race}:Ally::{name}"` (`Armory.cs:264`). It is part of the save format (P3). | A `HeroEntry` record with `Parse` and `Format` in `Content`; store it as an object in new saves, and migrate the string form. |
| M2 | Bad | Medium | `src/Ww.Blaze.Server/PlayerSession.cs` (859 lines, about 30 handlers) | Every command repeats the same "check the mode, call the machine, assign, save, reply, send current" sequence by hand (`:320-328`, `:331-364`, `:367-393`, `:396-467`). This is where S4 comes from. | One `Commit(step, seq)` helper and a handler table keyed by message type; split into `CampaignHandlers`, `DungeonHandlers` and `FightHandlers` partials. |
| M3 | Good | - | everywhere | Consistent naming, records for data, doc comments that explain why and cite the design documents. | Keep. |

### 3.10 Tests

| ID | Class | Sev | Where | Finding | Suggested fix |
|---|---|---|---|---|---|
| T1 | Good | - | `tests/*` | 313 `[Test]` methods, 474 test cases when run. Real Kestrel on port 0 with real sockets (`tests/Ww.Blaze.Client.Avalonia.Tests/LiveCombatTests.cs:34`), headless Avalonia, golden fights, takeover and timeout paths (`ServerTests.cs:178-227`). Test names read as specifications. | Keep. |
| T2 | Bad | Medium | `tests/Ww.Blaze.Server.Tests/PersistenceTests.cs` | There are no frozen save files: every persistence test writes with today's code and reads it back with today's code, so P3 cannot be caught. | Commit a save from each released schema version and assert it loads to known values. |
| T3 | Watch | Low | `tests/Ww.Blaze.Client.Avalonia.Tests/LiveCombatTests.cs:400,406`, `LiveWorldTests.cs:171` | Fixed `Task.Delay(400)` and `Task.Delay(300)` waits for hover tips: flaky on a slow CI agent. Test state also depends on the static `Hover.Current` (`Interaction/Hover.cs:33`), so these tests cannot run in parallel. | Inject a clock into `Hover` and `CardHover`; mark the affected classes `[NotInParallel]`. |
| T4 | Bad | Low | `tests/Ww.Blaze.Server.Tests/ServerTests.cs` | Negative protocol paths stop at `BadMessage` for invalid JSON; X2 and X3 go untested. | Add a table-driven malformed-input test. |

**Run during this review:** `dotnet test --solution Ww.Blaze.slnx` gave 474 passed, 0 failed, 0 skipped in 1 min 54 s (Rules 206, Server 63, Client.Core 21, Protocol 9, Avalonia 175). The Avalonia suite takes about 85% of the time.

### 3.11 Build, tooling, CI

| ID | Class | Sev | Where | Finding | Suggested fix |
|---|---|---|---|---|---|
| B1 | Good | - | `Directory.Build.props`, `Directory.Packages.props`, `global.json` | Central package management with transitive pinning, nullable enabled everywhere, MTP test runner; `dotnet build` of the solution reports **0 warnings**. | Keep. |
| B2 | Bad | Medium | repository root (no `.github/`, no pipeline file) | No CI: the golden test, end-to-end tests and the build run only when someone remembers. | A GitHub Actions workflow: restore, build `-warnaserror`, test, publish TRX. |
| B3 | Bad | Low | `Directory.Build.props:1-8` | No `TreatWarningsAsErrors`, `AnalysisLevel` or `EnforceCodeStyleInBuild`; the clean build is maintained by discipline only. | Add `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` and `<AnalysisLevel>latest-recommended</AnalysisLevel>`. |
| B4 | Watch | Low | `docs/blaze/architecture.md` sections 3 and 9 | `deploy/` (Dockerfile, compose) is in the plan but absent; `/health` exists (`ServerHost.cs:42`). | Add a Dockerfile with a volume for `--save-file` when deployment matters. |

### 3.12 Performance

| ID | Class | Sev | Where | Finding | Suggested fix |
|---|---|---|---|---|---|
| F1 | Good | - | `src/Ww.Blaze.Server/CatalogBuilder.cs:15-17`, `src/Ww.Blaze.Rules/BattleMap.cs:58-115` | The catalog is built once and cached; map layouts and their line-of-sight tables are pooled per size. | Keep. |
| F2 | Watch | Low | `src/Ww.Blaze.Rules/BattleMap.cs:77-82,113` | Each layout precomputes an n² line-of-sight table (n = 144 squares, about 10,000 traces), with `Parallel.For` the first time a size is used, inside a player's request. | Warm the pools at server start. |

---

## 4. Prioritized action list

| # | Action | Fixes | Effort |
|---|---|---|---|
| 1 | Stop overwriting the device token on `BadToken` (default off, keep a backup). | C1 | S |
| 2 | Require an explicit flag for the in-memory store; log which store is used. | P5 | S |
| 3 | Decouple the save format from engine records (save DTOs, explicit mapping), add frozen golden saves per schema version, and check `ContentVersion` and room ids on resume. | P3, P4, T2, M1 | L |
| 4 | Harden input: `RespectNullableAnnotations` and `RespectRequiredConstructorParameters`, catch `NotSupportedException`, add malformed-input tests. | X2, X3, T4 | S |
| 5 | Add CI with warnings as errors (build, all tests including the golden fights). | B2, B3 | S |
| 6 | Bound resources: rate-limit `/register` and `/ws`, bounded channels, evict idle sessions (and dispose their fights). | X4, X5, S3, R4 | M |
| 7 | Commit-after-persist in `PlayerSession` through one helper; split the class by area. | S4, M2, S5 | M |
| 8 | Move campaign rules out of `Armory` into `Rules`. | A3 | M |
| 9 | Client request pipeline: allow concurrent requests, remove timed-out waiters, catch-all in the read loop. | C2, C3 | S |
| 10 | Clean-ups: wire constants, `Rng` in `BattleMap`, split the large UI files, remove polling. | W4, S6-S8, R5, U2-U4 | M |
