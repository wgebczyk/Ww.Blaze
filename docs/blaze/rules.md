# Blaze rules v0 (draft)

Status: **draft for tuning**. Every number marked *(tunable)* is a starting value to be checked with the balance
simulator, not a settled rule. Levels run **1–30**.

## 1. How to read this document

- A creature or hero of level **L** is compared against one reference curve, the **baseline** (section 3).
  The baseline is the contract: creatures are built close to it, heroes are *assembled* from sources (section 5) and
  then measured against it. The difference is called **drift**.
- Drift of **±2** on a defense or attack value is normal. Real creatures wander about that much; do not fix it.
- Values marked *(extrapolated)* have no supporting observations (levels 23–30) and are design choices; they stay as they
  are until play or simulation shows a reason to change them.

## 2. Terms

| Term | Meaning |
|---|---|
| Defenses | Armor Class (AC), Fortitude (Fort), Reflex (Ref), Will |
| Attack bonus | added to a d20 roll; a hit needs d20 + bonus ≥ target defense (natural 20 hits, natural 1 misses) |
| Critical hit | a natural 20 (always a hit) doubles the damage of the hit, before Weakened and resist; ongoing damage and statuses are not changed (decided 2026-11-28, `--crit`, not measured yet; earlier: the natural 20 only hit) |
| Flanking | a Melee attack made next to its target while an ally of the attacker stands on the exact opposite square of the target gets +2 to the attack roll (decided 2026-11-28, `--flank`, not measured yet; shown as "flanking" in the roll's parts) |
| Bonuses from others | an attack or defense bonus given by another creature (an aura such as Rally, an ally power such as Battle Cry): ally powers of the same kind do not stack, the highest applies; an aura adds to a power's bonus; a hero's own passives add to both. No cap (decided 2026-11-18: a cap of +2 to +4 changed no result, class-balance-review.md 8.4) |
| Basic attack | at-will melee attack against AC; every creature and hero has one |
| Usage | *at-will* or *encounter* (once per fight) |
| Kind | Melee, Ranged, Close (blast or burst from the attacker), Area (burst placed within range) |
| Ongoing damage | damage at the start of each turn until a save (d20 ≥ 10) ends it |
| Status | a condition on a creature, defined in 2.1 |

### 2.0 The turn (decided 2026-11-20, measured in dungeon-runs.md 13)

| Part | Rule |
|---|---|
| Move | up to the creature's speed; **every second diagonal step of a turn costs 2** (straight steps 1, rubble +1 more; the count runs on through the turn's moves; decided 2026-11-28, not measured yet: roadmap step 10), so a speed-6 creature walks 4 diagonal squares (1+2+1+2) or 6 straight ones |
| **Standard action** | one: an attack, **or a healing surge** (dungeon-runs.md 12, once per hero per fight), **or a dash** (a second move, below) |
| **Minor action** | one, **only** for a power with the Minor action rune (powers-and-runes.md 3.1); it is used in addition to the standard action and without moving. A creature has no other minor action |
| **Reaction** | **one per creature per round in all**, from any source (a once-per-fight reaction such as Perfect Parry or Last Rite also uses it). It can happen on any creature's turn |
| Boss | two standard actions per turn, the second without a move (boss-and-town.md) |

**Scaled movement and range (decided 2026-11-28, measured 2026-11-28: roadmap step 10b).** Every creature's speed is one square lower than the numbers in 3.x and the race table (a base of 5, an Elf 6, a Gnome and a Dwarf 4; `RulesConfig.SpeedShift = -1`), and the range of Ranged attacks and the placing distance of Area attacks is 0.7 times the written one, rounded (10 becomes 7, 8 becomes 6, 6 becomes 4; `RangeScale`). Close attacks, bursts and reach are unchanged. The numbers in this document are the unscaled ones until the step is measured. Measured (grid of speed 6 / 5 / 4 x range 10 / 8 / 6 x diagonal 0 / 1, `--classes` and `--dungeon` at levels 5, 10, 15 and 20): the base party wins 72 to 80 % in every cell and class gains move by a few points only; the diagonal cost makes no difference beyond noise; speed 5 with range 0.6 to 0.8 is stable everywhere (dungeon rush 89 to 97 %); speed 4 with full range 10 or 8 is the one bad cell (level 15 and 20 dungeon rush 81 to 84 %, mages gain up to +17) and speed 4 needs range 0.6 as well; shorter ranges give the steadiest results. The defaults (speed 5, range 0.7, every second diagonal 2) sit in the safe zone and stay. Details: roadmap.md step 10b.

**Dash (decided 2026-11-21, M2.11).** A hero may spend the standard action on a second move: the walk may be a whole speed longer than the speed left (so the speed left plus one more speed). Once per turn, in the player's hands only (the step engine's `MoveCommand` with `Dash`; the legal actions say `CanDash`); no attack or surge follows in that turn. A dazed hero cannot dash after a move (a move or a standard action, not both). Monsters and the simulator's hero bots never dash, so the measured numbers (dungeon-runs.md 13) are unchanged; if heroes in play dash a lot, the balance check should be rerun with a dashing bot.

**Engagement (decided 2026-11-22, measured in class-balance-review.md 8.11).** Applies to every creature, heroes and monsters alike.

- **Engaged.** A creature is engaged when an enemy that can act stands on any of the 8 squares around it (diagonals included). A Stunned enemy, or one that loses its turn, does not engage; a downed creature does not.
- **Stop.** A creature that moves onto a square next to an enemy stops there: its move ends, even with speed left. Such squares can be entered but not walked through. The square a creature starts on does not stop it.
- **Disengage.** A creature that starts its move engaged can move only **1 square** instead of its whole speed, onto any terrain (rubble included, whatever it would cost) and onto a square next to an enemy too; it can still attack afterwards. It cannot dash while engaged.
- **Shifts are free.** A shift that belongs to a power (Skirmish Shot, Vanishing Strike, Directing Strike, Evasive Roll) ignores Stop and Disengage; so does forced movement (push, pull, slide). An engaged hero can add the shift of its power to its 1 square.
- **−4 to Ranged and Area attacks, no opportunity attacks (decided 2026-11-27, roadmap step 9).** A Ranged or Area attack made while engaged rolls **−4** (Melee and Close are unaffected); the log shows it as an "engaged" part of the roll. Leaving an enemy does not provoke an attack. The earlier −2 test showed no measurable effect; the −4 is not measured yet (roadmap step 9a).
- **Rooms map only** for the Stop rule (the empty test field has no paths); the 1-square limit applies everywhere.

**Line of fire (decided 2026-11-22, class-balance-review.md 8.12).** A single-target attack (Melee with reach, Ranged) needs a clear line from the attacker to the target, and an Area attack a clear line from the attacker to its centre square. Walls block the line, as before. **An enemy of the attacker standing on the line blocks it too; allies never do** (the same way allies can be passed when moving but enemies cannot). The attacker's square and the target's (or the centre's) square do not count. Close attacks (burst, blast) spread from the attacker and are not affected, and neither is the spread of an Area attack from its centre.

Statuses: Dazed allows a move or a standard action but still a minor action; Stunned takes the whole turn: no move, standard or minor action and no reaction (2.1).

### 2.1 Statuses

Status: **draft for tuning**. The effects below match what the balance simulator already uses (`Simulation/Statuses.cs`), except
Marked and the full Dominated rule, which are new; every number is *(tunable)*. Rune prices are in
[powers-and-runes.md](powers-and-runes.md) 3.1.

**General rules**

- **Applying.** A status is applied only when the attack that carries it hits (or a power says otherwise). An attack that deals no
  damage on a hit still applies it.
- **Duration.** *Save ends* means: at the end of the afflicted creature's own turn it rolls d20, and on 10 or more the status ends
  (the same save as ongoing damage; no modifiers at v0). A status applied before the creature's next turn therefore always lasts
  through that turn and, on average, 2 turns in all. *Until the end of its next turn* ends then, with no save.
- **No stacking.** A creature has each status at most once. Applying a status it already has changes nothing, except that a new
  *save ends* replaces a shorter *until the end of its next turn*. Different statuses are independent and may all apply together.
- **Sources.** The source (who applied it) matters only for Marked and for class passives that look for "a status you applied".
- **Acting under a status.** A status never changes a defense; it changes what the creature can do or how well it does it.

| Status | Effect on the afflicted creature |
|---|---|
| **Slowed** | speed is halved (round down) |
| **Immobilized** | speed is 0: it cannot move on its own, but it can still attack and can be pushed, pulled or slid by others |
| **Dazed** | in its turn it may move **or** attack, not both (a minor action is still allowed) |
| **Weakened** | the damage of its hits is halved (round down); ongoing damage and healing are not affected |
| **Stunned** | it loses its whole turn: no move, attack or minor action, and no reactions; it still rolls its save at the end of the turn |
| **Blinded** | −5 on its attack rolls |
| **Dominated** | in its turn the dominator (the creature that applied it) chooses the move and the attack, as if it were the dominator's own, but it may not make the creature hurt itself; it still rolls its save at the end of its own turn. A dominated creature that cannot be steered (no target) loses the turn like a stunned one |
| **Marked** | −2 on attack rolls against any target except the creature that marked it; ends at the end of its next turn |

Combinations: slowed and immobilized together give speed 0. Weakened and blinded add up as written. Dazed and slowed apply together.

**Marked** is a soft mark, not a taunt: the creature picks its target freely and may ignore the mark. The penalty is per target, so
a Close or Area attack takes −2 against everyone it hits except the marker. A creature can be marked by one source at a time;
a new mark from another creature replaces the old one.

**Simulator note.** The simulator treats Dominated as Stunned (the dominator's use of the creature is not modelled). Marked is
simulated as written: −2 on attack rolls against anyone but the marker (one marker at a time, a new mark replaces the old), ending
at the end of the marked creature's next turn with no save. The creature's bot still picks the target with the best expected
value, so the mark steers it toward the marker only as far as −2 changes the hit chance. At level 10 it makes the Duelist about
+0.4 points of win rate better (noise level), so it is a small effect at −1 hit damage.

**Not covered at v0:** resistance of bosses and elites to Stunned and Dominated (open point 6 below), and effects that grant a
save bonus.

## 3. Baseline: a typical creature of level L

### 3.1 Formulas

| Stat | Rule | Normal drift |
|---|---|---|
| Fort / Ref / Will | **12 + L** each | ±2 |
| Armor Class | **13 + L** | ±2 |
| Monster defense profile *(decided 2026-12-09)* | the baseline above, with one defense **+3** (strong) and one **−3** (weak); the others stay at baseline | by template: Brute AC / Reflex, Archer Reflex / AC, Spitter Fortitude / Will, Caster Will / Fortitude, Fort-caster Fortitude / Reflex, Will-caster Will / Reflex, Reflex-caster Reflex / Fortitude (strong / weak); bosses keep the baseline |
| Hit points, L = 1 | 15 | ±10 |
| Hit points, L = 2–16 | **15 + 5 × L** | ±10 |
| Hit points, L ≥ 17 | **15 × L − 145** | ±30 |
| Attack bonus vs AC (Melee, Ranged) | **L + 5** | ±2 |
| Attack bonus vs a save (Melee, Ranged) | **L + 4** | ±2 |
| Attack bonus vs a save (Close, Area) | **L + 3** | ±2 |
| Basic melee hit damage | **10** (L 1–5), **15** (6–10), **20** (11–14), **25** (15–19), **30** (20–24), **35** (25–30, *extrapolated*) | ±5 |
| Speed | 6 squares | |
| Cost (reference number, see 6) | median table below | ±13 |

Hit points above level 16 grow about three times faster than before; that is two regimes, not a mistake.

### 3.2 Reference values

| L | 1 | 5 | 10 | 15 | 20 | 25 | 30 |
|---|---|---|---|---|---|---|---|
| Fort / Ref / Will | 13 | 17 | 22 | 27 | 32 | 37 | 42 |
| AC | 14 | 18 | 23 | 28 | 33 | 38 | 43 |
| HP | 15 | 40 | 65 | 90 | 155 | 230 | 305 |
| Attack vs AC | 6 | 10 | 15 | 20 | 25 | 30 | 35 |
| Attack vs save | 5 | 9 | 14 | 19 | 24 | 29 | 34 |
| Basic damage | 10 | 10 | 15 | 25 | 30 | 35 | 35 |
| Cost | 4 | 15 | 36 | 82 | 165 | 273 | 405 |

Cost medians by level: 1: 4, 3: 8, 5: 15, 8: 28, 10: 36, 12: 50, 15: 82, 18: 130, 20: 165, 22: 198; between them interpolate
linearly. From level 23 use 0.54 × L² − 3.2 × L + 15 *(extrapolated)*.

### 3.3 Attack pricing

Starting from the basic damage of the level, an attack is priced by what it adds:

| Feature | Hit damage | Attack bonus |
|---|---|---|
| Ranged instead of Melee | −2 | |
| Close or Area instead of Melee | −3 | |
| Encounter usage instead of at-will | +2 | |
| Adds a condition (dazed, slowed, pushed …) | −1 to −1.5 | |
| Adds ongoing damage | −(3.5 + ongoing / 4), about −4 to −5 | +1 at-will, +2 encounter |
| Ongoing-only attack (no hit damage) | | +3 to +4 over the rule |

Typical ongoing value: **5** up to level 9, **10** from 10, **20** from 16.
These are averages: an attack that adds a feature without paying for it in damage or accuracy is above the baseline.

Close and Area attacks are normally made against a save; Melee and Ranged normally against AC.
Encounter attacks are the main place for Close or Area shapes, statuses and "damage on a miss".

### 3.4 Powers (flat packages)

Powers are small, flat add-ons that do **not** scale with level; level only adds more of them.

| Package | Typical size |
|---|---|
| Extra damage on some condition | +5, +10 from about level 9 |
| Attack bonus | +2 (occasionally +4) |
| AC or defense bonus | +2 or +4 |
| Heal | 10 (5 at levels 1–3, 20 from about 13) |
| Resist (typed) | 10 (5 below level 4; 15–20 from 13; 30–40 from 16) |
| Aura size | 1–2 squares to level 3, then 3–5 |

Number of non-basic powers a creature holds: about 2 at low levels, 3 around levels 10–15, 4 at 20 *(extrapolate +1 per ~8 levels)*.

## 4. Role shifts (optional, creatures)

A role is a tag that moves HP and AC but not the saves:

| Role | HP | AC |
|---|---|---|
| Brute | +10 | −1.5 |
| Caster | −10 | 0 |
| Armored | 0 | +1 |

## 5. Heroes

A hero = **Attributes** (from race, class and level) + **Equipment**, plus **powers** from class and race.
There is **no automatic +level**: everything comes from a spent budget or from gear.

### 5.1 Attributes

A hero has three attributes, each a **bonus** (a small number, not a 3–18 score):

| Attribute | Defense | Typical attacks |
|---|---|---|
| Might | Fortitude = 10 + Might | Melee |
| Agility | Reflex = 10 + Agility | Ranged, finesse melee |
| Mind | Will = 10 + Mind | Implement attacks, Close and Area spells |

**The class sets the attack attribute for each attack kind** (the table above is only the default).
For example: fighter melee = Might; rogue melee and ranged = Agility; mage melee, ranged, Close and Area = Mind.
A hero's basic attack may be Ranged instead of Melee (for example a mage); it is then priced like any Ranged attack (−2 damage).

Race, class and equipment may add to a defense on top (see below).

### 5.2 The point pool

Total attribute points at level L (over a base of 0 each):

> **pool(L) = 6 + 3 × L**, so the sum of the three saves is 30 + pool = 36 + 3 × L, the same as three baseline saves.

How the pool is built:

| Source | Points | Notes |
|---|---|---|
| Floor | **2 + ⌊L / 2⌋** in each attribute | everyone; 6 points at level 1 (a defense never below 12), 3 × (2 + ⌊L / 2⌋) at level L. A guard against dumping one attribute: floor points still count against the pool |
| Race | 1 | the player picks the attribute from the race's listed choices |
| Class | 2 | picked from the class's listed choices (its primary attribute) |
| Each level | 3 free points | from level 2 up to level 30 |

At level 1 that is 6 + 1 + 2 = 9 points (for example Might 5, Agility 2, Mind 2).

**Soft cap.** The primary attribute should not exceed **L + 5** and a hero may respend (respec) points at some cost
*(never free; only in town; see the Respec rule below; v0 does not model it)*. The cap is a guideline: the simulator accepts any distribution and just
reports drift. Equipment minimums (5.4) enforce spreading in practice.

**Respec** *(decided 2026-11-20; priced on paper against the loot tables of dungeon-runs.md, not simulated)*:

| Part | Rule |
|---|---|
| What can change | the hero's **attribute points** (all of them, within the floor, and the level-gated gear), and the **Upgrade picks** (which power holds the extra socket). **Not** class, race, powers or passives: there is no multiclass |
| Where | **in town only**, per hero |
| Price | **1.5 × the level-typical creature cost** per hero (loot units), the same size as the town visit fee; a whole party costs 6 ×. Equals **12 to 13 % of one short route's loot** at levels 5, 10, 20 and 30 (22 of 188, 54 of 441, 248 of 1953, 608 of 4852) |
| Undo window | the 3 points of the level just gained can be re-spent **free until the next room is entered** |
| Runes | unaffected: moving, stashing and breaking follow powers-and-runes.md 5.3 |
| Gear that no longer fits | stays in the stash and cannot be worn until the requirement is met again (armor pieces and weapon, rules.md 5.4); the screen shows the new AC, saves and attack **before** the player confirms |
| Wounds | unchanged |

Reason: attributes are the one build choice with no other undo, and a stacked build is the intended prize (dungeon-runs.md 6.2, +7 to +18 points of completion), so a mistake must be fixable but not free. The price is near the visit fee,
so a respec is a decision that is made at a town visit, not a reflex before each fight; a party respec is half a level of income, which is a reason to do it once per dungeon, not per level.

**Balanced build** (the reference distribution used for testing): primary **L + 3**, secondaries **L + 2** and **L + 1**
(sum = 3L + 6). That gives defenses of about L + 13, L + 12 and L + 11, each within drift of the baseline 12 + L.

### 5.3 Combat numbers

| Stat | Rule |
|---|---|
| Fort / Ref / Will | 10 + attribute (+ race / class / gear extras, flat) |
| Armor Class | **10 + armor + shield** (AC is pure gear: attributes do not add to it); armor value depends on its family (5.4) |
| Hit points | baseline HP(L) **× 0.85 (frail), × 1 (standard) or × 1.15 (sturdy)**, rounded *(decided 2026-11-20, class-balance-review.md 8.10; it was a flat −10 / 0 / +10, which is −67 % at level 1)* |
| Speed | 6 + race adjustment (−1 to +2) |
| Attack bonus | **attack attribute + weapon accuracy** (the attribute is set by the attack kind, see 5.1) |
| Hit damage, basic | the weapon's damage tier (5.5) |
| Hit damage, other attacks | weapon damage tier + attack pricing of section 3.3, with the weapon tier replacing the level-based basic damage |

### 5.4 Equipment

One item per slot: **armor (three pieces), shield, weapon**. The armor is split into **three pieces** (body, helmet, belt; boots and gloves are not needed): the family value is divided evenly, so each piece gives **k** (heavy), **k − 1** (light) or **k − 2** (cloth) AC at tier k, and the three together give the 3k, 3k − 3 or 3k − 6 of the table below. Total AC and every earlier measurement are unchanged. A piece has the tier and the attribute pair of its family; each piece holds **one rune socket** (powers-and-runes.md 2.1). *(decided 2026-11-20)* Some slots can be class-provided (for example an implement, which follows
the weapon rules but is free of requirements and always at the tier typical for the hero's level).
Equipment gives numbers only; **powers come from class** (1–2 additional from race).

Each item has a **tier** and **two required attributes**. The hero can use it only if *both* are at least the tier's
requirement. Two attributes force a spread instead of stacking one.

**Armor and shield** (AC = 10 + armor + shield):

Armor comes in three **families**. Each has its own armor value for a tier (never below 0) and requires its own **pair** of
attributes; each pair leaves one attribute out, so every family has a natural weak save.

| Family | Armor value | Required pair | Weak save |
|---|---|---|---|
| Heavy | 3 × k | Might + Agility | Will |
| Light | 3 × k − 3 | Agility + Mind | Fortitude |
| Cloth | 3 × k − 6 | Mind + Might | Reflex |

| Tier k | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|---|
| Heavy | 3 | 6 | 9 | 12 | 15 | 18 | 21 | 24 | 27 | 30 |
| Light | 0 | 3 | 6 | 9 | 12 | 15 | 18 | 21 | 24 | 27 |
| Cloth | 0 | 0 | 3 | 6 | 9 | 12 | 15 | 18 | 21 | 24 |
| Typical levels (3k − 2 … 3k) | 1–3 | 4–6 | 7–9 | 10–12 | 13–15 | 16–18 | 19–21 | 22–24 | 25–27 | 28–30 |
| Both attributes of the pair ≥ (3k − 1) | 2 | 5 | 8 | 11 | 14 | 17 | 20 | 23 | 26 | 29 |

The shield adds a flat **+2** and uses the same tier requirement as the armor of its level window *(tunable)*. **Any hero may carry a shield, also with a
two-handed weapon** (decided 2026-11-18): a two-handed weapon has no number of its own yet, so excluding the shield would be only a penalty (about 4 win
points for the Berserker at levels 5 to 15, class-balance-review.md 8.4). Revisit when weapon types get numbers (classes.md 5, point 6).
Heavy armor puts gear AC at about L + 3 over each level window, matching the baseline AC of 13 + L.
Light and cloth are intentionally lower: at level 10 AC is about 24 (heavy), 21 (light) and 18 (cloth) against a baseline of 23.
The spread is deliberate: a party of 2–4 covers the weak armor with positioning, and class powers (for example a boostable
shield power for a caster, evasion or a reaction for a rogue) fill part of the gap.

**Weapon** (damage tier D1–D6 and accuracy):

| Tier | D1 | D2 | D3 | D4 | D5 | D6 |
|---|---|---|---|---|---|---|
| Typical levels | 1–5 | 6–10 | 11–14 | 15–19 | 20–24 | 25–30 |
| Basic hit damage | 10 | 15 | 20 | 25 | 30 | 35 |
| Accuracy | +1 | +1 | +2 | +2 | +3 | +3 |
| Attack attribute ≥ (typical first level + 3) | 4 | 9 | 14 | 18 | 23 | 28 |
| One more attribute ≥ (typical first level + 1) | 2 | 7 | 12 | 16 | 21 | 26 |

**Weapon types** (decided 2026-11-20, measured with `--wprofile`, classes.md 5 and powers-and-runes.md 2.2). A weapon type is a small plus and minus on the tier table, chosen so that the type is a style, not a better weapon
(each within about ±3 win points of the standard weapon for its class at levels 5, 10 and 20):

| Type | Damage | Accuracy | Shield | Classes (weapon of choice) |
|---|---|---|---|---|
| Standard | tier | tier | yes | Duelist (one-handed), Marshal (spear, reach 2: not simulated), Scout (bow), the implement classes |
| Two-handed | +4 | −1 | **no** | Berserker |
| Finesse | −2 | +1 | yes | Assassin, Bard |

Exchange rate found: one point of accuracy is worth about two points of hit damage, and the shield is worth about 4 win points at levels 5 to 15, so a two-handed weapon needs about +4 damage to pay for the shield and −1 accuracy.

**Level gate:** a hero cannot use an armor or weapon tier above the one typical for his level (the "typical levels" rows
above); the attribute requirements apply on top. A balanced build qualifies for the typical tier of every level. Stacking
attributes therefore gives better defenses and attack bonus, but not gear ahead of its level.

### 5.5 Powers

- Class grants the attacks (at-will and encounter) and passive powers. Race grants 1–2 flat packages from 3.4.
- Hero attacks use section 3.3 pricing; no power exceeds the packages of 3.4.
- Provisional count of class attacks beyond the basic one: 2 at level 1, 3 at 5, 4 at 10, 5 at 20, 6 at 26 *(tunable)*; passives at 1, 3, 15, 29; a power upgrade (+1 socket) at 8, 12, 18, 23
  (level-progression.md).

### 5.6 Worked example: balanced level-10 hero

| Item | Value | How |
|---|---|---|
| Attributes (pool 36) | Might 13, Agility 12, Mind 11 | primary L + 3, then L + 2, L + 1 |
| Fort / Ref / Will | 23 / 22 / 21 | 10 + attribute (target 22 each) |
| Armor tier 4 + shield | AC 10 + 12 + 2 = 24 | needs both attributes ≥ 11 (qualified); target 23 |
| Weapon D2, accuracy +1 | basic attack +14 vs AC, 15 damage | Might 13 + 1; target 15 |
| HP | 65 (standard class) | baseline |

Every value is within ±2 of the baseline; the sum of saves is 66 against the 66 of the baseline.

### 5.7 Drift check

For any (race, class, level, distribution) the check compares the hero with the baseline of its level:

| Measure | Compared with |
|---|---|
| Fort, Ref, Will, and their sum | 12 + L each (sum 36 + 3 × L) |
| AC | 13 + L |
| Basic attack bonus | L + 5 |
| Basic damage | step table (3.1) |
| HP | baseline HP(L) |

The check is made for a single hero and for a **party of 2–4**. A single hero may sit outside the range (light and cloth
armor are meant to); the **party average** of AC and of each save should stay within ±2.
AC is reported twice: gear AC, and effective AC with always-available powers (at-will, or a reaction that reliably fires).
Encounter-only boosts and single-attack reactions are listed but not added.

Any measure outside ±2 (±5 damage, ±10 HP) is reported, not forbidden. Stacked or lopsided builds are expected to show drift;
the balance simulator then shows whether it matters.

**Stacked variants are tested regularly.** Creatures have 1–3 attacks (typically 1 or 2; the stronger ones add powers), so
they rarely have a free choice of which save to target. Each time the baseline, floor, cap or gear tables change, run
stacked builds (one attribute pushed to the cap, the others at the floor, and the two-attribute stack of one armor pair)
against balanced builds of the same level, on creature mixes that include save-heavy ones, and compare HP lost and win rate.
Stacked builds are a prize for players who tweak: they may do somewhat better than balanced ones (about +10 points of level
completion in the dungeon runs, see [dungeon-runs.md](dungeon-runs.md) 6.2), but must not dominate; if they do, tighten the floor,
the cap or the gear gate.

## 6. Cost

Cost is a **reference number** for comparison, not a rule. A creature's cost is the level median (3.2) plus
adjustments for rare extras: **Reach +8**, **a champion block +3**. Heroes have no cost in play; for statistics a hero is
given the level median plus the same extras so heroes and creatures can be compared on one scale.

## 7. Open points (to settle while tuning)

1. ~~Cost of a respec~~ **Decided 2026-11-20** (5.2): in town only, 1.5 × creature cost per hero, a free undo of the last level-up's points.
2. Shield and weapon-family requirement pairs: not decided, for the future (v0: the shield follows its armor tier).
3. Number of class and race powers per level and the full class and race lists.
4. AC-boosting class powers (a boostable shield, evasion): flat packages cover only about half of the cloth gap; decide
   whether such a power may scale with Mind or level.
5. Stacking an armor pair gives no early gear (level gate, 5.4), but at high levels attributes alone still give a large edge:
   at level 20 a stacked fighter (Might 27, Agility 27, Mind 12) has Fortitude and Reflex 37 and attack +30 against 33, 32 and
   +26 for the balanced build, and clears a 10-room dungeon level 91 % of the time against 58 %. Decide whether the floor or
   the cap should tighten from about level 20 (see dungeon-runs.md 6.2).
6. ~~Boss and elite resistance to Stunned and Dominated~~ **Decided for level bosses 2026-11-18 (boss-and-town.md 5):** a save at the start and the end of its turn, immune to Dominated, a Stun costs one action. Elites are not covered. Earlier note: boss and elite resistance to Stunned and Dominated (a stunned boss loses about 2 turns on average, which may end the fight);
   options: a save at the start and the end of its turn, a +5 save bonus, or immunity to Dominated. Needs boss design
   (dungeon-runs.md 8.4).
7. Whether dazed, slowed and immobilized stay priced separately once they are measured at larger room sizes
   (class-balance-review.md 8.1, point 4).
