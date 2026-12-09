# Blaze: Duelist (draft)

Status: **draft for tuning**, a class page for [classes.md](../classes.md). Pricing follows [rules.md](../rules.md) 3.3 and 5.5,
sockets and runes follow [powers-and-runes.md](../powers-and-runes.md). **Every power below is a first proposal; the damage,
levels, passives and effects need tweaking and tuning with the balance simulator.** Numbers marked *(tunable)* are starting values.

## 1. Summary

| Item | Value |
|---|---|
| Archetype | Fighter (Might + Agility, Heavy armor, weak save: Will) |
| Role | defense by counter |
| HP adjustment | sturdy (+10) |
| Attack attributes | melee: Agility |
| Weapon of choice | one-handed sword and shield (shield +2 AC, rules.md 5.4) |
| Identity | parry and riposte: reactions that punish attackers, marks that pull attacks onto the Duelist, single-target lockdown |

**W** below is the basic hit damage of the hero's weapon tier: 10 at levels 1–5, 15 at 6–10, 20 at 11–14, 25 at 15–19,
30 at 20–24, 35 at 25–30 (rules.md 5.4).

**Marked** (status, defined in rules.md 2.1): the target has −2 on attacks against anyone but the Duelist
until the end of its next turn. Priced as −1 hit damage *(design price)*.

## 2. Basic attack

**Sword Strike**: Melee vs AC, hit damage W, at-will, no sockets (powers-and-runes.md 2).

## 3. Attacks

Count beyond the basic attack follows rules.md 5.5: 2 at level 1, 3 at level 5, 4 at level 10, 5 at level 20, 6 at level 26 *(tunable)*.
Sockets equal the power's tier (levels 1–5 tier 1, 6–10 tier 2, 11–14 tier 3, 15–19 tier 4, 20–24 tier 5, 25–30 tier 6).

| Level | Power | Usage | Kind and target | Hit damage | Effect | Pricing | Sockets |
|---|---|---|---|---|---|---|---|
| 1 | **Marking Strike** | at-will | Melee vs Will | **W − 1** (9) | target is marked | −1 mark | 1 (tier 1) |
| 1 | **Pommel Bash** | encounter | Melee vs Fortitude | **W** (10) | dazed, save ends | +2 encounter, −2 dazed | 1 (tier 1) |
| 5 | **Shield Bash** | encounter | Melee vs Fortitude | **W + 2** (12) | push 1 | +2 encounter, push costs 0 | 1 (tier 1) |
| 10 | **Pinning Thrust** | encounter | Melee vs AC | **W** (15) | immobilized, save ends, and marked | +2 encounter, −1 immobilized, −1 mark | 2 (tier 2) |
| 20 | **Crippling Blow** | encounter | Melee vs Fortitude | **W** (30); attack −2 | weakened, save ends | +2 encounter, −2 weakened | 5 (tier 5) |
| 26 | **Iron Counter** | encounter | Melee vs AC | **W − 3** (32) | until the start of your next turn you make a basic attack against the first enemy that attacks you | +2 encounter, −5 reaction attack *(design price)* | 6 (tier 6) |

Notes:

- **Rune categories:** every attack already holds a status or movement effect, so the rune of that category is blocked unless a rune
  may replace a built-in effect (powers-and-runes.md 4 and 9.7, open). Damage, Healing and Usage runes stay available.
- Numbers in brackets are the value at the level the power is gained.

### 3.1 Upgrades

At levels **8, 12, 18 and 23** the player picks one of the class's powers (attack or passive that has sockets); it gains **+1 socket**, up to 6 (level-progression.md 3.1). Class attack sockets are about 13 at level 20 and 20 at level 30.

## 4. Passives

| Level | Passive | Effect | Notes |
|---|---|---|---|
| 1 | **Riposte** | reaction, once per round: when a melee attack misses you, the attacker takes 5 damage (+10 from level 9) | flat package, rules.md 3.4; needs a hook "attack misses" |
| 3 | **Steady Stance** | +2 Will against attacks from enemies you have marked | fills part of the Heavy-armor weak save (Will); conditional, so not counted in the always-on Will |
| 15 | **Perfect Parry** | reaction, once per fight: reduce the damage of one hit against you by 20 | flat package, resist 20 as rules.md 3.4 gives from level 13; listed, not added to effective AC |
| 29 | **Duelist's Poise** | +2 to all defenses against attacks from enemies you have marked | extends Steady Stance from Will to every defense; flat package, rules.md 3.4 |

## 5. Needs tweaking and tuning

1. **No power is tested.** All damage values follow the pricing formulas, but whether the class lands within drift of the baseline
   (rules.md 5.7) has not been measured.
2. **Simulator support today (2026-11-18):** damage, statuses (Marking Strike and Pinning Thrust apply Marked, Pommel Bash Dazed, Pinning Thrust
   Immobilized, Crippling Blow Weakened), Riposte, Steady Stance, Perfect Parry, Duelist's Poise and Iron Counter (the reaction attack; the bot values it
   at 70 % of a basic attack). **Push** (Shield Bash, Annihilating Blow) is missing.
3. **Marked is a soft mark.** A simulated creature picks the target with the best expected value, so −2 on attacks against anyone but
   the Duelist changes its choice only when the hit chances are close. Measured at level 10: about +0.4 points of win rate (noise
   level). Steady Stance and Duelist's Poise (+2 Will, then +2 to every defense, against attacks from enemies the Duelist has marked) are simulated.
4. **Duelist and Marshal overlap** in armor family and the Fighter pair; the Duelist counters and marks, the Marshal commands and
   boosts. Keep the power styles apart.
5. **Duelist on Agility** is a proposal: its attack uses Agility and its armor requires Might and Agility. If it plays badly, the
   fallback is a Might-based defender.
6. **Weak Will** (Heavy armor) is covered only conditionally (Steady Stance). Check against Will-targeting creatures.
7. **Sturdy HP and Heavy armor** both lean toward defense; check that the class is not too hard to kill relative to its damage
   (basic damage is W, but the powers sit near W).
8. **Level distribution** of powers (1, 1, 5, 10, 20, 26), the passive levels (1, 3, 15, 29) and the upgrades (8, 12, 18, 23) are drafts, see [level-progression.md](../level-progression.md).

## 6. Open points

1. Whether a built-in effect can be replaced by a rune of the same category (powers-and-runes.md 9.7).
2. Rune affinity: whether the Duelist has a discount or an extra socket for Status runes.
3. **Marked** is defined (rules.md 2.1: soft mark, −2 per target, until the end of its next turn); what remains is how creatures
   respond to it in the simulator and whether −1 hit damage is the right price.
4. Race interactions to check: Human's Provoke (−2 attacks against anyone but the bearer) and Marking Strike do almost the same;
   Dwarf's Stout and Duelist's Perfect Parry both reduce damage.
