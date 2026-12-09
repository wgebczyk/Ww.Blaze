# Blaze: Cleric (draft)

Status: **draft for tuning**, a class page for [classes.md](../classes.md). Pricing follows [rules.md](../rules.md) 3.3 and 5.5,
sockets and runes follow [powers-and-runes.md](../powers-and-runes.md). **Every power below is a first proposal; the damage,
levels, passives and effects need tweaking and tuning with the balance simulator.** Numbers marked *(tunable)* are starting values.

## 1. Summary

| Item | Value |
|---|---|
| Archetype | Mage (Mind + Might, Cloth armor, weak save: Reflex) |
| Role | support |
| HP adjustment | standard (0) |
| Attack attributes | all: Mind |
| Weapon of choice | mace, or a holy symbol as implement (the implement follows the weapon rules, rules.md 5.4) |
| Identity | heals and wards; Close and Ranged attacks that mend or protect allies |

**W** below is the basic hit damage of the hero's weapon tier: 10 at levels 1–5, 15 at 6–10, 20 at 11–14, 25 at 15–19,
30 at 20–24, 35 at 25–30 (rules.md 5.4). Ranged attacks are priced −2 against melee, Close −3, encounter +2 (rules.md 3.3). A **heal** rider
costs −2 hit damage and gives +1 attack (powers-and-runes.md 3.1); a **ward** rider (resist, a flat package of rules.md 3.4, given
to an ally) is priced at −2 hit damage *(design price)*.

**Heal amount** (rules.md 3.4, powers-and-runes.md 3.1) *(tunable)*: 5 at levels 1–3, 10 at levels 4–12, 20 from level 13.
**The Cleric's heal powers heal twice the heal amount** (10, 20 and 40; decided 2026-11-18, class-balance-review.md 8.6). The price stays −2 hit damage, because a
healer's value is the heal, and a power that heals only once per fight did not move the dungeon results until the amount was doubled. Other heals (Berserker,
Last Rite, Verdant Calm) keep the plain heal amount.

## 2. Basic attack

**Mace Strike**: Melee vs AC, hit damage W, at-will, Mind as the attack attribute, no sockets (powers-and-runes.md 2).

## 3. Attacks

Count beyond the basic attack follows rules.md 5.5: 2 at level 1, 3 at level 5, 4 at level 10, 5 at level 20, 6 at level 26 *(tunable)*.
Sockets equal the power's tier (levels 1–5 tier 1, 6–10 tier 2, 11–14 tier 3, 15–19 tier 4, 20–24 tier 5, 25–30 tier 6).

| Level | Power | Usage | Kind and target | Hit damage | Effect | Pricing | Sockets |
|---|---|---|---|---|---|---|---|
| 1 | **Radiant Rebuke** | at-will | Ranged vs Will, range 6 | **W − 2** (8) | none | −2 Ranged | 1 (tier 1) |
| 1 | **Healing Smite** | encounter | Ranged vs Fortitude, range 6 | **W − 2** (8); attack +1 | one ally within 5 squares regains **twice** the heal amount (10, 20, 40) | +2 encounter, −2 Ranged, −2 heal | 1 (tier 1) |
| 5 | **Radiant Burst** | encounter | Close burst 2 vs Will | **W − 1** (9) | none | +2 encounter, −3 Close | 1 (tier 1) |
| 10 | **Shielding Prayer** | encounter | Ranged vs Will, range 6 | **W − 2** (13) | one ally within 5 squares gets resist 10 until the end of its next turn | +2 encounter, −2 Ranged, −2 ward | 2 (tier 2) |
| 20 | **Mass Renewal** | encounter | Close burst 4 vs Will | **W − 3** (27); attack +1 | each ally in the burst regains **40 HP** (twice the heal amount) | +2 encounter, −3 Close, −2 heal | 5 (tier 5) |
| 26 | **Sanctuary** | encounter | Close burst 4 vs Will | **W − 4** (31) | each ally in the burst gets resist 15 until the end of its next turn | +2 encounter, −3 Close, −3 ward on a burst | 6 (tier 6) |

Notes:

- **Rune categories:** Healing Smite and Mass Renewal already hold a heal effect, so the Heal rune is blocked on them unless a
  rune may replace a built-in effect (powers-and-runes.md 4 and 9.7, open). Radiant Rebuke and Radiant Burst are plain attacks
  and take any category.
- **Healing next to a surge.** A surge heals 25 % of maximum HP between fights (dungeon-runs.md 4); a Cleric heal is 10 at levels 1–3, 20 at levels 4–12
  (about 30 % of a level-10 hero's HP, one surge) and 40 from level 13, once per fight per heal power. Doubling was chosen because in a dungeon it brings the Cleric level
  with the Marshal at level 10 and close to the Marshal and Bard at level 20, while a third time adds nothing (class-balance-review.md 8.6).
- Numbers in brackets are the value at the level the power is gained.

### 3.1 Upgrades

At levels **8, 12, 18 and 23** the player picks one of the class's powers (attack or passive that has sockets); it gains **+1 socket**, up to 6 (level-progression.md 3.1). Class attack sockets are about 13 at level 20 and 20 at level 30.

## 4. Passives

| Level | Passive | Effect | Notes |
|---|---|---|---|
| 1 | **Zeal** | +5 damage (+10 from level 9) on any attack while an ally within 5 squares is bloodied | flat package, rules.md 3.4; ties damage to the class's role |
| 3 | **Warding Prayer** | reaction, once per round: an ally within 5 squares gets +2 AC against one attack | flat package; a single-attack reaction is listed, not added to effective AC (rules.md 5.7); partly fills the Cloth AC gap for the party |
| 15 | **Last Rite** | reaction, once per fight: when an ally within 5 squares drops to 0 HP, it regains 20 HP and stays up | flat package; strong, see needs tuning |
| 29 | **Beacon of Faith** | Warding Prayer gives +4 AC instead of +2 | flat package, rules.md 3.4 (+2 or +4) |

## 5. Needs tweaking and tuning

1. **No power is tested.** All damage values follow the pricing formulas, but whether the class lands within drift of the baseline
   (rules.md 5.7) has not been measured.
2. **Simulator support today (2026-11-18):** heals, wards, Warding Prayer, Last Rite, Zeal and the Close bursts all run. Measured in class-balance-review.md 8.6:
   in single fights the Cleric equals the generic mage (its support is invisible there); in a dungeon level it adds about 5 points of completion and 5 to 15 points of surge
   pool over the generic mage, and is still the weakest class. Doubling the heal power amounts brings it level with Marshal at level 10.
3. **Healing versus surges.** Surges are the resource that limits how many rooms a party clears (dungeon-runs.md 4); in-combat
   healing changes that arithmetic. Keep the heal small at the levels where it appears, and recheck the dungeon tables.
4. **Last Rite and Wounds.** A hero who drops to 0 HP gains a Wound (dungeon-runs.md 5). Last Rite brings the ally back up, but
   the Wound is not stated: decide whether the drop still counts, and measure the Wound rate with and without a Cleric.
5. ~~**Mass Renewal** (burst 4, 40 HP per ally) may be too strong~~ **Checked 2026-11-18:** measured on its own (class-balance-review.md 8.6): its heal is worth about 9 points of
   surge pool and the doubling about 4; in a fight it restores about 14 to 19 HP, because few allies are hurt when it is cast. Kept as is (burst 4, 40).
6. **Frail-mage watch:** the Cleric is standard HP while Wizard and Sorcerer are frail. If Mage classes stay ahead once positioning
   exists (dungeon-runs.md 6.3), Cleric is the first class to examine, because it is also a durable mage.
7. **Weak Reflex** (Cloth armor) against Area attacks; Warding Prayer helps allies, not the Cleric.
8. **Level distribution** of powers (1, 1, 5, 10, 20, 26), the passive levels (1, 3, 15, 29) and the upgrades (8, 12, 18, 23) are drafts, see [level-progression.md](../level-progression.md).

## 6. Open points

1. Whether a built-in effect can be replaced by a rune of the same category (powers-and-runes.md 9.7).
2. Rune affinity: whether the Cleric has a discount or an extra socket for Heal runes.
3. ~~Whether healing can ever be larger than the heal amount in 3.4~~ **Decided 2026-11-18:** the Cleric's heal powers heal twice the heal amount; the rest stay as in 3.4.
4. How Last Rite interacts with the Wound rule (dungeon-runs.md 5).
5. Race interactions to check: Sylvaren's Verdant Calm (regain HP while bloodied) and the Cleric's heals; Dwarf's Stout and the
   Cleric's resist ward; the aura cap in races.md does not cover power riders.
