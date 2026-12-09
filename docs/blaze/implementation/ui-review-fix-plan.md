# Blaze: UI review fix plan (milestone M7)

Status: **draft**, written 2026-12-08. Part of [plan.md](plan.md) (milestone **M7**). It follows the same working rules (plan.md 0):
one step per session, the status is set in the table below (a finished step gets `[x]` in the Done column), problems go to [problems.md](problems.md), questions go to
[decisions.md](decisions.md) and assets go to [assets.md](assets.md).

Sources:

- **Design (target):** the claude.ai Design canvas **"Blaze - Iso Parchment"**,
  https://claude.ai/artifact/L9AYQ8mKehHytw3oZSKR4v#page-d2985ff9c88f. It holds every current page: the kit, screens, XP and
  power icons, already updated with the review fixes. Older canvases ("Blaze UI", the Parchment kit, the XP boards, the edge HUD
  canvas) are **superseded**. Pages there are marked SUPERSEDED. Read the canvas in each session (D10) and record its version
  id in the step's status cell.
- **Findings:**
  - [../../design/ui-review-2026-12-07.md](../../design/ui-review-2026-12-07.md) is the client review. Its ids are S, H, N, C, L, V and K, plus section 4 for dev leaks.
  - [../../design/ui-review-canvas-2026-12-07.md](../../design/ui-review-canvas-2026-12-07.md) is the canvas review. Its section 8 cross-checks the two reviews.
- **Decisions:** D24 (below and in decisions.md).

**The canvas text and numbers are still placeholders.** Place ranges ("heroes 6–10"), prices, names and counts come from rules
and content, never from the boards. Take only layout, wording patterns, glyphs and states from the design.

## D24. Answers that shape this plan (2026-12-08)

- **Shell:** dungeon and combat get no top bar. Their right panel's head holds the brand, Menu, the place, and this floor's
  Loot and Essence. Every other screen keeps the top bar and the left party rail.
- **Naming:** a dungeon level is a **Floor**. Use "Floor N of 5", "Enter floor 5", "Leave floor", "Floor bonus" and "XP this
  floor". **Level** means hero level only. Places read "for heroes 6–10". The respec attribute "floor" becomes **minimum**.
- **Wound glyph:** a cracked heart pip, filled when the hero has the wound and empty when not, with a tooltip. Diamonds never
  mean wounds; they stay for sockets and runes.

## Steps

| Done | Step | Title | Findings | Status |
|---|---|---|---|---|
| [x] | M7.1 | Shared hero view: class from data, one tint list, identity line | H1–H4, K5 | done 2026-12-08 (check in the running app pending) |
| [x] | M7.2 | Words: Floor/level, dismiss labels, dev leaks, glossary into UiStrings | §2.3, C1, §4, K1 (part) | done 2026-12-08 (check in the running app pending) |
| [x] | M7.3 | Shell: right-panel head in dungeon and combat, Menu fixed, rail footer | S1–S8 | done 2026-12-08 (check in the running app pending) |
| [x] | M7.4 | Kit states: wound pip, Disabled vs Spent, one stepper, deltas, counts | N1, N2, N4–N8, C2 | done 2026-12-08 (check in the running app pending) |
| [x] | M7.5 | Kit chrome: themed ScrollBar, one tab style, initiative legend, zoom place | C3–C7 | done 2026-12-09 (check in the running app pending) |
| [x] | M7.6 | Power icons: encounter glyphs, at-will notch, Movement badge colour | canvas 4 | done 2026-12-09 (check in the running app pending) |
| [x] | M7.7 | XP display: rate chip rules, kill row, town loot after fee | canvas 5, V15, V18 | done 2026-12-09 (check in the running app pending) |
| [x] | M7.8 | Text cuts, screen by screen (rules to tips, duplicates gone) | V1–V20 | done 2026-12-09 (check in the running app pending) |
| [x] | M7.9 | Layout defects: truncation, overflow, overlaps, frame sizes | L1–L7, N3 | done 2026-12-09 (check in the running app pending) |
| [x] | M7.10 | Tokens: type scale, colours out of controls, padding | K2–K4 | done 2026-12-09 (check in the running app pending) |
| [x] | M7.11 | Check against the canvas, render tests, user play-through | all | done 2026-12-09: the user accepted M7 |

Order: M7.1 and M7.2 come first because they remove the copies that the later steps would otherwise fix five times. M7.3 then
changes the frame every screen sits in. M7.4–M7.7 are kit work: each fixes a control once and the screens follow. M7.8 and M7.9
go screen by screen. M7.10 is a sweep, done last so it does not fight the earlier steps. M7.6 does not depend on anything
before it *(parallel)*.

---

**M7.1 Shared hero view.** Remove `ClassOf(name)`, which splits the display name and falls back to "Hero". It has copies in
`Live/CombatPresenter.cs:568`, `Live/DungeonPresenter.cs:262` and `Live/TownPresenter.cs:167`. Remove the tint list copied in
`CombatPresenter.cs:22`, `DungeonPresenter.cs:18`, `HeroSheetPresenter.cs:14`, `TownPresenter.cs:14` and
`WorldPresenter.cs:144`. Replace both with one `HeroView` helper in `Live/`:
- It takes race, class and level from the snapshot DTOs. Add them to the protocol if a snapshot lacks them.
- It gives the tint from the theme, `BzHeroTint1..6` in `Theme/`. No tint is rubric, because rubric means danger.

The identity pattern everywhere is the name, then "Race Class · level N". The party rail drops the level, because the rail
header has it. Use one avatar form, the monogram tile, for every screen that shows heroes: rail, dungeon, combat, temple rows,
result, prologue, level up and hero joins (H1). **Done when:** a grep finds no `ClassOf` and no tint literal in presenters, and
the render tests show the same identity line on the rail, the hero sheet, the result and level up.

*Built 2026-12-08:*
- **Class and race as data.** `CreatureDefinition` now carries `ClassId` and `RaceId`, which `GenericHero` sets. They are sent on
  `UnitDto` (combat), `HeroStateDto` (dungeon, which also gets `Level`), `HeroWoundsDto` (world) and `TownHeroDto` (town, which
  also gets `Level`). All of these are optional parameters added at the end, so older messages still read.
- **The helper.** `Live/HeroView` has `Tint`, `Kind`, `Identity`, `ShortName` and `Letter`.
- **The colours.** The single list is `Pigments.Heroes`, the dark parchment pigments, not theme resources, because models pass
  colours as hex. `Pigments.For` returns these colours unchanged.
- **Removed copies.** The private tint lists in `LevelUp`, `PrologueScreens` and `Epilogue` are gone too.
- **One avatar.** The monogram tile (`CardUi.HeroLetter`) replaces the silhouette portrait on the rail, the hero sheet, level
  up, hero joins and the epilogue.
- **Level fix.** The dungeon and town rails now show each hero's own level. Before, they showed the dungeon level or the party
  level.
- **Deviation from the canvas.** The rail tile keeps "· level N". Heroes have their own levels since M6, so the rail header's
  single level cannot stand in for them. This is noted in problems.md.
- **Left as they are.** Gallery mock screens (`StoryScreens`, `CreationScreens`, the `BzLevelUp` mock) keep the old portrait.

**M7.2 Words.**
- Floor/level pass over presenters and controls. Places say "for heroes a–b". The "Level N" strings in `Shell.cs:90`,
  `LevelUp.cs:188` and `PrologueScreens.cs:192` stay or change by whether they mean a hero level or a floor.
- Respec "floor" becomes "minimum". `CreateHero.cs:108` is one of these.
- Dismiss labels (C1): **Cancel** abandons a change, **Later** defers, **Leave** navigates, **Pass** declines a reaction. Use
  nothing else: no "Back", "Not now" or "Decide later".
- Dev leaks (review 4): "Back to the sandbox" becomes "Back to the map", "D2" becomes "tier 2", and bracketed placeholders go.
- Glossary: At-will, Armor Class, Wound(s), Loot, Essence, Surge, Floor.
- Every string touched moves to `Text/UiStrings` (K1). A full move of all text is not required in this step.

**Done when:** a grep for "sandbox", "Decide later" and "Not now" in client text finds nothing ("Close sheet" moved to M7.3, gone there), and
"level" in client text refers to heroes only.

*Built 2026-12-08:*
- **Words.** `Text/Words.cs` is the glossary and holds the shared labels. Its texts are `word.*` ids in `UiStrings`, so they
  can be translated. It covers Cancel, Later, Leave and Pass; Floor in all its forms ("Floor 3 of 5", "Enter floor 3",
  "Leave floor", "Floor bonus", "Floor result", "Next floor"); "for heroes a–b"; Back to the map; and minimum.
- **Floor data from the server.**
  - `DungeonSnapshot` now carries `Dungeon`, `Floor` and `Floors`, the floor counted inside its dungeon.
  - `WorldDungeonDto` now carries `HeroFrom` and `HeroTo`, the rounded `Progression.ExpectedLevel` of the dungeon's first
    and last floor. This is the "for heroes 6–10" on the world map.
- **Floor numbers.** Everything the player sees counts floors inside their dungeon: world panel, buttons, replay stepper,
  dungeon breadcrumb and map, result, gate warning, XP lines, the tooltip on the town entry and the prologue. The prologue
  uses its own 5.
- **Breadcrumbs.** The dungeon breadcrumb is "Dungeon / Floor k of n". The combat breadcrumb is "Dungeon / Floor k of n /
  Fight", or "Fight" outside a dungeon. Neither says "Sandbox" any more.
- **Rail header.** The dungeon and world rail headers show the highest hero level, never the floor (P58).
- **Dismiss labels.**
  - Cancel: the temple dialog, new hero (was "Back"), targeting, the XP spend.
  - Later: quest (was "Not now"), level up (was "Decide later"), hero joins (was "Later, from the hero sheet").
  - Pass: the reaction prompt.
  - Back to the map: the epilogue and the result.
- **Refusal text.** "Not now." in refusal messages became "That is not possible right now."
- **Dev leaks removed.** Weapon "tier D2" is now "tier 2". The prologue story's bracketed placeholder is gone; the frame keeps
  its "Placeholder" stamp. In the sandbox only, the result buttons read "Play again" and "Next floor".
- **Not done here.**
  - "Close sheet" stays until M7.3 moves Close into the sheet.
  - The gallery mock screens (`CreationScreens`, `StoryScreens`, `HeroScreens` mocks, the `MainMenu` sample line) keep their
    canvas sample text.
  - Creature cards keep "AC" as a compact stat label.

**M7.3 Shell.** In `Controls/Shell.cs` (`AppShell`, `BzTopBar`), dungeon and combat run without the top bar.
- `BzDungeonScreen` and `BzCombatScreen` get a panel head: brand, Menu, place ("Floor N of 5" under the dungeon name), and
  Loot and Essence for this floor. The essence icon is the same on the head and the result (N4).
- The floating party card in combat goes, so there is one party panel per screen (S2).
- Menu always stays Menu (S3). An overlay no longer brings its own top bar, so `SetOverlay(..., topBar, onTopBarAction)` loses
  those arguments. The hero sheet closes from a Close button inside its own frame. No board draws that button yet: put it at the
  frame's top right, the same place as the gate boss dialog's dismiss, and note it in problems.md for the designer.
- One meaning for the rail footer per screen kind (S4). The rail shows on level up and on hero joins, and the hero tabs on
  respec select the rail hero instead of a second selection (S5, S6).
- The main menu hides its own Menu link (S7). Breadcrumbs are "Place / Screen" (S8).
- `AppShell.HostHeight` depends on the top bar. Check the 1600 × 900 scaling of both table screens.

**Done when:** the render tests and the running app match the canvas for dungeon, combat, town, hero sheet and level up. Menu
is reachable from every screen.

*Built 2026-12-08 against canvas version 1796765541-8c2b:*
- **Top bar.** Dungeon and combat already had no top bar (immersive since M5.6), and their docks already carried Blaze and
  Menu.
- **Combat dock.** It now names the room ("Barracks"), its place ("Cinder Vault · Floor 5 of 5"), and this floor's Loot and
  Essence. This is new `BzDock` `counters` and `CombatScreenModel.Loot/Essence`.
- **Floor dock.** It reads "Floor 5 map" over "Cinder Vault · final boss floor", as on P2Level. The loot and essence stay in
  its body, as on the board.
- **Menu.** It is always Menu.
  - `TopBarModel.ActionLabel` is gone, and `SetOverlay` takes no action.
  - The hero sheet has its own Close (`BzHeroSheet.CloseButton`, top right; Esc does the same). The breadcrumb ends in the
    hero's name.
  - The main menu hides its Menu link (`TopBarModel.ShowMenu`).
- **Rail footer.** It is "Wounds in party" on the world and on every town screen. Loot and essence are in the top bar. The
  floor result keeps the surge pool.
- **Breadcrumbs.** They are "Town / Temple" and the like, without "World map /".
- **Left as on the boards.** Level up and hero joins keep the rail hidden (S5, S6): their boards put the heroes in the page.
- **S2.** Combat has one party panel and no rail.
- **Not done.** The level-up breadcrumb has no dungeon name, because `LevelUpSnapshot` carries none.

**M7.4 Kit states** (`Controls/Kit.cs`, `Status.cs`, `Cards.cs`, `HeroScreens.cs`, `LevelUp.cs`, the gallery `KitPage`):
- **Wound pip:** a new `BzWoundPip`, a cracked heart that is filled with a crack line or empty, with a tooltip. Its path is on
  the canvas kit. It replaces the diamond pips for wounds everywhere (N5).
- **Counts:** "a / b" everywhere. That covers HP, Move 4 / 7, Surge 14 / 20, boss door 4 / 6 and points to place (N1, N2).
  Percent has no space before the sign.
- **Before and after:** ▲ or ▼ plus colour, so colour never carries the meaning alone. Hide unchanged rows (N6, N7).
- **Disabled vs Spent:** Disabled has a dashed outline. Spent is faded and keeps its name. Nothing is struck through (N8).
- **One stepper (C2).** `BzStepper` gets fixed columns for "was" and the delta. +5 is shown only when at least 5 points are
  free. Respec, level up and the hero sheet's spend all use it.

**Done when:** the gallery Kit page shows each state as the canvas kit does, and no screen draws its own variant.

*Built 2026-12-08 against canvas version 1796765541-8c2b:*
- **Wound pip (N5).** `BzWoundPip` in `Controls/Kit.cs` draws the kit's cracked heart: rubric with a paper crack when filled, an
  ink outline when not. Its tooltip reads "Wounds 1 / 3: each lowers max HP until cured at the temple". The rail tile, the combat
  party panel, the turn bar, the temple rows and the floor result all use it. `PipShape.Drop` is gone, and `BzPips` is diamonds
  only (runes, rooms, points).
- **One stepper (C2).** `BzStepper` lays out "was", −, the value, +, +5 and the change in fixed-width columns, so rows line up.
  "was" and the change show only when the value differs from `Was`. The change is signed and coloured. +5 shows only when at
  least 5 steps are free below `Maximum`. Its buttons are small secondary `BzButton`s, so a step that cannot be taken draws the
  dashed Disabled look.
  - `HeroParts.AttributeRow` puts it in a Level 1 row for the respec, the level up (gilt point diamonds stay by the name) and the
    mock screens. `RespecAttributeModel` now carries `int Was` instead of the "was" and delta strings.
  - The hero sheet's spend rows (`BzXpBlock`) use it too. `XpSpendRowModel` carries `Left`, and `SpendStepClicked` takes any
    step within the free points.
  - `BzLevelUp.Rows` is the list of steppers.
- **Before and after (N6, N7).** `HeroParts.Change` puts ▲ before a better value and ▼ before a worse one, with the colour.
  `HeroParts.Changes` hides rows that do not change, or says "Nothing changes yet.". The level up no longer forces Fortitude,
  Will and Attack in. The creature card's most likely hit has a rubric underline as well as rubric text, and its hero letters
  use `Pigments.Heroes`.
- **Disabled vs Spent (N8).** `BzButton.Spent` gives a solid faint rule on faded paper with the name kept, and it does not click.
  Disabled stays dashed with faint text. The turn bar's used actions are no longer struck through: Spent keeps the word on a
  faded solid underline, and Unavailable has a dashed one.
- **Counts (N1, N2).** "a / b" for counts: HP, surges, rooms cleared, sockets, points, upgrades picked, quests, dungeons cleared,
  move ("Move 3 / 4"), loot and essence kept, and the level up's "0 / 3 left". Positions in a sequence keep "of" ("Floor 3 of
  5", "Dungeon 1 of 3"), as do whole sentences ("keep 40 of 80 loot"). Percent has no space ("40%"), and "per cent" became "%".
- **Essence icon (N4).** Essence rows on the floor result show the top bar's lapis gem (`BzTopBar.EssenceGem`).
- **Kit page.** It shows each button kind as Default, Disabled and Spent; bars with "a / b"; Wounds 0–3; three stepper rows
  (raised with +5, lowered, unchanged); before and after. The test window is now 1600 × 900, like the app.
- **Fix in passing.** `BzButton` sets its height, font size and padding at style priority. Before, attaching it reset a padding
  the caller had set.

**M7.5 Kit chrome.**
- A themed `ScrollBar` style in `Theme/` (C4): forge list and the hero sheet columns.
- One tab style for hero tabs, rune kinds and tiers, and one segmented control for choices (C3).
- The initiative legend's "Hero" swatch is no longer a checkbox look (C6).
- Zoom controls in the same corner on the dungeon map and in combat (C5).
- Fix the Kit gallery heading (C7).

**Done when:** gallery and render tests match.

*Built 2026-12-09 against canvas version 1796765541-8c2b:*
- **Scroll bar (C4).** `Theme/Kit.axaml` restyles every `ScrollBar` as the kit's `.scroll`: an 8 px bar with a rounded ink thumb
  (40% ink, darker on hover and drag), no track and no arrow buttons. The page areas beside the thumb stay clickable. Vertical
  and horizontal bars have their own templates. The forge list, the hero sheet columns and the combat log pick it up without
  any change of their own.
- **One tab style and one toggle (C3).** The kit defines two controls, and both are now shared. `Patterns.Tabs` is the kit's
  `.tabs`, which switches the view of one panel: hero tabs (level up, respec) and rune kinds (forge). `Patterns.Seg` is the
  kit's `.seg`, which picks one of two or three values: the forge tier, the race point and the class points. The forge's own tab
  and tier copies are gone, and so is the respec's tab copy (`HeroTabs` is filled by `Patterns.Tabs`). Both controls show the
  hand cursor when they can be clicked.
  - **Reading of the plan.** The plan grouped tiers with tabs. The kit says a tab switches a panel's view and a toggle picks a
    value, and the forge tier is a value, so it uses the toggle. What C3 found, two boxed segments of different sizes, is fixed
    either way.
- **Initiative legend (C6).** The Hero mark is the filled hero tile with the paper inner rule, the acting token's look, so it no
  longer reads as an empty checkbox. A rule and a 16 px gap keep the legend clear of the last name.
- **Zoom place (C5).** `BzMapButton.ZoomStack` is the board P2Level stack: zoom in, zoom out and centre (in gilt ink) as 40 px
  ghost buttons, with rules between them, in a Level 1 paper frame. Both the dungeon map and combat place it in the bottom right
  corner of the map. In combat it sits just above the turn bar; before, it was at the top right.
- **Kit page (C7).** The heading reads "Buttons: Default, Disabled, Spent". A third column shows the tabs, the toggle, the
  scroll bar and the zoom stack.

**M7.6 Power icons** *(parallel)*, in `Controls/PowerIconData.cs` and `PowerIcons.cs` (`BzPowerTile`):
- Encounter powers get their own glyphs from the canvas power icons page, instead of reusing at-will glyphs.
- At-will tiles have a notched top-left corner.
- The Movement badge is light lapis `#5a86bf`, so it no longer reads like Status `#5b3f7a`. The kit's Movement rune colour
  stays.
- Move the colours into `Pigments.cs`. That is 64 hex literals, part of K3.

**Done when:** the gallery power page matches the canvas page for every power in content.

*Built 2026-12-09 against canvas version 1796765541-8c2b:*
- **Data from the canvas.** `PowerIconData.cs` was generated again from the Fighter, Rogue and Mage boards: frame, glyph, badges and
  reaction tab for all 99 powers. Against the old data, only these changed:
  - Four encounter glyphs: Crippling Blow, Bloodthirst, Bleeding Strike and Vanishing Strike.
  - The Movement badges on eight powers.
  - No encounter power now shares a glyph with another power of its class. At-wills still share their class's basic glyph, as
    designed.
- **At-will notch.** At-will tiles draw an ink right triangle with 10 px legs in the top left corner, 4 px inside the border. It
  turns gilt when the tile is selected. It is drawn from the frame kind, so no data carries it. On the canvas, exactly the nine
  at-wills have it.
- **Movement badge.** The colour is `#5a86bf`, light lapis. The kit's Movement rune colour is unchanged.
- **Colours in `Pigments.cs`.** The new `PowerBadges` class names one colour per rune category: Status, ClassRider (Mark, ally
  buff), Movement, Healing, Damage (ongoing), Multi (multi-attack) and Reaction (the tab). The data uses these names instead of
  hex literals. `PowerIcons` takes its paper, ink, soft ink, gilt, gilt ink and badge ink colours from there too.
- **Tests.** One test checks that no encounter glyph is reused within a class. Another checks that the Movement badge is light
  lapis and that no badge still uses the old lapis.
- **Left open.** The canvas review's question of whether a passive (Keen Aim) may sit in the bar is a rule question, not part of
  this step. So is the use of the race-aura hexagons on combat boards.

**M7.7 XP display** (`Controls/XpKit.cs`, `CombatLog`, `LevelResult.cs`, `PrologueScreens.cs`, `HeroSheet.cs`):
- No rate chip at full rate or at the hero's max level.
- The kill row reads "+12 XP · Brann +5", with the shares under it.
- Hero joins shows XP once (V18). The hero sheet shows XP once: bar plus "a / b XP" (V15).
- "XP this floor".
- Town loot is shown after the visit fee.

**Done when:** render tests for the XP gallery page, the result, and hero joins match the canvas XP pages.

*Built 2026-12-09 against canvas version 1796765541-8c2b:*
- **Rate chip.** The chip appears only as a warning. At full rate the hero sheet row reads "full rate" in plain words. At the top
  level it reads "none at max level", and the result row shows no chip.
  - **Server.** The world, dungeon and combat warnings no longer list a hero at the top level: such a hero earns no XP, so the
    rate is not a warning. This was the review's Orm case, "Max level" together with "Reduced XP". The change is in
    `Wire.LevelXp`.
- **Kill row.** The kill row is one line, as on board XpRoom: "+12 XP · Brann +5", with the full share first and then each cut
  share by the hero's short name. When everyone got the same share it is one number, "+12 XP", and the coin marks it as cut.
  When every share was cut and they differ, it reads "XP · Brann +5, Kess +7". "each" is gone. Holding the row still lists the
  kill, the full shares and the cut shares.
  - **Fight summary.** The summary row uses the same line. Under it is only the reason: "Brann too strong, about 40%", or "All
    too strong, about 10%" when everyone shares one reason.
- **XP once (V15, V18).** On the hero sheet, the bar's right note shows only "level-up waiting". The note no longer reads "N to
  level M", "kills fill the bar", "+N this floor" or "no further XP". This floor's gain moved to the rate row, as "XP this floor
  +40". Hero joins shows the bar and "0 / 550 XP" only. The result keeps its notes, which are the earned amount and "Level 6 → 8".
- **"XP this floor".** The gallery's "Gain this level" now reads "this floor", and nothing else still said "level" for a floor.
- **Town loot after fee.** It was already right in the live game. `EnterTown` takes the fee from the loot on arrival, so every
  town screen shows loot after the fee, and `LiveWorldTests` checks "Loot = 1000 − FeePaid". The mock temple's "Leaves 1,132"
  also assumes the fee is paid. The review's §3 finding was about the canvas, not the client.
- **Gallery (Kit · XP).** The Full chip is shown as "Full: no chip". The log lines and the hero sheet blocks use the new forms.
- **Tests.** The live XP test checks the kill line's form, that no line says "each", and that the summary's cut line gives the
  reason.
- **Deviation from the canvas.** The XP boards still show "260 to level 8" beside "340 / 600 XP" on the hero sheet, and "starts
  level 6 at 0 XP" on the recruit board. The plan (V15, V18) asks for XP once, so the client follows the plan.

**M7.8 Text cuts, screen by screen.** Apply V1–V20 as the canvas shows them. Rule paragraphs move into tooltips on the label
they explain, or go:
- Screens: world (V6), temple (V12), forge (V14), dungeon (V7, V8), respec (V13), level up (V16), hero sheet (V15), result
  (V17), main menu (V1, V2), prologue and quests (V3–V5), combat log and target (V9, V10), reaction (V11), creature card (V19),
  epilogue (V20).
- Control hints show until first use, then hide.
- Empty sections hide.

Work one screen per commit. Every new tooltip string goes to `UiStrings`. **Done when:** each screen's text matches its
canvas board, with placeholder numbers excepted.

*Built 2026-12-09 against canvas version 1796765541-8c2b:*
- **Where the tips live.** The fixed rule texts are in the new `Text/ScreenTips.cs`, registered into `UiStrings` with ids of the
  form `<screen>.<label>.tip`. A tip that carries numbers, such as the visit fee or the Wound percent, is built by its presenter
  and travels in the model.
- **Main menu (V1, V2).**
  - The help under Continue and New game, and the saving paragraph, are now tips. The status reads "Connected" and "Your world
    is saved.", and the saving detail is its tip.
  - The server's summary line no longer repeats the floor that the title names. It reads "The final boss is next.", "This floor
    is in progress." or nothing. `MenuSocketTests` checks this.
- **Prologue (V3, V4).**
  - Each note card shows a title and one line. The detail is the card's tip.
  - The quest stops lost their "Unlocks the …" line.
- **Town quest (V5).** The brief lost its "Unlocks the …" subtitle. The Unlocks fact row stays.
- **World (V6).**
  - The six-line rules paragraph is gone. Its parts are now tips on "Boss door opens after" and "Loot if the floor fails".
  - The fee note is one line, "Town visit: N loot, paid on arrival.". The full rule, with the cure price, is the tip on Go to town.
- **Dungeon (V7, V8).**
  - What Leave keeps is said only in the footer. The stairs read "The stairs up.", and their legend row reads "where the party
    starts".
  - The room legend folds under its heading. The heading's ▾ / ▸ toggles it, and the choice holds for the session
    (`BzDungeonScreen.LegendOpen`).
  - The strip's "Click a tile … W A S D" hint hides after the first move (`DungeonScreenModel.ShowHint`).
- **Combat (V9–V11).**
  - The log has no "hover a row · hold for steps" header hint and no "Newest at the bottom" footer. One tip on the "Combat log"
    title says both.
  - The target box's note is one count line, such as "1 target, 1 hidden.". Each target's chance stays on its map label and chip.
  - The turn bar reads "Reaction · Waiting for a choice." Who may react is said in the dialog only.
- **Temple (V12).**
  - The header reads "N loot per Wound." The Wound rules are its tip.
  - The fee box is the one line "Visit fee paid · N loot", with its reason as the tip.
  - The cure-all dialog lost its line with a fixed "10%" figure. It shows the hero list, the cure line and the total.
- **Respec (V13).**
  - The "free points a / b" counter carries the rules as its tip. A line shows only while points are unplaced or over.
  - The cost reads "Whole party: N loot." The 1.5× rule is the tip on the cost row.
  - The undo note is short, for example "Free undo. The last 3 points move free until the next room.", with the rest as its tip.
- **Forge (V14).**
  - The stash note reads "Break returns half the forge price.", since each row already says what it breaks for. "Frozen when
    forged" is said once, under the selected rune.
  - The price formula is the tip on the Price row. "After forging" shows only when the party can pay.
- **Hero sheet (V15).**
  - The armor rules paragraph is the Equipment heading's tip. "diamonds are sockets" is the Powers heading's tip.
  - The power detail no longer repeats "Does: …", which the row above already says. The rune rules are the tip on its title.
- **Level up (V16).**
  - An upgrade step on the path is a gilt diamond plus "Upgrade", and its tip gives what it brings. "Powers are fixed by your
    class…" is the path title's tip.
  - There is one counter: the heading has no "a / b placed", and "N points still to place" is gone (an excess still shows).
  - The note reads "Free to move until the next room."
  - The next-step box reads "Next: level N".
- **Result (V17).**
  - The Wounds panel lists only heroes with a new Wound, or "No new Wounds.". The drop-to-0 rule is the heading's tip.
  - "What is next" says what the primary button does. In the campaign that is "Level up first, then back to the map." or "Back
    to the map."; in the sandbox, the next floor, the last floor, or "Play the floor again.". The replay rule moved to the note.
- **Creature card (V19).** An empty Traits section and "Effects: none" are hidden.
- **Epilogue (V20).** One tag, "Placeholder".
- **Commits.** All screens landed in one working tree, so they go in as one commit rather than one per screen.

**M7.9 Layout defects.**
- L1, truncation: rune tiles, power rows and the combat log get wrapping, or ellipsis with a tooltip.
- L2: gate boss cards inside the column.
- L3: the creature card stays above the turn bar, so Surge stays visible.
- L4: map labels are kept clear of trails, and the stray squiggle goes.
- L5: lone buttons go inside their frame.
- L6: frames sized to content.
- L7: a wider stash column.
- N3: one damage number per power on the hero sheet, with the rune and gear breakdown on hover. Check that the numbers agree
  with `HeroSheets.Compute`.

**Done when:** the render tests at 1600 × 900 show no cut text on the review's screen list.

*Built 2026-12-09 against canvas version 1796765541-8c2b:*
- **L1, truncation.**
  - Forge rune tiles, stash rows and hero sheet power rows now wrap their detail line instead of cutting it.
  - A combat log row wraps to two lines before an ellipsis, and the row's hover holds the whole entry.
  - The new hero's attribute names were cut to "Min", "Mig" and "Agii": its stepper kept room for the "was" and change columns.
    `BzStepper.ShowsChange = false` now drops those columns. The rows are plain ruled lines, not one frame each, and the
    floor rule became the tip of "Where the points go", so the attributes panel no longer runs past its frame.
- **L2, gate boss.** The three fact cards share a grid exactly as wide as the text column, so they end on the rule line.
  `LiveDungeonTests` checks that no card ends past it; it used to check a fixed width of 250.
- **L3, creature card.** `CardHover.Above` names a control the card must stay above. The live combat view passes the turn bar,
  so a creature's card never covers Surge or End turn.
- **L4, world map.**
  - The river squiggle is gone.
  - Each node's name sits on an opaque paper plaque that the trails pass under. A locked node fades its medallion and words,
    not the plaque, so no trail shows through.
- **L5, lone buttons.** "Begin floor 1" on the prologue and the level-up buttons end on the frames' border line. Their right margin
  is `BzFrame.Outset` (plus the 4 px margin of the prologue notes), the room every frame keeps for its fleurons.
- **L6, frame sizes.**
  - The prologue story and the town panels (the square, and a quest brief) are sized to their content, up to 900 px wide, and
    no longer stretch over the screen.
  - An empty combat log says "Nothing has happened yet."
  - The new hero's Race and Aura panels keep their column height: the four steps stay one row.
- **L7, stash column.** A hero sheet stash row puts its Socket and Break buttons (or the reason it does not fit) on a second
  line, so the rune's text has the whole width.
- **N3, one damage number.**
  - The sheet's sums (`HeroSheets.Compute`) leave out each power's own damage offset from `HeroClasses`, for example Marking
    Strike −1 and Shield Bash +2. Pinning Thrust showed 14 in its row, which comes from the fight's definition, but 17 and 16 in
    its detail.
  - `Armory.Sheet` now takes a power's damage and attack bonus from the hero a fight builds (`LoadoutHero.Build`): with its runes
    for the number shown, and with its power runes taken off for the plain one. The rune deltas of `Compute` already agreed with
    fights (`LoadoutHeroTests`); only the base differed.
  - The detail shows one number, "14 damage +14 to hit". Its tip gives the numbers without runes and with them.
- **Tests.** The `LevelUpEndToEndTests` level-up test failed once under the parallel run and passed alone and in two later full
  runs; nothing in M7.9 touches that flow.

**M7.10 Tokens.**
- K2: font sizes only from the token scale, so 12, 12.5 and 18–28 map to the nearest token.
- K3: hex literals move out of the controls (`BzDungeonMap`, `BzCombatGrid`, `LevelMap`, `CombatScreen`, `PartyPanel`, `TurnBar`) into `Pigments.cs` or theme resources.
- K4: padding uses the token `Thickness` values.

Pixel diffs in the render tests are expected. Review them, don't just accept them. **Done when:** a grep for `Color.Parse("#`
outside `Pigments.cs` and `Theme/` finds nothing, and the font sizes in use are only token sizes.

*Built 2026-12-09 against canvas version 1796765541-8c2b:*
- **K3, colours.**
  - `Pigments.cs` has a new `Palette`: about 80 named colours, as `Color` and, for models and tables that carry a colour as
    text, as `Palette.Hex` strings. `Palette.Alpha(colour, a)` gives a wash or a glow with its own alpha.
  - Every hex literal and every literal `Color.FromRgb` / `FromArgb` in the client moved there: about 280 hex strings in 30 files and
    51 translucent colours. A colour keeps its value, so the board and map renders do not change.
  - A grep for `Color.Parse("#` or `"#` outside `Pigments.cs` and `Theme/` finds nothing. The theme resources stay the source for the kit's
    brushes; `Palette` holds the drawing colours of the boards and the colours a presenter passes as text.
- **K2, type scale.**
  - `Controls/Tokens.cs` has `TypeScale`: the kit's 11, 13, 14, 15, 16, 21, 23 and 30, plus 17 for buttons and story text.
  - Off-scale sizes moved to the nearest step, and their line heights moved with them: 10 to 11, 12 and 12.5 to 13, 18 to 16,
    19, 20 and 22 to 21 or 23, 24 and 26 to 23, 28 to 30. That is about 70 sites.
  - **Deviation:** the kit has no size above 30, but story screens, dialogs over the board and the gate boss need one headline.
    `TypeScale.Headline` is 42, and 34, 36, 40 and 46 moved to it.
  - Glyphs sized to their shape are left alone: letter tiles (half the tile), the XP coin's label, the "?" of an unknown room, map labels
    that scale with the zoom, and the 84 px "Blaze" logotype.
- **K4, padding.**
  - `Tokens.cs` has `Space`: Tight 8×4, Row 12×8, Roomy 18×12, Panel 18×16, Wide 24×22, Dialog 36×30 and Story 44×40 (horizontal ×
    vertical).
  - `BzFrame` sets its level's token at style priority: level 1 Row, level 2 Panel, level 3 Dialog. A frame's own Padding still wins.
  - The 43 different frame paddings moved to a token. Most of them simply drop their Padding and take the default. The exceptions:
    - The turn bar keeps no vertical padding, so it uses `Space.Wide.Left` across and 0 down.
    - A portrait frame keeps 0.
  - The combat key's hand-tuned 13×5 became the level 1 default.
- **Fallout.**
  - With the level 2 default, the new hero's race chips could not fit a name and its speed on one line ("SylvarenSpeed 6").
    The speed is now the chip's second line, in the mock and the live screen.
  - The mock prologue's "Begin level 1" now ends on the frame line, as the live one did after M7.9.
- **Tests.** No test changed. The `LevelUpEndToEndTests` level-up test failed again in one parallel run, with `NextLevel` 7 for 8 right
  after `LeaveLevelUpCmd` and a flush. That makes 2 of 5 runs, so it is a real race in the client snapshot. Client.Core holds no
  Avalonia code, so M7.10 is not the cause. It is listed for M7.11.

**M7.11 Check.**
- Go through every board of the Iso Parchment canvas against the running app and the render tests
  (`Ww.Blaze.Client.Avalonia.Tests`). List what is left in problems.md.
- The user plays world → floor → result → town once.

**Done when:** the user accepts M7.

*Checked 2026-12-09 against canvas version 1796765541-8c2b:*
- Every board has a render test, and all 556 tests pass in two full runs.
- The level-up end-to-end flake is fixed. The test assumed only a cleared floor levels the party up; a lost one does too
  since M6.
- What is left is listed in problems.md P59: narrow forge tiles, temple columns, the dungeon footer's broken number, the "AtWill"
  wording and the three stepper looks.
- The P59 leftovers were fixed the same day, at the user's request (see the P59 update).
- **Accepted 2026-12-09:** the user played it through and accepted M7. Still open is the rail level in problems.md P58, which waits on the designer.
