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
| **Ongoing I / II / III** | Damage | −5 / −6 / −9 | +1 at-will, +2 encounter | ongoing 5 / 10 / 20, save ends; cost is about 3.5 + ongoing / 4 |
| Immobilized | Status | −1 | −0.5 (round to 0) | |
| Slowed | Status | −1 | 0 | |
| Dazed | Status | −2 | 0 | |
| Weakened | Status | −2 | −2 | |
| Stunned | Status | −3 *(design; measured about −1)* | 0 | a stronger status than its measured price |
| Blinded | Status | −3 | 0 | |
| Dominated | Status | −7 | +1 | rare, high levels |
| Push | Movement | 0 | 0 | distance 1–3 by rune tier *(tunable)* |
| Pull | Movement | −1 | 0 | |
| Shift | Movement | −2.5 | 0 | |
| Slide | Movement | 0 | −4 | movement is paid in accuracy, not damage |
| **Heal I / II / III** | Healing | −2 | +1 | heals 5 / 10 / 20 |
| Multi-attack | Multi | −4 | −1 | not on Area powers |
| Minor action | Usage | −7 | 0 | encounter powers only |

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
Multi-attack 3; Minor action 4; Dominated 5. A rune of tier I costs weight × 4, tier II weight × 12, tier III weight × 41.
This keeps "how many fights to afford the next rune" about constant across levels.

### 5.3 Actions

| Action | Where | Cost |
|---|---|---|
| Forge a rune | town | its forge price in essence |
| Socket or re-socket into a power | town | free *(tunable: a small fee)* |
| Move to the stash | town | free |
| Break a rune | town | returns **50 %** of its forge price as essence *(tunable)* |

## 6. Design intent

- Customization changes the **shape** of a power. Power growth stays with level, weapon and gear tiers.
- Essence is a time sink with a stable pace, not a way to pass the baseline.
- Frozen tiers mean that levelling creates a steady need to re-forge, which uses up the leftover essence.

## 7. Simulation needs

The balance simulator today knows hit damage and ongoing damage only. To test runes it needs, in this order:

1. Ongoing damage (present), multi-attack, healing.
2. Movement effects (push, pull, shift, slide).
3. Status conditions (the main rules must define each status first), then the minor-action usage.

## 8. Measuring and package runes (later)

Package runes (flat upgrades such as +5 damage, +2 attack, a larger area) are **not** part of v0. They come after the shape
rune prices have been measured and tuned with the simulator.

Measuring plan:
1. For each rune, compare the socketed power with the plain power of the same level over many fights. The expected value per
   use should be within about ±15 % *(tunable)*.
2. For each rune, also check it against a rune with the same price and a different category; one rune that is always picked
   is mispriced.
3. Set the flat package budget (how many a hero may carry by tier) from the result, then add package runes.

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
