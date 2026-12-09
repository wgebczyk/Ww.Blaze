# Blaze: Sorcerer (draft)

Status: **draft for tuning**, a class page for [classes.md](../classes.md). Pricing follows [rules.md](../rules.md) 3.3 and 5.5,
sockets and runes follow [powers-and-runes.md](../powers-and-runes.md). **Every power below is a first proposal; the damage,
levels, passives and effects need tweaking and tuning with the balance simulator.** Numbers marked *(tunable)* are starting values.

## 1. Summary

| Item | Value |
|---|---|
| Archetype | Mage (Mind + Might, Cloth armor, weak save: Reflex) |
| Role | offense |
| HP adjustment | frail (−10) |
| Attack attributes | all: Mind |
| Weapon of choice | innate power; a focus is the implement (follows the weapon rules, free of requirements, rules.md 5.4) |
| Identity | single-target blasts and ongoing damage; a glass cannon that burns one enemy at a time |

**W** below is the basic hit damage of the hero's weapon tier: 10 at levels 1–5, 15 at 6–10, 20 at 11–14, 25 at 15–19,
30 at 20–24, 35 at 25–30 (rules.md 5.4). Ranged attacks are priced −2 against melee, encounter +2 (rules.md 3.3). Hit damage is never
below 5 (powers-and-runes.md 3).

## 2. Basic attack

**Arcane Bolt**: Ranged vs AC, hit damage **W − 2** (8 at level 1), range 10, at-will, no sockets (powers-and-runes.md 2).
The basic attack is Ranged instead of Melee, priced like any Ranged attack (rules.md 5.1).

## 3. Attacks

Count beyond the basic attack follows rules.md 5.5: 2 at level 1, 3 at level 5, 4 at level 10, 5 at level 20, 6 at level 26 *(tunable)*.
Sockets equal the power's tier (levels 1–5 tier 1, 6–10 tier 2, 11–14 tier 3, 15–19 tier 4, 20–24 tier 5, 25–30 tier 6).

| Level | Power | Usage | Kind and target | Hit damage | Effect | Pricing | Sockets |
|---|---|---|---|---|---|---|---|
| 1 | **Searing Bolt** | at-will | Ranged vs Reflex, range 10 | **W − 2** (8) | none, a plain blast | −2 Ranged | 1 (tier 1) |
| 1 | **Smoldering Bolt** | encounter | Ranged vs Fortitude, range 10 | **W − 5** (5, the floor, at level 1); attack +2 | ongoing 5, save ends | +2 encounter, −2 Ranged, −5 ongoing | 1 (tier 1) |
| 5 | **Frost Lance** | encounter | Ranged vs Fortitude, range 10 | **W − 1** (9) | slowed, save ends | +2 encounter, −2 Ranged, −1 slowed | 1 (tier 1) |
| 10 | **Immolate** | encounter | Ranged vs Reflex, range 10 | **W − 6** (9); attack +2 | ongoing 10, save ends | +2 encounter, −2 Ranged, −6 ongoing | 2 (tier 2) |
| 20 | **Twin Bolts** | encounter | Ranged vs AC, two attacks, range 10 | **W − 4 each** (26 + 26); attack −1 on each | multi-attack | +2 encounter, −2 Ranged, −4 multi | 5 (tier 5) |
| 26 | **Disintegrate** | encounter | Ranged vs AC, range 10 | **W** (35) | none, a plain blast | +2 encounter, −2 Ranged | 6 (tier 6) |

Notes:

- **Ongoing** damage follows the usual steps (5 up to level 9, 10 from level 10, 20 from level 16). Smoldering Bolt's ongoing value
  changes with level (hit damage W − 5, W − 6 from ongoing 10, W − 9 from ongoing 20), and Immolate rises to ongoing 20 at level 16 with hit damage W − 9.
- **Changed 2026-11-19: no ongoing on an at-will** (class-balance-review.md 8.9). The class used to have Smoldering Bolt as an at-will with ongoing 5 at the floor hit of 5, and an
  encounter Arcane Surge (W, plain). Ongoing damage of the same kind does not stack, so a lone carrier gets all of it, and an at-will refreshes it every round: the Sorcerer led the dungeon test by
  10 to 13 points at every level. Now the at-will is a plain Reflex bolt and the ongoing sits on the level-1 encounter power; Kindling still works from level 1 (it needs an ongoing from you).
- **Rune categories:** Smoldering Bolt and Immolate hold a damage effect (ongoing), Frost Lance a status, Twin Bolts a multi-attack.
  At most one rune per category per power (powers-and-runes.md 4), so a built-in effect blocks the rune of its category unless a
  rune may replace it (powers-and-runes.md 9.7, open).
- Numbers in brackets are the value at the level the power is gained.

### 3.1 Upgrades

At levels **8, 12, 18 and 23** the player picks one of the class's powers (attack or passive that has sockets); it gains **+1 socket**, up to 6 (level-progression.md 3.1). Class attack sockets are about 13 at level 20 and 20 at level 30.

## 4. Passives

| Level | Passive | Effect | Notes |
|---|---|---|---|
| 1 | **Kindling** | +5 damage (+10 from level 9) against a target that has ongoing damage from you | flat package, rules.md 3.4; ties damage to the class's own ongoing effects |
| 3 | **Arcane Ward** | reaction, once per round: +2 AC against one attack (+4 from level 10) | fills part of the Cloth AC gap (rules.md 5.4, open point 7.4); a single-attack reaction is listed, not added to effective AC (rules.md 5.7) |
| 15 | **Overcharge** | once per fight, one hit deals +10 damage (+20 from level 20) | flat package, rules.md 3.4 |
| 29 | **Smoldering Core** | ongoing damage from your powers deals 5 more per tick | flat package, rules.md 3.4; check against ongoing 20 at level 16 and up |

## 5. Needs tweaking and tuning

1. **No power is tested.** All damage values follow the pricing formulas, but whether the class lands within drift of the baseline
   (rules.md 5.7) has not been measured.
2. **Frail HP is very low early.** The level-1 baseline is 15 HP (rules.md 3.1); frail −10 leaves 5 HP at level 1. Level 1 is
   already flagged as too harsh for the model (dungeon-runs.md 7); check whether a flat −10 is too large at low levels (a
   percentage or a minimum may be needed).
3. **Simulator support today:** ongoing damage and plain hits work. statuses (Frost Lance) and multi-attack (Twin
   Bolts) do not exist yet (powers-and-runes.md 7). Overcharge and Arcane Ward need reactions or once-per-fight use.
4. **Mage-dominance watch** (dungeon-runs.md 6.3): mages kite for free on the empty map, so the class is probably inflated in the
   simulation. Sorcerer, as the offense mage, is the first to check once positioning exists.
5. **Ongoing floor:** at levels 1 to 5 Smoldering Bolt reaches the hit floor of 5 exactly (W − 5), so the price is paid in full; the earlier at-will version paid only 3 of its 5 (class-balance-review.md 8.9).
   **Overlap:** from level 10 Smoldering Bolt (ongoing 10) and Immolate are both single-target encounter ongoing powers; ongoing does not stack, so the second adds little. Consider giving Immolate another
   effect or moving it, and re-measure: the Sorcerer is still about 2 points (rush) and 9 points (clear all) ahead of the next class at level 10.
6. **Weak Reflex** (Cloth armor) against Area attacks; Arcane Ward is the only mitigation, and it is a single-attack reaction.
7. **Kindling and ongoing:** an ongoing target takes +5 (+10) on every other attack until it saves. The ongoing now comes from an encounter power, so Kindling pays once per fight per target
   instead of every round. Check against large groups (it is a single-target class) and bosses.
8. **Level distribution** of powers (1, 1, 5, 10, 20, 26), the passive levels (1, 3, 15, 29) and the upgrades (8, 12, 18, 23) are drafts, see [level-progression.md](../level-progression.md).

## 6. Open points

1. Whether a built-in effect can be replaced by a rune of the same category (powers-and-runes.md 9.7).
2. Rune affinity: whether the Sorcerer has a discount or an extra socket for Damage runes (Ongoing).
3. Whether an AC-boosting power such as Arcane Ward may scale with Mind or level (rules.md 7.4).
4. Race interactions to check: Elf's Keen Aim (+2 attack at 2 or more squares away) fits a ranged blaster; Elf and Sorcerer
   together may be strong. Drakin's Scales and Dwarf's Stout add defense to a frail class.
