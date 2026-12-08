# Blaze: application architecture (draft)

Status: **draft for review**, written 2026-11-18. It describes how the game is split into a server, a shared content layer and
clients. The rules themselves live in [rules.md](rules.md) and its companions; the high-level UI design is a separate canvas
(screen map, combat grid, dungeon level, hero sheet, shared components) and is only used here to shape components. Nothing in this
document is implemented yet. Sequencing against the rules work is in section 12 and [roadmap.md](roadmap.md).

## 1. Decisions

| Topic | Decision |
|---|---|
| Authority | **Server-authoritative.** All battle calculation, RNG, world state and progression run on the server. |
| World model | One **separate world per player**, held as a save game on the server. No shared world, no player-to-player interaction. |
| Players | One player controls the whole party. |
| Server | ASP.NET Core on .NET 11, a single process, runnable twice side by side or in Docker. No in-process or offline client mode. |
| Clients | **Avalonia UI** first, **HTML + JS** later. The protocol is language-neutral, so the clients share no C# at runtime. |
| Transport | **One WebSocket** for every command and event. HTTP only for login, the catalog and art assets. |
| Content | **C# code**, not data files and no DSL. A generated, display-only catalog is exported for non-.NET clients. |
| Art | Raster images (tokens, portraits, backgrounds), shipped as a separate hashed asset pack, referenced by key. |
| Scale | Rooms are small (12 × 12 in the design), the world map is small, and an infinite world after the main campaign is deferred. |

## 2. Principles

1. **The client never decides an outcome.** It sends intents and draws results. Rolls, line of sight, movement cost, hit chance,
   fog and loot are computed on the server.
2. **The server sends what the UI shows, not what the rules need.** Clients are thin, because a browser client cannot reuse the C#
   engine.
3. **Structured data over strings.** The server sends ids, numbers and enums. Clients format text, which keeps localization possible.
4. **Hidden stays hidden.** Undiscovered rooms and their contents are never sent. Fog of war is enforced by omission.
5. **Deterministic engine.** `(seed, commands)` reproduces a fight exactly. That gives replays, regression tests and one engine for
   the game and for the balance simulator.
6. **Stored choices, derived stats.** Saves hold the player's picks. Anything computed from rules is recomputed, so balance changes
   do not corrupt saves.

## 3. Projects

```
Ww.Blaze.Rules                deterministic engine, seeded RNG, no IO, no clock
Ww.Blaze.Content              classes, races, creatures, powers, maps, as C#; plus catalog generator
Ww.Blaze.Protocol             commands, events, queries, snapshots, DTOs: the wire contract
Ww.Blaze.Server               ASP.NET Core: auth, session actor, save store, WebSocket endpoint, asset hosting
Ww.Blaze.Client.Core          WebSocket client, mirrored state, event queue (no UI types)
Ww.Blaze.Client.Avalonia      shell, screens, controls
Ww.Blaze.Tools.BalanceRipper  simulator; consumes Rules and Content
assets/                       raster art source and manifest build
deploy/                       Dockerfile, compose
```

Dependency rules:

- `Rules` and `Content` know nothing about the network, `Protocol` or clients.
- `Protocol` references neither `Rules` nor `Content`.
- `Server` is the only project that references `Rules`, `Content` and `Protocol` together.
- `Client.Core` references `Protocol` only. Display text and art come from the catalog and the asset pack, not from `Rules`.
- The simulator stays a tool: it uses `Rules` and `Content` directly and never goes through the server.

`Client.Core` also provides a headless client, used for end-to-end tests against the real server.

## 4. Content

Content stays in C#. A new class, race or ten new powers are a few files, and the type system, refactoring and unit tests are worth
more than editable data. No data format means no DSL for odd powers: a power with an unusual effect is written as code.

- **Definitions and behavior live together in `Content`**, plugged into the `Rules` engine.
- **Stable ids.** Every class, race, creature, power, rune and map has a permanent string id. Saves and events refer to ids only.
  Renaming a display name is free; changing an id needs a save migration.
- **Content version** is the hash of the generated catalog. Saves record it, and the client reports it on connect.
- **Catalog (generated).** A build step reflects over `Content` and writes `catalog.json`: ids, display names, descriptions, costs,
  ranges, art keys, and the lookup tables the UI needs. It is display data only, never behavior, and nobody edits it by hand. The
  Avalonia client can use the same file, so both clients are fed identically. It is built when the JS client starts, or earlier if
  the Avalonia work wants it.
- **Precomputed line of sight** (per map, bitsets) is content too. The server uses it as the authority. It is an optional download
  for clients that want instant hover feedback, but see 7.3: the default is that the server answers previews.

## 5. Art assets

- Raster files (PNG or WebP) for tokens, portraits, room-type and power images, backgrounds.
- **Content refers to art by key only**, for example `creature.cinder_brute.token`. Art is not part of `Content` and `Content` has
  no image dependency.
- A **manifest** maps key to file, size and content hash. It is built from the `assets/` folder.
- The client downloads the manifest after login, fetches missing files over HTTP, and caches by hash. In Docker the server or a
  static file server delivers the folder.
- **Placeholder fallback.** A missing key renders a generic token, so content can be written before the art exists.
- Spritesheets or atlases are a later optimization; nothing in the protocol depends on them.

## 6. Server

### 6.1 Session actor

- A connected player gets one **session actor**: a single-threaded loop reading a `Channel<Command>`. The rules engine therefore
  needs no locking.
- **One active session per player**, enforced by a lease or row lock. A second login **takes over**: the server closes the old
  socket and the new connection gets a fresh snapshot. This covers a client that died, a lost connection and two browser tabs.
  Because the engine is turn-based and state is checkpointed, takeover loses nothing.
- The world of a player is loaded into memory on connect and written back at checkpoints. Nothing is shared between players, so
  scaling out is sharding by player id behind sticky routing. There is no distributed state to design.

### 6.2 Modes

The screen flow is a server-side state machine, persisted in the save:

```
MainMenu → World → Dungeon ⇄ Combat → LevelResult → (LevelUp) → Town ⇄ PartyHall → NewHero
                                                                 World ←───────────┘
```

The client renders the mode the snapshot names. It cannot skip a mode, so it cannot, for example, leave a level without paying the
loot penalty. Hero sheet is an overlay available in every mode.

### 6.3 Persistence

- **SQLite** on a Docker volume (one container, no extra service), behind an `ISaveStore` interface so Postgres stays a swap
  for later.
- **Combat logs are stored** in the database when a battle ends (the full event stream with explain data). They are kept for
  initial play and diagnostics, and reference the save, the seed and the content version, so a fight can be replayed or inspected
  later.
- **Checkpoint** at safe points: room cleared, level ended, town entered, level up, and in a fight its start and every command
  (the fight's state, a pending reaction prompt included, is part of the checkpoint). A crash mid-fight resumes the fight where it was.
- **Save content:** choices (race, class, attributes, picks, runes, gear, stash), progress (level, rooms cleared, discovered map),
  resources (surges, loot, essence, wounds, HP), the mode, the world seed and RNG state, and the content version.
- **Save migrations:** a versioned hook for renamed ids and removed content. This matters while balance is still being tuned.

### 6.4 Auth

**Device token.** On first start the client asks the server to register and receives a random token, which it stores locally; the
token identifies the player and their world. No passwords or accounts for now. Browsers cannot set headers on a WebSocket, so the
socket authenticates with the token in the first message. A stronger scheme can replace this later without touching the rest of
the protocol, because the session actor only sees a player id.

## 7. Protocol

### 7.1 Channel

One WebSocket, JSON messages, `System.Text.Json` with source generation and a polymorphic `"type"` discriminator, which is trivial
to consume from JS. A binary format can be added later without changing the message model. Every message carries a sequence
number.

The C# types in `Protocol` are the source of truth. The build generates **JSON Schema and TypeScript types** from them, and CI fails
on drift, so the future JS client starts with a typed contract.

### 7.2 Message kinds

| Kind | Direction | Purpose |
|---|---|---|
| **Command** | client → server | An intent that changes state. |
| **Event** | server → client | An ordered fact, used for animation and the combat log. |
| **Query** | client → server | A read-only request, answered by a reply. |
| **Snapshot** | server → client | The full state for the current mode. Sent on connect, reconnect and mode change. |

Commands (indicative):

- World and dungeon: `EnterDungeon`, `VisitTown`, `MoveToRoom`, `SpendSurges`, `LeaveLevel`.
- Combat: `Move(path)`, `UsePower(id, target or origin)`, `EndTurn`.
- Town and heroes: `Recruit`, `CureWound`, `SocketRune`, `Equip`, `LevelUp(picks)`, `CreateHero(picks)`.

Queries (indicative):

- `PreviewMove`: reachable tiles with cost and predecessor, so the client can draw the path under the pointer.
- `PreviewPower(powerId)`: for each valid target or burst origin, the affected units, hit chance, damage range and a line-of-sight
  flag.
- `GetHeroSheet(heroId)`: the computed sheet with a breakdown (race, class, runes, attributes, gear).

Reconnect needs no event replay. The server sends a fresh snapshot, because states are small.

### 7.3 Previews

The combat grid shows movement range, path cost, line-of-sight failures, hit chances and aura overlays while the pointer moves.
The prototype computes all of that in the browser. The real client does not.

- `PreviewMove` is requested when a hero's turn starts or its movement changes. Its reply covers the whole room.
- `PreviewPower` is requested when a power is selected, not for every power at turn start. One reply covers the valid origins
  (at most 144 tiles in a 12 × 12 room). Hover over a tile is then a local lookup in that reply.
- Auras come in the snapshot as covered tile sets (or source plus radius plus the tiles blocked by line of sight). The client
  paints them and computes nothing.

A round trip per selection is acceptable: the game is turn-based and rooms are small.

### 7.4 Events and the combat log

The combat log is a **list of rows**, not text. Hover or click on a row shows the detail; hover also highlights the actor and target
on the grid.

- Events are **structured** and carry **explain data**: d20 roll, attack bonus, target defense, hit or miss, crit, damage by
  component, statuses applied or ended, and aura effects that contributed.
- The client builds the row label ("Isolde → Cinder Brute, hit, 9") from ids and numbers, using the catalog for names.
- **On screen** the log keeps the latest 20 to 25 rows. A full-fight view in a popup is wanted but postponed.
- **The whole log is stored** in the database after the battle (section 6.3).
- The engine must therefore record roll and modifier detail while it resolves an attack. It is cheap there and expensive to
  recover later (section 12).

Event kinds (indicative): unit moved, attack rolled, damage, heal, status applied or ended, aura changed, unit died, turn started,
combat ended, plus dungeon-level events (room entered, surge spent, loot gained).

### 7.5 What each screen receives

| Screen or component | Server data |
|---|---|
| Party rail (every screen) | HP, max HP, Wound pips, active hero; pushed after every change |
| Dungeon map | discovered rooms only, with type and cleared state |
| Surge pool, loot, essence, risk | counters, and the loot at stake if the level is left |
| Combat grid | tiles, doors, units with HP and statuses, aura coverage |
| Hero sheet, level up, new hero | computed sheet with breakdown; legal picks |
| Creature card | the displayed stats of that creature, nothing tracked per player |

Texts that appear on the design canvas for review only are not part of the protocol.

## 8. Client

### 8.1 Avalonia structure

```
Shell
 ├─ PartyRail                       persistent, bound to PartyState
 └─ ScreenHost                      switches on the server mode
     ├─ MainMenu
     ├─ WorldMap
     ├─ Town → PartyHall → NewHero · Temple · Forge · Stash
     ├─ DungeonScreen  → DungeonMap, SurgePool, RoomInfo, actions
     ├─ CombatScreen   → CombatGrid, CombatLog, PowerBar, CreatureCard
     ├─ LevelResult → LevelUp
     └─ HeroSheet                   overlay
Shared: CreatureCard, PowerCard, StatBlock, Token
```

- **ViewModels depend on `Client.Core`**, which owns the mirrored state and the event queue. They never touch the socket.
- **`CombatGrid`** is a custom-drawn control with a small interaction state machine:
  `Idle → Move → Target(power) → PlaceArea(power)`, plus an aura overlay toggle. Its input is a plain state object, which keeps the
  design portable to an HTML canvas.
- **Event player.** Events go into a queue and are animated one at a time, while the mirrored state advances in step. The UI never
  derives an outcome.
- **Images** are loaded from the asset cache by key (section 5).

### 8.2 Browser client (later)

Same protocol and same state model, written in TypeScript against the generated types, rendering with HTML or canvas. Because the
server computes previews, fog and sheets, it needs no rules logic. The catalog and asset manifest are the same files.

## 9. Deployment

- Single server process. Two processes side by side on different ports work, because worlds are per player and saves are the only
  shared resource (one file or database each, or a shared Postgres later).
- Docker image for the server; compose adds a volume for saves and, optionally, a static file server for assets.
- Health endpoint and structured logging from the start. There is no fog-reveal or other state-leaking debug feature in the
  protocol. If whole-world viewing is ever needed, it is a separate spectator client that connects to the server.

## 10. Testing

- **Rules** are tested through the same deterministic API the server uses: given a seed and commands, assert events.
- **Protocol** tests round-trip every message and check the generated schema against the committed one.
- **End-to-end** tests drive a real server with the headless client.
- **The simulator** keeps running on `Rules` directly, so balance work and the game cannot diverge.

## 11. Risks

| Risk | Mitigation |
|---|---|
| The engine is still changing under tuning | Extract `Rules` after the rule-engine work on the roadmap (section 12). |
| Explain data is hard to add after the fact | Define the event payloads first and make the engine record them from day one. |
| Hover latency on `PreviewPower` | One reply per selection covers all origins; measure before optimizing. |
| Saves break when balance changes | Store choices, derive stats, version the content, migrate ids. |
| Browser client diverges from Avalonia | One protocol, generated types, one catalog and one asset pack. |

## 12. Sequencing against the roadmap

The simulator is the seed of `Rules`, and [roadmap.md](roadmap.md) still changes it heavily: new level schedule (step 2), line of
sight, obstacles and positioning (step 3), then marks, shifts and reactions (step 5). Extracting the engine before those would mean
moving a target.

1. **Now:** this document, plus the protocol and event explain-data on paper. No code.
2. **After roadmap steps 2 and 3** (schedule, map with line of sight and positioning): extract `Rules` and `Content` from
   `BalanceRipper/Simulation` and `Model` (moved to `Ww.Blaze.Rules` and `Ww.Blaze.Content` in M2.1). The engine API is roughly `Create(seed, setup)`, `Apply(command) → events`,
   `LegalActions()`, `Preview…`. The simulator becomes a consumer, which also checks that the extraction broke nothing.
3. **Vertical slice:** login, start a room fight, move, attack, events, checkpoint, with a console client over the WebSocket.
4. **Avalonia:** combat first, then dungeon, then town and hero screens.
5. **Later:** catalog and schema generation for the JS client, then the JS client itself.

Line of sight and positioning (roadmap step 3) are shared work: the same map model serves the simulator, the server previews and the
precomputed line-of-sight data. Design it once, for both.

## 13. Open items

1. **Full combat log popup** on the client (the stored log already exists; only the view is postponed).
2. **Token recovery:** what happens if a player loses the device token (a lost token means a lost world, for now).
3. **Spectator client:** a separate client for viewing a world, only if the need appears.
4. **Postgres:** only if SQLite becomes a limit.

## 14. Settled

| Topic | Decision |
|---|---|
| Auth | Device token, no accounts. |
| Second login | Takeover: the old session is closed. |
| Storage | SQLite, behind `ISaveStore`. |
| Combat log | Stored in the database after each battle; 20 to 25 rows on screen, full view later. |
| Fog reveal | Removed. A spectator client could do it later. |
| Encoding | JSON. Discuss a binary format only if messages prove too large. |
| Atlases | Not a concern for now. |
