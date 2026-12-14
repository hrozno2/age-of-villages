# HUD layout v2: notes for hud-layout-v2.html

v2 adds the lane-game conventions (score header, kill/event feed, Tab scoreboard, portraits with cooldown sweeps, a minimap with heads and pings, announcements, segmented health bars, a shop with build paths) in an original Western dress: wanted-poster announcements, telegraph-tape feed, sheriff-star and branded-wood panels, notches for creep score, a lasso for assists. No shapes, icons, fonts, colours, names or layout are taken from any other game. Every icon is drawn as a simple SVG in the mockup.

All numbers are UI Toolkit reference pixels (HudPanelSettings 1600 × 900, Scale With Screen Size; v1's change to match 1 stands). At 1920 × 1080 multiply by 1.2. At 1366 × 768 multiply by 0.854: 13 px reference text then shows at 11.1 px.

The mockup checks itself. A script measures every frame: no two docked regions may overlap, nothing may spill out of its region or off the screen, and no text box may overflow. It shows the result next to the toggles. All eight frames pass at 1920 and at 1366. **Region boxes** draws the regions.

## Regions and owners

| Region | Box (x, y, w, h) | Owner | Contents |
|---|---|---|---|
| Top left | 8, 8, 248, ≤ 508 | **Team** | Comp read-out (comp name, peak, town-focus meter, "Wants", the enemy comp), then the roster of five portrait tiles. |
| Left, under it | 8, 524, 248, 144 | **Event feed** | Telegraph-tape lines, newest on top, at most 6. Each line fades over 12 s. |
| Bottom left | 8, 676, 216, 216 | **Minimap** | Map only (see the map-language sheet). |
| Beside it | 228, 676, 28, 216 | **Team calls** | Four call buttons: Push here, Fall back, Take the boss, Guard here. Alt+click pings the map or the world. |
| Top centre | 480, 8, 640, 68 | **Score header** | Your emblem, gold lead, towers standing, kills. Then the match clock with High noon and boss timers. Then the enemy's side, mirrored. |
| Under it | 264, 84, 936, 64 | **Announcements** | One wanted-poster banner, centred, 3 s, at most one at a time (the rest queue). Empty most of the time. |
| Top right | 1208, 8, 384, ≤ 142 | **Army header** | Next wave timer, units and cost, the wave's tokens with stars, "Sets up:" (the hero the wave helps), March (Defend H, Push), Board (B). |
| Right, under it | 1208, 158, 384, ≤ 298 | **Army board** | Opens with B. Ends by y 456. |
| Bottom right | 1208, ≥ 472, 384, ≤ 420 (bottom 8) | **Selection** | One of: hero panel, building card with Buy. |
| Right column | 1208, 158, 384, ≤ 734 | **Hero Shop** | Opens with G or the Shop tab. Takes the board's and the selection's space. |
| Bottom centre | 264, 724, 936, 168 | **Build dock** | Resource strip (36), then the build bar (128): five category tabs and up to five buttons. |
| Right, spectator | 1344, 56, 248, ≤ 400 | **Enemy five** | Only while the builder is collapsed. It mirrors the roster (portrait right, square frames). |
| World box | 264 to 1200, 156 to 716 | **World** | No docked panel. In the world: bars, level pips, pings, synergy and queue labels. The held scoreboard (264, 88, 936, ≤ 624) is the only thing that covers it. |

There is an 8 px gutter everywhere. The fight in the middle of the screen (about 600–1050 × 300–600) is never covered except while Tab is held.

## States: what opens, what collapses

- **Default.** Team column, feed, minimap and calls, score header, army header, build dock. The selection slot is empty.
- **Builder collapsed (`` ` ``).** For spectating and for watching a fight. The comp read-out shrinks to one line (comp name and town-focus icon). The army header shrinks to one line (next-wave bar, timer, B). The build dock becomes the resource strip, with a "Builder panels `" button. The enemy five appear on the right. The minimap, feed, score header, announcements and the hero panel stay. Pressing `` ` `` again restores everything. Selecting a building also restores everything.
- **Hero selected** (tile, world or Space). The tile gets the brass edge and the hero panel fills the selection slot: portrait, level, K/D/A, CS, segmented health, grit, Damage/Range/Coats/Purse, the ability with its sweep, grit cost and bond, six slots (2 × 3) with the next item ghosted in, Doing, stance, focus.
- **Building selected.** The building card goes in the selection slot. It keeps v1's Buy rules: the running job replaces its own row, Done folds to one line, Needs-tier folds to one line, a refusal reason gets its own line, and the body scrolls under a pinned header past 420. New here: the town focus the building feeds ("Attack +1") and what the comp wants from it.
- **Board open (B).** It hangs under the army header, between y 158 and 456. It closes the Hero Shop.
- **Hero Shop open (G).** It takes the right column from y 158. The board closes and the selection clears. The roster switches to serving-order mode: order number, the next item against the purse (green when the purse covers it), a dot when it is on the shelf, and ▲▼. The comp read-out shrinks to one line. Esc or G closes the shop.
- **Scoreboard (Tab, held).** It covers only the world box. Every docked panel stays visible around it. The announcement queue pauses.
- **Announcements.** Kinds: Tower destroyed / Tower lost, The Thunderbird has risen / taken, High noon, Sundown, Town under attack. The colour follows whose event it is: your paper ink, enemy ink, neutral ink or the noon tint. This takes over the old TownAlert label and the hero toast. The economy notices (starving, free workers, save/load) become chips on the resource strip, next to the number they are about.
- **Pause and end.** Unchanged from v1: a scrim and one wood card.

## What moved from v1, and why

- **Resources moved from the top centre to the build dock.** The score header needs the top centre, where every lane-game player looks for score and clock. Costs live on the build buttons, so the purse now sits next to the prices.
- **The match clock moved into the score header**, with High noon and the boss timer under it. It used to be the last stat of the resource bar.
- **Toasts were split.** Match events go to the feed or the announcement banner. Economy notices go to the resource strip. The v1 toast stack is gone.
- **Tab is now the scoreboard and B the army board.** Tab-for-scoreboard is the genre's strongest habit. BoardPanel.cs line 612 changes. F5 stays quick-save, so the Shop tab uses G, not F5.
- **The Hero Shop moved from the selection slot to the whole right column.** It needed room for the recommended row, build paths and the catalogue. 384 × 420 held only the queue and the shelf.
- **Roster tiles became portrait tiles.** Each tile has a portrait, level, segmented bar, grit, an ability with a cooldown sweep and a respawn number. Lane and "next item" left the tile. Lane is in the hero panel, the scoreboard and the minimap. Next item shows in shop mode and in the panel.
- **Team colours changed.** Your side went from red to rust orange #E0702E and the enemy from blue #2E6FB7 to sky #3D86D6, plus shape coding. Red against green hp bars and red "bad" text was not colour-blind safe.
- **The new builder parts are the town-focus meter, "Wants", the focus tag on build buttons and cards, and "Sets up:" on the wave.** They carry the comp-to-town link the owner named as the core loop.
- **Kept from v1:** the one-thing-per-corner idea, the team column top left, the minimap bottom left (RTS habit; lane games put it bottom right, but the selection lives there), the selection slot bottom right, the build bar bottom centre, the one wood panel style, the Buy folding rules, serving order on the roster, and nothing below 13 px.

## Style tokens

v1's panel, well, type and spacing rules stand. Added or changed tokens:

| Token | Value | Use |
|---|---|---|
| `--ally` / `-light` / `-dark` / `-ink` | #E0702E / #F5A266 / #8C3E17 / #A84A12 | Your side: bars, rings, emblem. Light is for text on wood, ink is for text on paper. |
| `--enemy` / `-light` / `-dark` / `-ink` | #3D86D6 / #9CC4F0 / #1F4E86 / #1F4E86 | Their side, the same four uses. |
| `--neutral` / `-dark` | #D9C9A0 / #8A7A55 | Camps, the Thunderbird, neutral announcements. |
| `--grit` | #F0C24A | Grit bar (thin, under health). |
| `--paper`, `--paper-dark` | #EADBB8, #CDB98E | Telegraph tape, wanted posters. |
| `--ink`, `--ink-dim` | #2E2015, #6B5440 | Text on paper. |
| `--noon` | #E8A33A | High noon only (the sun icon is always beside it). |
| `--good`, `--bad`, `--star`, wood, brass, parchment | as v1 | Always paired with an icon (✓, ✕, lock), so nothing depends on red against green. |

- **Team never depends on hue alone.** Your side is round (portrait rings, minimap heads, creeps, the level ring on world bars). The enemy is square (rounded-square frames and creeps, a square level badge). Orange against sky blue stays distinct under protanopia, deuteranopia and tritanopia. Low health is a white outline and bar length, never a colour change.
- **Type:** caption 13 bold caps with 1.5 spacing, body 15, title 18, value 24, display 36. The display face is a slab or serif. Georgia stands in for it in the mockup; use the project font until a licensed display font is picked. Tape text is 12.5 bold monospace caps. It is the one exception under 13, because it is printed on paper and short-lived. If it is hard to read in game, raise it to 13.
- **Spacing** 4 / 8 / 16 / 24. Radius 4 for panels, 2 inside. Panels are at 0.94 opacity, the scrim at 0.62, and the feed fades by age (1, 1, 0.85, 0.6, 0.38, 0.2).

## Icon set (every icon the HUD needs; all drawn in the mockup's `<defs>`)

- **Portraits (5):** Marshal (wide brim and star), Preacher (flat hat and collar), Tinkerer (goggles), Prospector (miner's helmet and beard), Outlaw (bandana). One silhouette each, tinted by a ring.
- **Abilities (5):** Fan the hammer (revolver cylinder), Hymn (bell), Chain lightning (bolt), Dynamite (stick and fuse), Ambush (knife).
- **Resources (5):** food (wheat), wood (log end), gold (star coin), people, enlisted (chevrons).
- **Score and match (9):** kills (crossed pistols), deaths (headstone), assists (lasso), creep score (tally notches), tower, Thunderbird, match clock (pocket watch), High noon (sun), gold lead (coin stack).
- **State (5):** respawn (hourglass), done (check), destroyed (cross), locked (padlock), alert (triangle).
- **Pings and calls (4):** push here (double chevron forward), fall back (double chevron back), take the boss (bird in a ring), guard here (sheriff star).
- **Town focuses (4):** Defensive (palisade), Aggressive (arrowhead), Healer (tonic bottle), Jungle (paw).
- **Build categories (5) and pieces (2):** Economy (money sack), Military (rifle), Defence (palisade wall), Support (lantern), Shop (store front); Wall, Gate.
- **Map (3):** camp (tent), Town Hall, tower (shared with score).
- **Items (10 placeholder families):** knife, coat, cartridge box, rifle, vest, tonic, coil, canteen, spurs, satchel. Tier is the slot frame, not the icon: basic is a plain well, mid a brass edge, big a double brass edge.

## Map language sheet

**Team colours and shapes.** Posse: rust orange, round. Ambush: sky blue, square. Neutral: bone #D9C9A0, outlined.

**Minimap** (200 × 200 inside the panel):
- Lanes are pale strips, and the arroyo is a darker winding band.
- Each Town Hall has its team's tint square.
- Heroes are 14 px heads: the hero's silhouette in a ring (yours) or a square (theirs). Dead heroes are hidden.
- Towers are 12 px tower glyphs in team colour. A fallen tower is grey with a cross and stays on the map.
- Camps are a 12 px tent. While a camp is respawning, a bone ring fills around it. Camps have no text.
- The Thunderbird pit shows a grey bird with the respawn time under it (13 px), or a brass bird while it is up.
- Pings are your team's calls: an ink-orange pin with the call glyph and one expanding ring, for 4 s. The same pin shows in the world and as a feed line ("You: take the boss").
- The camera frame is a 1.6 px cream rectangle.
- No fog of war.

**Health bars over units** (world space, always facing the camera):

| Unit | Size (px at 1080) | Segments | Extras |
|---|---|---|---|
| Hero | 64 × 7 | Light tick every 100 hp, heavy tick every 500 | Level badge left of the bar (ring for yours, square for theirs). Grit bar 64 × 2.5 under it. |
| Creep | 24 × 3 | none | Shown only when damaged. |
| Tower, Town Hall, building | 120 × 8 (hall 160 × 10) | Tick every 1000 hp | Shown when damaged. |
| Thunderbird | 160 × 10 | Tick every 1000 hp | Name above in caps. Neutral colour. |

The fill is always the team colour. Damage taken in the last 0.6 s shows as a trailing pale chunk, a bar convention worth keeping. The bar has a 1 px dark outline so it reads on sand and on wood.

## Implementation plan (Unity UI Toolkit)

Layout uses flexbox and absolute positions only: no grid, no blur, no `gap` (margins instead), no `calc`. The radial cooldown is a **generated mesh**: a small `RadialCooldown : VisualElement` that draws the remaining wedge in `generateVisualContent` with `Painter2D` (MoveTo centre, Arc, ClosePath, Fill). Minimap.cs already uses this API. The wedge is quantised to 60 steps, so it repaints at most 60 times per cooldown. A sprite sheet would need an atlas per size, so it is not used. World health bars stay quads in `QuadBatch` (OverlayView, HeroBars), with tick quads added.

### Step 0, scaffold (one worker, short, before the fork)

This step is the only one that touches the shared files.
1. **Hud.uxml.**
   - Add the containers `#team-column` (`#comp-readout`, the roster mount, `#event-feed`), `#score-header`, `#announce`, `#army-column` (`#army-header` and `#board-mount`), `#selection-slot`, `#shop-slot`, `#build-dock` (move `#resource-bar` and `#build-bar` into it), `#team-calls`, `#enemy-column` and `#scoreboard`.
   - Move the existing elements into them without renaming, so every `Q("name")` still works.
   - Add `<Style>` lines for four new, empty sheets: `HudMatch.uss`, `HudTeam.uss`, `HudMap.uss`, `HudBuilder.uss`.
2. **Hud.uss.** Add the new tokens to `:root`. Delete the old absolute positions of every moved element. Each region's box (the table above) goes in one block here, so the later chunks never set positions on the containers.
3. **HudController.cs.**
   - Register the new parts in `CreateParts`, as stubs: ScoreHeader, EventFeed, Announcer, Scoreboard, CompReadout, EnemyRoster, TeamCalls, HeroShopPanel.
   - Add a small `HudState` (builderCollapsed, shopOpen, scoreboardHeld, selection kind) with events.
   - Add the keys `` ` `` (collapse), Tab held (scoreboard) and G (shop), and the selection-slot switching.
   - In BoardPanel.cs, change the board key from Tab to B (line 612).
4. **Icons.** Export the mockup's symbols to 64 px PNGs in `Assets/Game/View/Art/Icons/`. Add `HudIcons.uss` with one `.icon-<name>` class per icon. It is read-only for the chunks.

### Then four parallel chunks (disjoint files)

| Chunk | Owns (edit only these) | Builds |
|---|---|---|
| **A. Follow the match** | new `ScoreHeader.cs`, `EventFeed.cs`, `Announcer.cs`, `Scoreboard.cs`, `MatchEvents.cs` (a View-side tick diff like Sim's MatchLog: deaths, towers, boss, High noon, calls); `EndingClock.cs`, `TownAlert.cs` (folded into Announcer); `HudMatch.uss` | Score header, tape feed with fade (`style.opacity` driven by age), poster banner with its queue, Tab scoreboard (rows are a `VisualElement` per hero; items reuse `.slot`). |
| **B. Heroes** | `RosterStrip.cs`, `HeroPanel.cs`, new `CompReadout.cs`, `EnemyRoster.cs`, `HeroPortrait.cs` (shared tile builder), `RadialCooldown.cs`; `HudTeam.uss` | Portrait tiles (`.roster-tile` gains `__portrait`, `__level`, `__grit`, `__ability`, `__respawn`, mirrored `.enemy` variant), serving-order mode (keeps v1's `serving` class), hero panel (`hero-panel__items` 2 × 3, `__stats`, `__ability`), comp read-out with focus meter. |
| **C. Map and world** | `Minimap.cs`, new `TeamCalls.cs`; `World/OverlayView.cs`, `World/HeroBars.cs`, `World/QuadBatch.cs`, `Art/Palette.cs`; `HudMap.uss` | Heads, tower and camp glyphs with timer rings, boss timer, ping pins and the call wheel, the camera frame; segmented bars with level badge and grit, the boss bar; team colours and shape coding in Palette (TeamRed becomes the ally orange, TeamBlue the sky blue). |
| **D. Builder** | `BuildBar.cs`, `BuyPanel.cs`, `WorkersPanel.cs`, `MarketPanel.cs`, `TargetBar.cs`, `WaveTimer.cs`, `BoardPanel.cs` (after step 0), `StarBadges.cs`, `ResourceRates.cs`, `FreeWorkersReadout.cs`, new `HeroShopPanel.cs`, `BuilderCollapse.cs`; `HudBuilder.uss` | Dock (resource strip with notice chips, five tabs, the focus tag and "wants" edge on buttons), army header with "Sets up:", board in the mount, building card with the focus line, Hero Shop shell (recommended row, path, catalogue, queue, shelf) against the Hero Shop sim when stream E lands. |

The order inside each chunk follows its table row. The chunks only share the tokens, the icons and the `HudState` events from step 0. Merge in any order. A last pass deletes rules in Hud.uss that nothing uses any more.

### Data the HUD needs that the Sim lacks today

- Kills, deaths, assists and creep score per hero. Killer attribution needs a "last hit by" on the unit.
- Grit (not designed yet).
- Comp definitions and town-focus points per building.
- Item recipes (stream E).

Chunk A can ship with deaths and towers only. Chunks B and D draw empty or hidden slots until the data exists.

## Recommended to drop or park

- **Grit bars and grit costs**, until grit is designed. Keep the slot, hidden.
- **Assists and creep score on the scoreboard**, until the Sim counts them. Show kills/deaths and gold.
- **Wall, Gate and the Support tab**, until those pieces are designed. They are shown dashed as planned.
- **The "Sets up:" line on the wave**, until waves are chosen for abilities. Keep it, because it is the north-star read-out.
- **The enemy comp line and enemy focus**, until comps exist in defs.
- **The tape's 12.5 px**, if playtest finds it hard to read. Use 13.
