# Blaze: powers, runes and essence (draft)

Status: **draft for tuning**, a companion to [rules.md](rules.md). Numbers marked *(tunable)* are starting values.
Only **shape runes** are in scope for now; package runes come later, after measuring (section 8).

## 1. Idea in one paragraph

A hero starts with powers from race and class and can add or replace some as levels pass. A player customizes a power by
**socketing runes** into it. A rune adds one behavior (ongoing damage, a condition, a push …). Runes are made from
**essence**, which is collected by defeating creatures, in particular elites and bosses. A rune is forged **in town**, is then
**frozen** (it never upgrades), and can only be **moved** to another power, **stashed**, or **broken** for a fraction of its cost.

## 2. Powers and sockets

- A power has a **tier**, set by the level band in which the hero gets it: bands 1–5, 6–10, 11–14, 15–19, 20–24, 25–30
  are tiers 1–6 (the same bands as weapon tiers in [rules.md](rules.md)).
- **Sockets = tier.** A tier-3 power holds at most 3 runes; a tier-1 power holds 1. A power does not grow sockets by itself
  (see open point 1 for progression).
- The basic attack has no sockets in v0 *(tunable)*. Race powers have fewer sockets than class powers *(not decided)*.
- A power with no rune is the plain version priced in rules.md, section 3.3.

### 2.1 Armor pieces and defense runes (decided 2026-11-20, measured in 8.5)

Armor is three pieces (rules.md 5.4: body, helmet, belt), and **each piece has one socket**. The shield and the weapon have none for now. Shape runes do not fit armor, so armor holds
**defense runes**: package runes, priced by what they were measured to be worth (8.5).

| Defense rune | Effect | Weight | Measured worth (share of a hero's hit damage, one rune) |
|---|---|---|---|
| **Guard** | +1 AC | 1 | 4 to 11 % (about 1 to 3 hit-damage points) |
| **Ward** | +1 to Fortitude, Reflex and Will | 1 | 3 to 6 % |
| **Resist I / II / III** | damage reduction 1 / 3 / 5 against every hit | 3 | 12 to 26 % at level 5 to 9, 17 to 38 % at 10 to 15, 23 to 36 % at level 20 and above |

- Resist is tiered like Ongoing (I up to level 9, II from 10, III from 20); the tier is frozen when forged (3.2).
- **At most one rune per category on the whole armor set** (a hero wears one Guard, one Ward and one Resist at most): three Guards would give +3 AC, a free armor tier that the level gate
  (rules.md 5.4) exists to forbid (8.5: +19 to +33 % of a hit, +14 to +16 win points).
- A single-save rune (+2 to the weak save) was measured at 1 to 3 % and is **not offered**; with Ward it would only add a copy of the same effect.
- Moving a rune between pieces is free (5.3), so a rune follows the hero when a piece is replaced at a tier step; only a tier change forces a re-forge.

### 2.2 Weapon sockets and weapon types (decided 2026-11-20, measured in 8.6)

The basic attack has no sockets of its own (section 2); the **weapon** gives it one: **one socket per weapon**, filled from the weapon type's rune list. The type fixes the list; the numbers of the type
(rules.md 5.4) pay for it. Only runes that were measured as fairly priced on an at-will attack are on the lists (8.6):

| Weapon type | Rune list |
|---|---|
| Two-handed | Ongoing, Push |
| Finesse | Multi-attack, Slowed, Shift |
| Spear (reach 2) | Slowed, Pull, Push |
| Bow | Ongoing, Multi-attack, Slowed |
| Implement (staff, tome, focus) | Ongoing, Slowed |
| One-handed and shield | Slowed, Push |

Immobilized, Weakened, Dazed and Blinded are **not** on any weapon list: carried by an at-will attack they are worth 3 to 8 times their price from level 10 or 15 (8.6). They stay on encounter powers,
or come back on weapons with an at-will surcharge once it is priced. Push, Pull, Shift and Slide have no measurable value without terrain (8.3); they are on the lists for identity and cost their listed prices. At most one rune per category still applies, and the socket count adds one to every hero's essence bill (5.4: small).

## 3. Shape runes

A **shape rune** changes what a power does but not how strong it is. Its price is applied to the power it sits in, so a
socketed power stays at about the same value as a plain one:

> hit damage = weapon damage + attack-kind and usage adjustments (rules.md 3.3) **− the sum of the runes' hit costs** (not below 5)
> attack bonus = attribute + weapon accuracy **+ the sum of the runes' bonus adjustments**

Rune costs are rounded observed averages of how existing attacks pay for the same effect. The cost is the damage given up,
not the value of the effect itself, which is why the strongest statuses carry a design price instead (marked *design*).

### 3.1 Price list

| Rune | Category | Hit cost | Bonus adjust | Notes |
|---|---|---|---|---|
| **Ongoing I / II / III** | Damage | −5 / −7 / −15 (III on an encounter power: −25) | +1 at-will, +2 encounter | ongoing 5 / 10 / 20, save ends; repriced 2026-11-19 (8.2), was −5 / −6 / −9 |
| Immobilized | Status | −1 | −0.5 (round to 0) | |
| Slowed | Status | −1 | 0 | |
| Dazed | Status | −2 | 0 | |
| Weakened | Status | −2 | −2 | |
| Stunned | Status | plain hit − 5 (down to the floor of 5; −7 to −32 by weapon tier) | −2 | **encounter powers only; lasts until the end of the target's next turn, no save**; decided 2026-11-19 (8.4) |
| Blinded | Status | −3 | 0 | |
| ~~Dominated~~ | Status | not a rune | | class powers only, priced by design (8.4) |
| Push | Movement | 0 | 0 | distance 1–3 by rune tier *(tunable)* |
| Pull | Movement | −1 | 0 | |
| Shift | Movement | −2.5 | 0 | |
| Slide | Movement | 0 | −4 | movement is paid in accuracy, not damage |
| **Heal I / II / III** | Healing | −2 / −8 / −20 | +1 | heals 5 / 10 / 20; **encounter powers only**; repriced 2026-11-19 (8.2), was −2 |
| Multi-attack | Multi | −(W − 2) ÷ 2 per hit: −4 / −6 / −9 / −11 / −14 / −16 by weapon tier | −1 | two attacks; not on Area powers; W = weapon damage; repriced 2026-11-19 (8.2), was −4 |
| Minor action | Usage | **hit damage down to the floor of 5** (−7 / −12 / −22 / −27 / −32 by weapon tier at levels 5, 10, 15, 20, 25), was −7 | 0 | encounter powers only; the power is used as a **minor action**, in addition to the turn's standard action, without moving; repriced 2026-11-20 (dungeon-runs.md 13) |

Status runes list duration "save ends" unless noted; the definition of each status is in [rules.md](rules.md) 2.1.

### 3.2 Tiers are frozen

Runes with a magnitude (Ongoing, Heal, Push distance) come in tiers I, II, III, matching the usual values by level
(ongoing 5 up to level 9, 10 from level 10, 20 from level 16). A tier **cannot be upgraded**: a forged rune keeps its tier.
To move to a higher tier the player breaks the old rune for a fraction of its cost and forges the new one.
An old tier-I rune is not wrong later, it is only weaker.

## 4. Categories and exclusions

Categories: **Damage, Status, Movement, Healing, Multi, Usage.**

- At most **one rune per category** per power (so a tier-6 power can hold one of each).
- **Usage** runes (minor action) only on encounter powers.
- **Multi-attack** is not allowed on Area powers (many targets times many hits).
- **Stunned** runes only on encounter powers (8.4). **Dominated** is not forged as a rune.
- **Heal** runes only on encounter powers: an at-will heal every round was worth 3 to 15 times its price (8.1).
- **Slide**, **Pull**, **Shift** require the power's kind to allow movement (Melee, Close, Ranged; not Area at v0) *(tunable)*.
- Further exclusions, and class or race affinity (cheaper or extra socket for the home category), are open points.

## 5. Essence

### 5.1 Income

> essence per defeated creature = creature cost ÷ 4 *(tunable)*; elite ×2, boss ×5 *(tunable)*

Creature cost is the reference number from rules.md (3.2), so income follows how hard the fight was and is automatically
larger at higher levels.

### 5.2 Prices

> forge price = **weight** × essence of one ordinary creature at the rune's typical level

| Rune tier | Typical level | Level-typical essence per creature (cost ÷ 4) |
|---|---|---|
| I | 5 | about 4 |
| II | 12 | about 12 |
| III | 20 | about 41 |

Weights *(tunable)*: Push, Slowed, Immobilized 1; Pull, Dazed, Weakened, Shift, Slide, Heal 2; Ongoing, Blinded, Stunned,
Multi-attack 3; Minor action 4; Stunned 3 (the hit-damage price of 3.1 replaces the weight in practice, 8.4). Dominated is not forged. A rune of tier I costs weight × 4, tier II weight × 12, tier III weight × 41.
This keeps "how many fights to afford the next rune" about constant across levels.

### 5.3 Actions

| Action | Where | Cost |
|---|---|---|
| Forge a rune | town | its forge price in essence |
| Socket or re-socket into a power | town | free *(tunable: a small fee)* |
| Move to the stash | town | free |
| Break a rune | town | returns **50 %** of its forge price as essence *(tunable)* |

### 5.4 Income against the four Upgrade sockets (checked 2026-11-20, roadmap item 21)

Paper model, not simulated (the simulator has no essence). Income per level of a party of 4 on the short route (6 rooms and the boss, the 2026-11-20 boss rule,
dungeon-runs.md 6.4): 1.37 creatures per room at cost ÷ 4 each, plus the boss at × 5, counted at 90 % completion, from level 6 (prologue income ignored).
Spending: the socket tables of level-progression.md 3 (base sockets 2, 1, 2, 5 and 6 at levels 1, 5, 10, 20 and 26; Upgrades +1 each at levels 8, 12, 18 and 23),
four heroes, each socket filled once at the tier price of its level (weight × 4 below level 10, × 12 from 10 to 15, × 41 from 16), average rune weight 1, 2 or 3.

| Level | Income per level (short route) | One rune, weight 2 (4 heroes ≈ one Upgrade socket for the party) | As a share of one level's income |
|---|---|---|---|
| 8 | 115 | 8 | 28 % |
| 12 | 209 | 24 | 46 % |
| 18 | 498 | 82 | 66 % |
| 23 | 939 | 82 | 35 % |

Cumulative spend as a share of cumulative income, weight 2 (sockets filled once, no re-forging): at levels 10, 20 and 30 the base sockets alone take 55, 48 and 27 %, and the four
Upgrade sockets add **6 to 15 points** (the party's 16 Upgrade runes cost 784 against 14 457 earned by level 30). Weight 1 adds 3 to 8 points, weight 3 adds 8 to 24.

**Frozen tiers are the real sink.** If each rune is also re-forged at the tier steps (levels 10 and 16, refund 50 %), spending reaches **122 %** of income at level 10 and **106 to 117 %**
at levels 18 to 20 (weight 2), and the Upgrade sockets add 21 to 38 points of it (weight 3: 184 % and 159 %). The party is then **one to two levels of income behind** at those steps
(level 10: about 110 essence, 0.7 levels; level 18: about 1100 essence, 2 levels), and the Upgrade socket forged at level 18 is the dearest single step (a tier-III rune of weight 2 costs 82 per hero).

Findings:

- **The four extra sockets are affordable** if the player fills each once; they never dominate the budget (6 to 15 points).
- **They are not free in the re-forge case**, and the cost is lumpy: the sockets of levels 8 and 12 are cheap (8 and 24 per rune), those of 18 and 23 are priced at tier III (82 per rune at weight 2).
- Levels 18 to 20 are the pinch (the level-18 Upgrade, the level-20 attack with 5 sockets, and the re-forge to tier III all fall within three levels).
- Open and needs play data: the average rune weight, how often players re-forge, and whether essence from a failed level is kept (here: no).

Seen from the other side (the target that the party should gather **2 to 3 times** the essence it needs): total income against all sockets with the Upgrades is **3.1 times** at level 30 with weight 2 and no re-forging, **2.1 times** with re-forging at the tier steps, and **1.4 times** for weight 3 with re-forging. Early, at levels 10 and 18 to 20, the ratio is below 1 to 2 in the re-forge case. So the target holds at the end but not at the pinch levels.

If this proves tight in play, in order of side effects: raise the break refund from 50 % to 75 %; let an Upgrade socket come with a discount on its first rune; move the level-18 Upgrade to 17 or 19 (away from the level-20 attack).
No change is proposed now.

## 6. Design intent

- Customization changes the **shape** of a power. Power growth stays with level, weapon and gear tiers.
- Essence is a time sink with a stable pace, not a way to pass the baseline.
- Frozen tiers mean that levelling creates a steady need to re-forge, which uses up the leftover essence.

## 7. Simulation needs

To test runes the balance simulator needs, in this order (all but the last are in since 2026-11-19, `--runes`):

1. Ongoing damage, multi-attack, healing.
2. Movement effects (push, pull, shift, slide). Forced movement exists, but without terrain effects it has no value to measure (8.3).
3. Status conditions (defined in rules.md 2.1; the sim's effects are proposals, Statuses.cs), then the minor-action usage (still missing).

## 8. Measuring and package runes (later)

Package runes (flat upgrades such as +5 damage, +2 attack, a larger area) are **not** part of v0. They come after the shape
rune prices have been measured and tuned with the simulator.

Measuring plan:
1. For each rune, compare the socketed power with the plain power of the same level over many fights. The expected value per
   use should be within about ±15 % *(tunable)*.
2. For each rune, also check it against a rune with the same price and a different category; one rune that is always picked
   is mispriced.
3. Set the flat package budget (how many a hero may carry by tier) from the result, then add package runes.

### 8.1 First measurement: Ongoing, Heal, Multi-attack (2026-11-19)

*The numbers below were measured with the first, biased version of the estimator (8.2 explains and gives the corrected ones). The directions
hold: Heal and Multi-attack were far underpriced, Ongoing III under; the size of the gaps for encounter powers was overstated by 2 to 4 points.*

Tool: `--runes` (RuneReport.cs). Every hero of the generic party (fighter, mage, rogue, fighter; class powers off) carries the same test
power: plain, or socketed with the rune at its price from 3.1. Party HP lost on the probe ladder (1 to 4 monsters, full HP, 1500 to
3000 fights per room) is turned into **d\***, the plain hit-damage change that costs the party the same HP (a straight line through a
calibration grid). d\* = 0 means priced right. **worth** = price + d\* = the rune's effect in hit-damage points, so it is also the hit
cost at which the rune would break even. Two kinds of test power: *at-will* (the basic attack carries the rune; a measuring trick,
the basic attack has no sockets) and *encounter* (an encounter power next to the plain basic attack). Rune tiers are played at
the levels where they are typical (I at 5 and 9, II at 12 and 15, III at 20 and 25), Multi-attack at 5 to 25.

Worth in hit-damage points against the price (two seeds; seed noise is about ±3 points of HP lost, about ±3 on d\* at level 20 and above, more for one-use powers):

| Rune | Price | At-will worth | Encounter worth | Reading |
|---|---|---|---|---|
| Ongoing I (5) | 5 | 4.7 to 5.1 | 5.1 to 7.1 | **priced right** (at-will); encounter slightly under |
| Ongoing II (10) | 6 | 7.3 to 9.2 | 8.0 to 8.3 | under by 1 to 3 points (+6 to +13 %) |
| Ongoing III (20) | 9 | 15.5 to 18.7 | 27 to 32 | **underpriced**: about 15 at-will, about 25 to 30 as an encounter power (+20 to +70 %) |
| Heal I (5) | 2 | 6 to 8 | 0.7 to 2.3 | at-will far too cheap; as an encounter power the 5 points are mostly wasted (the bot uses them in round 1) |
| Heal II (10) | 2 | 12 to 18 | 8 to 12 | **underpriced** 4 to 9 times |
| Heal III (20) | 2 | 25 to 31 | 9 to 13 (level 20), 22 to 30 (level 25) | **underpriced** 5 to 15 times |
| Multi-attack | 4 | 5 (L5), 10 (L10), 11 to 12 (L15), 20 (L20), 25 (L25) | 5 to 33 by level | fair only at level 5; from level 10 worth 2 to 8 times its price |

What the numbers say:

1. **Ongoing I is right; the price stops tracking at 10 and 20.** The formula 3.5 + ongoing ÷ 4 is too low for the larger values, because
   an ongoing of 20 also costs the target a whole round of a save. Candidate: Ongoing II −7, Ongoing III −15 (at-will) and use Ongoing III
   on encounter powers only, or price it by usage.
2. **A heal rune costs far less than it gives.** Worth is close to the heal amount itself (about 1.2 × at-will, about 0.5 to 1 × as an
   encounter power). Candidates: price a heal rune at about its amount (I −5, II −10, III −20) or allow it on **encounter powers only**
   and price it at half the amount (I −2, II −5, III −10). The class pages already pay about −2 for a heal of twice the heal amount, so
   the Cleric's own powers may be underpriced too (class-balance-review.md 8.5 should be re-read with this in mind).
3. **Multi-attack is a flat −4 and should scale with the weapon.** To break even each hit must give up about **half the plain hit
   damage** (worth ÷ W: 0.5 at level 5, 0.7 to 0.9 from level 10, with the −1 bonus included). That is also how Twin Fangs and Twin
   Bolts on the class pages work out: 2 × (W − 2) at level 10 is about +50 % over the plain encounter hit. Candidate: Multi-attack hit
   cost = about W ÷ 2 (−5, −8, −10, −13, −15, −18 by weapon tier), not allowed on at-will powers or priced with them in mind.

Limits of this measurement (the rule-of-thumb target of ±15 % is not met by Heal or Multi-attack, but do not set new prices on this alone):
- The multi-attack is one roll with double damage (same expected damage; no second roll, so overkill is slightly overstated).
- The bot uses an encounter heal in round 1 unless `--smartheals` is on. The smart run is in the table range above (Heal I 2.2, II 10 to 12, III 12.6 at level 20).
- The probe ladder is one fight at full HP; healing is worth more over a whole dungeon level than in a single fight, which these numbers do not show.
- One-use powers are noisy (the slope is small), and at level 25 the encounter rows are partly extrapolated beyond the calibration grid.
- Not yet done: step 2 of the plan above (against a rune of the same price in another category). The movement and status runes are in 8.3. The numbers of this section were written with a biased method; see the correction in 8.2.

### 8.2 Repricing and re-measurement (2026-11-19)

New prices from 8.1 (table 3.1): Ongoing II −7, Ongoing III −15 (−25 on an encounter power); Heal I / II / III −2 / −8 / −20 on encounter
powers only; Multi-attack −(W − 2) ÷ 2 per hit. Multi-attack is paid per hit, so its break-even is about half the plain hit damage minus
the −1 bonus and some overkill; the first guess of exactly W ÷ 2 measured 10 to 27 % overpriced from level 10.

**Correction of the method (same day).** The first version of the tool compared the rune with the fitted calibration line. From the later
runs on, d\* is the difference between the rune and the plain power played on the same dice, divided by the slope of the line. The old way
added a bias of 2 to 4 points to one-use (encounter) powers, whose slope is small. The 8.1 table and the first draft of this table were
written with the biased numbers; the corrected ones are below (two seeds agree to about ±1 on most rows, ±3 at levels 20 and 25).

Re-measured with `--runes` (default prices are the new ones; `--runeprices old` plays the first list). Worth in hit-damage points against
the price, and worth ÷ price (at-will / encounter):

| Rune | Price | Worth, at-will | Worth, encounter | Worth ÷ price | Reading |
|---|---|---|---|---|---|
| Ongoing I (5) | 5 | 4.2 to 5.0 | 7.0 to 7.8 | 0.85 to 1.0 / 1.4 to 1.55 | right at-will; encounter powers get 40 to 55 % more |
| Ongoing II (10) | 7 | 5.3 to 6.9 | 11.4 to 11.9 | 0.75 to 1.0 / 1.6 to 1.7 | right at-will; encounter powers about 65 % more |
| Ongoing III (20) | 15 (encounter 25) | 14.4 to 20.4 | 29 to 40 | 0.95 to 1.35 / 1.15 to 1.6 | within +35 % / +60 % |
| Heal I (5) | 2 | (7; not allowed) | 0.9 to 2.6 (smart heals 2.3 to 4.1) | up to 2 | right (a small heal is mostly wasted) |
| Heal II (10) | 8 | 7.8 to 9.1 | 7.7 to 10.8 | 1.0 to 1.1 / 1.0 to 1.35 | right |
| Heal III (20) | 20 | 18.8 to 22.1 | 18.9 to 32.1 | 0.95 to 1.1 / 0.95 to 1.6 | right at level 25, up to +60 % at level 20 |
| Multi-attack | 4 / 6 / 11 / 14 / 16 at level 5 / 10 / 15 / 20 / 25 | 5.0 / 8.3 / 7.6 / 17.3 / 10.2 | 6.8 / 11.6 / 11.8 / 23.8 / 7.4 | 1.25 / 1.4 / 0.7 / 1.25 / 0.65 and 1.7 / 1.9 / 1.1 / 1.7 / 0.45 | within about +90 % and −55 %, no clear trend; level 25 is overpriced |

What the corrected numbers say:
- **Encounter powers get more out of Ongoing than at-will powers** (about 1.5 times, all three tiers). An at-will ongoing on a target that
  already has it adds nothing, so its repeats are wasted; a one-use power delivers all of it. Candidate: Ongoing on an encounter power
  costs 7 / 11 / 30 (I / II / III) instead of 5 / 7 / 25.
- **The Ongoing numbers are a floor for a party with one or two carriers.** All four heroes carried the ongoing in these runs; ongoing damage of the same kind does not stack, so most of it was
  wasted. With one carrier (`--runes --runeone`) the at-will worth is 1.3 times the price for Ongoing I, 1.1 to 1.7 for II and about 2 for III, and in a dungeon an at-will ongoing is worth far more than
  that (class-balance-review.md 8.9: the Sorcerer's lead). Treat the at-will Ongoing prices as too low for a unique carrier.
- The Heal prices hold. At-will heals stay barred.
- Multi-attack at level 25 is overpriced by about a third and at levels 5 to 20 underpriced by 25 to 90 %: a flat "(W − 2) ÷ 2" is too
  coarse, but the noise (±3) is as large as the gaps. Do not tune it further until the bot plays a multi-attack as two rolls.
- Not yet checked: a whole dungeon level (healing and ongoing are worth more there), and the cross-category check of section 8 (is any rune always picked).

### 8.3 Status and movement runes (2026-11-19)

Same method (`--runes --only status` and `--only movement`). Statuses use the sim proposals of Statuses.cs (Slowed half speed, Immobilized
speed 0, Dazed move or attack, Weakened half hit damage, Stunned loses the turn, Blinded −5 to attack, Dominated as Stunned) with a save at the
end of the target's turn. Movement: Push and Pull move the hit target (Encounter.ForceMove; the bot only moves it where it gains something:
the target cannot reach the party next turn, or more heroes can hit it without moving), Slide moves it anywhere, Shift moves the hero 2 squares
(after or before the attack). Worth in hit-damage points (two seeds, at-will / encounter, levels 5 / 10 / 15 / 20 / 25):

| Rune | Price (bonus) | Worth, at-will | Worth, encounter | Reading |
|---|---|---|---|---|
| Immobilized | 1 | 1 / 3 / 5 / 8 / 6 | 1 / 3 / 5 / 5 / 10 | priced right at level 5, then worth 3 to 10 times |
| Slowed | 1 | 0 / 1 / 1 / 4 / 1 | −1 / 1 / 2 / 1 / 4 | right to 2 times |
| Dazed | 2 | 0 / 1 / 3 / 8 / −1 | 0 / 4 / 7 / 6 / 12 | worthless at level 5, 2 to 6 times from level 15 |
| Weakened | 2 (−2) | 1 / 2 / 5 / 11 / 8 | 0 / 1 / 2 / 0 / 2 | right on an encounter power; at-will it grows with level (up to 5 times) |
| Stunned | 3 | 15 / 26 / 36 / 46 / 44 | 11 / 23 / 34 / 41 / 71 | **underpriced 4 to 20 times**; worth about the whole hit (1.0 to 1.3 times the plain hit damage) |
| Blinded | 3 | 2 / 4 / 0 / 13 / 5 | 1 / 8 / 10 / 15 / 23 | right early, 3 to 7 times at level 20 and above on an encounter power |
| Dominated | 7 (+1) | 49 to 54 at levels 20 and 25 | 54 and 79 | **about 7 to 11 times**; worth about twice the plain hit |
| Push 1 / 2 / 3 | 0 | 0 | 0 | worth 0 in the sim (the bot declines it unless it denies an attack); price 0 is right only because it does nothing here |
| Pull 2 | 1 | 0 / 1 / – / 4 | −1 / 0 / – / −1 | about 0 |
| Slide 2 | 0 (−4) | −5 / −8 / – / −8 | −3 / −1 / – / −2 | **a loss**: the −4 attack bonus costs 5 to 9 points at-will and the slide gives the sim nothing back |
| Shift 2 after | 2.5 (paid 2) | −2 / −2 / – / 4 | −2 / 1 / – / 0 | worth less than its price at low level (the hero walks away from the fight), about right at level 20 |
| Shift 2 before | 2.5 (paid 2) | 1 / 2 / – / 9 | 2 / 7 / – / 5 | right at level 5, 2 to 4 times from level 10 |

(The movement runes were played at levels 5, 10 and 20 only.)

What these numbers say, and what they do not:
1. **Stunned and Dominated cannot be priced in hit damage** (decided in 8.4: Dominated is no rune, the Stunned rune is a one-turn stun at the floor price). A stun is worth about the whole hit, and a domination about two hits; a rune that
   costs that much leaves nothing of the power (the floor is 5). Candidates: no Stunned and Dominated runes on at-will powers; Stunned on
   encounter powers costs the hit down to the floor of 5; Dominated needs another cost (a lower attack bonus, a once-per-fight limit, a minor
   action). The boss rule (immune to Dominated, a Stun costs one action) already limits both.
2. **Status value grows with level, the price is flat.** Immobilized, Dazed, Blinded and at-will Weakened are worth about 15 to 25 % of the
   plain hit from level 15 on and almost nothing at level 5. A weapon-tier price (about hit damage ÷ 8 to ÷ 5) would track it. Held back by
   the open item that rooms of 1 to 4 monsters inflate status strength, and by the sim's save and effect proposals (roadmap 2.1, item 3).
3. **The sim cannot value forced movement.** Push and Pull win nothing without terrain (pits, walls), flanking or area effects; Slide is
   measured only by what its −4 attack bonus costs. Their prices (0, 1, accuracy −4) stay design values. Shift is the only movement rune with
   a measurable effect, and it is worth about its price.
4. Not covered: Close and Area statuses (one price for single and multiple targets; class-balance-review.md 3b), runes together in one
   power, and the cross-category check.

### 8.4 Decision: the Stunned and Dominated runes (2026-11-19)

8.3 found that a Stun with a save (rules.md 2.1) is worth about the whole plain hit, and a domination about two hits, so no hit cost
can pay for them. Decided:

1. **Dominated is not a rune in v0.** It stays a class-power effect with its own design price (Bard, Dominating Aria, level 20) and the boss rule
   (immune to Dominated). It is taken out of the rune weights.
2. **The Stunned rune is a different, weaker Stun:** it lasts **until the end of the target's next turn, with no save** (it loses exactly one
   turn). It may sit on **encounter powers only**, its price is **the power's hit damage down to the floor of 5** (hit cost = plain hit − 5, so −7 / −12 /
   −17 / −22 / −27 / −32 by weapon tier on an encounter power) and an **attack bonus of −2**. The Stun of rules.md 2.1 (save ends, about 1.8 lost
   turns) stays for class powers.
3. The boss rule is unchanged (a stun still costs a boss one action and it saves at the start of its turn).

Why this price, measured (`--runes --only "Stun 1" --statusvalue stunned=40`, encounter power, two seeds; the bot is told to value a stun at 40,
otherwise it never picks a 5-damage power over a plain hit and the test shows nothing):

| Version | Price | Worth ÷ price, levels 5 / 10 / 15 / 20 / 25 |
|---|---|---|
| Stun with a save, hit at the floor, −2 attack | plain − 5 | 1.6 / 1.8 / 1.4 / 1.8 / 1.7 (still 40 to 90 % too strong) |
| **One-turn Stun, hit at the floor, −2 attack** | plain − 5 | **0.9 / 1.2 / 0.9 / 1.4 / 0.9** (right, within about ±20 %, one level at +40 %) |
| One-turn Stun at half that price | half | 1.2 / 2.2 / 1.4 / 2.6 / 1.4 (too cheap) |

The save-ends stun is worth about 1.8 times a one-turn stun because a save at 10 or more ends it on 55 % of the rolls, so it costs the target
on average 1.8 turns; that matches the 1.7 to 1.8 gap in the table.

**The two class powers against this price (`--classes --only assassin,wizard --stunmode aswritten|rune|plain`, levels 20 and 25, two seeds, 3000 fights per
room).** Three versions of each power: as the class page has it (save-ends Stun for hit −1 / −4), re-priced to the rune rule above, and a plain
encounter power with no Stun. Numbers are points of win rate against the generic party, in the hero's own slot (the Assassin replaces the rogue,
the Wizard the mage), and points of party HP lost; the plain power is the reference.

| Power | Version | Win, level 20 / 25 | HP lost, level 20 / 25 | Against plain |
|---|---|---|---|---|
| Silent Kill (Assassin) | as written | +16.0, +10.5 / +11.5, +9.1 | −8.4, −6.4 / −7.7, −5.9 | **+1 to +2 win**, about 1 less HP lost |
| | rune rule | +14.8, +9.1 / +10.4, +7.1 | −7.4, −5.5 / −6.3, −4.6 | +0.4 to +0.6, −0.4 (noise) |
| | plain | +14.4, +9.5 / +9.8, +7.0 | −7.4, −5.6 / −6.0, −4.5 | |
| Reality Warp (Wizard) | as written | +26.0, +24.1 / +21.5, +21.1 | −20.7, −16.6 / −19.7, −15.0 | **+5 to +10 win, 10 to 11 less HP lost** |
| | rune rule | +19.8, +14.9 / +17.2, +12.9 | −11.2, −7.9 / −10.8, −7.4 | +0.3 to +1.7 |
| | plain | +18.2, +13.8 / +16.9, +11.2 | −9.2, −6.2 / −9.6, −6.1 | |

Readings:
- **Reality Warp as written is the most underpriced power measured so far.** It is worth about 8 points of win rate and 10 points of party HP
  to the Wizard at level 20 and 25, and the Wizard already leads the class ranking (class-balance-review.md). An Area power stuns several enemies for
  about 1.8 turns each for −4 hit damage. The rune rule brings it back to a plain power (+1 over plain), also for an Area power.
- **Silent Kill is nearly fair** (+1 to +2 over plain), because it is a single target, once per fight: a save-ends Stun on one creature is worth about
  its hit damage, and the page pays −1 only, but the effect on a whole fight is small.
- The bot's own value of a Stun does not matter here: the numbers are the same with the default value of 3 and with 20.
- **Decided 2026-11-19: Reality Warp is repriced to the rune rule** (hit damage 5, attack −2, stunned until the end of the target's next turn, no save;
  wizard.md updated, simulator `--warpmode rune`, the default). Silent Kill stays as written (`--stunmode aswritten`): a save-ends Stun on a single target is worth
  only +1 to +2 win points.

  Re-measured (the bot values a one-turn Stun at the plain encounter hit minus 5): Reality Warp is +0.6 to +2.5 win points and 1.3 to 3 points of party HP
  above a plain power. The class ranking (own slot, win points against the generic party, 2000 fights per room):

  | Level | Wizard before | Wizard after | Others (unchanged) |
  |---|---|---|---|
  | 20 | +25.9 (HP −20.7) | +20.4 (HP −12.1) | Marshal +23.9, Sorcerer +21.8, Scout +18.1, Bard +17.9, Assassin +15.7 |
  | 25 | +21.5 (HP −19.8) | +17.3 (HP −11.1) | Scout +17.3, Bard +17.1, Marshal +16.8, Sorcerer +15.4, Assassin +11.4 |

  The Wizard goes from the clear leader to level with the top group. The mean over the three party slots falls by 8 points at level 20 (25.6 → 17.6) and by 4 at level 25 (21.8 → 17.7).

## 9. Open points

1. Does a power gain sockets when it is upgraded to a higher tier by class progression, or is the tier fixed when it is gained?
2. Which combinations are excluded beyond the ones above, and does class or race affinity discount the price?
3. Number of sockets and the rune rules for race powers.
4. ~~Status definitions and durations~~ — defined in rules.md 2.1; what remains is checking the prices against measured cost.
5. Elite and boss essence multipliers, and the refund fraction; needs play data.
6. Whether rune prices for premium effects (damage on a miss, recharge) can be set; their measured values are premiums, not costs,
   so they are left out of v0.
7. Whether a rune may replace a power's built-in effect, or only add to it.
8. Stash size and whether forging is possible outside town in any case.

### 8.5 Defense runes (2026-11-20)

`--defrunes` (the generic party fighter, mage, rogue, fighter with class powers on; 1500 to 2000 fights per room, 1 to 4 monsters, full HP). Each rune is carried by every hero; the value is
converted to hit-damage points through a calibration line (the plain basic attack of every hero with its hit damage changed by d), the same currency as 8.1 to 8.4. Worth as a share of the basic hit damage:

| Rune | Level 5 | 9/10 | 15 | 20 | 25 | 30 |
|---|---|---|---|---|---|---|
| Guard (+1 AC) | 11 % | 5 / 8 % | 4 % | 8 % | 8 % | 5 % |
| Guard x3 (three pieces) | 33 % | 23 / 28 % | 19 % | 23 % | 27 % | 21 % |
| +2 to the weak save | 1 % | 2 % | – | 1 % | 1 % | – |
| Ward (+1 all saves) | 6 % | 4 / 5 % | 4 % | 5 % | 3 % | 3 % |
| Resist 1 | 26 % | 12 / 9 % | 4 % | 1 % | 3 % | 15 % |
| Resist 2 | 51 % | 26 / 20 % | 9 % | 3 % | 15 % | 18 % |
| Resist 3 (5 from level 20) | 82 % | 38 / 38 % | 17 % | 30 % | 23 % | 36 % |

Win-rate change is +4 to +6 points for one Guard, +1 to +2 for one Ward and +10 to +27 for Resist 3 at levels 5 to 10.

- **Guard** is cheap and small (weight 1, like Slowed or Immobilized); **three of them equal a whole armor tier** (+3 AC: +14 to +16 win points), hence the one-per-category rule.
- **Ward** is worth little for a slot (3 to 6 %), in line with the earlier finding that a weak save costs almost nothing (dungeon-runs.md 6.2); it is the cheap filler, not a reason to pick a slot.
- **Resist** is the strong rune. A flat reduction is worth about 2 hit-damage points per point at every level, which is why the tiers 1, 3 and 5 are chosen: 12 to 38 % at the level it is forged, noisy at levels 15 and 20 (±5 points).
  Resist 1 at level 20 and above (1 to 3 %) is useless, which is the reason for a tiered value.
- **Not measured:** Resist against one damage type (the simulator has one damage kind), stacking with Cleric wards and race auras that also reduce damage (the cap decision of 2026-11-18 says ally powers of one kind do not stack, an aura adds), and monster mixes that
  target saves more often (`--mix save`).
- **Essence:** three armor sockets per hero and the defense weights above cost little extra: the party earns 3.0 times what the sockets need at level 30 (was 3.1), and 1.8 times if every rune is re-forged at the tier steps (was 2.1);
  levels 10 and 18 to 20 stay the pinch (187 % and 147 % of income in the re-forge case, 5.4).

### 8.6 Status and shape runes on an at-will weapon attack (2026-11-20)

`--runes --runeusage atwill` (generic party, powers off, every hero's basic attack carries the rune, 1200 fights per room; worth/price near 1 is fair, ±35 % is the tolerance of 8.2):

| Rune | Level 5 | 9/10 | 12/15 | 20 | 25 | Verdict at-will |
|---|---|---|---|---|---|---|
| Ongoing (I at 5 and 9, II at 12 and 15, III at 20 and 25) | 1.01 | 0.87 | 0.78 / 0.99 | 1.36 | 1.05 | fair |
| Multi-attack | 1.25 | 1.38 | 0.72 | 1.24 | 0.66 | fair, noisy (0.66 to 1.38) |
| Slowed | −0.06 | 1.27 | 1.56 | 4.33 | 1.19 | fair, strong at level 20 |
| Immobilized | 1.23 | 3.53 | 5.77 | 8.06 | 6.20 | **strong from level 10** |
| Weakened | 0.60 | 1.11 | 2.75 | 5.80 | 3.92 | **strong from level 15** |
| Dazed | 0.28 | 0.65 | 1.80 | 4.20 | −0.45 | strong at 20, noisy |
| Blinded | 0.55 | 1.24 | 0.12 | 4.33 | 1.60 | noisy, strong at 20 |

So weapon lists are built from Ongoing, Multi-attack and Slowed; the other statuses need a separate at-will price before they can sit on a weapon.

**Weapon type numbers** (`--wprofile`, own-slot win change in points against the generic party, 2000 fights per row, noise ±2; standard weapon first):

| Class and profile | Level 5 | Level 10 | Level 20 |
|---|---|---|---|
| Berserker, standard | +4.2 | +8.0 | +11.7 |
| two-handed +2 damage, −1 accuracy, no shield | +0.3 | +4.7 | +11.8 |
| two-handed +3 damage, 0 accuracy, no shield | +6.7 | +9.8 | +15.7 |
| **two-handed +4 damage, −1 accuracy, no shield** | **+5.4** | **+8.4** | **+15.2** |
| Assassin, standard | +5.2 | +8.3 | +15.7 |
| **finesse −2 damage, +1 accuracy** | **+3.0** | **+9.3** | **+15.6** |
| finesse −1 damage, +1 accuracy | +4.5 | +9.9 | +16.6 |
| Bard, standard | +4.0 | +13.6 | +17.9 |
| **finesse −2 damage, +1 accuracy** | **+1.1** | **+14.1** | **+19.8** |
| finesse −1 damage, +1 accuracy | +2.6 | +15.6 | +19.5 |

- One accuracy point is worth about two hit-damage points. The shield is worth the +4 (class-balance-review.md 8.4), so the two-handed type needs about +4 damage for the lost shield and −1 accuracy: it is then within +1 to +3 of standard at levels 5 to 10 and +3.5 at level 20.
- Finesse at −2 / +1 is within −2.2 to +1.9 of standard for the Assassin and the Bard, a fair swap; the Bard at level 5 (−2.9) is the only gap beyond the noise.
- **Not measured:** the rune sockets on the weapons themselves, reach (the spear), and weapon types for the implement classes (they do not use a weapon tier).
