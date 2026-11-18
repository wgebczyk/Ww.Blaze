# Blaze: cross-class balance review (draft)

Status: **draft, a paper review**. A companion to [rules.md](rules.md), [races.md](races.md), [classes.md](classes.md) and the
class pages in [classes/](classes/). All numbers are hand-computed from the documents and **nothing here is simulated**; most
of the classes cannot be simulated yet (statuses, reactions, ally buffs and positioning are missing, see
[dungeon-runs.md](dungeon-runs.md) 7). Percentages marked as guesses are assumptions to test.

Findings are ranked by how much they could break balance. Every one needs to be checked with the balance simulator before
a rule changes.

## 1. Conditional damage passives are inconsistent

Seven classes have a "+5 damage (+10 from level 7) on a condition" passive (rules.md 3.4). At level 10 (W = 15) that is +67 % on a
basic hit, so how easy the condition is to meet decides the class's real damage. Rough effective single-target damage per round
at level 10 (hit damage of the at-will plus the passive, weighted by how often the condition is met; **guesses**):

| Class | At-will hit | Passive condition | Condition met (guess) | Effective damage |
|---|---|---|---|---|
| Duelist | 15 | none | none | **15** |
| Bard | 13–15 | a status from its own encounter powers | rare | **15–17** |
| Cleric | 13 | an ally within 5 squares is bloodied | about 40 % | **17** |
| Assassin | 15 | target is bloodied | about 40 % | **19** |
| Berserker | 17 | you are bloodied | about 30 % | **20** |
| Scout | 12 | slowed or immobilized (its own at-will does it) | about 90 % | **21** |
| Marshal | 15 | an ally damaged the target | about 70 % | **22** |
| Sorcerer | 7 + ongoing 10 | ongoing damage from you (its own at-will does it) | about 90 % | **about 26** |
| Wizard | 12 per target | none | none | **12 × targets** |

Problems:

- **Scout and Sorcerer trigger their own bonus** with an at-will, so it is nearly always on. Marshal's Exploit Opening is nearly
  always on in a party. A support class and two ranged classes lead single-target damage.
- **Twin Fangs** (Assassin) can add Opportunist to both hits.

Proposals:

- A global rule: **conditional damage packages apply once per turn.**
- Gate Exploit Snare and Kindling behind a condition the at-will cannot create itself (for example "once per round", or only from a
  different power).
- Narrow Exploit Opening to a bloodied target, or leave it at +5 with no step.

## 2. Attack bonuses can stack without limit

Rally, Keen Aim, Battle Cry, Inspiring Strike, Spell Focus, Clear Shot and Coordinated Strike all give attack. The baseline attack
bonus is L + 5, ±2 (rules.md 3.1). With Rally, Battle Cry and Inspiring Strike a hero gets +6; the hit chance against a baseline
defense goes from about 55 % to about 85 %. No rule says bonuses of the same type do not stack, and the aura cap proposed in
[races.md](races.md) does not cover power riders.

Proposal: the highest bonus of each type applies, or ally attack bonuses are capped at +4 in total.

## 3. Race auras are outliers

- **Verdant Calm (Sylvaren):** heals 5, then 10 from level 7, **every turn** to each bloodied ally in a radius of 3–4. Three rounds
  is 30 HP, about half a level-10 hero's HP. It beats every Cleric power (one 10 HP heal per fight) and competes with surges
  (dungeon-runs.md 4). Make it once per fight per ally, or bearer only.
- **Thornbark (Sylvaren):** 10 damage per enemy in range per round from level 7, about 67 % of a basic hit as a free extra attack.
  Fine against 1–2 monsters per room (dungeon-runs.md 2), but it scales with room size and boss adds.
- **Rally (Human):** a flat +2 attack for the whole party, the stacking problem of section 2.

## 3b. Status prices do not match their strength

- **Immobilized** costs −1, the same as slowed, but is much stronger; it is also the Scout's at-will rider, applied every round for −1.
- **Close and Area statuses** pay the same price as single-target ones. Reality Warp (an Area stun, −3) hits several enemies for the
  price of one, and cost is not additive across monsters (dungeon-runs.md 3).
- **Weakened** appears on four classes (Duelist level 20, Wizard 10, Bard 5, Berserker 10) at the same price; check the price and the
  overlap between players.
- **Dominated** costs −7 (W − 7 = 23 at level 20), which is cheap for taking an enemy out.

Proposals: raise immobilized to −1.5 or −2; add a surcharge of about −1 for statuses on Close and Area attacks.

## 4. HP and defense adjustments

- **Frail and sturdy are flat ±10.** Against baseline HP that is −67 % at level 1, −15 % at level 10, −6 % at level 20 and −3 % at
  level 30 (rules.md 3.1). Frail mages are fragile only early. Use a percentage or a minimum.
- **Two-handed against a shield:** rules.md 5.4 lists armor, shield and weapon as separate slots. A two-handed Berserker has no stated
  disadvantage against the Duelist's shield (+2 AC). Decide whether two-handed excludes the shield.
- **Weak-save coverage is uneven:** all three Fighters have a conditional passive for Will, Wizard has one for Reflex, and **none of the
  three Rogues covers Fortitude**; Cleric and Sorcerer have no weak-save passive.
- **Cloth AC at level 10** is about 18 against a baseline of 23 (rules.md 5.4). Wizard and Cleric have no self AC fix (Arcane Ward is
  Sorcerer only), and the Cleric has standard HP: a durable mage.

## 5. Smaller points

- **Encounter powers dominate.** By level 10 a hero has 3 encounter powers and few rounds per fight, so the encounter set decides
  damage more than the at-will; encounter pricing is only +2 (rules.md 3.3).
- **Healing sources** are many (Sylvaren aura, Cleric, Berserker, surges) and have no single budget.
- **Mage dominance** (dungeon-runs.md 6.3): Wizard (Area control) and Sorcerer (sustained single-target damage) are the two classes most
  likely to lead on the empty map.
- **All classes share one level schedule** (attacks at levels 1, 1, 5, 10, 20; passives at 1, 5, 15), so no class has a different
  power curve.
- **Level 1 is harsh for frail classes:** 15 baseline HP minus 10 leaves 5 HP (also noted on the Sorcerer and Wizard pages).

## 6. Suggested order

1. Add the global rules of sections 1 and 2 (conditional damage once per turn, an attack-bonus cap) to rules.md.
2. Retune Verdant Calm, Thornbark, Exploit Snare, Kindling and Exploit Opening.
3. Reprice statuses (section 3b) and decide frail and sturdy (section 4).
4. Build the simulator pieces in this order: statuses (slowed, immobilized, dazed, weakened), ally buffs, reactions, then positioning.
   Then run `--probe`, `--dungeon` and the class-mix table (dungeon-runs.md 6.3) against drift (rules.md 5.7).

## 7. Open points

1. Whether the global rules of sections 1 and 2 are accepted, and in which form.
2. A single healing budget per fight across race, class and surges.
3. Whether two-handed weapons exclude the shield.
4. Weak-save coverage for the Rogue classes.

## 8. First simulation results and what to re-measure (added after the class simulation)

The balance tool now simulates all nine classes (`--classes`, `--parties`; see `Ww.Blaze.Tools.BalanceRipper`): class powers, the level 1, 3
and 15 passives, statuses, ally buffs, heals and ally attacks. Not yet simulated: marks (Duelist Steady Stance, Poise), shifts, Scout Evasive
Roll, Wizard Spell Mastery. Status effects (what slowed, dazed, weakened and the rest do) are **simulator proposals**, because the docs only
price them. Results below are one 16 x 16 grid with a greedy bot, level 5 to 20, noise 1 to 2 points of win rate.

What the runs showed (win-rate change when a class replaces a generic hero, mean over slots, level 10 / 15 / 20):

| Finding | Detail |
|---|---|
| Strongest | Marshal (before tuning: +16 / +16 / +19; after: +12 / +13 / +19), Wizard (+13 / +18 / +21), Sorcerer (+13 / +15 / +18), Scout (+11 / +15 / +18), Bard (+12 / +15 / +16) |
| Weakest | Cleric (−3 / −1 / +2), Berserker (+5 / +7 / +6), Assassin (+7 / +3 / +11) |
| Best parties of 4 | Wizard, Bard, Scout, Sorcerer in some mix; the worst are four melee classes with a Cleric |
| Once per turn (section 1) | changes nothing (0.3 points or less): each hero attacks once a turn, so it never limits the passives |
| Gating the at-will combo (section 1) | removes about 4 points of the Scout's lead when the bot plays the combo, almost nothing for the Sorcerer (Kindling is worth under 0.5 point) |
| Narrowing Exploit Opening | flat +5: Marshal −4 points at level 10 and 15 (and about −1 at level 20); bloodied target only: −2 to −3. **Adopted: flat +5 (section 8.2)** |
| Focus Fire +10 → +5 or removed | about −1 point or less: not what drives the Marshal |
| Attack-bonus cap (section 2) | no measurable effect with class powers alone; Rally on top of class buffs was **not** tested |

### 8.2 Marshal tuned: Exploit Opening flat +5

What the Marshal's lead is made of (mean win change, level 10 / 15 / 20, 1000 fights per room): Exploit Opening about 7 / 4 / 1 points,
the ally effects (Battle Cry, Coordinated Strike, Focus Fire, Banner of Victory) about 5 / 4 / 2, Inspire Greatness (level 15) about 5 at
level 15, the rest is the class chassis. Note that the comparison hero has one power at every level while classes gain powers, so every
class swing grows with level; compare classes with each other, not with zero.

| Marshal variant | L10 | L15 | L20 |
|---|---|---|---|
| Exploit Opening +5/+10 step (before) | +15.8 | +16.6 | +19.2 |
| **Exploit Opening flat +5 (adopted)** | **+12.0** | **+12.9** | **+18.9** |
| flat +5 and Inspire Greatness flat +5 | +12.0 | +8.7 | +17.7 |
| Exploit Opening bloodied target only | +13.7 | +15.6 | +18.9 |
| no Exploit Opening | +8.8 | +12.3 | +17.8 |

The other classes sit at about +8.5 (level 10), +10 (level 15) and +13 (level 20) on average, with Wizard, Sorcerer, Scout and Bard in front, so
the Marshal is now inside that group, not above it. Inspire Greatness was not changed: with it also flat the Marshal falls below the median at
level 15. Switches: `--opening <flat|step|bloodied|bloodiedflat|none>` (default `flat`), `--inspire <default|flat|fight|flatfight>`.
The Marshal's level 20 value stays high (+19) with every variant; it comes from the chassis and the ally effects, and from the fact that
the other classes' top group is also at +16 to +21, so it is for the map re-measure (8.1) to say whether it is a real outlier.

### 8.1 Re-measure once the map has line of sight and obstacles

The map is an **empty grid**: no walls, cover or line of sight, so ranged and area classes kite and reach everything, and melee classes
(Duelist, Berserker, Assassin) are probably underrated while Wizard, Sorcerer and Scout are probably overrated (dungeon-runs.md 7). When
obstacles and line of sight exist, **repeat these measurements before changing any rule**:

1. The class swap table (`--classes`) and the party table (`--parties`) at levels 5, 10, 15 and 20.
2. The Marshal's lead and the proposal that costs it points (Exploit Opening flat or bloodied, `--opening`). Focus Fire is not the driver (+10 → +5 or removed: about −1 point), so no switch is kept for it.
3. The Scout combo gate (`--gate` with `--combobot`) and Kindling.
4. Status strength (stun, daze, immobilize), which is probably inflated by rooms of only 1 to 2 monsters; try larger rooms too.
5. The Cleric's healing budget against surges, and the Cleric's and Berserker's standing.
6. The attack-bonus cap with Rally and a Marshal or Bard in the same party, and two-handed weapons without a shield (open point 3).

Also still to build before the numbers are complete: marks, shifts, Scout Evasive Roll, Wizard Spell Mastery, and a smarter bot (it rarely
chains an at-will into its own passive, and values buffs and heals with a rough rule).

### 8.3 First re-measure on the rooms map (item 1 of 8.1 only)

The simulator now has a rooms map (`--map rooms`, the default; `--map empty` reproduces the earlier numbers bit for bit): a 16 × 16 field
(`--mapsize`) with random layouts from a pool of 32 per size: pillars, wall segments and rubble. Walls block movement and line of sight,
rubble costs 2, creatures never block sight, enemies block movement, a diagonal step may not cut a wall corner. Single-target attacks and
Close attacks need line of sight to each target; an Area attack needs sight to its centre and hits the targets the centre can see. Heroes
enter on the west edge, enemies start on random open squares of the east half; the bot walks around walls toward the nearest enemy.
Auras, ally effects and reactions still ignore walls (distance only). Same seed, 400 runs per class row (`--classes`), 150 per party.

Base party win rate (mean over 2-4 monsters), empty → rooms: level 5 53 → 61, level 10 52 → 58, level 15 44 → 52, level 20 61 → 67. Rooms are
easier for the generic party: enemies start closer than at the far edge, and walls give the heroes cover.

Mean win change when the class replaces one hero (columns "mean" of `--classes`), empty → rooms:

| class | level 5 | level 10 | level 15 | level 20 |
|---|---|---|---|---|
| duelist | +12.3 → +12.5 | +6.4 → +7.6 | +15.9 → +13.4 | −1.1 → +0.6 |
| berserker | +5.9 → +3.3 | +4.4 → +4.2 | +6.1 → +4.4 | +8.0 → +6.9 |
| marshal | +8.4 → +8.9 | +9.7 → +11.3 | +10.0 → +10.0 | +17.9 → +18.8 |
| assassin | +3.3 → +2.8 | +5.1 → +5.3 | +2.2 → +2.9 | +9.6 → +9.9 |
| scout | +9.1 → +2.8 | +9.9 → +6.1 | +15.9 → +10.3 | +14.5 → +12.4 |
| bard | +4.5 → +2.1 | +7.4 → +7.6 | +9.8 → +10.5 | +13.3 → +12.6 |
| wizard | −0.6 → −3.6 | +6.5 → +4.8 | +11.9 → +10.8 | +29.3 → +26.9 |
| sorcerer | +2.9 → −2.4 | +12.3 → +7.4 | +14.4 → +8.1 | +27.1 → +22.1 |
| cleric | +2.9 → +0.8 | +1.5 → +0.5 | +5.6 → +4.1 | +0.6 → +0.2 |

What it says (noise 1 to 2 points; one seed):

- **Scout and Sorcerer lose the most** (about 3 to 8 points at every level), as predicted for ranged and Area classes. Wizard loses 1 to 3.
- **The melee classes do not gain much.** Duelist is about unchanged, Berserker loses a little. The "melee is underrated" half of the
  prediction is not confirmed on this map; the layouts are sparse (cover is thin) and the bot still moves greedily.
- **The ranking stays.** Sorcerer, Wizard, Marshal and Bard lead at level 20, and the best parties are still built around Wizard, Bard
  and Sorcerer. Cleric stays at about zero at every level. No class rule is changed on this evidence.
- Parties: the top 10 at level 10 and 20 is the same mix of Bard, Wizard, Sorcerer and Marshal; Scout drops out of the top 3.

Not yet re-measured: items 2 to 6 of 8.1, and a denser map (more walls, narrower rooms) to see whether the ranged drop deepens.
