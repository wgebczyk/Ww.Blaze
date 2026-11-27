# Blaze: dungeon runs, surges and wounds (draft)

Status: **draft for tuning**, a companion to [rules.md](rules.md). Numbers marked *(tunable)* are starting values found with the
balance simulator (`Ww.Blaze.Tools.BalanceRipper`, modes `--probe`, `--dungeon`, `--campaign`), not settled rules.
Powers and runes are out of scope here (see [powers-and-runes.md](powers-and-runes.md)).

## 1. Idea in one paragraph

A party goes through a **dungeon level**: a row of rooms and a level boss. HP is **not** restored between rooms. The party heals
with **surges**, a limited resource. A hero who drops to 0 HP gains a **Wound**, a lasting penalty that is cured in town or at
the temple for a price. The boss can be reached before the whole level is cleared, so the party decides how many rooms to clear
for loot against the risk of losing. Several levels make a dungeon with a final big boss; **levels 1 to 5 are a prologue** (section 10): the party grows from one hero to four and
reaches town. The rules of sections 2 to 9 apply from level 6.

## 2. Level structure

| Element | Rule |
|---|---|
| Rooms | **8–12** per level, simulated with 10 and 12 *(tunable)* |
| Boss door | opens after **6** rooms are cleared *(tunable)*; the party may clear more rooms before using it |
| Room content | level-typical creatures only, **1–2 monsters for a party of 4** (see 3) |
| Boss room | **Since 2026-11-20 (roadmap item 17):** the boss comes **alone** (no minion), **2 actions per turn**, a start-of-turn save and immunity to Dominated (boss-and-town.md). It has the attack bonus, defenses and HP of a champion **3 levels above the party up to level 19 and 6 levels above from level 20** (HP x 1.15 from level 25), but **hits for the damage tier and ongoing value of the party's own level** (a level-12 boss does not hit for 20 against a party with 15-damage weapons). Calibrated for about 90 % completion on the short route; the earlier rule (champion +3, HP x 1.25, a minion from level 17, damage of its own level, level cap 30) is what section 6 measured (`--oldboss` is close to it) |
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
- Surges are spent between fights, **and one per hero per fight as a standard action** (heals 25 %, decided 2026-11-20, section 12).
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

### 6.4 Wipe rate and levels 25–30 (roadmap item 17, 2026-11-20)

The wipes of section 6.1 (10–30 % of levels) were almost all **boss wipes** (rooms: 0–9 %), and they came in lumps: the short route finished 33 % of
level 18, 44 % of level 3 and 97 % of level 28 (old boss). Three causes, each fixed in the boss rule of section 2:

1. **The minion.** A boss room is budgeted at 0.5 x party cost; from level 17 the rounding adds one minion next to the boss, and a minion beside a
   two-action boss is much worse than its cost (levels 17 to 21 dropped to 33-68 %). The boss now comes alone.
2. **Damage tiers above the party.** Monster damage steps (10/15/20/25/30/35) at the same levels as weapon tiers, so a boss three levels up hits
   one tier harder than the party's weapons, and its ongoing damage doubles at level 16 while hero HP grows smoothly (levels 3 to 5, 8 to 10, 12 to 14,
   17 to 19). The boss now uses the damage tier and ongoing value of the party level.
3. **Heroes outgrow a +3 boss at level 20 and above** (fifth attack at 20, sixth at 26, passive at 29, gear tiers 5 and 6); the boss was also capped at level 30.
   From level 20 it is **+6 levels** (not capped), and **HP x 1.15** from level 25.

Results, generic party fighter, mage, rogue, fighter, short route (6 rooms and the boss), 500 to 600 runs per level (about +-2 points):

| Levels | Before | After | Boss wipes after | Full clear (10 rooms) after |
|---|---|---|---|---|
| 6–9 | 63–77 % | 79–89 % | 7–14 % | 33–46 % |
| 10–19 | 33–83 % (level 18: 33 %) | 87–95 % | 3–10 % | 44–66 % |
| 20–24 | 68–77 % | 83–94 % (level 20: 87, level 21: 83) | 6–16 % | 47–66 % |
| 25–30 | 80–97 % | 88–95 % | 5–12 % | 60–76 % |

Campaign (12 levels in a row, town at 1 Wound, cure 0.5 x, visit fee 1.5 x): levels done **80 %** at level 6, **90 %** at 10, **82 %** at 20 and **92 %** at 30; with the
wipe-only visit rule 70, 79, 70 and 80 %. Forced trips home are 8–20 % of levels (they were 16–30 %). Wounds from the boss stay at about a third to a half of
the level's Wounds (0.7 to 1.8 per level), so the boss is still the event of the level, but it now ends the level in a wipe about 5 to 10 % of the time.

Open from it: levels 20 and 21 are a dip (83-87 %) and level 6 the lowest (79 %, rooms wipe 7 %); the rooms of levels 25–30 are still easy (0 % room wipes,
full clear 60-76 %) because monsters have one or two powers against the heroes' five or six (rules.md 3.4 lists 4 at level 20), and bigger rooms
cannot fix it (cost is not additive: rooms x 1.2 already wipe 8-14 % of runs). Giving high-level monsters more powers is the proper fix and is not done.

## 7. Known limits of the simulation

- The map is an **empty 16 × 16 grid** (no obstacles, no line of sight), so ranged heroes kite freely. This probably inflates
  mages (6.3).
- The bot has **no positioning or protection** of weak heroes, no healing in combat, and the **boss has one attack per turn**.
  The boss design is rough: its ongoing damage in a Close burst hits several heroes at once, and this needs a separate check
  during boss design.
- **Class results to re-measure:** all class and party measurements (class-balance-review.md 8) were made on this empty map; repeat them once
  obstacles and line of sight exist (class-balance-review.md 8.1).
- Single party of 4 from level 6. Parties of 2 and 3 are wiped by the regular rule (2 heroes finish 1–2 % of levels, 3 about 50 %); the prologue (section 10) has its own authored levels for parties of 1 to 3.
- **Level 1** (15 HP, a frail caster only 5, against 10 damage per hit) and **levels 25–30** were out of line; both are settled in section 10 and section 6.4. Levels 25–30 use extrapolated values.
- Sections 6 and 6.1 use balanced builds and the party fighter, mage, rogue, fighter. Sections 6.2 and 6.3 cover single
  levels only, with every hero built the same way.
- A run is reproducible for a given `--seed`; with 500 to 800 runs a rate has about ±1.5 to ±2 points of noise.

## 8. Open points

1. What makes a **town rest** costly (an expedition limit, a supply item, time). Without it the best choice is to cure every
   level and Wounds become a tax, not attrition.
2. Whether the cap should be harsher than the soft cap (hard cap, see section 5).
3. Make cost additive in the rules, or keep the non-linear behaviour and document it (section 3).
4. Boss design: more actions per turn, area and ongoing attacks, and a way to make a boss a real event without a wipe.
5. ~~Level count and the size of the final dungeon boss; the loot rule on failure~~ **Decided 2026-11-20 (section 11):** five dungeons after the prologue, a measured final boss, a failed level keeps half the loot.
6. ~~Party sizes below 4~~ **Decided 2026-11-20:** only in the prologue (section 10), with authored levels; from level 6 a party is 4.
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
Ww.Blaze.Tools.BalanceRipper --prologue --party fighter,mage,rogue,fighter
```

Useful switches: `--bossoffset`, `--bosshp`, `--boss`, `--monsterhp`, `--plevel` (prologue), `--rooms`, `--door`, `--pool`, `--free`, `--surge`, `--boss`, `--roomscale`, `--wound`, `--cure`,
`--hardcap`, `--nowounds`, `--dist` (balanced, stackedprimary, stackedpair), `--mix` (all, ac, save), `--nogate`,
`--reqshift`, `--runs`, `--seed`.

## 10. The prologue: levels 1 to 5 (decided 2026-11-20)

The regular rules cannot run levels 1 to 5: a hero has 15 HP (a frail caster 5), a typical monster hits for 10, equal-cost fights are lost, and a
party of fewer than four is wiped by rooms and a boss that assume four (section 7). The short-route completion with the regular rule was
39, 69, 44, 66 and 57 % for levels 1 to 5. These levels are therefore **authored**: the party **assembles** while the player learns the game,
and the prologue ends when it **reaches town**.

| Level | Party | Content |
|---|---|---|
| 1 | **1 hero** (the player's) | 3 rooms of single **minions** (HP x 0.25, damage x 0.2), a boss with HP x 0.4 and one action; every surge heals fully |
| 2 | 2 (a second hero joins) | 5 rooms of minions (HP x 0.7, damage x 0.9), a boss one level up, HP x 0.9, one action |
| 3 | 3 (a third joins) | 5 rooms of minions (HP x 0.8, damage x 0.9), a boss one level up, two actions |
| 4 | 4 (the party is complete) | the regular rule: 6 rooms, a boss three levels up, alone, two actions |
| 5 | 4 | the same; **the party reaches town** after the boss |

**Revised 2026-11-27: the town is the hub, levels 2 to 4 are quests.** The party reaches the town after **level 1** (hero 2 joins first). The town starts with the
**Temple, Forge and Party hall locked** (the Stash is open); each locked place has one quest, a prologue level played **from the town in any order**. A finished quest unlocks its place,
and a hero joins after the first two. The levels above keep their tuning by **party size** (the first quest done is played at the "level 2" row, the second at "level 3", the third at "level 4"), so
the table and its measurements still hold; only the place a quest opens differs. Leaving the town is blocked until the three quests are done; then the road out opens to level 5 (the last prologue level).
Wounds and the visit fee start **once the Temple is open** (before that: no Wounds, a free retry); loot and essence are kept as the result screen shows them, from level 1 on. From level 5 on everything counts. The design brief for the screens is
[implementation/design-brief-town-quests.md](implementation/design-brief-town-quests.md).

Common rules (until the Temple is open): **no Wounds** (nothing to cure them yet), HP is restored between levels, and a wipe is a **free retry** of the level (nothing is
lost, nothing is paid). Heroes join in a fixed order (a rescue or recruitment in the story). Joining at the start of levels 2, 3 and 4
(party 1, 2, 3, 4, 4) is a proposal; other schedules can be tried with `--plevel` (party size is the ninth field).

Measured with `--prologue` (3000 runs per level, heroes join as fighter, mage, rogue, fighter):

| Level | Party | First-try completion | Attempts | Wipes in rooms / at boss | Heroes down per attempt |
|---|---|---|---|---|---|
| 1 | 1 | 95 % | 1.05 | 5 % / 0 % | 0.1 |
| 2 | 2 | 90 % | 1.11 | 5 % / 5 % | 1.9 |
| 3 | 3 | 93 % | 1.08 | 5 % / 2 % | 1.5 |
| 4 | 4 | 94 % | 1.06 | 1 % / 5 % | 3.7 |
| 5 | 4 | 92 % | 1.08 | 1 % / 7 % | 4.1 |

A prologue without one wipe happens 69 % of the time; the expected number of attempts is 5.4 for five levels. Level 1 depends on the class of the lone first hero:
with each of the nine classes it is finished 82 to 100 % of the time (frail Mage 82 %, Sorcerer 86 %, Wizard 87 %; Fighter and Duelist 95 %, Scout and Cleric 100 %).
Other join orders give 56 to 70 % for the whole prologue; the weakest step is a Rogue and Mage duo at level 2 (75 %).

Why level 1 needs minions: a solo Fighter wins only 63 % of a fight against one typical monster and loses 68 % of its HP. A frail caster
dies to one hit, so the root problem is the flat frail penalty (roadmap item 8): a percentage or a floor would help every level, not only the first.

Not simulated: the recruiting itself (where heroes are found, whether the player chooses them), the tutorial text, and loot. The numbers are tuned for the generic
archetypes and the nine classes as the first hero; rerun `--prologue` (with `--party`) when class powers change.

## 11. Level count, final boss and loot on failure (roadmap item 19, **decided 2026-11-20**: five dungeons and keep half the loot confirmed by the user)

### 11.1 Level count and dungeons

Hero levels are 1 to 30 and one dungeon level is played per hero level (the simulator's assumption: a level is the unit of both). The prologue (section 10)
is levels 1 to 5. The remaining **25 levels make five dungeons**, cut at the weapon-tier bands of rules.md 5.4 so that a dungeon is one gear era
and the final boss is the gate to the next tier:

| Dungeon | Levels | Length | Final boss at level |
|---|---|---|---|
| Prologue | 1–5 | 5 | (the town, section 10) |
| 1 | 6–10 | 5 | 10 |
| 2 | 11–14 | 4 | 14 |
| 3 | 15–19 | 5 | 19 |
| 4 | 20–24 | 5 | 24 |
| 5 | 25–30 | 6 | 30 (the last boss of the game) |

A dungeon of 4 to 6 levels is 4 to 6 short routes of 6 rooms and a boss, that is about 5 to 8 sittings of a few minutes each (an assumption, not measured).
A town visit between levels stays possible (boss-and-town.md 3); the final boss is entered from the last level's boss door like any boss.

### 11.2 The final boss

The final boss of a dungeon takes the place of that level's boss (boss-and-town.md 2.5, now measured). Simulator `--finalboss`: the level-boss rule plus a **second area attack**
(burst 2, once per fight, against Reflex), **immune to Stunned as well as Dominated**, **HP x 1.8 up to level 19 and x 1.3 from level 20** (where the level boss is already six levels up),
reward **5 x** the boss room cost (a level boss pays 3 x). Generic party, short route, full HP at the start (the player knows it is coming and cures first), 800 runs per row:

| Level | Final boss: level finished | Wipe at the boss | Wounds per run, of which the boss | Level boss for comparison |
|---|---|---|---|---|
| 10 | 51 % | 47 % | 5.0, 2.7 | 91 % |
| 14 | 55 % | 42 % | 4.8, 2.6 | 92 % |
| 19 | 66 % | 32 % | 3.8, 2.2 | 95 % |
| 20 | 44 % | 55 % | 4.0, 3.0 | 87 % |
| 24 | 63 % | 37 % | 3.4, 2.3 | 94 % |
| 30 | 57 % | 43 % | 3.5, 2.7 | 98 % |

This meets the proposal of boss-and-town.md 2.5 (a win of about 50 to 60 % for a fresh party; the table is 44 to 66 %, level 20 the low point and level 19 the high one).
A class mix with control or healing will do better and the HP factor needs a class-aware re-check. With the final boss a failed level costs a trip home (the regular rule); the loot of the level
follows 11.3. The player should be told before entering that this is the gate boss.

### 11.3 Loot on failure

`--dungeon` now prints the net per run (loot kept minus the cure price of the Wounds gained) for three rules. Level 10 / level 20, 600 runs, loot of a failed level kept at 0, 50 and 100 %:

| Policy | Done | Keep 0 | Keep 50 % | Keep 100 % |
|---|---|---|---|---|
| rush (6 rooms) | 91 % / 86 % | 378 / 1714 | 392 / 1817 | 405 / 1920 |
| clear 8 | 75 % / 70 % | 345 / 1578 | 395 / 1865 | 446 / 2152 |
| clear all 10 | 51 % / 47 % | 224 / 1026 | 337 / 1632 | 450 / 2237 |
| clear all, stop at 25 % of the pool | 88 % / 79 % | 418 / 1847 | 437 / 2021 | 457 / 2196 |

- **Lose everything (the current assumption):** the best choice is to stop at about a quarter of the pool (or to rush); a full clear is a bad bet (224 against 418). A real decision, as dungeon-runs.md 6 target 3 wants.
- **Keep 100 %:** a full clear becomes the best choice (450 against 405): there is no risk to weigh and the "how many rooms" decision disappears.
- **Keep 50 % (recommended):** the careful policies stay best (437 against 337 for a full clear) so the decision survives, while a wipe stops being all-or-nothing. With wipes now at 5 to 10 % of short routes
  (6.4) the difference for a careful player is small (+14 to +20 at level 10), so this is about feel and a gentler failure, not about balance.

Proposal: **a failed level keeps half the loot of the rooms already cleared**; the boss reward is paid only for a boss that is killed. Essence follows the same rule (powers-and-runes.md 5.4 assumed it is lost).

### 11.4 Open

- 11.1 (one dungeon level per hero level, five dungeons) and 11.3 (a failed level keeps half the loot) are **confirmed**; 11.2 is measured on the generic party only.
- The last boss of the game (level 30) is the same rule as a dungeon's final boss; a harder or multi-phase fight is a content decision.
- How fast a hero levels (one level per completed dungeon level) is an assumption of all the loot and essence tables.

## 12. Combat action economy: surges in a fight (decided 2026-11-20)

Roadmap item 23 (new). Section 4 says "none in combat in v0". New simulator switches `--wind off|minor|standard`, `--windat x`, `--windrevive`: a hero at or below 35 % of its maximum HP may spend **one pool surge** during the fight
(heals 25 % of max HP), **once per hero per fight**; the surge is a **minor action** (the hero still moves and attacks) or a **standard action** (it costs the hero's turn). `--windrevive` lets a hero next to a downed ally revive it the same way.
Generic party, short route (6 rooms and the boss), 800 runs per cell; the level completed / wipe in a room / wipe at the boss, and Wounds per run (of which the boss):

| Level | Rule | Done | Wipe room / boss | Wounds | Full clear (10) |
|---|---|---|---|---|---|
| 6 | none | 81 % | 8 / 10 | 4.1 (1.2) | 35 % |
| | minor | 85 % | 4 / 11 | 3.2 (1.1) | 39 % |
| | **standard** | 79 % | 7 / 13 | 3.6 (1.2) | 35 % |
| | minor + revive | 87 % | 3 / 10 | 2.5 (0.9) | 41 % |
| | standard + revive | 81 % | 7 / 12 | 2.9 (1.0) | 34 % |
| 10 | none | 91 % | 2 / 7 | 3.4 (1.0) | 51 % |
| | minor | 93 % | 1 / 6 | 2.3 (0.9) | 54 % |
| | **standard** | 90 % | 2 / 7 | 2.8 (1.0) | 46 % |
| | minor + revive | 94 % | 1 / 5 | 1.7 (0.6) | 57 % |
| | standard + revive | 92 % | 3 / 6 | 2.0 (0.8) | 47 % |
| 20 | none | 78 % | 2 / 20 | 3.4 (1.7) | 42 % |
| | minor | 87 % | 0 / 12 | 1.9 (0.9) | 45 % |
| | **standard** | 84 % | 1 / 15 | 2.2 (1.0) | 39 % |
| | minor + revive | 88 % | 0 / 12 | 1.5 (0.8) | 46 % |
| | standard + revive | 83 % | 1 / 16 | 1.8 (1.0) | 40 % |
| 30 | none | 95 % | 0 / 4 | 2.2 (0.9) | 62 % |
| | minor | 97 % | 0 / 3 | 1.3 (0.6) | 67 % |
| | **standard** | 96 % | 0 / 4 | 1.4 (0.7) | 63 % |
| | minor + revive | 97 % | 0 / 3 | 0.9 (0.3) | 68 % |
| | standard + revive | 96 % | 0 / 4 | 1.0 (0.4) | 64 % |

Pool use barely changes (88 to 98 % of the pool in every row): the surges move from between fights into the fight, they do not add.

Findings:

- **The effect is on Wounds, not on completion.** A minor-action surge cuts Wounds per level by 25 to 45 % (level 10: 3.4 to 2.3) and adds 2 to 9 points of completion (the most at level 20, where the boss fight was the weak spot). That would undo the
  Wound calibration of dungeon-runs.md 6 (about one Wound per hero per level) and the town economy of boss-and-town.md 3.
- **A standard-action surge** (the hero gives up its attack) is calibration-neutral on completion (−2 to +6 points, level 10: 90 against 91) and still cuts Wounds by 15 to 35 %. It is a real decision (heal or attack), which is the reason to prefer it.
- **Revive** (a hero next to a downed ally): the table's revive rows are **superseded by 12.1**: they counted Wounds from the state at the end of the fight, so a revived hero looked as if it had never gone down. Corrected, revive is worth nothing.

Decided 2026-11-20: **a hero may spend one pool surge during a fight as its standard action (heals 25 % of max HP), once per hero per fight; no revive in a fight.** Wounds fall by about a fifth to a third (level 10: 3.4 to 2.8 per run, 0.7 per hero), which is within the
accepted range of dungeon-runs.md 6, so the Wound penalty and the cure price are left as they are.

Interface consequences: the hero's turn has one more action button (use a surge) that replaces the attack, the surge pool is visible in combat, and the action is greyed out for a hero that already used it this fight.

Not measured: the minor action as a general action type (only the Minor action rune of powers-and-runes.md 3.1 mentions it; no rule defines it), reactions, and a smarter bot (the bot surges at 35 % HP without looking at the enemy's damage). The threshold 35 % is not tuned.

## 13. The turn: minor action and reactions (decided 2026-11-20)

Roadmap item 23, second part. The rules left two things open: the **minor action** (mentioned by the Dazed and Stunned rules and by the Minor action rune, never defined) and **reactions** (many class passives, each with its own limit). The turn structure is now written in rules.md 2.0.

**Minor action.** The rule is narrow on purpose: the only minor action is a power that carries the Minor action rune, used **in addition** to the standard action (`Minor()` in the simulator; the bot uses it first, without moving). The rune was priced a flat −7 hit damage. Measured (`--runes --runeusage encounter`, worth / price; 1 = fair):

| Price | Level 5 | 10 | 15 | 20 | 25 |
|---|---|---|---|---|---|
| −7 flat (as written) | 1.16 | 2.09 | 2.73 | 4.04 | 4.83 |
| −10 | 1.11 | 1.50 | 1.90 | 2.98 | 2.68 |
| −14 | 1.08 | 1.27 | 1.23 | 2.14 | 2.07 |
| **hit damage down to the floor of 5** (−7, −12, −22, −27, −32) | **1.16** | **1.30** | **1.00** | **1.36** | **0.79** |
| two thirds of the hit | 1.14 | 1.34 | 1.13 | 1.66 | 1.28 |

An extra attack is worth about 0.7 to 0.9 of a power's hit damage at every level, so a flat price is far too cheap at high levels (4.8 times its price at level 25). The **floor price** (the same as the one-turn Stun of powers-and-runes.md 8.4) is within the ±35 % tolerance
at every level; the rune is adopted at that price. It makes the power a plain 5-damage extra attack, which is the point: the minor action is for the effect (a status, a heal, a movement), not for damage.

**Reactions.** `--onereaction`: a creature has one reaction per round in all instead of one per reaction power (a once-per-fight reaction also uses it). Own-slot win points of Duelist, Marshal, Assassin, Scout, Bard, Sorcerer and Cleric at levels 5, 10, 20 and 26 (2500 fights):
**no class moves by more than 0.2 points** (Duelist 10.3 → 10.1 and Bard 18.5 → 18.3 at level 20, the only changes). Heroes almost never have two reactions ready for the same attack. So the simple rule costs nothing and it keeps the interface to one reaction prompt per round.

Decided 2026-11-20: **one minor action (a Minor action power only) and one reaction per creature per round** (rules.md 2.0); the Minor action rune priced to the floor of 5.

Not measured: reactions against several attackers in a round (a boss's two actions), a smarter bot for reactions, the interaction of Dazed with a minor action, and whether a player-controlled reaction (asked each time) changes the numbers.

### 12.1 Revive in a fight (decided 2026-11-20: no)

A Wound is gained when a hero **drops to 0 HP**, also if it is revived later in the same fight (the simulator now records the drop, `DownedInFight`; before, it looked at the HP at the end of the fight, which let a revive erase the Wound). With that fixed,
`--windrevive` (a hero next to a downed ally revives it for a surge and its standard action) and `--windreviverange 5` (any ally within 5 squares) against the decided rule (a self-surge only), generic party, short route, 1000 runs:

| Level | Self surge only | Revive next to it | Revive within 5 squares | Without any surge in a fight |
|---|---|---|---|---|
| 6 | 79 %, 3.65 Wounds | 81 %, 3.44 | 81 %, 3.23 | 81 %, 4.11 |
| 10 | 91 %, 2.69 | 92 %, 2.58 | 89 %, 2.50 | 91 %, 3.42 |
| 20 | 84 %, 2.21 | 85 %, 2.15 | 84 %, 2.18 | 78 %, 3.38 |
| 30 | 96 %, 1.43 | 96 %, 1.37 | 96 %, 1.37 | 96 %, 2.15 |

A revive changes completion by at most 2 points and Wounds by at most 0.2 per run: it adds an adjacency or range rule, a target prompt and a second use of the surge pool for no gain. **Decision: no revive in a fight.** A downed hero stays down for the rest of the fight and is revived by a surge afterwards (section 4), as before.
Note: the Wound counts of the 2026-11-20 tables that used the earlier end-of-fight rule (sections 12 and 6.4) were slightly low for heroes revived in a fight by Last Rite or healers; the completion numbers are unaffected.
