# Blaze UI implementation: decisions

Companion of [plan.md](plan.md). Each decision has an id, the steps it blocks, the options, a recommendation and a status:

- `open`: not answered yet.
- `answered`: the user answered; the plan is not updated yet.
- `integrated`: the answer is in the plan; the line names the steps it changed.

New questions found during a step are added at the end with the next free id. Ids are never reused.

## Summary

| Id | Question | Blocks | Status |
|---|---|---|---|
| D1 | Where M1 data comes from | M1.7 | integrated: hard-coded mock view models (M1, M1.7, M2.10, M3.5) |
| D2 | M1 scope | M1 | integrated: Combat + Dungeon (plan 3) |
| D3 | Window size and scaling | M1.7 | integrated: fixed 1600 × 900, scaled (M1.7) |
| D4 | Grid, turn bar, map and cards: which look | M1.8–M1.11 | integrated: as shown now, convert in M5.6 (M1.8, M1.10) |
| D5 | M2 transport: real server or in-process first | M2.8 | integrated: real server (plan 4) |
| D6 | Combat room size | M1.8, M2.6 | integrated: 16 × 16 (M1.8, M2.6) |
| D7 | Reactions: asked or automatic | M2.5 | integrated: asked each time (M2.5) |
| D8 | Room types on the dungeon map | M1.11, M3.1 | integrated: rules-backed types only (M1.11, M3.1) |
| D9 | Who joins in the prologue | M5.4 | integrated: fixed order (M5.4) |
| D10 | Snapshot of the design in the repo | M1.2 | integrated: no, read the canvas each session (plan sources, M1.2, M1.12) |
| D11 | Simulator numbers after the RNG change | M2.2 | integrated: accept, re-baseline (M2.2) |
| D12 | Sandbox entry points for M2 and M3 | M2.8, M3.4 | integrated: development-only commands (M2, M2.8, M3.4) |
| D13 | Names for creatures, dungeons, heroes | M2.0, M5.7 | integrated: naming pass before M2 (new step M2.0) |
| D14 | Epilogue and after level 30 | M5.5 | open (open on the design too; needed only for M5.5) |
| D15 | Journal button | M1.7, M5.8 | integrated: hidden until defined (M1.7, M5.8) |
| D16 | Text and localization | M1.6 | integrated: English with a string table (M1.6) |
| D17 | Doors in 16 × 16 combat rooms | M1.8, M2.6, M3.1 | integrated: wall ring with doors (M1.8, M2.6, M3.1) |
| D18 | Classes of the heroes who join in the prologue | M5.4 | answered 2026-11-27 (assumed, option B), integrated in M5.4 |
| D19 | Campaign rules M4.1 had to assume | M4.1, M4.2, M4.3 | open (defaults built, see below) |
| D20 | Gear and rune rules M4.4 had to assume | M4.4 to M4.7 | open (defaults built, see below) |
| D21 | Respec rules M4.6 had to assume | M4.6, M5.3 | open (defaults built, see below) |
| D22 | Leveling by combat XP | M6 | integrated: per-hero XP (M6.1 to M6.9) |
| D23 | What a hero level cap of 25 and replays leave open | M6.5, M6.9 | open |
| D24 | UI review: shell, Floor naming, wound glyph | M7 | integrated: right panel in dungeon and combat, "Floor", cracked heart (M7.1 to M7.4) |

## D1. Where M1 data comes from

M1 has no server and no rules. The screens still need data.

- **A. Fixture snapshots (recommended).** JSON files in the shape of the future protocol snapshot, loaded by a `FixtureSource` in
  `Client.Core`. Numbers generated from the simulator's hero builds (problem P8), names are placeholders. The same view models later
  read live snapshots.
- B. Hard-coded view models per screen. Faster for M1, thrown away in M2.

**Answered 2026-11-20: B.** Integrated in M1 (goal), M1.7, M2.10, M3.5; `Protocol` and `Client.Core` move to M2; problem P8 solved.

## D2. M1 scope

What "looks like the design" covers in the first milestone.

- **A. Design system, shell, party rail, Combat and Dungeon screens (recommended).** These are what M2 and M3 need; other screens are
  built in the milestone that makes them playable.
- B. All 16 Illuminated screens as static screens. Shows the whole game early; about twice the work, and the town and hero screens
  will be re-bound in M4 and M5 anyway.
- C. Design system and Combat only.

**Answered 2026-11-20: A.** Integrated in plan section 3.

## D3. Window size and scaling

The design is a fixed 1600 × 900 layout.

- **A. A fixed 1600 × 900 logical canvas scaled uniformly to the window, letterboxed (recommended).** Matches the design exactly;
  text gets small below about 1366 × 768.
- B. Responsive layout (panels stretch, the grid keeps its size). More work; the design has no rules for other sizes.

**Answered 2026-11-20: A.** Integrated in M1.7.

## D4. Grid, turn bar, map and cards: which look

On the canvas the combat grid, turn bar, dungeon map, creature and power cards are still the earlier (Clean) components set inside
Illuminated frames; the notes say they get their own conversion next.

- **A. Build them as the Illuminated screens show them now; convert in M5.6 when the canvas has the conversion (recommended).**
- B. Convert them on the canvas first, then build. Delays M1.

**Answered 2026-11-20: A.** Integrated in M1.8, M1.10 (M5.6 already holds the conversion).

## D5. M2 transport

architecture.md says server-authoritative with no in-process or offline client mode.

- **A. The real ASP.NET Core server and WebSocket from M2 (recommended).** Follows the architecture; M2 is larger (M2.7 to M2.9).
- B. An in-process host behind the same `Client.Core` interface first, the socket in M3. Faster to a playable fight; adds a mode
  the architecture rules out, and one more path to test.

**Answered 2026-11-20: A.** Integrated in plan section 4 (M2.7 to M2.9).

## D6. Combat room size

The design draws 12 × 12 rooms with 4-wide doors. The simulator uses 16 × 16 (`BattleMap.DefaultSize`, "16 keeps the earlier
calibration comparable") and its rooms have no doors.

- **A. 12 × 12 with doors, as designed, and re-measure the class and dungeon reports on it (recommended).** Fits 1600 × 900 at 48 px
  tiles; balance may move (problem P6).
- B. 16 × 16 as simulated; the grid needs smaller tiles (about 36 px) or scrolling, and the design changes.
- C. Size per room type (small rooms for easy fights). More generator work.

**Answered 2026-11-20: B, 16 × 16.** The calibration stays valid and no re-measure is needed for size. Integrated in M1.8 (36 px
tiles in the same 576 px field) and M2.6 (the simulator's layout pool). Doors are a separate question (D17). The canvas boards
stay 12 × 12, so M1.12 compares the grid by look, not tile for tile (problem P6).

## D7. Reactions: asked or automatic

The design has a reaction prompt ("asked only when a reaction can happen"). The simulator reacts automatically.

- **A. Ask the player each time a reaction can happen (recommended, as designed).** The engine must pause inside a monster's action
  (M2.5).
- B. Automatic, with per-hero settings (always, never). Simpler engine; the prompt board is not used.
- C. Automatic in M2, the prompt later.

**Answered 2026-11-20: A.** Integrated in M2.5.

## D8. Room types on the dungeon map

The Dungeon screen shows ten room types (barracks, guard post, elite lair, fountain, chest, shrine, trap hall, stairs up, stairs
down, final boss). The rules only define fights (easy, normal, hard by monster count), the start, the boss door and the boss. The
canvas content is made up, so fountain, chest, shrine and trap hall have no rules.

- **A. Only rules-backed types now: easy, normal, hard fight, start (stairs up), boss; the others wait for a rules decision
  (recommended).**
- B. Design the extra types now (rules, simulator measurement), then build them in M3.

**Answered 2026-11-20: A.** Integrated in M1.11 and M3.1; assets I24 and I32 are deferred.

## D9. Who joins in the prologue

Open on the design: does the player choose who joins at levels 2, 3 and 4, or is the order fixed (dungeon-runs.md 10 says fixed
order, as a proposal)?

**Answered 2026-11-20: fixed order.** Integrated in M5.4. Follow-up: D18.

## D10. Snapshot of the design in the repo

- **A. Copy the needed `.dc.html` sources and a reference PNG per board into `docs/design/` (recommended).** Sessions work offline,
  and design changes become visible in diffs.
- B. Read the canvas in each session. Always current, but the canvas may change under a running milestone.

**Answered 2026-11-20: B.** Integrated in the plan's sources (each step records the canvas version it used), M1.2 (only
`docs/design/tokens.md` is written), M1.12; risk noted in problem P3.

## D11. Simulator numbers after the RNG change

A new seeded PRNG (M2.2) changes every random sequence, so reports move within noise.

- **A. Accept: compare reports statistically (same completion rates within about 1 point at 3000 runs) and re-baseline (recommended).**
- B. Keep `System.Random` in the simulator and use the new PRNG only in the game. Two engines' worth of behaviour to keep in step.

**Answered 2026-11-20: A.** Integrated in M2.2.

## D12. Sandbox entry points

M2 and M3 need a fight and a level without the campaign around them.

- **A. `StartSandboxEncounter` and `StartSandboxLevel` commands, available only when the server runs in development (recommended).**
  No state leaks: they start a new world state, they do not reveal one.
- B. A separate test server build.

**Answered 2026-11-20: A.** Integrated in M2 (goal), M2.8, M3.4; M5.1 removes them from normal play.

## D13. Names

Creatures in the simulator are templates without names; the design uses made-up names.

- **A. Placeholder names from content ids until a content pass (M5.7) (recommended).**
- B. A naming pass before M2.

**Answered 2026-11-20: B.** New step M2.0 (Claude proposes `docs/blaze/names.md`, the user approves; its ids become the content
ids in M2.1). Also changed M2.7 (catalog uses the names) and M5.7 (names only for later content).

## D14. Epilogue and after level 30

Open on the design: what the ending is, and what comes after (more play, a new run).

## D15. Journal button

The top bar has a Journal button on several screens; no board or rule defines it. Options: drop it, or define it (quest log, run
history, combat-log archive).

**Answered 2026-11-20: hide it until it is defined.** Integrated in M1.7 (no Journal button) and M5.8 (define, then build or drop).

## D16. Text and localization

- **A. English only; the client builds all text from ids and numbers with a string table, so localization stays possible
  (architecture 2.3) (recommended).**

**Answered 2026-11-20: A.** Integrated in M1.6.

## D17. Doors in 16 × 16 combat rooms

Follows D6. The design has 4-wide doors in a wall ring around the room; the simulator's 16 × 16 rooms are all playable squares
and have no doors. Doors matter for where the party enters and for matching the dungeon map.

- **A. Draw a wall ring outside the 16 × 16 field (18 × 18 drawn) with doors in it; doors are entry points only, no fighting in
  the doorway (recommended).** The playable field and the calibration stay the same; the drawn grid is 18 × 32 = 576 px.
- B. No doors in combat; the entry side is only marked.
- C. Doors inside the field (part of the 16 × 16). Changes layouts and needs a re-measure.

**Answered 2026-11-20: A.** Integrated in M1.8 (18 × 18 drawn at 32 px), M2.6 (doors as entry points; hero spawns next to the
entry door) and M3.1 (map doors match the ring doors).

## D18. Classes of the heroes who join in the prologue

Follows D9 (fixed order). The player creates the first hero (any of the nine classes). dungeon-runs.md 10 measured the order
fighter, mage, rogue, fighter, starting with the first hero. Open: are the joiners fixed classes, or fixed archetypes that fill
what the player's hero leaves out (for example a mage player gets fighter, rogue, fighter)? Needed only for M5.4; re-run
`--prologue` for the chosen rule.

## D19. Campaign rules assumed in M4.1

The docs do not say these; M4.1 took the first option of each so the mode machine could be built. Change any of them cheaply.

- **Replaying levels.** A. Only the next level can be entered; a failed level is tried again, a cleared one is gone (built). B. Any cleared level in an open dungeon can be replayed for loot (needs a rule against farming). **Now B** (D22, M6.5).
- **Visit fee when the party is broke.** A. The fee is capped at the loot the party has, so going home is never blocked (built). B. A party that cannot pay cannot enter town, which can strand it after a bad level.
- **Menu from the town.** A. Opens the main menu and Continue returns to the world map (built). B. Returns to the town.

## D20. Gear and rune rules assumed in M4.4

The docs leave these open; M4.4 took the first option of each (details in problems.md P43).

- **Shield requirement.** A. The class's own armor pair at the tier's requirement (built). B. The pair of the body armor actually worn.
- **Sockets of a power.** A. Tier of the level band it was gained at plus upgrades, at most 6 (built). B. A flat count by level (level-progression.md 3 lists base sockets 2, 1, 2, 5, 6).
- **Race powers and the aura.** A. No sockets until decided (built). B. One socket from level 14 for the aura (level-progression.md).
- **Rune tiers.** A. Every rune kind has tiers I to III and the price of its tier (built). B. Only Ongoing, Heal, Push and Resist have tiers; the rest are one price.
- **Two-handed and shield.** A. A two-handed weapon bars the shield (built, the 2026-11-20 type table). B. Any hero may carry a shield (the 2026-11-18 note).

## D21. Respec rules assumed in M4.6

rules.md 5.2 fixes the price, the town-only rule and the free undo; M4.6 took the first option of each of these (details in problems.md P45).

- **Gear that no longer fits.** A. It stays on the hero, is listed as not worn and does not count on the sheet, and the preview says it "would go to the stash" (built; the gear is generated, D20, so there is no stash of armor to move it into). B. A real stash of armor pieces once gear is an inventory (M4.7 or later).
- **Race and class points.** A. The whole pool is free to move, within the floor; the race's and class's picked points are not tracked (built; the party has no stored race or class pick). B. Track the picks and keep them fixed, as the board's text says.
- **The free undo.** A. A count of points per hero in the campaign (`FreeUndo`), set by the level-up (M5.3), used up by any respec of that hero and cleared on entering a level; a change that moves no more points than the count is free (built). B. Remember the exact distribution before the level-up and offer to go back to it.
- **Price rounding.** A. Whole loot, midpoints away from zero, like the cure price (built). B. Unrounded, like the visit fee.
- **Upgrade picks.** A. Not movable yet; the screen shows the line and a disabled button (built). B. Build the move with the upgrade rules (M5.3).

**Answered 2026-11-27 (assumed while building M5.4, change cheaply in `Prologue.Joiner`): fixed archetypes that fill what the party lacks.** The next joiner is of the armor family the party has the fewest heroes of (order heavy, cloth, light), and inside the family the first class the party does not have: heavy Duelist, Marshal, Berserker; cloth Wizard, Cleric, Sorcerer; light Scout, Assassin, Bard. Races (dwarf, elf, human) and names (Brann, Kess, Orm) are fixed placeholders until the names pass (M5.7). The measured order in dungeon-runs.md 10 (fighter, mage, rogue, fighter) is the same rule for a Fighter start; the balance report has not been rerun for other starts. Integrated in M5.4.

## D22. Leveling by combat XP

**Answered 2026-12-06 and 2026-12-07.** Each hero has their own level and XP; clearing a level no longer levels the party. Kill XP
is split among the living participants, and XP earned before dropping or fleeing is kept. Levels are applied on the result
screen only. XP is reduced when the hero is far above or below `ExpectedLevel(dungeon level)`. Recruits join at a level from a
designer's chapter milestone table, never from the strongest hero. Hero level 25 at dungeon level 30, an endless harder
dungeon later. 3 points per level stays and the balance is redone. Points may be left unspent. No XP bar on tokens or combat
tiles; entering a level warns about a penalty. Integrated in M6.

## D23. Open after D22

- **Content above level 25.** level-progression.md gives attack 6 at level 26, passive 4 at 29 and an armor tier at 28; with 25 as the top they are never reached. A. Move them to 25 or below. B. Keep them for the endless dungeon, which raises the cap.
- **Loot and essence on a replay.** A. Reduced like the XP. B. Paid in full (farming money is then possible). C. Reduced clear reward only. **Answered 2026-12-07: A, a quarter.** Integrated in M6.5.
- **Anchor and milestone tables.** Dungeon level to expected hero level to recruit level; placeholders until the designer gives them.

## D24. UI review: shell, naming, wound glyph

**Answered 2026-12-08.**

- **Shell.** Dungeon and combat have no top bar. Their right panel's head carries the brand, Menu, the place, and the floor's Loot and Essence. The other screens keep the top bar and the party rail.
- **Naming.** A dungeon level is a **Floor**. "Level" means hero level only. The respec attribute "floor" becomes "minimum".
- **Wound glyph.** The designer's choice: a cracked heart pip. Diamonds never mean wounds.

The design is on the "Blaze - Iso Parchment" canvas. Integrated in M7 ([ui-review-fix-plan.md](ui-review-fix-plan.md)).

## D25. Authored levels: recipes, themes and room looks

**Decided 2026-12-09.** Level 1 of the prologue is a chain of 3 fight rooms (at most one corridor) and the boss, every room an authored **look** of the Cellar theme.

- **Recipes.** A level is built by a `LevelRecipe`: an ordered list of `ILevelStage`s over a `LevelDraft` (`Rules/Levels/`). `DungeonConfig.Recipe` names it; `classic` is the old generator split into four stages with the same random order, so saved seeds are unchanged. A new kind of level is a new stage and a line in `LevelRecipes`.
- **Themes.** A theme is a `*.theme.json` file in `Rules/Themes/`, embedded and read with the standard serializer (`ThemeCodec`): a legend (character, name, tile kind) and the looks. The Cellar has 6 fight looks and 2 boss looks; they are drawn on the "Level 1 - Prologue" page of the Iso Parchment canvas.
- **Looks.** 16 x 16, drawn once for a party entering by the west door; the fight turns the look to the door the party really used (`RoomLook.Oriented`). Crates, barrels, racks, pillars, stones, coal and water are drawn differently but play as wall or rubble. `LookValidator` (run over every theme by a test) keeps the party columns and door lanes clear and every open square reachable.
- **Fights.** `DungeonState.NewFightSetup` builds the `FightLayout` from the look: heroes by the door, enemies on the look's starts in order, the boss on its square. No random draw, so a saved fight rebuilds the same.
- **Measured** (one duelist, 1500 runs, hero bot): 84.6 % completion on random layouts, 82.3 % on the Cellar looks. `BalanceRipper --prologue` still plays the old level path and does not see the looks.
- **Open.** The quest levels 2 to 4 each get a theme, at least one of them Cellar; the client does not show the look on the level map yet.
