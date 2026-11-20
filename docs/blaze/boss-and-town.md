# Blaze: boss and town design (draft)

Status: **decided 2026-11-18 (section 5)**, roadmap step 6 (items 14 and 15, parts of 16 to 19), written 2026-11-18. A companion to [dungeon-runs.md](dungeon-runs.md),
[rules.md](rules.md) and [class-balance-review.md](class-balance-review.md). Everything here comes from the rules documents and the balance simulator
(`Ww.Blaze.Tools.BalanceRipper`); numbers are proposals, marked *(tunable)*. The UI design canvas is not used as a source: its dungeon counts, prices and flows are placeholders.

## 1. What this has to settle

1. **The boss** (roadmap 14): today a level boss is a champion three levels up with double HP and one attack per turn. It is a long fight, not an event.
2. **The town** (roadmap 15): a visit costs only the cure price, so the best play is to cure after every level and Wounds are a tax, not attrition.
3. Open points that depend on them: party size (16), the number of levels and the final boss (19), loot on failure (19), levels 25 to 30 (17).

## 2. The boss

### 2.1 Today

Boss = a champion 3 levels above the party with 2 × HP, plus a minion to a total of about 0.5 × party cost (dungeon-runs.md 2). It has a basic attack and one Close burst 2 with
ongoing damage, **once per fight**, and it acts once per turn. Boss room alone, generic party (fighter, mage, rogue, fighter), full HP, 800 to 1000 fights:

| Level | Win | Party HP lost | Heroes down | Rounds | Level completed (rush) | Wounds per level, of which the boss |
|---|---|---|---|---|---|---|
| 5 | 86 % | 67 % | 2.0 | 9.2 | 71 % | 4.75, 2.15 (45 %) |
| 10 | 95 % | 55 % | 1.4 | 8.1 | 83 % | 4.03, 1.63 (40 %) |
| 20 | 95 % | 60 % | 0.9 | 10.0 | 88 % | 2.36, 1.30 (55 %) |

It is beaten 95 % of the time and decides the level less than the rooms do.

### 2.2 What makes a boss an event: more actions

New simulator levers: `--bosshp` (HP factor), `--bossactions` (attacks per turn; extra actions do not move), `--bosssave` (the boss also rolls its saves at the start of its turn),
`--bossburst` (the Close burst with ongoing damage is at-will). Level completion (rush, generic party) and boss-room win, with the boss HP and actions varied:

| Boss | Level 5: done / boss room | Level 10: done / boss room | Level 20: done / boss room |
|---|---|---|---|
| today: HP × 2, 1 action | 71 % / 86 % | 83 % / 95 % | 88 % / 95 % |
| HP × 1.25, 2 actions | 58 % / 71 % | 74 % / 90 % | 76 % / 87 % |
| HP × 1.5, 2 actions | 40 % / 49 % | 60 % / 75 % | 64 % / 75 % |
| HP × 1.75, 2 actions | 22 % / 31 % | 45 % / 62 % | 52 % / 64 % |
| HP × 1, 2 actions, burst at-will | 60 % / 69 % | 65 % / 78 % | 37 % / 41 % |

- **A second action is a very strong lever**: with 2 actions the boss's HP can drop to 1.25 × (from 2 ×) and the level still gets harder by 9 to 12 points. HP × 1.5 and above is
  too hard for a level boss.
- **An at-will area burst with ongoing damage is too strong at high levels** (level 20: 37 % done, because the ongoing value is 20 and hits all heroes every turn). It would need a
  smaller ongoing value or a cooldown; it is not proposed here.
- With 2 actions at HP × 1.25 the boss causes about **45 to 65 % of all Wounds** of the level (today 40 to 55 %), and the fight is shorter (5 to 8 rounds against 8 to 10), which feels
  more like an event than a long grind.

### 2.3 Control against a boss

A control party (wizard, bard, scout, marshal) beats today's boss 99 % of the time at level 10 and 100 % at level 20, with 0.2 to 0.8 heroes down: stuns, dominations and slows
neutralize one big creature. Two actions do not change that (95 to 100 %). The option from rules.md 7.6, a save at the start and at the end of the boss's turn, costs the control party only
6 to 8 points of party HP lost (42 → 48 % at level 10, 24 → 30 % at level 20) and 0.2 heroes. It is a mild answer. Stronger answers, not measured: the boss is **immune to Dominated** and
**Stunned costs one action, not the turn**; or a boss resistance that grows by one with every control effect it has already suffered.

### 2.4 Proposal for level bosses *(tunable)*

1. A level boss has **2 actions per turn**: two attacks, the second without a move.
2. **HP × 1.25** of the champion (it was × 2).
3. **A save at the start of its turn** against statuses as well as at the end (rules.md 7.6, option 1), and **immune to Dominated**; Stunned then costs it at most one action.
4. The Close burst with ongoing damage stays once per fight.
5. Calibration target: level completed **60 to 75 % on the short route at levels 5 to 20**, the boss responsible for **about half of all Wounds**, and a boss fight of 5 to 8 rounds.
   The measured value with points 1 and 2 is 58, 74 and 76 % at levels 5, 10 and 20, so level 5 is the one to watch (it is also the weakest level today).

### 2.5 The final boss of a dungeon

*Measured 2026-11-20 (dungeon-runs.md 11.2): HP x 1.8 up to level 19 and x 1.3 from level 20 gives a fresh generic party 44 to 66 % completion.*

Not measured: the same shape with a higher stake. Proposal: **2 actions, HP × 1.5**, a second area attack, and no stun or domination at all; reward 5 × the boss room cost (a level boss pays 3 ×).
It should be the one fight where a wipe is a real possibility (win about 50 to 60 % at the party's level), and the player should know it before entering.

## 3. The town

### 3.1 Today

A visit cures all Wounds for 0.5 × the level-typical creature cost each (18 at level 10) and costs nothing else. Campaign, level 10, 12 levels in a row, rush policy (6 rooms and the boss),
300 campaigns; "town at n" = visit before a level when any hero has n Wounds; income about 396 loot per level, one creature cost = 36 (dungeon-runs.md 6.1):

| Visit rule | Levels done | Levels per visit | Net per level (income minus cure) |
|---|---|---|---|
| town at 1 Wound | 82 % | 1.1 | 327 |
| town at 2 Wounds | 82 % | 1.4 | 325 |
| town at 3 Wounds | 79 % | 1.8 | 312 |
| only after a failed level | 69 % | 3.3 | 282 |

Visiting at every Wound wins by 13 points of success and 45 loot per level over going only after a failure: there is no real choice, as dungeon-runs.md 6 target 4 says it should be.

### 3.2 A visit fee

New lever: `--visitfee x`, a fixed fee of x × the creature cost per visit on top of the cure price. Net per level (loot) for each rule:

| Fee | Town at 1 Wound | At 2 | At 3 | After a failure only | Best rule |
|---|---|---|---|---|---|
| 0 | **327** | 325 | 312 | 282 | 1 |
| 0.5 × (18) | 311 | **312** | 302 | 276 | 1 to 2 |
| 1 × (36) | 294 | **299** | 292 | 271 | 2 |
| 2 × (72) | 262 | 273 | **272** | 260 | 2 to 3 |
| 4 × (144) | 196 | 220 | 232 | **237** | after failure |

The success slope is smooth (83, 74, 69 and 56 % for 0 to 3 Wounds at the start of a level), so the optimal rule moves with the fee, as intended: a **fee of about 1 to 2 × the creature cost** (36 to 72 at level 10,
9 to 18 % of one level's income) makes "cure at 2 or 3 Wounds" the best rule and leaves "cure at every level" a close second, which is a real decision. At 4 × staying out wins, which turns
Wounds into attrition with a high price for the visit.

### 3.3 Other ways to make a visit cost something (not measured)

| Idea | What it does | Concern |
|---|---|---|
| Fixed visit fee (3.2) | Pure loot, a tunable dial | Another price to explain; the same fee at every level |
| Cure price per Wound grows (1×, 2×, 3× the base) | Curing one Wound is cheap, curing three is dear | Rewards curing early, which is what we want to discourage |
| Expedition limit | At most n visits per dungeon | Hard stop, awkward for a player who has just failed |
| Time pressure | Each visit lets the unfinished dungeon recover (more or harder rooms next level) | Needs a world model first |
| Wounds only cured at a temple that is far away | Travel as a cost | Needs the world map design |

Recommendation: **the visit fee**, because it is one number, it is measured, and the others need systems that do not exist yet.

## 4. Smaller points

- **Party size (16).** Rooms scale with party size but the boss does not, so parties of 2 and 3 are wiped. Simplest rule: **a party is always 4 heroes**. If smaller parties are allowed, the
  boss has to scale: 2 actions only at 3 or 4 heroes, and HP × 0.4 per missing hero.
- **Level 1 is harsh, levels 25 to 30 are too easy (17).** The boss proposal helps the top end (2 actions matter more where heroes have more HP), but this needs its own pass once the schedule above
  level 20 has real content.
- **Cost is not additive (18).** Kept as measured (dungeon-runs.md 3): rooms stay at 1 to 2 monsters for 4 heroes, and the boss is the one place where a bigger budget is spent.
- **Loot on failure (19).** Open: lose it all (the current assumption), lose half, or keep what the party carried out. Not measured.
- **Number of levels, dungeons and the final boss (19).** Open and the user's decision: how many dungeon levels make the game, how they map to hero levels 1 to 30, and where final bosses sit.

## 5. Decisions (2026-11-18)

| Item | Decision |
|---|---|
| Level boss | **2 actions per turn, HP × 1.25** of the champion (it was × 2, one action). The Close burst with ongoing damage stays once per fight. |
| Boss and control | **A save against statuses at the start of its turn as well as the end, immune to Dominated, and a Stun costs it at most one action.** Only the save was measured on its own (mild); the immunity and the one-action stun are in the simulator but not measured against control parties. |
| Town visit | **A fixed fee per visit of 1 to 2 × the level-typical creature cost**, on top of the cure price; the simulator uses **1.5 ×** (54 at level 10). *(tunable)* |
| Party size | **Always 4 heroes.** Smaller parties are out of scope; rooms and boss are tuned for four. |
| **Revised 2026-11-20** (roadmap 17, dungeon-runs.md 6.4) | The boss comes **alone** (no minion), HP x 1.0 (x 1.15 from level 25), **+3 levels up to level 19 and +6 from level 20 (no cap at 30), hitting for the damage tier of the party's level**. Completion on the short route is 83 to 95 % (was 33 to 97 %), a wipe at the boss 5 to 10 %. The two actions, the start-of-turn save and the Dominated immunity stay. Levels 1 to 5 are an authored prologue (dungeon-runs.md 10); a party is 4 heroes from level 6. |
| Open for later | The number of levels and dungeons, the final boss (2.5 is a proposal only), loot on failure, levels 1 and 25 to 30. |

The simulator follows these decisions by default (`--oldboss` and `--visitfee 0` give the earlier behavior). With the new boss: level completed 58, 74 and 76 % at levels 5, 10 and 20 on the
generic party (it was 71, 83 and 88 %); earlier tables in [dungeon-runs.md](dungeon-runs.md) use the old boss.

## 6. How to run

```
Ww.Blaze.Tools.BalanceRipper --probe    --level 10 --bosshp 1.25 --bossactions 2
Ww.Blaze.Tools.BalanceRipper --dungeon  --level 10 --bosshp 1.25 --bossactions 2 --bosssave
Ww.Blaze.Tools.BalanceRipper --campaign --level 10 --levels 12 --visitfee 1
```
