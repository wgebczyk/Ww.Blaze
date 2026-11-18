# Blaze: dungeon runs, surges and wounds (draft)

Status: **draft for tuning**, a companion to [rules.md](rules.md). Numbers marked *(tunable)* are starting values found with the
balance simulator (`Ww.Blaze.Tools.BalanceRipper`, modes `--probe`, `--dungeon`, `--campaign`), not settled rules.
Powers and runes are out of scope here (see [powers-and-runes.md](powers-and-runes.md)).

## 1. Idea in one paragraph

A party goes through a **dungeon level**: a row of rooms and a level boss. HP is **not** restored between rooms. The party heals
with **surges**, a limited resource. A hero who drops to 0 HP gains a **Wound**, a lasting penalty that is cured in town or at
the temple for a price. The boss can be reached before the whole level is cleared, so the party decides how many rooms to clear
for loot against the risk of losing. Several levels make a dungeon with a final big boss; the first levels of the game are
custom (tutorial, town) and are not covered by these numbers.

## 2. Level structure

| Element | Rule |
|---|---|
| Rooms | **8–12** per level, simulated with 10 and 12 *(tunable)* |
| Boss door | opens after **6** rooms are cleared *(tunable)*; the party may clear more rooms before using it |
| Room content | level-typical creatures only, **1–2 monsters for a party of 4** (see 3) |
| Boss room | a champion three levels above the party plus a minion; total cost about **0.5 × party cost** *(tunable)*. **Since 2026-11-18 the boss has 2 actions per turn and HP × 1.25 (it was double HP and one action), a start-of-turn save and immunity to Dominated** (boss-and-town.md); the tables below were measured with the old boss |
| Reward | cost of every creature defeated; boss reward is 3 × the boss room cost *(tunable)*. Loot is lost if the level fails *(assumption)* |

Room mix: easy, normal and hard rooms in the ratio 3 : 2 : 1, with about 0.25, 0.4 and 0.5 monsters per hero (randomly rounded,
at least 1).

## 3. Why rooms are small: cost is not additive

Single fights of a full-HP party of 4 (balanced fighter, mage, rogue, fighter) against level-typical monsters, level 10:

| Monsters | Cost / party cost | Party wins | Party HP lost | Heroes down |
|---|---|---|---|---|
| 1 | 0.25 | 100 % | 10 % | 0.0 |
| 2 | 0.50 | 100 % | 29 % | 0.4 |
| 3 | 0.75 | 68 % | 80 % | 2.7 |
| 4 | 1.00 | 27 % | 95 % | 3.6 |
| 5 | 1.25 | 0 % | 100 % | 4.0 |

Findings:

- A fight of **equal cost is lost** by the party (levels 1, 5, 10 and 20: 21 %, 28 %, 27 % and 47 % wins at cost 1.0).
- Cost is **not additive**: two monsters cost 29 % of the party's HP, three cost 80 %. Several monsters at once are much more
  dangerous than their cost sum (more attacks per round, more Close and Area attacks hitting several heroes).
- A dungeon room therefore uses 1–2 monsters per 4 heroes, far below the "par" cost. Whether cost should be made additive
  (or the 3.2 table corrected) is an open point for rules.md.

## 4. Surges

- A **surge** heals **25 %** of the hero's maximum HP and also revives a downed hero *(tunable)*. It is a percentage, so it
  keeps its value at every level, including the HP regime change at level 17.
- Surges are spent **between fights only**; none in combat in v0.
- Sources: **1 free surge** after every fight (party-wide, not banked), plus a **pool per level**, shared by the party:
  **5 per hero** for 10 rooms, a bit more for longer levels *(tunable)*.
- Spending: always on the hero with the lowest HP fraction; pool surges only below 75 % HP, with no limit before the boss fight.
- A downed hero stays down for the rest of the fight, and needs a surge afterwards. With no surges left he stays down for the
  next fights; a party in which nobody can fight has failed the level.

A room costs about **2 surges** at level 10, so the pool is what limits how many rooms a party can clear.

## 5. Wounds

- A hero who drops to 0 HP gains **1 Wound**, at most once per fight.
- Each Wound lowers maximum HP by **10 %** of the base HP, until cured *(tunable)*.
- **Cap: 3 Wounds.** At the cap a further down adds nothing; the hero can still be revived.
- Cure: **town** (free of surcharge but takes a visit, see open points) or **temple** for a price of **0.5 × the level-typical
  creature cost per Wound** *(tunable; the currency is the cost reference number, not yet a real one)*.
- Wounds carry over between levels. HP does not.

**Hard cap variant** (`--hardcap`): a hero downed at 3 Wounds is out for the rest of the level until cured. It compounds with the
HP penalty: level success falls from 75 % with no Wounds to 16 % with three, so the soft cap is the rule.

## 6. Calibration targets and results

Design targets:

1. A level must not aim to wipe the party, and must not be a walk in the park.
2. Taking the boss door plus one more room should succeed **regularly**.
3. Each extra room for loot adds risk, but a full clear stays **possible**.
4. Going home to cure Wounds should be a real choice, not an automatic one.

Results with the defaults above (balanced party of fighter, mage, rogue, fighter; 10 rooms; boss door after 6; Wounds on;
500 runs per cell, so about ±2 points of noise). Completed levels:

| Level | Short route (6 rooms + boss) | Clear 7 | Clear 8 | Clear 10 | Clear all, stop at 25 % of pool |
|---|---|---|---|---|---|
| 5 | 73 % | 65 % | 57 % | 35 % | 64 % |
| 10 | 83 % | 77 % | 69 % | 48 % | 79 % |
| 20 | 89 % | 84 % | 80 % | 59 % | 87 % |

Loot kept (average over all runs, counted only for completed levels) at level 10: short route 399, clear 7 407, clear 8 390,
clear 10 314, stop at 25 % of the pool 450. After the cure price (18 per Wound at level 10): 329, 328, 302, 211 and 366.

Observations:

- The best choice is to **clear a few rooms past the door, then go**, or to stop when about a quarter of the pool is left.
  Clearing everything is risky and gains less loot than it costs.
- Even an easy boss matters: it downs about **1.5 heroes per fight** at level 10, around 36 % of all Wounds in a level
  (1.41 of 3.87 on the short route). Boss strength should be judged by Wounds caused, not only by win rate.
- About **1 Wound per hero per level** on the short route at level 10 (0.97; 0.59 at level 20, 1.18 at level 5). This rate is
  accepted.
- Level 5 is the weakest of the three (short route 73 %, full clear 35 %).

### 6.1 Campaign: Wounds across levels (short route, cure 0.5 ×, 12 levels in a row)

Level 10:

| Town rule | Levels done | Levels per visit | Net per level |
|---|---|---|---|
| Cure at 1 Wound | 84 % | 1.1 | 341 |
| Cure at 2 Wounds | 82 % | 1.4 | 331 |
| Cure at 3 Wounds | 80 % | 1.8 | 323 |
| Only after a failed level | 71 % | 3.4 | 294 |

Other levels, same rules (cure at 1 Wound / only after a failure): level 5 gives 73 % / 61 % done and 1.1 / 2.6 levels per
visit; level 20 gives 90 % / 75 % done and 1.2 / 4.1 levels per visit.

- Success by the highest Wound count at the start of a level (level 10, failure rule): 83 %, 75 %, 71 % and 61 % for 0 to 3
  Wounds, a smooth slope.
- Curing at every level buys about 12 points of success and about 45 net reward per level. Staying out costs that,
  but saves the visits: a real choice, as intended.
- Cure price: at 1 × the creature cost the cure takes about 40 % of the income of a level; at 2 × it takes nearly all of it.
  0.5 × keeps clearing worthwhile.
- About **10–30 % of levels** still end in a wipe and a forced trip home, whatever the Wound rule (level 10: 16 %
  when curing every level, 29 % when staying out). This is the largest single driver of pacing and the first thing to lower.

### 6.2 Stacked builds

Stacking is the **prize** for players who tweak: a stacked build should beat a balanced one, but not make it pointless.
Gear is gated by level (rules.md 5.4), so stacked builds get better attributes but no early armor or weapon.
Builds at level 10 (fighter shown; the whole party is built the same way; balanced = primary L + 3, second L + 2, third L + 1):

| Build | Attributes | AC | Fort / Ref / Will | Basic attack |
|---|---|---|---|---|
| Balanced | Might 13, Agility 12, Mind 11 | 24 | 23 / 22 / 21 | +14 for 15 |
| Stacked primary (one attribute at L + 5) | Might 15, Agility 11, Mind 10 | 24 | 25 / 21 / 20 | +16 for 15 |
| Stacked pair (both armor-pair attributes high) | Might 15, Agility 14, Mind 7 | 24 | 25 / 24 / 17 | +16 for 15 |

Single level, short route (6 rooms + boss), clear 10, and wounds per level on the short route (800 runs per cell):

| Level | Build | Short route | Clear 10 | Wounds per level |
|---|---|---|---|---|
| 5 | Balanced | 73 % | 32 % | 4.7 |
| 5 | Stacked primary | 91 % | 61 % | 3.4 |
| 5 | Stacked pair | 84 % | 48 % | 4.0 |
| 10 | Balanced | 83 % | 45 % | 3.9 |
| 10 | Stacked primary | 94 % | 73 % | 2.6 |
| 10 | Stacked pair | 92 % | 73 % | 2.9 |
| 15 | Balanced | 85 % | 41 % | 3.5 |
| 15 | Stacked primary | 93 % | 66 % | 2.3 |
| 15 | Stacked pair | 93 % | 74 % | 2.3 |
| 20 | Balanced | 88 % | 58 % | 2.4 |
| 20 | Stacked primary | 95 % | 82 % | 1.6 |
| 20 | Stacked pair | 96 % | 91 % | 1.4 |

Findings:

- **Stacked primary** is +7 to +18 points of completion on the short route, about +25 points on a full clear, and about a
  third fewer Wounds than balanced: a fair prize at every level.
- **Stacked pair** sits next to the stacked primary at levels 5 to 15 (short route +8 to +11 points over balanced, full clear
  +16 to +33), and pulls ahead at level 20, where attributes alone give +4 on Fortitude, Reflex and attack bonus.
  At level 30 the full-clear rate is 98 % against 87 % for balanced, but that level is easy for every build (section 7).
- **Without the gate** (`--nogate`) the stacked pair reaches armor tier 5 and weapon tier 3 at level 10 (AC 27, damage 20):
  97 % short route, 94 % full clear and 1.2 Wounds per level, against 84 %, 47 % and 3.8 for balanced. That is the reason for
  the gate.
- **The weak save costs almost nothing.** Against a monster mix made only of Close and Area attacks against Reflex, Fortitude
  and Will (`--mix save`, level 10), the stacked pair finishes 92 % of short routes, against 94 % for the stacked primary and
  79 % for balanced. Such attacks are encounter powers (once per fight), while the basic attack against AC does most of the
  work, so a dumped attribute is rarely punished.
- A **uniform raise of every gear requirement** (`--reqshift`) is not a fix: balanced builds sit one point above the
  requirement at the start of each tier window, so any raise takes their gear away first.

### 6.3 Class mixes (to monitor)

Single level at level 10, balanced builds, short route (6 rooms + boss), 800 runs per row:

| Party | Short route | Clear 10 | Wounds per level |
|---|---|---|---|
| Mage, mage, mage, mage | 95 % | 84 % | 2.4 |
| Fighter, fighter, mage, mage | 90 % | 54 % | 3.1 |
| Fighter, mage, rogue, rogue | 84 % | 50 % | 3.5 |
| Fighter, mage, rogue, fighter | 83 % | 45 % | 3.9 |
| Fighter, rogue, rogue, mage | 73 % | 35 % | 4.0 |
| Rogue, rogue, rogue, rogue | 68 % | 28 % | 3.6 |
| Fighter, fighter, fighter, fighter | 57 % | 29 % | 3.3 |

- **Mages dominate** and more mages is better; four fighters is the weakest party.
- The likely cause is the simulation, not the class numbers: mages shoot from range and hit several monsters with an area
  attack, and on the empty 16 × 16 grid (no line of sight, no obstacles) they kite for free, while monsters have to walk up
  to them. See section 7.
- **Monitor, do not tune yet.** No class number should change on this result. Rerun this table once the bot has positioning
  and the map has obstacles or line of sight, and treat a mage advantage that remains as a real balance question
  (ranged damage, the frail class adjustment, armor of cloth).

## 7. Known limits of the simulation

- The map is an **empty 16 × 16 grid** (no obstacles, no line of sight), so ranged heroes kite freely. This probably inflates
  mages (6.3).
- The bot has **no positioning or protection** of weak heroes, no healing in combat, and the **boss has one attack per turn**.
  The boss design is rough: its ongoing damage in a Close burst hits several heroes at once, and this needs a separate check
  during boss design.
- **Class results to re-measure:** all class and party measurements (class-balance-review.md 8) were made on this empty map; repeat them once
  obstacles and line of sight exist (class-balance-review.md 8.1).
- Single party of 4. Parties of 2 and 3 are wiped (2 heroes finish 1–2 % of levels, 3 about 50 %) because room size scales
  with party size but the boss does not.
- **Level 1** is too harsh for this model (15 HP, 10 damage per hit, so luck dominates); it stays as tutorial territory.
  **Levels 25–30** are too easy (full clear 69–80 %, against about 50 % at levels 10–20); they use extrapolated values.
- Sections 6 and 6.1 use balanced builds and the party fighter, mage, rogue, fighter. Sections 6.2 and 6.3 cover single
  levels only, with every hero built the same way.
- A run is reproducible for a given `--seed`; with 500 to 800 runs a rate has about ±1.5 to ±2 points of noise.

## 8. Open points

1. What makes a **town rest** costly (an expedition limit, a supply item, time). Without it the best choice is to cure every
   level and Wounds become a tax, not attrition.
2. Whether the cap should be harsher than the soft cap (hard cap, see section 5).
3. Make cost additive in the rules, or keep the non-linear behaviour and document it (section 3).
4. Boss design: more actions per turn, area and ongoing attacks, and a way to make a boss a real event without a wipe.
5. Level count and the size of the final dungeon boss; the loot rule on failure.
6. Party sizes below 4: scale the boss and rooms, or require a full party.
7. Keep the stacked pair near the stacked primary at level 20 and above, where attributes alone still give a large edge
   (tighten the floor or the cap from about level 20, rules.md 7.5).
8. Make a dumped attribute cost something real: more at-will attacks against Fortitude, Reflex and Will, and the statuses
   from powers-and-runes.md, which the simulator does not have yet.
9. **Monitor class mixes** (6.3): add positioning to the bot and obstacles or line of sight to the map, then rerun; a
   remaining mage advantage becomes a balance question.
10. Stacked builds and other class mixes through the campaign (rules.md 5.7 asks for this each time the tables change).

## 9. How to run

```
Ww.Blaze.Tools.BalanceRipper --probe    --level 10
Ww.Blaze.Tools.BalanceRipper --dungeon  --level 10 --party fighter,mage,rogue,fighter
Ww.Blaze.Tools.BalanceRipper --campaign --level 10 --levels 12
```

Useful switches: `--rooms`, `--door`, `--pool`, `--free`, `--surge`, `--boss`, `--roomscale`, `--wound`, `--cure`,
`--hardcap`, `--nowounds`, `--dist` (balanced, stackedprimary, stackedpair), `--mix` (all, ac, save), `--nogate`,
`--reqshift`, `--runs`, `--seed`.
