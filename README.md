# Age of Villages

A Wild West strategy game. You build and supply a frontier town; five heroes fight for it on their own, on three
trails, and your town's workshops make the items their builds need. Destroy the enemy town hall to win. There are
skirmishes on 14 maps, a campaign, and lessons that teach it step by step.

## Play it

**[Download the latest version](https://github.com/hrozno2/age-of-villages/releases/latest)** for Mac, Windows or
Linux, unzip it and run it. The release page says how to open it the first time. It is a test version: tell us what
breaks from the game's Esc menu ("Report a bug" or "Send match log").

![A town in a match](docs/screenshots/match-0.3.1.jpg)

The rest of this page is for people who want to look at the project itself. The rules run as a deterministic
simulation in plain C# (`Assets/Game/Sim`); Unity only draws it (`Assets/Game/View`). Parts of the description below
are from the first prototype and are being rewritten.

**Rights.** The code, the art and the world of Vitroseau belong to the game's creator, all rights reserved. Music and
textures by others are listed under Credits with their own licences. How AI was used is written in the game and in
[ai-use.md](Assets/Game/View/Menu/Resources/Credits/ai-use.md).

## Requirements

Unity **6000.7.0f1** (Universal Render Pipeline). Desktop, mouse and keyboard.

## Open and play

1. Open the project folder in Unity 6000.7.0f1.
2. Open `Assets/Scenes/Match.unity`.
3. Press Play. You are the red town; the bot plays blue.

**Map layout.** The `Match` object's **MatchRunner** component has a **Layout** field. `OneLane` (the default) is one
dirt road straight from your town to the enemy's. It has no capture points: each side has two lane towers on the
road (an outer one and an inner one at the edge of the build zone), and the "March on" bar offers just Defend and
Push (the enemy town). The ground off the road is wooded and slower to cross. `ThreeLanes` is the original open map
with West, Centre and East points and no lane towers. Both have the same town zones, so a town plays the same on
either. "Play again" keeps the layout.

**Lane towers.** On the one-lane map the towers fall in order: outer, inner, then the town hall. A structure takes
75% less damage while the one in front of it stands (the inner tower while the outer stands, the hall while either
tower stands). Lane towers shoot creeps before heroes, but for three seconds after an enemy hero hits one of their own heroes, they shoot that hero first.
Destroying an enemy tower pays your town 150 gold, and 80 gold into your hero's purse. Lane towers are placed at the
start and cannot be rebuilt.

**The hero.** Each town has one hero, The Marshal, played by the game: you never order him, you only set how he plays.
He starts at the town hall, levels from 1 to 10 on the experience from enemy units and buildings that fall near him
(each level adds 12% hit points and 10% damage and heals a little), and keeps a purse of his own, separate from your
gold: it fills from kills, towers and a trickle over time (nothing to spend it on yet). When he dies he respawns at
the town hall after 14 seconds at level 1 (4 more per level), and loses nothing. He heals slowly in the field, fast
inside your build zone, and fully at a Saloon with a worker in it (once every minute). Creeps are at 60% strength so
the hero matters.

The hero panel shows his level, health, purse and what he is doing. **Stance** sets when he turns back:
Bold fights on down to 20% health and chases into enemy tower range, Steady retreats at 35%, Careful at 50% and does
not chase. **Focus** sets where he goes: Push (the enemy town), Hunt (prefers the enemy hero), Take points (the
nearest point you do not hold; ThreeLanes only) or Guard (stays home). `Space` jumps the camera to him, and he shows
on the minimap as a larger dot with a ring in his owner's colour.

## Controls

| Action | Input |
|---|---|
| Build bar tab | `F1` Town, `F2` Economy, `F3` Military, `F4` Defence (or click the tab) |
| Place a building | `1`-`9` on the open tab (the number is on each button), or click the button; then left-click on the map |
| Cancel placing, deselect | Right-click or `Esc` |
| Building info | Left-click a building |
| Workers on a building | On its card: `−` / `+` take one person off or put one on, `Fill` / `Empty` |
| Trade at a marketplace | Select it and click a trade on its card |
| Formation board | `Tab` (or `Esc` to close); drag or click tokens onto slots, right-click a slot to clear it |
| Pick the march target | Click a button in the "March on" bar (Defend and Push on the one-lane map; Defend, three points and the enemy town on ThreeLanes); `H` for Defend |
| Hero stance and focus | Click a button in the hero panel (Bold / Steady / Careful; Push / Hunt / Take points / Guard) |
| Jump to the hero | `Space` |
| Pan the camera | `W` `A` `S` `D`, arrow keys, or push the mouse to the screen edge |
| Jump the camera | Click or drag on the minimap (top left) |
| Zoom | Mouse wheel |
| Pause menu (resume, resign, quit) | `Esc` |

The top bar shows food, wood and gold with their steady change per minute (what your buildings make and your capture
points pay, less what your people eat and your generators burn; spending on buildings, recruits and trades does not
move it), then workers / people / housing, "free N"
(people not working anywhere) and "feeds N": how many people your farms feed as staffed now. People keep moving in while there is any food in
stock, so a town grows until its farms only just feed it. When "feeds N" turns red your housing allows more
people than that, food will sit near zero, and the wave timer will say "no food" when a wave cannot be paid.

**Build bar.** The bottom bar is split into tabs: Town (House, Saloon, Marketplace), Economy (Farm, Windmill,
Sawmill, Gold Mine, Generator), Military (Sheriff's Office, Shooting Range, Stable, Tesla Workshop, Smithy) and
Defence (Watchtower). Each building's tab is its `category` in `defs.json`. Within a tab the number keys pick the
buildings in order, so `1` means House on Town and Sheriff's Office on Military.

![The build bar on its Military tab: five buildings numbered 1 to 5, each with its cost and what it does](docs/screenshots/build-bar.jpg)

**Minimap.** The top-left corner shows the whole map: ground, forest, fertile soil, gold veins and the road, both
build zones outlined, buildings as squares in their owner's colour (town halls larger), units as dots, capture points
as rings in their owner's colour (grey while nobody holds one), lane towers as squares, heroes as larger ringed dots, a ring round your current march target, and your view
as a white outline. Click or drag on it to move the camera there.

![The one-lane map from high up: the road from your town (bottom left) to the enemy's (top right) with the minimap in the corner; taken before the lane towers, so it still shows the old capture points](docs/screenshots/one-lane-map.jpg)

**Defend town.** The first button in the "March on" bar (or `H`) calls your army home: units walk back and hold a
loose ring round your town hall, clear of the tiles beside it, and new waves stay there too. They go for any enemy
inside your build zone but never chase one out of it. When an enemy unit is in your zone, or your hall has been hit
in the last five seconds, a red TOWN UNDER ATTACK banner shows, the Defend button pulses and the minimap pings where
the attacker is. Pick a point or the enemy town again to send the army back out.

![An enemy raid in the zone: the TOWN UNDER ATTACK banner, the Defend button chosen and the ring round the town hall](docs/screenshots/defend-alert.jpg)

**Recruits join by themselves.** Each military building gives three tokens, and new ones go onto the formation board
automatically, once: Deputies and Riders fill the front row first, Gunslingers and Sparkers the back, overflowing into
the middle row and then the other one, left to right. Open the board (`Tab`) to rearrange them; a slot you clear stays
clear. A recruit joins only while at least six people would still be working afterwards
(`autoEnlistMinWorkers` in `defs.json`); a recruit kept back that way does not join later by itself: the board says
how many recruits are waiting, and you place them by hand.

**Workers.** A finished building takes as many free people as it needs. Select it to see its staffing as pips
("2 / 3") and change it with `−` and `+`: take people off a building you do not need and put them where you do,
say on a half-staffed gold mine. The card says what a producer makes now, at full staffing, and with each bonus
it can get. A building you have set by hand keeps that number: if people are lost, workers come off the
last-built building first, and when people come back they wait as free workers ("N free workers" under the top
bar) until you place them. Buildings you never touch fill themselves when finished and from new people; a worker you free with `−` stays free. `Auto` returns a hand-set building to filling itself. Pips over a building mean it is short of
workers.

![A gold mine set by hand to two of three workers: the worker row and output line on its card, pips over the mine, and "1 free worker" under the top bar](docs/screenshots/workers.jpg)

**Marketplace** (`V`, wood only). With its worker in place it trades 100 wood or 100 food for 25 gold, or 60 gold
for 100 wood or food, once every 10 seconds; more marketplaces trade faster. Use it to turn surplus wood into gold,
or to buy food when the farms fall short. Each button shows the exchange and why it is unavailable (not enough of
what you give, no worker, or cooling down).

![A selected marketplace: its four trades and the cooldown bar](docs/screenshots/marketplace.jpg)

![The placement preview shows a farm's bonus from the windmill beside it](docs/screenshots/synergy-preview.jpg)

![A town out of food: "feeds 10" in red and "0 of 3 units - no food" on the wave timer](docs/screenshots/food-trap.jpg)

## Tests

The tests use the Unity Test Framework. Run them from the project folder with the `unity` CLI (close the Editor
first; `unity test` will not run while the project is open):

```bash
unity test . --mode EditMode --output ~/.cache/age-of-villages/editmode.xml   # simulation and bot
unity test . --mode PlayMode --output ~/.cache/age-of-villages/playmode.xml   # the match scene and HUD
```

Add `--filter AgeOfVillages.Sim.Tests.WaveTests` (or another class) to run one group. In the Editor they are under
Window > General > Test Runner.

## Releases and updates

A release build looks at this page's latest release when the main menu opens (versions up to 0.3.1 look at
`hrozno2/age-of-villages-playtest`, where every release goes too). If a
newer version is there it downloads it in the background, checks its size and sha256, and puts it in place on
"Restart to update" or when the game closes; the copy before it is kept in the game's data folder under
`updates/previous/game`, with a log in `updates/helper.log`. Settings > "Update by itself" turns that into a notice only.
Builds without a plain X.Y.Z version (and everything in the editor) never look. `-noUpdate` starts a release build
without looking.

To publish version X.Y.Z:

1. Write the public notes in `docs/releases/X.Y.Z.md` and commit everything.
2. `Tools/build-release.sh X.Y.Z` (three platforms; Unity closed on this folder), then
   `git checkout -- Assets/Settings ProjectSettings` for what Unity touched.
3. Push `main`, then `Tools/publish-playtest.sh X.Y.Z` checks the zips and shows what would go out on both pages;
   nothing is sent.
4. `Tools/publish-playtest.sh X.Y.Z --yes` publishes it on both. Installed copies find it the next time they start.

People who play on a LAN all need the same version; a different one is turned away with both numbers.

## Where things are

- Design: `docs/superpowers/specs/2026-12-12-match-poc-design.md`
- Implementation plan: `docs/superpowers/plans/2026-12-12-match-poc.md`
- Balance numbers (costs, rates, unit stats, rules): `Assets/Game/Data/Resources/defs.json`
- Simulation: `Assets/Game/Sim` (no Unity references; changed only through commands). Tests: `Assets/Game/Sim.Tests`
- View, HUD and placeholder art: `Assets/Game/View`. Scene tests: `Assets/Game/View.Tests`

The match scene is generated. To rebuild it, use the menu **Age of Villages > Rebuild Match Scene**.

## Blender models

`.blend` files live under `Art/Blender`; `Tools/blender/unity_fbx_export.py` exports each one as an FBX into the
matching folder under `Assets/Art/Models`. Run `Tools/blender/export-all.sh` to re-export all of them headless.

## Credits and AI use

Whose work is in the game: [credits](Assets/Game/View/Menu/Resources/Credits/credits.md). In what ways AI was used to
make it: [how AI was used](Assets/Game/View/Menu/Resources/Credits/ai-use.md). The title screen shows the same two texts.
Anything added to the game from outside gets a line in the credits in the same commit.
