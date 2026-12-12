# Marketplace and worker assignment — design

**Why.** In a playtest (2026-12-12) the player ran out of gold with 1,218 wood unused and a half-staffed
gold mine, and had no way to act on either. Two additions give the player that control without breaking the
premise that you steer the town and people sort themselves out.

**Approaches considered.** (a) Train workers at the hall as a second unit type — rejected. (b) Per-building
priority (High / Normal / Off) — first choice, then replaced at the owner's request (2026-12-12) by (c).
(c) Worker assignment per building, Frostpunk style — chosen: the player says how many people work where, and
a player who never touches it gets today's behaviour. (d) Marketplace building for converting surplus — chosen
alongside, since it solves a different problem (surplus with no use, and a fallback when the enemy holds the
capture points).

## 1. Worker assignment

- Every building that takes workers has an **assigned** count, 0..its def `workers`. The player changes it on
  the selected-building card with − and + (one person) and Fill / Empty, shown as worker pips and "2 / 3".
- New command `SetWorkers(buildingId, count)`; refused for buildings the player does not own, unknown ids,
  counts out of range, buildings that take no workers, sites not yet finished, and raises with too few free
  workers. Invalid commands change nothing. A command marks the building **hand-set**.
- A newly completed building is assigned as many workers as are free at that moment, up to full.
- Free workers = Population − Enlisted − sum of assigned. The HUD shows "free N" beside workers / people /
  housing, in the warning colour at 0 while any building is short. + and Fill are disabled when no worker is
  free; the player frees one by pressing − elsewhere.
- When people are lost (starvation, enlisting) and assigned exceeds what is available, workers come off the
  last-built building first, one at a time, until it is empty, then the next; those buildings show as short.
  Returning people are not re-assigned to hand-set buildings: they join the free pool and a HUD note says
  "N free workers - select a building and press +". Buildings never adjusted by hand keep topping up from the
  free pool in list order, so a player who never touches the buttons gets the old behaviour. An untouched
  building that needs power and has none holds no one (as before); a hand-set one keeps its people waiting.
- A building is staffed by its assigned people while complete (and powered, if it needs power). It works in
  proportion to its staffed workers as before: producers scale; the generator and the marketplace need full
  staffing.
- Assigned and hand-set are match state: in `Match.Checksum`, reset on restart.
- A marker in the world (pips) over the player's finished buildings that are short of workers.
- The card explains a producer's output plainly: "Makes 30 gold a minute now · 90 when fully staffed · +50%
  when powered", one entry per Output modifier in its def.
- Bot: never sends SetWorkers; its buildings stay untouched and fill themselves.

## 2. Marketplace

- New building `market` ("Marketplace"): 2x2, costs wood only (so a player with no gold can still build
  it), needs 1 worker, build hotkey V. Values in defs.json: costWood 120, costGold 0, hp 450, workers 1.
- New command `Trade(marketBuildingId, give, get)` where exactly one of give/get is Gold and the other is
  Wood or Food.
  - Selling: `rules.marketLot` (100) of wood or food → `rules.marketSellGold` (25) gold.
  - Buying: `rules.marketBuyGold` (60) gold → `rules.marketLot` (100) of wood or food.
  - Refused unless the market is the player's, complete, staffed (its assigned worker is present: Workers >= its def workers), off
    cooldown, and the player can pay. A refused trade changes nothing.
  - Each market has a cooldown of `rules.marketCooldownTicks` (100 = 10 s) after a trade, so more markets
    trade faster. The cooldown counter is building state, in the checksum.
- All four numbers live in defs.json rules and are validated as positive.
- UI: selecting a marketplace shows four trade buttons with the exact exchange on each ("100 wood → 25
  gold"), disabled with a reason when unaffordable, unstaffed or cooling down, plus a cooldown bar.
- Placeholder model in the existing procedural style: an open stall with striped awning, crates and a
  scale, readable as a market at default zoom; team colour on the awning.
- Bot: when it owns a staffed market, has under 100 gold and over 400 wood, it sells wood. Add a market to
  the end of each build order. No other bot change.

## Tests

Sim (EditMode), each written first and seen to fail:
- workers: a new building takes free workers up to full; SetWorkers raises / lowers within range and is
  refused out of range / not owned / takes no workers / unfinished / no free worker; lowering one building
  frees a worker another can take; losing people removes from the last-built first; hand-set buildings do not
  refill, untouched ones do; checksum covers assigned and hand-set.
- market: sell and buy move exactly the defs amounts; refused when not owned / incomplete / unstaffed /
  cooling down / cannot pay; cooldown expires; checksum covers cooldown; rules validation.
- bot: existing bot-versus-bot and mirror tests still finish inside their bounds; report end ticks before
  and after. Do not retune other numbers to make them pass — report instead.

View (PlayMode): − and + on the info card change the building's staffing and the free readout; a trade through the
market buttons changes the resource bar.

## Not in this change

Training workers as units, dynamic prices, trading with other players, bot use of worker assignment.

# Round 2 (2026-12-13)

Built in this order: 6, 7, 3, 4, 8, 9. Section 5 (splitting the army across the three routes, hotkey G, route
headers) was dropped and is not in the game.

## 6. One-lane map (the default)

- `MapGenerator.Create(MapLayout, seed)` makes either layout; `MapDef.Layout` says which. `ThreeLanes` is the
  original map, unchanged. `OneLane` keeps the same two build zones (hall, forest, fertile soil, gold veins) and
  joins them with a dirt road along the diagonal, five tiles wide, with a wider dirt shoulder. The ground off the
  road is 30% forest, which costs double to cross. The map is mirrored for fairness.
- Three capture points on the road: (30,30), (48,48), (65,65). The target bar names them Near / Centre / Far by
  distance from the viewer's hall; on `ThreeLanes` they stay West / Centre / East.
- `MatchRunner.Layout` (default `OneLane`) picks the map; Play again keeps it. The road view draws one segment
  between the halls.
- Tests: every map test runs on both layouts; the new ones check the zones match, the points lie on the line
  between the halls, the lane is dirt, and the halls can reach each other.

## 7. Minimap

- Top-left of the HUD, 176 reference pixels (about 200 at 1080p), in a wood frame. A terrain texture
  (2 px a tile: ground, forest, fertile soil, gold veins, road, both build zones outlined) is made once per map.
  It is rebuilt when the map changes (Play again).
- Over it, redrawn five times a second with Painter2D: buildings as team-coloured squares (sites paler), units
  as rimmed dots, capture points as rings in the owner's colour (grey when neutral), and a ring round the human's
  march target. Town halls are separate marks ("minimap-hall-N"). The camera's view (the screen corners cast
  onto the ground) is redrawn only when the camera moves. `Ping(world)` draws a short expanding ring.
- Press or drag moves the camera there (`RtsCamera.LookAt`). The minimap takes the pointer, so nothing behind it
  is placed or selected.
- PlayMode tests: a mark for each hall in the right place, click and drag move the camera to the matching ground
  point, a click while placing places nothing.

## 3. Defend town

- A third kind of target: `Targets.Home(s) = Points.Length + 1` (`Targets.EnemyTown` = Points.Length).
  `SetTarget` accepts `0..Targets.Count - 1`.
- Each board slot has a guard spot on a square ring three tiles out from the hall's footprint, spaced evenly
  round it. The front row faces the map centre. A spot moves to the nearest free tile in the zone if a building
  stands on it, and never sits on the tiles right beside the hall (where the builder walks).
- Outside the zone, a defending unit follows a field to the nearest spot. Inside it, the unit follows a field to
  its own spot, over the zone only. Spots and guard fields are cached by occupancy version and are not state.
- While defending, combat considers any enemy unit inside the build zone, at any distance, and outside the zone
  only what is already in range. Movement never chases a target outside the zone.
- View:
  - The first target button is Defend (hotkey H, a shield in the team colour).
  - The overlay rings the player's own hall.
  - `TownAlert` shows TOWN UNDER ATTACK while an enemy unit is in the zone or the hall lost health in the last
    50 ticks. Meanwhile the Defend button pulses and the minimap pings the nearest attacker every 3 s.
- Tests (EditMode):
  - target validity
  - walking home and holding on distinct tiles off the door ring
  - new waves stay home
  - engaging an enemy in the zone
  - not chasing one out
  - switching back sends the army out
  - determinism with the read-only queries, the alert query and the checksum

  Tests (PlayMode): the Defend button sets the target, and the alert shows and clears.

## 4. Automatic enlisting

- Per player and unit def, `TokensSeen` and `HeldBack`, both checksummed. Each tick, before `Board.Refresh`, a
  gain in owned tokens adds to `HeldBack`. Each waiting token goes into the first empty slot of the unit's
  `preferredRow`, then the middle row, then the other row, left to right. It does so only while
  `Population - Enlisted - 1 >= autoEnlistMinWorkers`.
- `HeldBack` never exceeds the spare tokens, so a token the player places or loses stops waiting. When the board
  is full, nothing waits. A slot the player clears is never refilled.
- defs: `preferredRow` is Front for deputy and rider, Back for gunslinger and sparker.
  `rules.autoEnlistMinWorkers` is 6. Both are validated.
- The board hint says recruits join by themselves and can be rearranged. The note says "N recruits waiting —
  not enough workers". The bot only places spare tokens, so it never double-places.
- Bot effect: the three-lane order-0 mirror match no longer finishes. It stays level past 60000 ticks; it ended
  at 18807 before. That case is ignored in the tests, with the numbers, and is not retuned.

## 8. Passive resource rates

- `EconomySystem.RatePerMinute(state, defs, player, resource)` returns milli-units a minute, read-only:
  - output as staffed now
  - plus `pointGoldPerMinute` for each point held (gold)
  - minus what the people eat (food)
  - minus the burn of each running generator (wood: complete, staffed, and the town has wood)

  Spending is not a rate. Nothing uses water yet, so there is no water term.
- `ResourceRates` (view) shows it under each stock, once per tick. It replaces the 10-second stock sampling, so
  a purchase no longer shows as a dip.

## 9. Build bar with categories

- Each building has a `category` (Town, Economy, Military, Defence), validated. The smithy moved after the Tesla
  Workshop in defs.json so that Military reads in the designed order. Bot end ticks are unchanged.
- `BuildBar` (its own class): tabs on F1–F4 or by click; the open tab's buttons use 1–9 in order and show their
  number. Buttons are 214 px wide, with untruncated names and a one-line description. The letter hotkeys
  (0, Z, X, C, V) are gone.
- PlayMode tests: the tabs and their keys, each tab's buttons and numbering, names that fit, a click placing
  from the Military tab, and the widest tab fitting at 1280 × 720.
