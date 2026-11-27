# Design brief: the town as a hub of quests (prologue)

Written 2026-11-27, for the design canvas. Rules and flow are in [dungeon-runs.md](../dungeon-runs.md) section 10. The code is built in parallel and reuses the kit as it is today, so every board below can be
matched afterwards; where a board differs from what is built, the board wins and the code is changed.

**Text, names and numbers on the boards are placeholders** (as for every board: see the plan). The boards define layout, states and the order of things only.

## The idea in one paragraph

The party reaches the town after **level 1** (a second hero has just joined). The town starts with the **Temple, Forge and Party hall locked**; the Stash is open. Each locked place has one **quest**,
a short authored dungeon level. The player takes the quests in **any order**; finishing one unlocks its place and a hero joins (after the first two). Leaving the town is not possible until the three quests
are done, then the road opens to level 5. Wounds (and loot kept) start only once the **Temple is open**.

## Screens and states to design

Frame sizes and levels as in the Parchment kit (1600 x 900, Level 2 tiles in the nav row, Level 2 main panel). Use only existing kit parts: Locked frame state, Current, Normal, Danger, medallion, chips, primary and secondary buttons.

### 1. Town square, prologue (the main board)

The town nav row (Temple, Forge, Party hall, Stash, Leave town) with the new states:

| Tile state | Look |
|---|---|
| **Open** | As today. |
| **Locked, quest not chosen** | Locked frame, padlock in the medallion, place name, one voice line that names the quest ("Quest: ..."). Clearly clickable (hand cursor, hover). |
| **Locked, quest chosen** | The tile that was clicked is Current; its quest is shown in the main panel (screen 2). |
| **Just unlocked** | The first time the town shows after the quest: the tile is Current-framed with a "new" chip or the gold line; it settles to Open after the player visits or after one visit. Design one version, not an animation. |
| **Leave town, blocked** | Disabled secondary button with its reason on hover ("Three quests are still open" or similar). |

Main panel: a Level 2 panel as today (town voice, facts, note), plus a **quest list**: three rows (one per locked place) with state **open to take**, **done**. Say which of the three is the
"party size" cost (the party is 2, 3 or 4 heroes depending on how many quests are done). Design the list so it reads in one glance: "1 of 3 quests done".

### 2. Quest briefing (replaces the main panel when a locked tile is chosen)

Level 3 or Level 2 Current panel, one primary button. Contents:
- quest name and the place it unlocks (icon and name);
- a story card (placeholder text, same as the prologue story card);
- facts as Level 1 rows: party now (n heroes), rooms, boss (actions), what it unlocks, what joins ("A hero joins when it is done" on the first two);
- **Begin quest** as the one primary, **Not now** as ghost. Disabled state with a reason is not needed (a quest is always startable).

### 3. Quest done: level result and what changed

The existing level result screen, with **one extra row** in the rewards block: "Unlocked: Temple" (gold). After the hero-joins screen the player lands in the town square (screen 1) with that tile in the
"just unlocked" state. If the unlocked place is the **Temple**, add one line on the result or the town panel: "Wounds now matter" (it is the moment Wounds, loot and the visit fee start).

### 4. The prologue road (replaces the five numbered stops)

The `Prologue` board today lists five levels in a row. New shape: **level 1 (alone)**, then a **group of three quest stops in parallel** (Temple, Forge, Party hall; each Done or Open, order free), then
**level 5 (the road out)**. Show which stop is Current. The story card and the rules notes on the board stay; the notes change: "No Wounds yet" until the Temple is open, then "Wounds count".
The Begin button label follows the state ("Begin level 1", "Go to the town", "Begin level 5").

### 5. Smaller things

- Tooltip on a locked tile: the quest name and "Opens when the quest is done".
- The party rail in the town (today there is none): not needed. Heroes joining is the existing `A hero joins` screen; add nothing.
- Menu "world card" line for the prologue: one line such as "Prologue, 2 of 3 quests done". Text only.

## What the code gives each board (so you know what can be shown)

Per place: `open` / `locked`, quest name, one-line voice, done. Per campaign: quests done (0 to 3), party size, whether leaving is allowed, whether Wounds are on. Quest story text and names are placeholders until the naming
pass (plan M5.7); do not design long text.

## Out of scope

Quest rewards other than the unlock and the hero, a map of the quest dungeons, branching or optional quests, art for the places.
