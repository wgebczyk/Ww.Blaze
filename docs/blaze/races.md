# Blaze: races (draft)

Status: **draft for tuning**, a companion to [rules.md](rules.md) and [powers-and-runes.md](powers-and-runes.md).
**The auras in this document are first proposals. Every aura value, size and effect needs tweaking and tuning with the
balance simulator before it is treated as a rule.** Numbers marked *(tunable)* are starting values.

## 1. Idea in one paragraph

A race gives a hero three things: **one attribute point** (rules.md 5.2) to put into one of the two attributes the race
lists, a **speed** (6 plus an adjustment), and **one aura** that the player chooses at creation from two options: an **ally
aura** or an **enemy aura**. A race has **no weapon, no attack and no flat package**: attacks, weapons and powers come from the
class, so race and class stay independent layers.

## 2. Attribute pairs

The three attributes make exactly three pairs, and each pair is the required pair of one armor family (rules.md 5.4):

| Pair | Armor family it matches | Weak save |
|---|---|---|
| Might + Agility | Heavy | Will |
| Agility + Mind | Light | Fortitude |
| Mind + Might | Cloth | Reflex |

Every pair has two races. The player puts the race point into either attribute of the pair.

## 3. Races and auras

Each race lists **both** an ally aura and an enemy aura; the player picks **one**.

| Pair | Race | Speed | Ally aura (the bearer and allies in range) | Enemy aura (enemies in range) |
|---|---|---|---|---|
| **Might + Agility** | **Human** | 6 | **Rally**: +2 attack | **Provoke**: −2 on attacks against anyone but the bearer |
| | **Sylvaren** | 6 | **Verdant Calm**: regain 3 HP (5 from level 9) at the start of the turn while bloodied | **Thornbark**: take 1 damage at the start of the turn (2 at levels 1–3, 4 from level 16) |
| **Agility + Mind** | **Elf** | 7 | **Keen Aim**: +3 on Ranged and Area attacks | **Moonlit Veil**: −3 on Ranged and Area attacks |
| | **Gnome** | 5 | **Trickery**: +3 to Fortitude, Reflex and Will | **Befuddling Haze**: −1 on all attacks |
| **Mind + Might** | **Dwarf** | 5 | **Stout**: resist 1 to every hit and every ongoing tick | **Grind**: speed −1 |
| | **Drakin** | 6 | **Scales**: +1 AC | **Dread Presence**: −1 to all defenses |

Values are the result of the first tuning pass (section 5), not final rules. Seven effects differ from the first proposal in kind,
not only in number: Keen Aim, Moonlit Veil, Trickery, Befuddling Haze, Stout, Scales and Dread Presence were rewritten so that
the simulator can measure them (see 5.1).

Names are folklore or coined; none comes from a specific game setting.

### 3.1 Aura rules

- **Size** (radius in squares, rules.md 3.4 aura size) *(tunable)*: 3 at levels 1–3, 4 at levels 4–9, 5 at 10–19, 6 from 20.
  One more than the first proposal (2/3/4/5): with the smaller radius, staying inside an ally aura cost a party more than the
  aura gave.
- An aura is **passive**: it needs no action and has no attack roll.
- The bearer counts as an ally of their own aura.
- The same aura from two heroes **does not stack**; different auras do.
- Values are flat. Attack, defense and speed numbers need no level steps; the ones that heal or deal damage need care:
  Verdant Calm and Thornbark have level bands (the table), and Stout stays at 1 at every level. The +5 to +10 steps of rules.md 3.4 were too
  strong for these auras (Thornbark 10 won about 19 points more fights at level 10).
- **Speed** *(tunable)*: Elf 7, Gnome 5, Dwarf 5, the rest 6. A race that is slower or faster gets no other compensation in v0.
  The table's speeds are the race's own: the rules switch `SpeedShift` (roadmap step 10, default 0) is added to every creature's speed on top of them,
  the shift is **-1** (decided 2026-11-28), so an Elf walks 6, a Dwarf and a Gnome 4 and the rest 5; the hero sheet and the creation numbers show the speed with the shift. A Dwarf's Grind (speed −1) and
  Slowed come after it. The race speeds are not changed until the numbers of step 10 are measured (more speed-5 and speed-7 heroes will matter
  then: speed was the largest lever in 5.x).

### 3.2 Pair themes

| Pair | Theme | Races |
|---|---|---|
| Might + Agility | front line: boost, protect, punish | Human, Sylvaren |
| Agility + Mind | range and trickery: modify attacks | Elf, Gnome |
| Mind + Might | durability: resist or weaken defenses | Dwarf, Drakin |

## 4. Runes on auras

The race aura is a power in the sense of [powers-and-runes.md](powers-and-runes.md) and can take a **shape rune**. Shape runes are
priced there as hit damage given up, which does not apply to an aura. The proposal for v0 *(not decided)*:

- A race aura has **1 socket**; fewer than class powers (powers-and-runes.md 2).
- A rune lowers the aura's base number a little (for example Rally +2 to +1, Trickery +3 to +2), so a socketed aura stays about
  as valuable as a plain one.
- Runes that fit: enemy auras take **Slowed, Immobilized, Ongoing, Push, Pull**; ally auras take **Heal, Size (+1 radius),
  resistance to forced movement**.
- One rune per category per power (powers-and-runes.md 4) applies as usual.
- **Status runes on enemy auras (decided 2026-11-18).** The status is applied **once per enemy per fight, with the usual save**, not for as long as the enemy
  stays in range. The rune **replaces** the aura's own effect. Allowed: **Slowed, Immobilized, Dazed, Blinded**; **Weakened and Stunned stay power-only**
  (measured in class-balance-review.md 8.4: about +1 to +4 points for the four, +5 for Weakened, +10 to +12 for Stunned, against an aura budget of +3).
  The bullet above about lowering the base number does not apply to status runes.

## 5. Tuning with the simulator

The balance simulator (`Ww.Blaze.Tools.BalanceRipper`) now plays races and auras: heroes get the race's speed, each aura is a set of
modifiers recomputed every turn from positions (`--party fighter:dwarf:enemy,...`), and the bot keeps within ally auras
(`--formation`). `--races` values every option against the same party: one hero gets the race, and the report splits the change in
win rate into **speed**, **formation** (the cost of the bot standing inside the aura) and **aura** (the effect itself).
`--auraval`, `--auraradius`, `--noauras` and `--only` support tuning runs.

### 5.1 What the first pass found

Setup: levels 1 to 16, party fighter + mage + rogue + fighter, one race hero at a time (each class in turn), 300 fights per room on
the 2, 3 and 4 monster ladder. Noise is 1–2 win-rate points. The target was an aura effect of about +3 points.

- **Speed is the largest single lever.** A whole party of speed-5 heroes won 22% against 3 monsters, speed 6 won 57%, speed 7 won
  76%. One slow hero in a mixed party costs only about 1 point, so the Gnome and Dwarf penalty is small in practice but large if a
  party is built from slow races.
- **Thornbark 5 (10 from level 7) was far too strong** (about +19 points, 100% wins against some groups). Auras that deal or heal
  damage every turn cannot use the +5 to +10 steps; 1 damage at levels 4–15 is already worth about +3.
- **Grind (speed −1) is not the weakest enemy aura:** about +3 points at levels 4–16.
- **Seven effects did nothing or could not be simulated** and were replaced by effects the simulator can measure: Befuddling Haze
  (−2 against Will; enemies hardly ever attack Will), Dread Presence (−2 Will defense; heroes hardly ever attack Will), Scales (needs
  damage elements), and Keen Aim, Moonlit Veil, Trickery and Stout (small or negative). The replacements are new designs, to be
  reviewed.
- **Ally auras cost something to use.** Keeping the party inside the aura costs 2–7 points of win rate whatever the aura, because the
  party clumps (area and close attacks hit more heroes). A larger radius cut this cost to about a third, hence radius +1. An ally aura
  is only worth it when its effect beats that cost: Rally (+6) and Verdant Calm (+3 to +6) do; Keen Aim, Trickery and Scales are
  about even.
- **The bearer matters.** An aura on the fighter or rogue is worth far more than on the mage, who stays back: the first-proposal Rally
  (+2 attack) was +2.3 on a fighter and −0.4 on a mage.

### 5.2 Still open for tuning

1. **Keen Aim and Moonlit Veil are weak (+1 to +2)** because only one of the four simulated heroes uses Ranged or Area attacks;
   re-measure with the real classes (classes.md) before changing them.
2. **Thornbark at 1** is a very small number for a rule; either keep it, raise the bands and shrink the radius, or scale it with the
   monster's level.
3. **Thornbark scales with the number of enemies in range.** Tuned for rooms of 1–2 monsters (dungeon-runs.md 2); check larger rooms
   and the boss.
4. **Provoke needs a targeting rule** in the real game (a soft marking at −2, not a taunt); the simulator applies the penalty
   whenever the target is not the bearer.
5. **Stout and the other rewritten effects** were measured at level 10 and a few spot levels; re-run `--races` at levels 1, 4, 7, 10
   and 16 after any change.
6. **Status runes on auras: measured (5.3).** A status in an aura lasts as long as the enemy stays in range, so it is far stronger than
   the same status from a power (save ends); lowering the aura's base number cannot pay for it.
7. **The formation rule is crude** (a flat penalty for standing outside the radius); real players will place heroes better, or worse.
8. **Race and class pairing, other monster mixes and party sizes** are not tested; the party was always four heroes.

### 5.3 Status runes on enemy auras (measured)

Setup: `--races --only human:enemy,dwarf:enemy --aurarune <status> --auraval provoke=0,grind=0`, so the aura's own number is 0 and only
the rune counts. Party fighter + mage + rogue + fighter, 400 fights per room, ladder of 2–4 monsters. The status applies to every
enemy in range for as long as it is in range (no save). Win points added by the aura, mean of Human and Dwarf (noise 1–2):

| Rune | Level 5 | Level 10 | Party HP lost (L10) |
|---|---|---|---|
| Slowed | +2.5 | +5.4 | −1.7 |
| Immobilized | +9 | +11.8 | −4.0 |
| Dazed | +7.7 | +10.1 | −3.9 |
| Blinded | +9.4 | +8.4 | −5.0 |
| Weakened | +13.6 | +13.1 | −7.9 |
| Stunned | +23 | +23.9 | −23.9 |

For comparison, the tuned aura numbers are worth about +3 (5.1). Findings:

- **Every rune except Slowed is worth 3 to 8 times a whole aura**, so "lower the base number a little" (section 4) cannot pay for it;
  the aura would have to be near 0 and the rune would still be too strong. Stunned in an aura nearly decides a fight by itself.
- **Slowed is the only rune that fits the +3 budget**: about +2.5 at level 5 and +5.4 at level 10 on its own, so it can replace the
  aura's effect, not add to it.
- Heavily weighted by the bearer: the effect comes almost entirely from fighter and rogue bearers (the mage stays out of range).

Proposal *(superseded 2026-11-18 by the decision in section 4: once per enemy per fight with a save, four statuses allowed)*: a status rune **replaces** the aura's effect instead of adding to it (a Human with a Slowed rune has Slowed
instead of Provoke), only **Slowed** is allowed on an aura at v0, and Immobilized, Dazed, Blinded, Weakened and Stunned stay power-only
(save ends). If stronger statuses are wanted in auras, they need a limit that is not a save: for example "once per enemy per fight" or
"until the end of its next turn, 1 target at a time", and a new measurement.

## 6. Open points

1. Final aura values and sizes (section 5.2): the current ones are a first tuning pass on a three-class party.
2. Pricing of runes on auras (section 4): status runes are measured (5.3) and cannot be paid for by lowering the base number; decide
   between "replace the effect, Slowed only" and a limited duration. Ongoing, Push, Pull, Heal and Size runes are not measured.
3. Whether the Human offers a free choice of attribute instead of a pair (not in v0).
4. Whether more races are wanted after the classes exist (each pair has two).
5. Race and class interaction: which classes the races fit best, and whether any race gets an affinity bonus.
6. Class design: attack-attribute map, hit-point adjustment, armor family, weapon choice and class powers.
