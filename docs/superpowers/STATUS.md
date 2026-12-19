# Status — where the build stands

Updated 2026-12-16. `main` holds lane towers and the hero core, merged locally and **not pushed**.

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

**The first cut is built and merged on `feature/first-cut` (2026-12-13, local, not pushed), in prototype mode.**
Pressing Play starts the three-lane Badlands map with five bot heroes a side, lane rules (High noon from minute 20,
Sundown at minute 40) and town tech (hall tiers, building levels, research, tower upgrades, star fusion) on screen.
Tests: sim 480 passed, 3 ignored; EditMode the same; PlayMode 40. The two old layouts play exactly as before.
- Prototype mode (owner, 2026-12-13): build fast to find the core loop, then rebuild properly. Each stream had one
  review; the integration pass and the hero stream's last three tasks had none. Docs tasks were dropped.
- Measured, bot versus bot, 5v5 with tech, six matches: two end with a hall destroyed (minutes 26 and 37), four at
  Sundown; 2 to 5 towers lost a side; heroes spend 50 to 75 percent of their time on a lane or fighting.
  `BadlandsTeamMeasure` in the sim tests prints these numbers; tune in `defs.json`.
- Known and open: an open hall is rarely attacked because defenders swarm home; an outer tower can fall by minute 4;
  Steady heroes above 60 percent hp act almost like Bold ones; taking a Smithy's workers away cancels its forge;
  Sundown counts raw structure health, so levelling the hall helps win it; nobody has looked at the Badlands view,
  the new hero models or the star and pip symbols on a real screen.
- Added the same day after the owner's first playtest: save and load with match logs and `Tools/match-report.sh`;
  neutral camps, the Thunderbird boss and the jungling Outlaw. Tests now: sim 491 passed, 3 ignored; PlayMode 42.
  Bot versus bot, six 5v5 matches: five end with a hall destroyed (minutes 18 to 25), one at Sundown; seat 0 won four.
- **PAUSED 2026-12-13 evening by the owner ("have to go now so pause to resume later"). All agents stopped.**
  Merged and tested on `feature/first-cut`: save/load and logs, camps and the Thunderbird, the Hero Shop
  (sim 502 passed, 3 ignored at the shop merge). Also committed here since: QA findings
  (`qa-2026-12-13.md`), one QA fix (rotating heroes, I2) and a harness addition; the sim suite has NOT been
  run since those two commits, and the Unity suites have not been run since the shop merge.
  Unfinished work is saved as one "WIP" commit on each branch, none of it tested as a whole:
  - `feature/team-comps` (.worktrees/stream-b): 3 new heroes, 3 comps, town focuses, read-out. EditMode had just
    passed (501); PlayMode and the harness matrix were running.
  - `feature/support` (.worktrees/support): walls, gates, town layout. Mid-way, waiting on a test run.
  - `feature/chat` (.worktrees/chat): support buildings, team calls, grit. Built; third tuning round, full suites,
    Unity run (.meta files missing) and smoke tests still owed. Healer plan was too weak (3 of 12 wins).
  - `feature/gathering` (.worktrees/stream-c): gathering from the map. Mid-way, waiting on a test run.
  - `feature/visuals` (.worktrees/visuals): world visuals pass. Mid-way; was about to take screenshots.
  - `wip/qa-fixes`: QA fix I3 (mode dwell) half done, with a scratch test file to delete. Still to do from the
    list: I3, I7, I8, M1, M5. Balance items I1, I4, I5, I6, I9 wait for one tuning pass after all merges.
  To resume: for each branch start a fresh agent in its worktree with the round's brief (the swarm layout and
  each round's scope are in `.superpowers/sdd/2026-12-13-round0-shared-shapes/progress.md`, section SWARM; the
  owner's direction is in `LATER.md`, "North star"), telling it to continue from the WIP commit: read the diff,
  finish, run all suites, commit. Then merge one at a time (comps, support buildings, walls, gathering, visuals),
  link items/buildings/walls to comp focus tags, fix the bot's wood shortage (never reaches hall tier 2), one
  balance pass, then build the HUD from `mockups/hud-layout-v2.*` once the owner approves it.
- **2026-12-15 01:50: stopped on the 5-hour usage limit.** Everything built overnight is combined on branch
  `integration/night` (1d6eeb7) in `.worktrees/integration`: Hero Shop, gathering, sound, new HUD, train, visuals,
  walls and gates, support buildings/team calls/grit, morale and chat, team comps (8 heroes), menus and tutorial,
  QA fixes. Suites were green just before the last (clean) menu merge: sim 558/3/0, EditMode 558, PlayMode 61/61;
  the menu merge itself is not yet tested as a whole. `feature/first-cut` in the main folder does NOT have this
  yet. Not balanced: see the NEXT list at the end of `.superpowers/sdd/2026-12-13-round0-shared-shapes/progress.md`.
- **2026-12-15 09:10: the overnight build is on `feature/first-cut` in the main folder and green there:** sim 570
  passed / 3 ignored, EditMode 570 passed / 0 failed, PlayMode 74/74 (includes menu -> new game -> posse ->
  match, the tutorial walk, and no-overlap checks at 1920x1080 and 1366x768). Open the project, load
  `Assets/Scenes/MainMenu.unity`, press Play. Both QA passes are in `qa-2026-12-13.md` and `qa-2026-12-15.md`;
  all findings fixed. Balance pass still running on `feature/balance` (3 rounds committed); push to main is
  authorised by the owner once that has landed and tested.
- **2026-12-15: balance pass merged; this is the build pushed to main.** In the main folder: sim 570 passed / 3
  ignored, EditMode 570 passed / 0 failed, PlayMode 74/74. Balance reached: each comp has a clearly best town
  (18, 18 and 16 wins of 24 against a generic town); bots reach hall tier 3 in 27 of 48 towns; the train hits a
  hero about one run in four. Not reached, next to fix: half of bot matches run to Sundown (bots stall instead
  of pushing); a walled town now loses to an open one (4 of 24); worst town not punishing for Powder Gang and
  Revival; fusion about even; 6-10k resources and about 1,750 hero gold unspent at the end; grit cuts ability
  use about 29% (try gritCost 40 -> 35). Never judged by a person yet: fun, sound by ear, the look in motion.
- **2026-12-15 20:22: Sundown stalls and walls fixed, on `feature/first-cut` locally (NOT pushed; main is still
  ee4da0b).** In the main folder: sim 573 passed / 3 ignored, EditMode 573 passed / 0 failed, PlayMode 74/74.
  Over 24 bot matches: 22 end by a destroyed hall (was 19), mean 28.3 min (31.3); walled vs open town 14/24
  (5); walls vs same wood elsewhere 10/24 (6); best towns 17, 19, 22 of 24. Heroes now siege a lane together
  once two of its towers are down, from minute 14; bot towns wall only from hall tier 2 (Defensive: tier 3).
  Still off: seat 0 wins 15/24 (10/24 on other seeds); two-hero tower dives near minute 3 in some matches;
  Defensive-town walls only 13/24; Thunderbird last-kill side wins 73%; one 13.3-minute match.
- Next: the owner plays. Nothing from `LATER.md` starts before that. The stream worktrees under `.worktrees/` and
  their ledgers (`.superpowers/sdd/`, not in git) are still there with every ruling and deferred minor.

## Core loop round (2026-12-16) — on `integration/core-loop`, not in the main folder, not pushed
Design: `specs/2026-12-15-core-loop-design.md` (approved). Badlands only; the two old maps are unchanged.
Tests at 7dd7aae: sim 612 passed, 3 skipped; EditMode 612 passed; PlayMode 84 (with screenshots, text checked).
- Built: market Buy/Sell on the resource bar; Town Wall bought and upgraded at the hall (shields hall and inner
  towers from siege while it stands); fortify camps, outposts, hauler escorts; three camps per home point;
  windmills on fields; one Meeting House with boons in place of six passive buildings; build paths per hero
  ("I pick, it crafts"), shelf, batch hand-out and supply wagon; liked buildings, one sidequest per hero, sets,
  neighbour pairs, Town plan panel (P); creeps form up on their lane hero; smarter heroes when the town is hit.
- Measured (bot matches, both seats): ended by hall 46/48 at 25.0 min; formations about 17% of creep-ticks in
  lanes with a hero; wagons lost about 1 in 8; walled vs unwalled 23-24 of 48.
- Not reached: seat bias (player 0 wins about 64% with equal comps, 78/42 over 120; present before this round,
  cause inside the sim, unknown); a silent human wins 58-62% against the bot (aim 40-55); the Powder Gang beats
  both other comps; items at minute 20 stay near 20 (aim 21-23; purses hold 4,000-6,000 unspent gold); wood
  and gold income far outrun food.
- Blank or scrambled UI text has appeared in unattended test runs (once more in this round, gone on rerun).
  Cause unknown. The game rebuilds its font sheets when it notices, and screenshot tests fail on blank text;
  scrambled text is not detected. Not tried in a player build or on Windows.
- Open: taken boons not shown on the Meeting House model; raider alert lines; the "behind" hero response is off;
  the six old support buildings still exist on the old maps.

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

## Playtest-2 round (2026-12-16), released as v0.1.0
Built from the owner's second playtest save. Released as a pre-release with Mac, Windows and Linux zips (tag `v0.1.0`, branch `integration/playtest2`; `Tools/build-release.sh <version>` rebuilds them).
- **Seat fairness:** camps and mills now break placement ties as mirror images; same-comp seat split went from 77/43 to about 60/60 of 120.
- **Town Wall:** one asset along the outer edge of town with preset lane and road gates, one panel, one set of upgrades.
- **HUD:** build buttons no longer overlap (checked at ten sizes); detail moved to the Advanced stats board (key I).
- **Shop:** the toggle line says when it waits on hero gold instead of looking stuck.
- **Economy:** point yield cap, storage limit by hall tier and Depot levels, catch-up discount (10/15/20%) for the side whose heroes are behind, five small hero helps, building levels that do more than add health.
- **Prompts:** storage "max" mark, help timers, discount mark, hint lines for enemy calls, the Thunderbird, no calls made and an off-focus town; a tutorial step on team calls.

Checks on the merged build: sim 630 passed / 3 skipped / 0 failed (rerun in this folder); EditMode 630 and PlayMode 90/90 from the last agent run; Mac player's title and tutorial screens looked at.

Open after this round:
- Windows and Linux builds have never been run on a real machine.
- Unattended PlayMode runs sometimes draw blank or garbled text; the text-pixel check catches blank but not garbled. Never seen in the editor or the Mac player. Cause unknown.
- Team-call buttons are four small unlabelled icons by the minimap and need the Telegraph Desk boon.
- The storage limit and the helps' strength are untested by a human match.
- The tutorial card covers the left end of the resource bar.
- Replayability plan is parked in `LATER.md`.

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

## Overnight and playtest-3 round (2026-12-16 to 17), on `integration/night2`, not released

- Text: the scrambled/blank text was a Unity race (first layout of a font on job workers corrupts the built-in
  font for the process). Fixed for built players (warm-up with workers off) and for the editor (warm-up runs when a
  panel first shows new sheets). A corrupted editor session still needs a restart.
- Saves: hold a snapshot of the match, load in milliseconds, sealed against damage, survive updates.
- Stability: soak harness (`Tools/soak.sh`), 6 sim bugs and 24 view bugs fixed, unit caught on an enemy's new
  building walks off. Open: the same on its own new building.
- Performance: frame cap follows the display (never under 60), menus hold 60, Graphics Low/Medium/High. Not measured
  after the changes.
- Loss feedback: end screen "How it went" (lines and You/Enemy table), loud prompt (no soldiers, hero waits on a
  building, no items by minute 6), Feast (800 food: heroes +15% damage, faster healing, shorter respawn).
- Hero paths (spec `specs/2026-12-17-hero-paths-design.md`): one pick per hero in a posse panel, 24 signatures in two
  stages, capstone needs the path's home building, bot picks vary. Balance flags: Rawhide wins 15 of 16; full
  signatures are rarely reached before the match ends.
- Builds 0.1.1 and 0.1.2 made locally from this branch; the GitHub release still carries v0.1.0 with its warning.

## Full-game wave (2026-12-17 to 18), on `integration/night2`, local only, not released

Thirteen lanes built in parallel and merged one at a time (roadmap: `specs/2026-12-17-full-game-roadmap.md`).
Suites on the merge: sim 743 passed, EditMode 743 passed, PlayMode 167 of 169 with the two failures fixed and
retested. Builds for Mac, Windows and Linux succeed. Frame rate of the merged build is NOT measured yet.

- Lore: `docs/world/`, `campaign-text.json` (four leaders with lines, 24 territory names).
- Campaign rules (`Sim/Campaign/`): 24 territories, attack, fortify, trade, pacts, auto-resolve, save. No screen yet
  (seam: `ICampaignScreen`). The AI leaders are passive and a campaign runs about 50 turns.
- Objectives (`Sim/Objectives/`): six map objectives and four seeded events, HUD readout. Saves keep the objective.
- Maps: Splitwater, Sawtooth Gorge, Bitter Flats, Crown Mesa (water, fords, dunes, bridges, ruins). Bitter Flats
  leans east.
- Factions (`Sim/Faction/`): Compact, Saints, Kin, Dominion with builder bonuses and one unique building each.
  Untuned: of 48 matches Kin won 32, Compact 31, Dominion 23, Saints 14.
- Balance tool `Tools/balance.sh`; bot levels easy / normal / hard / newplayer. On 40 seeds with seats swapped: hard
  wins 50% against normal (not harder), easy 25% after its soldier delay was halved, newplayer beats easy 67%.
  Heroes end with about 14,000 gold unspent a side. No seat bias on Badlands (73 to 67 over 140).
- Art: new unit models and animation, desert ground and props, four faction building skins, damage states.
  Terrain still reads as forest because the wood resource is drawn as dense trees.
- HUD restyle (`HudSkin.uss`), new front end (title, skirmish setup, loading screen). The skirmish screen's faction
  and difficulty reach the match (`MatchWiring.cs`).
- Sound: synthesised score, 50 effects, ambience, four buses. Never listened to. Clips take 10 to 37 s to generate
  at start, silent until then.
- Cinematics: intro, high-noon duel, alert chips, end scene, campaign cards. Tests pass; no frame has been looked
  at. Frame capture (`AOV_CINE_SHOTS`) does not finish and is the next fix.
- Not wired: volume sliders, faction music motifs, river sounds, the build bar still offers other factions'
  unique buildings, objective picker in the menu.


## Playtest 4 and v0.2.0 (2026-12-18), released as a pre-release from `integration/night2`

The owner's Badlands match (lost at 28 min) was replayed from its save. Fixed: heroes swinging in place behind their
own wall or tower (a field to their own walk target), a wood dead end (relief once a minute), map text over its
tags, alert chips over panels, one icon per kind of research, "Report a bug" and "Send match log" (a filled-in
GitHub issue; the game holds no key, so nothing uploads by itself). Suites: sim 746, EditMode 746, PlayMode 171 of
172 with the one failure fixed. Side effect: an idle town now falls at about 15:50, before High noon.
Builds for Mac, Windows and Linux are on the v0.2.0 release; none was launched after building (screen locked).
Open items from the playtest are in `LATER.md` under "Playtest 4".


## Campaign and weather merged into the working branch (2026-12-19), on `feature/hero-paths`, not pushed

`gemini/campaign` (territories on the Vitroseau map, discoveries and the eight-step trail, the weather layer, weather
per landscape, two balance reports; written by Gemini and two other models) was reviewed and merged. The rules read
clean. One defect found by compiling in Unity: a test used a JSON library Unity does not have; fixed.

The campaign screen was finished here (`Assets/Game/View/Campaign/`): the map with a marker per region, ledger,
region panel with Attack and Fortify and the reason when greyed, news, and cards for a battle, a discovery, the
leaders, supplies, the journal and the end. "Fight it" plays the battle as a real match (map, seed, weather, factions
and bonuses from the campaign) and the end screen carries the winner back to the map (`CampaignBattle.cs`). Saved
after every action; one slot. Looked at in screenshots at 1366 and 1920; never played by hand.

Not done: race and weather numbers are unbalanced (orcs win 37 of 60 against humans; dust and ash swing results),
the campaign's economy is untuned (about 900 gold by turn 7 with three regions), markers sit on the map's printed
country names, no campaign music or card art, and a campaign battle has no difficulty setting.
`Tools/view-compile.sh` compiles the View code without the Editor in about a second.

Later the same day, also on `feature/hero-paths`:
- Weather in a skirmish: the map step has a weather row (Clear by default, so old matches are unchanged). The match
  HUD shows one line, "Dust Storm in 1:40" and then what it does and the time left (`WeatherHud.cs`,
  `WeatherSystem.TicksToChange`).
- Race looks (`PlaceholderModels.Units.cs`, `SetRaces`): a people's figures take its skin colour, build and one head
  feature (orc tusks and jaw, elf ears and pale hair, glacian beard). No extra meshes or draw calls. An orc's pistol
  throws a fist (`CombatEffects.Kind.Fist`). Elves are the hardest to tell from humans under a hat. Buildings have
  no race look yet.
- `TraitBalanceReport.RaceTraitSweep` sweeps one race number against humans on both seats.
- Glacians are unlocked by the story (owner, 2026-12-19): the trail's seventh step, Frostvault, is "The Sleepers'
  Vault"; reading it unlocks them for skirmishes on this machine (`RaceUnlocks.cs`, `RaceDef.locked`,
  `unlocksRace` in `campaign-text.json`). Until then the card is shown locked and they are never the rival.
- Orc trait 8% to 4% fighter health: on 240 bot matches a value, orcs won 59% of decided matches at 8, 57% at 6,
  52% at 4, and 50% with no trait.
- Suites at this point: PlayMode 176 of 176 before the unlock work, then the six unlock, skirmish, campaign and
  screenshot tests; simulation and EditMode 774 before this batch, the affected rule tests after it.

## LAN for two to four people (2026-12-20), on `feature/hero-paths`

- `main` was fast-forwarded to `feature/hero-paths` at 37c3c92 and pushed (owner, 2026-12-20). Not merged, on
  purpose: `feature/first-cut` (one design note), `wip/qa-fixes` and `wip/qa-i7` (half-done fixes marked paused),
  `origin/game/linux-build` (build script for Linux hosts).
- Skirmish screen: "Host on LAN" takes the map, seed, people, flags, weather and difficulty picked there. Title
  screen: "Join a LAN game" asks for a name and the host's address (port 47770). The lobby shows both towns; each
  person picks one; the host starts.
- People on the same town run it together; a town with nobody is the bot's. A LAN match is never paused or saved,
  plays no opening scene, and ignores the debug speed.
- Rules side: `Lockstep` (orders three ticks ahead, applied in machine order, an order for someone else's town
  ignored, checksums every twenty ticks, a left machine dropped from an agreed tick, the bot taking an empty town).
  `MatchSession.EnemyBotOff` silences the rival bot.
- Tests: `LockstepTests` (two, three, four machines, late lines, a leaver, a split, a foreign order);
  `LanTest` over real sockets on one machine (host three people through the real menu and match scene, one and
  then the other leaves; join a host and play the blue town; an unreachable host).
- Not proven: two real computers; Mac against Windows (the rules use the same code, but nobody has compared
  checksums across processors).
