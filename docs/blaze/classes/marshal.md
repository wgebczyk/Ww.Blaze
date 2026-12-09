# Blaze: Marshal (draft)

Status: **draft for tuning**, a class page for [classes.md](../classes.md). Pricing follows [rules.md](../rules.md) 3.3 and 5.5,
sockets and runes follow [powers-and-runes.md](../powers-and-runes.md). **Every power below is a first proposal; the damage,
levels, passives and effects need tweaking and tuning with the balance simulator.** Numbers marked *(tunable)* are starting values.

## 1. Summary

| Item | Value |
|---|---|
| Archetype | Fighter (Might + Agility, Heavy armor, weak save: Will) |
| Role | support |
| HP adjustment | standard (0) |
| Attack attributes | melee: Might; Close: Might |
| Weapon of choice | spear or banner-staff (weapon tier and accuracy from rules.md 5.4) |
| Identity | commands: grants allies attacks, bonuses and movement; a front-line leader |

**W** below is the basic hit damage of the hero's weapon tier: 10 at levels 1–5, 15 at 6–10, 20 at 11–14, 25 at 15–19,
30 at 20–24, 35 at 25–30 (rules.md 5.4). Encounter usage is +2, Close −3 (rules.md 3.3). **Ally riders** are priced as *design prices*:
an ally buff (a flat package of rules.md 3.4) costs −2 hit damage, an ally shift costs −2.5 (the shift price of
powers-and-runes.md 3.1), and an ally basic attack is priced like a multi-attack, −4 hit damage and −1 attack.

## 2. Basic attack

**Spear Thrust**: Melee vs AC, hit damage W, at-will, no sockets (powers-and-runes.md 2).

## 3. Attacks

Count beyond the basic attack follows rules.md 5.5: 2 at level 1, 3 at level 5, 4 at level 10, 5 at level 20, 6 at level 26 *(tunable)*.
Sockets equal the power's tier (levels 1–5 tier 1, 6–10 tier 2, 11–14 tier 3, 15–19 tier 4, 20–24 tier 5, 25–30 tier 6).

| Level | Power | Usage | Kind and target | Hit damage | Effect | Pricing | Sockets |
|---|---|---|---|---|---|---|---|
| 1 | **Directing Strike** | at-will | Melee vs Reflex | **W − 2.5** (about 8) | one ally within 5 squares may shift 2 | −2.5 ally shift | 1 (tier 1) |
| 1 | **Battle Cry** | encounter | Close burst 2 vs Will | **W − 3** (7) | allies in the burst get +2 attack until the end of their next turn | +2 encounter, −3 Close, −2 ally buff | 1 (tier 1) |
| 5 | **Coordinated Strike** | encounter | Melee vs AC | **W − 2** (8); attack −1 | one ally within 5 squares makes a basic attack against the same target | +2 encounter, −4 ally attack | 1 (tier 1) |
| 10 | **Focus Fire** | encounter | Melee vs AC | **W** (15) | allies deal +10 damage (+5 below level 9) to the target until the end of your next turn | +2 encounter, −2 ally buff | 2 (tier 2) |
| 20 | **Banner of Victory** | encounter | Close burst 4 vs Will | **W − 5** (25) | allies in the burst get +2 attack and +2 AC until the end of their next turn | +2 encounter, −3 Close, −4 two ally buffs | 5 (tier 5) |
| 26 | **Decisive Command** | encounter | Melee vs AC | **W − 5** (30); attack −1 | two allies within 5 squares each make a basic attack against the same target | +2 encounter, −7 two ally attacks | 6 (tier 6) |

Notes:

- **Rune categories:** the ally riders are built into the powers, so no rune of the categories Status, Movement or Multi is blocked by
  them except where a power already holds one (Coordinated Strike counts as multi). Whether a rune may replace a built-in effect is open
  (powers-and-runes.md 9.7).
- Numbers in brackets are the value at the level the power is gained.
- **Focus Fire** damage step follows rules.md 3.4 (+5, +10 from about level 9); at level 10 it is +10.

### 3.1 Upgrades

At levels **8, 12, 18 and 23** the player picks one of the class's powers (attack or passive that has sockets); it gains **+1 socket**, up to 6 (level-progression.md 3.1). Class attack sockets are about 13 at level 20 and 20 at level 30.

## 4. Passives

| Level | Passive | Effect | Notes |
|---|---|---|---|
| 1 | **Exploit Opening** | +5 damage against a target that an ally damaged since your last turn | flat package, rules.md 3.4; **no step to +10** (tuned: with the step the Marshal led the class swap table by 3 to 7 points, see class-balance-review.md 8) |
| 3 | **Commander's Calm** | +2 Will against Close and Area attacks | covers part of the Heavy-armor weak save (Will); conditional, so not counted in the always-on Will |
| 15 | **Inspire Greatness** | reaction, once per round: when an ally within 5 squares hits an enemy, that ally deals +5 damage (+10 from level 9) | flat package; needs an ally-targeting rule |
| 29 | **Leader's Presence** | allies within 5 squares have +2 Will | flat package, rules.md 3.4; counts against the aura cap of races.md 3.1 if it overlaps an aura |

## 5. Needs tweaking and tuning

1. **No power is tested.** All damage values follow the pricing formulas, but whether the class lands within drift of the baseline
   (rules.md 5.7) has not been measured.
2. **Simulator support today (2026-11-18):** ally buffs, ally attacks, Focus Fire, the passives and the positioning of the rooms map. Directing Strike's ally
   shift is played with a simple rule (the best attacker among the allies within 5 squares shifts 2: a melee ally not yet in contact closes in, a ranged
   ally that has an enemy next to it steps away); the bot values it at 0.5 per ally.
3. **Ally riders are design prices.** A +2 attack or +10 damage to a party of 4 is worth far more than to one hero; the −2 hit price
   is probably too low for the Close bursts that reach several allies (Battle Cry, Banner of Victory). Check with party-size runs
   (2, 3 and 4 heroes).
4. **Coordinated Strike gives an ally a free attack,** priced like a multi-attack (−4). Its value depends on the ally's own damage, so
   it is stronger next to a Berserker than next to a Cleric; a cap (a basic attack only, no powers) is assumed.
5. **Overlap with other support:** Bard (Inspiring Strike, Crescendo), Cleric (Zeal, Warding Prayer) and race ally auras
   (Rally, Keen Aim) all add attack or defense. Keep the sum of the buffs on one hero below an agreed cap (the aura cap in races.md
   does not cover power riders).
6. **Weak Will** (Heavy armor) is covered only conditionally (Commander's Calm).
7. **Duelist overlap:** Duelist and Marshal share the Fighter pair and Heavy armor; the Duelist counters and marks, the Marshal
   commands and boosts. Keep the power styles apart.
8. **Level distribution** of powers (1, 1, 5, 10, 20, 26), the passive levels (1, 3, 15, 29) and the upgrades (8, 12, 18, 23) are drafts, see [level-progression.md](../level-progression.md).

## 6. Open points

1. Whether a built-in effect can be replaced by a rune of the same category (powers-and-runes.md 9.7).
2. Rune affinity: whether the Marshal has a discount or an extra socket for Status or Movement runes.
3. A cap on the total ally buffs one hero can hold (powers and auras together).
4. Race interactions to check: Human's Rally (+2 attack) and Battle Cry (+2 attack) both buff attack; Gnome's Trickery and
   Commander's Calm both protect against Close and Area attacks.
