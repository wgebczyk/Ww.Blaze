# Blaze: archetypes and classes (draft)

Status: **draft for tuning**, a companion to [rules.md](rules.md), [races.md](races.md) and
[powers-and-runes.md](powers-and-runes.md). **Class names, roles, HP adjustments and power styles are first proposals; the power
lists themselves are not written yet and need design, tweaking and tuning with the balance simulator.** Numbers marked
*(tunable)* are starting values.

## 1. Idea in one paragraph

A hero chooses an **archetype**, then one of its **three classes**. The archetype fixes the attribute pair, the armor family and
the weak save; the class fixes the role, the attack attributes, the HP adjustment, the weapon of choice and the power list.
Race (see races.md) is a separate layer: it gives the attribute point, speed and one aura, and does not depend on the weapon.

## 2. Archetypes

There are three attributes, so three pairs; each pair is the required pair of one armor family (rules.md 5.4), and the same
pairs are used by races. The archetype's pair is where the class's 2 points (rules.md 5.2) go.

| Archetype | Attribute pair | Armor family | Weak save | Race pair that fits |
|---|---|---|---|---|
| **Fighter** | Might + Agility | Heavy | Will | Human, Sylvaren |
| **Rogue** | Agility + Mind | Light | Fortitude | Elf, Gnome |
| **Mage** | Mind + Might | Cloth | Reflex | Dwarf, Drakin |

Any race can take any class: the race point goes to either attribute of the race's pair. "Fits" means the pairs match.

## 3. Classes

Each archetype has three classes: an offense class, a defense or control class, and a **support** class. A party of 2–4 can
therefore take support in any armor family.

| Archetype | Class | Role | HP adjustment | Attack attributes | Weapon of choice | Power style |
|---|---|---|---|---|---|---|
| **Fighter** | **Duelist** | defense by counter | sturdy (+10) | melee: Agility | one-handed sword and shield | parry and riposte: reactions that punish attackers, marks, single-target lockdown |
| | **Berserker** | offense | standard (0) | melee: Might | two-handed weapon | big hits, stronger when bloodied |
| | **Marshal** | support | standard (0) | melee and Close: Might | spear or banner-staff | commands: grants allies attacks, bonuses and movement |
| **Rogue** | **Assassin** | offense | standard (0) | melee: Agility | daggers | burst damage on bloodied or isolated targets |
| | **Scout** | control | standard (0) | melee, ranged, Close and Area: Agility | bow | mobility, snares, ranged control |
| | **Bard** | support | standard (0) | melee: Agility; ranged, Close and Area: Mind | rapier or instrument-implement | statuses and buffs; uses both attributes of its pair |
| **Mage** | **Wizard** | control | frail (−10) | all: Mind | staff or tome (implement) | Close and Area control, statuses |
| | **Sorcerer** | offense | frail (−10) | all: Mind | innate power, a focus as the implement | single-target blasts, ongoing damage |
| | **Cleric** | support | standard (0) | all: Mind | mace or holy symbol | heals and wards, Close and Ranged attacks |

Notes:

- **Duelist** is a finesse defender: its melee attack uses Agility (rules.md 5.1 lets the class set the attribute), so the second
  attribute of the Fighter pair counts, as Bard's Close and Area attacks do for the Rogue pair.
- **Cleric** has standard HP (a support that dies early is of little use) and so does not share the frail mages' adjustment.
- **Weapon of choice** is flavor and the class's allowed weapon family for v0. The weapon's numbers stay the tier table in
  rules.md 5.4 (damage tier and accuracy) until it is decided whether weapon types should differ in numbers.
- HP adjustments are the three values in rules.md 5.3: frail × 0.85, standard × 1, sturdy × 1.15 *(decided 2026-11-20; it was −10, 0, +10)*. The table's "(−10)" and "(+10)" read as frail and sturdy.

### 3.1 Class pages

Every class has its own page with the basic attack, attacks, passives and tuning notes.

| Archetype | Pages |
|---|---|
| **Fighter** | [Duelist](classes/duelist.md), [Berserker](classes/berserker.md), [Marshal](classes/marshal.md) |
| **Rogue** | [Assassin](classes/assassin.md), [Scout](classes/scout.md), [Bard](classes/bard.md) |
| **Mage** | [Wizard](classes/wizard.md), [Sorcerer](classes/sorcerer.md), [Cleric](classes/cleric.md) |

The proposed replacement for the shared level schedule (attacks, passives, upgrades) is in [level-progression.md](level-progression.md).

## 4. What a class gives

Following rules.md 5.2–5.5 (the numbers there stay as they are):

- **2 attribute points**, into either attribute of the archetype pair.
- The **attack attribute** for each attack kind (table above).
- An **HP adjustment** (frail, standard, sturdy).
- The **armor family** and weapon family (the weapon tier is gated by level, rules.md 5.4).
- The **attacks and passive powers**: provisionally 2 beyond the basic attack at level 1, 3 at level 5, 4 at level 10 and
  5 at level 20 and 6 at level 26, passives at 1, 3, 15 and 29, and a power upgrade at 8, 12, 18 and 23 *(tunable)*. Attacks are priced by rules.md 3.3, and can take runes (powers-and-runes.md).

## 5. Needs tweaking and tuning

1. **No power lists yet.** Writing them is the main work. Suggested order: the offense and control classes (Berserker, Duelist,
   Assassin, Scout, Wizard, Sorcerer), then the supports (Marshal, Bard, Cleric).
2. **Support cannot be measured yet.** The simulator has no positioning, no ally-targeting buffs and no in-combat healing
   (dungeon-runs.md 7). Cleric needs healing in combat that stays small next to a surge (a surge heals 25 % of maximum HP).
3. **Mage dominance** (dungeon-runs.md 6.3): mages are ahead in the current simulation, probably because of the empty map. Wizard and
   Sorcerer are frail; Cleric is standard HP. Rerun the class-mix table once positioning exists, and treat any remaining mage
   advantage as a real balance question.
4. **Duelist and Marshal overlap in armor and weapon family**; their power styles must stay distinct (counter and mark against command
   and boost).
5. **Duelist on Agility** is a proposal; a Might-based defender is the fallback if it plays badly.
6. **Weapon types** *(decided 2026-11-20, measured)*: two-handed +4 damage, −1 accuracy, no shield (Berserker); finesse −2 damage, +1 accuracy (Assassin, Bard); every other weapon standard (rules.md 5.4). A weapon type also fixes which runes its socket takes (powers-and-runes.md 2.2). With the type in the simulator a two-handed weapon excludes the shield again.
7. **Class and race overlap:** Rally (races.md) and Marshal both give attack bonuses; rules.md 2 (bonuses from others) covers stacking: ally powers of one kind do not stack, an aura adds.

## 6. Open points

1. The full power list for each class and the passives (rules.md 7.3).
2. ~~Whether weapon types differ in numbers~~ decided 2026-11-20 (section 5, point 6); the spear's reach and the rune lists are not simulated.
3. How many sockets class powers have, and whether a class has an affinity for a rune category (powers-and-runes.md 9).
4. Whether a fourth archetype is ever needed; with three classes per archetype it should not be.
5. Class selection at later levels: **no multiclass** (decided 2026-11-20); the class is fixed, and a respec changes attribute points and Upgrade picks only (rules.md 5.2).
