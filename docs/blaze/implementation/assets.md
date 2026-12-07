# Blaze UI implementation: assets

Companion of [plan.md](plan.md). Every font, vector graphic and raster image the screens need. The canvas uses **no bitmaps**:
everything on it is fonts, CSS shapes and inline SVG paths. Raster art (portraits, tokens, backgrounds) does not exist yet and
uses placeholders (architecture.md 5: art by key, placeholder fallback).

**Keep this list current.** A step that draws a graphic, finds one the design needs, or replaces a placeholder updates its row
(state, file, step). New rows get the next free id in their group.

The design is read from the canvas each session (D10), so "extracted" means copied into the client's resources, not into a
design folder. Not needed now: the Journal button icon (D15, hidden until defined).

States: `deferred` (not built until a decision changes), `needed` (known, not made), `extracted` (path or shape copied from the canvas into the repo), `done` (used in the app),
`placeholder` (stand-in until art exists), `pending decision` (depends on an open decision).

Kinds: **font**; **geometry** (drawn in code from sizes, not a file); **icon** (a vector path, copied from the canvas's inline
SVG into a resource dictionary as `StreamGeometry`); **raster** (PNG or WebP in `assets/`, by key).

## Fonts

| Id | Asset | Kind | Source | Used by | Step | State |
|---|---|---|---|---|---|---|
| F1 | Alegreya SC 500 | font | Google Fonts (SIL OFL) | small-caps titles, buttons | M1.3 | done (M1.3), files supplied by the user, not used by any board read so far |
| F2 | Alegreya SC 700 | font | Google Fonts (SIL OFL) | screen and panel titles | M1.3 | done (M1.3) |
| F3 | Alegreya Sans 400 | font | Google Fonts (SIL OFL) | body, tips | M1.3 | done (M1.3) |
| F4 | Alegreya Sans 500 | font | Google Fonts (SIL OFL) | labels | M1.3 | done (M1.3), files supplied by the user, not used by any board read so far |
| F5 | Alegreya Sans 700 | font | Google Fonts (SIL OFL) | numbers, emphasis | M1.3 | done (M1.3) |
| F6 | OFL licence text for F1–F5 | text | Google Fonts | shipped with the client | M1.3 | done (M1.3), assets/fonts/OFL.txt |
| F7 | Alegreya Sans 400 italic | font | Google Fonts (SIL OFL) | voice lines, chips, statuses (italic 13–15 on DSKit, DSFrames) | M1.3 | done (M1.3) |

## Design-system shapes (geometry)

| Id | Asset | Source board | Step | State |
|---|---|---|---|---|
| G1 | Frame Level 1: one line, scooped corner r 9 | DSFrames | M1.4 | needed |
| G2 | Frame Level 2: gold line, 3 px gap, inner line, r 14 | DSFrames | M1.4 | needed |
| G3 | Frame Level 3: three lines, r 22 | DSFrames | M1.4 | needed |
| G4 | Corner diamond 7 px (L2) and 10 px (L3) | DSFrames | M1.4 | needed |
| G5 | Level 3 top-edge ornament | DSFrames | M1.4 | needed |
| G6 | Divider path | LookIlluminatedTile, DSKit | M1.5 | needed |
| G7 | Cut-corner button shape (primary, secondary, ghost, disabled) | DSKit | M1.5 | needed |
| G8 | Cut-corner portrait clip with two-line edge (58 px and large) | LookIlluminatedTile, HeroJoinsIlluminated | M1.5 | needed |
| G9 | Medallion: circle with dashed ring, 26 px icon slot | LookWorldTown, DSKit | M1.5 | needed |
| G10 | Bar: 1 px gold box with 25 % ticks; HP fill colours | DSKit | M1.5 | needed |
| G11 | Chip and status badge (26 px icon badge, `+N` overflow) | DSKit, StatusIcons | M1.5, M1.6 | needed |
| G12 | Wound pip (up to 3) | PartyRail, LookIlluminatedTile | M1.5 | needed |
| G13 | Rune diamond, filled and empty, coloured per category | HeroIlluminated, ForgeIlluminated | M1.5 | needed |
| G14 | Tooltip box with wait line | HoverPattern, DSUsage | M1.6 | needed |
| G15 | Creature tier frames and pips (regular, elite, level boss, final boss) | CreatureCardTiers | M1.10 | needed |
| G16 | World trail: dotted line with a centre diamond, bright and faint | WorldIlluminated, LookWorldTown | M4.2 | needed |
| G17 | XP bar: level badges, fill, hatched gain segment, ready glow, one diamond per level gained (sizes S, M, L) | XpKit | M6.6 | done (M6.6), drawn in `Controls/XpKit.cs` |
| G18 | XP rate chip: pale gilt ground, Gilt ink, with an icon-only form | XpKit | M6.6 | done (M6.6), drawn in `Controls/XpKit.cs` |

## Icons (vector paths from the canvas)

| Id | Asset | Source board | Step | State |
|---|---|---|---|---|
| I1–I8 | Status icons: Slowed, Immobilized, Dazed, Weakened, Stunned, Blinded, Dominated, Marked (one stroke, 24 px grid, colour per status) | StatusIcons | M1.6 | needed |
| I9 | Loot | top bar (WorldIlluminated) | M1.7 | needed |
| I10 | Essence | top bar | M1.7 | needed |
| I11 | Game mark "Blaze" with ember glow (text, not a file) | MainMenuIlluminated, top bar | M1.7 | needed |
| I12 | Surge | TurnBar, DungeonIlluminated | M1.7 | needed |
| I13–I16 | Turn bar actions: Move, Standard, Minor, Reaction | TurnBar | M1.9 | needed |
| I17 | End turn | TurnBar | M1.9 | needed |
| I18 | Power slot placeholder icon | TurnBar, PowerCard | M1.9 | placeholder |
| I19 | Pin (creature card) and fold chevron | CreatureCard, CreatureCardContext | M1.10 | needed |
| I20 | Monster token glyph | CombatGrid | M1.8 | needed |
| I21 | Hero token (class-coloured, initial letter; no file) | CombatGrid | M1.8 | needed |
| I22 | Rubble polygons | CombatGrid | M1.8 | needed |
| I23 | Entry-door arrow and door jambs | CombatGrid | M1.8 | needed |
| I24 | Combat room label icon (room type; rules-backed types only, D8) | CombatGrid | M1.8 | needed |
| I25–I30 | Map key: Wall, Door, Rubble, Reach, Area, Hatched | CombatIlluminated | M1.9 | needed |
| I31 | Dungeon room-type icons: start (stairs up), easy, normal, hard fight, boss | DungeonMap, DungeonIlluminated | M1.11 | needed |
| I32 | Dungeon room-type icons without rules: fountain, chest, shrine, trap hall, stairs down | DungeonMap, DungeonIlluminated | — | deferred (D8: not built until the types get rules) |
| I33 | Unseen room "?", party marker, boss-door lock | DungeonMap | M1.11 | needed |
| I34 | World places: town, dungeon, locked dungeon | WorldIlluminated | M4.2 | needed |
| I35–I39 | Town tiles: Temple, Forge, Party hall, Stash, Leave town | TempleIlluminated | M4.3 | needed |
| I40 | Equipment slots: body, helmet, third armor piece, weapon, shield | HeroIlluminated | M4.5 | needed |
| I41 | Stepper plus and minus | PartyHallIlluminated, LevelUpIlluminated, CreateHeroIlluminated | M4.6 | placeholder (the stepper draws a text minus and plus; used by the party hall in M4.6) |
| I42 | Class path medallion icons | LevelUpIlluminated | M5.3 | needed |
| I43 | Creation step medallions (numbered) | CreateHeroIlluminated | M5.2 | needed |
| I44 | Danger mark (gate boss, failed level) | GateBossIlluminated, LevelFailedIlluminated | M3.6 | needed |
| I45 | Connection state | MainMenuIlluminated | M5.1 | needed |
| I46 | XP rate: an XP coin with an arrow badge (up: hero above the level, down: below, none: full); the text chip has a plain arrow | XpKit | M6.6 | done (M6.6), drawn in `Controls/XpKit.cs` |

Rune category colours (from ForgeIlluminated): Damage red, Status cyan, Movement and Healing green, Multi gold, Usage ember,
Defense cyan. Status icon colours: from the StatusIcons table (copy in M1.6).

## Raster art (none exists; placeholders until M5.7)

| Id | Asset | Used by | Step | State |
|---|---|---|---|---|
| R1 | Placeholder bust on the class colour (one vector bust, nine colours) | rail, hero sheet, hero joins | M1.5 | placeholder |
| R2 | Creature portrait placeholder | creature card, gate boss | M1.10 | placeholder |
| R3 | Hero portraits per class (and race?) | rail, sheet, joins, menu | M5.7 | needed |
| R4 | Creature tokens and portraits per creature | grid, cards | M5.7 | needed |
| R5 | Boss portraits (level and final bosses) | gate boss, cards | M5.7 | needed |
| R6 | Power icons | power cards, turn bar | M5.7 | needed |
| R7 | Room-type art | dungeon map, room panel | M5.7 | needed |
| R8 | Backgrounds: main menu, world map, town | those screens | M5.7 | needed |
| R9 | Asset manifest (key → file, size, hash) and generic fallback token | client asset cache | M5.7 | needed |


Font files live in `assets/fonts/` (the official family the user downloaded from Google Fonts) and are embedded as Avalonia resources.

M1.11: only the rules-backed room icons are drawn (stairs up, easy fight = guard post, normal = barracks, hard = elite lair, boss); I24 and I32 stay deferred (D8). Check, party marker and door shapes are geometry.
