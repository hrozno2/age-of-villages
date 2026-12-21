# Four quality phases (owner's process, 21 December 2026)

One phase at a time. A phase ends when its fixes are reviewed, merged and green, and its summary is written here. Then the next one starts.

## Roles

| Role | May | May not |
|---|---|---|
| Lead (the main session) | give out work, settle disputes between critics, merge, keep the gates | write all the code itself |
| Playtester | run bots, keep logs, seeds and pictures | change code, judge |
| Critic | read logs, pictures and menus against `GAME-PLAN.md` and the approved look; hand in ranked tables with proof for every line | change code, guess |
| Creator | make one narrow fix on its own branch, short and flat code, push the branch | merge its own work |
| Reviewer | read the diff for bugs, edge cases, tangled code and bloat before the lead merges | change code |

Every finding needs a seed, a log line or a picture. Every fix is proved on the seed that failed.

## Cheap by habit

- Bots run by script on GitHub's machines (`Tools/cloud-rules.sh`), not by an agent watching them. A bot that hangs is ended by its watchdog.
- Critics hand in tables, not prose. Creators get one narrow task each.
- Pictures are scaled down or cropped before anyone looks at them; never a full 4K frame.
- Phase 4 looks only at what phases 1 to 3 changed, and only after the tests pass.

## Phase 0: land what is under way (added by the lead)

Bots that see like the player, the acts, builds that finish, fair maps, heroes that overtake and the last battle's stutter all change how a match plays. Bots measured before they are in would report faults that no longer exist, and miss new ones.
Gate: all lanes merged, full rules suite and Unity checks green, 0.3.2 or later released.

## Phase 1: bot crawl (rules, balance, dead ends)

- Where: campaign (4 factions, 3 difficulties), skirmish (14 maps, all peoples and weathers), every lesson.
- Player profiles: generalist, rush, hoarder, turtle, diplomat (settles before it fights). For lessons also a clumsy newcomer who closes panels, presses Esc, waits, clicks beside the button and does steps out of order. The owner found five lesson faults in one sitting that way; no bot had.
- Log per decision: tick, state, options, choice, reason, stocks; for the enemy also attack, retreat, reinforce, accept or refuse a settlement, with the odds it saw.
- Watchdog: no change of state for N (match: 3 minutes of game time; campaign: 5 turns; lesson: 60 seconds after the asked action) ends the run as `SOFT_LOCK` with state, seed and stack.
- Critics' first questions: does a side that cannot win accept a settlement? Is hero gold spent? Are comebacks earned? Does anything wait for ever?
- Gate: failing seeds rerun and pass; 0 soft locks in 500 matches, 120 campaigns and 20 runs of each lesson and profile.

## Phase 2: menus, paths and gauges

- Every screen: `Screen | Button | Click path | Precondition | Issue | Fix`. Known: in the campaign you must press Attack to settle.
- Text that a picture says better: chance to win, threat (the Dread), what a wave costs, how likely a settlement is.
- Gauges must not look like a car's dashboard (owner, 20 December).
- Gate: table worked off from the top, no path longer than needed, `HudLayout`, `CampaignScreen`, `MenuFlow` green.

## Phase 3: pictures

- Downscaled pictures: menu, campaign map, early, middle and late town, fights, all 14 maps. Compared with the approved town picture and `MAP-REVIEW.md`.
- Worst first: light, ground, clarity, overlaps, cut text, contrast, things that do not belong together.
- Gate: no overlap or cut text at 1366x768 and 1920x1080; every map at 7 of 10 or better; frame rate still within `PERF-TARGET.md`.

## Phase 4: lean code

- The whole diff of phases 1 to 3: dead code, doubled helpers, needless layers out; long-winded parts short.
- Gate: results identical (golden rows, pin), all tests green, final build and smoke test, pushed; report with fixes, open risks and lines removed.

## Log

| Date | Phase | Result |
|---|---|---|
| 21 Dec | 0 | under way: nine lanes |
