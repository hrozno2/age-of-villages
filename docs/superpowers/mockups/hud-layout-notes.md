# HUD layout: notes for hud-layout.html

All numbers are UI Toolkit reference pixels (HudPanelSettings: 1600 × 900, Scale With Screen Size). At 1920 × 1080 they are × 1.2, at 1366 × 768 × 0.854.

## Regions: who owns what

| Region | Box (x, y, w, h) | Owner | Contents |
|---|---|---|---|
| Top left | 8, 8, 248, ≤ 660 | **Team** | Team comp read-out (new) above the five-hero roster. Always shown, never covered. |
| Bottom left | 8, 676, 216, 216 | **Minimap** | Map only. |
| Top centre | 264, 8, 936, 64 | **Economy and clocks** | Resource bar with income, then the match clock with High noon / Sundown. |
| Under it | 264, 92, 936, ≤ 120 | **Toasts** | Hero toast, TOWN UNDER ATTACK, starving, free-workers note, save/load note. Newest on top, at most 3. |
| Top right | 1208, 8, 384, ≤ 456 | **Army** | Header: next wave countdown, units and cost, March on (Defend H, Push), Board toggle (Tab). When the board is open it hangs below the header. |
| Bottom right | 1208, 472, 384, ≤ 420 | **Selection** | One of: hero panel, building card with Buy, Hero Shop. Empty when nothing is selected. |
| Bottom centre | 264, 756, 936, 136 | **Build bar** | Tabs (F1 to F4) and up to five buttons (1 to 5). |
| Middle | 264 to 1200, 212 to 748 | **World** | No docked panel. Only world labels (synergy, level pips, queue numbers, staff markers). |

There is an 8 px gutter between all regions, and no region crosses another's box. Modal states (pause, end screen) put a scrim (rgba 14, 8, 4, 0.62) over everything and one wood card in the centre.

## What changes when something opens

- **Selection is one slot.** Clicking a hero (tile or world), a building, or the Hero Shop (its building, or G) replaces whatever is in the slot. Esc or a click on empty ground clears it. The panels never stack.
- **Long content folds before it grows.** On the building card the running job takes the place of its own Buy row. Done items fold into one "Done:" line, and items that need a higher tier fold into one "Needs Boomtown:" line. A refusal reason gets its own line inside the row. Past 420 px the body scrolls under a pinned header. The Smithy fits without scrolling.
- **Board open:** it grows down from the army header and is capped at 348 px, so it ends at y 456, above the selection slot.
- **Hero Shop open:** the roster switches to serving-order mode. Tiles show their order number, and up/down arrows take the place of the level. The "next item" line shows the price against the purse (green when the purse covers it), with a dot if the item is already on the shelf. The comp read-out shrinks to its first row. The shop panel itself holds only the crafting queue, the shelf and the recipes, which scroll.
- **Hero selected:** that hero's tile gets the brass highlight. The tile keeps its summary and the panel holds the detail (stance, focus, ability and bond, six item slots, next item).
- **Toasts:** the stack takes at most three. A fourth pushes out the oldest, and the town alert is always kept.

## Style tokens (one panel style)

- **Panel:** fill `#3A2718` at **0.94** with the HudWood texture, a 2 px `#C9A043` border (top `#EBCB74`, bottom `#7A5A22`), radius 4 and padding 8. Every docked panel and the pause/end card use it. The paper look is gone from the HUD.
- **Well** (rows, buttons, slots, chips): `#2A1B10`, 1 px `#7A5A22`, radius 2. Current or active: fill `#C9A043` with text `#1C120B`. Hover: `#5A3A22`.
- **Text:** body `#F4E7CA`, captions and secondary text `#C2AC8A`, disabled `#8F7A5E` (readable on a well), names and titles `#EBCB74`.
- **Signal colours:** team `#C0392B` / `#8A2A20`, enemy `#2E6FB7` (text `#8DB8EE`), good `#8EE06B`, bad `#FF6A50` (reasons `#FF8D78`), noon `#E8A33A`, health `#4E8A2A` (low `#C8632A`), stars `#FFD75E`.
- **Type:** caption 13 (bold, caps, letter-spacing 1.5), body 15, title 18, value 24, display 36. **Nothing below 13**, which is 11.1 px at 1366 × 768.
- **Spacing:** unit 8, with a half step of 4. Allowed values are 4, 8, 16 and 24. Radius 4 for panels, 2 inside them.
- **Opacity:** panels 0.94, scrim 0.62. Disabled items use colour, not opacity, and so do dead heroes.

## Implementation map (Hud.uxml / Hud.uss / C#)

UI Toolkit limits: USS has no `gap`, so space children with margins. It has no `calc`, so a two-column row is `width: 50%` with padding. No CSS grid and no blur. Everything below uses flex, flex-wrap, absolute positions and percentages.

1. **HudPanelSettings.asset:** change `m_Match` from 0.5 to **1** (match height). At 16:9 nothing changes. On wider screens the 900 px height is kept and the extra width goes to the world. At 0.5 an ultrawide screen shrinks the canvas to about 780 px tall, and the team column would hit the minimap.
2. **`:root` in Hud.uss:** `--size-caption` 12.5 → 13. Merge `--size-small` into caption. `--size-value` 23 → 24. Add `--size-display: 36px`, `--radius-inner: 2px` and the parchment-mute colour `#8F7A5E`. `--radius` 5 → 4.
3. **`.panel-wood`:** keep the texture. Set the background colour to rgba(58,39,24,0.94) and tint the image to the same alpha (`-unity-background-image-tint-color`). Delete `.panel-paper` from the HUD.
4. **New containers in Hud.uxml:**
   - `#team-column` (absolute, left 8, top 8, width 248, column).
   - `#army-column` (absolute, right 8, top 8, width 384, column).
   - `#selection-slot` (absolute, right 8, bottom 8, width 384, max-height 420).
   - `#toasts` inside `#top`.
5. **Team:**
   - New `#comp-readout` (panel-wood) as the first child of `#team-column`, filled by a new CompReadout part.
   - `RosterStrip.Build` adds the strip to `#team-column` instead of root.
   - `.roster-strip` loses `left 212 / top 214 / width 120`, gets panel-wood and takes width 100%.
   - `.roster-tile`:
     - Drop its own background and border. Rows get a 1 px top rule.
     - `.selected`: rgba(201,160,67,0.18) with a 3 px brass-light left border.
     - `.dead`: opacity removed, name in parchment-mute, intent in bad.
   - Tile rows:
     - Name and level.
     - Hp bar.
     - Lane and role, with the purse on the right (number and coin, not "320 gold").
     - Intent on its own row.
     - New `roster-tile__next` (item and price).
   - Shop mode: a `serving` class on the strip shows the new `roster-tile__order` and `__arrows` and hides `roster-tile__level`.
6. **Minimap:** `.minimap` moves from top 12 to bottom 8. `.minimap__map` goes from 176 to 200.
7. **Top:**
   - `.top` gets left 264 and right 400 instead of 0 and 0.
   - Resource bar: the caption "WORKERS / PEOPLE / HOUSING" becomes "PEOPLE". The value is people / housing, with workers and free in the tooltip and the rate slot. Rates drop "/m" (it moves to the tooltip).
   - `EndingClock` adds its label to `#resource-bar` as the last stat, under a new `#match-clock` value, instead of under `#top`.
8. **Toasts:** move `town-alert`, `hero-toast`, `starving` and `free-note` into `#toasts`, and give them all the panel look (`.starving` keeps the red fill). The EndScreen save/load note also goes there.
9. **Army:**
   - Move `#top-row` out of `#top` into `#army-column` as one panel (`#army-header`). Delete `AddToClassList("panel-wood")` in TargetBar.cs (line 58) and WaveTimer.cs (line 100) so they become rows of that panel.
   - Add the Board/Tab toggle button there.
   - `.board-panel` loses `right 16 / bottom 116` and becomes a relative child of `#army-column`, width 100%, max-height 348.
   - Remove `board__cost`, which repeats the wave header, from BoardPanel.
   - The long `board__hint` sentence becomes a tooltip.
10. **Selection:** move `#hero-panel` and `#info-card` into `#selection-slot`, and add `#hero-shop` there (stream E's panel). HudController shows exactly one of them.
    - `.hero-panel` loses `left/top/width 190`. Its `hero-panel__hint` (11 px) is deleted and the hint moves to a tooltip.
    - New `hero-panel__items` (two-column wrap, rows 24 tall).
    - `.info-card` loses `left 24 / bottom 128 / width 320` and changes from panel-paper to panel-wood.
11. **Info card rows:** wrap the `info-row`s in a `row / wrap` container at 50% width each. `.info-row__value` changes from paper ink to parchment. Hide the Power row when the building neither needs nor gives power. Hide the Output row when the building has no output.
12. **Buy (BuyPanel.cs, `.trade-button`, `.buy-*`):**
    - Styles:
      - `.trade-button` becomes a well (`#2A1B10`, 1 px brass-dark). Enabled rows get a brass border.
      - `:disabled` text uses parchment-mute instead of greying the whole row.
      - `.buy-effect` uses parchment-dim.
      - `.trade-button__short` / `.buy-reason` sit on their own line in the flow (not over the row's edge), in `#FF8D78`.
      - `.buy-job-row` uses the job-row look.
    - BuyPanel.cs `Fill`:
      - Hide the item whose job is running.
      - Gather `AlreadyDone` items into one new `buy-done` label.
      - Gather `NeedsTier` items into one `buy-locked` label per tier. This is where "Reinforced lane towers" goes before Town.
13. **Glyph safety:** `LevelPips`, `buy-pips` and `StarBadges` draw squares and diamonds with VisualElements instead of ★/● text. `.slot-stars` and `.slot-fuse` (10 to 11 px) become a 13 px "Fuse" badge and shape stars.
14. **Build bar:**
    - `.build-bar` loses `left 12`. It sits at left 264, width 936, bottom 8.
    - `BuildBar.ButtonWidth` (214, a constant) becomes `flex-grow: 1`, so five fit at about 177.
    - `.build-button__desc` may take two lines.
15. **Pause and end:** `.end-card` changes from panel-paper to panel-wood. The title takes the display size. `.menu-button` stays.

## Close second (not chosen)

A MOBA-style top: our five hero portraits left of the clock and the enemy comp right of it, the minimap bottom left, and the selection as a bottom-centre command card that replaces the build bar. Rejected because the build bar would vanish on every click. Also, five tiles across the top leave no room for "doing" and "next item" text at 1366.
