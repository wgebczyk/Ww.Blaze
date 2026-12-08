# Blaze: senior engineering review

Date: 2026-12-07 · Commit: `cf69120` (main) · Scope: whole solution (src, tests, build, docs)

An independent second review, written separately by another reviewer, is in
[independent-review-2026-12-07.md](independent-review-2026-12-07.md).

## 1. Summary

Blaze is in good shape for a project of its age (~40k lines of C#, 7 projects, about 445 tests). The architecture
document was followed closely: a deterministic engine with no I/O, a server that owns every outcome, a separate wire contract
and a thin client. The layering holds and the source projects build with no warnings.

The main risks are in a few specific places, not spread through the code:

1. **Concurrency in the engine's reaction pause.** Each fight in ask mode parks a dedicated OS thread on semaphores. It works,
   but it makes a mid-fight save impossible, it can hang the session actor, and it leaks a thread if a fight is not disposed.
2. **Server lifetime and resource limits.** Sessions are never evicted, all queues are unbounded, `/register` is open, and the
   server keeps saves in memory unless `--save-file` is given.
3. **State consistency on failure.** Session handlers change in-memory state first and save afterwards. If the save or a later
   step throws, memory and disk no longer agree.
4. **Test reliability.** Two tests call an async helper that holds assertions without awaiting it, so they can pass when they
   should fail. Nothing runs the tests automatically, because there is no CI.
5. **Size of the orchestration classes.** `PlayerSession` (859 lines) and `CombatPresenter` (965 lines) carry most of the
   mode logic, with modes and refusals passed around as strings.

### Scorecard

| Area | Verdict | Notes |
|---|---|---|
| Architecture and layering | 🟢 Good | Rules, Protocol and Client.Core boundaries are respected; the server is the only place that combines them |
| Rules engine and determinism | 🟢 Good / 🟡 Watch | Saveable xoshiro RNG and a golden test of 2,400 fights. Map generation still uses `System.Random` |
| Server and concurrency | 🟡 Watch | Clean actor model; reaction thread parking, no eviction, unbounded queues |
| Persistence and saves | 🟢 Good / 🟡 Watch | WAL, hashed tokens, migration hook. Content version is stored but never checked |
| Security (scope: one-player game server) | 🟡 Watch | Fine on localhost; not ready for exposure on a network |
| Client (Core and Avalonia) | 🟡 Watch | One request in flight at a time, the token can be overwritten silently, fire-and-forget calls |
| Tests | 🟢 Good / 🔴 Bad | Broad and deterministic, but two assertions are not awaited and there is no CI |
| Build and tooling | 🟡 Watch | Central package management is good; no analyzers, warnings are not errors, no CI, no Docker |
| Documentation | 🟢 Good / 🟡 Watch | Rich design docs and decision and problem logs; `architecture.md` is out of date |

Legend: 🟢 Good: keep it · 🟡 Watch: fine today, a risk later · 🔴 Bad: fix it

### Severity counts

| Severity | Count |
|---|---|
| High | 6 (E1, S1, S2, P1, C1, T1) |
| Medium | 17 |
| Low | 18 |

---

## 2. What is good (keep doing this)

| # | Strength | Where |
|---|---|---|
| G1 | **Strict layering.** `Rules` has no I/O, no clock and no network. `Protocol` references neither `Rules` nor `Content`. `Client.Core` references `Protocol` only. `Wire.cs` is the single point that translates engine types to wire types. | csproj references, `src/Ww.Blaze.Server/Wire.cs` |
| G2 | **A deterministic, saveable RNG** (xoshiro256** seeded through splitmix64, with no modulo bias). Its full state round-trips through a save. | `src/Ww.Blaze.Rules/Rng.cs` |
| G3 | **A golden regression test of 2,400 recorded fights.** Any change to balance or behaviour shows up as a diff, and an environment variable regenerates the file. | `tests/Ww.Blaze.Rules.Tests/FightGoldenTests.cs` |
| G4 | **A session actor** (one `Channel<Work>` and one loop per player), so the engine needs no locks. Takeover, detach and timeouts all arrive as messages. | `src/Ww.Blaze.Server/PlayerSession.cs:17-125` |
| G5 | **Generations on timers.** A stale reaction timeout is ignored because it carries the generation and the prompt id. | `PlayerSession.cs:119`, `:735-756` |
| G6 | **A careful Hello handshake.** A timeout races the read without cancelling the socket, and the server checks the protocol version and the token before it attaches a session. | `src/Ww.Blaze.Server/ServerHost.cs:50-85` |
| G7 | **Persistence done right for the scale.** SQLite in WAL mode, tokens stored as SHA-256 hashes, parameterised SQL everywhere, upserts in a transaction, and a migration chain with a version guard. | `SqliteSaveStore.cs`, `WorldSave.cs` (`SaveMigrations`) |
| G8 | **Saves hold choices and stats are derived.** Hero numbers are rebuilt from `PartySpec` and loadouts, so a balance change does not corrupt a save. | `src/Ww.Blaze.Server/DungeonSaves.cs:17-35` |
| G9 | **Source-generated System.Text.Json** with a polymorphic discriminator, which is AOT-friendly and easy to read from JavaScript. | `src/Ww.Blaze.Protocol/ProtocolJson.cs` |
| G10 | **Immutable campaign state with a pure state machine** (`CampaignMachine` returns a `CampaignStep` holding a refusal), which is easy to unit test. | `src/Ww.Blaze.Rules/CampaignState.cs` |
| G11 | **A real end-to-end test pyramid.** Rules tests, socket-level server tests, headless client tests against a live server, and headless Avalonia UI tests. | `tests/*` |
| G12 | **Clean source build.** 0 warnings in `src/`, nullable reference types on, central package management with transitive pinning. | `Directory.Build.props`, `Directory.Packages.props` |
| G13 | **Disciplined design records.** `decisions.md` and `problems.md` log each choice with its id, date and status, and code comments point back to them (D12, P15 and others). | `docs/blaze/implementation/` |
| G14 | **The server validates input.** Hero indexes, level ranges, presets and modes are checked before any state changes. | `Armory.cs:343-420`, `PlayerSession.cs:261-263` |

---

## 3. Findings by area

Each finding has an id, a severity, a verdict (🔴 Bad or 🟡 Watch), a location, the issue and a recommendation.

### 3.1 Architecture and design

| Done | Id | Sev | Verdict | Location | Issue | Recommendation |
|---|---|---|---|---|---|---|
| [x] | A1 | **Medium** | 🔴 | `Server/PlayerSession.cs` (859 lines) | The session is a god class. It mixes message dispatch, the mode guard (`_campaign is not { Mode: … }` repeated about 15 times), the town, rune, level-up, dungeon and fight handlers, checkpointing and the timer. Each new screen makes it longer. | Split it into per-mode handlers, for example `ITownHandler`, `IDungeonHandler` and `IFightHandler`, behind a table keyed by mode that holds the allowed messages. Keep the actor loop itself small. |
| [x] | A2 | **Medium** | 🔴 | `PlayerSession.cs:283-297`, `GameClient.cs:205`, `Refused(..., "WrongMode")` | **The protocol is stringly typed.** Modes (`"combat"`, `"town"`, `"result"`), refusal reasons and screen names (`"temple"`, `"partyHall"`) are free strings on both sides. A typo compiles and fails only at run time. | Add wire enums, or constant classes in `Protocol`, for `Mode`, `RefusalReason` and `TownScreen`. Serialize them as strings with `JsonStringEnumConverter` so the JavaScript client is unaffected. |
| [ ] | A3 | **Low** | 🟡 | `architecture.md` §7.1 | The planned generation of a JSON Schema or TypeScript contract, and the CI drift check, do not exist yet. That is fine until the JavaScript client starts. | Add it before work on the browser client begins. |
| [x] | A4 | **Low** | 🟡 | `PlayerSession.cs:546` | The seed of a level comes from `Random.Shared`, not from a world seed. A campaign therefore cannot be reproduced from `(world seed, commands)`, which principle 5 of the architecture implies. | Store a world seed in `CampaignState` and derive each level's seed from `(world seed, level, attempt)`. |

### 3.2 Rules engine

| Done | Id | Sev | Verdict | Location | Issue | Recommendation |
|---|---|---|---|---|---|---|
| [x] | E1 | **High** | 🟡 | `Rules/Encounter.Reactions.cs:79-130` | **The reaction pause parks a dedicated OS thread for each fight**, handed over with two semaphores. Consequences: (a) the session actor blocks in `_toCaller.Wait()` with no timeout, so a bug in the engine (an infinite loop, for example) hangs that player's actor forever; (b) the paused state lives on a thread stack, so **a fight cannot be checkpointed mid-fight** (the known limit "a restart loses the fight in progress"); (c) a fight that is never disposed leaks its thread, which matters together with S1. | Short term: give `HandOver` a timeout that fails the fight, and audit every path that drops `_fight`. Long term: turn the resolution into an explicit continuation or step machine (a queue of pending steps), so a pause is plain data. That also makes mid-fight saves possible. **Done 2026-12-08:** timeout and `Failed` first; then the thread was replaced by a step machine (`Encounter.Frames.cs`, problems.md P15), so a pause is plain data and (a) and (c) are gone. Mid-fight saves (b) followed the same day: `Encounter.Save`/`Restore`, checkpoints after every fight command in the server. |
| [x] | E2 | **Medium** | 🟡 | `Rules/BattleMap.cs:344` | Room layouts are generated with `new System.Random(seed)`. The .NET documentation does not promise that the seeded algorithm stays the same across runtime versions. An upgrade could change every layout, break the golden test and change existing saves on resume (the layout is identified by `LayoutId`). | Generate layouts with your own `Rng`. Regenerate the golden file once, deliberately. |
| [x] | E3 | **Low** | 🟡 | `BattleMap.cs:113` | `Parallel.For` inside a static `ConcurrentDictionary.GetOrAdd` factory. Under concurrent first use the factory can run twice, and it uses the thread pool from inside the server's request path. The cost is small, but it runs on the first fight of each map size. | Warm the pools at server start up, or wrap them in `Lazy<T>`. **Done 2026-12-08:** both. `Pools` and `Empties` hold `Lazy<T>`, so concurrent first users wait for one build; `BattleMap.Warm(rules)` builds the pool in the background at server start (`SessionShutdown.StartAsync`). |
| [x] | E4 | **Low** | 🟡 | `CampaignState.cs:34` | Loot and essence are `double`. The fees and halving rules (`KeptLoot`) will build up floating-point drift in a save that lasts for months. | Use `int` (smallest unit) or `decimal` for currencies. Round in exactly one place. **Done 2026-12-08:** `decimal` (prices are fractional by design, and the v1 save has 120.5 loot). `Money.Of(double)` is the one conversion from the cost math, rounded to 6 places (.NET converts a double to decimal exactly, noise included). The campaign, dungeon state, run figures, fees and saves are `decimal`; the protocol DTOs stay `double` (display only) and `Wire` casts. Old saves load unchanged. |
| [x] | E5 | **Low** | 🟡 | `CampaignState.cs:34` | The "immutable" record holds mutable arrays (`int[] Wounds`, `HeroProgress[]`, `int[] FreeUndo`). Equality compares references, and a caller can change shared state. | Use `ImmutableArray<T>`, as `Loadouts` already does with `ImmutableList`. **Done 2026-12-08:** `ValueArray<T>` (`Rules/ValueArray.cs`), an `ImmutableArray<T>` with item equality: `ImmutableArray<T>` alone still compares the array reference. Used for `Wounds`, `FreeUndo`, `Heroes`, `LevelsGained`; `ToArray()` gives a copy to change, `SetItem` a changed copy. `ValueMap<TKey, TValue>` (`Rules/ValueMap.cs`) does the same for maps, order-free. Then the rest went too: `CampaignState.Loadouts`, `Stash.Runes` and every list and map in `Loadout` (armor, armor runes, power runes, upgrades), so a whole campaign state compares by content (`CampaignValueTests`). |

### 3.3 Server, concurrency and lifetime

| Done | Id | Sev | Verdict | Location | Issue | Recommendation |
|---|---|---|---|---|---|---|
| [x] | S1 | **High** | 🔴 | `Server/ServerHost.cs:17` (`SessionHub`) | **Sessions are never evicted.** Every player who ever connects keeps a `PlayerSession`, its loop task, its loaded world and possibly a parked engine thread (E1) until the process exits. Memory and thread use grow without bound. | Evict a session after N minutes with no connection: checkpoint, dispose the fight, complete the inbox and remove it from the dictionary. Guard against a race with a reconnect, for example by evicting through the actor itself. |
| [x] | S2 | **High** | 🔴 | `PlayerSession.cs:76-81`, every `SaveWorldMap()` call site | **No transactional boundary between memory and storage.** Handlers assign `_campaign = step.State` and then call `SaveWorldMap()`. If the save throws (a full disk, a locked database) or a later line throws, the loop logs the error and replies `InternalError`, but memory keeps the new state while disk keeps the old one. A restart then silently rolls the player back. | Compute the new state, persist it, then commit it to the fields. Alternatively, on any exception in `Handle`, reload the session from the store, so memory and disk agree again. |
| [ ] | S3 | **Medium** | 🟡 | `Connection.cs:11`, `PlayerSession.cs:26` | Both channels are unbounded. A slow or stalled client makes the outgoing queue grow, and a fast client can flood the inbox. | Use bounded channels. For outgoing messages, drop the connection when the queue is full (the client reconnects and gets a fresh snapshot, which the design already supports). |
| [x] | S4 | **Medium** | 🟡 | `PlayerSession.cs` throughout | SQLite runs synchronously inside the actor loop. That is fine today, but every checkpoint blocks a thread-pool thread, and a slow disk stalls the player. | Acceptable at this scale. If it is ever measured as a problem, use a write-behind queue for each session. Note it, do not fix it yet. **Done 2026-12-08 (differently):** a write-behind queue would send replies before the save lands and undo S2, so instead every store call runs on one dedicated thread (`StoreThread.cs`) and is awaited. The session loop, the route table, the saving handlers, `SessionContext` and `SessionSaves` are async; `/register` and the token check use the same thread. The loop still saves first and replies after, but holds no thread-pool thread while the disk works, and sessions no longer compete for SQLite's write lock. A slow disk still delays that player's reply, as save-first requires. Shutdown stops the sessions, then lets the store thread finish what is queued. `StoreThreadTests` covers it. |
| [ ] | S5 | **Low** | 🟡 | `Connection.cs:45`, `ServerHost.cs:55` | A fire-and-forget `Task.Delay(...).ContinueWith(_dead.Cancel)` runs and the `CancellationTokenSource` is never disposed. The Hello timeout's `Task.Delay` is not cancelled. These are small leaks for each connection. | Pass a cancellation token to the delays and dispose the CTS. |
| [ ] | S6 | **Low** | 🟡 | `Server/Program.cs` | Arguments are parsed by hand, `double.TryParse` depends on the culture, and nothing is read from `appsettings` or the environment. | Bind `ServerOptions` with `builder.Configuration` (command line plus environment variables), which Docker needs anyway. |

### 3.4 Persistence and saves

| Done | Id | Sev | Verdict | Location | Issue | Recommendation |
|---|---|---|---|---|---|---|
| [x] | P1 | **High** | 🔴 | `ServerHost.cs:36`, `Server/Program.cs` | **The default store is in memory.** Without `--save-file`, every world is lost on restart, and nothing in the logs says so. The client then registers again silently (C1), so the player never notices until the progress is gone. | Default to a SQLite file in a data folder. Make the memory store an explicit `--in-memory` option, and log a warning at start up when it is used. |
| [x] | P2 | **Medium** | 🟡 | `WorldSave.cs:18`, `Hello.ContentVersion` | The content version is stored in every save and sent by the client, but **it is never compared**. A save from older content loads without a check, and a client with an old catalog is not told. | On load, compare the stored version and log or migrate it. In the Welcome, flag a catalog mismatch so the client fetches `/catalog` again. **Done 2026-12-08:** on load the stored version is compared and logged, and a fight saved in the middle under other content starts again from its seed (`DungeonSaves.Resume`, `SessionSaves.Load`). `GameClient` now keeps the catalog it fetched and sends its version in Hello; the server compares it and sets `Welcome.CatalogStale` (a new optional field, logged), and the client fetches the catalog again when the flag is set or the Welcome's version differs. `CombatPresenter` reads the client's catalog instead of its own copy. |
| [x] | P3 | **Medium** | 🟡 | `WorldSave.cs` (`SaveMigrations`) | The migration chain is empty and has no test that loads an old save. The first real migration will be written under pressure. | Commit sample saves (v1 JSON) as test fixtures now. Each future migration then gets a "v(n) fixture loads" test. |
| [ ] | P4 | **Low** | 🟡 | `PlayerSession.cs:785` | `OnContinue` builds a `WorldSave` by hand with the mode `"menu"`, while other code uses `DungeonSaves.DungeonMode` and `WorldMode`. The mode constants are spread out. | Route every save through `DungeonSaves.Capture…` and keep the save mode names in one enum. |

### 3.5 Security (scope: a single-player game server)

| Done | Id | Sev | Verdict | Location | Issue | Recommendation |
|---|---|---|---|---|---|---|
| [ ] | X1 | **Medium** | 🟡 | `ServerHost.cs:43` | `POST /register` has no limit: anyone who can reach the port can create unlimited players and rows (and sessions, S1). | Add ASP.NET Core rate limiting on `/register`, and on new sockets for each IP address, before the server is exposed beyond localhost. |
| [ ] | X2 | **Low** | 🟡 | `Client.Core/TokenStore.cs` | The device token is a plain-text file in `%LOCALAPPDATA%`. It is acceptable for a game, but the token is a bearer credential. | Consider DPAPI on Windows or the OS keychain later. Document it in architecture open item 13.2. |
| [ ] | X3 | **Low** | 🟡 | `ServerHost.cs` | There is no TLS or origin check on `/ws`. That is fine on localhost. A browser client later needs an `Origin` check and `wss`. | Track it for the browser-client milestone. |

### 3.6 Client (Client.Core and Avalonia)

| Done | Id | Sev | Verdict | Location | Issue | Recommendation |
|---|---|---|---|---|---|---|
| [x] | C1 | **High** | 🔴 | `Client.Core/GameClient.cs:107-119` | **A bad token silently destroys the link to the player's world.** `ReregisterOnBadToken` is on by default. After a `BadToken` refusal the client registers and **overwrites the token file**. If the client points at the wrong server, or the server briefly starts with another database (or in memory, P1), the real token is gone for good. | Never overwrite a stored token without asking. Keep the old token (`device-token.bak`, or a token per server URL), ask the user, or turn the option off by default outside development. |
| [x] | C2 | **Medium** | 🔴 | `GameClient.cs:157-166` | `RequestAsync` holds `_sendLock` **until the reply arrives**, not only while it sends. Only one request can be in flight. A slow preview query blocks End Turn, and a stuck reply blocks every action for 30 seconds. | Release the lock after `SendAsync`. Replies are matched by sequence number already, so concurrency is safe. |
| [x] | C3 | **Medium** | 🔴 | `GameClient.cs:165` | When a request times out, its `TaskCompletionSource` stays in `_waiting` (a leak), and the late reply is matched to nothing. | Remove the entry in a `finally` block. |
| [x] | C4 | **Medium** | 🟡 | `Live/*Presenter.cs` (12 copies of `Run`) | The `Run(Func<Task>)` helper is copied into each presenter, and it is called fire-and-forget (`_ = Run(...)`). It catches only five exception types, so a `JsonException` or `NullReferenceException` becomes an unobserved task exception, and the UI never shows it. | Move it into one `PresenterBase` or `UiCommand` helper. Catch every exception there, log it and show a notice. **Done 2026-12-08:** `Live/UiCommand.cs`, used by all 12 presenters (each keeps a one-line `Run`). `RunAsync` never throws: server and network failures become the notice as before, anything else is traced with its stack and shown as "Something went wrong", and a redraw that throws is caught too. The approach hover in `CombatPresenter` (fire-and-forget outside `Run`) now catches its failures as well. |
| [x] | C5 | **Medium** | 🟡 | `GameClient.cs:173-192` | An unknown server message type throws in `ReadServer`, which ends the read loop and disconnects. Any protocol addition hard-breaks older clients. | Skip unknown `type` discriminators (log them). Rely on `ProtocolVersion` only for breaking changes. |
| [x] | C6 | **Medium** | 🔴 | `Live/CombatPresenter.cs` (965 lines) | The presenter is very large. It combines input state, previews, approach logic, animation playback and commands. | Extract the hover and targeting state machine and the playback queue into separate classes that can be tested on their own. **Done 2026-12-08:** `Live/CombatTargeting.cs` holds the mode, the previews, the hover, click and Cancel decisions and the grid overlays, and sends nothing. `Live/CombatLog.cs` turns the events the playback steps through into log rows. The playback loop itself (`DrainAsync`, 7 lines) stays in the presenter. `CombatPresenter` is down to 605 lines. `CombatTargetingTests` covers targeting and `UiCommand` without a server. |
| [ ] | C7 | **Low** | 🟡 | `GameClient.cs` events, `MenuPresenter.cs:25` | Client events are raised on the socket reader's thread. Most subscribers post to the dispatcher, but each one has to remember to (`MenuPresenter` relays `Changed` from the reader thread). | Marshal once, in a UI adapter: give `GameClient` a `SynchronizationContext` option, or make one wrapper post every event. |
| [ ] | C8 | **Low** | 🟡 | `MainWindow.axaml.cs:22-84`, `Mock/`, `Gallery/` | The production executable carries the mock screens, the gallery and about 15 command-line switches, all parsed by hand. | Move the mock screens and the gallery into a separate dev host project, or put them behind `#if DEBUG`. Parse the arguments with `System.CommandLine`. |

### 3.7 Tests

| Done | Id | Sev | Verdict | Location | Issue | Recommendation |
|---|---|---|---|---|---|---|
| [x] | T1 | **High** | 🔴 | `Rules.Tests/DungeonStateSlowTests.cs:82,87` | **Assertions that are never awaited.** `FinishFight(s)` is `async Task` and holds `await Assert.That(...)`, but the test calls it without `await` (CS4014). Its assertions may never be checked, and if the helper continues asynchronously it **changes `DungeonState` at the same time** as the test's loop. The test can pass falsely, or fail intermittently. | Add `await`. |
| [x] | T2 | **Medium** | 🔴 | `Client.Avalonia.Tests/LiveCombatTests.cs:263` | The same pattern: `Save(...)` holds an assertion and is not awaited. | Add `await`, and see T3. |
| [x] | T3 | **Medium** | 🔴 | build output | 13 warnings in the test projects, including CS4014 ×6 and nullable warnings. Warnings are not errors, which is how T1 got in. | Set `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, or at least `<WarningsAsErrors>CS4014;nullable</WarningsAsErrors>`, in `tests/Directory.Build.props`. Fix the 13 warnings. |
| [x] | T4 | **Medium** | 🟡 | Avalonia render tests | The UI tests save PNG renders under `renders/` but **compare them with nothing**, so a visual regression passes. | Add a pixel-diff baseline for the key screens, with a tolerance, or state that they are review artifacts only. |
| [x] | T5 | **Low** | 🟡 | `Rules.Tests` (`*SlowTests`) | Slow tests are separated only by name, so the fast loop always runs them too. | Tag them with a category or property and filter it in local runs. |

### 3.8 Build, tooling and delivery

| Done | Id | Sev | Verdict | Location | Issue | Recommendation |
|---|---|---|---|---|---|---|
| [ ] | B1 | **Medium** | 🔴 | repo root (no `.github/`) | **There is no CI.** About 445 tests, including the golden fights test, run only when someone remembers to run them. | Add a GitHub Actions workflow: restore, build with warnings as errors, then the tests (headless Avalonia works on Linux runners), and publish the test results. |
| [ ] | B2 | **Low** | 🟡 | `Directory.Build.props` | No analyzers are configured (`AnalysisLevel`, `EnforceCodeStyleInBuild`), and `.editorconfig` has only 4 rules. | Turn on `<AnalysisLevel>latest-recommended</AnalysisLevel>` and grow `.editorconfig` step by step. |
| [ ] | B3 | **Low** | 🟡 | `Tools.BalanceRipper.csproj` | It repeats `TargetFramework`, `Nullable`, `ImplicitUsings` and `LangVersion` from `Directory.Build.props`. | Remove the duplicates. |
| [ ] | B4 | **Low** | 🟡 | architecture §3 and §9 | The `deploy/` folder (Dockerfile, compose) and structured logging are planned but missing. | Add them when the server first runs outside a developer machine, together with P1 and S6. |

### 3.9 Documentation

| Done | Id | Sev | Verdict | Location | Issue | Recommendation |
|---|---|---|---|---|---|---|
| [ ] | D1 | **Low** | 🟡 | `docs/blaze/architecture.md` header | It still says "draft … Nothing in this document is implemented yet". Most of it now is, and some parts changed (for example the reaction threads, and no catalog file in the build). | Update the status, mark each section as implemented, changed or pending, and link the decision ids. |
| [ ] | D2 | **Low** | 🟡 | repo root | There is no README: nothing explains how to build, run the server and client, run the tests or regenerate the golden file. Today that knowledge is spread through code comments (`Server/Program.cs`, `MainWindow` XML docs). | Add a short `README.md` with the commands. |

---

## 4. Prioritized action list

| Done | Order | Id(s) | Action | Effort |
|---|---|---|---|---|
| [x] | 1 | T1, T2, T3 | Await the async test helpers. Turn CS4014 and nullable warnings into errors. | XS |
| [x] | 2 | C1, P1 | Stop overwriting the token silently. Make SQLite the default store, and warn when the memory store is used. | S |
| [ ] | 3 | B1 | Add a CI workflow that builds and runs every test. | S |
| [x] | 4 | S2 | Persist first, then commit to memory (or reload on failure) in `PlayerSession`. | S–M |
| [x] | 5 | S1, E1 (short term) | Evict idle sessions. Add a timeout to the engine hand-over. Audit fight disposal. | M |
| [x] | 6 | C2, C3, C5 | Release the send lock after sending, remove timed-out waiters, tolerate unknown message types. | S |
| [x] | 7 | E2 | Generate map layouts with `Rng`, then regenerate the golden file. | S |
| [x] | 8 | A2, A1 | Add enums for modes and refusals to the protocol, then split `PlayerSession` by mode. | M–L |
| [x] | 9 | P2, P3 | Check the content version, and add save fixtures to the tests. | S |
| [x] | 10 | E1 (long term) | Replace thread parking with an explicit continuation, which unlocks mid-fight checkpoints. (Step machine and mid-fight checkpoints done.) | L |
| [ ] | Later | X1, S3, rest | Rate limiting and bounded queues before network exposure; the Low items. (C4, C6 done 2026-12-08.) | — |

Effort: XS < 1 h · S ≤ 1 day · M 2–4 days · L ≥ 1 week.

---

## 5. Comparison with the independent review

A subagent reviewed the code separately, without reading this document. Its report is
[independent-review-2026-12-07.md](independent-review-2026-12-07.md), with about 60 findings. It also ran the full test suite:
**474 of 474 passed** in 1 min 54 s.

### 5.1 Both reviews found these, so confidence is high

| Topic | This review | Independent | Agreed severity |
|---|---|---|---|
| A bad token overwrites the stored token | C1 | C1 | **High** |
| The server defaults to the in-memory store | P1 (High) | P5 (Medium) | **High**, because together with C1 it loses worlds |
| Memory and the store disagree after a failure in a handler | S2 (High) | S4 (Medium) | High |
| Sessions are never evicted | S1 (High) | S3 (Medium) | High |
| One parked OS thread for each fight | E1 (High) | R4 (Medium) | Medium to High (see 5.4) |
| The content version is stored but never checked | P2 | P4 | Medium; the independent review also shows that a resumed run trusts saved room ids |
| Seeded `System.Random` in map generation | E2 | R5 | Medium |
| Unbounded queues and open `/register` | S3, X1 | X4, X5 | Medium |
| One request in flight on the client, and a timeout leak | C2, C3 | C2 | Medium |
| A god-class session and a stringly typed protocol | A1, A2 | M2, W4, S6 | Medium |
| `CombatPresenter` is too large | C6 | U2 | Medium |
| No CI, no warnings as errors | B1, T3 | B2, B3 | Medium |
| Money is `double`; "immutable" records hold arrays | E4, E5 | R6, R7 | Low |
| Mocks ship in the release build; arguments parsed by hand | C8, S6 | U5, X6 | Low |
| `architecture.md` is out of date; schema and TypeScript generation missing | D1, A3 | A4, W3 | Low |

### 5.2 Only the independent review found these (new, worth adopting)

| Id there | Sev | Finding |
|---|---|---|
| **P3** | **High** | **The save format is the shape of the engine's records.** `WorldSave` embeds `CampaignState` and `DungeonCheckpoint` directly, and System.Text.Json fills in defaults for missing fields. Renaming a property in `Rules` loads old saves "successfully" with data missing. Fix: separate save DTOs, frozen save fixtures, `JsonUnmappedMemberHandling.Disallow`. This goes further than my P3. |
| **X2** | Medium | `{"type":"hello","seq":1}` reads as `Token = null`, so `PlayerOf(null)` throws a NullReferenceException outside any try block. Verified with a probe. Fix: `RespectNullableAnnotations` and `RespectRequiredConstructorParameters`. |
| **X3** | Medium | A message with no `type` throws `NotSupportedException`, which is not caught, so the socket drops with an unhandled-exception log line. Verified with a probe. |
| **A3** | Medium | Campaign rules (upgrade eligibility, hero joining, loadout reconciliation) sit in `Server/Armory.cs`. They belong in `Rules`, where the simulator can run them. |
| **M1** | Medium | A hero is the persisted string `class:race:aura:m-a-m:name`, split on `:` in six places. Use a typed `HeroEntry`. |
| S3 (part) | Medium | `GetOrAdd` with a factory that starts `Task.Run` can, under a race, start a second loop that nobody owns. Use `Lazy<PlayerSession>`. |
| S5 | Low | `Wire.Answer(_fight, msg, Next())` uses up a sequence number even when it returns null, so the client falsely flags `Desynced`. |
| C3 | Low | The client's read loop does not report `Disconnected` for a `NotSupportedException`, so waiters hang for 30 s. |
| P6 | Low | The SQLite schema has no `PRAGMA user_version` for future DDL migrations. |
| T3 | Low | Fixed `Task.Delay(300/400)` waits and the static `Hover.Current` make UI tests flaky and unsafe to run in parallel. |
| U3, U4 | Low | The combat screen is rebuilt for every event, and a 150 ms timer polls instead of reacting to events. |
| S8, S9, A5, R8 | Low | `PrologueEnd` duplicates `Prologue.LastLevel`, `"undercroft"` is hard-coded 6 times, a test-only `DungeonSaves.Checkpoint` path exists, a static `Diagnostics` sits in the engine, and the monster AI lives inside `Encounter`. |

### 5.3 Only this review found these

| Id here | Sev | Finding |
|---|---|---|
| **T1, T2** | **High / Medium** | **Assertions that are never awaited** (`DungeonStateSlowTests.cs:82,87`, `LiveCombatTests.cs:263`). The independent review reported "0 warnings": an incremental build skips projects that are already up to date, so it never showed the CS4014 warnings. A `--no-incremental` build shows 13 warnings in the test projects. This is a real blind spot and the strongest reason for warnings as errors. |
| E1 (part) | High | `HandOver` waits with **no timeout**, so a bug in the engine hangs that player's actor for good. |
| C4 | Medium | The `Run` helper is copied into 12 presenters, and exceptions it does not catch become unobserved. |
| C5 | Medium | An unknown message type from the server disconnects the client, which hard-breaks older clients on any protocol addition. |
| T4 | Medium | UI render tests write PNG files but compare them with nothing. |
| A4, D2, T5 | Low | No world seed (a campaign cannot be reproduced), no README, slow tests are not tagged. |

### 5.4 Where the severities differ

- **E1 (thread parking):** High here, Medium there. I keep it High because the wait has no timeout (a hang) and because it
  blocks mid-fight checkpoints. Medium is reasonable if the timeout is added soon.
- **S1, S2, P1:** High here, Medium there. They are High only together with C1, a network-exposed server, or a disk
  failure. Treat them as **High before the server runs anywhere but localhost**.
- **P3 (save format coupling):** High there, and I had only the fixture part of it, at Medium. **I accept High.** It is the most
  expensive item to fix later.

### 5.5 Merged top 10

| Done | # | Action | Source ids |
|---|---|---|---|
| [x] | 1 | Await the async test helpers; make CS4014 and nullable warnings errors; always build with `--no-incremental` in CI | T1, T2, T3 / B3 |
| [x] | 2 | Keep the old token instead of overwriting it; make SQLite the default store and log which store is in use | C1, P1 / C1, P5 |
| [ ] | 3 | Add a CI workflow (build with `-warnaserror`, run every test including the golden fights) | B1 / B2 |
| [x] | 4 | Turn on strict JSON (`RespectNullableAnnotations`, required parameters), catch `NotSupportedException`, add malformed-input tests | X2, X3, T4 (independent) |
| [x] | 5 | Separate save DTOs from engine records, and commit frozen save fixtures | P3 (independent), P3 |
| [x] | 6 | Persist first, then commit to memory, through one `Commit` helper in `PlayerSession` | S2 / S4, M2 |
| [x] | 7 | Evict idle sessions (`Lazy` creation); add a timeout to the engine hand-over | S1, E1 / S3, R4 |
| [x] | 8 | Client: release the send lock after sending, remove timed-out waiters, tolerate unknown messages, report every read-loop failure | C2, C3, C5 / C2, C3 |
| [x] | 9 | Check the content version on resume, and validate saved room ids | P2 / P4 |
| [x] | 10 | Generate map layouts with `Rng`; move campaign rules from `Armory` into `Rules`; add typed `HeroEntry` and wire-mode constants | E2, A2 / R5, A3, M1, W4 |
