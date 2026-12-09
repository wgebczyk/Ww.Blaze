# Blaze: Bard (draft)

Status: **draft for tuning**, a class page for [classes.md](../classes.md). Pricing follows [rules.md](../rules.md) 3.3 and 5.5,
sockets and runes follow [powers-and-runes.md](../powers-and-runes.md). **Every power below is a first proposal; the damage,
levels, passives and effects need tweaking and tuning with the balance simulator.** Numbers marked *(tunable)* are starting values.

## 1. Summary

| Item | Value |
|---|---|
| Archetype | Rogue (Agility + Mind, Light armor, weak save: Fortitude) |
| Role | support |
| HP adjustment | standard (0) |
| Attack attributes | melee: Agility; ranged, Close and Area: Mind |
| Weapon of choice | rapier, or an instrument as implement (the implement follows the weapon rules, rules.md 5.4) |
| Identity | statuses and buffs; uses both attributes of its pair (Agility for the blade, Mind for song and voice) |

**W** below is the basic hit damage of the hero's weapon tier: 10 at levels 1–5, 15 at 6–10, 20 at 11–14, 25 at 15–19,
30 at 20–24, 35 at 25–30 (rules.md 5.4). Ranged attacks are priced −2 against melee, Close and Area −3, encounter +2 (rules.md 3.3). An
**ally buff rider** (a flat package of rules.md 3.4 given to an ally) is priced at −2 hit damage *(design price)*.

## 2. Basic attack

**Rapier Strike**: Melee vs AC, hit damage W, at-will, no sockets (powers-and-runes.md 2).

## 3. Attacks

Count beyond the basic attack follows rules.md 5.5: 2 at level 1, 3 at level 5, 4 at level 10, 5 at level 20, 6 at level 26 *(tunable)*.
Sockets equal the power's tier (levels 1–5 tier 1, 6–10 tier 2, 11–14 tier 3, 15–19 tier 4, 20–24 tier 5, 25–30 tier 6).

| Level | Power | Usage | Kind and target | Hit damage | Effect | Pricing | Sockets |
|---|---|---|---|---|---|---|---|
| 1 | **Inspiring Strike** | at-will | Melee vs Reflex | **W − 2** (8) | one adjacent ally gets +2 attack until the end of its next turn | −2 ally buff | 1 (tier 1) |
| 1 | **Dissonant Chord** | encounter | Close burst 2 vs Will | **W − 3** (7) | dazed, save ends | +2 encounter, −3 Close, −2 dazed | 1 (tier 1) |
| 5 | **Mocking Verse** | encounter | Ranged vs Will, range 6 | **W − 2** (8); attack −2 | weakened, save ends | +2 encounter, −2 Ranged, −2 weakened | 1 (tier 1) |
| 10 | **Crescendo** | encounter | Area burst 2 within range 8, vs Will | **W − 3** (12) | dazed, save ends | +2 encounter, −3 Area, −2 dazed | 2 (tier 2) |
| 20 | **Dominating Aria** | encounter | Ranged vs Will, range 10 | **W − 7** (23); attack +1 | dominated, save ends | +2 encounter, −2 Ranged, −7 dominated *(rare, high levels)* | 5 (tier 5) |
| 26 | **Finale** | encounter | Area burst 3 within range 10, vs Will | **W − 5** (30) | dazed and weakened, save ends | +2 encounter, −3 Area, −2 dazed, −2 weakened | 6 (tier 6) |

Notes:

- **Rune categories:** every attack already holds a status or a buff, so the rune of that category is blocked unless a rune may
  replace a built-in effect (powers-and-runes.md 4 and 9.7, open). Damage, Healing, Movement and Usage runes stay available.
- **Statuses** are valued by design price (dazed −2, weakened −2, dominated −7). Dominated is a very strong status, so the
  Aria is a level-20 power with a large damage cost.
- Numbers in brackets are the value at the level the power is gained.

### 3.1 Upgrades

At levels **8, 12, 18 and 23** the player picks one of the class's powers (attack or passive that has sockets); it gains **+1 socket**, up to 6 (level-progression.md 3.1). Class attack sockets are about 13 at level 20 and 20 at level 30.

## 4. Passives

| Level | Passive | Effect | Notes |
|---|---|---|---|
| 1 | **Exploit Weakness** | +5 damage (+10 from level 9) against a target that has a status you applied | flat package, rules.md 3.4; ties damage to the class's own statuses |
| 3 | **Encouraging Word** | reaction, once per fight: when an ally within 5 squares is first bloodied, that ally gets +2 to all defenses until the end of its next turn | flat package; support without healing, which stays with the Cleric |
| 15 | **Counterpoint** | reaction, once per round: an attack against an ally within 5 squares of you has −2 | needs positioning and an ally-targeting rule |
| 29 | **Lasting Refrain** | your ally buffs (attack and defense bonuses) last one extra round | flat package; check against the attack-bonus cap (class-balance-review.md 2) |

## 5. Needs tweaking and tuning

1. **No power is tested.** All damage values follow the pricing formulas, but whether the class lands within drift of the baseline
   (rules.md 5.7) has not been measured.
2. **Support cannot be measured yet.** The simulator has no positioning, no ally-targeting buffs, no statuses and no reactions
   (powers-and-runes.md 7, dungeon-runs.md 7), so almost nothing here runs today.
3. **The ally buff price (−2 hit) is a design price,** not measured. The buff on Inspiring Strike is the main value of the
   at-will; a +2 attack on an ally is worth more in a party of 4 than on one hero.
4. **Low personal damage by design:** the at-will is W − 2 and the powers sit at W − 3 or below. Exploit Weakness is meant to buy back
   part of it; check the net damage against the baseline.
5. **Dominating Aria**: the rule for a dominated creature is in rules.md 2.1 (the Bard chooses its move and attack, no self-harm),
   but the simulator still treats it as stunned. It is the strongest status in the rune table and appears at level 20 where the
   simulator is least reliable (dungeon-runs.md 7); bosses probably need resistance (rules.md 7, point 6).
6. **Both attributes matter:** Agility for the rapier, Mind for the songs. The balanced build gives each, but a stacked pair
   (Agility + Mind) is the Rogue armor pair and could be too strong (rules.md 7.5); check it with the drift test.
7. **Weak Fortitude** (Light armor) is not offset by any class power in v0.
8. **Level distribution** of powers (1, 1, 5, 10, 20, 26), the passive levels (1, 3, 15, 29) and the upgrades (8, 12, 18, 23) are drafts, see [level-progression.md](../level-progression.md).

## 6. Open points

1. Whether a built-in effect can be replaced by a rune of the same category (powers-and-runes.md 9.7).
2. Rune affinity: whether the Bard has a discount or an extra socket for Status runes.
3. How the Bard's support relates to the race ally auras (races.md): Rally and Inspiring Strike both give +2 attack; the aura cap
   in races.md applies only to auras, not to power riders.
4. Whether the Bard needs one small heal, or healing stays entirely with the Cleric.
