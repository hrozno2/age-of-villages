# The match screen and the menus, redrawn (proposal)

Owner after the first pictures: "i like the design of the new ui look, but i wanna keep the wooden look to them, or some sort of
western style." The pictures are now in wood; the layout is unchanged.

Owner, 2026-12-20: "lets rethink the ui ... hero panels on the left i rarely use. resources, building and minimap are super
important. it should be clearer that the board has separated lanes, i never understood that. the rest of this stuff should be
expandable panels ... consolidate all tips and alerts to one section and get clearer design rules. use lol ui and warcraft 3 ui as a
base inspiration for density. lets move a lot of stuff into hover sections ... i also dont like the paper like menus."

Pictures: `docs/superpowers/mockups/ui-redesign/` (1 calm, 2 board, 3 hover, 4 menu). Icons there are stand-ins; buildings, soldiers and
items get pictures drawn from their own models.

## What is wrong today

- Panels cover about 38% of a calm 1920x1080 screen; the drawing covers about 22%.
- The board's columns are its lanes (1-2 north, 3-4 middle, 5-6 south) and nothing says so. Only the rows are named, Front, Middle
  and Back, and three named rows look like three lanes.
- Messages come out in at least six places: hero chat, event list, banner, shortage line, town alert, prompts on the hero cards.
- The same three materials compete: wood grain, paper, dashed leather. Light paper cards sit in a dark screen.

## Always on screen

| Where | What |
|---|---|
| Bottom left | minimap, a quarter larger |
| Bottom middle | build: pictures, price, number key. Only what can be built now; one dimmed if it is just short of money |
| Bottom middle | your four powers, Q W E R |
| Bottom right | next wave: three small lanes with their soldiers. Click opens the board |
| Top right | food, wood, gold with what they earn; people |
| Top middle | score, clock, and one line for the next big fight |
| Top left | five hero faces: health, level, and a mark when one needs you |

## Opens when asked

- A hero face: hover for a short card, click for the full one (items, stance, focus). Space still goes to the next hero.
- A building: its card takes the place of the build pictures, as in Warcraft III. No extra panel.
- The board: three columns, each named by its trail, in its colour, with the hero who rides there. The same three colours mark the
  trails on the minimap and the ground while the board is open. Drag, or "Fill for me".
- Shop (G), town plan (P), statistics (I), team calls: from a key or a small button, one open at a time, Escape closes.
- Buying food and wood: hover the resource. Supply line, weather, audiologs: inside the hover of what they belong to, or the menu.

## One place for messages

Above the minimap, at most three lines, newest at the bottom, gone after 6 seconds.

- Red: losing something now. Brass: you can do something. Grey: good to know. Red pushes grey out.
- One line, at most one button, and a click goes there. The same fact is not told twice within 45 seconds.
- Hero chat is spoken over the hero's head in the world, not in the list.
- The middle of the screen is kept for four moments: a big fight starts, a tower falls, a hero's show-stopper, the end.

## Rules for every screen

1. The fight is the picture: calm screen at most 22% covered, nothing in the middle.
2. On screen: what I act on. In the hover: why, and the numbers. In a panel: what I plan.
3. Wood is the frame, leather is the page: every panel is dark planks with a brass nail in each corner, and text and pictures sit on
   plain dark leather set into it. No paper, no dashed frames, no text straight on strong grain.
4. Colour means something: brass is "you can click this", red "danger", green "good", orange us, blue them. Never decoration.
5. Two weights, three sizes: 14, 16 and 24 (13 the floor). Normal letters, no capitals for whole words.
6. A label is a word or two; a sentence belongs in a hover. Hover opens after 0.15 s, next to its thing, never over it.
7. One gold button per panel: the thing to do next.
8. One wood everywhere (the game's own `HudWood.png`), the same in the match and in the menus.

Menus (title, skirmish, campaign, settings, end of match) use the same material and rules. The campaign map keeps its drawn map.

## Order

1. After stages 1 and 2 are merged: shared styles, bottom console, messages, board by lane.
2. Hovers and the panels that open. 3. Menus. 4. Pictures for every building, soldier and item.
Checked at 1366x768, 1920x1080, 2560x1080; every key and every order that works today still works.
