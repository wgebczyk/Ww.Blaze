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

1. **The map is now a rooms map** (walls, rubble, line of sight; `--map empty` keeps the old grid), but it is sparse and the bot is
   greedy, so class and party results are still provisional. Wizard, Sorcerer and Scout are probably overrated and
   the melee classes underrated. Re-measure list: class-balance-review.md 8.1. Change no class rule before it is done.
2. **Simulator gaps:** marks, shifts, Evasive Roll, Spell Mastery and Iron Counter are now played (class-balance-review.md 8.5). Still missing:
   push and pull (forced movement). The bot is greedy: it rarely chains an at-will into its own passive, and it never uses a status at-will
   that ties with the basic attack (Marking Strike; `--powerties` shows the effect).
3. **Statuses are simulator proposals**; the docs only price them. Immobilized and Dazed look underpriced, Stunned is design-priced,
   and Close and Area statuses cost the same as single-target ones (class-balance-review.md 3b). Rooms of 1–2 monsters probably
   inflate status strength.

### 2.2 Global rules not decided

4. ~~Attack-bonus cap~~ **Decided 2026-11-18:** same-kind ally powers do not stack, an aura adds, no cap (a cap changed nothing; class-balance-review.md 8.4).
5. ~~Healing budget~~ **Decided:** no budget rule; sources add up and Cleric is not over-budget.
6. ~~Two-handed weapons versus a shield~~ **Decided:** shields allowed; revisit with weapon types (item 10).
7. ~~Weak-save coverage for the Rogue classes~~ **Decided:** no rule; every archetype pays about the same on its weak save.
8. Frail and sturdy as flat ±10 versus a percentage or minimum (rules.md 3.1).
9. Stacked pair at level 20 and above (rules.md 7.5).
10. Weapon types with different numbers; respec and multiclass; a fourth archetype (never decided).

### 2.3 Races and auras

11. ~~Status runes on auras~~ **Decided:** once per enemy per fight with a save; Slowed, Immobilized, Dazed, Blinded allowed (races.md 4).
12. Verdant Calm and Thornbark flagged as outliers; Ongoing, Push, Pull, Heal and Size runes on auras are unmeasured.
13. Race sockets and the race-event options at levels 14 and 24 (level-progression.md 5).

### 2.4 Dungeon design

14. ~~Boss design~~ **Decided 2026-11-18:** 2 actions, HP × 1.25, a save at the start of its turn, immune to Dominated, a Stun costs one action (boss-and-town.md 2 and 5).
15. ~~What makes a town rest costly~~ **Decided 2026-11-18:** a fixed fee per visit of 1 to 2 × the creature cost (simulator 1.5 ×), on top of the cure price (boss-and-town.md 3 and 5).
16. ~~Parties of 2–3 are wiped~~ **Decided 2026-11-18:** a party is always 4 heroes.
17. Levels 25–30 are too easy; level 1 is too harsh; 10–30 % of levels still end in a wipe.
18. Cost is not additive in the rules (dungeon-runs.md 3).
19. Level count, the final dungeon boss, and the loot rule on failure.

### 2.5 Runes, essence and progression

20. Measure each shape rune against its plain power (about ±15 %), then add package runes (powers-and-runes.md 8).
21. Upgrade gives +1 socket: check essence income against four extra sockets (level-progression.md 8.1).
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
   melee classes gain little, the ranking stays. Items 2 to 6 of 8.1 and a denser map remain.
4. **Decide the small global rules** (items 4–7 and 11) while the simulator is built; they shape later tuning. *Done 2026-11-18*
   (class-balance-review.md 8.4).
5. **Finish the missing simulator pieces** in order of impact: marks, Spell Mastery, Evasive Roll, shifts, reactions. Re-test Rally
   with Marshal or Bard buffs. *Done 2026-11-18* (Rally was re-tested in step 4); results in class-balance-review.md 8.5. Push and pull
   are not built; they need forced movement and are better done together with the movement runes (step 7).
6. **Boss and town design** on paper, in parallel (items 14–15). It sets the pacing of the dungeon loop and should precede runes. *Done 2026-11-18* (boss-and-town.md); still open from it: the number of levels and dungeons, the final boss, loot on failure.
7. **Runes:** measure the shape runes the simulator can already model (Ongoing, Heal, Multi-attack), then movement and status
   runes. Hold package runes until the shape prices are measured.

Critical path: steps 2 and 3.
