# Blaze: Berserker (draft)

Status: **draft for tuning**, a class page for [classes.md](../classes.md). Pricing follows [rules.md](../rules.md) 3.3 and 5.5,
sockets and runes follow [powers-and-runes.md](../powers-and-runes.md). **Every power below is a first proposal; the damage,
levels, passives and effects need tweaking and tuning with the balance simulator.** Numbers marked *(tunable)* are starting values.

## 1. Summary

| Item | Value |
|---|---|
| Archetype | Fighter (Might + Agility, Heavy armor, weak save: Will) |
| Role | offense |
| HP adjustment | standard (0) |
| Attack attributes | melee: Might |
| Weapon of choice | two-handed weapon (weapon tier and accuracy from rules.md 5.4) |
| Identity | big hits, stronger when bloodied, takes risks and heals on the kill |

**W** below is the basic hit damage of the hero's weapon tier: 10 at levels 1–5, 15 at 6–10, 20 at 11–14, 25 at 15–19,
30 at 20–24, 35 at 25–30 (rules.md 5.4). Encounter usage is +2, Close −3 (rules.md 3.3). A **self drawback** (a penalty the hero takes for a
stronger attack) is priced at +2 hit damage *(design price)*. A **self heal** costs −2 hit damage and gives +1 attack
(powers-and-runes.md 3.1).

**Heal amount** (rules.md 3.4) *(tunable)*: 5 at levels 1–3, 10 at levels 4–12, 20 from level 13.

## 2. Basic attack

**Heavy Swing**: Melee vs AC, hit damage W, at-will, no sockets (powers-and-runes.md 2).

## 3. Attacks

Count beyond the basic attack follows rules.md 5.5: 2 at level 1, 3 at level 5, 4 at level 10, 5 at level 20, 6 at level 26 *(tunable)*.
Sockets equal the power's tier (levels 1–5 tier 1, 6–10 tier 2, 11–14 tier 3, 15–19 tier 4, 20–24 tier 5, 25–30 tier 6).

| Level | Power | Usage | Kind and target | Hit damage | Effect | Pricing | Sockets |
|---|---|---|---|---|---|---|---|
| 1 | **Reckless Swing** | at-will | Melee vs Fortitude | **W + 2** (12) | you have −2 AC until the start of your next turn | +2 self drawback *(design price)* | 1 (tier 1) |
| 1 | **Whirlwind** | encounter | Close burst 1 vs Reflex | **W − 1** (9) | none | +2 encounter, −3 Close | 1 (tier 1) |
| 5 | **Bloodthirst** | encounter | Melee vs AC | **W** (10); attack +1 | you regain the heal amount (10) | +2 encounter, −2 heal | 1 (tier 1) |
| 10 | **Hammering Blow** | encounter | Melee vs AC | **W** (15); attack −2 | weakened, save ends | +2 encounter, −2 weakened | 2 (tier 2) |
| 20 | **Annihilating Blow** | encounter | Melee vs Fortitude | **W + 2** (32) | push 2 | +2 encounter, push costs 0 | 5 (tier 5) |
| 26 | **Bloody Cleave** | encounter | Close burst 1 vs Fortitude | **W − 3** (32) | you regain the heal amount (20) | +2 encounter, −3 Close, −2 heal | 6 (tier 6) |

Notes:

- **Rune categories:** Bloodthirst holds a heal effect, Hammering Blow a status, Annihilating Blow a movement effect; the rune of
  that category is blocked unless a rune may replace a built-in effect (powers-and-runes.md 4 and 9.7, open). Reckless Swing and
  Whirlwind take any category.
- Numbers in brackets are the value at the level the power is gained.

### 3.1 Upgrades

At levels **8, 12, 18 and 23** the player picks one of the class's powers (attack or passive that has sockets); it gains **+1 socket**, up to 6 (level-progression.md 3.1). Class attack sockets are about 13 at level 20 and 20 at level 30.

## 4. Passives

| Level | Passive | Effect | Notes |
|---|---|---|---|
| 1 | **Bloodied Fury** | +5 damage (+10 from level 9) on any attack while you are bloodied | flat package, rules.md 3.4; the "stronger when bloodied" identity |
| 3 | **Savage Resolve** | +2 Will while you are bloodied | covers part of the Heavy-armor weak save (Will); conditional, so not counted in the always-on Will |
| 15 | **Adrenaline Rush** | once per fight, regain the heal amount (20) the first time you become bloodied | flat package; see needs tuning 5 |
| 29 | **Death Defiance** | resist 10 to all damage while you are bloodied | flat package, rules.md 3.4; offsets the risk of Bloodied Fury at high levels |

## 5. Needs tweaking and tuning

1. **No power is tested.** All damage values follow the pricing formulas, but whether the class lands within drift of the baseline
   (rules.md 5.7) has not been measured.
2. **Simulator support today:** plain hits, Close attacks and bloodied checks work. Weakened (a status), push and self healing
   do not exist yet (powers-and-runes.md 7, dungeon-runs.md 7). Reckless Swing's AC penalty needs a duration rule.
3. **The self drawback price (+2 hit) is a design price,** not measured. Reckless Swing is an at-will, so the −2 AC lasts almost
   always; check that the penalty is real and not an AC cost the simulator never punishes.
4. **Bloodied Fury** adds +5 (+10 from level 9) while the hero is bloodied. Because a bloodied hero is also close to 0 HP, the class
   rewards risk; check that the bonus does not make the Berserker win by dying more often (Wounds, dungeon-runs.md 5).
5. **Heal and Wounds:** Bloodthirst and Adrenaline Rush keep the Berserker standing; the Wound rule (a hero who drops to 0 HP gains
   a Wound) should be compared with and without these powers.
6. **Weak Will** (Heavy armor) is covered only conditionally (Savage Resolve); check against Will-targeting creatures.
7. **Fighter overlap:** Duelist and Berserker share the Fighter pair; Duelist counters with Agility, Berserker bursts with Might.
8. **Level distribution** of powers (1, 1, 5, 10, 20, 26), the passive levels (1, 3, 15, 29) and the upgrades (8, 12, 18, 23) are drafts, see [level-progression.md](../level-progression.md).

## 6. Open points

1. Whether a built-in effect can be replaced by a rune of the same category (powers-and-runes.md 9.7).
2. Rune affinity: whether the Berserker has a discount or an extra socket for Damage runes.
3. Whether a two-handed weapon should differ in numbers (more damage, less accuracy; classes.md 5, point 6).
4. Race interactions to check: Human's Rally (+2 attack) adds to a class that already has attack-boosting passives; Dwarf's Stout and
   Drakin's Scales add defense to a class that takes damage on purpose.
