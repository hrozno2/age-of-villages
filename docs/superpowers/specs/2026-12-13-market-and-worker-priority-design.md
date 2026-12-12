# Marketplace and worker priority — design

**Why.** In a playtest (2026-12-12) the player ran out of gold with 1,218 wood unused and a half-staffed
gold mine, and had no way to act on either. Two additions give the player that control without breaking the
premise that you steer the town and people sort themselves out.

**Approaches considered.** (a) Train workers at the hall and assign them by hand — most control, but adds a
second unit type and per-worker management; rejected. (b) Per-building priority — one click, people still
sort themselves out; chosen. (c) Marketplace building for converting surplus — chosen alongside (b), since it
solves a different problem (surplus with no use, and a fallback when the enemy holds the capture points).

## 1. Worker priority

- Every building has a priority: **High**, **Normal** (default) or **Off**.
- New command `SetPriority(buildingId, priority)`; refused for buildings the player does not own, unknown
  ids, and the town hall. Invalid commands change nothing.
- `EconomySystem.AssignWorkers` fills High buildings first (list order), then Normal (list order). Off
  buildings get 0 workers. Everything else about staffing is unchanged.
- Off only withholds workers. A building that needs workers to function (producers, the generator, the
  marketplace) stops; buildings whose effect does not depend on staffing today keep it. Say so in the UI
  ("Off: releases its workers").
- The priority is match state: in `Match.Checksum`, reset on restart.
- UI: the selected-building info card gets three buttons, High / Normal / Off, with the current one
  highlighted, and a small marker over High and Off buildings in the world so the state is visible without
  selecting. Buttons are disabled when the match is over or paused.
- Bot: unchanged (it does not set priorities).

## 2. Marketplace

- New building `market` ("Marketplace"): 2x2, costs wood only (so a player with no gold can still build
  it), needs 1 worker, build hotkey V. Values in defs.json: costWood 120, costGold 0, hp 450, workers 1.
- New command `Trade(marketBuildingId, give, get)` where exactly one of give/get is Gold and the other is
  Wood or Food.
  - Selling: `rules.marketLot` (100) of wood or food → `rules.marketSellGold` (25) gold.
  - Buying: `rules.marketBuyGold` (60) gold → `rules.marketLot` (100) of wood or food.
  - Refused unless the market is the player's, complete, staffed (Workers >= its def workers), off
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
- priority: High fills before earlier-built Normal; Off gets none and its workers go elsewhere; default is
  Normal; invalid SetPriority commands change nothing; checksum differs when a priority differs.
- market: sell and buy move exactly the defs amounts; refused when not owned / incomplete / unstaffed /
  cooling down / cannot pay; cooldown expires; checksum covers cooldown; rules validation.
- bot: existing bot-versus-bot and mirror tests still finish inside their bounds; report end ticks before
  and after. Do not retune other numbers to make them pass — report instead.

View (PlayMode): setting priority through the info-card buttons changes staffing; a trade through the
market buttons changes the resource bar.

## Not in this change

Per-worker assignment, dynamic prices, trading with other players, bot use of priorities.
