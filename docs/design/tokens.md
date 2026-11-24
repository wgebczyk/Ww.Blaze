# Parchment design tokens

Read from the claude.ai Design canvas "Blaze — Parchment kit" (canvas version 1795463123-26e5, 2026-11-23), boards **Foundations**,
**Frames**, **Controls** and the kit stylesheet. This replaces the earlier "Illuminated" tokens (dark panels, gold lines). Per decision D10
the boards stay on the canvas; only the tokens are written here. Text, names and numbers on the canvas are placeholder content.

Theme resources live in `src/Ww.Blaze.Client.Avalonia/Theme/BlazeTheme.axaml` as `Bz<Name>Color` / `Bz<Name>Brush`.

| Group | Name | Value | Use |
|---|---|---|---|
| Paper | Paper / PaperDeep / PaperFaded | #efe3c6 / #e4d3ab / #ddd3bd | panels and cards / tooltips and raised rows / locked |
| Ink | Ink / InkSoft / InkFaint | #2b2118 / #5a4a38 / #8a7b63 | text, rules, primary / voice and captions / disabled |
| Pigments | Rubric, Gilt, GiltInk, Lapis, Verdigris, Umber, Violet | #9e2a1f, #a8801f, #7a5c12, #2f4a7a, #3f6b4e, #8a4a12, #5b3f7a | danger and enemy / current (lines only) / gilt as text / reach and mind / health and ally / encounter / dazed |
| Table | Table, TableLine, TableText, TableMuted, TableTitle, GiltBright | #1b1512, #4a3d2c, #e9dcc0, #b9a67e, #f3e6c4, #e2b857 | screen ground, chrome, text on the table, game mark |

Rules: text on paper is Ink or a pigment, never Gilt (use GiltInk). Colour never carries meaning alone. The only glow is the gilt
"current" glow. Level 1 inside 2 inside 3 is fine, a level never sits inside itself; frames in one layout are 16 px apart.

**Type:** Alegreya SC 700 for titles (30/34), headings (23/27), frame titles (21/24) and kit headings (15, +.08 em, rubric); Alegreya for
body (16/22), voice (italic 15/20, ink soft), tip (15/20), detail (14/19), status (italic 13/18), caption (700, 11, caps, +.11 em), numbers
(700, lining tabular). Embedded as the static files `Alegreya-Regular`, `-Bold`, `-Italic` and `-BoldItalic` (OFL). The variable font is not used: Skia drew some glyphs (m, i, n, fi) too light at bold weights.

**Frames:** Level 1 is a 1 px rule at 55 % ink, square, padding 8 × 12 (Current 1.5 px gilt and glow, Locked dashed). Level 2 is a 1 px rule,
a 3 px gap where the table shows through, an inner rule, 14 px fleurons on the corners, padding 16 × 18. Level 3 is three rules, 18 px fleurons,
a 120 × 22 top ornament with a rubric dot and a bottom diamond, drop shadow. State recolours rules and fleurons only.

**Controls:** buttons are square, Alegreya SC 17 (small 15), 42 px (small 34); primary is an ink slab with a double rule, secondary a 1.5 px
ink outline, danger rubric, ghost an underlined word, disabled a dashed outline. Bars are 12 px (thin 7), 1 px ink box, hatched fill, ticks at
25 / 50 / 75 %. Chips are italic 14 with a rule underneath. Wounds and runes are diamonds.
