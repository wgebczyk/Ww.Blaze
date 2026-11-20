# Illuminated design tokens

Read from the claude.ai Design canvas "Blaze UI" (https://claude.ai/artifact/NUWvtUb2bNXKqojT2XfqTe), version
**1795201558-2a89**, on 2026-11-20 (step M1.2). Boards: `DSUsage` (colour, levels, frame states), `DSFrames` (geometry),
`DSKit` (buttons, chips, type). Per decision D10 nothing else from the canvas is copied into the repo. Names, text and numbers
shown on the boards are made up; only the look is taken. If the canvas version differs, re-read the three boards and update this file.

## Colours (13 named on `DSUsage`)

| Token | Hex | Use |
|---|---|---|
| Ground | `#14110f` | page |
| Panel | `#1c1815` | panels |
| Raised | `#242019` | rows, tooltip fill |
| Line | `#4a4136` | quiet edges |
| GoldLine | `#8a6d2f` | inner filet |
| Gold | `#e2b857` | frame, accents |
| Ember | `#e8833a` | primary, current, titles of sections |
| Cyan | `#5fb8cf` | sockets, mind |
| Green | `#7fc9a0` | health, ally |
| Red | `#e0604f` | danger, wounds |
| Text | `#efe6d6` | body |
| Parchment | `#f3e6c4` | titles |
| Muted | `#c9b88f` | voice, captions |

Other values used on the boards (not in the 13): `#b3a690` secondary text, `#8f8372` dim labels, `#7a6f5f` tooltip border and
empty pips, `#6f6556` disabled text, `#3a332a` hairline and locked inner line, `#120f0c` frame gap fill, `#171310` locked
fill, `#8a3a30` danger inner line, `#2b2113` secondary button fill, `#2e1512` danger button fill, `#f0a79a` danger text,
`#f2c48f` encounter chip text, `#e9d9b0` status text. Primary button gradient `#f2a15a` → `#c9601f` (top to bottom), text `#14110f`.
Panel fill (inside frames): radial gradient at 30 % 0 %, 120 % × 90 %: `#33291d`, `#1d1712` at 60 %, `#15110d`.

## Type

| Style | Font | Size / line | Weight | Colour |
|---|---|---|---|---|
| Title | Alegreya SC | 30 / 34 | 700 | Parchment |
| Heading | Alegreya SC | 23 / 27 | 700 | Parchment (section titles Ember) |
| Frame title | Alegreya SC | 21 / 24 | 700 | Parchment |
| Kit heading | Alegreya SC | 18, letter-spacing .04 em | 700 | Ember |
| Button | Alegreya SC | 17 (small 15), letter-spacing .04 em | 700 | per button |
| Body | Alegreya Sans | 16 / 22 | 400 | Text |
| Voice | Alegreya Sans italic | 15 (14 in chips) | 400 | Muted |
| Tip | Alegreya Sans | 15 / 20; details 14 / 19 | 400 | Text; details `#b3a690` |
| Status | Alegreya Sans italic | 13 / 20 | 400 | `#e9d9b0` |
| Caption | Alegreya Sans | 12, caps, letter-spacing .08 em | 700 | Muted (state labels `#8f8372`, weight 400) |

Fonts to embed: Alegreya SC 500, 700; Alegreya Sans 400, 500, 700 (plus italic, see assets.md).

## Frames (`DSFrames`)

Built from nested shapes with circular scooped corners (CSS radial-gradient masks); drawn as geometry in Avalonia.

| Level | Layers, outside in (padding, line colour, corner radius) | Content padding | Extras |
|---|---|---|---|
| 1 Line | 1 px Gold-line `#8a6d2f`, r 9; fill panel gradient r 8 | 8 × 12 | none |
| 2 Filet | 1 px Gold, r 14; 3 px gap `#120f0c`, r 13; 1 px GoldLine, r 10; fill r 9 | 10 × 18 | 7 px diamonds in the four corners, 2 px inset (10 px diamond, 4 px inset at L3) |
| 3 Grand | 1 px Gold r 22; 3 px gap r 21; 1 px GoldLine r 18; 3 px gap r 17; 1 px GoldLine r 14; fill r 13 | 20 × 26 | 10 px corner diamonds; top ornament 96 × 16 centred, 8 px above the edge; 7 px diamond at the bottom centre, 3 px below the edge |

Top ornament (96 × 16): `#120f0c` rect (x 6, y 2, 84 × 12), lines `M10 8 H38 M58 8 H86` in Gold 1 px, centre diamond
`M48 1 L55 8 L48 15 L41 8 Z`, side diamonds at x 33 and 63 (6 × 6 around y 8). Corner diamond path `M3.5 0 L7 3.5 L3.5 7 L0 3.5 Z`.

States change only line and diamond colours:

| State | Outer line (and diamonds) | Inner lines | Fill | Extra |
|---|---|---|---|---|
| Normal | Gold (L1: GoldLine) | GoldLine | gradient | none |
| Current | Ember `#e8833a` | GoldLine (L1: none) | gradient | glow, drop-shadow 0 0 7 px Ember at 50 % |
| Locked | Line `#4a4136` | `#3a332a` | flat `#171310` | none |
| Danger | Red `#e0604f` | `#8a3a30` | gradient | none |

Where each level is used (`DSUsage`): L1 tooltips, rows, steppers, inputs, log rows. L2 hero tile, creature and power cards,
turn bar tokens, world node, town tile, side panels. L3 dialogs, results, level up, hero joins, main menu, prologue,
epilogue, final boss card (Danger). Level 1 in 2 in 3 is fine, never a level inside itself.

## Kit measures (`DSKit`)

- **Button:** height 42 (small 34), padding 0 × 22, cut corner 8 px inside a 1 px outline cut 9 px; text Alegreya SC 700.
  Primary: gradient fill, dark text. Secondary: fill `#2b2113`, text Parchment. Danger: fill `#2e1512`, text `#f0a79a`.
  Disabled: fill Panel, text `#6f6556`.
- **Chip:** text only, italic 14 / 20, padding 1 × 4, colour by meaning (encounter `#f2c48f`, ally Green, enemy `#f0a79a`,
  neutral Muted).
- **Status:** icon 15 px (24 px grid, 2 px stroke, round caps) + italic 13 text, 1 px underline in the status colour (Slowed: Cyan).
- **Tooltip:** fill Raised, border `#7a6f5f`, radius 8, padding 10 × 12, shadow 0 12 32 rgba(0,0,0,.55); tip after 0.15 s,
  2 px Ember wait bar, details after 2.5 s.
- **Divider:** 240 × 16, 1 px Gold at 70 % with a centre diamond and two side diamonds.
- **Stepper row:** Level 1 frame, padding 6 × 12, label Muted, value bold.
