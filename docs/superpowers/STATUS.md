# Status — where the build stands

Updated 2026-12-13. `main` holds lane towers and the hero core, merged locally and **not pushed**.

## Where we are going
The master design is approved: `specs/2026-12-13-builder-behind-the-team-master-design.md` (a 5v5 hero match
that plays itself on a three-lane map; the player builds the town that supports the team). The owner chose a
**smaller first cut**; everything else waits on `LATER.md`, with its two rules (park new ideas; play before
adding).

**Round 0 (shared shapes) is complete and reviewed** on branch `feature/first-cut` (local, not pushed): sim 325 passed,
3 ignored; PlayMode 26. The three streams are next, each from its own plan in `plans/`
(`2026-12-13-stream-a-map-and-lanes.md`, `-stream-b-hero-team.md`, `-stream-c-town-tech.md`), one git worktree per
stream, merged back one at a time. The build ledger is in `.superpowers/sdd/2026-12-13-round0-shared-shapes/progress.md`
(not in git).

**The three streams, paused on 2026-12-13 for usage (5-hour window full; weekly 85%, stop agreed at 90%).**
Each stream is on its own branch in a worktree under `.worktrees/`, forked from `feature/first-cut`. Nothing is merged yet.
- Stream A, `feature/stream-a-map-and-lanes`: tasks 1 to 5 of 7 built (terrain, lane routing, per-lane shield,
  High noon and Sundown, spawn side fix and the Badlands proof). Tasks 1 to 4 reviewed; task 5 not reviewed.
  Left: 6 (view at 128 x 128, lanes drawn, ending clock), 7 (docs). Sim tests 372 passed, 3 ignored.
- Stream B, `feature/stream-b-hero-team`: tasks 1 to 3 of 7 built and reviewed (five heroes, bonds, abilities and stun).
  Left: 4 (hero AI), 5 (recall, bot, proof), 6 (roster strip, hero panel), 7 (docs). Sim tests 353 passed, 3 ignored.
- Stream C, `feature/stream-c-town-tech`: tasks 1 to 3 of 7 built (hall tiers and levels, research and tower upgrades,
  star fusion). Tasks 1 and 2 reviewed; task 3 not reviewed. Left: 4 (bot buys tech), 5 and 6 (the Buy card, fuse
  control, stars shown), 7 (docs). Nothing of town tech is visible in the game until 5 and 6. Sim tests 381 passed, 3 ignored.
- Rule made while building: bonds, abilities and the new hero AI apply only on maps with lanes (Badlands); the two old
  layouts play exactly as before.
- Found: bot-versus-bot Badlands matches (one hero a side, no tech) all run to Sundown at minute 40. Re-measure after the merge.
- To resume: each worktree has a ledger at `.superpowers/sdd/<plan name>/progress.md` (not in git) with the next step,
  every ruling and the deferred minors; `.superpowers/sdd/stream-common.md` is the brief every implementer reads.
  Merge order when done: A and C before B. Then flip the default layout to Badlands and re-run all suites.

## Built before the lane towers
- Hand-assigned workers per building (− / +, Fill / Empty, free-worker count, short-staff markers) — reviewed, approved.
- Marketplace (sell 100 wood/food for 25 gold; buy 100 for 60 gold; 10 s cooldown per market) — reviewed, approved.
- One-lane map (default; `MatchRunner.Layout` switches to ThreeLanes), minimap, Defend town with under-attack alert, automatic enlisting, passive-only resource rates, build bar with four tabs (F1–F4, 1–9) — built, review pending.
- Tests at last run: Sim (plain .NET, Tools/sim-test.sh) 241 passed, 3 ignored; PlayMode 17 passed.

## Built on feature/lane-towers
- Lane towers on the one-lane map: two a side (outer, inner), in order before the hall, 75% less damage while the one in front stands, 150 gold bounty, no capture points there, target bar Push and Defend, towers cannot be placed. The three-lane map is unchanged.
- The hero core (The Marshal): levels 1-10, purse, respawn, regeneration and Saloon heal, stance (Bold / Steady / Careful) and focus (Push / Hunt / Take points / Guard), hero panel, `Space`, minimap ring, creeps at 60%, lane towers shoot creeps first and punish a hero who hits their hero, 80 gold tower purse.
- Tests at last run: Sim (plain .NET) 296 passed, 3 ignored.

## Bot matches, measured without a cap (end ticks; winner in the test output)
| Case | One lane | Three lanes |
|---|---|---|
| Bot vs idle, order 0 / 1 / 2 | 13070 / 23535 / 26059 | 9637 / 10268 / 11007 |
| Bot vs bot, seed 1 / 2 / 3 | 20995 / no winner by 60000 / 58904 | 22338 / 16989 / 21489 |
| Same order, order 0 / 1 / 2 | none by 60000 (all three) | 20598 / 15239 / 16318 |

One tuning pass on the lane towers (hp 5000/7000 to 3000/4500, damage 40 to 30) fixed some and broke vs bot seed 1 (20995 to 36764), so it was reverted; the defs are unchanged. On the one-lane map vs idle orders 1 and 2, vs bot seeds 2 and 3, and the three one-lane mirrors are ignored tests with their numbers. The three-lane mirrors (orders 0, 1, 2) all finish and run live.

## Known problems
- One-lane bot matches run long or stall (table above); three bot tests are ignored with their numbers (the one-lane vs-idle slow orders, vs-bot slow seeds and mirrors). Not retuned: the bot does not play the hero or the towers on purpose yet.
- A retreating hero at home never fights back (a fight-back variant stalled bot matches).
- A Steady or Careful hero walks into the range of an unguarded enemy tower and takes fire (a hold-outside-range variant stalled a mirror match). Parked (I2): the same hero can also stand beside a building that blocks its way under an unguarded enemy tower and attack nothing.
- Barracks are not in the tower order yet (they do not exist).
- Whether a human match lasts 20–30 minutes is still unproven.
- Open from the reviews: the bot builds a Marketplace but never trades; the vacuous "nothing placed" check in
  MinimapTest.AClickOnTheMinimapPlacesNothing; screenshots defend-alert.jpg and one-lane-map.jpg show the old
  build bar and board hint.

## Designed, not built (docs/superpowers/specs/, dated 2026-12-13)
- `hero-and-walls-design.md` — walls and gates (the AI hero, dials and lane towers are built; the shop and gear are not).
- `moba-tropes-design.md` — hero teams (3v3 / 5v5), personalities, praise/flame, chat, Hero Shop with recipes and shopkeeping, points become towers (built on the one-lane map), base defence structures and doctrines, refreshed three-lane map, layout synergies and districts.
- `water-upgrades-snowball-design.md` — water and irrigation, building levels, point income taper, hall abilities (its Blacksmith-upgrades section is superseded by the Hero Shop).

## Suggested next step
See "Where we are going" at the top, and `LATER.md` for the order after the first cut.

## Working on another machine
Unity 6000.7.0f1. Open `Assets/Scenes/Match.unity`, press Play. Close the Editor before running `unity test` from a terminal.
