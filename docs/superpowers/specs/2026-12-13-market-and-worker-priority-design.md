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
