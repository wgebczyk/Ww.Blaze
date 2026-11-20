# Blaze: level progression schedule (draft)

Status: **draft for tuning**, a companion to [rules.md](rules.md), [classes.md](classes.md), [races.md](races.md) and
[powers-and-runes.md](powers-and-runes.md). Nothing here is simulated. It replaces the placeholder schedule on every class page
(attacks at 1, 1, 5, 10, 20; passives at 1, 5, 15) if accepted.

## 1. Problem with the current schedule

- Class powers arrive at levels 1 (3 items), 5 (2), 10, 15, 20 and then **nothing for levels 21–30**.
- 15 of 30 levels bring nothing but attribute points; the weapon step (level 6) and the conditional-damage step (level 7) cluster.
- Attacks are gained only at levels 1, 5, 10, 20, so power tiers 3, 4 and 6 (levels 11–19, 25–30) are never used by a class attack.

## 2. Goals

1. A class event every **2nd or 3rd level**, never a gap longer than 3 (not every level needs one).
2. No more encounter powers than needed (encounter powers already dominate, class-balance-review.md 5): most new events are
   **passives or power upgrades**, not attacks.
3. Use every tier 1–6.
4. All classes share the schedule (balance first); class identity lives in the content, not in the timing.

## 3. Class schedule

| Level | Event | Notes |
|---|---|---|
| 1 | attack, attack, passive 1 | as now |
| 3 | **passive 2** | moved from level 5 (small, defensive or conditional) |
| 5 | **attack 3** | tier 1 |
| 8 | **upgrade 1** | see 3.1 |
| 10 | **attack 4** | tier 2 |
| 12 | **upgrade 2** | |
| 15 | **passive 3** | as now |
| 18 | **upgrade 3** | |
| 20 | **attack 5** | the capstone, tier 5, as now |
| 23 | **upgrade 4** | |
| 26 | **attack 6** | new, tier 6: a second capstone (uses the unused top tier) |
| 29 | **passive 4** | the endgame passive; a choice from a short list is an option |

Gaps between events: 2, 2, 3, 2, 2, 3, 3, 2, 3, 3, 3 (always 2 or 3). Attacks beyond the basic one: **2 at level 1, 3 at 5, 4 at 10, 5 at 20,
6 at 26** (rules.md 5.5 gains one line). Passives: 4 by level 30.

### 3.1 Upgrade (new)

An **upgrade** lets the player pick one power they already have; it gains **+1 socket** (a power may hold at most 6, one per rune
category, powers-and-runes.md 4). This answers powers-and-runes.md open point 1 (powers do gain sockets, by upgrade, not
automatically). Four upgrades by level 30; total sockets on class attacks are about 13 at level 20 (10 now) and 20 at level 30.
Alternative forms to test: the upgrade adds a fixed small rider instead of a socket, or lets the player swap a power for another.

## 4. Number steps

The current steps are flat additions to powers (rules.md 3.4, 3.3). One move de-clusters levels 6 and 7 and fills a dry level:

| Step | Now | Proposed |
|---|---|---|
| Conditional damage passive +5 → +10 (and Verdant Calm 3 → 5) | level 7 | **level 9** |

The rest stays: weapon tiers at 6, 11, 15, 20, 25; armor tiers at 1, 4, 7 … 28; heal 10 at 4 and 20 at 13; ongoing 10 at 10
and 20 at 16; aura radius at 4, 10, 20.

## 5. Race events (options)

Races add nothing after level 1 except aura radius (4, 10, 20). Optional, to give the race layer a pulse on dry levels:

| Level | Event |
|---|---|
| 14 | the aura gains its rune socket (races.md 4 proposes one from level 1; alternative: none before 14) |
| 24 | a second aura socket, or a second small aura effect from a short list |

Also fix Thornbark's bands: 2 at levels 1–3, 1 at 4–15, 4 from 16 is not monotone (races.md 3).

## 6. Result

Levels with any event (class, number step, gear or race option):

| Levels | Dry (attribute points only) |
|---|---|
| 1–10 | 2 |
| 11–20 | 14, 17 |
| 21–30 | 21, 27, 30 |

Six dry levels, never two in a row, against 15 now (without the race options 14 and 24 are also dry).

## 7. Status

Accepted into the docs: the nine class pages, rules.md 3.4 and 5.5, classes.md 4 and races.md (Verdant Calm) follow this
schedule. The level-26 attacks and level-29 passives are first proposals. **The balance simulator follows this schedule** (checked
2026-11-18): passives at 1, 3, 15 and 29, attacks at 1, 1, 5, 10, 20 and 26, the conditional-damage step and Verdant Calm at level 9
(Verdant Calm was still at 7 and is fixed), and the gear, heal, ongoing and aura-radius steps of section 4. Not simulated: **upgrades**
(they are rune sockets, and the simulator has no runes yet; see [powers-and-runes.md](powers-and-runes.md)), and the passives that need
marks or positioning (Duelist Steady Stance and Poise, Scout Evasive Roll, Wizard Spell Mastery; roadmap step 5).

## 8. Needs checking

1. ~~**Upgrade value.**~~ **Checked 2026-11-20** (powers-and-runes.md 5.4): essence income covers the four extra sockets (6 to 15 points of spend); with re-forging at the tier steps levels 18 to 20 are tight. No change.
2. **Attack 6 at 26** adds an encounter power at the levels the simulator covers least; price it with the level-25+ weapon table.
3. **Passive 2 at level 3** must stay small; the current level-5 passives (Slip Away, Warding Prayer, Steady Stance) may be too good
   for level 3 in Light and Cloth armor, where they fill the AC gap.
4. **Level-29 passive** could be a choice from a list instead of a fixed power.
5. Moving the step to level 9 changes the level 7–8 hit damage (about −20 % for the conditional classes); recheck the early levels.
6. Class-specific timing (for example support classes getting upgrades earlier) is left out on purpose.
