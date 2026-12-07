# Blaze design canvas review — "Blaze combat, edge HUD directions"

Reviewer stance: senior UI designer. Source: the Claude Design canvas (22 artboards on 5 pages). I rendered every artboard and read its source. 2026-12-07.

Severity: **P1** = misleads the player or blocks the decision the board is for · **P2** = inconsistency a player will notice · **P3** = polish / copy.

Render caveat: web fonts (Alegreya / Alegreya SC) did not load in my check, so type metrics may differ slightly from yours. Nothing below depends on that.

---

## 0. Headline findings

1. **"Level" means three things.** The dungeon floor ("Level 5 of 5", "Enter level 5"), the hero level ("Wizard · 10") and the dungeon's level range ("Cinder Vault · levels 6 to 10") all use the same word, often on the same screen. The world map says Cinder Vault is "levels 6 to 10" and, just below, "Level 5 is next". Rename one of them: *Floor* (or *Depth*) for dungeon floors, *Level* for heroes, and "for heroes 6–10" on the map. **P1**
2. **The same game state shows different numbers on different boards.** Rooms on Cinder Vault level 5: 9 (Try 1, B), 6 (Try 2 header), 10 (Try 3 panel). Kess's Wounds: 0 in combat, 2 on the world map and in town. Loot does not drop after the town visit fee (see §3). Kess is level 10, 6 or 8 depending on the board. Isolde's bar holds 2, 3 or 5 powers. Reviewers will judge the layouts on numbers that disagree. Pick one save state and use it on every board. **P1**
3. **Designer notes have leaked into in-game copy.** "as today" (Level result footer, Level up footer), "Kept from the combat boards; adds Push" (Mage power list), "[Short scene… Not written yet.]", "[AMOUNT]", and whole paragraphs that explain the mechanic rather than the choice. Keep notes in canvas stickies. Keep UI strings to what the player needs. **P1**
4. **Every board explains itself 2–4 times.** A hint in the header banner, a legend in the side panel, a paragraph of rules, a footnote, and a tooltip all say the same thing (details in §5). Cut to one place, close to the control. **P2**
5. **Try 1 and Try 2 name and draw the same things differently**: Cinder Acolyte vs Ash Acolyte; portraits vs letter tokens; "Space" vs "Space ends the turn"; "Empty" slots vs "Encounter used". That is fine between explorations. It is not fine *within* Try 2, Try 3 and Try 5, which share a kit (see §2). **P2**

---

## 1. Try 1 · Illuminated (A, A2, B, C)

**Turn tracker**
- Round is shown three times: the "ROUND 2" medallion, the "Round 3" divider at the end of the tracker, and the "Round 2" divider in the log. Keep the medallion plus the divider. In the log, keep the round only as a section rule. P3
- Heroes are faces in the tracker and the party rail but letters (I, K, B, O) on the map. Enemies are letters (Br, Ac) in the tracker and red letter tokens on the map. One identity system should carry across tracker, rail and map. Try 2's letter medallions do this better. P2
- Only the current actor is named under the tracker. The others have no names, and the faces are generic silhouettes, so the order can't be read without hovering. P2

**Party rail**
- Red diamonds next to Brann and Kess have no legend. In Try 3 they turn out to be Wounds, but C shows the same slots as text statuses ("Weakened", "Slowed · Marked"). The same glyph appears to mean status in one place and Wounds in another. P1
- A shows no HP number in the rail, only a 3 px bar. C shows "49/68". HP is the one number a tactics player scans the rail for. P2

**Action bar**
- Action chips read "Move 7" (A) but "Move 4 left" (A2). The map tooltip reads "Move 4 of 7". Use one format, e.g. "Move 4/7". P2
- The hint "Click the floor to move · pick a power to attack" stays visible during targeting, where it is wrong. Hide it while a power is held. P2
- Power slots: A has 5 + Surge, C has 6 + Surge + Keen Aim. Three "Empty" labels are noise: show empty slots as quiet outlines with no label. P2
- "Withering …" is truncated in every Try 1 bar. Either widen the label to two lines or use the short name from the power list. P3
- The basic-attack glyph in the bar is the generic sword. Per the icon grammar (Try 4), Isolde's basic attack is **Force Dart** (arrow with spark) and the label should be its name. P2
- The Keen Aim race aura is an underlined text link in A, a teal rounded-square slot in C, and missing in B. Try 4 defines race auras as **hexagons that never sit in the bar**. P2

**Combat log**
- The header says "hover a row for dice", but every row already shows the dice line. Either collapse rows to one line and reveal dice on hover, or drop the hint. P2
- A large empty area above the rows ("Round 1 · 9 rows above"), especially in C, where about 200 px of a docked panel is blank. Anchor the rows to the top, or show more history. P3
- Result colour: "saved, Dazed ends" is orange in A and teal in C. Pick one meaning per colour (e.g. teal = good for the party, orange/red = bad). P3

**Targeting (A2)**
- The tooltip says **75 %** and "vs Fortitude 22 · needs 10+". A d20 needing 10+ is 55 %. Either the % or the threshold is wrong, or a hidden modifier is missing from the tooltip. Players will catch this. P1
- The tooltip stacks name, %, HP bar, damage, status, defence and threshold in 3 lines at about 10 px. Lead with % and effect. Put the maths on hover or Alt. P3

**Level view (B)**
- The boss door is described three ways: "Boss door after 6", "Opens after 6 rooms · 4 cleared" and "Rooms cleared 4 of 9". Show one progress element (Try 2's ◆◆◆◆◇◇ is the clearest). P2
- "Loot so far [AMOUNT]": a placeholder in a near-final board. P3
- Control help ("Scroll to zoom · drag to pan · double-click…") sits inside the stats card. Move it to a first-time hint, or next to the zoom buttons. P3
- Collisions: the party rail sits on top of the "Guard post" and "Entry hall" labels. The collapsed log chip covers the boss-door label. "Unexplored" and "Cleared" labels are half-hidden under the action bar. P2

**Docked (C)**
- The HP orb repeats Isolde's 41/55, which is already in the party panel. The surge orb repeats "Surge 14" from the slot. Their captions ("Isolde", "Pool") are clipped by the bottom of the frame. P2
- "Level 10" in the party header and "· 10" on every card say the same thing. P3
- The current-actor label "Isolde" under the tracker overlaps the panel border. P3

## 2. Try 2 · Parchment (Room, Targeting, Level map, Tiles)

- **Unlabelled diamonds ◇◇◇** next to every name (rail, hero card, Temple). They are Wounds, but nothing on the combat boards says so. Add a tooltip, a legend, or a cracked-heart icon. P1
- **Kess has 0 Wounds here but 2 on the world map before entering this level.** That is a state inconsistency (see §0.2). P2
- Slot 4 reads "Encounter used", which hides *which* power was spent. Keep the power's name and show the faded frame (as Try 4 specifies: "Withering Wave (used)"). P2
- In Targeting, Withering Wave is slot 3 (live) while slot 4 is a spent encounter with a generic asterisk glyph that matches no power in the Mage list. P3
- The hero card says "Wizard · Level 10 · her turn". The rail says "Wizard · her turn" and the rail header says "4 heroes · level 10". Choose one place for level. P3
- Surge reads "14 left" (bar), "14 of 20 left" (level map), "14" (Try 1) and "14 surges" (Try 1 C). P3
- **The log explains itself twice**: "hover a row · hold for steps" at the top and "Newest at the bottom · scroll up for earlier rounds" at the bottom. The bottom detail card repeats the last row in full without showing it is the selected one. Mark the selected row, or anchor the card to it. P2
- The log is about 60 % empty space above Round 1. P3
- Every rubble tile prints "x2". In a room with 15 rubble tiles that is 15 labels. The brown tint already encodes difficult terrain, so show the cost on hover or in the move preview only. P2
- Tooltip copy: "right-click cancels" (Try 2) vs "Right-click to cancel" (Try 1). P3
- The targeting tooltip drops the HP bar and "needs 10+" that Try 1 had. The format should be the same across explorations if they are going to be compared. P3

**Level map**
- The header banner holds the title, boss-door progress *and* a control tutorial ("Click a tile next to you, or press W A S D. Scroll to zoom into a room."). Move controls out of the banner. P2
- "Boss door ◆◆◆◆◇◇ 4 of 6 rooms" (banner) vs "door after 6 rooms" (legend) vs "Boss door opens after 6 rooms" (Try 3) vs "after 6 / 4 of 9" (Try 1). P2
- The room labels already say "Guard post · easy fight · cleared", and the panel's Room types legend repeats "Guard post / easy fight". Drop "easy fight" from the map labels, or drop the legend. P3
- "Stairs up — start; leave and keep half the loot" (legend) duplicates the footer "Leave now and keep half the loot: 42 of 85". P3
- The top Guard post is cut off under the header banner. P3
- The party sits in a corridor as four 10 px letter tokens, which are hard to find. A single party marker would read better at this zoom. P3

**Tiles board**: clean, and an internal reference, so no player-facing issues. One note: the "x2" glyph sits on top of the rubble art in Scatter and Fallen block.

## 3. Try 3 · World and town

**World map**
- "Cinder Vault · levels 6 to 10 · 4 cleared" plus "Level 5 is next": this is the level collision from §0.1. P1
- **Ember Throne is "levels 25 to 30", but the hero cap is 25** (Orm "Max level 25" in Try 5). P1
- "Wounds 3" sits in the banner and again in the red note "3 Wounds in the party". P3
- The banner holds a legend ("Bright road: open; faint trail: opens when the boss before it falls"). Put it on the map, as a small key in the corner by the compass. P3
- The right panel has a 6-line rules paragraph ("Clear 6 rooms… Essence follows the same rule.") plus a 3-line fee footnote. That is the tutorial, not the panel. Keep the four key–value rows and one line. P2

**Town · Temple**
- **Loot is still 1,186 after paying the 54 visit fee.** "Visit fee paid 54" is in the banner, yet "Cure all 54 → leaves 1,132" assumes the fee was not taken. P1
- "Visit fee paid 54" appears in the banner *and* the panel, with an explanation paragraph under it. P3
- The rules text ("A Wound is 10 per cent of base HP; a hero holds up to 3 and can gain one per fight.") belongs in a tooltip on the diamonds, which would also fix the §2 legend problem. P2
- The party rail on the left duplicates the Temple list on the right (the same heroes, the same Wounds). On this screen the rail adds nothing. P3
- The title repeats: "Town · Temple" header, then "Temple" again with its own icon. P3

**Town · Forge dialog**
- The subtitle says "Forge, move and break runes", but the dialog can't move runes ("Move a rune to a power on the hero sheet"). P2
- "Stash" is listed under *Places in town* but is not a building on the map. P2
- Rune wording drifts between list, stash and detail: "Slowed · Speed halved" vs "Slowed · Status, halves speed". "Ongoing 10, save ends" vs "Ongoing damage 10 every turn until the target saves". P3
- The price formula paragraph ("Price is a weight times the essence of a fair fight… tier III weight times 41") is designer maths. The player needs *Price · You have · After*, which is already there. P2
- "The power hits 6 less and attacks at +2" is hard to parse. Try "−6 damage, +2 to hit". P3
- The forge list is cut mid-row ("Heal II") with a thin scrollbar. Add a fade or a "More ▾" cue. P3
- The CTA "Forge Ongoing II, 36 essence" repeats the price shown above it. "Forge · 36" is enough. P3

## 4. Try 4 · Power icons

- The grammar (frame = how often, glyph = what, badge = adds) is strong. Execution issues:
- **The basic-attack and at-will frames are hard to tell apart at bar size.** A thin frame plus softer ink vs an ink frame differs by about 1 px. At 58 px the only reliable cue is the badge. Give at-will a distinct corner or notch. P2
- **Glyphs are reused inside one class**: Sword Strike, Marking Strike and Crippling Blow (an L20 encounter) share the sword. Dagger Strike, Hamstring Cut, Bleeding Strike and Vanishing Strike are the same dagger. Rapier Strike and Inspiring Strike are identical. At-wills sharing the basic glyph is by design, but encounters should have their own glyph. P2
- Thunderclap and Withering Wave carry "Kept from the combat boards; adds …" in the data line. That is a design note. P3
- The "Passive · never in the bar" rule is broken by Docked (C), which puts Keen Aim in the bar. Settle the rule. P2
- The race-aura hexagons (gilt for ally, red for enemy) are not used on any combat board yet. Isolde's Keen Aim should appear as a hexagon on her card. P3
- Badge colours: Status purple and Movement navy are close in lightness. At 14 px badge size they may only be distinguishable by hue. Check them at 1× and in a colour-vision simulator. P2

## 5. Try 5 · XP and levels

**Terminology & numbers**
- "Reduced XP" is the same label for *too strong* and *too weak*; only a 10 px arrow differs. Consider "XP ↓ · too strong" / "XP ↓ · too weak", or say it in the chip. P2
- **The kit says the full-rate state shows a "Full XP" chip; the Hero sheet says the row reads "full rate" in plain text so the chip only appears as a warning.** These are two specs for one component. P2
- **Orm is at "Max level · no further XP" and also shows a "Reduced XP" chip.** That is contradictory. A capped hero should show no rate chip. P2
- XpRoom detail: "4 heroes share the XP", "SHARE Isolde, Kess, Orm +12 each", "CUT Brann +5". The kill row says "+12 XP each", which isn't true for Brann. In the kit, the summary reads "Brann 12 (about 40 %)", which is a third reading. Use "+12 XP · Brann +5". P2
- The kill row is for a **Cinder Rat** that is not on the map or in the turn order. P3
- "40 %" (with a space, Try 5) vs "75%" (Try 1/2). Pick one style. P3
- The Recruit board says "recruits match the party", but Aria joins at 6 while the party is 10–11. P1 if the rule is real, P3 if the copy is wrong.
- Isolde is "Elf Wizard" on the Hero sheet but "Wizard" everywhere else. Kess is Scout 10, 8 or 6 depending on the board (§0.2).

**Hero sheet board**
- **Contrast failure**: the board title "Hero sheet · XP block", the subtitle, "HOVER ON THE CHIP" and the footnote are gilt or tan on tan, roughly 1.5:1. They are unreadable. P1 (annotation text, but it is on the artboard)
- The cards have fixed heights, so the top three cards are half empty. Let them hug their content, or align their content to the bottom. P3
- Aria's monogram is rubric red, which is the *enemy* colour everywhere else (tokens, log, chips). Give heroes a non-red palette. P2

**Level result**
- The column header "XP · THE HATCHED PART IS THIS LEVEL" is an instruction inside a header. Use a legend swatch. P3
- The footer paragraph ("A hero who drops or flees… the button reads Next level and the screen goes on as today.") is a designer note. P1 (see §0.3)
- The "EARNED" header doesn't align over the Kills / Level bonus columns. P3
- Orm's "dropped in the boss fight" wraps to two red italic lines under the Wound diamonds. Shorten it to "Dropped" or move it to the Earned column. P3

**Level up**
- The attribute subtitles are jargon: "second of the Mage pair", "off pair". A player doesn't know what a pair is. Try "Secondary for Cleric" / "Not used by Cleric". P2
- Tab formats differ: "Level 1 → 6", "Level 11" (no from-level), "Level 8 → 10". P3
- The footer "+5 steps in fives for a big budget; … past 20 a number takes over. Free undo until the next room, as today." is a spec note. P1 (§0.3)
- The tabs say "3 heroes waiting", but the previous screen's button says "Level up 2 heroes". Fine if Aria is added in between, but the flow isn't shown. P3

**Recruit**
- The scene placeholder and art placeholder are fine for a wireframe. But the board sits on a page of polished boards, so mark it as a wireframe in its title. P3

## 6. Cross-cutting system issues

| Topic | What drifts | Recommendation |
|---|---|---|
| Wounds glyph | ◆◇◇ unlabelled; elsewhere status diamonds | One icon (cracked heart) and a tooltip everywhere |
| Level vs floor | 3 meanings | Floor / Hero level / "for heroes 6–10" |
| Boss-door progress | 4 phrasings, 3 totals | ◆◆◆◆◇◇ + "4/6" only |
| Surge | 4 phrasings | "Surge 14/20" |
| Move | "Move 7", "Move 4 left", "Move 4 of 7" | "Move 4/7" |
| % format | "75%" vs "40 %" | No space |
| Enemy names | Cinder vs Ash Acolyte, Cinder Rat | One bestiary |
| Hotkey hints | "Space", "Space ends the turn", W A S D in banner | One keybind style (key caps), only on hover or in settings |
| Red | Enemy, danger, Wounds, *and* a hero monogram | Reserve rubric for enemy/danger |
| Instruction text | Banners, headers, footers, log, panels | One hint line per screen, hidden after first use |
| Annotation vs UI | Notes on the artboards | Move to canvas stickies |

**Accessibility**: real `<button>`s are used throughout, which is good. Issues:
- The smallest text is 8–10 px (LevelView, XpKit, Try 1 tooltips).
- Try 1 relies on 3 px HP bars.
- The XP Hero-sheet annotations fail contrast.
- On the dark Try 1 boards, check the grey italic hint text ("hover a row for dice", "Space") against 4.5:1.

## 7. Verbosity: suggested cuts (examples)

| Where | Now | Suggest |
|---|---|---|
| World panel | 6-line rules paragraph + 3-line fee note | Key–value rows only; "Fees & Wounds ⓘ" tooltip |
| Temple | Rule sentence + fee footnote | Tooltip on the Wound diamonds |
| Forge detail | Price formula paragraph | Delete |
| Level map banner | Title + progress + controls | Title + progress |
| Level result footer | 2 sentences of rules | Delete |
| Level up footer | Spec note | Delete |
| Log header + footer | Two hints | One, shown until first hover |
| Targeting prompt | "Aim with the mouse, turn with Q and E. 1 target in the area, 1 hidden." | "Q / E to turn · 1 target, 1 hidden" |

---

## 8. Cross-check with the independent review ([ui-review-2026-12-07.md](ui-review-2026-12-07.md))

I wrote sections 0–7 before reading that review. Its scope is the **live Avalonia client** (headless renders, code). This one covers the **design canvas**. Where both point at the same thing, the problem is in the design language itself, not only in one implementation.

### 8.1 Found independently in both (high confidence: fix in the kit/spec, not per screen)

| Topic | This review | Client review |
|---|---|---|
| Rule paragraphs always on screen | §3 World, Temple, Forge; §7 | §3 V6, V12, V14 |
| Leave-the-level rule repeated | §2 Level map | V7 |
| Room legend + control hint always shown | §2 Level map | V8 |
| Log hints at top and bottom | §2 | V9 |
| Hit chance said several times / format | §1 A2 | V10 |
| Diamond means too many things; Wounds unlabelled | §2, §6 | N5 (+ open question) |
| Dungeon "level" vs progress phrasing | §0.1 | V2 |
| Hero identity: portrait vs letter, title/subtitle drift | §1 Turn tracker, §5 (Elf Wizard) | H1, H2 |
| Colour carries meaning (red) | §6 Red, §5 Aria monogram | N6 |
| Truncated power names | §1 "Withering …" | L1 |
| Empty frames / dead space | §1 log, §5 Hero sheet cards | L6 |
| Counts phrased many ways | §6 table (Surge, Move, boss door) | N2 |

Both reviews reach the same conclusion: **the Wound diamond should become its own glyph** (my suggestion is a cracked heart). That answers the client review's open question.

### 8.2 Client findings that also hold on the canvas (added after reading)

- **Shell ownership (S1/S2).** The canvas is already split: Try 1 uses a top bar; Try 2, 3 and 5 put brand, Menu and location in a right panel; the XP Result, Level up and Recruit boards have neither. Settle the shell on the canvas first so the client has one target. Try 2/3's right-panel shell is the most complete candidate, as it already carries Loot/Essence on the world and town.
- **Dismiss labels (C1).** Canvas: Cancel (target), Go back (level map), Close (forge), Back to the map (result), Later, from the hero sheet (recruit), Leave town / Leave level. Same rule: Cancel to abandon, Later to defer, Leave for navigation.
- **Disabled drawn several ways (N8).** Canvas: greyed "Minor", dashed "Encounter used" tile, dashed "−" stepper (Level up), dashed lock frame (world). Same fix: one disabled style, plus one *spent* style.
- **Steppers (C2).** Canvas Level up uses "− +1 +5" with +5 enabled while 7 points are left. That matches the client issue, so both carry the same spec gap.
- **Hero subtitle format (H2).** Adopt "Race Class · level N" on the canvas too. Today it is "Wizard · 10", "Wizard · Level 10 · her turn", "Elf Wizard, level 10", "Duelist · level 11".

### 8.3 Canvas-only findings to watch for in the client

- **Level / floor / level-range collision** and **Ember Throne 25–30 vs cap 25** (§0.1, §3). The client review's V2 ("level 5 of 5" next to "Level 10 is next") is the same bug showing through.
- **Loot not reduced by the visit fee** (§3 Temple). Check the client's temple flow.
- **Hit % vs "needs 10+" maths** (§1 A2). Check the client's hit-chance formula against the shown threshold.
- **Two specs for the XP rate chip** (Full XP chip vs "full rate" text) and the **"Reduced XP" chip on a max-level hero** (§5). Decide before the client implements the XP block.
- **Designer notes in UI copy** ("as today", "Kept from the combat boards"). The client review found the code-side twin: dev leaks such as "Sandbox", enum names and "Generic L" (§4 there).

### 8.4 Where the two reviews differ

- The client review proposes "75 / 75" for HP. The canvas uses "41/55" (Try 1) and "41 / 55" (Try 2). Fine. I'd follow the client proposal and also apply it to counts ("Move 4 / 7", "Surge 14 / 20") so one fraction style covers everything.
- The client review keeps "Wound" capitalised as a term. This review doesn't object. The canvas also capitalises it consistently.
- Not in the client review: icon-glyph reuse inside a class, and badge hue closeness (§4). They may already be in `PowerIconData.cs` if it was built from the canvas, so check it before the glyphs are copied into code.
