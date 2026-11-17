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
| | **Sylvaren** | 6 | **Verdant Calm**: regain 5 HP at the start of the turn while bloodied (10 from level 7) | **Thornbark**: take 5 damage at the start of the turn (+10 from level 7) |
| **Agility + Mind** | **Elf** | 7 | **Keen Aim**: +2 attack against targets 2 or more squares away | **Moonlit Veil**: −2 on Ranged attacks |
| | **Gnome** | 5 | **Trickery**: +2 to all defenses against Close and Area attacks | **Befuddling Haze**: −2 on attacks against Will |
| **Mind + Might** | **Dwarf** | 5 | **Stout**: resist 5 against ongoing damage (10 from level 7) | **Grind**: speed −1 |
| | **Drakin** | 6 | **Scales**: resist 5 (10 from level 4) to one element chosen at creation | **Dread Presence**: −2 to Will defense |

Names are folklore or coined; none comes from a specific game setting.

### 3.1 Aura rules

- **Size** (radius in squares, rules.md 3.4 aura size) *(tunable)*: 2 at levels 1–3, 3 at levels 4–9, 4 at 10–19, 5 from 20.
- An aura is **passive**: it needs no action and has no attack roll.
- The bearer counts as an ally of their own aura.
- The same aura from two heroes **does not stack**; different auras do. A cap of at most **2 ally auras** in effect on one hero
  is proposed *(not decided)*.
- Values are flat and do not scale with level; level only adds range and later the step in the value (the +5 to +10 steps from
  rules.md 3.4).
- **Speed** *(tunable)*: Elf 7, Gnome 5, Dwarf 5, the rest 6. A race that is slower or faster gets no other compensation in v0.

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
- A rune lowers the aura's base number a little (for example Rally +2 to +1, Thornbark 5 to 3), so a socketed aura stays about
  as valuable as a plain one.
- Runes that fit: enemy auras take **Slowed, Immobilized, Ongoing, Push, Pull**; ally auras take **Heal, Size (+1 radius),
  resistance to forced movement**.
- One rune per category per power (powers-and-runes.md 4) applies as usual.

## 5. Needs tweaking and tuning

These are the weak or untested points, to be settled with the simulator and play:

1. **No aura can be simulated yet.** The balance simulator has no positioning, no auras and an empty 16 × 16 map, and the bot
   does not hold formation (dungeon-runs.md 7). A first step is a simple rule that heroes stay within the aura radius.
2. **Value of an ally aura grows with the party.** A flat +2 attack on every ally is worth far more than +2 attack on one hero.
   Rally and Keen Aim may need to be +1, or the aura limited to the bearer and adjacent allies.
3. **Thornbark scales with the number of enemies in range.** Room size is 1–2 monsters per party of 4 (dungeon-runs.md 2),
   so it is tuned for one enemy; check it against larger rooms and the boss.
4. **Grind (speed −1) is the weakest enemy aura** and may need −2, or "−1 speed and cannot shift".
5. **Provoke needs a targeting rule** (a soft marking at −2, not a taunt).
6. **Moonlit Veil only helps against Ranged attackers**; check against mixed creature groups.
7. **Statuses are not defined** yet (powers-and-runes.md 9.4), which blocks status runes on auras.
8. **Speed trade** (Elf 7 and Gnome 5, Dwarf 5) is unmeasured; speed 5 and 7 have no priced compensation.
9. **Stacking cap** for ally auras is a proposal, not a decision.

## 6. Open points

1. Exact aura values and sizes (section 5), to be set from simulation.
2. Pricing of runes on auras (section 4): lower the base number, essence only, or a socket cap.
3. Whether the Human offers a free choice of attribute instead of a pair (not in v0).
4. Whether more races are wanted after the classes exist (each pair has two).
5. Race and class interaction: which classes the races fit best, and whether any race gets an affinity bonus.
6. Class design: attack-attribute map, hit-point adjustment, armor family, weapon choice and class powers.
