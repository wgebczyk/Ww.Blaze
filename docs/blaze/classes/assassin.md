# Blaze: Assassin (draft)

Status: **draft for tuning**, a class page for [classes.md](../classes.md). Pricing follows [rules.md](../rules.md) 3.3 and 5.5,
sockets and runes follow [powers-and-runes.md](../powers-and-runes.md). **Every power below is a first proposal; the damage,
levels, passives and effects need tweaking and tuning with the balance simulator.** Numbers marked *(tunable)* are starting values.

## 1. Summary

| Item | Value |
|---|---|
| Archetype | Rogue (Agility + Mind, Light armor, weak save: Fortitude) |
| Role | offense |
| HP adjustment | standard (0) |
| Attack attributes | melee: Agility |
| Weapon of choice | daggers (weapon tier and accuracy from rules.md 5.4) |
| Identity | a slow-and-bleed opener, then burst damage against bloodied targets, a stun at the top; a single-target class |

**W** below is the basic hit damage of the hero's weapon tier: 10 at levels 1–5, 15 at 6–10, 20 at 11–14, 25 at 15–19,
30 at 20–24, 35 at 25–30 (rules.md 5.4).

## 2. Basic attack

**Dagger Strike**: Melee vs AC, hit damage W, at-will, no sockets (powers-and-runes.md 2).

## 3. Attacks

Count beyond the basic attack follows rules.md 5.5: 2 at level 1, 3 at level 5, 4 at level 10, 5 at level 20, 6 at level 26 *(tunable)*.
Sockets equal the power's tier (levels 1–5 tier 1, 6–10 tier 2, 11–14 tier 3, 15–19 tier 4, 20–24 tier 5, 25–30 tier 6).

| Level | Power | Usage | Kind and target | Hit damage | Effect | Pricing | Sockets |
|---|---|---|---|---|---|---|---|
| 1 | **Hamstring Cut** | at-will | Melee vs Reflex | **W − 1** (9) | slowed, save ends | −1 slowed | 1 (tier 1) |
| 1 | **Bleeding Strike** | encounter | Melee vs Fortitude | **W − 3** (7) | ongoing 5, save ends; attack +2 | +2 encounter, −5 ongoing | 1 (tier 1) |
| 5 | **Vanishing Strike** | encounter | Melee vs AC | **about W** (10) | shift 2 after the attack | +2 encounter, −2.5 shift | 1 (tier 1) |
| 10 | **Twin Fangs** | encounter | Melee vs AC, two attacks | **W − 2 each** (13 + 13); attack −1 on each | multi-attack | +2 encounter, −4 multi | 2 (tier 2) |
| 20 | **Silent Kill** | encounter | Melee vs AC | **W − 1** (29) | stunned, save ends | +2 encounter, −3 stunned *(design price)* | 5 (tier 5) |
| 26 | **Lethal Garrote** | encounter | Melee vs AC | **W − 7** (28); attack +2 | ongoing 20, save ends | +2 encounter, −9 ongoing 20 | 6 (tier 6) |

Notes:

- **Ongoing** damage follows the usual steps (5 up to level 9, 10 from level 10, 20 from level 16), so Bleeding Strike changes
  with level: at level 10 its hit damage is W − 4 (11) with ongoing 10, from level 16 W − 7 with ongoing 20 (rune prices
  −5 / −6 / −9, powers-and-runes.md 3.1).
- **Rune categories:** Hamstring Cut already holds a status (slowed), Bleeding Strike a damage effect (ongoing) and Twin Fangs a
  multi-attack. At most one rune per category per power (powers-and-runes.md 4), so a built-in effect blocks the rune of its
  category unless a rune may replace it (powers-and-runes.md 9.7, open).
- Numbers in brackets are the value at the level the power is gained.

### 3.1 Upgrades

At levels **8, 12, 18 and 23** the player picks one of the class's powers (attack or passive that has sockets); it gains **+1 socket**, up to 6 (level-progression.md 3.1). Class attack sockets are about 13 at level 20 and 20 at level 30.

## 4. Passives

| Level | Passive | Effect | Notes |
|---|---|---|---|
| 1 | **Opportunist** | +5 damage (+10 from level 9) on any attack against a bloodied target | flat package, rules.md 3.4; the "burst on bloodied" identity |
| 3 | **Slip Away** | reaction: +2 AC against one attack, once per round | fills part of the Light-armor AC gap (rules.md 5.4); a single-attack reaction is listed but not added to effective AC (rules.md 5.7) |
| 15 | **Shadow Step** | +2 attack against a target that is the only enemy adjacent to you | the "isolated target" identity; needs positioning |
| 29 | **Deadly Precision** | +2 attack against bloodied targets | flat package, rules.md 3.4; adds to Opportunist, check the stack |

## 5. Needs tweaking and tuning

1. **No power is tested.** All damage values follow the pricing formulas, but whether the class lands within drift of the baseline
   (rules.md 5.7) has not been measured.
2. **Simulator support today (2026-11-18):** everything except forced movement: statuses, Twin Fangs (as one attack with double damage), Shadow Step on the
   rooms map, and Vanishing Strike's shift (after the attack the Assassin moves up to 2 squares to the least threatened square; an adjacent enemy counts 3,
   an enemy that sees it within 8 squares counts 1).
3. **Single target only.** The class is tuned for the 1–2 monsters per room of dungeon-runs.md 2 and may be weak against larger
   groups; check against save-heavy and large-group creature mixes.
4. **Opportunist is always on** and gives +5 (+10 from level 9) on every attack against a bloodied target, on top of attack bonus
   and damage; check that it does not push the class above the baseline damage once monsters pass half HP.
5. **Twin Fangs** can double the effect of Opportunist (two hits, two bonuses); the arithmetic needs a check at levels 10 and 20.
6. **Slip Away** is not in effective AC; if it proves to matter, count it by how often the reaction fires.
7. **Weak Fortitude** (Light armor) is not offset by any class power in v0; watch it against Fortitude-heavy creatures.
8. **Level distribution** of powers (1, 1, 5, 10, 20, 26), the passive levels (1, 3, 15, 29) and the upgrades (8, 12, 18, 23) are drafts, see [level-progression.md](../level-progression.md).

## 6. Open points

1. Whether the Assassin needs a stronger level-1 burst (the opener is slow and bleed by design).
2. Whether a built-in effect can be replaced by a rune of the same category (powers-and-runes.md 9.7).
3. Rune affinity: whether the Assassin has a discount or an extra socket for Damage or Status runes.
4. Race interactions to check: Human's Rally adds attack on top of the Assassin's own bonuses; Elf's Keen Aim (+2 attack at 2 or more
   squares) does little for a melee class.
