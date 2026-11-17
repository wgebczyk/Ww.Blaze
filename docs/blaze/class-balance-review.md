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
