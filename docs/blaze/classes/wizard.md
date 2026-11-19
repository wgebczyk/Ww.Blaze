# Blaze: Wizard (draft)

Status: **draft for tuning**, a class page for [classes.md](../classes.md). Pricing follows [rules.md](../rules.md) 3.3 and 5.5,
sockets and runes follow [powers-and-runes.md](../powers-and-runes.md). **Every power below is a first proposal; the damage,
levels, passives and effects need tweaking and tuning with the balance simulator.** Numbers marked *(tunable)* are starting values.

## 1. Summary

| Item | Value |
|---|---|
| Archetype | Mage (Mind + Might, Cloth armor, weak save: Reflex) |
| Role | control |
| HP adjustment | frail (−10) |
| Attack attributes | all: Mind |
| Weapon of choice | staff or tome as implement (follows the weapon rules, free of requirements, rules.md 5.4) |
| Identity | Close and Area control: pushes, pulls, immobilizes, weakens and stuns groups of enemies; low single-target damage |

**W** below is the basic hit damage of the hero's weapon tier: 10 at levels 1–5, 15 at 6–10, 20 at 11–14, 25 at 15–19,
30 at 20–24, 35 at 25–30 (rules.md 5.4). Ranged attacks are priced −2 against melee, Close and Area −3, encounter +2 (rules.md 3.3).
Close and Area attacks are normally made against a save.

## 2. Basic attack

**Force Dart**: Ranged vs AC, hit damage **W − 2** (8 at level 1), range 10, at-will, no sockets (powers-and-runes.md 2).
The basic attack is Ranged instead of Melee, priced like any Ranged attack (rules.md 5.1).

## 3. Attacks

Count beyond the basic attack follows rules.md 5.5: 2 at level 1, 3 at level 5, 4 at level 10, 5 at level 20, 6 at level 26 *(tunable)*.
Sockets equal the power's tier (levels 1–5 tier 1, 6–10 tier 2, 11–14 tier 3, 15–19 tier 4, 20–24 tier 5, 25–30 tier 6).

| Level | Power | Usage | Kind and target | Hit damage | Effect | Pricing | Sockets |
|---|---|---|---|---|---|---|---|
| 1 | **Thunderclap** | at-will | Close blast 3 vs Fortitude | **W − 3** (7) | push 1 | −3 Close, push costs 0 | 1 (tier 1) |
| 1 | **Binding Mist** | encounter | Area burst 1 within range 8, vs Reflex | **W − 2** (8) | immobilized, save ends | +2 encounter, −3 Area, −1 immobilized | 1 (tier 1) |
| 5 | **Gravity Well** | encounter | Area burst 2 within range 8, vs Fortitude | **W − 2** (8) | pull 2 toward the center | +2 encounter, −3 Area, −1 pull | 1 (tier 1) |
| 10 | **Withering Wave** | encounter | Close blast 4 vs Fortitude | **W − 3** (12); attack −2 | weakened, save ends | +2 encounter, −3 Close, −2 weakened | 2 (tier 2) |
| 20 | **Reality Warp** | encounter | Area burst 3 within range 10, vs Will | **5** (the floor); attack −2 | stunned **until the end of its next turn, no save** | the Stunned rune price (powers-and-runes.md 8.4): the hit down to the floor, −2 attack; repriced 2026-11-19, was W − 4 (26) with a save-ends stun | 5 (tier 5) |
| 26 | **Singularity** | encounter | Area burst 3 within range 10, vs Reflex | **W − 3** (32) | pull 2 toward the center, immobilized, save ends | +2 encounter, −3 Area, −1 pull, −1 immobilized | 6 (tier 6) |

Notes:

- **Rune categories:** Thunderclap and Gravity Well hold a movement effect, Binding Mist, Withering Wave and Reality Warp a
  status. At most one rune per category per power (powers-and-runes.md 4), so a built-in effect blocks the rune of its category
  unless a rune may replace it (powers-and-runes.md 9.7, open). The Multi-attack rune is not allowed on Area powers
  (powers-and-runes.md 4).
- **Movement runes** are restricted to kinds that allow movement (Melee, Close, Ranged; not Area at v0, powers-and-runes.md 4);
  Gravity Well is an Area power whose built-in pull is part of its plain version, not a rune.
- Numbers in brackets are the value at the level the power is gained.

### 3.1 Upgrades

At levels **8, 12, 18 and 23** the player picks one of the class's powers (attack or passive that has sockets); it gains **+1 socket**, up to 6 (level-progression.md 3.1). Class attack sockets are about 13 at level 20 and 20 at level 30.

## 4. Passives

| Level | Passive | Effect | Notes |
|---|---|---|---|
| 1 | **Spell Focus** | +2 attack on Close and Area attacks | flat package, rules.md 3.4; offsets the lower attack baseline against saves (L + 4 against L + 5, rules.md 3.1) |
| 3 | **Shimmering Barrier** | +2 Reflex against Close and Area attacks | covers part of the Cloth weak save (Reflex); conditional, so not counted in the always-on Reflex |
| 15 | **Spell Mastery** | once per fight, one Close or Area power of yours gets size +1 (a burst of 2 becomes 3, a blast of 4 becomes 5) | flat package; a larger area on one power |
| 29 | **Greater Barrier** | Shimmering Barrier gives +4 Reflex and also applies against Ranged attacks | flat package, rules.md 3.4 (+2 or +4) |

## 5. Needs tweaking and tuning

1. **No power is tested.** All damage values follow the pricing formulas, but whether the class lands within drift of the baseline
   (rules.md 5.7) has not been measured.
2. **Simulator support today (2026-11-18):** Close and Area damage with line of sight, statuses and Spell Mastery (once per fight one Close or Area attack
   is a size larger; the bot spends it the first time that hits more enemies, which is not always the best moment). **Push and pull are missing**
   (Thunderclap, Gravity Well, Singularity).
3. **The Wizard is the Area class, and mages already lead.** Dungeon-runs.md 6.3 puts mages ahead, partly because Area attacks hit
   several monsters and the map has no obstacles. The Wizard is where that effect is largest: check it first once positioning and
   line of sight exist, and treat any remaining lead as a balance question (ranged damage, frail HP, Cloth armor).
4. **Area attacks hit several targets, but are priced like a single target.** Cost is not additive (dungeon-runs.md 3): a pricing of
   −3 for Area may be too low if rooms contain 2 or more monsters. Reality Warp (an Area stun) was the most exposed: measured 2026-11-19 it was worth
   5 to 10 win points and 10 points of party HP more than a plain power, and was repriced (powers-and-runes.md 8.4). Re-measured, it is about 1 to 2.5
   win points above a plain power, and the Wizard (own slot at level 20: +25.9 → +20.4, at level 25: +21.5 → +17.3) now stands with Marshal, Scout, Sorcerer and Bard.
5. **Frail HP is very low early.** Baseline 15 HP at level 1 and frail −10 leaves 5 HP (see the Sorcerer page, needs tuning 2).
6. **Weak Reflex** (Cloth armor) is partly covered by Shimmering Barrier, but only against Close and Area attacks; single-target
   Reflex attackers are not covered.
7. **Control values are design prices** (immobilized −1, weakened −2, stunned −3, pull −1); measured damage cost for statuses
   is not checked. Weakened at −2 hit and −2 attack bonus on Withering Wave is a double cost, to be compared with Weakened in
   powers-and-runes.md 3.1.
8. **Level distribution** of powers (1, 1, 5, 10, 20, 26), the passive levels (1, 3, 15, 29) and the upgrades (8, 12, 18, 23) are drafts, see [level-progression.md](../level-progression.md).

## 6. Open points

1. Whether a built-in effect can be replaced by a rune of the same category (powers-and-runes.md 9.7).
2. Whether the Area kind may take Movement runes (powers-and-runes.md 4 excludes it at v0, but two of the Wizard's powers are Area
   with a built-in pull).
3. Rune affinity: whether the Wizard has a discount or an extra socket for Status or Movement runes.
4. Race interactions to check: Gnome's Trickery (+2 defenses against Close and Area attacks) covers the Wizard's weak Reflex
   against enemy area attacks; Dwarf's Grind (speed −1) and the Wizard's slows and immobilizes overlap.
