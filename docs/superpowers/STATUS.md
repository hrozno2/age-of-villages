# Status — where the build stands

Updated 2026-12-13. Branch: `feature/market-and-priority` (pushed). `main` holds the original proof of concept plus the gold change.

## Built on this branch
- Hand-assigned workers per building (− / +, Fill / Empty, free-worker count, short-staff markers) — reviewed, approved.
- Marketplace (sell 100 wood/food for 25 gold; buy 100 for 60 gold; 10 s cooldown per market) — reviewed, approved.
- One-lane map (default; `MatchRunner.Layout` switches to ThreeLanes), minimap, Defend town with under-attack alert, automatic enlisting, passive-only resource rates, build bar with four tabs (F1–F4, 1–9) — built, review pending.
- Tests at last run: EditMode 228 passed, 3 ignored; PlayMode 17 passed.

## Known problems
- Bot matches run long: on the one-lane map 4 of 6 bot-vs-bot cases end at 25,800–27,900 ticks (43–46 min); one three-lane mirror never ends. Three bot tests are ignored with their numbers. Expected to change when lane towers and heroes arrive; not retuned.
- Whether a human match lasts 20–30 minutes is still unproven.
- Fix list from the workers/marketplace review:
  1. A worker the player frees with − is taken next tick by any untouched short building; freed workers should stay free. Add an "Auto" button to return a hand-set building to automatic.
  2. Market staffing check reads last tick's workers.
  3. Worker card shows staffed count while − / + change the assigned count (differs when unpowered).
  4. Missing test: hand-set building keeps its people when it loses power.
  5. Small test and per-tick allocation tidy-ups.
  6. The bot builds a Marketplace but never trades.

## Designed, not built (docs/superpowers/specs/, dated 2026-12-13)
- `hero-and-walls-design.md` — AI hero, preference dials, lane towers, walls and gates.
- `moba-tropes-design.md` — hero teams (3v3 / 5v5), personalities, praise/flame, chat, Hero Shop with recipes and shopkeeping, points become towers, base defence structures and doctrines, refreshed three-lane map, layout synergies and districts.
- `water-upgrades-snowball-design.md` — water and irrigation, building levels, point income taper, hall abilities (its Blacksmith-upgrades section is superseded by the Hero Shop).

## Suggested next step
A playable slice: one team of three heroes on the one-lane map, towers replacing points, a Hero Shop with about a dozen recipes and price-setting, and chat. Play it before building the rest.

## Working on another machine
Unity 6000.7.0f1. Open `Assets/Scenes/Match.unity`, press Play. Close the Editor before running `unity test` from a terminal.
