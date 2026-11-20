# Blaze: names (draft for approval, step M2.0)

Status: **approved 2026-11-20.** Names only, no rules. M2.1 uses the **ids** below as the stable
content ids; display names and flavour lines can still change later without touching ids (M5.7 adds names for later content).

How to read: `id` is lower-case, never changes, never shown. `Name` is what the player sees. `Flavour` is one line for the
creature card or the world map. All names are coined or folklore; none comes from the canvas (its text is made up, P19) or from a
specific game setting. Edit freely: change a name, strike a row, or tell me the tone you want and I redo a section.

## 1. Dungeons (world map, breadcrumb)

Tone proposed: dark fantasy, each dungeon one theme and one gear era (dungeon-runs.md 11.1). The prologue is the cellars under
the town, so the party reaches the town through its own last fight.

| id | Levels | Name | Flavour |
|---|---|---|---|
| `undercroft` | 1–5 (prologue) | The Undercroft | Cellars and drains under a town that has forgotten them. |
| `mossgrave` | 6–10 | Mossgrave Barrows | Peat, bells and the dead of an old king. |
| `foundry` | 11–14 | The Sunken Foundry | Slag and steam; the forges never went out. |
| `glasswood` | 15–19 | The Glasswood Deeps | A forest of glass and spores that grows downward. |
| `veilspire` | 20–24 | Veilspire | A fallen order's keep, still keeping its vows. |
| `emberheart` | 25–30 | The Ember Heart | Where the fire that the town lives by comes from. |

Town: **Cinderford** (`town`), the town the prologue ends in (single town, one name).

## 2. Creature templates by dungeon

The simulator has eight monster templates (`DungeonFactory.Monster`): brute (melee), archer (ranged), spitter (Close blast, ongoing),
caster (Area), and the saving-throw variants fort-spitter, will-caster, fort-caster, reflex-caster. Each dungeon gets one name per
template; the same template means the same role in every dungeon. The prologue uses the first four only (the "all" mix).
Id pattern: `<dungeon>.<role>`; the id is the same for every level inside the dungeon, the level comes from the room.

| Role | `undercroft` | `mossgrave` | `foundry` | `glasswood` | `veilspire` | `emberheart` |
|---|---|---|---|---|---|---|
| `brute` | Cellar Ghoul | Barrow Hulk | Slag Brute | Briar Hulk | Hollow Vanguard | Magma Juggernaut |
| `archer` | Bone Slinger | Peat Archer | Bolt Thrower | Thistle Archer | Gravebow Warden | Flare Archer |
| `spitter` | Mold Spitter | Bog Spewer | Scald Vent | Spore Spitter | Censer Bearer | Flame Maw |
| `caster` | Drain Witch | Barrow Whisperer | Slag Adept | Gloam Weaver | Veil Acolyte | Ember Adept |
| `fort-spitter` | | Rot Belcher | Vitriol Crawler | Sap Drooler | Grave Fume | Ash Belcher |
| `will-caster` | | Dirge Priest | Whisper Engine | Mirror Hag | Doom Cantor | Dread Oracle |
| `fort-caster` | | Plague Weaver | Furnace Priest | Blight Druid | Winter Herald | Pyre Warlock |
| `reflex-caster` | | Wisp Caller | Spark Tinker | Lantern Sprite | Shard Seer | Spark Conjurer |

Flavour lines (one per role, the same in every dungeon; the dungeon name carries the theme): brute "Hits hard, stands in front."
archer "Shoots from the back." spitter "Spits a cone and leaves it burning." caster "Throws a burst at a group." fort-spitter "A cone
that sickens." will-caster "A burst that clouds the mind." fort-caster "A burst that wears the body down." reflex-caster "A burst
you must dodge."

## 3. Bosses

One boss per level (the level boss, alone with two actions, boss-and-town.md 2) and the final boss of each dungeon at its last
level (levels 10, 14, 19, 24, 30). Id pattern: `<dungeon>.boss-l<level>` and `<dungeon>.final`.

| id | Level | Name | Flavour |
|---|---|---|---|
| `undercroft.boss-l01` | 1 | Skitterfang | Biggest rat in the drain, and it knows it. |
| `undercroft.boss-l02` | 2 | Wick, the Candle-Eater | Hoards the light the town stopped buying. |
| `undercroft.boss-l03` | 3 | The Drowned Warden | Still guarding a flooded door. |
| `undercroft.boss-l04` | 4 | Gravel Matron | Grew from the rubble of the old wall. |
| `undercroft.boss-l05` | 5 | Hobb Underking | Rules the cellars; the road to Cinderford goes through him. |
| `mossgrave.boss-l06` | 6 | Marrowjaw | A hound that fed on the barrows. |
| `mossgrave.boss-l07` | 7 | Mother Sedge | The bog's patient keeper. |
| `mossgrave.boss-l08` | 8 | The Bell-Ringer | Every toll wakes another sleeper. |
| `mossgrave.boss-l09` | 9 | Cairn Shade | What is left of the king's champion. |
| `mossgrave.final` | 10 | Hadrec, the Barrow King | Buried with his crown, and his grudge. |
| `foundry.boss-l11` | 11 | Slagmaw | A furnace that learned to hunger. |
| `foundry.boss-l12` | 12 | The Quenchmaster | Cools everything it touches, forever. |
| `foundry.boss-l13` | 13 | Brass Cantor | Sings the machines awake. |
| `foundry.final` | 14 | Orn Vael, the Last Foundryman | Keeps one forge lit for a master who never came back. |
| `glasswood.boss-l15` | 15 | Thornmother | Every root in the wood answers her. |
| `glasswood.boss-l16` | 16 | The Gloam Piper | Plays, and the spores walk. |
| `glasswood.boss-l17` | 17 | Queen Spore | A crown of mushrooms on a hollow head. |
| `glasswood.boss-l18` | 18 | The Antlered Lord | Older than the glass. |
| `glasswood.final` | 19 | Maelith, Lady of the Glasswood | Grows the wood downward, one lie at a time. |
| `veilspire.boss-l20` | 20 | Ser Vael the Hollow | Still bound by a vow nobody remembers. |
| `veilspire.boss-l21` | 21 | The Bannerless Captain | His standard burned; his orders did not. |
| `veilspire.boss-l22` | 22 | Dame Corvane | Judges every intruder, always guilty. |
| `veilspire.boss-l23` | 23 | The Pale Chancellor | Keeps the keep's last ledger. |
| `veilspire.final` | 24 | Aurelian, the Last Seneschal | Opens the way to the Ember Heart, or does not. |
| `emberheart.boss-l25` | 25 | Cinderwing | First of the fire's children. |
| `emberheart.boss-l26` | 26 | The Brand-Warden | Marks those who pass; marks do not heal. |
| `emberheart.boss-l27` | 27 | The Twin-Voiced | One body, two commands. |
| `emberheart.boss-l28` | 28 | Syth, Pyrelord | Burns for the pleasure of it. |
| `emberheart.boss-l29` | 29 | The Kindled Knight | A hero who stayed too close to the flame. |
| `emberheart.final` | 30 | Zhar-Molok, the Undying Blaze | The last boss of the game. |

## 4. Hero names

A pool for suggested names in the New hero screen (M5.2) and for the heroes who join in the prologue (M5.4). Eight per race, no
gender marked; any name can be picked or typed over. Ids are not needed (a hero's name is the player's data).

| Race | Names |
|---|---|
| Human | Isolde, Corwin, Maren, Tobias, Edda, Alaric, Linnea, Garrick |
| Sylvaren | Alder, Wren, Rowan, Sorrel, Fenn, Bryony, Tamsin, Ivo |
| Elf | Aelindra, Erevan, Naivara, Caelynn, Taeril, Ilvanor, Seraphe, Vaeril |
| Gnome | Pip, Fizzwick, Tolliver, Wimble, Zinnia, Bodkin, Quill, Merrin |
| Dwarf | Brunna, Dorgan, Gudrik, Hildra, Korvin, Magda, Rurik, Torvald |
| Drakin | Kazrim, Vyrax, Tharsa, Dorix, Zaliah, Ignar, Kethra, Rhazul |

## 5. Not named here

Class, race, power, rune and status names already exist in `classes.md`, `races.md` and `powers-and-runes.md`; they keep their
names and get ids in M2.1. Item and gear names (armor pieces, weapons, runes as forged items) wait for M4.4. Room types use the
plain terms from the rules (start, easy, normal, hard, boss).
