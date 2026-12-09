# Blaze: implementation plan for the Illuminated UI

Status: **draft**, written 2026-11-20. Runs over many sessions. Companions in this folder:

| File | What it holds |
|---|---|
| [decisions.md](decisions.md) | Open questions and answers. An answered decision is integrated here and marked as integrated there. |
| [problems.md](problems.md) | Problems and risks found while planning or during a step. |
| [assets.md](assets.md) | Every graphic, icon, font and art asset the screens need, with its state. |

Sources:

- **Design:** the claude.ai Design canvas "Blaze UI" (https://claude.ai/artifact/NUWvtUb2bNXKqojT2XfqTe), page **Illuminated
  screens** (16 screens, 1600 × 900) and page **Illuminated look** (design system: `DSFrames`, `DSKit`, `DSUsage`, `StatusIcons`,
  look studies). Shared components that are not converted yet sit on page **Screens** (`CombatGrid`, `TurnBar`, `DungeonMap`,
  `CreatureCard`, `PowerCard`, `PartyRail`, `ReactionPrompt`, `HoverPattern`, `Statuses`).
- **Rules:** `docs/blaze/*.md` and the simulator `src/Ww.Blaze.Tools.BalanceRipper`.
- **Architecture:** [../architecture.md](../architecture.md) (server-authoritative, Avalonia first, one WebSocket, C# content).

**Text, names and numbers on the design are made up** (screen layout only). Rules, counts, prices, party size and pacing come from
the rules docs and the simulator. The M1 mock view models may show the canvas's sample text so the screens can be compared side by
side, but that text never moves into `Content`, rules, tests or the string table.

**The design is read from the canvas in each session** (decision D10); it is not copied into the repo. Each step records the canvas
version it was built against (the version id the Artifact read returns) in its status cell, so a later canvas change can be found.

## 0. How to work through this plan

- One **step** (for example `M1.4`) is sized for one session. A step may be split if it grows; record the split here.
- At the **start** of a step: read this plan, open decisions that block the step, the design boards the step names, and the
  rules sections it names.
- At the **end** of a step:
  1. Set the step status in the table of its milestone (`todo` → `done`, with the date).
  2. Add every problem found to [problems.md](problems.md), every new question to [decisions.md](decisions.md), every graphic or
     font used or still missing to [assets.md](assets.md).
  3. Commit (only when the user asks), with the step id in the message.
- When a decision is answered: write the answer in decisions.md, change the affected steps here, and mark the decision
  `integrated` with the step ids it changed.
- A step is not done until its **Done when** line is checked in the running app (or by a test, where the line says so).

Step ids are stable. New steps get the next free number in their milestone; removed steps stay with status `dropped`.

## 1. Milestones

| Id | Milestone | Result the user can see |
|---|---|---|
| **M1** | Looks like the design | The Avalonia app shows the Illuminated **Combat** and **Dungeon** screens, the party rail and the design-system gallery from hard-coded mock view models, matching the canvas side by side. |
| **M2** | Play an encounter | A preset party fights one room against monsters, on a real server over the WebSocket: move, powers, surge, reactions, monster turns, log, win or lose. |
| **M3** | Dungeon level | A whole level: map with fog, rooms, fights, surges between fights, boss door, final or level boss, result (cleared or failed), checkpoint and resume. |
| **M4** | Town | The world map, the town (temple, party hall with respec, forge and stash), the hero sheet, travelling between town and dungeons. The full loop World → Dungeon → Result → Town. |
| **M5** | The rest | Main menu and takeover, new hero, prologue (levels 1–5, a hero joins), level up, epilogue placeholder, options, polish, conversion of the remaining components to Illuminated, real art. |
| **M6** | XP and hero levels | Heroes earn XP in combat and level one by one; recruits join at a chapter milestone level; the player sees progress, XP penalties and what a level paid. |
| **M7** | UI review fixes | One shell, one hero identity, one set of kit states and words across all screens, rule text in tips; matches the "Blaze - Iso Parchment" canvas (https://claude.ai/artifact/L9AYQ8mKehHytw3oZSKR4v#page-d2985ff9c88f). Steps in [ui-review-fix-plan.md](ui-review-fix-plan.md). |

Order of work inside each milestone is the step order. Steps marked *(parallel)* do not depend on the step before them.

## 2. Target structure (from architecture.md 3, built up over the milestones)

```
src/
  Ww.Blaze.Rules                M2  deterministic engine (extracted from the simulator)
  Ww.Blaze.Content              M2  classes, races, creatures, powers, maps (C#)
  Ww.Blaze.Protocol             M2  snapshots, commands, events, queries
  Ww.Blaze.Server               M2  ASP.NET Core, WebSocket, session actor, save store
  Ww.Blaze.Client.Core          M2  mirrored state, WebSocket source
  Ww.Blaze.Client.Avalonia      M1  shell, screens, controls, theme
  Ww.Blaze.Tools.BalanceRipper      stays; consumes Rules and Content after M2.1
tests/
  Ww.Blaze.Client.Avalonia.Tests    M1  headless render tests (screenshots)
  Ww.Blaze.Rules.Tests              M2
  Ww.Blaze.Protocol.Tests           M2
  Ww.Blaze.EndToEnd.Tests           M2  headless client against the real server
assets/                             M1  fonts; later art and the manifest
docs/design/tokens.md               M1  colours, type, frame measures taken from the canvas (no copies of boards: D10)
```

## 3. M1: looks like the design

Goal: the Illuminated Combat and Dungeon screens, built from reusable controls, fed by **hard-coded mock view models** (decision
**D1**). No server, no rules, no protocol yet. The controls take plain state objects, so in M2 the mock view models are replaced
by live ones and the controls stay. Scope (decision **D2**, answered): design system, shell, party rail, Combat and Dungeon screens;
every other screen is built in the milestone that makes it playable.

| Step | Title | Status |
|---|---|---|
| M1.1 | Solution skeleton | done 2026-11-20 |
| M1.2 | Design tokens | done 2026-11-20 (canvas 1795201558-2a89) |
| M1.3 | Fonts and theme | done 2026-11-20 (canvas 1795201558-2a89) |
| M1.4 | Frame control | done 2026-11-20 (canvas 1795201558-2a89); side-by-side with the board pending, see P3 |
| M1.5 | Kit: buttons, chips, bars, medallion, portrait | done 2026-11-20 (canvas 1795201558-2a89); side-by-side with the board pending, see P3 |
| M1.6 | Hover and long hover, status icons | done 2026-11-20 (canvas 1795201558-2a89); side-by-side with the board pending, see P3 |
| M1.7 | Shell, top bar, party rail | done 2026-11-20 (canvas 1795201558-2a89); side-by-side with the board pending, see P3 |
| M1.8 | Combat grid control (static) | done 2026-11-20 (canvas 1795201558-2a89); compared by look with the boards only, see P3 and P6 |
| M1.9 | Combat screen | done 2026-11-20 (canvas 1795201558-2a89); compared by look only, see P3 |
| M1.10 | Creature card and power card | done 2026-11-20 (canvas 1795201558-2a89); compared by look only, see P3 |
| M1.11 | Dungeon map control and Dungeon screen | done 2026-11-20 (canvas 1795201558-2a89); compared by look only, see P3 |
| M1.12 | Visual check and milestone review | done 2026-11-20 (user accepted M1; differences in P20) |

**M1.1 Solution skeleton.** Add a solution file with `Client.Avalonia` and its headless test project (`Protocol` and
`Client.Core` come in M2).
Pick the Avalonia version that runs on .NET 11 (problem P1). Window opens with an empty screen host. `BalanceRipper` keeps
building. *Done when:* `dotnet build` and `dotnet test` pass and the app opens a window.

**M1.2 Design tokens.** The boards stay on the canvas (**D10**: read them each session with the Artifact read action; nothing
is copied into the repo). Extract the tokens from `DSUsage` and `DSFrames` into a table in `docs/design/tokens.md`: 13 colours,
type scale (Alegreya SC titles, Alegreya Sans body, sizes 12–24 px), frame radii, insets, paddings, state colours, with the canvas
version they were read from. Settle how boards are viewed for side-by-side checks (problem P3). *Done when:* tokens.md exists and
the way to view a board next to the app is written in problems.md P3.

**M1.3 Fonts and theme.** Embed Alegreya SC (500, 700) and Alegreya Sans (400, 500, 700) (assets.md A-F*). A resource
dictionary with the tokens as named brushes, font families and text styles (title, body, caption, small caps label).
*Done when:* a test page shows every text style and colour swatch like `DSUsage`.

**M1.4 Frame control.** One `Frame` control with `Level` (1, 2, 3) and `State` (Normal, Current, Locked, Danger), per the
DSFrames builder note: nested shapes with scooped corners (L1 one line, r 9; L2 gold line, 3 px gap, inner line, r 14, 7 px corner
diamonds; L3 three lines, r 22, 10 px diamonds and a top ornament). States change only line colours; Locked drops the fill
gradient. Padding belongs to the content. Pure geometry, no bitmaps. *Done when:* a gallery page matches `DSFrames` (12 cells)
side by side.

**M1.5 Kit.** From `DSKit` and `LookWorldTown`: cut-corner button (primary filled, secondary, ghost, disabled; small caps text;
one primary per screen), chips, bars (1 px gold box with 25 % ticks; HP colours by fraction), steppers, small-caps table headers,
medallion (circle, dashed ring, 26 px icon), cut-corner portrait (58 px, two-line edge, placeholder bust on class colour), Wound
pips, rune diamonds (filled = socketed, empty = free, colour per category). *Done when:* a gallery page matches `DSKit`.

**M1.6 Hover and long hover, status icons.** One attached behaviour for every hoverable thing (`HoverPattern`, `StatusIcons`):
tip after 0.15 s, the same box grows with details after 2.5 s, a 2 px line fills while waiting, pointer leave cancels, keyboard
focus shows the tip, Shift opens details at once. Tip text comes from a client string table keyed by id, English only
(decision **D16**); the mock view models fill it with the canvas text for now. The 8 status icons (one-stroke paths on a 24 px grid, colour per status) and
the overflow rule (icon + name while it fits; otherwise all icons; more than 6 → first 5 and `+N`). *Done when:* the `StatusIcons`
board's three cases render the same, and timings are covered by a unit test of the behaviour's state machine.

**M1.7 Shell, top bar, party rail.** A fixed 1600 × 900 logical layout, scaled uniformly to the window and letterboxed
(decision **D3**); a minimum window size is set where text stays readable. Top bar: game mark, breadcrumb, loot and essence
counters, Menu button; the **Journal button is left out** until it is defined (decision **D15**, M5.8). Party rail (`PartyRail`,
`DungeonIlluminated`): a Level 2 tile per hero (portrait, name, class and level, HP bar, Wound pips, status row), the Current
frame for the active hero, and a footer row that changes with the mode (surge pool here). Data comes from a hard-coded mock view
model per screen (**D1**). *Done when:* the rail renders four mock heroes with statuses and Wounds like the canvas, and the window
scales from 1280 × 720 to 2560 × 1440 without layout change.

**M1.8 Combat grid control (static).** Custom-drawn control (`CombatGrid`, `CombatGridMove`, `CombatGridAura`): **16 × 16
playable tiles** (decision **D6**: the simulator's calibrated size, not the design's 12 × 12) inside a drawn **wall ring with
doors** (decision **D17**), so 18 × 18 tiles are drawn. At 32 px a tile that is 576 px, the area the design gives its 12 × 48 px
grid, so the screen layout holds; tokens, HP bars, step numbers and chips scale down with the tile (problem P6). Tile size is a
property, not a constant. Doors sit in the ring only, as entry points; nobody stands or fights in them. Walls, pillars, rubble,
the entry door marked, unit tokens with HP bars and active ring, overlays:
reach (blue), path with step numbers and cost chip, area (ember) with hatched no-LOS tiles, LOS line, hit-chance chips, ally aura
(green solid) and enemy aura (red hatched). Input is a plain state object (architecture 8.1). The look is the one the
Illuminated Combat screen shows today, the earlier component inside a Level 2 frame (decision **D4**); its own conversion is
M5.6. *Done when:* the three modes (attack, move, aura) match their boards.

**M1.9 Combat screen.** `CombatIlluminated`: grid in a Level 2 frame, round counter, map key as small tips, turn bar
(`TurnBar`, `TurnBarStates`: move, standard, minor, reaction chips, power slots 1–4, surge, end turn; used actions struck out,
stunned or down dims the bar), targeting panel (Current Level 2 frame: targets, hit chance or "no line of sight", Cancel, Confirm
as the one primary), combat log (Level 1 rows, dice in the tip, consequence in the long hover, latest 20–25 rows), reaction prompt
(`ReactionPrompt`). *Done when:* the screen matches `CombatIlluminated`; turn-bar states match `TurnBarStates`.

**M1.10 Creature card and power card** *(parallel after M1.6)*. `CreatureCard` (compact on hover, expanded after 2.5 s, pinned;
pinned cards dock beside the grid and older pins fold to strips), four tiers (regular, elite, level boss, final boss: frame,
header tint, token size, pips), `PowerCard` (archetype tint on the top edge, green or red for race auras). Built as the canvas
shows them today (Clean; decision **D4**), converted in M5.6. *Done when:* `CreatureCardStates`, `CreatureCardTiers`, `CreatureCardContext`
and `PowerCards` are reproduced.

**M1.11 Dungeon map control and Dungeon screen.** `DungeonMap` (rooms, corridors, fog on and off, room-type icons, current room,
"?" for unseen) and `DungeonIlluminated`: map in a Level 2 frame, surge pool panel (ticks at quarters), boss door progress
("n of 6 rooms cleared"), "you are here" panel (Current), room-type legend (Level 1) with **only the rules-backed types**: start
(stairs up), easy, normal and hard fight, boss (decision **D8**; fountain, chest, shrine, trap hall and stairs down are left out),
Spend surges and Leave level buttons with tips. *Done when:* the screen matches `DungeonIlluminated` with fog on and the map matches `DungeonMapFull` with
fog off.

**M1.12 Visual check and review.** Headless render of each M1 screen to PNG (test output, not committed), compared with the
board on the canvas the way P3 settles; the grid is compared by look, not tile for tile (16 × 16 against the board's 12 × 12). A
short list of differences that remain, each either fixed or recorded in problems.md. The user reviews the app. *Done when:* the
user accepts M1.

## 4. M2: play an encounter

Goal: one fight, played by the player, decided by the server. Party and room come from a **sandbox encounter** command that
exists only when the server runs in development (decision **D12**), not from a dungeon. Transport (decision **D5**, answered): the real ASP.NET Core server and WebSocket from the start; there is no
in-process mode.

| Step | Title | Status |
|---|---|---|
| M2.0 | Naming pass | done 2026-11-20 (user approved names.md) |
| M2.1 | Extract Rules and Content from the simulator | done 2026-11-20 |
| M2.2 | Deterministic, serializable RNG and configuration | done 2026-11-20 |
| M2.3 | Step engine: commands in, events out | done 2026-11-20 |
| M2.4 | Previews and legal actions | done 2026-11-21 |
| M2.5 | Reactions as interrupts | done 2026-11-21 |
| M2.6 | Combat maps for play | done 2026-11-21 |
| M2.7 | Protocol for combat | done 2026-11-21 |
| M2.8 | Server: socket, token, session actor | done 2026-11-21 |
| M2.9 | Client.Core over the socket, event player | done 2026-11-21 |
| M2.10 | Combat screen live | done 2026-11-21 (accepted by the user) |
| M2.11 | End-to-end test and milestone review | done 2026-11-21 (M2 accepted by the user) |

**M2.0 Naming pass** (decision **D13**: before M2). Names for what M2 to M4 show: the creature templates of each level band, level
bosses and the five final bosses, the five dungeons, a pool of hero names. Claude proposes a list in `docs/blaze/names.md` (id,
display name, a line of flavour); the user approves or edits it. Names only, no rules. Canvas names are not reused unless the user
picks them. *Done when:* the user approves names.md; M2.1 uses its ids as the stable content ids.

**M2.1 Extract.** Move `Simulation` and `Model` into `Ww.Blaze.Rules` and `Ww.Blaze.Content` (architecture 12 step 2; roadmap
steps 2 and 3 are done). The simulator references them and keeps all its reports. Ids: every class, race, power, creature
template gets a stable string id. *Done when:* the simulator builds, and a fixed set of reports (classes, dungeon, prologue at
levels 5, 10, 20) gives the same numbers as before the move (pure move, no behaviour change).

**M2.2 RNG and configuration.** Replace `System.Random` with a small seeded PRNG whose state can be saved (problem P5). Replace
the ~49 static tool switches (`Encounter.WindMode`, `BattleMap.DefaultSize`, …) with a `RulesConfig` object passed in; the
simulator builds it from its command line. The simulator uses the new PRNG too (decision **D11**): reports are compared
statistically (completion rates within about 1 point at 3000 runs) and the docs' tables are re-baselined where they move. *Done
when:* the reports agree with the M2.1 numbers within that noise, and two runs with one seed give identical events.

**M2.3 Step engine.** Today `Encounter.Run()` plays a whole fight in one loop with the bot deciding every turn (problem P4).
Split it into `Create(seed, setup)`, `Apply(command) → events`, `CurrentActor`, `IsOver`. Commands: `Move(path)`,
`UsePower(id, target or origin)`, `UseSurge`, `EndTurn`. Heroes wait for commands; monsters (and bosses with two actions) are
played by the existing bot inside `Apply`. Events carry explain data (architecture 7.4): d20, bonus, defence, hit or miss,
damage parts, statuses, aura contributions. The simulator drives heroes through the same API with the bot. *Done when:* a fight
played through commands by the bot gives the same events as the old loop for the same seed, and rules tests cover move, attack,
surge, statuses and end of fight.

**M2.4 Previews and legal actions.** `PreviewMove` (reachable tiles, cost, predecessor), `PreviewPower(id)` (valid targets or
origins, affected units, hit chance, damage range, LOS flag), aura coverage per unit. *Done when:* tests check them on a fixed
map against hand-computed cases from the `CombatGrid` board.

**M2.5 Reactions.** The player is asked each time a reaction can happen (decision **D7**, answered; the `ReactionPrompt`
board). The engine stops in the middle of a monster's action with a pending reaction (which hero, which reaction, the triggering
attack), waits for `React(heroId, reactionId)` or `Decline`, then continues. Asked only when a reaction is legal; one reaction
per creature per round (rules.md 2.0); a reconnect shows the pending prompt again from the snapshot (problem P15). The bot answers
for heroes in the simulator. *Done when:* a test covers a hero reaction during a monster turn, two heroes able to react to one
attack, and a boss's two actions.

**M2.6 Combat maps for play.** The simulator's 16 × 16 room layouts (decision **D6**), so the calibration stays valid. A wall
ring with 4-wide doors around the field (decision **D17**): doors are entry points only and change neither the playable squares
nor line of sight inside, so no re-measure is needed. The party enters through the door it came in by; hero spawns are the field
squares next to that door, monsters inside (adapt `HeroSpawns`; if spawn distance changes, re-run the class and dungeon reports
and record the effect in class-balance-review.md). *Done when:* the game uses the same layout pool as the simulator, doors are
placed, and the LOS table is precomputed per layout.

**M2.7 Protocol.** Snapshot (combat mode), commands, queries, events as C# records with a `type` discriminator,
`System.Text.Json` source generation, a sequence number on each message. Round-trip tests. A minimal catalog (ids, names from
names.md, descriptions) for what M2 shows (problem P13). *Done when:* every message round-trips and the catalog is generated
from `Content`.

**M2.8 Server.** ASP.NET Core, health endpoint, `POST /register` gives a device token, `/ws` socket authenticates with the first
message, one session actor per player (a `Channel<Command>` loop), takeover closes the old socket, in-memory save store (SQLite
comes in M3). A sandbox command `StartSandboxEncounter(level, party preset, room seed)` exists only when the server runs in
development (D12). *Done when:* an integration test registers, connects, starts a sandbox fight and gets a snapshot. Pending reaction prompts time out to Decline (decided 2026-11-21, P15).

**M2.9 Client.Core over the socket.** New project: a socket source, mirrored state, event queue, an event player that
advances the state one event at a time (animation hooks). Token stored locally. Reconnect asks for a fresh snapshot. *Done when:*
a headless client plays a fight to the end with random legal commands.

**M2.10 Combat screen live.** Replace the M1 mock view models of the combat screen and rail with live ones over `Client.Core`
(the controls stay). Grid interaction state machine `Idle → Move → Target(power) →
PlaceArea(power)` plus the aura toggle; previews from the server, hover is a local lookup; turn bar from legal actions; log rows
from events; creature cards from the snapshot; reaction prompt from the pending reaction; a simple fight result overlay (won or
lost) until M3 brings the real result screens. *Done when:* the user plays a sandbox fight to a win and to a loss.

**M2.11 End-to-end and review.** Headless client against the real server in a test; the user plays several fights; problems and
balance surprises are recorded. *Done when:* the user accepts M2.
*Decided and built 2026-11-21 (yes, see rules.md 2.0 "Dash"):* the standard action is usable as a second move. Original note: the standard action should be usable as a second move (the hero gives up the attack and walks again). The engine has no such command today (a move spends only speed, and the legal actions and turn bar know one Move chip). Decide it here, before M3 builds on the combat rules: it changes `rules.md`, the engine and legal actions, the Move/Standard chips, and the balance numbers (the simulator's bots never trade an attack for walking, so run the balance check again). See problems.md P29.

## 5. M3: dungeon level

| Step | Title | Status |
|---|---|---|
| M3.1 | Level generator | done 2026-11-21 |
| M3.2 | Dungeon state machine in Rules | done 2026-11-21 |
| M3.3 | Persistence: SQLite, checkpoints, stored combat logs | done 2026-11-21 |
| M3.4 | Protocol and server modes for the dungeon | done 2026-11-21 |
| M3.5 | Dungeon screen live | done 2026-11-21 (accepted with M3 on 2026-11-24, see P36) |
| M3.6 | Gate boss warning | done 2026-11-21 (canvas 1795285128-4b94); compared by look with the board, see P37 |
| M3.7 | Level result: cleared and failed | done 2026-11-21 (canvas 1795285128-4b94); compared by look with the boards, see P38 |
| M3.8 | End-to-end and milestone review | done 2026-11-24 (M3 accepted by the user, see P39) |

**M3.1 Level generator.** A room graph of 8–12 rooms laid out for the map (problem P7: the simulator level is a list of rooms
with no layout), the start stairs, the boss room behind a door that opens after 6 cleared rooms, at least 6 fights on every path
to it (dungeon-runs.md 2), room mix easy : normal : hard = 3 : 2 : 1. Room types: start, easy, normal and hard fight, boss only
(decision **D8**). Doors on the dungeon map match the doors in the combat room's wall ring (D17). *Done when:* tests check the path rule over many seeds and the map renders in the M1.11 control.

**M3.2 Dungeon state machine.** From `DungeonRun`: enter room → fight (M2 engine) → free surge after the fight → spend pool
surges (lowest HP first unless the player picks, 25 % of max HP, revives a downed hero) → next room; boss door; level boss or final
boss (dungeon-runs.md 2 and 11.2); Wounds (one per fight when a hero drops, cap 3, −10 % base HP each); loot and essence; leave
level keeps half (dungeon-runs.md 11.3); a party with nobody standing fails. *Done when:* the bot plays levels through this API
and the completion rate matches the dungeon report for the same settings.

**M3.3 Persistence.** `ISaveStore` on SQLite (one file on a volume), save = choices, progress, resources, mode, seed and RNG state,
content version (architecture 6.3). Checkpoints: room cleared, level ended. Combat logs stored after each fight. A crash mid-fight
resumes from the last checkpoint. Save migration hook (versioned, empty for now). *Done when:* killing the server mid-level and
reconnecting resumes at the last checkpoint.

**M3.4 Protocol and server modes.** Dungeon snapshot (discovered rooms only, cleared state, current room, surge pool, loot,
essence, loot at stake), commands `MoveToRoom`, `SpendSurges`, `LeaveLevel`, `EnterBoss`; mode machine Dungeon ⇄ Combat →
LevelResult. A sandbox `StartSandboxLevel` replaces the sandbox encounter for testing. Fog by omission. *Done when:* protocol
tests pass and a test checks that undiscovered rooms are never sent.
*Carried over from M2.10:* the turn order bar must show a boss twice (it acts twice, `Def.Actions`). Today the combat snapshot lists each creature once and has no boss flag, and sandbox fights have no bosses. When boss fights first appear here, add the action count to the unit data (and the bar draws that many tokens); see problems.md P29.

**M3.5 Dungeon screen live.** Replace the M1.11 mock view model with a live one: move between rooms, enter fights, spend surges (choice of hero), leave level with the
loot at stake, boss door progress, rail footer with the surge pool. *Done when:* the user walks a level and fights its rooms.

**M3.6 Gate boss warning.** `GateBossIlluminated`: Level 3 frame in Danger over the dimmed dungeon screen, three facts as
Level 1 frames with tips (party HP with Wounds taken off, reward, surges), "Enter the boss room" as the one primary. Shown
before a final boss only (levels 10, 14, 19, 24, 30). *Done when:* it matches the board and appears before a final boss.

**M3.7 Level result.** `LevelResultIlluminated` and `LevelFailedIlluminated`: rewards, Wounds gained (gold rows), cure
estimate (Wounds × cure price + visit fee), next-step bar. Next step until M4 and M5 exist: "next level" or "back to the
sandbox"; level up is M5 (problem P11). *Done when:* both match their boards with live data.

**M3.8 End-to-end and review.** A headless bot clears a level against the server. The user plays a level. *Done when:* the user
accepts M3.

## 6. M4: town

| Step | Title | Status |
|---|---|---|
| M4.1 | Campaign state: world, dungeons, levels, money | built 2026-11-24 in Rules (server and protocol wiring come with M4.2 and M4.3, see P40) |
| M4.2 | World map | built 2026-11-24 (compared by look with the kit mock; user play pending, see P41) |
| M4.3 | Town and temple | built 2026-11-24 (compared by look with the kit mock; user play pending, see P42) |
| M4.4 | Equipment and runes in Rules | built 2026-11-24 (Rules only; see P43 and D20) |
| M4.5 | Hero sheet overlay | built 2026-11-24 (compared by look with the kit mock; user play pending, see P44) |
| M4.6 | Party hall and respec | built 2026-11-25 (compared by look with the kit mock; user play pending, see P45 and D21) |
| M4.7 | Forge and stash | built 2026-11-25 (compared by look with the kit mock; user play pending, see P46; essence income still missing) |
| M4.8 | Full loop and milestone review | done 2026-11-27 (user accepted M4) |

**M4.1 Campaign state.** Five dungeons after the prologue (levels 6–10, 11–14, 15–19, 20–24, 25–30), a dungeon opens when the
final boss before it falls, current level, loot and essence totals, the party's Wounds. Server modes World ⇄ Town, Town ⇄
PartyHall, etc. (architecture 6.2). Checkpoint on entering town. *Done when:* the mode machine has tests for every legal and
illegal transition.

**M4.2 World map.** `WorldIlluminated` (and `LookWorldTown`): medallions for town and dungeons (Current, Normal, Locked), bright
and faint trails, detail panel (progress, rooms, boss door, surge pool on entry, loot at stake), Wounds warning (Level 1 Danger),
"Enter level n" as the one primary. *Done when:* it matches the board and enters a level.

**M4.3 Town and temple.** Town tiles (Temple, Forge, Party hall, Stash, Leave town), the visit fee paid on arrival (1.5 × the
creature cost; boss-and-town.md 5), `TempleIlluminated`: per-hero rows, cure price 0.5 × creature cost per Wound, Cure all as the
primary, Cure disabled with the reason when the party cannot pay. *Done when:* it matches the board and curing changes max HP.

**M4.4 Equipment and runes in Rules.** Armor in three pieces with a defence-rune socket each, weapon types and their socket
(rules.md 5.4, powers-and-runes.md 2), power sockets and shape runes with categories and the one-per-category rule, tiers and
essence prices (powers-and-runes.md 3–5), the gear gate (attributes). Much of this is design only in the simulator (problem P9).
*Done when:* rules tests cover socketing, the category rule, the gear gate and the computed sheet.

**M4.5 Hero sheet overlay.** `HeroIlluminated`: three columns (who, what she wears, what she can do), computed numbers with a
breakdown from `GetHeroSheet`, sockets as diamonds, dim rows with a reason for runes that cannot go in, Move, Break, Socket as
secondary and ghost buttons. Available in every mode as an overlay. *Done when:* it matches the board for a mock hero and
shows live data.

**M4.6 Party hall and respec.** `PartyHallIlluminated`: hero tabs, attribute rows with steppers, after-the-change panel (green
better, red worse), gear warning template filled from the server's list of failing items, undo note in three states, respec price
1.5 × creature cost per hero (rules.md 5.2). *Done when:* it matches the board and a respec that drops gear moves it to the stash.

**M4.7 Forge and stash.** `ForgeIlluminated`: stash (Level 2 with Level 1 rows), forge list by category with coloured diamonds,
detail panel with the one primary (Forge), price = weight × essence of a fair fight (tier I × 4, II × 12, III × 41), break returns
50 %, move is free; disabled with the missing amount in the tip. *Done when:* it matches the board and forging spends essence.

**M4.8 Full loop and review.** World → Dungeon → Result → Town → World on a saved campaign, from a sandbox party at level 6.
*Done when:* the user plays two levels and a town visit and accepts M4.

## 7. M5: the rest

| Step | Title | Status |
|---|---|---|
| M5.1 | Main menu, new game, continue, takeover | built 2026-11-27 (canvas 1795781729-923f; accepted by the user 2026-12-09, see P50) |
| M5.2 | New hero | built 2026-11-27 (canvas 1795781729-923f; accepted by the user 2026-12-09, see P51) |
| M5.3 | Level up | built 2026-11-27 (canvas 1795781729-923f; accepted by the user 2026-12-09, see P52) |
| M5.4 | Prologue and a hero joins | built 2026-11-27 (canvas 1795781729-923f; accepted by the user 2026-12-09, see P53 and D18) |
| M5.5 | Epilogue (placeholder) | built 2026-11-27 (canvas 1795781729-923f; accepted by the user 2026-12-09, see P54 and D14) |
| M5.6 | Convert grid, turn bar, map, cards to Illuminated | first pass 2026-11-27 from the Parchment kit canvas (see P55); user play pending |
| M5.7 | Content pass: names and art | names done 2026-11-28 (P57); art, tokens and the asset manifest (R3 to R9) still todo, no art exists yet |
| M5.8 | Options, journal, full log view | todo |
| M5.9 | Packaging and deployment | todo |

**M5.1 Main menu.** `MainMenuIlluminated`: Continue (the one primary; hidden with no world, then New game is primary), New
game with confirm (replaces the world), Options, Quit, world card (Level 3), connection row (Level 1). Takeover message when
another device had the world. Removes the sandbox entry points from normal play.

**M5.2 New hero.** `CreateHeroIlluminated`: four Level 2 steps (race and aura, class, attributes, name), picked option is the
Current Level 1 frame, live starting numbers, Recruit disabled until every step is done. Pool of 9 points at level 1, floor 2
(rules.md 5.2). `CreateHero(picks)` on the server.

**M5.3 Level up.** `LevelUpIlluminated`: class path of medallions, upgrade pick at levels 8, 12, 18, 23 (one socket on a power, up
to 6), attribute steppers, what changes (green), Confirm and Decide later; free re-move of points until the next room
(level-progression.md). Plugs into the result flow (result → level up → town or next level).

**M5.4 Prologue.** Authored levels 1–5 (dungeon-runs.md 10): 1, 2, 3, 4, 4 heroes, minion rooms, no Wounds, free retry, HP
restored between levels, town reached after the level 5 boss. `PrologueIlluminated` and `HeroJoinsIlluminated`. Heroes join
in a **fixed order** (decision **D9**), the player does not choose; the "Undecided" note on the HeroJoins board is dropped. Which
class each joiner has, given the player's own first hero, is decision D18.

**M5.5 Epilogue.** `EpilogueIlluminated` as a placeholder with journey numbers from the save; content per **D14**.

**M5.6 Convert the remaining components.** Combat grid, turn bar, dungeon map, creature and power cards move to the Illuminated
look once the canvas has their conversion (DSUsage rollout order; **D4**).

**M5.7 Content pass.** Names for content added after M2.0 (names.md); real portraits, tokens, room and power art through the asset
manifest with the placeholder fallback (architecture 5; assets.md).

**M5.8 Options, journal, full log.** Options screen (not designed yet), Journal (hidden until now, decision **D15**: define what
it is, then design and build it, or drop it), full combat-log popup (architecture 13.1).

**M5.9 Packaging.** Docker image and compose for the server, published Avalonia client, asset pack build.

## 8. M6: XP and hero levels

Replaces "a completed level levels the party" (M5.3). Rules: decision **D22**. Design: the XP boards
(https://claude.ai/artifact/Db9R9q2AVLeKJhm5o4fp2y, `project/Xp*.dc.html`), brief [design-brief-xp.md](design-brief-xp.md).
Dungeon difficulty stays tied to the dungeon level.

| Step | Title | Status |
|---|---|---|
| M6.1 | Progression rules: expected level, XP curve, gap modifier, kill XP, clear bonus, recruit table | done 2026-12-07 (`Rules.Progression`, tables are placeholders) |
| M6.2 | Hero level and XP in the campaign and the dungeon; old saves migrated | done 2026-12-07 |
| M6.3 | Level-up flow: several levels at once, unspent points | done 2026-12-07 (user play pending) |
| M6.4 | Recruits and prologue joiners at the milestone level | done 2026-12-07 (user play pending) |
| M6.5 | Replay of cleared levels | done 2026-12-07 (user play pending) |
| M6.6 | Protocol, XP kit controls (bar, rate chip, tooltip), hero sheet | done 2026-12-07 (user play pending) |
| M6.7 | Penalty warning on entry, rate icon in level and combat, XP in the combat log | done 2026-12-07 (check in the running app pending) |
| M6.8 | Result, level-up and hero-joins screens | done 2026-12-07 (check in the running app pending) |
| M6.9 | Balance: rebaseline for hero level 25 at dungeon level 30, tune the XP numbers | todo |

**M6.1 Progression rules.** Pure functions in Rules. `ExpectedLevel(dungeonLevel)` is interpolated from an anchor table (a
function, so an endless mode can extend it), 25 at dungeon level 30. `XpToNext(level)`. `GapModifier(heroLevel -
ExpectedLevel(dungeonLevel))`: full inside about +-1, falling off on both sides to a floor of about 10 %. Kill XP is split
evenly among the heroes alive at the kill, then each share takes that hero's modifier. Clear bonus, smaller on a repeat.
Recruit level from a chapter milestone table, 1 before the first milestone. The tables are placeholders until M6.9.
**Done when:** tests cover the band edges, the floor, a monotonic curve, an on-schedule run ending near the expected level,
replays decaying, and the recruit table.

**M6.2 State.** Level and XP per hero in the campaign; the dungeon collects XP per hero. XP shows live during
a level, levels (and the modifier that depends on them) change only on Continue. A hero who drops or flees keeps the XP, also
when the level fails. A save without hero levels gets `ExpectedLevel(HighestCleared + 1)`, the part of a level as XP. A hero at the top level
earns nothing and shows no penalty. **Done when:** tests, including a restart mid-level that keeps the collected XP.

**M6.3 Level-up flow.** Heroes are built at their own level (until now at the dungeon level, so the stored level has no effect in
fights yet). `LevelUp` is entered only when a hero crossed a threshold. 3 points per level gained, upgrade picks and
powers for every level crossed. Unspent points are stored on the hero, may be spent later from the hero sheet, and do not
block entering a level. Free undo as today (D21). **Done when:** tests for one level, several levels, and "later".

**M6.4 Recruits.** A joiner arrives at the milestone level with all points unspent and the powers of those levels. Same rule
for the prologue joiners; rerun the prologue balance. **Done when:** tests, and a join in the running app.

**M6.5 Replay.** Cleared levels of an open dungeon can be entered again (answers D19, option B). The XP modifier and the smaller
clear bonus are the farming guard for XP; loot and essence on a repeat pay a quarter (D23). The world map choice of a level has no
board yet. **Done when:** a replay pays reduced XP in an end-to-end test.

**M6.6 Protocol and XP kit.** Per hero: level, XP, XP to next, unspent points, rate state. `XpKit` controls (bar in three sizes:
normal, ready, max, empty, gain segment, several levels; chip and icon-only form the XP coin with an arrow badge, up = hero above the level, down = below; tooltip) and the
`XpHeroSheet` block with a spend button. No XP on tokens, combat tiles or the party rail. **Done when:** gallery and render
tests match the boards.

**M6.7 Penalty and log.** `XpWorld` entry row and node icon (never blocks entering), `XpRoom` header icon and log rows (share
under the kill, one "Fight won" row). The tooltip quotes the expected **hero** level of the level being entered, not the
dungeon's level range. **Done when:** checked in the running app.

**M6.8 Screens.** `XpResult`, `XpLevelUp` (+1 and +5, points ladder, "Spend as suggested"), `XpRecruit` (the reason line is the
milestone name; recruits do not "match the party"). **Done when:** checked in the running app.

**M6.9 Balance.** The attribute budget at the end drops from level 30 to level 25 (3 points per level stays). Rebaseline the
dungeon numbers and the reports, then tune the anchor table, the curve, the modifier and the bonus. Needs D23.
**Done when:** completion rates are back in their bands in the balance report.

## 9. Change log

| Date | Change |
|---|---|
| 2026-11-20 | First draft. |
| 2026-11-20 | Integrated D2 (M1 = design system, shell, rail, Combat, Dungeon), D5 (real server in M2), D6 (16 × 16 rooms: M1.8, M2.6), D7 (reactions asked: M2.5). Added D17 (doors). |
| 2026-11-20 | Integrated D1 (mock view models: M1, M1.7, M2.10, M3.5), D3 (scaled 1600 × 900: M1.7), D4 (look as shown: M1.8, M1.10), D8 (rules-backed room types: M1.11, M3.1), D9 (fixed join order: M5.4), D10 (read the canvas, no copy: sources, M1.2, M1.12), D11 (new PRNG, re-baseline: M2.2), D12 (dev-only sandbox: M2), D13 (naming pass before M2: new step M2.0, M2.7, M5.7), D15 (Journal hidden: M1.7, M5.8), D16 (string table: M1.6), D17 (wall ring with doors: M1.8, M2.6, M3.1). Added D18. D14 stays open. |
| 2026-11-20 | M1 accepted by the user (M1.12 done). Next: M2.0 naming pass. |
| 2026-11-20 | M2.0 started: `docs/blaze/names.md` drafted (6 dungeons, 8 creature roles per dungeon, 30 bosses, 48 hero names). Approved by the user the same day: M2.0 done. Next: M2.1. |
| 2026-11-20 | M2.1 done: `Ww.Blaze.Content` and `Ww.Blaze.Rules` extracted, stable ids added, reports unchanged (see problems.md P21). |
| 2026-11-20 | M2.2 done: `Rng` (xoshiro256**, saveable state) and `RulesConfig` replace `System.Random` and the static switches; reports statistically unchanged (problems.md P22). |
| 2026-11-20 | M2.3 done: stepped `Encounter` (`Create`, `Apply`, `CurrentActor`, `IsOver`, events), hero bot through commands, 2400-fight golden test (problems.md P23). |
| 2026-11-21 | M2.4 done: `PreviewMove`, `PreviewPower`, `GetLegalActions`, `GetAuraZones` on `Encounter`, fixed layouts for tests (problems.md P24). |
| 2026-11-21 | M2.5 done: reactions asked of the player (`HeroReactionMode.Ask`, `ReactionPrompt`, `ReactCommand`, `DeclineCommand`), engine parks mid-action (problems.md P15). |
| 2026-11-21 | M2.6 done: doors (`BattleMap.Doors`, `DoorSide`), `FightSetup.Entry`, spawns by entry door, `LayoutId` (problems.md P25). Reports unchanged (west door is the old spawn rule). |
| 2026-11-21 | M2.7 done: `Ww.Blaze.Protocol` (messages, DTOs, source-generated JSON), `Ww.Blaze.Server` library (engine to wire mapping, catalog builder), `ContentNames` from names.md; round-trip tests (problems.md P26). |
| 2026-11-21 | M2 accepted by the user "for now" (M2.10, M2.11 done). Next: M3.1. |
| 2026-11-21 | M3.1 done: `LevelMap` and `LevelGenerator` in Rules (spine of 6 fights plus side rooms, 3 : 2 : 1 mix, door sides from link direction), 6 tests over 2000 seeds, rendered in the dungeon map control (problems.md P32). |
| 2026-11-21 | M3.2 done: `DungeonState` (phases Map, Fight, Over; commands `MoveToRoom`, `SpendSurge`, `LeaveLevel`), `DungeonBot`, `EndState.Left`; completion rate matches `DungeonRun.Play` within noise (problems.md P33). Essence is not modelled yet (the simulator has loot only). |
| 2026-11-21 | M3.3 done: `SqliteSaveStore` behind `ISaveStore` (players, world save, combat logs), `SaveMigrations` hook (version 1, empty), `DungeonState.Checkpoint` and `Restore`, `DungeonSaves`; a level killed mid-fight resumes at its last checkpoint and ends as the uninterrupted run does (problems.md P34). The server's modes that use it are M3.4. |
| 2026-11-21 | M3.4 done: dungeon messages (`StartSandboxLevel`, `MoveToRoomCmd`, `EnterBossCmd`, `SpendSurgesCmd`, `LeaveLevelCmd`, `ContinueCmd`, `DungeonSnapshot`), session modes menu / dungeon / combat / result, fog by omission, checkpoints and combat logs written by the session, resume on connect, `Actions` on units for the boss (problems.md P35). Essence is still not modelled. |
| 2026-11-21 | M3.5 built: live Dungeon screen (`DungeonPresenter`, `LiveDungeonView`, `LiveGameView` swapping Dungeon and Combat by the server's snapshots), click and W, A, S, D to walk, surge picker, two-click Leave level, level-over panel; tested over the real server. The user's play-through is still to do (problems.md P36). |
| 2026-11-21 | M3.6 done: gate-boss warning (`BzGateBoss`, `BossWarningQuery` / `BossWarningReply`, `EnterBossCmd.Confirmed`, refusal `BossWarning`); shown before a final boss only; the boss shows twice on the initiative bar (problems.md P37). |
| 2026-11-21 | M3.7 done: level result screens (`BzLevelResult`: cleared in gold, failed in Danger, a left level in gold), no party rail, live numbers from the dungeon snapshot (loot split, boss reward, per-hero new Wounds, cure estimate and visit fee); next step until M4 and M5: Next level or Back to the sandbox. Levels 10, 14, 19, 24 and 30 now always get a final boss in the sandbox (problems.md P38). |
| 2026-11-21 | M3.8 built: `HeadlessLevelPlayer` plays whole levels over the socket (fog-honest map walk, surges, greedy fights, gate warning, result); end-to-end tests incl. a server stopped and started again mid-level; milestone review written (problems.md P39). Acceptance of M3 waits for the user's play-through. |
| 2026-11-24 | M3 accepted by the user (M3.5 and M3.8 done). |
| 2026-11-24 | M4.1 built: `CampaignState`, `CampaignMachine` and `GameMode` in Rules (modes Menu, World, Dungeon, Combat, LevelResult, Town, Temple, PartyHall, Forge, Stash; checkpoints on town entry and level end), `WorldSave.Campaign`; 13 tests over every pair of modes (problems.md P40). |
| 2026-11-24 | M4.2 built: `WorldSnapshot`, `StartSandboxCampaign`, `EnterLevelCmd`; the session holds a `CampaignState` (world mode, level result leads back to the world map, saved in `WorldSave.Campaign`, resumed on connect); the live world map (`WorldPresenter`, `LiveWorldView`, `BzWorldMap` fed by a model). Town button disabled until M4.3 (problems.md P41). |
| 2026-11-24 | M4.3 built: town and temple (`GoToTownCmd`, `LeaveTownCmd`, `OpenTownScreenCmd`, `CureCmd`, `TownSnapshot`; `CampaignMachine.Cure` and `CureAll`; the cure price is rounded to whole loot); live town square and temple (`TownPresenter`, `LiveTownView`, `BzTown`, `BzTemple` from a model, cure-all dialog). Forge, party hall and stash stay dim until M4.7, M4.5 and M4.6 (problems.md P42). |
| 2026-11-24 | M4.4 built in Rules: `Runes` (catalog, prices, effects), `Gear` (armor pieces, shield, weapon types, `GearRules` gate and requirements), `Loadout`, `Sockets` (placement, category rule, capacity, move), `Stash` and `Forge`, `HeroSheets.Compute` (numbers with breakdown); 31 tests. Nothing is wired to the server, the protocol or the campaign yet (problems.md P43, decisions.md D20). |
| 2026-11-24 | M4.5 built: `HeroKits` (default gear per class and level), `CampaignState.Loadouts` and `Stash` saved with the campaign, `HeroSheetQuery` / `HeroSheetReply` and the rune commands (`SocketRuneCmd`, `UnsocketRuneCmd`, `MoveRuneCmd`, `BreakRuneCmd`), `Armory` on the server; the hero sheet overlay (`BzHeroSheet` from a model, `HeroSheetPresenter`, `LiveHeroSheetView`, `AppShell.SetOverlay`, H key). Runes change in town only (problems.md P44). |
| 2026-11-25 | M4.6 built: `Respec` and `CampaignMachine.ApplyRespec` in Rules (price 1.5 times the creature cost in whole loot, pool and floor, free undo), `RespecPreviewQuery` / `RespecPreviewReply` / `RespecCmd`, the party hall screen in the town (`BzRespec` from a model, `PartyHallPresenter`, preview dialog); a respecced build keeps its shape at the next level (problems.md P45, decisions.md D21). |
| 2026-11-25 | M4.7 built: forge and stash screens (`ForgeQuery` / `ForgeReply`, `ForgeRuneCmd`, `BzForge` from a model, `ForgePresenter`), the town tiles and the hero sheet's Open forge open them; the primary button label made visible again (problems.md P46). Essence is still not earned in a dungeon. |
| 2026-11-25 | M4.8 built: `CampaignEndToEndTests` (a screenless client plays world, level, result, town with temple, party hall, forge and stash, world and the next level through a server restart in the town); protocol round-trip lists completed for the M4.6 and M4.7 messages; M4 review written (problems.md P47). Acceptance of M4 waits for the user. |
| 2026-11-25 | Essence income built (problems.md P48): a level pays creature cost / 4 per room and five times that for the boss, kept by the loot rule, added to the campaign on Continue; shown on the Dungeon and result top bars and as result rows. |
| 2026-11-25 | Runes and gear count in fights (problems.md P49): heroes of a campaign level are built from their loadouts (`LoadoutHero`), the sheet's defenses and the worn weapon included; the sheet's basic hit now includes the attack kind adjustment. |
| 2026-11-27 | M4 accepted by the user. Next: M5.1. |
| 2026-11-27 | M5.1 built (problems.md P50): `BzMainMenu` from a model, `MenuPresenter`, `LiveMenuView`; `WorldSummaryQuery` / `WorldSummaryReply`, `NewGameCmd`, `ISaveStore.DeleteWorld`; the app opens on the menu, the top bar's Menu button comes back to it, a taken-over device says so; sandbox starts need a sandbox argument. |
| 2026-11-27 | M5.2 built (problems.md P51): `HeroCreation` (Content), party entries carry attributes and name, `HeroOptionsQuery` / `HeroPreviewQuery` / `CreateHeroCmd`, `BzCreateHero`, `CreateHeroPresenter`; a new game ends on the new hero screen and Recruit puts the one hero on the world map. |
| 2026-11-27 | M5.3 built (problems.md P52): `GameMode.LevelUp` after a completed level, `LevelUpSnapshot`, `PickUpgradeCmd`, `LeaveLevelUpCmd`, the free points through `RespecCmd` in that mode, `BzLevelUpScreen`, `LevelUpPresenter`. |
| 2026-11-27 | M5.4 built (problems.md P53, decisions.md D18): `Rules.Prologue` (the authored levels 1 to 5, shared with the balance report), `LevelSpec.Prologue`, `GameMode.HeroJoins`, `HeroJoinsSnapshot`, `WelcomeHeroCmd`, `Armory.Join`; the prologue intro replaces the world map on levels 1 to 5 (`BzPrologueScreen`), `BzHeroJoinsScreen`. |
| 2026-11-27 | M5.5 built (problems.md P54): `GameMode.Epilogue` after the boss of level 30, `EpilogueSnapshot`, `LeaveEpilogueCmd`, journey counters (`RoomsCleared`, `WoundsTaken`) kept in the campaign, `BzEpilogueScreen` as a placeholder. D14 stays open. |
| 2026-11-27 | M5.6 first pass (problems.md P55): the design source is the Parchment kit canvas (https://claude.ai/artifact/TwpXdivHfcafjpXCa4rE9G), not the older Illuminated boards. Compared the shared components with its Kit and Screen boards and brought the hero tile, turn bar, cards, map key, dungeon map and its side panel in line. |
| 2026-11-27 | Prologue reshaped (dungeon-runs.md 10): the town after level 1 with the temple, forge and party hall locked; levels 2 to 4 are quests taken from the town in any order, each unlocking its place; Wounds, loot and the visit fee start once the temple is open. Rules (`TownFacility`, `CampaignMachine.EnterQuest`, `Locked` and `QuestsOpen` refusals), protocol (`EnterQuestCmd`, `TownQuestDto`, `Unlocked` on the world and town snapshots), server and client (locked town tiles, quest briefing, prologue road) built; screens follow [design-brief-town-quests.md](design-brief-town-quests.md) once its boards exist. |
| 2026-11-27 | Tests moved from xUnit to TUnit (all 410 pass, in parallel: about 33 s against 2.5 min); central package management (`Directory.Packages.props`); `global.json` selects the Microsoft Testing Platform runner; UI tests run on the headless UI thread through `AvaloniaTestExecutor`. |
| 2026-11-27 | Other screens compared with the Parchment kit (problems.md P56): frame shadow and breadcrumbs fixed; the rail on map and town screens, the horizontal town nav, the hero sheet and the step screens' layout wait for a decision. |
| 2026-12-07 | Added M6 (XP and hero levels) from decision D22 and the XP boards; D23 opened. |
| 2026-12-07 | M6.1 done: `Rules.Progression` and tests (not yet used by the game). Rate icon changed on the XP boards (canvas 1796668957-2259) to an XP coin with an up or down arrow. |
| 2026-12-07 | M6.2 done: `HeroProgress` in `CampaignState`, kill XP in `DungeonState` and its checkpoint, banked on Continue with the clear bonus; a save without hero levels fills them in when read. Unspent points and building heroes at their own level moved to M6.3. |
| 2026-12-07 | M6.3 done: heroes are built at their own level; the level-up screen shows only when a hero went up (failed levels too); new points stay unspent until placed (level-up screen or party hall; the hero sheet button is M6.6); gear is fitted to what is placed. The dev sandbox party is one XP short of a level. Known: a failed level 5 that levels a hero up lands in the town instead of the world map, with no visit fee. |
| 2026-12-07 | M6.4 done: a joiner gets a loadout at the milestone level with only the attribute floor placed (level 6: 9 of 24 points free, not the 15 on `XpRecruit`; M6.8 must show the real count), then goes to the level-up screen, which opens on them. The prologue balance was not rerun: BalanceRipper plays heroes at the level played with all points placed, which is unchanged. |
| 2026-12-07 | M6.5 done: any cleared level after the prologue can be entered again; a replay pays a quarter of the loot and essence (D23, `DungeonConfig.PayFactor`). The world map has a plain Earlier / Later stepper above Enter (no board for it). |
| 2026-12-07 | M6.6 done: `HeroXpDto` on the hero sheet, `Controls/XpKit.cs` (gallery page "XP"), the XP block on the sheet. Unspent points can be placed from the sheet anywhere between dungeon levels (moving points is still the party hall's); the spend steppers have no board. The world rail shows each hero's own level. The combat log rows of `XpKit` are M6.7. |
| 2026-12-07 | M6.7 done: XP rate row, warning and node icon on the world map (never blocks), coin in the dungeon and combat headers, `XpSharedEvent` for the share under each kill and the fight's summary row. Heroes cut alike share one warning line; the world panel's facts scroll above its buttons. The prologue and town quest screens show no warning. |
| 2026-12-07 | M6.8 done: the campaign result shows an XP row per hero (kills, level bonus, level-up and rate marks) without the party rail; level-up has -/+1/+5, the points ladder, Spend as suggested (towards the balanced build), Reset and Next hero, and keeps the class path and upgrade pick the board leaves out; hero joins shows the level, the milestone, the real free points and Later. The result board's Back to the map button is not built (Decide later is on the level-up screen). |
| 2026-12-08 | Added M7 (UI review fixes) in [ui-review-fix-plan.md](ui-review-fix-plan.md) from the two 2026-12-07 reviews and decision D24. The design source is now the "Blaze - Iso Parchment" canvas (https://claude.ai/artifact/L9AYQ8mKehHytw3oZSKR4v); earlier canvases are superseded. |
| 2026-12-08 | M7.1 done: `Live/HeroView` (tint, kind, identity line, short name, letter), class and race sent as data (`CreatureDefinition.ClassId`/`RaceId`, on the unit, dungeon, world and town hero DTOs), one hero colour list (`Pigments.Heroes`), the monogram tile everywhere the live screens show a hero; the dungeon and town rails show each hero's own level (problems.md P58). 551 tests pass. |
| 2026-12-08 | M7.2 done: `Text/Words` (glossary and shared labels as `word.*` ids), a dungeon level is a floor everywhere the player reads it (counted inside its dungeon; `DungeonSnapshot.Dungeon/Floor/Floors`, `WorldDungeonDto.HeroFrom/HeroTo` for "for heroes a–b", the menu summary), dismiss labels Cancel / Later / Leave / Pass, dev leaks gone ("Sandbox" breadcrumbs, "tier D2", the story placeholder text). "Close sheet" moves with M7.3. 551 tests pass. |
| 2026-12-08 | M7.3 done: the combat dock names the room, the dungeon and floor, and this floor's loot and essence; the floor dock reads "Floor N map" over the dungeon; Menu is always Menu (the hero sheet closes from its own Close, the main menu has no Menu link); the rail footer is the party's Wounds on the world and in town; town breadcrumbs "Town / …". 551 tests pass. |
| 2026-12-08 | M7.4 done: `BzWoundPip` (cracked heart) for every Wound pip; one `BzStepper` (was, −, value, +, +5 when five are free, change) for the respec, level up and hero sheet spend; before/after rows with ▲/▼ and unchanged rows hidden; `BzButton.Spent`, and no struck-through actions; "a / b" counts and "40%"; the essence gem on the floor result. 554 tests pass. |
