# Handoff for another coding agent (written 2026-12-19)

"Age of Villages": Unity 6 (6000.7.0f1, URP, UI Toolkit) Wild West RTS/MOBA. Read this file first, then
`docs/superpowers/STATUS.md`, `docs/superpowers/LATER.md` and
`docs/superpowers/specs/2026-12-17-full-game-roadmap.md`.

## Rules from the owner (binding)

- Ask before any push, and before any merge into `main` or `integration/night2`. Each yes covers one push.
- New ideas go into `docs/superpowers/LATER.md`; build only what was asked.
- The simulation (`Assets/Game/Sim`) is deterministic plain C#. Every tunable number lives in JSON under
  `Assets/Game/Data/Resources`. The test `BotTests.ATeamOfOneOnThreeLanesStillEndsAt9637` must keep passing, and
  existing layouts must play unchanged.
- At least 60 frames per second, also on low-end machines.
- Original Western style. No downloaded assets, no generated images, nothing copied from another game, no names
  from published role-playing settings. The three Vitroseau maps in `docs/superpowers/reference/` are the owner's
  own work and may be used in the game.
- Never `git stash`. Stage by path. Do not delete untracked files you did not create.
- North star: everything serves the hero. Waves support the hero's abilities, the economy pays for the hero's
  build, the town is designed around the hero team.

## Where things are

The project lives on an external disk. Folders (git worktrees of one repository, `hrozno2/age-of-villages`, private):

| Folder | Branch | State |
|---|---|---|
| `/Volumes/RBP-Mac/unity/rts city` | `integration/night2` | The owner's Unity Editor opens this one. At `aff7605` (pushed). Its `ProjectSettings/ProjectSettings.asset` has the Editor's own uncommitted change; leave it. |
| `.worktrees/stream-a` | `feature/hero-paths` | Main working branch. `aff7605` plus four docs-only commits, not pushed. Run Unity tests and builds from here, never from the main folder while the Editor is open. |
| `.worktrees/gemini-campaign` | `gemini/campaign` | Campaign and weather, written by Gemini and then a local model. NOT reviewed, NOT merged. See below. |
| `.worktrees/local-weather` | `local/weather` | Empty; weather was built on `gemini/campaign` instead. |

A public repository `hrozno2/age-of-villages-playtest` holds only a readme, the v0.2.0 release builds and issues.

## Tests

- Simulation: `bash Tools/sim-test.sh` (about 15 minutes), or with `--filter "FullyQualifiedName~Name"`.
  On `feature/hero-paths`: 750 passed, 0 failed, 3 skipped. On `gemini/campaign` (run by the owner on
  2026-12-19, before the last two commits there): 758 passed, 0 failed, 3 skipped.
- Unity EditMode and PlayMode: run in `.worktrees/stream-a`. After a Unity run, restore what it dirties:
  `git checkout -- Assets/Settings ProjectSettings docs/superpowers/mockups`. Unity creates `.meta` files for new
  scripts; commit them.
- Builds: `bash Tools/build-release.sh <version>` from `.worktrees/stream-a` (about 15 minutes, three platforms).

## What is done and proven

- Races pass (`aff7605`, pushed): four races with one trait each (`Assets/Game/Sim/Race/RaceSystem.cs`, the
  "races" block in `defs.json`), a three-step skirmish setup (ground, people, flags), faction text naming the
  Vitroseau nations, two playtest fixes (retreating figures face where they walk; hit buildings ping the
  minimap), compiler warnings from about 250 to 23. Sim and EditMode green; PlayMode green except that the full
  PlayMode suite was not rerun after the last four test fixes (those four pass alone).

## What is not done or not proven

- No build contains the races pass; the playtest release is still v0.2.0.
- The three-step setup and race cards have never been looked at on screen.
- Race trait numbers (8%, 8%, 10%) are first guesses, not balance-tested.
- All four races still use the human figures and buildings.
- Fog of war: written up in `LATER.md`, not started; one open question to the owner (view-only, or bots blind too).
- "Own heroes not always visible on the minimap": cause not found.

## The `gemini/campaign` branch (needs review before merge)

Brief: `docs/superpowers/prompts/2026-12-18-gemini-campaign.md`. Notes left by the models are next to it.

- Sim and data, covered by passing tests: territories redrawn onto the Vitroseau map; discoveries and an
  eight-step story spine ending in the Outer Cabals; a weather rules layer (`Assets/Game/Sim/Weather`), copied
  from the race layer; a campaign balance report (`docs/superpowers/prompts/campaign-balance-report.md`): over
  200 auto-played campaigns the four factions win 45 to 54 each and the last spine step is reached in 199.
- View, NEVER COMPILED: about 1,400 lines in `Assets/Game/View/Campaign/` and
  `Assets/Game/View.Tests/CampaignScreenTest.cs`. A local 35B model wrote them without Unity. Expect compile
  errors; it invented at least one type before. "Fight it" (launching a skirmish from a campaign battle and
  feeding the winner back) is deliberately not built.
- Review order: read the sim diff against `feature/hero-paths`; check the story text (it is the owner's world);
  open Unity on a copy of the branch, fix compile errors, run EditMode and PlayMode; then merge sim and data
  first, the screen second. Weather and campaign are mixed on the one branch.
- Not yet done there: five of six extra discovery tests, weather per campaign landscape, a race and weather
  balance report. Prompts for these exist in the owner's chat history, one small job per session.

## Planned, in order (nothing started)

1. Review and merge `gemini/campaign` as above.
2. Race looks: figures first, then buildings; orcs of Bomyardia's south first (pistols that throw a fist).
3. Landscape skirmish maps from `docs/superpowers/reference/vitroseau-regional.webp`, with weather per landscape.
4. Teams, multi-base maps (triangle, square), LAN play: last section of the roadmap.

## Working with the local model

It holds one small job at a time. Queued prompts and three-part prompts were dropped. Its "verified" means
"read", not "compiled". Give it jobs whose result a test run proves, and check `git log` after each.
