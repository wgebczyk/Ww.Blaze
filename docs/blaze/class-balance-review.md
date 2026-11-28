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
  price of one, and cost is not additive across monsters (dungeon-runs.md 3). **Measured and repriced 2026-11-19** (powers-and-runes.md 8.4): as written it was
  worth 5 to 10 win points above a plain power at levels 20 and 25; it now pays the Stunned rune price (hit 5, −2 attack, a one-turn stun) and the Wizard
  loses 4 to 5 own-slot win points (level 20 +25.9 → +20.4, level 25 +21.5 → +17.3). Silent Kill (single target) measured +1 to +2 and is unchanged.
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

Not yet re-measured: items 2 to 6 of 8.1, and a denser map (more walls, narrower rooms) to see whether the ranged drop deepens. *(Done: 8.4 to 8.7; the denser map does not deepen the drop.)*

### 8.4 The small global rules: evidence (roadmap step 4, 2026-11-18)

Rooms map, same simulator as 8.3. New experiment switches: `--attackcap n`, `--shield <classes>`, `--aurarunemode once`, and the monster mixes
`fort`, `will`, `areafort`, `areareflex`, `areawill`. Noise is 1 to 2 points. These are measurements for the decisions in
[roadmap.md](roadmap.md) items 4 to 7 and 11; none of them changes a rule yet.

**Item 4, attack-bonus cap.** Party marshal:human (Rally), bard, scout, wizard, 800 fights per row, win rate against 4 monsters:

| Rule | Level 10 | Level 20 |
|---|---|---|
| No Rally aura | 62 % | 99 % |
| Highest buff of a kind (the simulator default) | 82 % | 100 % |
| All buffs stack (`--stackbuffs`) | 82 % | 100 % |
| Cap +4 / +3 / +2 on bonuses from other creatures | 82 % | 100 % |

Stacking changes nothing and a cap changes nothing, down to +2: the buffs are encounter powers or hit one ally, so Rally plus a power buff on the same
attack is rare. What the table shows instead is that **Rally itself is strong** (+20 points at 4 monsters in an attack-support party).

**Item 6, two-handed against a shield.** Berserker, 1000 fights per row; own win change (points) without and with a shield (+2 AC):

| Level | No shield (today) | Shield |
|---|---|---|
| 5 | −5.2 | 0.0 |
| 10 | −0.7 | +3.6 |
| 15 | +1.1 | +4.1 |
| 20 | +10.2 | +12.3 |

A shield is worth about +4 points at levels 5 to 15 and +2 at 20. In the simulator a two-handed weapon has no upside (every weapon of a tier does the same
damage), so excluding the shield is a pure cost until weapon types have different numbers (open point 10).

**Item 7, weak-save coverage.** Four heroes of one archetype against the same Area burst aimed at one defense, win rate against 3 monsters, 2000 fights
(weak save: fighter Will, rogue Fortitude, mage Reflex):

| Level | Fighter: Fort / Reflex / **Will** | Rogue: **Fort** / Reflex / Will | Mage: Fort / **Reflex** / Will |
|---|---|---|---|
| 5 | 95 / 94 / **93** | **44** / 52 / 48 | 13 / **11** / 16 |
| 10 | 86 / 84 / **80** | **47** / 56 / 52 | 40 / **33** / 47 |
| 15 | 74 / 71 / **68** | **14** / 21 / 17 | 54 / **48** / 59 |
| 20 | 70 / 67 / **64** | 66 / 72 / 69 | 96 / 95 / 97 |

Every archetype pays 5 to 10 points on its weak save when every monster targets it, and the rogue's Fortitude gap is the same size as the fighter's Will gap
and the mage's Reflex gap. Only the fighter classes (all three) and the Wizard have a conditional passive for their weak save; the rogue classes do not, and
they are not behind: Assassin, Scout and Bard are mid to high in 8.3.

**Item 5, healing budget.** Value of Verdant Calm (total win change for the Sylvaren aura, mean over bearers, 800 fights):

| Party | Level 10 | Level 15 |
|---|---|---|
| duelist, marshal, wizard, assassin (no healer) | +5.0 | +2.1 |
| duelist, assassin, scout, sorcerer (no healer) | +1.8 | +1.8 |
| duelist, marshal, wizard, cleric | +5.2 | +2.8 |
| berserker, marshal, wizard, cleric (three heal sources) | +4.7 | +2.6 |
| berserker, cleric, marshal, bard | +4.3 | +4.2 |

A healer in the party does not make Verdant Calm worth less (or more): the sources add up. These parties already win 80 to 90 % of the time, so headroom
is limited; Cleric itself is still near zero in 8.3, so healing is not over-budget today.

**Item 11, status runes on enemy auras.** Aura number set to 0 so only the rune counts; win points added by the aura, mean of Human and Dwarf,
400 fights. "While" = the status lasts while the enemy is in range, no save (races.md 5.3); "once" = applied once per enemy per fight, save ends:

| Rune | Level 5 while / once | Level 10 while / once |
|---|---|---|
| Slowed | +1.4 / +0.7 | +2.6 / +1.1 |
| Immobilized | +3.6 / +2.3 | +6.3 / +3.6 |
| Dazed | +3.0 / +1.9 | +5.3 / +3.3 |
| Weakened | +6.5 / +4.6 | +8.0 / +5.3 |
| Blinded | +4.3 / +3.1 | +5.2 / +3.8 |
| Stunned | +18.0 / +9.9 | +22.3 / +11.9 |

(The "while" column is lower than the races.md 5.3 table because that one was measured on the empty map and includes more than the aura effect; compare the
two columns of this table with each other.) A tuned aura is worth about +3. In "once" mode Immobilized, Dazed and Blinded fit that budget, Slowed is
weak, Weakened is a little over, and Stunned is still far over.

**Decided (2026-11-18):**

| Item | Decision |
|---|---|
| 4 Attack-bonus cap | Ally powers of the same kind do not stack (the highest applies); an aura adds to a power's bonus; no cap (rules.md 2). |
| 5 Healing budget | No budget rule; each source is priced on its own. Revisit when Heal runes are measured. |
| 6 Two-handed and shield | Any hero may carry a shield; revisit when weapon types have numbers (rules.md 5.4). The simulator's Berserker now carries one. |
| 11 Status runes on auras | Once per enemy per fight with a save; Slowed, Immobilized, Dazed and Blinded allowed, Weakened and Stunned power-only (races.md 4). |
| 7 Weak-save coverage | No rule (confirmed 2026-11-18). Every archetype pays about the same on its weak save and the rogue classes are not behind. |

### 8.5 Marks, Spell Mastery, shifts, Evasive Roll and Iron Counter now simulated (roadmap step 5, 2026-11-18)

New in the simulator (rooms map, 600 fights per row, same seed before and after; classes that none of this touches give identical rows):

- **Marks:** Steady Stance (+2 Will against attacks from enemies the Duelist has marked) and Duelist's Poise (+2 to every defense against them).
- **Spell Mastery** (Wizard, level 15): once per fight one Close or Area attack is one size larger. Bot rule: spend it the first time the larger size hits
  more enemies; this is not always the best moment.
- **Shifts:** Skirmish Shot (the bot may stand 2 squares further away for that attack), Vanishing Strike (after the attack the Assassin moves up to
  2 squares to the least threatened square: an adjacent enemy counts 3, an enemy that sees it within 8 squares counts 1), and Directing Strike (the best
  attacker among the allies within 5 squares shifts 2: a melee ally not in contact closes in, a ranged ally with an enemy next to it steps away).
- **Evasive Roll** (Scout, level 29): when an enemy ends its move next to the Scout, the Scout shifts 2 to the least threatened square, once per round; the enemy then
  picks its attack again.
- **Iron Counter** (Duelist, level 26): until its next turn the Duelist makes a basic attack against the first enemy that attacks it, if the enemy is within
  reach. The bot values the counter at 70 % of a basic attack.

Change in win points (own = the class replaces the generic hero of its archetype, mean = mean over the three slots), before → after:

| Feature | Class and level | Own | Mean | Reading |
|---|---|---|---|---|
| Spell Mastery | Wizard 15 | +10.6 → +12.5 | +11.6 → +14.6 | worth about 2 to 3 points, and it adds to the class that already leads |
| | Wizard 20 | +26.7 → +28.9 | +28.1 → +30.0 | |
| | Wizard 26 | +15.1 → +16.3 | +15.3 → +16.7 | |
| | Wizard 30 | +20.7 → +22.5 | +15.7 → +17.7 | |
| Evasive Roll | Scout 30 | +11.5 → +14.3 | +15.5 → +16.6 | worth about 1 to 3 points at the one level it exists |
| Steady Stance | Duelist 3 to 20 | unchanged | unchanged | never fires: see below |
| Duelist's Poise | Duelist 30 (2000 fights) | +5.7 → +6.4 | +11.0 → +11.9 | under 1 point |
| Iron Counter | Duelist 26 (2000 fights) | +8.3 → +8.4 | +8.1 → +7.5 | no gain; the counter rarely fires or rarely matters |
| Skirmish Shot, Vanishing Strike, Directing Strike | Scout 5 and 10, Assassin 5 to 30, Marshal 1 to 30 | within ±1.3 | within ±0.4 | no measurable effect |

What it says:

- **Nothing here changes a rule.** Every feature except Spell Mastery and Evasive Roll is within the noise (1 to 2 points). Shifts are cheap in this model: there are no
  opportunity attacks, so a shift is just extra movement, and monsters walk 5 to 7 squares a turn anyway. If a shift price of −2.5 hit damage is worth keeping,
  it needs a setting where position matters more (opportunity attacks, larger rooms, ranged enemies that kite).
- **Marks do not fire because the bot never uses Marking Strike.** A status rider is valued at its design price, so Marking Strike (W − 1 plus a mark worth 1) ties with
  the basic attack, and ties go to the basic attack. The same holds for other at-will status powers whose value only equals their price. The switch `--powerties`
  makes a power win exact ties. It changes nothing for most classes (level 10: within 0.5 point), but the Duelist at level 5 drops from +2.4 to −2.3 own: **at
  low levels the mark does not pay back its −1 damage in the simulator**, because monsters choose targets by expected value and −2 matters only when hit
  chances are close (the same finding as duelist.md 3). Levels 10 and up: no difference. Whether this is the rule or the bot's target choice is open; the
  default stays as it was so earlier numbers remain comparable.
- **Evasive Roll and Spell Mastery** are the two features with a measurable effect, and both are small next to the class gaps of 8.3.

Not built: **push and pull** (Thunderclap, Shield Bash, Gravity Well, Annihilating Blow, Singularity). They need forced movement and are better built together with the
movement runes.

### 8.6 The Cleric (2026-11-18)

The `--classes` table puts the Cleric last (own win about 0 at levels 5 to 26). New switches for this look: `--diag <class>` (what a class does per fight),
`--healmult` and `--resistmult` (scale power heals and wards). Rooms map, same seeds.

**1. In a single fight the Cleric is an average mage, and healing does not register.**

- Damage per fight is the same as the generic mage it replaces: 27 against 31 at level 10, 100 against 100 at level 20 (Wizard 37 and 158, Sorcerer 24 and 110).
  Hit rates match too (a Will attack hits about as often as the Sorcerer's Reflex attack). It is not a weak attacker; it simply does not out-damage the generic hero.
- Its support is small in fight terms: a heal power restores about 4 HP per fight at level 10 and 18 at level 20, a ward is given about 0.5 times per fight, Warding Prayer
  turns about 0.1 hits into misses, Last Rite fires in 5 % of the fights at level 20. A hard fight costs the party 200 HP or more, so the heals are 2 to 3 % of it.
- Support on and off changes own win by only 0.5 to 2 points and party HP lost by 1.5 to 2.7 points. **Healing multiplied by 5 changes nothing** in this metric.
  A single full-HP fight is the wrong test for a healer: HP does not carry over, so a heal that matters over a dungeon is invisible here.

**2. In a dungeon the Cleric is better than the generic mage, and still the weakest of the classes tried.** Party fighter + X + rogue + fighter, policy "rush (clear 6)",
800 runs: level done (boss killed), share of the surge pool used, Wounds per run.

| X in the mage slot | Level 10: done / pool / Wounds | Level 20: done / pool / Wounds |
|---|---|---|
| generic mage | 81 % / 80 % / 4.1 | 87 % / 77 % / 2.5 |
| **Cleric** | **86 % / 75 % / 3.7** | **93 % / 63 % / 2.3** |
| Marshal | 88 % / 73 % / 3.0 | 98 % / 66 % / 1.6 |
| Wizard | 89 % / 73 % / 3.1 | 100 % / 43 % / 0.7 |
| Bard | 91 % / 66 % / 2.5 | 99 % / 49 % / 0.8 |
| Sorcerer | 98 % / 65 % / 2.2 | 99 % / 54 % / 0.9 |

Take the Cleric's support away (`--nobuffs --nopassives`) and it falls to 81 % and 86 %, equal to the generic mage: **its whole edge is the support**, worth about 5 points
of completion and 5 to 15 points of surge pool.

**3. More healing helps, up to a point.** Same dungeon, level 10 / level 20 done and pool used: heals ×1 86 % / 75 % and 93 % / 63 %; ×2 89 % / 72 % and 96 % / 57 %;
×3 89 % / 71 % and 95 % / 56 %; ×3 with wards ×2 the same. Doubling the heal brings the Cleric to Marshal at level 10 and close to Bard and Marshal at level 20; a third
times adds nothing, because a heal power is an encounter power (once per fight).

What it says:

- The class is not broken, and not simply "too weak": its damage is what the price formulas promise, and its support is real in the dungeon, but small. The dungeon, not
  `--classes`, is the right test for healers and supports; the class table understates them (Marshal and Bard too, to a lesser degree).
- Healing is limited by **count**, not by amount, once past ×2: one heal power per fight cannot help more. If the Cleric must reach Marshal and Bard, the levers are the
  heal amount of its powers (×2: 10 → 20 at levels 4 to 12, 20 → 40 from 13) or more heal opportunities (a second heal rider; an at-will heal), or a lower rider price.

**Decided (2026-11-18): the Cleric's heal powers heal twice the heal amount** (cleric.md 1, 3 and 6; Healing Smite 10, 20 and 40, Mass Renewal 40). Other heals keep the heal
amount, the price stays −2 hit damage, and the simulator now has it (`AllyEffect.Scale`; `--healmult` stays as an experiment on top). Result with the real switch: level 10
done 89 % with pool use 72 %, level 20 done 96 % with pool use 57 %. A second heal rider at level 5 is not measured and stays open.

#### Mass Renewal on its own (2026-11-18)

Mass Renewal (level 20, Close burst 4 against Will, hit damage W − 3, heals each ally in the burst twice the heal amount, once per fight) was flagged as possibly too strong: up to
160 HP across a party of 4. New switches: `--massrenewal burst,scale` (burst radius and heal scale) and `--smartheals` (the bot holds a heal power until it would restore a full heal,
or until round 5). Cleric in the mage slot of the dungeon level, rush policy, 800 runs; surge pool used (lower is better) and Wounds per run:

| Variant | Level 20 | Level 26 | Level 30 |
|---|---|---|---|
| **rule: burst 4, heal ×2** | 57 % / 2.2 | 57 % / 2.2 | 51 % / 1.8 |
| burst 4, heal ×1 | 61 % / 2.3 | 61 % / 2.2 | 55 % / 1.8 |
| no heal at all (the damage is left) | 66 % / 2.3 | 67 % / 2.2 | 60 % / 1.9 |
| burst 2, heal ×2 | 61 % / 2.1 | 60 % / 2.2 | 54 % / 1.9 |
| smart bot, burst 4, heal ×2 | 62 % / 2.1 | 61 % / 2.1 | 53 % / 1.8 |
| smart bot, no heal | 72 % / 2.4 | 70 % / 2.3 | 63 % / 1.9 |

Levels completed are 93 to 100 % in every row and do not separate the variants. For comparison at level 20 (pool / Wounds): Marshal 66 % / 1.6, Bard 49 % / 0.8, Wizard 43 % / 0.7, Sorcerer 54 % / 0.9.

What it says:

- **Mass Renewal is not too strong.** Its heal is worth about 9 points of surge pool against a version with no heal, and the doubling (×2 against ×1) about 4. Wounds barely move
  (0.1 or less). The Cleric still trails Bard, Wizard and Sorcerer on Wounds and matches Marshal on pool.
- **The bot is not hiding a big upside.** In one fight Mass Renewal restores only about 14 HP at level 20 and 19 at level 26 (against 160 possible), because fewer than one ally
  is hurt and in the burst when it is cast. Holding it until a full heal is available (`--smartheals`) does not help: the lost damage costs as much as the heal gains.
- **A smaller burst (2) costs about 3 points of pool** and no completions; it is not needed to hold the power back.

Decision: **keep burst 4 and the doubled heal**. cleric.md open question 5 is closed.

### 8.7 Denser map and the rest of the 8.1 list (2026-11-19)

New switch `--density x` multiplies the pillars, wall segments and rubble patches of the rooms map (default 1 = the layouts of 8.3, bit for bit;
3 = three times as many, roughly 15 % of a 16 × 16 field is wall). A layout is accepted only if every open square can be reached from the west edge, so a
dense room is never split into sealed areas; it can still have narrow gaps. Class table: 800 fights per row, same seed, `--classes` against the generic
party fighter, mage, rogue, fighter. The numbers below are today's simulator (the Berserker has its shield, Reality Warp is repriced, the Cleric heals
twice), so they are **not** comparable with 8.3; compare the two map columns with each other.

Base party win (mean over 2 to 4 monsters), sparse → dense: level 5: 68 → 69, level 10: 64 → 68, level 15: 64 → 66, level 20: 71 → 72.

Mean win change when the class replaces one hero (columns "mean" of `--classes`), sparse (density 1) → dense (density 3):

| class | level 5 | level 10 | level 15 | level 20 |
|---|---|---|---|---|
| duelist | +12.5 → +12.2 | +12.0 → +10.4 | +9.7 → +7.7 | +9.6 → +9.8 |
| berserker | +12.3 → +12.3 | +13.6 → +11.7 | +12.7 → +12.3 | +11.1 → +10.8 |
| marshal | +10.9 → +10.5 | +13.8 → +12.1 | +15.7 → +14.4 | +24.0 → +22.0 |
| assassin | +4.5 → +4.3 | +8.7 → +7.0 | +6.8 → +5.3 | +16.0 → +14.9 |
| scout | +3.3 → +4.3 | +8.4 → +8.1 | +13.1 → +14.7 | +19.2 → +18.9 |
| bard | +3.6 → +3.3 | +13.3 → +11.7 | +18.0 → +17.5 | +18.3 → +17.8 |
| wizard | +0.5 → +4.2 | +9.2 → +11.3 | +20.9 → +22.8 | +16.9 → +18.3 |
| sorcerer | +0.5 → +3.7 | +10.6 → +12.3 | +11.2 → +14.2 | +19.3 → +20.4 |
| cleric | +0.5 → +2.7 | +3.1 → +3.8 | +5.5 → +9.0 | +6.7 → +8.2 |

What it says (noise 1 to 2 points; one seed):

- **The ranking does not change and the prediction does not hold.** Nothing moves by more than 3 points (the Cleric at level 15, +3.5, is the largest). The ranged and Area
  classes (Wizard, Sorcerer, Scout) do not lose on the dense map; they gain 1 to 3 points, and the Cleric gains too. Cover helps the heroes as much as the
  monsters, and line of sight is blocked for the monsters' ranged attacks too. The melee classes do not gain: the Duelist loses about 2 at levels 10 and 15, the
  Marshal and Bard about 1 to 2. So the map's density is **not** what separates the classes. The earlier doubt ("Wizard, Sorcerer and Scout are probably
  overrated, melee underrated", roadmap 2.1 item 1) is not supported for density up to 3; what remains is the greedy bot.
- **Parties:** the best parties of 4 are the same mix on both maps (level 20: Marshal with Bard and Wizard, plus Sorcerer, Scout or Cleric, 77 to 83 % wins; level 10:
  Bard, Wizard, Sorcerer, Berserker and Marshal in some order, 43 to 48 %). The worst are not changed either.
- **Status strength (item 4):** Bard, Wizard and Scout are worth 6 to 9 points to their own win rate because of statuses (sparse level 10 / 20: Bard +7.6 / +8.2, Wizard
  +7.2 / +8.6, Scout +4.4 / +7.6; the Duelist 1 to 2, the Assassin about 1, everyone else 0). On the dense map the value drops by 0.5 to 2 points (Wizard 6.3 / 6.7, Scout 3.8 / 5.8), so density does not
  inflate it. Larger rooms could not be tried with this tool: the probe ladder with 5 or 6 monsters is lost by every party.
- **The Scout combo gate (item 3):** `--gate --combobot` costs the Scout 0.5 (level 10) and 1.2 (level 20) points and the Sorcerer 0.1 and 0.5, on the dense map:
  nothing like the 4 points seen on the empty map. Not worth a rule.
- **Marshal's Exploit Opening (item 2):** the original +5 / +10 step against the adopted flat +5 is worth +3.3 at level 10 and +0.5 at level 20 on the dense map, as on the
  sparse one (8.2). The flat +5 stands.
- Check on the baseline: this session's changes (runes, forced movement, brief statuses, density) do not change the generic base party; the build of the commit before this
  session gives the same base win rates (68 % at level 5, 64 % at level 10).

Still open from 8.1: the bot is greedy (it rarely chains an at-will into its own passive), and the classes' supports are better judged in the dungeon than in `--classes` (8.6).


### 8.8 Classes in dungeon mode (2026-11-19)

New report `--dungeonclasses` (DungeonClassReport.cs): one hero of the generic party (fighter, mage, rogue, fighter) is replaced by the class, and the party plays whole
dungeon levels (10 rooms, boss door after 6, 1 free surge per fight plus a pool of 5 per hero, Wounds, the boss rule of boss-and-town.md). Every party plays the **same dungeons**
(paired comparison) with the same dice streams. 1000 dungeons per party, two seeds, levels 5, 10, 15, 20 and 26. Two in-level policies: **rush** (clear 6 rooms, then the boss) and
**clear all** (all 10 rooms, then the boss; the hard one: the base party completes 20 to 48 %). Numbers are points of completed levels (boss killed) added by the class **in its own
slot** (Duelist, Berserker, Marshal replace a fighter; Assassin, Scout, Bard a rogue; Wizard, Sorcerer, Cleric the mage), mean of the two seeds (they agree within about 3).
Base party completes: rush 55 / 77 / 78 / 76 / 82 %, clear all 20 / 35 / 32 / 38 / 48 %, at levels 5 / 10 / 15 / 20 / 26.

| class | rush L5 | L10 | L15 | L20 | L26 | clear all L5 | L10 | L15 | L20 | L26 |
|---|---|---|---|---|---|---|---|---|---|---|
| sorcerer | **+27** | **+19** | +19 | **+22** | **+17** | **+35** | **+48** | +45 | **+56** | **+49** |
| scout | +18 | +13 | **+19** | +19 | +15 | +26 | +31 | **+53** | +47 | +45 |
| bard | +3 | +7 | +15 | +19 | +15 | +8 | +21 | +44 | +53 | +48 |
| marshal | 0 | +5 | +15 | +20 | +16 | +6 | +16 | +34 | +45 | +43 |
| wizard | 0 | +5 | +11 | +14 | +15 | +8 | +16 | +25 | +42 | +43 |
| assassin | +7 | +7 | +10 | +14 | +13 | +9 | +17 | +21 | +33 | +37 |
| cleric | +8 | +4 | +8 | +13 | +10 | +16 | +15 | +20 | +33 | +29 |
| berserker | +6 | +6 | +10 | +11 | +10 | +11 | +12 | +19 | +22 | +24 |
| duelist | +10 | +6 | +11 | +11 | +6 | +8 | +11 | +22 | +22 | +15 |

What it says:

- **The dungeon is a different test, and it reorders the classes.** Compared with the single fight (8.3 and the table of 2026-11-19): supports and control rise with level (Bard, Marshal, Scout, and the
  Wizard from level 15), and the melee classes fall behind (Duelist and Berserker are last from level 15). The Cleric's own-slot value at level 20 goes from +5 (one fight) to +13 (rush) and +33
  (clear all): healing and wards do pay over a level, as 8.6 argued. It is still in the bottom three at every level from 10, and below the Wizard.
- **Sorcerer is the outlier, at every level.** +27 and +19 against the next class at levels 5 and 10 (Scout +18 and +13) and clear all +48 against +31 at level 10. From level 15 it is in the top group (rush
  +19 to +22 with Scout, Marshal and Bard) but still first. In one fight its own-slot value is only +7 to +14, about the same as the Wizard's. It also cuts Wounds the most (about −2 per run at level 10,
  the others −0.5 to −1.5). The lead **does not come from its passives or status effects**: with passives, buffs and statuses all switched off it still adds +25 at level 5 and +15 to 17 at level 10.
  Rooms of 1 to 2 monsters favour single-target damage over Area (Wizard, +0 to +5 at levels 5 and 10): with 1.5 times the monsters per room the Wizard doubles at level 20 (+13 → +26), but the Sorcerer still leads
  (+21 → +48). **Cause found in 8.9**: the ongoing damage on its at-will Smoldering Bolt, worth much more to a lone carrier (ongoing damage does not stack) than the rune price measured with four carriers.
- **Duelist and Berserker**: fine at level 5 (Duelist +10), last from level 15 (rush +10 to +11, clear all +22 against +33 to +53 for the top group); the Duelist is the weakest at level 26 (+6, +15).
  A heavy-armor melee class with no ranged or Area damage and no support gets the least from a level of many rooms.
- **Assassin and Cleric** sit in the middle at levels 20 and 26 (+13 to +14 rush) and low before; the Assassin is the weakest rogue class.
- **Stable between the two policies**: the order of the classes is about the same on rush and clear all; clear all stretches the differences about 2.5 times.

Limits: the generic party is weak in a dungeon (it completes 20 % of clear-all levels at level 5), so every class adds a lot; compare classes with each other. The bot is greedy and never holds a
heal or an encounter power for the boss. Dungeon rooms are the 1 to 2 monster rooms of dungeon-runs.md 3 (twice the monsters per room: the base party completes 0 %, 1.5 times: 7 to 13 %, so a
test at those sizes only says "who adds the most to a lost level"). Level 1 and levels 27 to 30 were not run.

### 8.9 Why the Sorcerer leads in dungeon mode (2026-11-19)

8.8 found the Sorcerer first at every level. Ablations (`--ablate`, one change to the Sorcerer's power list at a time; `--dungeonclasses --only sorcerer`, 1000 dungeons,
seed 12345; Sorcerer's own-slot change in completed levels, rush / clear all, against the base party):

| Sorcerer variant | Level 5 | Level 10 | Level 20 |
|---|---|---|---|
| as written | +27.4 / +34.5 | +18.7 / +46.8 | +21.0 / +56.6 |
| Smoldering Bolt without its ongoing damage (a plain ranged at-will versus Reflex) | +10.0 / +13.6 | +11.1 / +35.4 | +17.3 / +50.1 |
| no ongoing damage at all (Bolt and Immolate) | +10.0 / +13.6 | +9.2 / +23.8 | +14.3 / +45.4 |
| Bolt versus AC instead of Reflex | +24.2 / +30.3 | +17.6 / +46.0 | +20.8 / +56.9 |
| only the Bolt (the other powers have no effect) | +26.3 / +30.2 | +18.5 / +41.0 | +20.5 / +55.3 |
| Bolt pays 3 more hit damage and 1 attack bonus (`boltpay3`) | +24.2 / +30.3 | +16.9 / +45.3 | +20.0 / +56.3 |
| Bolt pays 5 more hit damage and 2 attack bonus (`boltpay5`) | +20.5 / +26.4 | +15.8 / +43.5 | +19.2 / +54.7 |
| Bolt's ongoing lasts one tick, no save (`boltbrief`) | +22.9 / +24.6 | +16.5 / +43.5 | +20.2 / +55.2 |

What it says:

1. **The lead is the ongoing damage on the at-will Smoldering Bolt** (about 17 of the 27 points at level 5, 10 of 19 at level 10 with Immolate, 7 of 21 at level 20). The other powers
   and the passives are not the cause (only the Bolt gives +26 at level 5; passives, buffs and statuses all off gave +25 in 8.8). Targeting Reflex instead of AC gives 3 points at level 5 and
   about 1 later. Without ongoing damage the Sorcerer is an ordinary class (+10, +9, +14 on the rush policy).
2. **The dungeon amplifies it.** One fight shows the same ordering and a smaller size: the Bolt's ongoing is worth +5.3 own win points at level 5, +3.2 at level 10 and +4.8 at level 20 in a single
   fight (`--classes`), against +17, +7.6 and +3.7 on the rush policy. Ongoing damage is worth most where a level is a chain of short fights against 1 or 2 monsters and every
   point of HP is carried to the next room, most at level 5.
3. **Why the rune measurement did not see it: redundancy.** Ongoing damage of the same kind does not stack. In `--runes` all four heroes carried the ongoing at-will, so on most targets it was
   already there; Ongoing I priced −5 came out right (worth ÷ price 0.8 to 1.0 at-will, powers-and-runes.md 8.2). With **only one hero** carrying it (`--runes --runeone`) the worth is higher:
   Ongoing I 6.3 to 6.7 (1.3 times its price), Ongoing II 7.5 to 12.1 (1.1 to 1.7), Ongoing III 28 to 31 (1.9 to 2.0). The Sorcerer is the only class with an at-will ongoing, so none of its ongoing damage is wasted.
4. **At level 5 the formula underpays:** a ranged at-will with ongoing 5 should pay 2 (ranged) + 5 (ongoing) = 7 of its 10 damage, but the 5-point floor holds it at 5, so it pays 5 and gets the
   ongoing 5 and +1 attack for 3 of the 5 it should give up.
5. **A higher price does not fix it, and neither does a shorter effect.** 5 more hit damage and 2 attack bonus takes 7 points off at level 5 and 2 to 3 later; one tick of ongoing instead of save-ends
   takes 4.5 off at level 5 and 1 to 2 later. Only taking the ongoing out of the at-will moves the Sorcerer into the pack.

Candidates (none applied; for you to choose):
- **A. No ongoing on the at-will.** Smoldering Bolt becomes a plain ranged at-will, the ongoing stays on the encounter powers (Immolate level 10, and Arcane Surge could carry it at level 1). Sorcerer's dungeon
  lead drops to +10, +9, +14 (rush), in line with Wizard, Cleric, Assassin and below Scout, Marshal and Bard at level 20. Kindling (a damage rider that needs ongoing damage) then has to key off the encounter power.
- **B. Keep the ongoing, take the rest away**: raise the price of at-will ongoing to what a lone carrier is worth (Ongoing I about −7, II about −10 to −12, III about −20 to −25) and give the class a lower base chassis.
  Costs: 5 more hit damage is not enough (point 5), so the price would have to be about 10 at level 10, which leaves the at-will with almost no direct damage.
- **C. Allow at-will ongoing only on a rune** (powers-and-runes.md, priced as in 8.2 with the lone-carrier correction), not as a built-in power; the Sorcerer would pick it. Same as A for the class table.
- Either way, the Ongoing rune prices of powers-and-runes.md 8.2 (measured with four carriers) are a floor for a party with one or two carriers: a lone carrier is worth 1.3 to 2 times the price.

Not tested: the effect on the rest of the class table after A (the Sorcerer in parties, Kindling), and a Sorcerer with the ongoing moved to Arcane Surge.

**Applied 2026-11-19: candidate A, with the ongoing moved to the level-1 encounter power** (sorcerer.md 3). Smoldering Bolt is now the encounter power with ongoing 5 (hit W − 5, attack +2); the at-will
is a plain Reflex bolt (Searing Bolt, W − 2); the plain encounter Arcane Surge is gone. Simulator default (`--ablate surgeongoing`; `--ablate none` plays the page before). Of the two ways to
remove the ongoing from the at-will, this one keeps Kindling alive from level 1 (taking it off the at-will and leaving the ongoing for Immolate at level 10 left it dead for nine levels) and is 2 to 5 points stronger
(level 5 rush +14.7 against +10.0). Sorcerer's own-slot change, two seeds, 1000 dungeons, before (8.8) → after:

| | Level 5 | Level 10 | Level 15 | Level 20 | Level 26 |
|---|---|---|---|---|---|
| rush | +26.8 → +14.4 | +19.1 → +15.0 | +18.5 → +16.6 | +22.3 → +18.8 | +17.0 → +14.2 |
| clear all | +34.7 → +19.7 | +47.6 → +40.3 | +45.0 → +43.2 | +56.3 → +52.5 | +48.8 → +44.0 |
| Wounds per run (rush) | −1.4 → −1.0 | −1.9 → −1.8 | −1.9 → −1.8 | −1.8 → −1.7 | −1.7 → −1.4 |
| single fight, own win | +8.4 → +5.6 | +16.4 → +15.1 | +10.8 → +11.3 | +22.2 → +19.8 | +15.1 → +12.3 |

The Sorcerer now stands in the top group with Scout, Bard and Marshal at every level (level 5: Scout +18, Sorcerer +14, Duelist +10; level 20 rush: Marshal +19.5, Scout and Bard +19, Sorcerer +19; clear all
level 20: Sorcerer +52.5, Bard +52.5, Scout +47, Marshal +45). **Left over:** at level 10 it is still ahead (rush +15.0 against Scout +12.6; clear all +40.3 against Scout +31), where Smoldering Bolt (ongoing 10)
and Immolate overlap (ongoing does not stack); sorcerer.md 5 flags it. The rest of the class table (parties, the other classes) was not re-run after the change.

### 8.10 Frail and sturdy: a flat ±10 or a percentage (roadmap item 8, 2026-11-20)

New switches `--hpmode flat|pct|floor|hybrid`, `--hppct`, `--hpfloor`. Baseline HP 15, 40, 65, 155, 305 at levels 1, 5, 10, 20, 30; frail HP: flat 5, 30, 55, 145, 295; **±15 %: 13, 34, 55, 132, 259**; ±20 %: 12, 32, 52, 124, 244;
floor (frail not below 10 HP): 10, 30, 55, 145, 295. The two fighters of the generic party are sturdy and the mage is frail, so a percentage raises the generic party's total HP a little at the top.

- **Class ranking:** own-slot win points of Wizard, Sorcerer, Cleric, Duelist, Berserker and Assassin at levels 5, 10, 20 and 30 do not move beyond the noise (±2 to 3) with ±15 % or ±20 % (Wizard 20.1 → 20.8 at level 20 and 22.7 → 20.6 at 30; Sorcerer 18.2 → 20.4 and 12.0 → 11.5; Duelist 10.7 → 10.1 and 1.9 → 1.5).
  The Cleric's own value jumps (5.4 → 14.7 at level 20) and is the one noisy row to watch. The frail penalty is not what separates the classes.
- **Dungeon calibration:** short-route completion, flat → ±15 %: level 6 80 → 81 %, level 10 91 → 91, level 20 84 → 78 (the known dip), level 30 94 → 95. With ±20 % the generic party's one-fight win at level 30 rises from 70 to 81 %, so ±15 % is the neutral choice.
- **Level 1 (the real problem):** with the prologue's softened level 1 the frail casters finish 82, 85 and 86 % (Mage, Sorcerer, Wizard) under flat, **99 to 100 %** under ±15 %. With a harder level 1 (monsters at half HP and damage × 0.5) flat gives 16, 22 and 24 %, ±15 % 78 to 83 %,
  and the floor 63 to 72 % (the floor does not touch the sturdy classes, ±15 % lowers them: Fighter 89 → 72 %, Duelist 92 → 77 %, because +10 becomes +2 at level 1).
- **Prologue:** with ±15 % it finishes the same: first-try completion 94, 94, 94, 91, 93 % (flat: 95, 90, 93, 94, 92), expected attempts 5.36. The prologue softening of level 1 could be reduced for the casters but then the sturdy fighters would need a little more; leave it.

Decided 2026-11-20: **frail × 0.85, sturdy × 1.15** (the simulator default since then; `--hpmode flat` gives the earlier rule, so tables measured before this date used the flat ±10). It is one number, keeps frail and sturdy meaningful at levels 20 to 30 (−23 and −46 HP at 20 and 30 against −10 flat, but with no change in the class results above), and removes the 5-HP hero. The floor is the narrower
alternative (it changes only level 1) if the percentage is thought too much at the top.

### 8.11 Engagement: one square out of contact, stop on entry (2026-11-22)

Question: a creature next to an enemy used to walk away at full speed. Tried: an engaged creature moves only 1 square (`--engage`), a move onto a square next to an enemy ends there (`--engagestop`), power shifts stay free, monsters hold heroes too (`--engageheroes`), and a −2 on Ranged and Area attacks while engaged (`--engagepenalty 2`). Opportunity attacks were not built.
`--classes`, base party fighter, mage, rogue, fighter, 800 fights per room, rooms map, noise 1 to 2 points. Party win (mean over 2 to 4 monsters), level 5 / 10 / 20:

| Rule | win | HP lost |
|---|---|---|
| before (`--noengage`) | 71 / 70 / 73 | 52 / 53 / 53 |
| all hold, only heroes hold monsters, 1 square | 74 / 73 / 75 | 50 / 51 / 51 |
| + stop on entry | 75 / 75 / 75 | 50 / 51 / 51 |
| **all hold, both sides (decided), stop on entry** | **74 / 74 / 77** | **50 / 51 / 51** |
| + ranged and area −2 | 74 / 75 / 78 | 50 / 50 / 50 |
| −2 alone | 72 / 70 / 73 | 52 / 53 / 53 |

- **Who gains** (own win, level 10 / 20, before → decided rule): Wizard 9.8 → 12.2 / 15.1 → 16.7, Cleric 4.2 → 6.0 / 12.1 → 12.0, Bard 9.6 → 9.0 / 12.3 → 13.5. **Who loses** when held too: Marshal 20.5 → 17.0 and Assassin 12.3 → 10.3 at level 20 (a melee class that wants to run past the front line).
- **The penalty is not adopted:** alone it changes nothing, even at −10, because a free bot steps away before shooting; with both sides held it costs the Sorcerer about 1 point at level 20. Opportunity attacks and a class-skill version (`--engage duelist,berserker,marshal`: bearer +2 to +3 own win at level 10) are left unbuilt or unused.
- **Caveat:** the bot does not kite or pin on purpose and monsters do not plan around being held, so a player who pins or kites on purpose gets more out of the rule than these numbers show. Dungeon-length runs and the boss were not re-measured under the rule; run `--dungeonclasses` once before relying on the tables above.

### 8.12 Enemies block the line, allies do not (2026-11-22)

Rule: a single-target attack (Ranged, and Melee with reach) and the line to an Area attack's centre are blocked by an enemy of the attacker standing on the line, not by allies (`--noscreen` gives the earlier walls-only rule). Close attacks are unchanged. Implemented as a creature-aware line check on top of the precomputed wall table (`BattleMap.HasLos(a, b, screen)`); the monster bot and the hero bot plan with it, the previews and the commands refuse with NoLineOfSight.
`--classes`, 800 fights per room, engagement on in both columns, base party fighter, mage, rogue, fighter. Party win / HP lost, level 5 / 10 / 20: walls only 74 / 74 / 77 and 50 / 51 / 51, enemies block 74 / 75 / 78 and 50 / 50 / 50 (inside the noise). Own win by class at level 10, walls only to enemies block: Duelist 5.3 to 4.2, Scout 5.9 to 4.4, Bard 9.3 to 8.2, Wizard 12.5 to 11.3, Sorcerer 9.3 to 8.3, Cleric 6.2 to 5.4, Berserker 6.2 to 6.0, Marshal 5.5 to 5.0 (the base party gains too, so the class rows move down by about 1); at level 20 the rows move by 0 to 0.8. A small, even effect: it costs ranged heroes and monsters a little and does not change the ranking.


### 8.13 Fight length and engagement under scaled movement and range (2026-11-28)

Question: after speed -1, range x0.7, every second diagonal step costing 2 and the engaged -4 (roadmap step 10), do fights drag and does the engagement rule (8.11) still hold? Current defaults against the old rules (`--speedshift 0 --diagonalextra 0 --rangescale 1 --engagepenalty 0`).

**Fight length** (`--probe`, 300 fights per row, average rounds, range over levels 5, 10, 15 and 20):

| Enemies | old rules | current defaults | speed 4, range 10 |
|---|---|---|---|
| 1 monster | 2.6 to 3.0 | 2.9 to 3.4 | 3.5 to 4.0 |
| 2 monsters | 3.9 to 4.8 | 4.1 to 5.0 | 4.3 to 5.3 |
| 3 monsters | 8.5 to 10.6 | 8.3 to 10.2 | 10.6 to 12.7 |
| 4 monsters | 7.7 to 10.0 | 8.3 to 10.5 | 8.8 to 11.3 |
| boss room | 3.7 to 7.5 | 3.9 to 7.7 | 4.1 to 7.7 |

- The defaults add 0.3 to 0.4 rounds in the short fights and nothing from 3 monsters up; win rates stay inside the noise (3 monsters at level 15: 92 % against 87 %).
- Speed 4 with range 10 adds 1 to 2 rounds and lowers the 3-monster win rate to 86 to 87 % at levels 5 and 10 and 68 % at level 15, the weak cell of roadmap step 10b. Range 0.6 keeps the defaults' fight length and has the best 3-monster win rates (97 to 99 % at levels 10 to 20).
- Monsters that cannot reach heroes were not measured (the sim has no counter); fight length shows no sign of stalls.

**Engagement** (`--classes`, base party fighter, mage, rogue, fighter, 800 fights per room, party win / HP lost at levels 5 / 10 / 20):

| Rule | win / HP lost |
|---|---|
| no engagement (`--noengage`) | 72/52, 71/52, 73/53 |
| decided rule, no penalty | 74/50, 75/50, 77/50 |
| + ranged and area -4 (the default) | 75/50, 76/50, 78/49 |
| only heroes hold monsters (`--heroesfree`) | 75/50, 76/50, 74/51 |

- The decided rule (both sides hold, stop on entry) still gains 3 to 4 points of win rate and 2 to 3 of HP lost with the shorter movement.
- The -4 adds about 1 point to the party. By class it costs Scout about 1.6 (own win +6.2 to +4.6 at level 10) and Sorcerer about 1 (+14.3 to +13.4 at level 20); Wizard, Cleric and Bard do not move. Kept as the default.
- Marshal (+17.1 against +20.2 when only heroes hold) and Assassin (+9.6 against +12.2) at level 20 still lose when monsters hold them too, as in 8.11; Marshal stays the top class at level 20 in every variant.
- No change to the defaults follows from these numbers.
