# Blaze UI implementation: problems and risks

Companion of [plan.md](plan.md). Problems found while planning (2026-11-20) and during steps. Each has an id, where it hits, and
what to do. When a problem is solved, set its status to `solved` with the step and date, and put ✅ in the Done column; do not delete it.

| Done | Id | Problem | Hits | Status |
|---|---|---|---|---|
| ✅ | P1 | Avalonia on .NET 11 | M1.1 | solved 2026-11-20: Avalonia 12.1.5 |
| ✅ | P2 | CSS effects have no direct Avalonia equivalent | M1.4–M1.11 | solved: frames, hatch and glows drawn as geometry (`BzFrame`, grid `Render`); M1 accepted 2026-11-20 |
| ✅ | P3 | No image export of the canvas | M1.2, M1.12 | settled 2026-11-20: view boards in the browser pane (needs the user's sign-in once) |
| ✅ | P4 | The engine is one bot loop | M2.3 | solved 2026-11-20 by the stepped `Encounter` (M2.3, P23) |
| ✅ | P5 | `System.Random` cannot be saved | M2.2, M3.3 | solved 2026-11-20 by `Rng` (M2.2) |
| ✅ | P6 | Room size and doors differ from the simulator | M1.8, M2.6 | solved: 16 × 16 rooms (D6) and the door ring (D17), built in M2.6 (P25) |
| ✅ | P7 | A level has no layout | M3.1 | solved 2026-11-21 (see P32) |
| ✅ | P8 | Fixture data before Content exists | M1.7 | solved by D1 (mock view models), 2026-11-20 |
| ✅ | P9 | Equipment, runes and sockets are mostly design only | M4.4 | solved: equipment and runes in Rules (M4.4, P43), forge (M4.7, P46), counted in fights (P49); M4 accepted 2026-11-27 |
|  | P10 | Creatures have no names or art | M1, M5.7 | partly solved: names done in M5.7 (P57); art still to come (no art exists) |
| ✅ | P11 | Level up comes late in the plan | M3.7, M4 | solved: level up built in M5.3 (P52), per-hero XP in M6 |
| ✅ | P12 | Static mutable switches in the engine | M2.2, M2.8 | solved 2026-11-20 by `RulesConfig` (M2.2); only the tool-only `Diagnostics.Class` stays static |
| ✅ | P13 | Display text and the catalog are needed earlier | M1.6, M2.7 | solved 2026-11-21 (minimal catalog, see P26); prose rules text stays in the client string table |
|  | P14 | Undesigned screens and buttons | M1.7, M5.8 | open: Options, Journal and the full log view wait for M5.8 (D15) |
| ✅ | P15 | Reactions pause the engine mid-action | M2.5 | solved 2026-11-21; see P15 |
| ✅ | P16 | Illuminated frames eat space | M1.9, M1.10 | solved: long names and effects wrap, M7.8 and M7.9 (P59); M7 accepted 2026-12-09 |
| ✅ | P17 | Fog and unseen neighbours | M3.4 | solved: the snapshot carries door stubs of unseen neighbours, which the map draws as "?" (M3.4, P35) |
| ✅ | P18 | Tooltip timing differs from Avalonia's tooltips | M1.6 | solved 2026-11-20: own overlay tip (`Hover.Tip`), not Avalonia's ToolTip |
|  | P19 | The design's numbers are made up | all | standing rule: never take a number from the canvas |
| ✅ | P20 | M1.12 side-by-side check blocked by sign-in; differences list | M1.12 | solved 2026-11-20: boards compared from exports; M1 accepted, remaining differences recorded |
| ✅ | P21 | Content and Rules were one tangle; how M2.1 cut it | M2.1 | solved 2026-11-20; leftovers for M2.2 and M2.3 recorded |
| ✅ | P22 | New RNG and RulesConfig: effect on the simulator numbers | M2.2 | solved 2026-11-20 (P5 and P12 solved by it) |
| ✅ | P23 | M2.3 step engine: what it does, what it leaves for M2.4 and M2.5 | M2.3 | solved 2026-11-20; follow-ups listed |
| ✅ | P24 | M2.4 previews: what they cover and what they leave out | M2.4 | solved 2026-11-21; leftovers listed |
| ✅ | P25 | M2.6 doors and combat maps: balance and look | M2.6 | solved 2026-11-21 (west door unchanged; other doors unmeasured) |
| ✅ | P26 | M2.7 protocol for combat | M2.7 | solved 2026-11-21 |
| ✅ | P27 | M2.8 server | M2.8 | solved 2026-11-21 |
| ✅ | P28 | M2.9 Client.Core | M2.9 | solved 2026-11-21 |
| ✅ | P29 | M2.10 live combat screen (and its test rounds) | M2.10 | built 2026-11-21; M2 accepted 2026-11-21 |
| ✅ | P30 | M2 review: what M2 delivered, findings, carried items | M2.11 | M2 accepted by the user 2026-11-21 |
| ✅ | P31 | Canvas 1795283415-ab6d vs the app: kit-versus-screen conflicts | M5.6 | solved 2026-11-21: kit followed in app and boards (canvas now 1795284677-c646) |
| ✅ | P32 | M3.1 level generator | M3.1 | built 2026-11-21; M3 accepted 2026-11-24 |
| ✅ | P33 | M3.2 dungeon state machine | M3.2 | built 2026-11-21; M3 accepted 2026-11-24 |
| ✅ | P34 | M3.3 persistence | M3.3 | built 2026-11-21; M3 accepted 2026-11-24 |
| ✅ | P35 | M3.4 dungeon protocol and server modes | M3.4 | built 2026-11-21; M3 accepted 2026-11-24 |
| ✅ | P36 | M3.5 live Dungeon screen | M3.5 | done 2026-11-24 (accepted with M3) |
| ✅ | P37 | M3.6 gate boss warning | M3.6 | built 2026-11-21; M3 accepted 2026-11-24 |
| ✅ | P38 | M3.7 level result screens | M3.7 | built 2026-11-21; M3 accepted 2026-11-24 |
| ✅ | P39 | M3 review: what M3 delivered, findings, carried items | M3.8 | accepted by the user 2026-11-24 |
| ✅ | P40 | M4.1 campaign state and mode machine | M4.1 | built 2026-11-24; M4 accepted 2026-11-27 |
| ✅ | P41 | M4.2 world map | M4.2 | built 2026-11-24; M4 accepted 2026-11-27 |
| ✅ | P42 | M4.3 town and temple | M4.3 | built 2026-11-24; M4 accepted 2026-11-27 |
| ✅ | P43 | M4.4 equipment and runes in Rules | M4.4 | built 2026-11-24; M4 accepted 2026-11-27 |
| ✅ | P44 | M4.5 hero sheet overlay | M4.5 | built 2026-11-24; M4 accepted 2026-11-27 |
| ✅ | P45 | M4.6 party hall and respec | M4.6 | built 2026-11-25; M4 accepted 2026-11-27 |
| ✅ | P46 | M4.7 forge and stash | M4.7 | built 2026-11-25; M4 accepted 2026-11-27 |
| ✅ | P47 | M4 review: what M4 delivered, findings, carried items | M4.8 | M4 accepted by the user 2026-11-27 |
| ✅ | P48 | Essence income | after M4.8 | built 2026-11-25; what is left is balance (P57) |
| ✅ | P49 | Runes and gear count in fights | after M4.8 | built 2026-11-25 |
| ✅ | P50 | M5.1 main menu | M5.1 | built 2026-11-27; accepted by the user 2026-12-09 |
| ✅ | P51 | M5.2 new hero | M5.2 | built 2026-11-27; accepted by the user 2026-12-09 |
| ✅ | P52 | M5.3 level up | M5.3 | built 2026-11-27; accepted by the user 2026-12-09 |
| ✅ | P53 | M5.4 prologue and a hero joins | M5.4 | built 2026-11-27; accepted by the user 2026-12-09 |
| ✅ | P54 | M5.5 epilogue (placeholder) | M5.5 | built 2026-11-27; accepted by the user 2026-12-09 (story text and D14 open) |
| ✅ | P55 | M5.6 first pass from the Parchment kit | M5.6 | superseded by the Iso Parchment canvas and M7 (accepted 2026-12-09) |
| ✅ | P56 | The other screens against the Parchment kit | M5.6 | superseded by the Iso Parchment canvas and M7 (accepted 2026-12-09) |
|  | P57 | M5.7 names | M5.7 | partly done 2026-11-28: names done; art, tokens and the asset manifest to do |
|  | P58 | M7.1 shared hero view | M7.1, M7.3 | open: the rail tile's level against the header's waits on the designer; the rest done in M7 |
| ✅ | P59 | M7.11 check | M7.11 | leftovers fixed 2026-12-09; M7 accepted 2026-12-09 |

## P1. Avalonia on .NET 11

The repo targets `net11.0` (SDK 11.0.100). Check which Avalonia release supports it (packages built for an earlier target run on
.NET 11, but the headless test package and the designer must be checked). Decide in M1.1 and record the version here.

## P2. CSS effects have no direct Avalonia equivalent

The boards draw frames with CSS masks (`radial-gradient` scooped corners), `clip-path` polygons (cut corners), stacked
`box-shadow` (glows, rings), `repeating-linear-gradient` (hatched no-LOS and enemy-aura tiles) and dashed borders. In Avalonia:
frames as `StreamGeometry` built per size (the DSFrames note already describes them as nested shapes inset 1–3 px), hatch as a
tiled `DrawingBrush` or drawn lines in the grid's `Render`, glows as `BoxShadow`/`DropShadowEffect`. Expect pixel differences; M1.12
accepts small ones.

## P3. No image export of the canvas

The canvas renders `.dc.html` files with its own runtime on claude.ai; the files cannot be opened locally. Reference images for
side-by-side checks need either screenshots of each artboard in the browser (the user signed in; each board has an
`#artboard-<name>` link) or a manual export by the user. M1.2 picks one and records it.

**Settled in M1.2 (2026-11-20).** A board is viewed in the Claude desktop app's browser pane at
`https://claude.ai/artifact/NUWvtUb2bNXKqojT2XfqTe#artboard-<Name>` (for example `#artboard-DSFrames`) and screenshotted there next to a
headless render of the app. The pane showed "Sign in to view this page", so the **user signs in once in the pane** (its sign-ins
persist); until then M1.4 and later compare against the board source and geometry values in `docs/design/tokens.md`. Fallback: the user
exports or screenshots boards by hand. Locally saved `.dc.html` files cannot be rendered (they need the canvas runtime).

D10 (2026-11-20): the boards are read from the canvas each session and not copied into the repo. So any screenshots are working
files in the session's scratch folder, and each step records the canvas version it used. Risk: the canvas changes during a
milestone; a step that finds a newer version than the one its milestone started with notes the changed boards here.

## P4. The engine is one bot loop

`Encounter.Run()` plays a whole fight in one call; the greedy bot picks every move inside `TakeTurn`. The game needs a stepped
engine that waits for the player's commands (M2.3). Keep the bot as the monster AI and as the simulator's hero driver, so the
simulator and the game stay one engine (architecture 10).

## P5. `System.Random` cannot be saved

Saves need the RNG state (architecture 6.3), and `System.Random` does not expose it. A small PRNG (for example xoshiro256**) with
a saveable state replaces it. Every simulator number moves within noise (decision D11).

## P6. Room size and doors differ from the simulator

The design is 12 × 12 with 4-wide doors; the simulator is 16 × 16 without doors, and the docs' calibration was measured on 16.
**D6 answered: 16 × 16.** Consequences: tiles drop from 48 to 36 px (or 32 px if a door ring is drawn, D17), so tokens, HP bars,
step numbers and hit-chance chips must stay readable at that size; the canvas boards stay 12 × 12, so the grid is checked by
look, not tile for tile; the canvas may get a 16 × 16 board later (ask the user before changing it). Doors: D17.

## P7. A level has no layout

The simulator's `DungeonLevel` is a list of rooms and a boss. The map needs positions, corridors, doors that match combat rooms,
fog and the "at least 6 fights on every path to the boss" rule (the design note). M3.1 is a new generator.

## P8. Fixture data before Content exists

M1 needs believable numbers (HP, defences, hit chances) before `Content` is extracted (M2.1). Proposal: a `--fixtures` report in
the simulator that writes sample heroes and creatures at a given level as JSON in the snapshot shape. The canvas numbers are not
copied (P19).

**Solved by D1 (2026-11-20):** M1 uses hard-coded mock view models; real numbers arrive with the live data in M2. The mock values
are throwaway and never move into content or tests.

## P9. Equipment, runes and sockets are mostly design only

Armor pieces, weapon types and defence runes were measured; shape runes, essence prices and the forge actions are on paper
(powers-and-runes.md). M4.4 is engine work of its own, not only UI.

## P10. Creatures have no names or art

Simulator monsters are templates. The creature card shows a name, tier, portrait, powers and threat. Placeholder names from ids
until M5.7 (decision D13); the portrait uses the placeholder (assets.md).

## P11. Level up comes late in the plan

The flow is result → level up → town or next level, but level up is M5.3. Until then the sandbox sets the party's level per
level, and the result screen's next step skips level up.

## P12. Static mutable switches in the engine

About 49 static settable properties (`Encounter.WindMode`, `BattleMap.DefaultSize`, `BattleMap.Density`, …) configure the
simulator. A server runs many sessions in one process, so they must become a per-session `RulesConfig` (M2.2) before M2.8.

## P13. Display text and the catalog are needed earlier

`Client.Core` references `Protocol` only, so names and descriptions of powers, statuses and creatures must come from the generated
catalog (architecture 4), which the architecture puts "later". The Avalonia client needs it in M2. Build a minimal catalog
in M2.7 (ids, names, descriptions of what M2 shows). Rules text in tips (status effects, map key) lives in the client's string
table (D16).

## P14. Undesigned screens and buttons

Journal and Options appear as buttons without a board (D15). Full combat-log view is postponed (architecture 13.1). Room types
without rules (D8).

## P15. Reactions pause the engine mid-action

If the player is asked (D7), a monster's action stops between the attack roll and its effect, waits for an answer, and resumes.
With a boss's two actions and several heroes able to react, the engine needs a clear pending-input state, and the server needs
a rule for a client that never answers (reconnect shows the prompt again from the snapshot).

**Solved (2026-11-21, M2.5).** `Encounter.HeroReactions = Ask` (default `Automatic`, the simulator's behaviour, unchanged: golden tests pass).
- **Gate:** every reaction already went through `Combatant.TryUseReaction` / `TryUseOncePerFightReaction`; they now ask `ReactionGate` after the legality checks (round and fight limits, margin, range) and spend nothing on a decline. Only heroes are asked. Iron Counter (not a round reaction) is asked too (id `iron-counter`); declining it also disarms it.
- **Pause:** the engine is nested calls, so in ask mode it runs on its own thread (`Encounter.Reactions.cs`), handed over with two semaphores so only one thread runs at a time; no locks. Automatic mode has no thread. Abandoned fights: `Dispose()`.
- **Pending state:** `PendingReaction` (same prompt on every read, so a reconnect shows it again). While set, `Apply` accepts only `ReactCommand(reactor, reactionId)` or `DeclineCommand`; others get `ReactionPending`; a wrong id gets `BadTarget`; an answer with nothing pending gets `NoReactionPending`. Events `ReactionOffered` and `ReactionAnswered`. `BotCommand()` answers a prompt with a React (what automatic mode does).
- **Several heroes:** asked one after the other in the engine's order (target first, then allies); the first yes ends the check. A boss's second action prompts again.
- **Inspire Greatness:** the once-per-fight use is now spent after the reaction is taken, so a decline keeps it (no change when it is taken automatically).
- **Decided 2026-11-21 (user):** a prompt that is not answered within a timeout is answered with the safe default, Decline (no reaction). The server applies it in M2.8 (timeout length is a server setting); the engine itself never times out.
- **Left open:** the snapshot of a prompt is the `ReactionPrompt` record (M2.7). A parked thread lives in memory only: a server restart loses a fight in progress either way. Previews and legal actions do not yet say a prompt is pending. The design board of the prompt (`ReactionPrompt`) is needed in M2.10.
- **Replaced (2026-12-08, review E1):** the thread and its semaphores are gone. Everything that can ask a player runs as a step machine (`Encounter.Frames.cs`): a stack of frames (turn loop, start of turn, monster turn, action, move, power, ally effects, resolve, damage, offer), each holding its `State` and the values it still needs, so a pause is the frame stack plus `PendingReaction`, not a call stack. Gates are split into "legal now" (`Combatant.CanReact`, `CanReactOncePerFight`, the `Passives.*Reactions` lists, `Combatant.BeginDamage`) and "spend on take" (`Combatant.Commit`, `EndDamage`). `Dispose`, `HandOverTimeout` and `Combatant.ReactionGate` are removed; `Failed` stays (an engine exception marks the fight broken). Same rolls and events: `golden/fights.txt` and the new `golden/reactions.txt` (900 fights, ask mode with takes and declines, hashed full event streams recorded with the thread engine) both match; speed unchanged. Still open: serializing the frames for a mid-fight checkpoint (frames hold combatant and attack references, which map to indexes and ids).
- **Mid-fight saves (2026-12-08):** `Encounter.Save()` gives a `FightState` (plain data: creatures by index, attacks by index in their owner's list, each frame packed as kind, state and its values in a fixed order) and `Encounter.Restore(seed, setup, state, …)` rebuilds the map and creatures from the seed and puts the rest back, including a paused prompt's frame stack and the hero bot's planned commands. A creature's statuses and ongoing damage moved from `Dictionary` to `SlotMap`, which enumerates in the same order (removed slots are reused, last freed first) and saves its layout, because that order decides saving throws and ticks. Aura modifiers carry their bearer and aura, and are rebuilt from them. Events are not kept: a restored fight numbers its new events from the saved count. `DungeonState.CheckpointFights` (on in the server) adds the fight to the checkpoint at its start and after every command (`DungeonCheckpoint.Fight`), and `DungeonState.Restore` rebuilds it; a save from another content version, or one that does not fit, plays the fight again from its seed (the old behaviour). The session puts a resumed fight back on screen. Checks: 300 scenario fights saved, written to JSON and restored after every command (and every 7th) give the lines of `golden/reactions.txt`; a server killed in the middle of a fight resumes it and finishes the level as the uninterrupted run did. Left: the combat log of a fight that was restored holds only its events after the restore.

## P16. Illuminated frames eat space

The look studies note that the frame takes about 20 px per side and that long names and three-line effect texts need checking.
M1.9 and M1.10 test the longest power and creature names from content.

## P17. Fog and unseen neighbours

Fog is enforced by omission, but the map shows "?" for unseen rooms next to known ones. The snapshot must carry door stubs of
unseen neighbours without their content or type.

## P18. Tooltip timing differs from Avalonia's tooltips

The hover pattern (0.15 s tip, 2.5 s details in the same box, a progress line, Shift opens at once) is not Avalonia's `ToolTip`.
A custom popup behaviour with its own timer state machine is needed (M1.6).

## P19. The design's numbers are made up

Text, names, counts and prices on the canvas are for layout review only. Builders must not copy them into content, names.md, the
string table or tests (the throwaway M1 mock view models may show them for side-by-side comparison). Rules come from `docs/blaze` and the simulator.

**P1 solved (M1.1, 2026-11-20).** Avalonia **12.1.5** (`Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Simple`) runs on `net11.0`;
tests use `Avalonia.Headless` + `Avalonia.Skia` on TUnit (since 2026-11-27; UI tests carry `[TestExecutor<AvaloniaTestExecutor>]`, which runs them on the headless UI thread; PNG rendering works: `window.CaptureRenderedFrame()` with Skia and
`UseHeadlessDrawing = false`, checked in M1.3; renders go to `bin/.../renders/`). `Directory.Build.props` holds the shared target framework and nullable settings. Solution file:
`Ww.Blaze.slnx`. Package versions live in `Directory.Packages.props` (central package management); `global.json` selects the Microsoft Testing Platform runner, so `dotnet test` runs every test project, and every test in it, in parallel.

**M1.4 note (2026-11-20).** `BzFrame` is checked by pixel tests (line, gap, filet, scooped corner, state colours, flat locked fill) and a
rendered gallery (`FramesPage`, `renders/frames-page.png`), but not yet side by side with the `DSFrames` board, because the browser
pane needs the user's claude.ai sign-in (P3). Known differences to look for then: glow on Current is a drop-shadow effect over
the whole control (as the board's CSS filter); level 3 draws its ornament 8 px above and a diamond 3 px below its bounds, so the
parent must not clip it.

**M1.5 notes (2026-11-20).** Kit controls in `Controls/Kit.cs`: `BzButton`, `BzBar`, `BzPips` (diamonds and Wound drops), `BzMedallion`,
`BzPortrait`, `BzDivider`, `BzStepper`; chips are `TextBlock` classes (`chip`, `encounter`, `ally`, `enemy`). Gallery `KitPage`
(`renders/kit-page.png`); pixel tests pass; no side-by-side with `DSKit` yet (P3: browser pane sign-in).
- **Assumption, to confirm:** HP bar colour by fraction. The board shows only 80 % green, 45 % gold, 15 % red. `BzBar.HealthColour`
  uses green above 50 %, gold above 25 %, red at or below 25 %. The simulator and rules define no such thresholds.
- Not on `DSKit` as a stand-alone sample, so built from the rules in the plan text: small-caps table headers (`caption` text style, caller
  writes capitals), rune diamonds (`BzPips` with `Shape = Diamond` and a category brush; the category colours come with M4.5).
- Button hover and pressed look is a light overlay of my own (the board shows only static buttons).
- Stepper look is my own reading of the Level 1 "Might 12 − +" row: two Level 1 cells, locked at the limits.

**M1.6 notes (2026-11-20).** `Hover.Tip="<id>"` (namespace `Interaction`) on any control; text from `UiStrings` (`<id>.tip`, `<id>.detail`),
English, M1 sample text registered in `MockStrings` (canvas text, made up). Timing lives in `HoverStateMachine` (unit-tested without a clock):
tip at 150 ms, details 2.5 s after the tip (the board's CSS delays 0.15 s + 2.5 s = 2.65 s from entering), Shift opens the details at once,
focus shows the tip at once. The box is drawn in the overlay layer below the target, or above when there is no room. Not done and not
on the M1.6 list: click to pin (comes with the creature card, M1.10). Not checked: the real-time timer path (tests drive the state machine
and focus, not 2.5 s of wall clock). Status row: `BzStatusRow` / `BzStatusChip`; the board's three cases plus a fourth (more than six: first five
and `+N`) render in `StatusPage`. Icon-to-status pairing is by order on the board (Slowed, Immobilized, Dazed, Weakened, Stunned, Blinded,
Dominated, Marked); tips for statuses without text on the board (Immobilized, Dazed, Blinded, Dominated) come from the legend lines.

**M1.7 notes (2026-11-20).** Built from `DungeonIlluminated` (top bar and rail) with the mock view models in `Mock/MockShell.cs` and plain
state records in `Models/ShellModels.cs`. `AppShell` is a 1600 × 900 grid in a `Viewbox` (uniform, letterboxed on Ground); tests check the
layout at 1280 × 720, 1920 × 1200 and 2560 × 1440 (rail edge follows the scale) and render each to PNG. Minimum window size 1280 × 720
(scale 0.8, 12 px captions become about 10 px).
- Tile: Level 2 frame (Current for the active hero), portrait 46 px (`BzPortrait.Size`), name 20, class line 13 italic, HP bar 9 px with
  `49/68`, status row, three Wound drops. The old (Clean) `PartyRail` board has a "DOWN" tag; the Illuminated board shows no downed hero, so a
  downed hero is drawn as a Locked frame (my guess, not on a board). Empty slots (dashed "Empty") and the prologue's "A hero joins at level n"
  text are not built yet: M5.4.
- Footer: Level 1 frame, label and bold value (surge pool in the dungeon). The mode-dependent footers (Wounds in party for world and
  town, prologue) come with their screens.
- Colours added to the theme (not among the 13): chrome line `#4a3d22`, top bar and rail gradients, screen glow (`BzChromeLine`, `BzTopBar`,
  `BzRail`, `BzScreen`).
- Hero tile hover tips (HP, aura, Wounds) are not wired yet; the strings and the aura line come with the Combat screen (M1.9).

**M1.8 notes (2026-11-20).** `BzCombatGrid` (`Controls/BzCombatGrid.cs`) draws a plain `CombatGridState` (`Models/CombatGridState.cs`); `MockCombatGrid`
(`Mock/`) builds a made-up 16 × 16 room with its wall ring (18 × 18 drawn, 4-wide doors in the ring, entry door on the left) and four modes
(plain, attack, move, aura). Renders: `grid-page.png`, `grid-attack.png`, `grid-move.png`, `grid-aura.png`, `grid-plain.png` in the test output.
- **Scale (P6):** everything scales by tile/48 (tile 32 gives 0.67): token 25 px, HP bar 3 px, borders 2 px, step badge and chip text have
  floors (badge 14 px, text 10-11 px) so they stay readable. At 1600 × 900 logical size the step numbers are 10 px; if that is too small in
  the live check, raise the floors or the tile size (it is a property).
- **Pieces the boards show that are not in the control:** the "Barracks" and "Entrance" side labels (map key as small tips, M1.9) and the
  board's outer frame (the Combat screen's Level 2 frame, M1.9).
- **Mock rules, M1 only:** reach with rubble costing 2 and no corner cutting; line of sight by sampling; aura radius 5 not stopped by walls (the
  aura board lists that as an assumption). The real previews come from the server in M2.4. Heroes and creatures are the board's sample ones.
- Chip placement (hit chance beside the attacker, "no LOS" at a hidden square, move chip beside the destination) follows the board's offsets, scaled;
  it can overlap tokens, to be tuned against the live Combat screen (M1.9).
- Not checked against the board pixel for pixel (P3: sign-in; and the grid is 16 × 16 against the board's 12 × 12 anyway).

**M1.9 notes (2026-11-20).** `BzCombatScreen` (`Controls/CombatScreen.cs`) from `CombatIlluminated`, with `BzTurnBar` (`Controls/TurnBar.cs`: action chips, move, four
power slots with rune sockets, surge, end turn, stunned or down overlay), `BzTargetsPanel` (Current Level 2 frame, locked row for "no line of sight",
Cancel as Ghost and Confirm as the one primary), `BzCombatLog` (Level 1 rows with hover ids: dice in the tip, consequence in the long hover),
`BzMapKey`, `BzRoomMarker` and `BzReactionPrompt` (as the ReactionPrompt board shows it, the earlier Clean look: D4). Mock view models in
`Mock/MockCombatScreen.cs`; state records in `Models/CombatScreenModels.cs`; extra mock strings in `MockStrings`. The window now opens on the Combat
screen (breadcrumb without counters; the rail footer shows the round). Renders: `combat-screen.png`, `combat-reaction.png`, `turnbar-*.png` (7 states).
- **Turn bar states:** Start, Moved, Attacked, Surge used, Stunned, Dazed (same look as Start; the board changes only the tips), Down. Reaction used (a state on the
  `TurnBar` board but not on `TurnBarStates`) is the chip state Used and is covered by the model, not by a mock case.
- **Not built:** hover tips on turn bar slots are generic ("Power 1."): real power text comes with Content (M2). The turn bar is Clean-styled (D4); its
  conversion is M5.6. Targeting rows are not interactive yet, nor is anything else on the screen (M2.10). Rail tile hover tips (HP, aura, Wounds) still missing.
- **Log:** shows the mock round's six rows; the "latest 20-25 rows" rule (and scrolling) is for the live log, M2.10.
- **Differences from the board to look at in the live check:** the grid is 16 × 16 at 32 px in the board's 770 × 626 field, so it sits in the same place with a
  larger wall ring; the side labels use my offsets; the board's targeting heading text is "TARGETS IN THE AREA" in ember and so is mine.

**M1.10 notes (2026-11-20).** `BzCreatureCard`, `BzPowerCard` and `BzCardStrip` (`Controls/Cards.cs`), models in `Models/CardModels.cs`, mock cards in `Mock/MockCards.cs`
(the canvas's sample creatures and powers), galleries in `Gallery/CardPages.cs`: `cards-creature-states.png`, `cards-creature-tiers.png`, `cards-pinned-tray.png`,
`cards-power.png`. Built in the earlier (Clean) look as the boards show it (D4); conversion is M5.6.
- **Done:** compact (280 / 300 px, "hold to expand" line with a fill) and expanded (380 / 360 px) views, pinned (2 px ember frame, no shadow), four tiers (frame colour and
  width, double crimson frame with glow for the final boss, header tint, token size and ring, badge with 1-3 diamonds, HP bar height, tick marks at 50 % or 33 % and 66 %, power
  block title and colours), threat row, power card with tint on the top edge, chips by kind (encounter, ally aura, enemy aura), socket rows (filled solid cyan, empty dashed), pricing.
- **Not wired (M2.10):** the behaviour itself. The card as a hover target (compact after the tip delay, expanded after the hold, pin by click, docking in the tray, older pins
  folding to strips) is not connected to `Hover` yet; the wait line shows a fixed fraction from the model. The tray (`PinnedTrayPage`) is a static arrangement.
- **Differences:** the CSS "4px double" frame is two 1.4 px lines with a gap; the board's card tail pointing at the creature (`tail="right"`) is not drawn; badge diamonds are
  drawn shapes (the font has no ◆ glyph); creature and power texts are the canvas's sample, made up.

**M1.11 notes (2026-11-20).** `BzDungeonMap` (768 × 624 area, 76 px tiles), `BzDungeonMapPanel` (the 800 × 796 panel with heading, seed and foot note) and
`BzDungeonScreen` (`Controls/BzDungeonMap.cs`, `Controls/DungeonScreen.cs`); state in `Models/DungeonModels.cs` (`DungeonMapState`: rooms with visibility Seen, Visited or
Revealed, links with a door offset); mock level in `Mock/MockDungeon.cs`: the canvas's layout without fountain, chest, shrine, trap hall and stairs down (D8), fog worked out from the
visited list. `dotnet run --project src/Ww.Blaze.Client.Avalonia -- --screen=dungeon` opens the Dungeon screen (default is Combat). Renders: `dungeon-screen.png`,
`dungeon-map-fog-on.png`, `dungeon-map-fog-off.png`.
- **Fog by omission:** with fog on, the state holds only visited rooms and their neighbours (drawn "?"); tests check that unseen rooms (boss, far rooms) are not in the list at all.
- **Differences from the board:** the room-type legend has five rows (start, easy, normal, hard, boss) with made-up one-line texts (no "double essence" etc.); the surge bar is green
  (my choice, the board's bar is the kit bar); the map panel is the Clean look in a Level 2 frame as the board shows it (D4). Surge pool "Spend surges" / "Leave level" buttons have tips
  (`dungeon.spend`, `dungeon.leave`) but do nothing yet (M3.5). The Leave note repeats the canvas's sample numbers (42 of 85), made up.
- **Open for M3.1:** the generator's map must give each room a column and row on this 10 × 8 tile area (P7); the control does not lay rooms out itself.

## P20. M1.12 visual check and remaining differences

**Done (2026-11-20).** `dotnet test` passes (85 tests) and writes 28 PNGs to `tests/Ww.Blaze.Client.Avalonia.Tests/bin/Debug/net11.0/renders/` (not committed):
shell at four sizes, Combat (plain and with the reaction prompt), seven turn-bar states, Dungeon, map with fog on and off, grid in four modes, frames, kit, status, type, cards.
The renders were read one by one for layout faults (overlap, clipping, missing parts); none found in Combat and Dungeon.

**Not done: the side-by-side with the canvas boards.** The browser pane still shows "Sign in to view this page" for the canvas (P3), and sign-in is the user's to do.
Until then the comparison is by look against the step notes above. To finish: the user signs in once in the pane (or exports the boards by hand), then the
boards `CombatIlluminated`, `DungeonIlluminated`, `DungeonMapFull`, `TurnBarStates`, `DSFrames`, `DSKit`, `StatusIcons`, `CreatureCard*`, `PowerCards` are screenshotted next to the renders.

**Differences known from the step notes, none fixed, all accepted for M1 unless the user says otherwise:**
- Grid is 16 × 16 at 32 px with a wall ring, the boards are 12 × 12 (P6, by decision).
- Combat: side labels and offsets are my own; step numbers are 10 px at 1600 × 900 (raise if too small); chips can overlap tokens.
- Cards: "4px double" frame drawn as two lines; no card tail; hover, expand and pin behaviour not wired (M2.10); rail hover tips missing.
- Dungeon: five room types only (D8); surge bar green; buttons do nothing yet (M3.5).
- Guesses to confirm: HP bar colour thresholds (50 % / 25 %), downed hero as a Locked frame, button hover look, stepper look.

**P20 update (2026-11-20, boards exported by the user to `C:\Users\wojci\Downloads\blaze-img`, not copied into the repo).** Compared by eye with the renders:
`CombatIlluminated`, `DungeonIlluminated`, `TurnBarStates`, `DSFrames`, `DSKit`. Not yet compared: `StatusIcons`, `CreatureCard*`, `PowerCards`, `CombatGrid*`, `DungeonMapFull`.
- **Fixed:** the Current frame had no glow, and `BzFrame` clipped its own level 3 top ornament and bottom diamond. Now an ember glow is drawn for Current and
  the control does not clip to its bounds (`BzFrame.cs`). Frames now match `DSFrames` closely.
- **Not a defect:** the board exports use fallback fonts (bold serif headings, Inter-like body), not Alegreya; ours follows the tokens.
- **Remaining, recorded:** level 1 corners are rounded on ours and notched on the board; level 3 text in the board is centred (gallery sample choice, not the control); the board's
  turn bar overflows its panel at the right (surge and end turn clipped), ours fits; the board's Dungeon map draws cross-shaped corridor tiles between rooms, ours thin lines
  between the tiles; the board shows shrine, fountain and other types we leave out (D8); the board's HP/log text sizes are about 1 px larger.

**P20 update 2 (2026-11-20, rest of the boards).** Compared `StatusIcons`, `DungeonMapFull`, `CreatureCardStates`, `CreatureCardTiers`, `PowerCards`, `CombatGridAura` with the renders.
All board exports in `blaze-img` have now been looked at except `CombatGrid` and `CombatGridMove` (same control as the aura board, same size difference).
- **Fixed:** the dungeon map's current-room marker had a hard-edged halo; it is now a soft fading glow like the board.
- **Match:** status icons (shapes, colours, the three row cases), creature card states and four tiers (frame colours, tints, pips, tick marks, hit-chance chips), power cards (all five, hover and expanded).
- **Remaining, recorded:** the Final boss card's red outer glow is faint or missing in the render (CSS shadow in a `Border`); the board's status page also shows a legend row with names and
  one-line texts under each icon, ours shows icon and name only (the texts are in the tips); wrapped lines in cards break differently because the fonts differ; the aura board's
  side panel (aura explanations) is not part of the grid control (the Combat screen does not show it either, as `CombatIlluminated` does not).
- Grid boards: 16 × 16 against 12 × 12 by decision (P6), aura radius, hatch and colours look the same.

## P21. M2.1 extraction: how Content and Rules were cut

**Done (2026-11-20).** `src/Ww.Blaze.Content` (was `Model/`) and `src/Ww.Blaze.Rules` (was `Simulation/`); `BalanceRipper` keeps `Analysis/` and `Program.cs` and references both.
Namespaces are now `Ww.Blaze.Content` and `Ww.Blaze.Rules`. Behaviour is unchanged: with fixed seeds (`--classes --runs 100`, `--dungeon --level 5/10/20 --runs 200`, `--prologue --runs 300`,
`--races --runs 50`, seed 7) every report is byte-identical to the output before the move (the "Done in" line aside). New `tests/Ww.Blaze.Rules.Tests` (7 tests) covers the ids.

**The two folders referenced each other**, so the line is not exactly the folder line. Moved into **Content** besides `Model/*`: `AllyEffects.cs` (the `AllyEffect` data, scope and kind enums), `Statuses.cs` (the `Status` enum and prices) and a new
`PassiveIds.cs` (the passive id constants, split out of `Rules/Passives.cs`, which keeps the rule logic). The hero and creature builders in Content read tool switches (`Statuses.Enabled`, `AllyEffects.Enabled`,
`PassiveIds.Enabled`, `Baseline.*`, `HeroClasses.*` modes); those static switches stay as they are and are **replaced by `RulesConfig` in M2.2 (P12)**, which will let the builders take a config instead.

**Ids added** (names and ids in `docs/blaze/names.md`, code in `Content/ContentIds.cs`): class and race ids are their existing lower-case `Name` (`HeroArchetype.Id`, `Race.Id`); the 54 class powers have `class.power-name`
(`PowerSlot.Id`, copied to `AttackDefinition.PowerId` on built heroes; the positional attack ids `melee-1` etc. are unchanged because diagnostics and the once-per-fight bookkeeping use them); monsters are
`dungeon.role` (`ContentIds.MonsterId`), bosses `dungeon.boss-lNN` and `dungeon.final` (`BossId`). A test compares the dungeon, town and boss ids in names.md with the ids the code produces.

**Not done, left on purpose:**
- Built creatures still get the old ids (`generic-L10`) and names (`Brute L10`); `DungeonFactory.Monster` does not use `ContentIds.MonsterId` yet. Hooking it in changes the creature `Id` the engine sees, so it comes with M2.3 (step engine), where
  ids reach the protocol. Display names are not in the code yet: the catalog of M2.7 reads them from names.md data.
- Class and power display names live only in the code comments and `classes/*.md`; the M2.7 catalog needs them as data.
- `Encounter` and `Combatant` are in `Rules` as they were (one bot loop, P4; `System.Random`, P5): M2.2 and M2.3.

## P22. M2.2: the new RNG and RulesConfig

**Done (2026-11-20).**
- `Ww.Blaze.Rules.Rng`: xoshiro256** seeded through splitmix64; `Next(n)` without modulo bias, `Next(min, max)`, `NextDouble()`, `State` / `Rng.FromState` for saves. A test checks it against an independent reference.
- The 32-layout room pool still builds its layouts with a seeded `System.Random` (a pure function of size and layout number, so the maps are exactly the ones the calibration used); it is not part of any saved state.
- `Content/RulesConfig.cs` holds every tool switch (about 45) and is passed in: `GenericHero.AtLevel(level, rules)`, `GenericCreature.AtLevel(level, rules)`, `DungeonFactory.Party(rules, ...)`, `Encounter(..., rng, rules, ...)`, `DungeonConfig.Rules`. Power lambdas read it from `AttackSpec.Config`, combatants from `Combatant.Config`. `With(c => ...)` gives a changed copy; the race, class, party and rune reports use it instead of flipping statics.
- **Config refactor is exact:** with the new RNG fixed, the old (static) and new (config) binaries give byte-identical output for 14 flag sets (every report type and about 40 flags).

**D11 check (new RNG against `System.Random`, same flags):**
- Dungeon completion, 3000 runs, 5 policies at levels 5, 10, 20: seed 11 mean difference -0.8 points (largest -3, level 20 "clear 8"); a second seed (23) at levels 10 and 20: -0.2 and +0.4. No consistent direction, so noise (per-row standard error of a difference is about 1 point).
- Prologue, 3000 runs per level: within 1 point (done 100, 93, 93, 90, 92 % before; 100, 93, 93, 89, 91 % after).
- `--classes`: the base party's win rate moves by 2 to 3 points between runs (64 to 68 %) and every class row shifts with it, because all deltas are measured against that one base. Old and new RNG at 2500 runs and seed 5 differ by +4 on every row in the opposite direction from the 400-run comparison, so this is base-party noise, not bias. **The docs' stated "noise 1-2 points" for class rows is too low; 3 to 4 is realistic at 400 runs**, so read class deltas as an order and compare classes against each other, not a delta against a doc table. The class order is unchanged apart from rows that were within that noise.
- Decision: no doc table is re-baselined; the numbers in `class-balance-review.md`, `dungeon-runs.md` and friends stay as measured with `System.Random` and still hold within noise. Anything re-measured from now on uses the new RNG.

**Left for M2.3:** `Diagnostics` (tool-only counters) is still static; the engine still plays whole fights in one `Run()` (P4).

## P23. M2.3: the step engine

**Done (2026-11-20).** `Encounter` is now stepped (`Encounter.cs`, `Encounter.Steps.cs`, `Commands.cs`, `Events.cs` in `Ww.Blaze.Rules`).
- **API:** `Encounter.Create(seed, FightSetup)`; `CurrentActor` (the hero who waits, null when over), `IsOver`, `FightOutcome`, `TurnInfo` (speed left, actions used), `Apply(Command) -> CommandResult` (accepted with its events, or a `Refusal` and nothing changed), `BotCommand()` (the greedy bot's next command for the waiting hero), `Run()` (= apply bot commands until over; what the simulator and `DungeonRun` still call). `RecordEvents = true` records structured events; off by default (the reports run millions of fights, and recording does not change a single roll).
- **Commands:** `MoveCommand(path[, ShiftForPower])`, `UsePowerCommand(attackId, target | origin, mastery)`, `UseSurgeCommand`, `EndTurnCommand`. Creatures are named by their index in `Combatants`, powers by the attack id (class powers also by `PowerId`). The engine validates everything: path steps (adjacent, no corner cutting, rubble 2, enemies block, last square free, cost within the speed left), power shape (single target, Close burst, Close blast corner, Area centre, Spell Mastery) and works out who is hit; the order of the rolls is the order of the creatures.
- **Monsters and bosses** are played inside `Apply` by the same bot code as before; a boss's extra actions, the minor-action pass and the start-of-turn saves are unchanged. A stunned or dominated hero's turn is skipped automatically (`TurnSkipped`).
- **Events:** fight, round, turn started/ended/skipped, moved (path, cost, walk/shift/forced), power used, **attack rolled** (d20, bonus with every part: the attack, each aura by name, ally buff, passive, Blinded, Marked and a cap correction; defense with its parts; hit, nat 20, deflected), **damage** by component with resist and HP after, heals, surges, statuses applied and ended (with the save roll), ongoing, buffs, downed, triggered passives, fight ended.
- **Equivalence:** `tests/Ww.Blaze.Rules.Tests/golden/fights.txt` holds 2400 fights (all classes, races and auras, levels 2 to 30, bosses, final bosses, wind modes, partial HP, empty map) recorded from the single-loop engine of M2.2 (outcome, rounds, HP and square of every creature, surge pool, **final RNG state**). The stepped engine reproduces every line, with and without event recording. The 17 report flag sets compared against the M2.2 binary give byte-identical output. Speed: about 6 % slower on `--dungeon`.
- **Rules decided here, following dungeon-runs.md 12:** a surge in a fight is the **standard action**, once per hero per fight, needs a pool surge and a wound (`Hp < max`); the revive form only with `--windrevive`. In the experimental `--wind minor` mode the surge uses the **minor** action (so a hero with a minor-action power and a surge in one turn is not possible; no measured setup has both). Dazed: a hero either walks or attacks (a shift that belongs to a power is part of the attack). A walk that includes the shift before a power (`ShiftForPower`) must be followed by that power.
- **Not changed on purpose:** the bot's plan after Evasive Roll is not repeated for heroes (enemies with that passive are heroes' classes, so no hero ever faces one; if monsters get passives, the player simply sees the changed board and decides again). A player's `UseSurge` may be used at any HP below max; the 35 % threshold is the bot's own.

**Left for the next steps:** `PreviewMove` (reachable squares, cost, predecessor) and `PreviewPower` are M2.4 (`BattleMap.PathTo` and `StepCost` are the first pieces); reactions asked of the player are M2.5 (the engine still resolves Iron Counter and the passives itself); the dungeon runner (`DungeonRun`) still uses `Run()` and would use `Apply` only when the server needs it (M3).

## P24. M2.4: previews and legal actions

**Done (2026-11-21).** Read-only questions on the stepped `Encounter` (`Encounter.Preview.cs`, types in `Previews.cs`); none rolls a die or changes state.
- `PreviewMove(shiftForPower?)`: every square the current hero can reach with the speed left (plus the shift of a power), with the **cost** and the **predecessor** (`MoveTile`), and whether it can stop there (an ally's square can be walked through, not stopped on). `MovePreview.PathTo(square)` gives the squares for a `MoveCommand`. A dazed hero that attacked, or one that owes a power after a shift, gets budget 0. Built on the new `BattleMap.MoveField` (cost and predecessor in one walk; `PathTo` now uses it).
- `PreviewPower(attackId, mastery)`: usable now or why not, and for every way to aim it (`PowerOption`: a target, a blast corner or an area centre; a burst has one) the creatures it would touch with **line-of-sight flag, hit chance, damage (min and max, equal today: no dice), ongoing damage and statuses**. A target or origin without line of sight is listed but `Valid = false`. Area: every visible walkable square in range (49 centres for range 6 in a corner, at most 256 on a 16 x 16 field). Blast: every square of the right size that touches the hero (16 for a 3 x 3). Damage already includes the target's resist; reactions such as Perfect Parry are not previewed.
- `GetLegalActions()`: for each power whether it is usable and why not (`PowerUsed`, `ActionSpent`, `Dazed`, `NotAllowed`), the walk, the surge, Spell Mastery. `DoPower` and the previews share one check.
- `GetAuraZones()`: for each aura bearer the squares within the aura's radius (walls do not stop it, as the engine does it) and the creatures of the aura's side in it.
- `FightSetup.Layout` (`FightLayout`: a `BattleMap` and the starting squares) fixes the field for tests and for the combat rooms of M2.6; `BattleMap.FromRows` builds a field from text (`#` wall, `r` rubble).
- **Tests** (`PreviewTests`, 15): costs on a field with a wall and rubble worked out by hand (the corner-cutting rule, rubble 2, an enemy in the way, an ally), a ranged target behind a wall, melee reach, the 5 / 95 % limits, a burst with a hidden creature, an area on 49 centres, an area around a wall, the 16 blast squares and which of them hold which foe (3 and 5), used and spent powers, aura zones; and 25 whole fights in which every move and attack of the hero bot is checked against the preview (cost, who is hit, the hit chance the roll was made against). I could not open the canvas boards here, so the hand-computed cases follow the boards' rules (rubble, line of sight, blast square, area centres) rather than being read off their screenshots.

**Not covered, left for later:** the previews do not know about reactions asked of the player (M2.5); `PreviewPower` for a power that needs a pre-attack walk (Skirmish Shot) is the power from where the hero stands, the client previews the walk with `PreviewMove(shiftForPower)` first. The protocol records for these answers are M2.7.

## P25. M2.6: combat maps for play

**Done (2026-11-21).** The game already used the simulator's pool (`BattleMap.Pool`, 32 layouts per size, built once) and each layout precomputes its line-of-sight table, so that part needed no change; layouts now carry a `LayoutId` so a snapshot can name one.
- **Doors (D17):** every layout has four doors of 4 squares, one per side, centred (`BattleMap.Doors`, `Door`, `DoorSide`). The wall ring is outside the 16 × 16 field, so doors change neither playable squares nor line of sight; the client draws the ring (18 × 18).
- **Entry:** `FightSetup.Entry` (`Encounter.Entry`), West by default. Heroes start on the two squares deep next to that door, nearest the door's middle first; enemies in the far half, never on a hero's square. The west door gives exactly the old spawn squares and the same RNG use, so the golden fights and the class and dungeon reports are unchanged (no re-measure). Other doors are new play space, not measured: re-run the reports if the dungeon map starts using them (M3.1).
- **Design notes (read 2026-11-21):** the canvas builder notes on the combat boards agree with the engine (one reaction per round, surge 25 %, once per hero, no revive, bosses act twice). The notes sit at the right of each board under "FOR THE BUILDER"; they matter for M2.10 and M5.6, not for the engine.

## P26. M2.7: protocol for combat

**Done (2026-11-21).**
- **`Ww.Blaze.Protocol`** (references nothing): `ClientMessage` (hello, sandbox start, six commands, four queries) and `ServerMessage` (welcome, command result, refusal, query replies, `CombatSnapshot`, 21 events), each a record with `seq`; JSON is camelCase with a `type` discriminator, nulls left out, source-generated (`ProtocolJson`). Enums are strings on the wire. Client `seq` counts the client's messages; server `seq` counts every server message of the connection (replies carry `replyTo`).
- **`Ww.Blaze.Server`** (class library for now, M2.8 adds the web host): `Wire` maps engine to wire (`Event`, `Snapshot`, previews, `ToEngine` for commands, `Answer` for queries) and `CatalogBuilder` builds the catalog. It is the only project that sees both sides, as in the architecture.
- **Snapshot (combat):** map rows with doors and layout id, entry door, round, every unit (HP, statuses, ongoing, buffs, defenses, passives, counter and reaction state), initiative, actor, turn status, pending reaction, surges left, outcome, aura zones. It is the whole state: a reconnect needs no event replay.
- **Catalog:** dungeons, 44 monsters and 30 bosses (names and flavour from `ContentNames`, copied from names.md), 8 classes with passives and powers, races, statuses, passives. Descriptions are one line made from the content's numbers; `Version` is a hash of the catalog. Prose tips (what a status does in the player's words, the map key) stay in the client's string table (D16).
- **Engine additions:** `Combatant.StatusList/OngoingList/BuffList/ReactionSpent`, `Encounter.InitiativeOrder`.
- **Tests:** every message type has a sample (a test fails when a message is added without one), round-trips, and a whole fight is played through JSON; every engine event has a wire event.
- **Not done:** the JSON Schema and TypeScript generation and the committed-schema drift check of architecture 7.1 wait for the JS client (architecture step 5). Hero names are not in the catalog (units carry the name the engine gives).

## P27. M2.8: the server

**Done (2026-11-21).** `Ww.Blaze.Server` is now an ASP.NET Core project (`dotnet run --project src/Ww.Blaze.Server -- --urls http://localhost:5080 --dev`; `--reaction-timeout <seconds>`).
- **Endpoints:** `GET /health`, `POST /register` (random device token, `ISaveStore`, in memory until M3), `GET /catalog`, and `/ws`. The socket's first message must be `Hello` with a known token and protocol version within `HelloTimeout`; otherwise a `Refused` (`HelloExpected`, `HelloTimeout`, `BadToken`, `ProtocolVersion`) and the socket closes.
- **Session actor (`PlayerSession`):** one per player, one queue, one loop, so the engine needs no locks. The queue takes client messages, a new socket, a socket that went away and the reaction timeout. The fight belongs to the player, not the socket: a dropped connection or a takeover finds it where it was (snapshot on connect).
- **Takeover:** a second `Hello` with the same token closes the old socket (policy violation, "Another connection took over"); the server `seq` starts again at 1 with each connection.
- **Reaction timeout (decided 2026-11-21):** when a prompt is pending a timer starts (`ServerOptions.ReactionTimeout`, 30 s); on expiry the actor applies `DeclineCommand`, and the usual `ReactionAnswered(taken: false)` and the events that follow go out. A stale timer (answered, or another fight) is ignored by prompt id and fight generation. It runs with no socket connected too.
- **Sandbox (D12):** `StartSandboxEncounter(level, preset, roomSeed, entry)` works only with `--dev` (`NotAvailable` otherwise); presets `default` (duelist, assassin, sorcerer, cleric), `duo`, `solo`; three monsters; reactions asked. The reply is the snapshot (it holds everything the start produced); events follow it.
- **Messages in a fight:** commands get `CommandResult` then their events; queries get their reply; no fight gives `Refused NoFight`; unreadable JSON gives `Refused BadMessage` and the socket stays open; a message over 64 KB closes it.
- **Note:** cancelling a pending socket receive aborts the socket in .NET, so the Hello timeout races the read rather than cancelling it.
- **Tests (`Ww.Blaze.Server.Tests`, 8):** real host on a free port and real sockets: register and health, connect and sandbox snapshot, turned-away connections, development-only sandbox and bad input, a whole fight over the socket with gap-free sequence numbers, timeout to Decline, takeover, reconnect after a drop.
- **Not done:** SQLite and the world save (M3), a lease for several server processes (one process for now), a real-time cap on messages per second.

## P28. M2.9: Client.Core

**Done (2026-11-21).** New project `Ww.Blaze.Client.Core` (references `Protocol` only, no UI types).
- **`GameClient`:** registers for a device token when the `ITokenStore` has none (`FileTokenStore` in local app data, `MemoryTokenStore` for tests), opens `/ws`, says Hello. `RequestAsync` sends a message and awaits its reply by `replyTo`; `CommandAsync` turns a refusal into a not-ok result. `ReconnectAsync` is a new Hello with the same token (fresh snapshot, nothing replayed). Events: `Disconnected(reason)` (takeover shows up here), `Unsolicited` (a refusal that answers nothing). `Desynced` turns true when a server message number is skipped.
- **Ordering rule:** the socket keeps order and the server numbers every message, so when any reply arrives every event sent before it is already queued. After a reply, pump the player and the mirror is current. A snapshot arrives after the Welcome: flush with a query before reading state.
- **`EventPlayer`:** the queue between socket and screen. `Step()` applies one event (`Playing` fires before, `Played` after, `Reset` on a snapshot), so the screen animates and the state moves on afterwards; `Pump()` applies all (headless, fast-forward). A snapshot drops what was queued before it.
- **`CombatState`:** the mirror: map, round, units (position, HP, alive, statuses, ongoing, buffs), actor, pending prompt, surges left, outcome, auras; set by a snapshot and moved on by events. It holds no rules. `Turn` (speed left, actions used) comes from snapshots only and is cleared by events: ask legal actions for the live answer. Events that change nothing the mirror keeps (attack rolls, power used, triggers) are for animation and log.
- **`HeadlessPlayer`:** plays with random legal commands from legal-actions and preview answers (moves by walking the preview's `from` chain), answers prompts at random. A refusal counts as a finding.
- **Tests (`Ww.Blaze.Client.Core.Tests`, 7), real server:** six fights of different size and level are played to the end with zero refusals, no gaps, moves, powers and reactions all exercised; the mirror (positions, HP, alive, statuses, ongoing kinds, round, actor, prompt, surges) equals a fresh snapshot at twelve stages; reconnect and token reuse; bad token error; takeover reported; player one-at-a-time and snapshot supersede; token file.
- **Not done:** automatic reconnect with backoff (the screen decides in M2.10 what to show); the mirror does not track buff expiry (no event for it: a snapshot corrects it).

## P29. M2.10: the live combat screen

**Built (2026-11-21); acceptance (the user plays a sandbox fight to a win and to a loss) is pending.**

**Run it:** two terminals.
- Server: `dotnet run --project src/Ww.Blaze.Server -- --urls http://localhost:5080 --dev`
- Client: `dotnet run --project src/Ww.Blaze.Client.Avalonia -- --server=http://localhost:5080` (also `--level=5`, `--preset=default|duo|solo`, `--playback=150` ms between events). Without `--server` the M1 mock screens show as before.
- Keys: 1-6 powers, M move, E end turn, A aura toggle, Enter confirm, Esc cancel. The device token is kept in local app data; a server restart forgets it and the client registers again (the world is lost, as designed for now).

**What is there**
- **`CombatPresenter`** (`Live/`): turns `Client.Core`'s mirror into the existing plain models and the player's clicks into commands. State machine `Idle → Move → Target(power) → PlaceArea(power)`. Previews (reach, planned path, who an attack would hit with chance and damage) come from the server's answers; hovering a square only looks into the answer already received. After each command it asks the legal actions (which flushes the events), plays the events one at a time (`Playback`) and shows the new turn.
- **Controls stayed**, with input added through `ICombatActions`: grid squares (press, hover), turn bar buttons, Confirm / Cancel, the reaction prompt's Use / Pass (the prompt is the ReactionPrompt board as built before), and a small won / lost overlay with "New fight" (until the result screens of M3). Rail and top bar are replaced as the fight goes on (`AppShell.SetRail/SetTopBar`).
- **Turn bar** from legal actions (chips, up to six power slots, surge); **log** from events (8 rows of the round, dice in the tip, parts in the detail); **rail** from the snapshot and events (HP, statuses); **reaction prompt** from the pending reaction; **auras** from the aura query.
- **Sandbox presets** now carry races (`class:race:aura side`) so auras exist.

**Found and fixed on the way**
- The mirror test (events against a snapshot) found a silent HP change: Riposte hurt the attacker with no event. It now emits `DamageDealt` (`Combatant.TakeDamageNoted`).
- A server shutdown deadlocked a UI thread (blocking `GetResult` in a stop callback); the sessions now stop in a hosted service.
- A stored token the server does not know is now replaced by a new registration (`GameClient.ReregisterOnBadToken`).

**Limits and open points**
- Blast shapes: the preview gives who is hit, not the squares, so a blast shows the affected creatures' squares only; bursts and areas show the radius square around the origin.
- The aura toggle has no button (no design): key A only. The Entrance label is drawn at the west door regardless of the entry side.
- Names are the engine's placeholders (`Dwarf Duelist L5`) cleaned up for display; rail shows the class word with the race line. Real names come with M5.7. Monster attacks have no catalog names (log shows "Basic Ranged").
- The reaction timeout (30 s) is not shown as a countdown; the prompt just disappears when the server declines for the player.
- Surge button shows the pool; a hero's own surge-used state is not mirrored from events.
- Tests: `LiveCombatTests` (7, real server, headless Avalonia, clicks like a person: a fight played to a win, a defeat, a prompt answered, move and aim previews, auras, keys). Renders land in `renders/live-*.png` of the test output.

**M2.10 test round 1 (2026-11-21), after the first play-through.**
- **Tooltip stuck after a click:** a click now ends the tip, and the tip stays away until the pointer moves a little (the live screen rebuilds under a resting pointer, which showed the tip again). A control that leaves the screen also ends its tip.
- **Move still enabled after walking and attacking:** the Move chip is struck out and the Move button goes dim (and does nothing) when no speed is left, or when the hero has walked and the standard action is used. Walking part of the speed and not attacking still allows more walking (the engine's rule).
- **Turn order bar (new design, CombatIlluminated):** read from the canvas. New layout: turn order bar on top (Round N, creatures in order with chevrons, Hero / Creature legend, tip and details), field and panels in the middle, turn bar at the bottom (full width). Tokens: chamfered 52 px, hero letter or skull, ember ring and glow for the one acting, dimmed with a check once acted, cyan shield or red chevron badge. Built as `BzInitiativeBar`; the mock screen shows the canvas's sample. The snapshot now carries `turnOwner` (whose turn it is, any creature) and the mirror tracks it from turn events. Margins and spacings were tightened by a few pixels so the whole screen fits the 836 px host (a test checks it).
- **Not done from the design:** a boss appears twice in the turn order (it acts twice); the engine's order lists a creature once, and the protocol does not say who is a boss. Planned in M3.4 (first boss fights).
- **Open rule (from the first play-through):** the standard action should be usable to move a second time. Not in the engine; decision and implementation are noted under M2.11 in plan.md.

## P30. M2 review (M2.11)

**Goal of M2:** one fight, played by the player, decided by the server, in the real client over a real socket, from a development-only sandbox command.

**Delivered (all in the repo, 190 tests):** `Rules` and `Content` cut out of the simulator (golden fights unchanged); deterministic saveable RNG and per-session `RulesConfig`; step engine (commands in, events out) with previews, legal actions, and reactions asked of the player (engine pauses mid-action); 16 × 16 rooms with four doors; protocol with source-generated JSON and a generated catalog; ASP.NET Core server (token, one session actor per player, takeover, reaction timeout to Decline, dev-only sandbox); `Client.Core` (socket client, mirrored state, event player, headless player); live combat screen with the new turn order bar.

**End-to-end checks (headless client, real server, real sockets):**
- 90 random fights over levels 1-30 and three presets end with zero refused commands, no message gaps, both wins and losses.
- The same room seed and the same choices give the same fight (compared by every unit's HP and square, round, outcome).
- A fight goes on to the end after a dropped and remade connection; a takeover shows the fight where it was.
- Every query and command kind is answered; the mirror equals a fresh snapshot at twelve points of a fight.
- The live screen (headless Avalonia, clicks like a person) plays a fight to a win and to a defeat and answers prompts.

**Found by those checks and fixed:** Riposte hurt silently (no event); a server shutdown could deadlock a UI thread; a stale device token blocked the client; tip stuck after a click; Move left enabled after walk and attack; the turn order bar of the new design was missing.

**Balance surprises:** none from the engine (simulator numbers and golden fights unchanged by M2). Random play wins and loses, as expected, which says nothing about balance. The other three doors (north, east, south) are unmeasured; M3.1 decides if it uses them.

**Carried to later steps (each is in the plan or in problems.md):**
- Standard action as a second move: open rule, decision wanted now (see below).
- Boss twice in the turn order: M3.4.
- Aura toggle has no button; blast shapes show affected creatures only; Entrance label fixed at the west; no reaction countdown; placeholder names (M5.7); monster attack names; a hero's surge-used state is not mirrored.
- JSON Schema and TypeScript generation with a drift check: with the JS client (architecture step 5).
- SQLite and the world save: M3.3. One server process only (no lease).

**Still needed to close M2:** you play a few fights by hand (a win and a loss at least) and say what feels wrong; and the second-move rule is decided (yes: engine command, legal actions, turn bar, balance re-run; or no: record it as a rule of the game).
- **Second move built (2026-11-21, user: yes).** Engine: `MoveCommand.Dash` spends the standard action for a whole speed more (once per turn; refused after an attack or surge: `ActionSpent`; a dazed hero cannot dash after a move); `PreviewMove(dash: true)` and `LegalActions.CanDash`; the move event's kind is `dash`. Protocol: `MoveCmd.Dash`, `PreviewMoveQuery.Dash`, `LegalActionsReply.CanDash`. UI: the Move button stays on while a dash is possible; squares only a dash reaches are gold; the planned path says "N squares, uses Standard"; the Move chip is struck out when the plain walk is spent. Headless player dashes at random. Rules: rules.md 2.0. Balance: bots never dash, so simulator numbers and golden fights are unchanged (all 62 rules tests pass). Found on the way: the mirror kept statuses of a downed creature that the server's snapshot lists as none; fixed.

## P31. Canvas 1795283415-ab6d against the app (2026-11-21)

Tokens and frame geometry (`DSUsage`, `DSFrames`, `DSKit`) are unchanged since 1795201558-2a89. Applied (design and kit agree): the initiative strip is a Level 1 frame
(padding 8 x 18), the turn bar sits in a Level 2 frame (1264 x 78) and its move, power and end-turn buttons are cut-corner squares, the map key moved to the right column
under the log (as on `CombatIlluminated`, which also frees the height the taller turn bar needs).

**Kit versus screens, not applied until decided:**
1. `ReactionPrompt` is a Level 2 frame in **cyan** (a fifth frame colour; the kit has Normal, Current, Locked, Danger) with 50 px buttons (kit: 42). The app still draws it as a plain bordered box.
2. `TurnBar` parts outside the kit: 34 px icon-only action chips (radius 3), a square active-hero token (radius 4, the kit portrait is cut-corner), a surge button with radius 4 and a double inset line. The app has pill chips with labels and a round-cornered surge button.
3. Party rail: `PartyRail` (shared) shows aura line, 10 px ember/gold HP bar, diamond Wound pips and a surge-pool footer in Combat; the screens show status row, kit HP bar, drop pips and a "Round" footer. The app follows the screens and the kit.

**Resolved 2026-11-21 (decision: follow the kit, update the boards).** App: reaction prompt is a Level 2 Current frame with kit buttons (Pass secondary, Use primary, 42 px); turn bar chips are kit text chips, the surge button a kit cut-corner button, the active hero a kit portrait. Boards republished as 1795284677-c646: `ReactionPrompt` (ember instead of cyan, 42 px buttons), `TurnBar` (same three changes), `PartyRail` (drop pips, kit HP bar, no aura line, "Round" footer in combat). Not added to `PartyRail`: the status row the screens show.

## P32. M3.1 level generator

**Done (2026-11-21).** `src/Ww.Blaze.Rules/LevelMap.cs`: `LevelMap` (rooms on the 10 × 8 tile grid, links, `DoorTowards`, `FewestFightsToBoss`) and `LevelGenerator.Generate(cfg, partySize, rng)`.
`DungeonFactory.FightRoom` and `BossRoom` are new public helpers; `Level()` (the simulator's list of rooms) draws the same random numbers as before, so the reports are unchanged.
- **Layout:** a self-avoiding walk from the west edge, east-biased, of start + `BossDoorAfter` (6) fight rooms + boss; the other fight rooms hang off any room as side rooms; 0-2 extra passages are added only where the fewest fights start to boss stays at 6 or more. `cfg.Rooms` (clamped 6-12) is the number of fight rooms, start and boss are extra.
- **Mix:** easy : normal : hard = 3 : 2 : 1 over the fight rooms (10 rooms: 5, 3, 2; 12: 6, 4, 2), shuffled. Ids: `start`, `boss`, `r1`... in layout order.
- **Doors:** the door of a room sits on the side that faces the linked room (west/east/north/south from the tile offset); the two doors of a link are opposite. The entry door of a fight (`FightSetup.Entry`) is the side the party came in by (M3.2).
- **Tests:** `LevelGeneratorTests` (path rule over 2000 seeds, counts, no overlap, reachability, matching doors, mix, determinism); `GeneratedLevelTests` renders three levels in the M1.11 control (`generated-level-1..3.png` in test renders).
- **Carried:** no halls (junction tiles) are generated, the map control still supports them. Levels bunch into about 4-5 columns of the 10; spreading them wider is cosmetic and left for later. Fog and the visited list are M3.4.

## P33. M3.2 dungeon state machine

**Done (2026-11-21).** `src/Ww.Blaze.Rules/DungeonState.cs` (state, commands, refusals), `DungeonBot.cs` (plays a level with a `DungeonPolicy` through the commands). `DungeonRun.Play` stays for the simulator.
- **Flow:** `DungeonState.Start(party, cfg, seed)` makes the level from the seed and plays the fights from the same random stream. Phase `Map`: `MoveToRoom(id)` (a neighbouring room; a cleared room or the start is free, an uncleared fight room starts an `Encounter` entered by the door that faces the room the party came from, the boss needs `BossDoorAfter` cleared rooms), `SpendSurge(hero?)` (free surge first, then the pool; heals `ceil(25 % × max HP)`, revives a downed hero; refused for a full hero), `LeaveLevel`. Phase `Fight`: commands go through `ApplyFight`; when the fight ends the state settles it. Phase `Over`: `Result` (a `RunResult`), `KeptLoot`.
- **Settling:** a hero who dropped gains one Wound (cap 3, max HP −10 % of base each, current HP clamped to the new max); the pool is what the fight's `SurgeBudget` has left; a won room pays its cost and gives the free surge (one per fight, lost when the next fight room is entered); a won boss pays 3 × (final boss 5 ×) its cost and completes the level; a lost fight ends it (`WipedInRoom`, `WipedAtBoss`); nobody standing with no surge left ends it (`Exhausted`). Leaving or failing keeps half the loot (dungeon-runs.md 11.3); `EndState.Left` is new.
- **Reactions and events:** `HeroReactions` (default Automatic) and `RecordFightEvents` are set on the state before the first move; the server (M3.4) sets Ask and records events.
- **Check:** completion rate of the bot through the state machine against `DungeonRun.Play` (level 10 clear 6, level 10 clear 8, level 20 clear 6; 250 runs each, fixed seeds) agrees within 9 points, which is about 3 σ of the sampling noise; this is a sanity check, not a re-baseline. The difference to expect: laid-out rooms (8-12 fights in a graph, entry doors on any side) against the simulator's list.
- **Open:** essence is not modelled (the simulator has loot only; M4.4/M4.7 bring it, and it follows the loot rule then). The bot walks to the nearest uncleared room, so it may cross cleared rooms; a human may do anything the commands allow. Saving and resuming a `DungeonState` (RNG state, hp, wounds, cleared rooms) is M3.3.

## P34. M3.3 persistence

**Done (2026-11-21).**
- **Store:** `ISaveStore` now also holds the world save and the combat logs (`LoadWorld`, `SaveWorld`, `AddCombatLog`, `CombatLogs`). `SqliteSaveStore` (Microsoft.Data.Sqlite 11.0.0, one file, WAL) has tables `players` (token stored as a SHA-256 hash), `worlds` (one JSON row per player, replaced in one transaction) and `combat_logs`. `MemorySaveStore` keeps the same behaviour in memory. The server uses SQLite when started with `--save-file <path>` (`ServerOptions.SaveFile`); without it saves are lost on stop.
- **Save content:** `WorldSave` = schema version, content version (the catalog hash), mode (`dungeon`), the choices (`PartySpec`: class entries and distribution; `LevelSpec`: level, rooms, final boss) and the run's `DungeonCheckpoint` (seed, random state, room, pool, free surge, HP, Wounds, who is out, cleared rooms, figures, version). Hero numbers and the level are rebuilt from the choices and the seed, not saved. Other modes (town, stash, gear) join in M4.
- **Checkpoints:** `DungeonState.Checkpoint` is updated at the start, after every command between fights (free move, surge), at the end of each fight and at the end of the level, not when a fight starts; a crash in a fight resumes before the fight and replays it from the saved random state. `DungeonSaves.Checkpoint` writes it when its version is newer than the stored one; `Resume` rebuilds the run. A restored run keeps counting versions from the saved one.
- **Combat logs:** `DungeonState.LastFight` holds the finished fight; `DungeonSaves.LogOf` makes the entry (wire events as JSON lines, seed, room, outcome, rounds, content version). The state must be started with `RecordFightEvents`.
- **Migrations:** `SaveMigrations(current, steps)`: step *n* turns a version-*n* save (raw JSON) into version *n + 1*; a save from a newer version, or one with a missing step, is refused. The registry is empty at version 1; the test registers a rename step.
- **Tests:** store round trips and restart (tokens, world, logs), checkpoint versions, migration, restoring a checkpoint gives the same map and state, and the "kill the server" test: a level is crashed in a fight after 2, 4 and 5 cleared rooms, a new store opens the same file, the run resumes and ends with the same result, HP, Wounds and pool as the uninterrupted run of the same seed.
- **Open for M3.4:** the session actor does not yet drive a `DungeonState` or call `Checkpoint` and `LogOf` (there are no dungeon messages yet); a reconnect then calls `Resume`. Combat logs are never pruned. A content-version change on load is not acted on (the save is rebuilt from choices; the hook is for renamed ids). No concurrent-writer test; one session actor writes per player.

## P35. M3.4 protocol and server modes for the dungeon

**Done (2026-11-21).**
- **Rename:** the Rules checkpoint record is now `DungeonCheckpoint` (it was `DungeonSnapshot`, which clashed with the new protocol message). It also holds the visited rooms now (older checkpoints without them fall back to the cleared rooms).
- **Client to server:** `StartSandboxLevel(level, preset, seed, rooms, finalBoss)` (development only, replaces whatever the player was doing; `StartSandboxEncounter` stays for single fights), `MoveToRoomCmd(roomId)`, `EnterBossCmd` (the boss room is refused by `MoveToRoomCmd` with detail `UseEnterBoss`, so the client can show the gate warning of M3.6 first), `SpendSurgesCmd(heroes)` (one surge per entry, free surge first; empty = lowest HP fraction; stops at the first refusal and keeps what was done), `LeaveLevelCmd`, `ContinueCmd`.
- **Server to client:** `DungeonSnapshot` (phase `map` or `result`, level, final-boss flag, the map as the player may see it, the room the party is in, pool and free surge, loot and loot at stake, rooms cleared and boss door, heroes with HP, max HP and Wounds, the level result when over). Commands are answered by `CommandResult`, then a fresh `DungeonSnapshot` (or a `CombatSnapshot` when a fight starts).
- **Fog by omission:** a room is sent only if the party has been in it or it is next to one it has been in; a room only seen has no kind; a link is sent only if both rooms are shown and one is visited; nothing about the monsters of a room is sent. `CanEnter` marks the rooms next door (the boss room only with the door open). Test: a bot plays six levels and at every decision the JSON holds nothing that is not allowed.
- **Modes (`Welcome.Mode`):** `menu`, `dungeon`, `combat`, `result`. A fight of the level is played through `DungeonState.ApplyFight`; when it ends the session writes the checkpoint and the combat log, and the fight view stays until the player sends `ContinueCmd` (then the map, or the result). `ContinueCmd` on the result stores the menu mode and clears the run. A new connection (takeover or reconnect) gets the current screen's snapshot.
- **Persistence in the session:** the session saves a checkpoint after each dungeon command and fight, and on connect with no run in memory it resumes the stored one. Test over real sockets: the server is stopped in the middle of a fight, started again on the same SQLite file, the same token connects and gets mode `dungeon` and the same map, pool and heroes as before the fight.
- **Boss twice:** `UnitDto.Actions` (a boss: 2). `UnitState.Actions` in Client.Core; the initiative bar of the live combat screen draws a creature as many times as it has actions. Covered on the wire (a boss unit has 2, the rest 1); the presenter's change is not covered by a test, because sandbox fights have no boss. M3.5 should look at it in a level fight.
- **Client.Core:** `GameClient.Dungeon` and `DungeonChanged` carry the latest dungeon snapshot (M3.5 builds the screen on them).
- **Not done / open:** essence is not in the snapshot (not modelled in Rules). A hero's name in the dungeon snapshot is the generic definition name. Tests cannot win a fight over the socket without a bot on the client side; wins are covered in Rules, a full level over the socket is M3.8. Dungeon commands do not time out (only reactions do).

## P36. M3.5 live Dungeon screen

**Built (2026-11-21), canvas not re-read (the screen is the M1.11 one made live).**
- **Try it:** `dotnet run --project src/Ww.Blaze.Server -- --urls http://localhost:5080 --dev --save-file blaze.db`, then `dotnet run --project src/Ww.Blaze.Client.Avalonia -- --server=http://localhost:5080 --level=5 --preset=default --rooms=10`. With a server the client now plays a whole sandbox level; `--mode=fight` keeps the single sandbox fights of M2. Close and reopen the client: the level is picked up on the map; stop the server and start it again with the same `--save-file`: the level is back at its last checkpoint.
- **Parts:** `DungeonPresenter` (snapshot to `DungeonScreenModel`, clicks to commands, notices for refusals), `LiveDungeonView`, `LiveGameView` (shows the Dungeon or the Combat view as `GameClient.Screen` says; `GameClient.Screen`, `ScreenChanged` and `FlushAsync` are new), `IDungeonActions`. `CombatPresenter` got `LevelMode` (the result overlay's button is Continue and sends `ContinueCmd`) and `AttachAsync`.
- **Screen:** the map is the M1.11 control with a click on rooms (`RoomClicked`) and a dashed ember frame on the rooms the party can enter now; W, A, S, D (or arrows) walk to the room in that direction. Right column: surge pool (with the free surge of the last fight), boss door progress, "you are here", the legend; Spend surges opens a hero picker in place of the legend (Heal or Revive per hero, disabled with a tip when full HP, out, or no surge); Leave level asks twice and shows the loot at stake; a refusal shows as a notice under the buttons. Rail: the heroes with HP and Wounds, footer "Surge pool" (`n + 1 free`). Top bar: breadcrumb and the Loot counter.
- **Level-over panel:** a plain panel over the map ("Level cleared", "You left the level", "The party fell", rooms cleared, loot kept, Wounds gained) with one button that sends Continue and starts a new sandbox level. The real `LevelResultIlluminated` and `LevelFailedIlluminated` are M3.7.
- **Boss room:** the player clicks a room; if the server answers `UseEnterBoss` the presenter sends `EnterBossCmd` straight away. M3.6 puts the gate-boss warning between the two for final bosses.
- **Known gaps:** a door that stays shut (boss, fewer than 6 rooms cleared) is a seen room that is not enterable, which tells the player it is the boss; accepted. The legend text is still the mock's, with the "6 rooms" hard-coded in one row. The map panel shows no seed (the client does not know it). Hero names are the engine's generic ones, as in combat (M5.7). Essence is not shown (not modelled). No animation when walking between rooms.
- **Tests (`LiveDungeonTests`, real server, headless):** the level opens with the start room and its neighbours only; a click starts the fight, the fight's Continue returns to the map with the room cleared and loot counted; a whole level is walked with fights, surge picker use and a result; Leave level needs two clicks and a new level starts from the result; W, A, S, D; a second window of the same player picks the level up. Renders: `live-dungeon-start.png`, `live-dungeon-fight.png`, `live-dungeon-after-fight.png`, `live-dungeon-result.png` (test output, not committed).
- **Pending:** the user plays a level (M3.5 "done when"). Not compared with the canvas board again: the layout is the M1.11 screen with the picker and panel added.

## P37. M3.6 gate boss warning

**Done (2026-11-21), built against canvas 1795285128-4b94 (`GateBossIlluminated` and its note), compared by look with the board's markup; no export of the board was looked at.**
- **Server decides:** the warning is not only a client habit. On a final-boss level (`LevelSpec.FinalBoss`; sandbox flag, real levels will set it for levels 10, 14, 19, 24, 30 with `ContentIds.HasFinalBoss`) `EnterBossCmd` is refused with `BossWarning` until it carries `Confirmed: true`. `MoveToRoomCmd` into the boss room is still refused with detail `UseEnterBoss`. `BossWarningQuery` is answered only on the map next to an open boss door on a final-boss level (otherwise `Refused NoBossWarning`); `BossWarningReply` carries the dungeon and boss names (names.md via `ContentNames`), actions per turn, immunity to Stunned and Dominated, whether it has a second area attack, and the reward factor. The party's HP, Wounds and surges come from the dungeon snapshot. A level boss is entered at once.
- **Screen:** `BzGateBoss`: Level 3 frame in the Danger state over the dimmed Dungeon screen, red eyebrow "Final boss of {dungeon}", title "{boss} waits" with a 96 px red placeholder portrait (the note says the portrait is a placeholder), a red rule with a diamond, the warning line, three Level 1 facts (Acts, Cannot be, Reward) with tips (tip after 0.15 s, details after 2.5 s), the strip "Party HP {sum} of {max} / Wounds / Surges left", and the buttons Spend surges first (secondary), Leave the level (ghost, two clicks), Enter the boss room (the one primary). Esc closes it; while it is open the map takes no keys. `DungeonPresenter` opens it when the server answers `BossWarning`.
- **Differences from the board:** the board's fact texts name the Ember Warden; the app uses the name table and generic tips from the rules ("It attacks twice every turn", "Control will not hold it", "The best loot of the dungeon", "Paid only if the boss falls"). The dim scrim is a plain 82 % overlay; the Level 3 Danger frame is the existing `BzFrame` (checked by the `DSFrames` match in M1.4, not against this board's glow). Leave the level takes two clicks (the board shows one button), because it throws away half the loot.
- **Try it:** `--final=true` on the client gives the sandbox level a final boss (`--level=10` for the real name "Hadrec, the Barrow King"). Clear six rooms, step next to the "?" that is the boss and click it.
- **Boss twice on the bar (carried from M2.10): done.** A real boss fight over the socket has `Actions` 2 on the boss and 1 on everything else, and the initiative bar draws two tokens for it (test `The_gate_warning_opens_before_a_final_boss...`).
- **Tests:** server (socket): the three paths (final boss needs the warning, level boss does not, no answer elsewhere) with a saved level placed at the boss door by the bot; client (headless, real server): the overlay model and texts, the control (Level 3 Danger, three 250 px Level 1 frames, one primary), Esc, Enter starting the fight with the boss twice on the bar, Spend surges first opening the picker, Leave in two clicks, a level boss with no warning. Renders: `gate-boss.png`, `gate-boss-fight.png`.
- **Fix found on the way:** `GameClient` did not complete requests answered by `BossWarningReply` (they timed out after 30 s); it does now. Any new reply type needs a line in `Dispatch`.
- **Open:** the real final-boss levels are not generated yet (only the sandbox flag); M4's campaign sets it. The "Cinder Vault" and "Ember Warden" names on the board are the canvas's made-up ones.

## P38. M3.7 level result screens

**Done (2026-11-21), built against canvas 1795285128-4b94 (`LevelResultIlluminated`, `LevelFailedIlluminated` and their notes), compared by look with the boards' markup; no board export was looked at.**
- **Layout (as the boards):** top bar ("{dungeon} / Level result", Loot counter, Menu) over one centred Level 3 frame (1100 wide; gold when cleared, the Danger state when the party fell) with the title (46 px), an italic subtitle, a rule, two Level 2 panels (Rewards 470, Wounds 510) and a Level 1 next-step bar (1034). Hero rows are Level 1: a gold row (Normal) for a hero with a new Wound, a dim one (Locked) for the rest. The result has no party rail: `AppShell.SetRailVisible`.
- **Live numbers (dungeon snapshot):** loot from the cleared rooms and the boss reward (3 or 5 times a room, with the tip from the board), loot gained or kept (half when the party fell or left), per-hero new Wounds (`HeroStateDto.NewWounds`; "at the limit" at the cap), the cure estimate (party Wounds times the cure price, plus the visit fee: `LevelResultDto.CureCost`, `VisitFee`), the dungeon and "level n of m" (`ContentIds`), the kind of room the party fell in. New in Rules: `DungeonState.NewWounds`, `BossLoot`, `LastFightRoom`, `VisitFee`; they are part of the checkpoint (`StartWounds`, `BossLoot`, `LastFightRoom`).
- **Cleared / failed / left:** cleared: "Level n cleared" (final boss: "{dungeon} cleared"), rows Loot from n rooms, Boss reward (tip), Loot gained. Failed: "The party fell", subtitle "{room}, {dungeon} level n of m.", rows Loot from n rooms (tip: half is kept), Kept. A level the party left has no board: it uses the cleared layout in gold, titled "You left the level", with the failed rows.
- **Next step (interim, plan M3.7 and P11):** cleared: Back to the sandbox (secondary) and Next level (primary, a new sandbox level at level + 1 with the same party; "That was the last level" after 30); failed or left: Back to the sandbox as the one primary. The boards' Go to town, Level up the party and Return to town wait for M4 and M5; the board's "The Hollow Mine opens on the world map" text is not used.
- **Final bosses in the sandbox:** `StartSandboxLevel` now gives levels 10, 14, 19, 24 and 30 their final boss whatever the flag says (`ContentIds.HasFinalBoss`), so walking up the levels meets the gate warning at the right levels; the `--final=true` client option still forces one on any level.
- **Replaced:** the plain "level over" panel of M3.5 (`LevelOverModel`, its overlay in the Dungeon screen) is gone; `LiveResultView` shows the result and `LiveGameView` swaps it in for `ClientScreen.Result`.
- **Differences from the boards / gaps:** no Essence rows or counter (essence is not modelled in Rules: the simulator has loot only; it joins with M4.4 and follows the same half rule); the top bar's Loot counter shows what this run keeps, not a stash total (no stash before M4); the Wounds footnote and tips are the boards' text; the portraits are the kit's placeholder bust in the hero's tint; no hover tip on the Wounds rows.
- **Tests:** Rules (new Wounds, boss loot, last fight room and the checkpoint round trip), server socket (result fields, final-boss levels), client headless against the real server (a failed level: Danger frame, gold rows equal heroes with new Wounds, one primary, no rail, back to the map with the rail; a cleared level: loot split, Boss reward tip, secondary and primary, Next level starts level 11; a cleared final boss level: named after the dungeon). Renders: `level-failed.png`, `level-cleared.png`, `level-cleared-final.png`.
- **Pending:** the user looks at both screens in the running app (M3.8 is the review).

## P39. M3 review (M3.8)

**Delivered (2026-11-21).** A whole dungeon level can be played against the real server: the level generator (M3.1), the stepped level state and its bot (M3.2), SQLite saves with checkpoints, combat logs and a migration hook (M3.3), the dungeon protocol and the menu / dungeon / combat / result modes with fog by omission (M3.4), the live Dungeon screen (M3.5), the gate-boss warning (M3.6) and the two level result screens (M3.7). `dotnet test`: 246 tests pass (Rules 82, Client.Avalonia 112, Server 28, Client.Core 15, Protocol 9).
- **How to play it:** server `dotnet run --project src/Ww.Blaze.Server -- --urls http://localhost:5080 --dev --save-file blaze.db`, client `dotnet run --project src/Ww.Blaze.Client.Avalonia -- --server=http://localhost:5080 --level=5 --preset=default --rooms=10` (see P36). `--level=10` ends in a final boss and shows the gate warning; the result screens come after the boss or after Leave level. Stop the server mid-level and start it again with the same `--save-file`: the level comes back on the map.
- **End-to-end (`HeadlessLevelPlayer`, `LevelEndToEndTests`):** a client with no screen plays levels over the socket the way a careful player does: it sees only the snapshot's map, explores until the boss door has opened, heals the weakest hero between fights (everybody before the boss), goes to the boss, confirms the gate warning, and fights with a greedy policy that asks the server for previews. Tests: six levels at level 5 with no refusal, no message gap, one combat log per fight, the menu mode stored after the result, loot kept on completion; final-boss levels reach the warning and go through it; a server stopped and started again in the middle of a level (SQLite file, same token): the bot gets its level back on the map and finishes it.
- **Measured (one-off run, not a test; default party duelist, assassin, sorcerer, cleric, 10 rooms, 40 levels per row, the bot above):** level 5: 40 of 40 completed; level 8: 40 of 40; level 10 (final boss): 36 of 40 (all four losses at the boss); level 15: 40 of 40. About 7 fights per level (six rooms and the boss).
- **Finding, balance (not acted on):** the design target for a careful player is about 90 % on the short route (dungeon-runs.md 6) and 50 to 60 % at a final boss, measured with the generic simulator party. The sandbox party with class powers and races, played by this bot, clears the level boss 100 % and the final boss 90 %: easier than the targets. Reasons to check before changing anything: the greedy policy uses the best power every turn and the whole surge pool before the boss, the class powers are not in the simulator's party, and 40 levels per row is a small sample. Run the class and dungeon reports again with the real class powers in M4 or M5 (balance pass), and treat the bot as a regression tool, not a calibration.
- **Findings, bugs found by the bot or by writing the tests (all fixed):** `GameClient` did not complete requests answered by a new reply type (found in M3.6; each new reply needs a line in `Dispatch`); a closed door (a shut boss door) is visible as a room next to the party that is not enterable, but every far room is not enterable either, so the Dungeon screen said "this door will not open yet" for far rooms too: the notice now looks at whether the room is next door (`DungeonPresenter.ClosedNotice`, tested); the headless client must flush after connecting before deciding whether the server has a level (otherwise it would start a new level over a stored one).
- **Carried, M4 and later:** essence is not modelled (no rows or counter on the result, none in the snapshot); a stash and the real Loot counter (M4); Go to town, Level up the party and Return to town on the result (M4, M5); the real final-boss levels come from the campaign (M4.1), today only the sandbox rule (levels 10, 14, 19, 24, 30); town visit fee and cure price are shown as estimates only; hero names are the engine's generic ones (M5.7); the Dungeon legend text is still the mock's; combat logs are not pruned and `SaveMigrations` is empty at version 1; a content-version change on load is recorded but not acted on; dungeon commands have no timeout (only reactions do); a fight in progress is lost on a server restart by design (the level resumes before it). The shut boss door tells the player which room the boss is in (accepted, P36).
- **Not checked:** the user has not played a level; the screens were compared by look with the boards, not by exports (P36, P37, P38); no pass at window sizes other than 1600 × 900 for the new screens.
- **Acceptance:** M3 is accepted when the user plays a level (walks the map, fights, heals, meets the gate warning with `--level=10`, sees both result screens) and says so. Next after acceptance: M4.1.

## P40. M4.1 campaign state and mode machine

**Built (2026-11-24), no canvas involved (rules and server only).**
- **Where:** `Ww.Blaze.Rules/CampaignState.cs`: `GameMode`, `CampaignState` (mode, highest level cleared, loot, essence, Wounds per hero, current level, visit fee paid), `LevelOutcome`, `CampaignMachine` (one method per legal move, each returns a `CampaignStep` with the new state, a refusal and whether to checkpoint). A refused move returns the state unchanged. `WorldSave` has an optional `Campaign` field (null for sandbox saves and for saves written before it).
- **Edges:** Menu to World; World to Menu, Dungeon, Town; Dungeon to Combat, LevelResult; Combat to Dungeon, LevelResult; LevelResult to World; Town to World, Menu, Temple, PartyHall, Forge, Stash; each town screen back to Town only. Hero sheet is an overlay, not a mode. Test `Every_pair_of_modes_...` runs all 100 pairs against the table, plus tests for levels, dungeon opening, outcomes, fee and checkpoints.
- **Rules taken (answer or change them, see D19):** only the next level (highest cleared + 1) can be entered, so a dungeon is open exactly when the one before it is finished; a failed or left level is tried again; the visit fee (1.5 x creature cost, `CampaignMachine.VisitFee`) is paid on arrival from loot and is capped at the loot the party has, so a broke party can always come home; the level result applies on Continue (loot kept, Wounds carried, progress only if completed); checkpoints on entering town, leaving town, ending a level and continuing from the result.
- **Not done (carried):** the server session still runs its own modes (menu, dungeon, combat, result) and does not use `CampaignState` yet; protocol messages and snapshots for World and Town arrive with M4.2 and M4.3. Essence stays 0 (M4.4). The Menu mode from the town returns to the world map, not the town. Cure, respec, forging and gear are later steps and change `CampaignState` through their own methods.
- **Tests:** Rules 13 new, all Rules tests pass (103). Other projects not re-run; the only change outside Rules is an optional trailing field on `WorldSave`.

## P41. M4.2 world map

**Built (2026-11-24), canvas not re-read: the screen is the kit's "World map" mock (`BzWorldMap`, Parchment kit) made live.**
- **Try it:** server as in P36, client `dotnet run --project src/Ww.Blaze.Client.Avalonia -- --server=http://localhost:5080 --campaign=true --level=6 --preset=default`. The party stands on the world map with the prologue behind it (`--level` is the level to enter first, so the party has cleared the one before, 5 at least). Enter level 6 plays a whole level as in M3; Continue on the result goes back to the map; a cleared level moves the progress bar, a failed or left one does not.
- **Protocol:** `StartSandboxCampaign(preset, highestCleared = 5, loot)` (development only, like the other sandbox commands; 5 to 29), `EnterLevelCmd(level)` (refusal `LevelNotAvailable` for anything but the next level; `WrongMode` outside the world map), `WorldSnapshot` (dungeons with state done / current / open / locked and levels cleared, heroes with Wounds, rooms, boss door, pool on entry, visit fee, cure cost, whether the next level ends in a final boss). The prologue is not on the map: the campaign starts after it (M5.4 plays it before the world exists). Welcome mode is `world` there.
- **Server:** `PlayerSession` holds a `CampaignState`; `SyncCampaign` keeps its mode (Dungeon, Combat, LevelResult) in step with the screen through the machine's legal edges; Continue on a result applies the outcome and saves the world map (`DungeonSaves.CaptureWorld`); a level in progress saves the campaign with its checkpoints. Entering a level starts it with the campaign's Wounds, a random seed, 10 rooms, and the final boss from `ContentIds.HasFinalBoss`. On connect the session resumes a level, or a campaign on the world map. Sandbox levels and fights still work as before (no campaign).
- **Client:** `GameClient.World` and `ClientScreen.World`; `WorldPresenter`, `LiveWorldView` (no party rail, as the board); `BzWorldMap` now takes a `WorldScreenModel` and `IWorldActions` (the parameterless form is the gallery's mock). The result screen in a campaign has one button, "Back to the world map".
- **Differences from the mock / gaps:** the town button is disabled and says the town is not open (M4.3); the loot and essence counters show the campaign totals, essence stays 0 (M4.4); the panel always shows the current dungeon, clicking another medallion does nothing (the board has no selection); the node and trail geometry is the mock's (fixed positions for five dungeons); the "Enter level" panel text keeps the mock's explanation; the surge pool on entry is the party's (5 per hero); the Wounds warning appears when the party has any, and a refusal replaces it. The `WorldSnapshot` has no HP (HP is restored between levels).
- **Tests:** server socket (`WorldSocketTests`: dungeons and states, only the next level opens, leave then continue returns with half the loot and no progress, reconnect and server restart find the world map, development only), client headless against the real server (`LiveWorldTests`: world screen content, Enter then Leave then back to the map), protocol round trips. All test projects pass. Render: `live-world.png` (test output).
- **Pending:** the user plays from the world map through a level and back; the board comparison is by look with the mock only.

## P42. M4.3 town and temple

**Built (2026-11-24), canvas not re-read: the screens are the kit's "Town navigation" and "Town · Temple" mocks (with the cure-all dialog) made live.**
- **Try it:** client `--server=http://localhost:5080 --campaign=true --level=6 --loot=500 --wounds=1,0,2,0` (server as in P36). "Go to town first" on the world map pays the visit fee, the town square shows what the party has, the Temple tile opens the temple, Cure and Cure all Wounds change loot and max HP, Leave town goes back to the world map.
- **Rules:** `CampaignMachine.CureFee` (0.5 times the creature cost of the level the party is at, **rounded to whole loot**, so rows, dialog and totals add up; the first draft showed 9.5 as 10), `Cure(hero)` (all of a hero's Wounds), `CureAll`; refusals `NothingToCure`, `CannotAfford`, `UnknownHero`, `WrongMode` (temple only). `DungeonRun.MaxHp` is the max-HP formula the dungeon state already used (Wounds take 10 per cent of base HP each). The visit fee on arrival is capped at the loot in hand (D19).
- **Protocol and server:** commands `GoToTownCmd`, `LeaveTownCmd` (from the temple it closes the temple first, then leaves), `OpenTownScreenCmd("temple" | "town")` (`forge`, `partyHall`, `stash` answer `NotAvailable`), `CureCmd(hero?)`; `TownSnapshot` (screen, loot, essence, visit fee and what was paid, cure price, party level, per hero Wounds, max HP now and cured, cure cost, party total, wound cap and percent). Welcome mode `town` or `temple`. Every town command saves the campaign; a reconnect or restart finds the party where it stood. `StartSandboxCampaign` got an optional `Wounds` list for testing.
- **Client:** `ClientScreen.Town`, `GameClient.Town`; `TownPresenter` (ITownActions), `LiveTownView`, `BzTown` (square), `BzTemple` (model-driven, the parameterless form is the gallery mock), `BzTownNav` (only built places react; the rest are at 55 per cent opacity). No party rail on these screens.
- **Differences from the mock / gaps:** the cure-all dialog drops the mock's "Visit fee" line (the fee is paid on arrival, not again) so its total is the cure price; the cost note and "why not" text are written for the live numbers; Cure on a row is disabled with a tip when the party cannot pay; the town square is plain (the board has none, only the navigation): a panel with four numbers and a sentence; the amount the visit fee cost is not saved with the campaign, so after a server restart in the town the temple says "You paid 0" (`CampaignState.VisitFeePaid` is a flag only); no Wound-cure animation or hover tips on the rows.
- **Tests:** Rules (`TempleTests`: cure one, cure all, cannot afford, healthy, unknown hero, wrong mode, price, max HP), server socket (`TownSocketTests`: fee on arrival, leave, cure and max HP, cannot afford, reconnect in the temple, wrong screen), client headless against the real server (town, temple, cure, dialog, leave; a party that cannot pay), protocol round trips. All test projects pass. Renders: `live-temple.png`, `live-temple-dialog.png`.
- **Pending:** the user plays the town; comparison with the boards is by look with the mock only.

## P43. M4.4 equipment and runes in Rules

**Built (2026-11-24), Rules only: no protocol, server, client or save changes.** Resolves P9 for the engine side.
- **Files (`Ww.Blaze.Rules`):** `Runes.cs` (17 rune kinds with category, weight and placement flags; frozen tiers I to III; forge price = weight x 4 / 12 / 41; break refund half, rounded down; essence per creature = cost / 4, elite x2, boss x5; hit-cost and bonus effects of powers-and-runes.md 3.1; `HitDamage` with the floor of 5, Stunned and Minor action pinning the hit to 5), `Gear.cs` (`ArmorPiece`, `Shield`, `Weapon` with the six types and their rune lists, `HeroContext` built from a class, `PowerInfo`, `Loadout`, `GearRules`: level gate, attribute requirements, pool and floor, upgrade picks, the list of what does not fit), `Sockets.cs` (`Sockets.WhyNot/Put/Take/Move` with `SocketRefusal`, `Stash`, `Forge.Make/Break`), `HeroSheet.cs` (`HeroSheets.Compute`: AC, saves, damage reduction, basic attack, every class power with runes; each number with its parts).
- **Rules implemented:** armor is three pieces of k, k - 1 or k - 2 AC (three give the table's value); heavy tier 4 with a shield gives the AC 24 of rules.md 5.6; each piece has one defense socket, and Guard, Ward and Resist appear once on the whole set; the weapon has one socket that serves the basic attack and takes its type's list only (never an encounter-only rune); a power holds tier + upgrade picks runes (at most 6), one per category, with the encounter-only, no-multi-on-area and movement-needs-a-direction limits; socketing and moving are free and all-or-nothing; two-handed weapons allow no shield; gear that does not fit is listed and does not count on the sheet.
- **Assumptions (decisions.md D20):** the shield uses the class's own armor pair for its requirement; a power's tier is the weapon-tier band of the level it was gained at; race powers and the aura have no sockets yet (open point 3); every rune kind has tiers I to III with the price of its tier (the doc gives magnitudes only for Ongoing, Heal, Push and Resist); a two-handed weapon bars the shield (the 2026-11-20 type table, not the 2026-11-18 note); an implement is required of the implement classes and only they, always at the level's tier; race and class extras to a defense are not modelled.
- **Not done (carried to M4.5, M4.6, M4.7):** the protocol and `GetHeroSheet`; where a player's gear, stash and upgrades are stored (`WorldSave` and `CampaignState` carry none: a hero has no explicit loadout yet, the dungeon still builds heroes from the generic rules); essence income in a dungeon (`Runes.EssenceFor` is the formula; `DungeonState` still counts loot only, and the result screens show no essence); applying runes in the fight engine (the simulator measured them, the stepped engine does not read a `Loadout`); item names and the catalog entries for runes; a respec that moves unfit gear to the stash.
- **Tests (`GearAndRuneTests`, 31):** armor pieces and the 5.6 example, the level gate, attribute requirements, weapon types and numbers, implement, pool and floor, defense-rune sockets and the category rule, Guard / Ward / Resist on the sheet, weapon lists and weapon runes, power capacity and upgrades, the category and usage limits, move and take, every rune's cost and bonus, hit floor, power numbers on the sheet, upgrade picks, forge prices, essence income, forge and break, frozen tiers.

## P44. M4.5 hero sheet overlay

**Built (2026-11-24), canvas not re-read: the screen is the kit's "Hero sheet" mock (`BzHeroSheet`, three columns) made live.**
- **Try it:** client `--server=http://localhost:5080 --campaign=true --level=10 --loot=500 --essence=100 --runes=ongoing:2,guard:1,slowed:1,dazed:1` (server as in P36). Press **H** or use the "Hero sheets" button on the world map and in the town. In the town (Go to town first) Socket, Move, Stash and Break work; elsewhere the sheet is read only. Click an armor piece, the weapon or a power to pick the socket that Socket and Move aim at; stash runes that do not fit are dim with the reason. Esc or Close takes the overlay away; the strip has one tab per hero.
- **Rules (`Ww.Blaze.Rules`):** `HeroKits` gives every hero the best gear of his level and class (three armor pieces of the class family, a shield when the weapon allows one, the class's weapon type: Berserker two-handed, Assassin and Bard finesse, Marshal spear, Scout bow, implement classes an implement, the rest one-handed) and the balanced attributes. `ForLevel` moves the gear up with the level and keeps the player's runes and upgrade picks. `CampaignState` carries `Loadouts` and `Stash` (null until needed); `Runes.Describe` gives each rune's text. The loadouts are saved with the campaign (JSON of immutable lists and dictionaries; a restart test covers it).
- **Protocol and server:** `HeroSheetQuery(hero, target)` is answered in every mode of a campaign with a `HeroSheetReply` (`HeroSheetDto`: who, attributes, every number with its parts, armor pieces, shield, weapon, the stash runes marked by whether they fit the asked socket and why not, the powers with sockets and plain and rune numbers, upgrade picks, passives, what does not fit, whether runes can be changed now, essence). Commands `SocketRuneCmd`, `UnsocketRuneCmd`, `MoveRuneCmd`, `BreakRuneCmd` (half the forge price back as essence, also for a socketed rune) are refused outside the town (`WrongMode`) and save the campaign. Socket ids: `armor:body|helmet|belt`, `weapon`, `power:<id>`. `StartSandboxCampaign` got `Essence` and `Runes` ("ongoing:2") for testing; there is still no forge screen and no essence income (M4.7).
- **Client:** `GameClient` completes the reply; `HeroSheetPresenter` (IHeroSheetActions) builds the model and runs the clicks (a Move waits for the next socket picked), `LiveHeroSheetView` puts it in a new overlay layer of `AppShell` (`SetOverlay`) over the rail and screen; `LiveGameView` takes H and Esc while the sheet is open.
- **Differences from the mock / gaps:** the gear is not a real inventory: it is generated (D20), and the hero names are the engine's generic ones; the sheet's numbers come from the new gear rules, **but the fight engine and the dungeon still build heroes from the generic rules, so a rune socketed here changes the sheet and nothing in a fight yet** (P43); the aura text and the other aura option are not shown (no aura rules in the sheet data); the class descriptor line is empty (no class description in the catalog); passive names are the ids humanized; the sheet has no Wounds or HP controls, no attribute steppers (that is the party hall, M4.6) and "Open forge" is disabled (M4.7); a hero's HP is live only when a level is in progress; the overlay scales the 1600 x 836 sheet to fit under its tab strip (about 95 per cent); the tab strip says "Hero 1" to "Hero 4" instead of names.
- **Tests:** Rules `HeroKitTests` (every class at eight levels fits the rules, weapon types, level change keeps runes, balanced build), server socket `HeroSheetSocketTests` (the sheet outside the town, socket / move / unsocket / break in the town, what fits and why not, a restart keeps runes and gear), client headless against the real server `LiveHeroSheetTests` (H opens a read-only sheet, a refusal is a notice, the town flow), protocol round trips. All test projects pass. Renders: `live-hero-sheet.png`, `live-hero-sheet-town.png`.
- **Pending:** the user plays with the sheet; comparison with the board is by look with the mock only.

## P45. M4.6 party hall and respec

**Built (2026-11-25), canvas not re-read: the screens are the kit's "Party hall · Respec" and "Respec preview" mocks made live.**
- **Try it:** client `--server=http://localhost:5080 --campaign=true --level=10 --loot=500` (server as in P36). Go to town first, then the Party hall tile. Click a hero's tab, lower one attribute and raise another (a stepper's plus works only while points are still to place), read the numbers after the change, then the primary button opens the preview dialog; Confirm respec spends the loot. Cancel puts the hero's attributes back.
- **Rules (`Ww.Blaze.Rules`):** `Respec` (`Price` = 1.5 times the creature cost, whole loot; `WhyNot` = the attributes must add up to the pool and none may be under the floor; `Moved`; `Carry` for the next level), `CampaignMachine.ApplyRespec` (party hall only, known hero, something moved, the party can pay; the free undo of that hero covers it when it is at least the moved points; the undo of the hero is used up either way) and `CampaignState.FreeUndo`. `CampaignMachine.EnterLevel` clears the free undo. `HeroKits.ForLevel` used to put attributes back to the balanced build; now a balanced build stays balanced and a respecced one keeps its shape (each attribute rises as the balanced build does, nothing under the floor, the sum is the new pool).
- **Protocol and server:** `RespecPreviewQuery(hero, might?, agility?, mind?)` (an attribute left out stays as it is) answered by `RespecPreviewReply` (`RespecPreviewDto`: attributes now and asked, what each does for the class, valid or why not, points moved, free undo, price, loot, the six numbers before and after, the gear problems after and only the new ones); `RespecCmd(hero, might, agility, mind)` (answered by `CommandResult` then the town snapshot; refusals `WrongMode`, `UnknownHero`, `BadAttributes`, `NothingToChange`, `CannotAfford`). `OpenTownScreenCmd("partyHall")` opens it; opening the temple from the party hall (or the other way) goes through the square; Leave town works from it. `TownSnapshot.RespecPrice`. Welcome mode `partyHall`. `StartSandboxCampaign` got `FreeUndo` (points, all heroes) for testing.
- **Client:** `GameClient.Town` carries the screen `partyHall`; `PartyHallPresenter` (`IPartyHallActions`) keeps a draft per hero, asks the server after every stepper click and builds `PartyHallModel`; `BzRespec` now takes the model (the parameterless form is the gallery's mock); `LiveTownView` shows it and forgets the drafts when the screen is left; the town navigation opens the party hall (`PartyHallClicked`).
- **Differences from the mock / gaps:** the gear is generated (D20), so "goes to the stash" is "stops fitting and does not count" (D21 A); the board's "race and class points are fixed" is not built, the whole pool moves (D21 A); the upgrade pick line has a disabled "Move to another power" (needs the upgrade rules, M5.3); the free undo has no source until the level-up screen (M5.3): the three states of its note (available, used, none) exist, but only "none" and "used" can be seen in a normal game; the note and the attribute rows' texts are written for the live numbers; a hero's tab shows his name from the engine's generic names (as in P42); the screen has no party rail; no animation on the numbers.
- **Tests:** Rules (`RespecTests`: price, pool and floor, moved points, the machine's refusals and the free undo, entering a level, a respecced build at the next level), server socket (`PartyHallSocketTests`: opens, preview of a hero as he is, invalid distributions, a stacked build shows failing gear, confirm spends loot and the sheet lists unfit gear, cannot pay, free undo once, screens in the right order, reconnect), client headless against the real server (`LiveWorldTests`: steppers, preview numbers, dialog, confirm, tabs, drafts forgotten). Renders: `live-party-hall.png`, `live-party-hall-dialog.png`.
- **Pending:** the user plays the party hall; comparison with the board is by look with the mock only.

## P46. M4.7 forge and stash

**Built (2026-11-25), canvas not re-read: the screen is the kit's "Town · Forge" mock made live.**
- **Try it:** client `--server=http://localhost:5080 --campaign=true --level=10 --loot=500 --essence=100 --runes=ongoing:2,guard:1` (server as in P36). Go to town first, then the Forge tile (or "Open forge" on a hero sheet in town). The stash is the left column; the list is by category with tabs for shape and defense runes and a tier choice (I, II, III); the selected rune shows its text, its price and what is left; Forge is the one primary and is disabled with "You need N more essence" when the essence does not reach. Break on a stash row returns half the price. A forged rune lands in the stash; socket it from the hero sheet (moving is free).
- **Protocol and server:** `ForgeQuery` answered by `ForgeReply` (`ForgeDto`: essence, the stash, and every rune kind with category, weight, flags and, for each tier, price, refund and text; in the forge and stash screens only, `WrongMode` elsewhere); `ForgeRuneCmd(def, tier)` (refusals `WrongMode`, `UnknownRune`, `BadTier`, `NotEnoughEssence`), answered by `CommandResult` and a town snapshot (the essence on the top bar). `OpenTownScreenCmd` now opens `forge` and `stash` too; every town screen opens another one through the square, and Leave town works from each. Break (M4.5) sends a town snapshot too when the party is in the forge or the stash. Welcome modes `forge` and `stash`. No new rules code: `Forge.Make` and `Forge.Break` were built in M4.4.
- **Client:** `GameClient` completes `ForgeReply`; `ForgePresenter` (`IForgeActions`) keeps tab, tier and selection and asks the server again after every command; `BzForge` takes a `ForgeModel` (the parameterless form is the gallery's mock); `LiveTownView` shows it for both screens (the Stash tile is the same screen, with the Stash tile marked); `ITownActions` has `ForgeTileClicked` and `StashTileClicked`; the four tiles of the town navigation are all built now; the hero sheet's "Open forge" works in town.
- **Differences from the mock / gaps:** the list shows one rune per kind at the chosen tier (the mock lists specific tiers); the "fits these powers" line is a general sentence from the rune's flags, not the party's powers; the "power hits N less" line is the rune's text only (it depends on the power); the Stash tile and the Forge tile show the same three columns; **essence is not earned in a dungeon yet** (`Runes.EssenceFor` is the formula; the dungeon counts loot only, P35 and P43), so in a normal game the forge has nothing to spend until that is built or the sandbox gives essence; no stash count limit; the stash is runes only.
- **Fixed on the way:** primary buttons had no readable label since the Linen recolour (`TableTitle` turned dark, the slab is dark): `Kit.cs` now draws the label in `Paper`.
- **Tests:** server socket (`ForgeSocketTests`: both screens open, 17 kinds with three prices and refunds, forging spends essence and refusals, a forged rune is socketed on the sheet, wrong mode and unknown screen, reconnect in the stash), client headless against the real server (`LiveWorldTests`: list, tabs, tier, price and missing essence, forge, break, stash tile, leaving; the sheet opens the forge). Renders: `live-forge.png`.
- **Pending:** the user plays the forge; comparison with the board is by look with the mock only.

## P47. M4 review (M4.8)

**Delivered (2026-11-25).** A campaign can be played from the world map through a level, its result, the town and back: the campaign state and mode machine (M4.1), the world map (M4.2), the town and temple (M4.3), equipment and runes in Rules (M4.4), the hero sheet overlay (M4.5), the party hall and respec (M4.6), the forge and stash (M4.7). Every town screen is built; the town navigation has no dim tile left.
- **How to play it:** server `dotnet run --project src/Ww.Blaze.Server -- --urls http://localhost:5080 --dev --save-file blaze.db`, client `dotnet run --project src/Ww.Blaze.Client.Avalonia -- --server=http://localhost:5080 --campaign=true --level=6 --preset=default --loot=300 --essence=100 --runes=slowed:1,guard:1` (see P36, P41, P42, P44). Walk the whole loop: enter level 6, play it, Continue, Go to town first, cure in the temple, respec a hero in the party hall, forge and break in the forge, socket from the hero sheet (H), leave town, enter level 7. Stop the server in the town and start it again: the party is found on the same screen.
- **End-to-end (`CampaignEndToEndTests`):** a client with no screen starts a campaign, plays level 6 with the M3 bot, finds the world map with the loot and progress, goes to town (fee paid), cures when it can pay, respecs hero 0 by one point, forges a rune, opens the stash, and the server is stopped and started again there. The new session finds the town on the stash screen with the same loot and essence, the rune in the stash and the respecced attributes on the sheet; the rune is socketed from the sheet, the party leaves town and plays the next level. After the level the sheet still adds up to the pool, keeps the shape of the respec and the rune. No command was refused.
- **Tests (all projects, 2026-11-25):** Rules 152 pass; Server 54; Client.Core 16; Protocol 9 (after adding the M4.6 and M4.7 messages to the round-trip lists, which were missing); Client.Avalonia 134 of 137: the three failures are `ShellTests.Layout_is_the_same_at_every_window_size` (1280 x 720, 1920 x 1200, 2560 x 1440), which also fail at `1e7424c`, the commit before M4.6 ("Fill the window with the shell instead of letterboxing"): the test predates that change. Not fixed here.
- **Findings, fixed on the way:** the protocol round-trip tests did not list the M4.6 and M4.7 messages (fixed); `GameClient` did not complete a request answered by a new reply type, twice (M4.6 respec preview, found by a hanging headless test; M4.7 forge): each new reply type needs a line in `Dispatch`, as P39 said; primary button labels had been unreadable since the Linen recolour (P46).
- **Carried, still not built (honest list):** ~~essence is not earned in a dungeon~~ (built afterwards, P48); ~~runes and gear change the sheet but not a fight~~ (built afterwards, P49); the gear is generated, not an inventory (D20, D21); the free undo has no source until the level-up screen (M5.3); upgrade picks cannot be moved; race and class points are not tracked in a respec; the aura and its options are not on the sheet; hero names are the engine's generic names; the hero's HP is live on the sheet only during a level; the prologue (levels 1 to 5) is skipped by the sandbox start; no main menu, new game or continue screen (M5.1); no Options or Journal (M5.8).
- **Not checked:** the user has not played any of M4.2 to M4.7; every screen was compared by look with the kit mock, not with exports; no pass at window sizes other than 1600 x 900 (and the layout test above is out of date); essence and rune balance is untested (nothing earns essence).
- **Decisions still open (defaults built):** D19 (campaign rules), D20 (gear and runes), D21 (respec).
- **Acceptance:** M4 is accepted when the user plays two levels and a town visit (cure, respec, forge, socket) and says so. Two things to decide before or at acceptance, because the loop is not a real game without them: where essence comes from (dungeon rows on the result screen, M3.7 carried this), and when runes and gear start to count in a fight. Next after acceptance: M5.1.

## P48. Essence income (after the M4 review)

**Built (2026-11-25), Rules, protocol, server and the result screen.** Answers the first of the two things P47 asked to decide: where essence comes from.
- **Rule (powers-and-runes.md 5.1, dungeon-runs.md 11.3):** a defeated room gives its creature cost divided by 4 (a room's cost is the sum of its creatures, as the loot is); the boss gives its cost divided by 4 times 5; the keep rule is the loot's: a completed level keeps all of it, a left or failed level keeps half (the boss's essence only comes from a boss that fell). The kept amount is rounded to whole units (half away from zero), so the campaign's essence stays whole and the forge's prices (whole) line up.
- **Rules:** `DungeonState.Essence`, `BossEssence`, `KeptEssence`; `DungeonCheckpoint` carries `Essence` and `BossEssence` (trailing, so older saves read as 0); `LevelOutcome.KeptEssence`; `CampaignMachine.Continue` adds it to the campaign's essence (a negative amount is a `BadOutcome`).
- **Protocol and server:** `LevelResultDto` has `Essence`, `KeptEssence`, `BossEssence`; `DungeonSnapshot.Essence` (the running total, for the top bar); the session passes `KeptEssence` into the outcome on Continue. The world map and the town already showed the campaign's essence.
- **Client:** the Dungeon top bar shows an Essence counter; the result screen has essence rows (cleared: from rooms, boss, "Essence gained"; left or failed: "Essence kept N of M") and an essence counter on its top bar. The sandbox (no campaign) shows them too and drops them with the level.
- **Not built (carried):** elites (x2) have no place in the engine yet, so every room pays the plain rate; the boss factor is 5 for both level and final bosses (the loot factors are 3 and 5); the Dungeon screen has no per-room essence popup; the numbers are the paper model's (powers-and-runes.md 5.4), not tuned against play, so how fast a party can afford runes is untested.
- **Tests:** Rules (`DungeonStateTests`: essence is cost / 4 per room and five times that at the boss, the keep rule on leaving, failing and completing, survives a checkpoint; `RespecTests`: a level outcome adds its essence), client (`LiveWorldTests`: the result has the essence row and the counter; `LiveDungeonTests` big-row checks look at the loot rows only), and the campaign end-to-end test (the party arrives in town with more essence than it started with and the forge spends from that). Rules, Server, Client.Core and Protocol tests pass; Client.Avalonia passes except the three old layout tests (P47).
- **Still open from P47:** runes and gear do not count in a fight yet; D19, D20, D21; the user's play-through.

## P49. Runes and gear count in fights (after P48)

**Built (2026-11-25), Rules and server.** The last of the two things P47 asked for. What a hero wears, carries and has respecced in the town is what he fights with in the next level of a campaign.
- **Where:** `Ww.Blaze.Rules/LoadoutHero.cs`: `LoadoutHero.Build` makes the creature definition of a hero from his `Loadout`; `DungeonSaves.Build` uses it for every hero whose loadout is of the level being played (so a sandbox level, or a loadout of another level, still gets the generic hero); the session passes the campaign's loadouts on `EnterLevelCmd` and a resumed level takes them from the saved campaign. `GenericHero` got `WeaponOverride` (the worn weapon's damage and accuracy) and `Tune` (change a power by its id).
- **What counts:** the attributes (saves, attack bonus); the armor class, the three saves and the damage reduction are the **sheet's** numbers (gear that does not fit counts for nothing, a Guard, Ward or Resist rune on a worn piece counts); the basic attack and every power use the worn weapon's damage and accuracy; every rune adds its effect to the power it sits in, with the hit cost and bonus of powers-and-runes.md 3.1: Ongoing (damage over time, save ends), Heal (the most hurt ally), Multi-attack (two attacks), Slowed, Immobilized, Dazed, Weakened, Blinded (statuses), Stunned (until the end of the target's next turn, hit pinned to 5), Minor action (pinned to 5), Push, Pull, Slide (forced movement), Shift (after the attack); a weapon rune does this for the basic attack. The hero keeps the id and the name of the generic hero.
- **Neutral where it should be:** a hero in his kit with no runes has the numbers of the generic hero when his weapon is plain (one-handed or implement: every class at eight levels, test). The classes with a weapon type (Berserker two-handed, Assassin and Bard finesse, Marshal spear, Scout bow) now fight with the weapon type's numbers and the shield rule of D20 (a two-handed weapon leaves no shield), which the generic simulator never modelled: **their fights are not the ones the balance reports measured** (a Berserker level 1 has AC 13 where the generic hero had 15, and the weapon is the type table's). That is the rules doc's weapon table at work, but it has not been measured; treat class balance for those five as open.
- **Fixed on the way:** the sheet's basic hit damage ignored the attack kind's adjustment (a ranged basic attack hits for less, as the powers already did); it now includes it, and the fight and the sheet agree for every class at every tested level.
- **Not built (carried):** upgrade picks count only as socket capacity (they were always only that); race powers and the aura are not rune targets; the engine has no elites (P48); the fight screens show the same numbers as before (a hero's attacks come from the server per fight, so the new numbers are used; the catalog still lists the generic heroes); a rune's effect on a power is checked against the sheet's numbers for Slowed and Ongoing and by its effect for the others, not for every power of every class; the balance of runes against their prices is untested in play.
- **Tests:** Rules (`LoadoutHeroTests`: the kit equals the sheet and the generic hero, a rune changes the hit and bonus by what the sheet says and adds its effect, movement, heal, multi-attack, minor action and stun, a weapon rune, defense runes, attributes and unfit gear), server socket (`GearInFightsSocketTests`: a Guard rune and a respec made in the town are in the defenses of the hero in the next fight, and again after a server restart in the middle of the level).
- **Still open from P47:** D19, D20, D21; the user's play-through of M4.

## P50. M5.1 main menu

**Built (2026-11-27), protocol, server and client.** Canvas version 1795781729-923f (`MainMenuIlluminated`).

- **What it does:** the app (with `--server` and no sandbox argument) connects and shows the menu. The world card comes from `WorldSummaryReply` (dungeon and level in it, what is next, Wounds, loot, essence). Continue reconnects when the socket is gone (the server closes any other device's socket, so this device takes the world over) and shows the screen the server has. New game asks first in a dialog (Level 3, Danger frame), then `NewGameCmd` deletes the saved world and the session's state; with no world it starts without asking. The top bar's Menu button goes back to the menu from any screen; a closed or taken-over socket does the same, and the connection row says "Open on another device" or "Not connected".
- **Sandbox:** `--level`, `--preset`, `--rooms`, `--final`, `--campaign`, `--loot`, `--wounds`, `--essence` or `--runes` still start the sandbox (the server needs `--dev`); without one the menu opens. The server's sandbox commands were already refused outside development.
- **Not finished (waits for later steps):** a new game ends with an empty world, because there is no hero yet: creating one is M5.2 and the prologue M5.4, so after "New game" the menu shows no Continue and a notice. Options is disabled until M5.8. The Continue note on the board ("opens your world where you left it") and the saved-world note are the canvas text; the party level line of the board ("Party level 10") is not shown, the line says which level is next.
- **Menu inside a fight:** opening the menu does not stop anything on the server; a reaction prompt keeps its timeout (it is declined when it runs out, as before).
- **Tests:** server (`MenuSocketTests`), protocol round trips, client (`LiveMenuTests`: first start, Continue, New game with and without confirm, takeover and taking back). Not checked: the user has not played it; the layout tests of P47 still fail.

## P51. M5.2 new hero

**Built (2026-11-27), Content, Rules, protocol, server and client.** Board `CreateHeroIlluminated` (canvas 1795781729-923f).

- **Rules:** level 1 pool 9 = floor 2 in each attribute + 1 race point (either of the race's pair) + 2 class points (the class's primary or second attribute). A hero is stored as a party entry `class:race:side:might-agility-mind:name`; `DungeonFactory.Party` reads the attributes while they add up to the pool of the level, otherwise the hero is balanced as before (so a created hero is a level-1 hero until M5.3 gives level-ups a build). Names: 1 to 20 letters, spaces, hyphens, apostrophes.
- **Flow:** New game (confirmed, or with no world) deletes the world and opens the screen. Picks: race, aura, class (tabs by armor family), the two point choices, name. The starting numbers come from `HeroPreviewQuery` (the server builds the hero). Recruit (`CreateHeroCmd`) makes a one-hero party and a campaign on the world map; it is refused with "HasParty" when a world exists. Back returns to the menu (the old world is already gone).
- **Placeholders and gaps:** the party is one hero; the others join in M5.4, and level-ups keep the balanced build until M5.3. The world map for a level-1 party still shows the five late dungeons (the prologue map is M5.4), but the summary and "Enter level 1" are right. Power names on the screen are the engine ids (`basic-ranged-1`) until the names pass (M5.7); the board's class role (Control, Offense, Support) and its power lines are not shown. A respec or forge of a created hero has not been tried; those assume balanced baselines (check before M5.3).
- **Fix on the way:** the segmented choice's selected text was dark on dark (all screens that use it); the name field's theme colours are set for every state because the default text box theme goes dark when focused (looked at in the headless render only).
- **Tests:** server (`MenuSocketTests`: options, preview, refusals, recruit, reconnect), protocol round trips, client (`LiveCreateHeroTests`).

## P52. M5.3 level up

**Built (2026-11-27), Rules, protocol, server and client.** Board `LevelUpIlluminated` (canvas 1795781729-923f).

- **Flow:** a completed level (not the last) goes result, then the level-up screen, then the world map. A failed or left level goes straight to the world map as before. The screen shows one hero at a time (tabs), his class path with the new level marked, the upgrade pick (one more socket on a class power, at levels 8, 12, 18 and 23), the attribute points and what changes.
- **Attribute points:** the 3 points of the new level are placed first by the build's shape (as before, `HeroKits.ForLevel`) and the party gets a free undo of 3 points per hero (`FreeUndo`). The screen moves them with the party hall's preview and `RespecCmd`, which in this mode accepts only a move the free undo covers (anything else is a paid respec in the party hall). The undo stays until the next level is entered, so the party hall can still use it.
- **Decide later:** goes to the world map without applying moved points; an upgrade left open is offered again after the next completed level (an open pick has no effect on play). Confirm applies every hero whose points moved, then leaves.
- **Created heroes:** a hero made in M5.2 keeps his attributes in the loadout from level 1 (`Armory.Ensure` seeds them), so the carry to later levels keeps his shape.
- **Gaps:** power names are still the engine ids (M5.7); the board's "Coming at level N" shows the next path step only; the sandbox campaign (`--campaign`) passes through the screen too. Levels 1 to 5 (prologue, M5.4) will decide whether they level up the same way. The level-up after the final level is skipped (the campaign is finished).
- **Tests:** Rules (`CampaignMachineTests`: modes, the level-up moves), Client.Core end to end (`LevelUpEndToEndTests`), client (`LiveLevelUpTests`), protocol round trips; the old end-to-end test leaves the screen after a completed level.

## P53. M5.4 prologue and a hero joins

**Built (2026-11-27), Rules, protocol, server and client.** Boards `PrologueIlluminated` and `HeroJoinsIlluminated` (canvas 1795781729-923f).

- **Levels:** `Rules.Prologue` holds the authored table (the balance report reads it too: rooms 3, 5, 5, 6, 6, minions at 0.25, 0.7, 0.8, 1, 1, lighter bosses, no Wounds, surge fraction). A prologue level is a `LevelSpec` with `Prologue` set; `DungeonSaves.Build` then uses the authored config. Entering a prologue level is refused ("PartyNotReady") unless the party has the size the table gives (1, 2, 3, 4, 4).
- **Rewards and retry:** the prologue pays no loot or essence (there is no town and no money yet) and a wipe is a free retry: the level result sends the party back to the intro with nothing changed.
- **Flow:** new hero, then the prologue intro (the road with five stops, the story card, the rules notes, the party so far, Begin). A completed level leads to the level-up screen (M5.3); after levels 1, 2 and 3 a hero then joins (`HeroJoins` mode, `HeroJoinsSnapshot`, `WelcomeHeroCmd`), and the intro of the next level follows. After level 5 the party reaches the real world map (level 6), with no visit to town yet.
- **Party growth:** `Armory.Join` adds the party entry (`class:race:Ally::name`), his Wounds and free undo, and a fresh loadout at the party's level; the loadouts of the others are kept (`Armory.Ensure` no longer rebuilds all of them when one is added).
- **Placeholders and gaps:** the story texts, scene text, level names and the joiners' names and races are placeholders (stamped on screen); the board's surge note says surges heal fully at level 1 only (from the table), not "until level 4". The balance report was not rerun. Reaching town after the boss of level 5 is not a scene yet (the world map shows). The hero card on the prologue intro shows the party's names only (no numbers).
- **Tests:** Client.Core `PrologueEndToEndTests` (one hero to four over levels 1 to 4, wipes retried, joiners' classes), Rules (the mode table with HeroJoins), protocol round trips, client (`LiveCreateHeroTests`: the intro after recruiting, the joins screen render).

## P54. M5.5 epilogue (placeholder)

**Built (2026-11-27), Rules, protocol, server and client.** Board `EpilogueIlluminated` (canvas 1795781729-923f). Decision D14 (what the ending is and what comes after) stays open, so the screen is a placeholder, stamped as such.

- **Flow:** completing level 30 (the first time) goes result, then the epilogue, then the world map with every dungeon cleared. There is no level-up after the last level. Replaying level 30 later does not play the ending again.
- **Content:** the title is the last boss's name ("... falls"), the closing text is a placeholder, "Keep exploring" and "A new run" are shown as undecided (D14), and one real button leaves for the world map. A new run starts from the main menu (New game).
- **Journey numbers from the save:** dungeons cleared, party level, rooms cleared and Wounds taken. The last two are new counters in `CampaignState` (`RoomsCleared`, `WoundsTaken`, saved with the campaign; older saves read as 0): rooms are added when a level ends, Wounds when a level adds them (a temple cure does not take them back). Saves made before M5.5 therefore show smaller numbers.
- **Not done:** the closing text and art, the choice after the ending (D14), a credits or stats page.
- **Tests:** Rules (counters and the mode), Client.Core `EpilogueEndToEndTests` (level 30 to the epilogue and the finished map), protocol round trips, client render test.

## P55. M5.6 first pass from the Parchment kit

**Source:** the canvas "Blaze — Parchment kit" (https://claude.ai/artifact/TwpXdivHfcafjpXCa4rE9G, version 1795781424-0abe): Kit boards KitCards, KitCombat, KitControls, KitFrames and the Screen boards Combat and Dungeon. It has no standalone boards for the combat grid or the dungeon map; those were compared inside the Combat and Dungeon screens. Boards were viewed by turning each `.dc.html` into a static page with the canvas stylesheet and taking a headless Edge screenshot (the canvas needs a sign-in in the browser pane).

**Changed to match the boards**
- **Hero tile (party rail):** the Wound pips moved to the right of the name, and a downed hero shows "Down" in rubric with an empty bar and a faded portrait.
- **Turn bar:** the acting hero is the lapis letter token of the initiative bar (not a portrait); the chip icons are the kit's (Move four arrows, Standard diagonal arrow, Minor diamond, Reaction return arrow); the Surge drop is an outline.
- **Creature and power cards:** the stat numbers are plain columns under a rule, not boxes; the power card has the 4 px archetype band along its top edge and a ringed medal round its glyph.
- **Map key:** Wall, Pillar, Door, Entrance, Rubble, Reach, Area, No line of sight (Pillar and Entrance are new swatches with tips).
- **Combat log mock:** rows carry the italic power name like the live rows already did.
- **Dungeon map:** icon-only rooms (no names), rooms 78 px apart on a 113 px pitch (smaller for wide levels so ten columns still fit) and centred, lines between rooms instead of door ticks, faint column guides only, a gilt rule round the room the party is in.
- **Dungeon side panel:** "You are here" first with the room's medal, then the surge pool, the boss door (lock, diamonds under the heading) and the room types with their icons.

**Deliberate differences from the boards**
- The turn bar keeps its separate Move button (now a boot icon), because the board shows Move only as a state chip and the game needs something to click for a walk or a dash.
- The rail keeps its footer row in combat ("Round") and the Menu button has no hamburger icon yet.
- The combat log shows the current round only; the board fades earlier rounds above it.

**Not compared:** the combat grid's tiles and tokens against a standalone board (only the Combat screen), the creature card tiers and strips beyond the Cards board, hover states, and the screens outside Combat and Dungeon (they were built from the older boards; the Screen boards of the Parchment kit may differ in detail and should be compared next).

## P56. The other screens against the Parchment kit

**Compared (2026-11-27)** at half size, board next to the app's render: Main menu, Prologue, New hero, World map, Town (Temple, Forge, Party hall), Hero sheet, Level result, Level up. **Not compared:** Hero joins, Epilogue, Cure all, Respec preview, Level failed, Gate boss, Combat final boss (the app's versions were built from the older boards and should be checked next).

**Fixed now**
- Level 2 frames get the kit's soft warm drop shadow (`.f2`: 0 4 14 rgba(70,45,20,.28)); without it every panel looked flat next to the boards.
- Top bar breadcrumbs follow the boards: "Main menu", "World map", "World map / Town / Temple" (and the other town screens), "Prologue / Level N of 5", "Prologue / A hero joins", "Level cleared / Level up", "After the last boss".
- Main menu: the two big buttons are left-aligned.

**Structural differences, not done (each is a rebuild of a screen's layout, so it needs your go-ahead)**
1. **DONE 2026-11-27: Party rail on the map and town screens** (`HeroWoundsDto.MaxHp` added; `WorldPresenter.BuildRail`, `TownPresenter.BuildRail`; footer: Wounds in party on the world map and temple, Essence at forge and stash, Loot on the square and party hall; hidden on the prologue). Original note: On the boards the rail stays on the left in World, every Town screen, Level result, Hero sheet and Respec, with a mode footer ("Wounds in party 3", "Loot 1,186", "Essence 86"). The app hides it there (the older boards had none). Showing it needs a rail model for those modes: the world and town snapshots carry Wounds and max HP but not each hero's class and level, so the server would send them.
2. **DONE 2026-11-27: Town navigation** (second pass the same day: four equal tiles with the board's icons and a tall Leave town button; the Hero sheets button is gone, a party rail tile opens that hero's sheet; the temple has its subtitle on the title row and the totals docked at the bottom; party hall and forge have their primary buttons docked; the forge lists its categories in two columns). is now a row of tiles across the top (`BzTownNav.Frame`), needed so the screens fit beside the rail; the Forge rune list scrolls under its heading. Original note: The boards put Temple, Forge, Party hall, Stash and Leave town as a row of tiles across the top of the main area; the app has a vertical column on the left.
3. **DONE 2026-11-27: Hero sheet.** It sits beside the party rail on the linen table; the rail tiles pick the hero (no tab strip), the top bar reads "… / Hero sheet / <hero>" with "Close sheet" in place of Menu; panels 380 / 400 / flexible with 18 x 16 padding, the stash as plain rows, and the columns scroll. Original note: The board is three book-like Level 3 panels (who, equipment and stash, powers) inside the normal shell with a "Close sheet" button; the app's overlay is flatter and uses its own tabs.
4. **Step screens (New hero, Level up, Prologue).** The boards run the panels almost edge to edge (about 10 px margins) with a "Cancel" button in the top bar; the app's panels are narrower with 20 px margins and the buttons sit in a bottom bar. New hero's bar shows a portrait before the name.
5. **PARTLY DONE 2026-11-27: Level result** now keeps the party rail (footer "Surge pool X of Y"). Still different: the top-bar counters read "Loot this level" / "Essence this level" on the board; the sandbox breadcrumb is development only. Original note: The board's frame is gilt for "cleared" and the rail stays visible; the app's frame and rail differ. The sandbox breadcrumb ("Sandbox / Level 3 / Fight") is development only.
6. **Top bar.** The boards add a Journal button (decision D15 keeps it out until defined) and a hamburger icon on Menu; the loot and essence counters use small icons the app draws differently.
7. **Main menu.** The board's Continue button carries the world name on its right edge, and Wounds on the world card are rubric.

**Update (2026-11-27), town nav and hero sheet:** another session built the rail on the map and town screens, the top-row town navigation and the hero sheet beside the rail (commits 65804e4 to db9a2a4). Compared again with the Temple, Forge, Party hall and Hero sheet boards: the structure now matches. Fixed here: the paper edge (the kit's inset warm shadow) on Level 2 and 3 frames, the rail footer as plain text under a rule, "49 / 68" spacing, and no empty strip under a rail tile that has no statuses. Still different: the equipment column of the hero sheet shows a scroll bar (the board has none), the Leave town button has no arrow icon, the top bar has no Journal button (D15), and the rail tiles in the town boards sit closer together than the combat rail's (the two boards differ from each other).

**Update (2026-11-27), step screens:** compared New hero, Level up, Prologue, Hero joins and Epilogue with their boards. Fixed: a primary button on the table stays an ink slab with paper text (the app drew it as a paper button with ink text, the old dark-table rule); the Current frame glow and rules follow the kit (dark gilt outer rule, gilt inner rule, 2 px ring and a wide warm glow on Level 2, gold paper edge inside); New hero and Level up use 10 px page margins and taller panels; Level up has no loot and essence counters in the top bar (the board has none); the Epilogue button sits at the right. Still different: New hero's name bar has no portrait and the top bar has no Cancel (the app has a Back button in the bar), the power names on New hero and Level up are engine ids (M5.7), the Hero joins board has an "Open question" note that decision D9 removed, and the Epilogue board offers Credits and "Back to the menu" where the app offers "Back to the world map".

**Update (2026-11-27), combat grid:** compared with the SVG of the Combat board (it gives exact numbers). The walls, pillars, doors, entrance chevrons, grid lines and area tint already matched. Changed to match: units are the kit's tokens (a hero is a paper rounded square ruled in his colour with his letter, the one acting is solid with a paper ring; a creature is a rubric disc with a skull; the HP bar is under the token, 22 x 3), the line of sight is a dotted rubric line and the burst a dashed rubric rectangle, the hit chance reads "75% to hit" and "no line of sight" as paper labels with a 1 px rule (green, ink-soft) beside the target, area and no-line-of-sight tiles have no edge of their own, rubble is seven small scattered stones with the "x2" label in 10 px ink-soft. Hero colours on tokens, the initiative bar and the turn bar are the kit's pigments (gilt, lapis, verdigris) instead of the bright dark-theme colours (`Pigments`). Not checked: the move path, reach and aura overlays against a board (the Combat board shows only the attack case), and the hit chip when the target is off to the right edge.

## P57. M5.7 names (2026-11-28)

- **Built:** creatures in a fight carry the dungeon's names from names.md (`DungeonFactory.MonsterName`, `BossName`: "Cellar Ghoul L3", "Hadrec, the Barrow King L13"; the clients strip the level as before; a level or role with no dungeon name keeps the generic word). The prologue joiners take names from the pool (Brunna, Aelindra, Corwin) instead of Brann, Kess and Orm. The New hero screen fills an empty (or suggested) name box with a suggestion of the picked race (`HeroNamePool`, names.md 4); a typed name stays. Power names were already the doc names (`ContentIds.PowerName`).
- **Not built:** art (assets.md R3 to R9: portraits, tokens, room and backgrounds art, the manifest and the generic fallback token). No art exists, so the placeholders stay; the manifest and fallback loader can be built before the art arrives.
- **Essence income:** already built (P48); the "not earned in a dungeon" notes above are history. What is left is balance, not a gap: powers-and-runes.md 5.4 says income is below the need at the pinch levels 10 and 18 to 20 when re-forging; that wants play data.
- **Tests:** all pass (TUnit, five projects); the protocol boss test now looks for the final boss by name.

## P58. M7.1 shared hero view (2026-12-08)

- **The rail's level differs from the canvas.** The Iso Parchment rail drops "· level N" from the hero tile because the rail header shows a level. Since M6, heroes level one by one, so a single header level cannot stand in for each hero. The client keeps the level on the tile. The designer should decide: either the tile keeps the level, or the header stops showing one. This comes back in M7.3, where the rail footer is reworked.
- **The rail header still shows the dungeon level** on the world and dungeon screens ("Level N"). Rename it or drop it in M7.2 (Floor/level) or M7.3.
- **The hero sheet's Close button** has no board yet (M7.3).
- **M7.3 (2026-12-08):** the hero sheet's Close sits top right, above the powers column, with no board for it. The designer should confirm or move it.

## P59. M7.11 check (2026-12-09)

Checked against canvas version 1796765541-8c2b. Each of the canvas's 42 boards has a render test covering it, except
"Token options", which is a choice page, not a screen. All 556 tests pass in two full runs in a row. The renders were reviewed
at 1600 × 900. The user's play-through (world → floor → result → town) is still to do.

- **Fixed: the level-up end-to-end test.** `LevelUpEndToEndTests` failed in about 2 of 5 parallel runs, expecting `NextLevel` 8
  and finding 7. This was not a race in the client. Since M6, XP is per hero, and a lost floor pays XP too. Under load, a seed
  could lose level 7 and still level the party to 8, which ends the test's seed loop. The test now records whether level 7 was
  completed and expects 8 or 7 accordingly. Seed outcomes still differ under load, so the headless player is not fully
  deterministic. That is not checked further here.
- **Left: forge, narrow columns.** In the damage and status columns, a rune tile wraps its detail to 2 or 3 lines ("Ongoing 10,
  save / ends.", "Stunned II" on 3 lines). The forge's stash row keeps Break beside its text and wraps to 4 lines; the hero sheet
  stash got its second line for buttons in M7.9 (L7), the forge's did not.
- **Left: temple rows.** The Wounds column wraps "1 Wound. Max HP is 10% lower." to two lines, while a wide empty gap sits
  before the Max HP column. The columns want rebalancing.
- **Left: the dungeon panel footer.** "Leave now and keep half the loot: 0 / 0." breaks inside the number ("0 /" then "0.").
  The number should stay on one line, or go to its own line.
- **Left: wording drift (review K1, not in M7).** The level-up upgrade list says "AtWill" where the hero sheet says "Atwill" and
  the canvas says "At-will". These strings come from presenters, not the `UiStrings` table.
- **Left: level-up and respec steppers.** These still frame each attribute row and show the was and change columns. The new hero
  screen dropped both in M7.9 to make room. That is fine where the columns carry meaning, but the three stepper looks now differ
  in frame and spacing.
- **Still open from P58:** the rail tile keeps "· level N" while the rail header shows a level. This waits for the designer.

**Update (2026-12-09), the leftovers fixed:**
- Forge: a rune tile puts its price beside the name, so the detail has the tile's whole width under them. Most tiles take two lines
  now; a long status ("Stunned II") still takes three, all of it shown. The forge stash row has Break on its own line, as on the
  hero sheet (mock and live).
- Temple: the columns are 220 / * / 230 / 70 / 120. The Wounds text takes the free width and the Max HP note fits on one line.
- Dungeon footer: the presenter now writes "keep half the loot: 0 of 0", the "N of M" form the footer already keeps on one line
  and in bold. Before this, it wrote "0 / 0", which the footer did not protect.
- Wording: `Words.Usage` gives a power's usage in one wording ("At-will", "Encounter") for the hero sheet, the power card and
  the creature card. The server's level-up list says "At-will" too.
- Steppers: `HeroParts.Ruled` is the one look of an attribute row: a row on a soft rule, with no frame. New hero (mock and live),
  level up, respec and the kit page use it. Level up and respec keep their "was" and change columns.
- All 556 tests pass. What is still open is the P58 rail level, which waits on the designer.
