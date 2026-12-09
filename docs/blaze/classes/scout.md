# Blaze: Scout (draft)

Status: **draft for tuning**, a class page for [classes.md](../classes.md). Pricing follows [rules.md](../rules.md) 3.3 and 5.5,
sockets and runes follow [powers-and-runes.md](../powers-and-runes.md). **Every power below is a first proposal; the damage,
levels, passives and effects need tweaking and tuning with the balance simulator.** Numbers marked *(tunable)* are starting values.

## 1. Summary

| Item | Value |
|---|---|
| Archetype | Rogue (Agility + Mind, Light armor, weak save: Fortitude) |
| Role | control |
| HP adjustment | standard (0) |
| Attack attributes | melee, ranged, Close and Area: Agility |
| Weapon of choice | bow (weapon tier and accuracy from rules.md 5.4) |
| Identity | mobility, snares and ranged control; a ranged class that keeps enemies slowed, immobilized or blinded and shoots from a distance |

**W** below is the basic hit damage of the hero's weapon tier: 10 at levels 1–5, 15 at 6–10, 20 at 11–14, 25 at 15–19,
30 at 20–24, 35 at 25–30 (rules.md 5.4). Ranged attacks are priced −2 against melee, Area attacks −3, encounter usage +2 (rules.md 3.3).

## 2. Basic attack

**Bow Shot**: Ranged vs AC, hit damage **W − 2** (8 at level 1), range 10, at-will, no sockets (powers-and-runes.md 2).
The basic attack is Ranged instead of Melee, priced like any Ranged attack (rules.md 5.1).

## 3. Attacks

Count beyond the basic attack follows rules.md 5.5: 2 at level 1, 3 at level 5, 4 at level 10, 5 at level 20, 6 at level 26 *(tunable)*.
Sockets equal the power's tier (levels 1–5 tier 1, 6–10 tier 2, 11–14 tier 3, 15–19 tier 4, 20–24 tier 5, 25–30 tier 6).

| Level | Power | Usage | Kind and target | Hit damage | Effect | Pricing | Sockets |
|---|---|---|---|---|---|---|---|
| 1 | **Snaring Shot** | at-will | Ranged vs Reflex, range 10 | **W − 3** (7) | immobilized, save ends | −2 Ranged, −1 immobilized | 1 (tier 1) |
| 1 | **Scatter Shot** | encounter | Area burst 1 within range 6, vs Fortitude | **W − 2** (8) | slowed, save ends | +2 encounter, −3 Area, −1 slowed | 1 (tier 1) |
| 5 | **Skirmish Shot** | encounter | Ranged vs AC, range 10 | **W − 2.5** (about 8) | shift 2 before the attack | +2 encounter, −2 Ranged, −2.5 shift | 1 (tier 1) |
| 10 | **Blinding Shot** | encounter | Ranged vs AC, range 10 | **W − 3** (12) | blinded, save ends | +2 encounter, −2 Ranged, −3 blinded | 2 (tier 2) |
| 20 | **Storm of Arrows** | encounter | Area burst 2 within range 10, vs Reflex | **W − 2** (28) | immobilized, save ends | +2 encounter, −3 Area, −1 immobilized | 5 (tier 5) |
| 26 | **Crippling Volley** | encounter | Ranged vs AC, range 10 | **W − 3** (32) | slowed and weakened, save ends | +2 encounter, −2 Ranged, −1 slowed, −2 weakened | 6 (tier 6) |

Notes:

- **Rune categories:** Snaring Shot, Scatter Shot, Blinding Shot and Storm of Arrows already hold a status, and Skirmish Shot a
  movement effect. At most one rune per category per power (powers-and-runes.md 4), so a built-in effect blocks the rune of
  its category unless a rune may replace it (powers-and-runes.md 9.7, open).
- Numbers in brackets are the value at the level the power is gained.
- **Area attacks use Agility** for this class (see the attack attributes above); the Rogue pair's Mind stays a defense.

### 3.1 Upgrades

At levels **8, 12, 18 and 23** the player picks one of the class's powers (attack or passive that has sockets); it gains **+1 socket**, up to 6 (level-progression.md 3.1). Class attack sockets are about 13 at level 20 and 20 at level 30.

## 4. Passives

| Level | Passive | Effect | Notes |
|---|---|---|---|
| 1 | **Exploit Snare** | +5 damage (+10 from level 9) against a target that is slowed or immobilized (from any source) | flat package, rules.md 3.4; ties damage to the class's own statuses |
| 3 | **Duck and Weave** | +2 AC against Ranged attacks | fills part of the Light-armor AC gap (rules.md 5.4); counts in effective AC against ranged creatures only |
| 15 | **Clear Shot** | +2 attack on Ranged attacks while no enemy is adjacent to you | rewards kiting; needs positioning |
| 29 | **Evasive Roll** | reaction, once per round: when an enemy ends its move adjacent to you, you shift 2 | flat package; needs positioning |

## 5. Needs tweaking and tuning

1. **No power is tested.** All damage values follow the pricing formulas, but whether the class lands within drift of the baseline
   (rules.md 5.7) has not been measured.
2. **Simulator support today (2026-11-18):** statuses, Clear Shot and Duck and Weave on the rooms map (line of sight, cover, positioning), Skirmish Shot's
   shift (the bot may stand 2 squares further for that attack) and Evasive Roll (a shift of 2 to the least threatened square when an enemy ends its move
   adjacent, once per round). The shifts are bot approximations; push and pull do not apply to this class.
3. **Mage-dominance watch** (dungeon-runs.md 6.3): the simulator's empty grid lets ranged heroes kite for free, and the Scout is a
   ranged class that kites. Treat any Scout advantage there as probably a simulation effect, not a class result, until the map
   has obstacles or line of sight.
4. **Statuses are valued by design price** (immobilized −1, blinded −3, slowed −1); the measured damage cost of immobilized and
   blinded at high levels is not checked. Storm of Arrows, an Area immobilize on several targets, is the most likely to be
   over-valued; it may need a higher price or a smaller burst.
5. **Low damage by design:** the basic attack is W − 2 and the at-will power W − 3; the class pays for control in damage.
   Exploit Snare is meant to buy part of it back, so check that the net damage stays near the baseline.
6. **Weak Fortitude** (Light armor) and low HP pool are not offset by any class power in v0; the Scout relies on distance. Check
   it against creatures with Close attacks and against Fortitude-heavy creatures.
7. **Level distribution** of powers (1, 1, 5, 10, 20, 26), the passive levels (1, 3, 15, 29) and the upgrades (8, 12, 18, 23) are drafts, see [level-progression.md](../level-progression.md).

## 6. Open points

1. Whether a built-in effect can be replaced by a rune of the same category (powers-and-runes.md 9.7).
2. Rune affinity: whether the Scout has a discount or an extra socket for Status or Movement runes.
3. Whether the Scout should have a melee power at all, or only the Melee basic from its attribute map (classes.md lists
   "melee and ranged").
4. Race interactions to check: Elf's Keen Aim (+2 attack at 2 or more squares away) stacks with the Scout's range game; Elf and
   Scout together may be a strong, or too strong, combination.
