# Blaze: status, open items and next steps (draft)

Status: **working document**, a review of [rules.md](rules.md), [races.md](races.md), [classes.md](classes.md),
[level-progression.md](level-progression.md), [powers-and-runes.md](powers-and-runes.md), [dungeon-runs.md](dungeon-runs.md)
and [class-balance-review.md](class-balance-review.md). The `docs/ddm` folder is initial-creation context and is not covered.
Reviewed 2026-11-18.

## 1. Where we are

| Layer | State |
|---|---|
| **Core rules** ([rules.md](rules.md)) | Stable draft. Statuses are defined, baselines and gear tiers are set, the gear gate is in. |
| **Dungeon loop** ([dungeon-runs.md](dungeon-runs.md)) | Calibrated on **generic heroes**: surges, wounds, room size, short route versus full clear, campaign cure rules. Results are noted as "accepted". |
| **Races** ([races.md](races.md)) | Auras tuned on a 3-class party. Status runes on auras are measured; the proposal is to allow only Slowed. |
| **Classes** ([classes.md](classes.md), [classes/](classes/)) | All power lists are written. The simulator covers all nine classes (powers, passives, statuses, ally buffs, heals). |
| **Class balance** ([class-balance-review.md](class-balance-review.md)) | First simulation pass done. Marshal tuned (Exploit Opening flat +5). Wizard, Sorcerer, Scout and Bard lead; Cleric, Berserker and Assassin lag. |
| **Level schedule** ([level-progression.md](level-progression.md)) | Accepted into the docs and **in the simulator** (checked 2026-11-18; Verdant Calm was the one value still at level 7). Upgrades are not simulated: they are rune sockets. |
| **Powers and runes** ([powers-and-runes.md](powers-and-runes.md)) | Design only. Shape runes are priced; the simulator cannot test most of them. |

Uncommitted at the time of review: the Marked status in the simulator, status-rune measurements on auras, and the matching updates
to the Duelist page, races.md and rules.md.

## 2. Open items

### 2.1 Measurement validity

1. **The map is now a rooms map** (walls, rubble, line of sight; `--map empty` keeps the old grid; `--density x` makes it denser). Measured on a map three times
   as dense (class-balance-review.md 8.7, 2026-11-19): **the class ranking does not change** and no class moves by more than 3 points. The ranged and Area classes do not
   lose (Wizard, Sorcerer, Scout gain 1 to 3) and the melee classes do not gain, so map density is not what separates the classes. The earlier doubt about
   Wizard, Sorcerer and Scout being overrated is not supported; what is left is the greedy bot and the single-fight test (supports are better judged in the dungeon, 8.6).
   The Scout combo gate and the Marshal's step were rechecked on the dense map and need no rule (8.7).
   **In dungeon mode** (`--dungeonclasses`, class-balance-review.md 8.8, 2026-11-19) the order changes: supports and control rise with level, Duelist and Berserker fall to the bottom
   from level 15, the Cleric's value triples but stays in the bottom three, and the **Sorcerer is a clear outlier at every level** (+27 and +19 completed-level points at levels 5 and 10 against +18 and +13
   for the next class), because of the ongoing damage on its at-will bolt (class-balance-review.md 8.9: a lone carrier gets all of it, and the dungeon amplifies it). **Fixed 2026-11-19:** the ongoing moved to the level-1
   encounter power, the at-will is plain; the Sorcerer is now in the top group (rush +14 to +19), still about 2 to 9 points ahead at level 10 (Smoldering Bolt and Immolate overlap).
2. **Simulator gaps:** marks, shifts, Evasive Roll, Spell Mastery and Iron Counter are now played (class-balance-review.md 8.5). Push, pull and slide
   (forced movement) are built since 2026-11-19 for the rune tests only; no class power uses them and they have no value without terrain
   effects (powers-and-runes.md 8.3). The bot is greedy: it rarely chains an at-will into its own passive, and it never uses a status at-will
   that ties with the basic attack (Marking Strike; `--powerties` shows the effect).
3. **Statuses are simulator proposals**; the docs only price them. Measured as runes (powers-and-runes.md 8.3): Immobilized, Dazed and Blinded
   are worth 3 to 10 times their price from level 10, Stunned and Dominated 4 to 20 times (they cannot be priced in hit damage), Slowed and
   Weakened are about right. Stunned is design-priced,
   and Close and Area statuses cost the same as single-target ones (class-balance-review.md 3b). Rooms of 1–2 monsters probably
   inflate status strength.

### 2.2 Global rules not decided

4. ~~Attack-bonus cap~~ **Decided 2026-11-18:** same-kind ally powers do not stack, an aura adds, no cap (a cap changed nothing; class-balance-review.md 8.4).
5. ~~Healing budget~~ **Decided:** no budget rule; sources add up and Cleric is not over-budget.
6. ~~Two-handed weapons versus a shield~~ **Decided:** shields allowed; revisit with weapon types (item 10).
7. ~~Weak-save coverage for the Rogue classes~~ **Decided:** no rule; every archetype pays about the same on its weak save.
8. ~~Frail and sturdy as flat ±10 versus a percentage or minimum~~ **Decided 2026-11-20:** ±15 % of the baseline HP (class-balance-review.md 8.10): fixes level 1 (frail 5 → 13 HP), keeps the class ranking and the dungeon calibration.
9. Stacked pair at level 20 and above (rules.md 7.5).
10. Weapon types with different numbers; respec and multiclass; a fourth archetype (never decided). **Armor split into three pieces with a defense-rune socket each: decided and measured 2026-11-20** (rules.md 5.4, powers-and-runes.md 2.1 and 8.5); **weapon types decided and measured 2026-11-20** (two-handed +4 damage −1 accuracy no shield; finesse −2 damage +1 accuracy; a rune list per type; rules.md 5.4, powers-and-runes.md 2.2 and 8.6); **respec decided 2026-11-20** (rules.md 5.2: town only, 1.5 × creature cost per hero, free undo of the last level-up; no multiclass); a fourth archetype: drop.

### 2.3 Races and auras

11. ~~Status runes on auras~~ **Decided:** once per enemy per fight with a save; Slowed, Immobilized, Dazed, Blinded allowed (races.md 4).
12. Verdant Calm and Thornbark flagged as outliers; Ongoing, Push, Pull, Heal and Size runes on auras are unmeasured.
13. Race sockets and the race-event options at levels 14 and 24 (level-progression.md 5).

### 2.4 Dungeon design

14. ~~Boss design~~ **Decided 2026-11-18:** 2 actions, HP × 1.25, a save at the start of its turn, immune to Dominated, a Stun costs one action (boss-and-town.md 2 and 5).
15. ~~What makes a town rest costly~~ **Decided 2026-11-18:** a fixed fee per visit of 1 to 2 × the creature cost (simulator 1.5 ×), on top of the cure price (boss-and-town.md 3 and 5).
16. ~~Parties of 2–3 are wiped~~ **Decided 2026-11-18:** a party is always 4 heroes (**except in the prologue, levels 1 to 5**, 2026-11-20).
17. ~~Levels 25–30 are too easy; level 1 is too harsh; 10–30 % of levels still end in a wipe~~ **Decided 2026-11-20:** levels 1 to 5 are an authored prologue (one hero grows to a party of four, no Wounds, free retry; dungeon-runs.md 10); from level 6 the boss comes alone, +3 levels (+6 from level 20) with the party's damage tier, which lowers boss wipes to 5–10 % and brings levels 25–30 in line (dungeon-runs.md 6.4). Left over: the rooms of 25–30 (monsters need more powers), levels 20–21 and 6 a few points low, the frail penalty at level 1 (item 8).
18. Cost is not additive in the rules (dungeon-runs.md 3).
19. ~~Level count, the final dungeon boss, and the loot rule on failure~~ **Decided 2026-11-20** (dungeon-runs.md 11): five dungeons after the prologue (levels 6–10, 11–14, 15–19, 20–24, 25–30) each ending in a final boss (second area attack, immune to Stunned and Dominated, 44–66 % completion for a fresh party), and a failed level keeps half the loot.

### 2.5 Runes, essence and progression

20. Measure each shape rune against its plain power (about ±15 %), then add package runes (powers-and-runes.md 8). Ongoing, Heal and
    Multi-attack measured and repriced 2026-11-19 (8.1, 8.2); status and movement runes measured the same day (8.3). Open from it:
    Ongoing on encounter powers is worth about 1.5 times its price (candidate 7 / 11 / 30); Stunned and Dominated: *decided 2026-11-19* (powers-and-runes.md 8.4: Dominated is no rune, the Stunned rune is a one-turn stun on encounter powers at the floor hit price; Reality Warp (Wizard, level 20) was worth about 8 win points and 10 points of party HP more than a plain power and is *repriced 2026-11-19* (powers-and-runes.md 8.4, wizard.md; the Wizard now stands with the top group), Silent Kill measured +1 to +2 and is unchanged); statuses are worth more at higher levels while their price is flat; Push, Pull and Slide
    need terrain to have a value. Then the cross-category check.
21. ~~Upgrade gives +1 socket: check essence income against four extra sockets~~ **Checked 2026-11-20** (powers-and-runes.md 5.4): affordable, +6 to 15 points of spend if each socket is filled once; tight (spend 105–120 % of income, one to two levels behind) only if runes are re-forged at the tier steps, with a pinch at levels 18–20. No change proposed; needs play data.
23. **Combat action economy (surge decided 2026-11-20, dungeon-runs.md 12):** a pool surge as a standard action in a fight, once per hero per fight, no revive; **turn structure decided 2026-11-20** (rules.md 2.0, dungeon-runs.md 13): one standard action, one minor action (a Minor action power only, priced to the hit-damage floor), one reaction per creature per round; no revive in a fight (decided 2026-11-20, dungeon-runs.md 12.1: worth nothing once a Wound is counted when the hero drops). Item 23 is closed.
22. Level-progression checks: passive 2 at level 3 must stay small, the level-26 attack and level-29 passive are first proposals,
    and moving the +10 step to level 9 costs about 20 % hit damage at levels 7–8.

## 3. Suggested next steps

1. **Commit the current work.**
2. **Implement the level-progression schedule in the simulator** (passive 2 at level 3, step at level 9, attack 6 at level 26,
   upgrades). *Done (2026-11-18):* the simulator already followed the schedule except Verdant Calm, which stepped at level 7 and now
   steps at 9. Upgrades stay out until runes are simulated (step 7), so class measurements use the docs' schedule without them.
   Checked at levels 3, 8, 26 and 30 (all run; level 3 and 8 class tables look normal).
3. **Add line of sight, obstacles and basic positioning to the map and bot**, then rerun `--classes`, `--parties` and the class-mix
   table at levels 5, 10, 15 and 20 (class-balance-review.md 8.1). *Done for the first re-measure (2026-11-18):* rooms map with walls,
   rubble and line of sight, bot walks around walls; results in class-balance-review.md 8.3. Scout and Sorcerer lose 3 to 8 points,
   melee classes gain little, the ranking stays. Items 2 to 6 of 8.1 and a denser map remained; done 2026-11-19 (class-balance-review.md 8.4 to 8.7).
4. **Decide the small global rules** (items 4–7 and 11) while the simulator is built; they shape later tuning. *Done 2026-11-18*
   (class-balance-review.md 8.4).
5. **Finish the missing simulator pieces** in order of impact: marks, Spell Mastery, Evasive Roll, shifts, reactions. Re-test Rally
   with Marshal or Bard buffs. *Done 2026-11-18* (Rally was re-tested in step 4); results in class-balance-review.md 8.5. Push and pull
   are not built; they need forced movement and are better done together with the movement runes (step 7).
6. **Boss and town design** on paper, in parallel (items 14–15). It sets the pacing of the dungeon loop and should precede runes. *Done 2026-11-18* (boss-and-town.md); still open from it: the number of levels and dungeons, the final boss, loot on failure.
7. **Runes:** measure the shape runes the simulator can already model (Ongoing, Heal, Multi-attack), then movement and status
   runes. Hold package runes until the shape prices are measured. *First part done 2026-11-19* (`--runes`; powers-and-runes.md 8.1):
   Ongoing I is priced right, Ongoing II and III are under, Heal is underpriced 4 to 15 times and Multi-attack from level 10 on 2 to 8
   times. *Repriced and re-measured 2026-11-19* (powers-and-runes.md 8.2): Ongoing II/III, Heal (encounter powers only) and a per-hit
   Multi-attack cost of (W − 2) ÷ 2 land within about ±35 % at-will and up to +60 % on encounter powers (corrected estimator, same day).
   *Status and movement runes measured 2026-11-19* (8.3): Stunned and Dominated are 4 to 20 times underpriced, other statuses grow with
   level, forced movement has no simulated value. Still to do: the cross-category check, and the decisions listed under item 20.
8. **Tiered status runes: Immobilized, Slowed, Dazed** (item 20: statuses are worth more at higher levels while their price is flat).
   Tier I is a short version (the effect lasts until the end of the target's next turn, no save, like the Stunned rune), tier II is
   today's rune (save ends), tier III is save ends at **-2 to the save** (one new mechanic for all three; the draft's separate side
   effects were dropped: no shift or teleport is a no-op for monsters and -2 AC would need a status-driven AC modifier). Hit costs I / II / III
   and bonus adjust: Immobilized 1 / 3 / 6 (0 / -0.5 / -1), Slowed 1 / 1 / 3 (0), Dazed 1 / 3 / 6 (0 / 0 / -1); tier III of Immobilized
   and Dazed encounter-only until an at-will surcharge exists (not enforced yet). **Implemented 2026-11-27** (a to c and the unit tests; the
   sim check in d is **left open, to retest later** (decision 2026-11-27): the report has the tiers, run `--runes --only "Immobilized I,Slowed I,Dazed I"` when wanted).
   Also added 2026-11-27: an Ongoing rune is refused on a power that already has ongoing damage (`SocketRefusal.AlreadyOngoing`; ongoing of one
   kind does not stack and the power would pay twice). To do, in order:
   a. `Runes.cs`: tier-dependent `Describe` and `Effect` for the three runes; keep the forge price (weight x tier unit) unchanged.
   b. `Statuses.cs` and `Encounter.cs`: the "until the end of your next turn" duration (as Stunned has for the target), and the tier III
      side effects (no shift or teleport, -2 AC, -2 to the save).
   c. Catalog, card and forge text (`CatalogBuilder.cs`, `UiStrings.cs`, `Cards.cs`, `ForgeModels.cs`) show the tier's effect.
   d. Tests in `GearAndRuneTests.cs`; then `--runes --only status` in BalanceRipper to check each tier against its price (about +-35 %)
      and record the result in powers-and-runes.md 8.3 and update the Notes of its 3.x rune table.
   Not started.
9. **Engaged penalty for Ranged and Area attacks: -4 to hit** (rules.md 2.0 now says no penalty; a -2 test showed no measurable effect,
   so -4 needs its own measurement). The experiment switch exists (`Config.EngagePenalty`, `Combatant.EngagedPenalty`, applied in
   `Combatant.cs` attack roll and in the bot's position score `Encounter.cs`). To do, in order:
   a. Measure: run `--classes` and `--parties` at levels 5, 10, 15 and 20 with `EngagePenalty` 0, 2 and 4 (Engage on); check the Ranged
      and Area classes (Scout, Sorcerer, Wizard and others) against the melee classes, and whether the bot steps out of melee (1 square) or
      shoots anyway.
   b. Decide the final number and who gets it (every Ranged and Area attack, or basic attacks only; heroes only or monsters too). Note
      that the bot's position score assumes about -5 % of hits per -1 (`Encounter.cs`), so recheck that 0.083 factor at -4.
   c. Make it the rule: set the default, show it in the attack card and combat log (so the player sees why the roll is lower), update
      `rules.md` 2.0 (replace "No penalty") and the rune and class notes that assumed none (Push and Slide runes, Skirmish Shot, shifts).
   d. Tests for the penalty (engaged, not engaged, Stunned enemy does not engage, Melee unaffected).
   **Implemented 2026-11-27, no sim run (by decision):** `EngagePenalty` defaults to 4 (Ranged and Area only; the log shows an "engaged"
   part in the roll; rules.md 2.0 updated; tests in EngagementTests). The golden-file scenario pins it to 0. **Still to do after the
   other work: 9a (measure -4 against 0 and 2) and 9b (recheck the bot's -5 % per -1 factor in `Encounter.cs`, and who gets the penalty);**
   the attack card could also show the penalty before the roll (9c, client).
10. **Scale down movement and range of attacks.** Today a hero moves 6 squares (race -1 to +2, Elf 7) with diagonals costing 1 (Chebyshev), on a
    16 x 16 field, and a Ranged attack reaches 10 squares (default; Cleric and Mocking Verse 6, Area within 6 to 10), so most squares and most
    targets are always in reach. Decided 2026-11-27: **Dash stays a whole second move (double move)**; the rest below is the proposal to
    measure and tune:
    - Base speed 6 to 4 or 5 (race adjustment -1 to +2 kept, so the Elf is 5 or 6); `Baseline.DefaultSpeed`.
    - Default Ranged and Area range 10 to about 6 to 8 (`GenericCreature.cs` default; explicit ranges on class powers scaled the same way:
      Scout, Wizard, Bard, Cleric, Sorcerer); Close and Melee reach unchanged.
    - Diagonal steps cost 1.5 (or 2 for every second diagonal) instead of 1, so the reachable area is a diamond-ish shape, not a square.
    To do, in order:
    a. Make speed, default range and diagonal cost `RulesConfig` switches (`--speed`, `--rangescale`, `--diagonal`), defaults unchanged, and
       check every place that uses distance (`DistanceTo` for range, burst placement, aura size, the bot's threat and position scores).
    b. Measure with `--classes`, `--parties` and the dungeon run at levels 5, 10, 15 and 20: speed 6 / 5 / 4 against range 10 / 8 / 6.
       Look for melee classes gaining on ranged classes, fights lasting more rounds, monsters that cannot reach heroes, and the bot dashing
       less often (the bots never dash, so a larger share of fights turns on one move). Recheck the engagement results (class-balance-review.md
       8.11) and step 9, since a shorter move makes Stop and Disengage matter less or more.
    c. Decide the numbers; update `rules.md` (speed 3.x, aura and race tables, attack ranges) and `races.md` (speed column), and the class
       docs that quote a range. Rescale the field size or room sizes if the shorter ranges leave rooms too large.
    d. Client: check that the move highlight, range overlay and the "out of range" text still read well at the new numbers; tests for the
       diagonal cost and the new defaults.
    **Partly implemented 2026-11-27, no sim run (by decision):** `RulesConfig.SpeedShift` (added to every creature's speed, `--speedshift`) and
    `RangeScale` (Ranged range and Area placing distance, `--rangescale`, at least 1 square; Close and reach unchanged), both with unchanged
    defaults (0 and 1), so play is the same until numbers are chosen; unit tests in EngagementTests. The diagonal cost is **built the same day**:
    `RulesConfig.DiagonalExtra` (`--diagonalextra`, **default 1 since 2026-11-28**, and `DiagonalEvery` (`--diagonalevery`, default 2): **every second diagonal step of a turn costs 2**, the count running on through the turn's moves and shifts (the walk keeps, per square, the cheapest arrival and its diagonal count; `Diagonals` in `BattleMap.cs`); play has it on; **`SpeedShift` -1 and `RangeScale` 0.7 are the defaults too since 2026-11-28**, see rules.md 2.0) makes a diagonal step cost that much more than a straight one (whole numbers, so
    1 means a diagonal costs 2; 1.5 is not possible). It applies to walking, power shifts and the bot's walking distances through `BattleMap`
    (`MoveCosts`, `MoveField`, `StepCost`, `PathTo`, `DistanceField` take a `diagonal` argument); with it above 0 the empty field walks on the
    same square graph as rooms (enemies then block it too). Ranges, reach and burst sizes stay Chebyshev; the engaged one-square step stays 1.
    The hero sheet and the creation numbers show the speed with `SpeedShift`, and `races.md` says so. **Measurement 10b done 2026-11-28:**
    `--classes` (400 runs) and `--dungeon` (300 runs, rush clear 6) at levels 5, 10, 15 and 20 for speed shift 0 / -1 / -2 x range scale 1 / 0.8 / 0.6
    x diagonal extra 0 / 1 (every second diagonal), 18 cells. Results: base party win 72 to 80 %, HP lost 48 to 56 %; class-family gains
    (fighter / rogue / mage) differ by a few points only; the diagonal cost is within noise (1 to 2 points); range 0.6 gives the highest and steadiest
    win and dungeon numbers (90 to 97 % at every level and speed); speed 5 with range 0.6 to 0.8 is safe at all levels; speed 4 with range 1 or 0.8 is
    the weak cell (level 15: win 69 %, dungeon 81 %, mages +17; level 20: dungeon 81 to 84 %), so speed 4 needs range 0.6. Current defaults (speed 5, range 0.7,
    diagonal 1 every second) sit between the 0.8 and 0.6 rows: win 75 to 79 %, dungeon 89 to 96 %. **Fight length and engagement measured 2026-11-28** (class-balance-review.md 8.13): fights are 0.3 to 0.4 rounds longer in the short ones and unchanged from 3 monsters up; speed 4 with range 10 adds 1 to 2 rounds and drops the 3-monster win rate to 68 % at level 15; the decided engagement rule still gains 3 to 4 points of win rate. **Not measured:** monsters that
    cannot reach heroes (the sim has no counter). **Still to do:** that check, deciding the numbers (10c: the
    defaults look fine, then `rules.md` 3.x, the race table and class docs that quote a range, field size if rooms are too large) and the client check 10d.

11. **Critical hits and flanking** (decided 2026-11-28, rules.md 2). A natural 20 doubles the damage of the hit (before Weakened and resist;
    ongoing damage and statuses unchanged): `RulesConfig.CritMultiplier`, default 2, `--crit`. A Melee attack next to its target with an
    ally of the attacker on the exact opposite square gets +2 to the roll: `RulesConfig.FlankBonus`, default 2, `--flank` (the roll shows a
    "flanking" part, the preview's hit chance includes it). Tests in `PreviewTests.cs`; the golden-file scenario pins both off.
    **Measured 2026-11-28** with `--classes` (400 runs, base party win) and `--dungeon` (300 runs, rush clear 6, completed levels, heroes
    downed per run) at levels 5, 10, 15 and 20, for the earlier rules / crit only / flank only / both (noise is 1 to 2 points):

    | Level | Fight win % | Dungeon done % | Heroes downed per run |
    |---|---|---|---|
    | 5 | 75 / 77 / 75 / 77 | 94 / 92 / 94 / 92 | 2.1 / 2.3 / 2.1 / 2.3 |
    | 10 | 76 / 76 / 76 / 77 | 96 / 94 / 97 / 94 | 1.8 / 2.0 / 1.7 / 2.0 |
    | 15 | 77 / 77 / 77 / 78 | 94 / 93 / 94 / 93 | 1.8 / 1.9 / 1.7 / 1.9 |
    | 20 | 79 / 80 / 78 / 79 | 91 / 91 / 92 / 91 | 1.4 / 1.4 / 1.3 / 1.4 |

    Crits move fight win by 0 to +2 points and completed dungeon levels by 0 to -2 points (levels 5 to 15; none at 20): both sides crit, so
    they add variance without helping either side, and a party that must survive many rooms pays a little for it (heroes downed +0.1 to
    +0.2, HP at the boss 95 to 93 % at level 5). Flanking shows no effect (flank-only equals the earlier rules within a point): the bot never
    moves to flank and fights rarely give it by accident, so the sim only says it breaks nothing. **Not measured / still to do:** a bot that
    flanks on purpose (to see what flanking is worth, and whether monsters that flank heroes are a problem), a look at the crit dip in
    playtests, and the client check (the events carry the "critical" and "flanking" parts; whether the log tip lists them is unchecked, and the attack card
    does not show flanking before the roll).

Critical path: steps 2 and 3.
