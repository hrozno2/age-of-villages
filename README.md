# Age of Villages

A Wild West strategy game for one player, or two on the same network. You build a frontier town. Its soldiers march
down the trails by themselves, five heroes ride and fight on their own, and what you build decides who wins.

**[Download the latest version](https://github.com/hrozno2/age-of-villages/releases/latest)** for Mac, Windows or
Linux, unzip it and run it. The release page says how to open it the first time, and the game keeps itself up to date.
It is a test version: tell us what breaks from the game's Esc menu ("Report a bug" or "Send match log").

![A town in a match](docs/screenshots/match-0.3.1.jpg)

## How a match goes

- **Two towns, two or three trails.** Towers guard each trail. Break the enemy's Town Hall to win.
- **You build, they fight.** Camps bring food, wood and gold. Soldier buildings send soldiers without being asked; you
  choose the trail. You never give a hero an order.
- **Good neighbours.** Many buildings help each other when they stand side by side. You see it while you place them.
- **Your play style.** One big choice at the start, two smaller ones when your Town Hall grows, and two perks on the way.
  They change what your town can build and how your side fights.
- **The Hero Shop.** Your town makes the items your heroes carry. A carrier brings them to the front.
- **Out on the map** wait camps, relics, great monsters, a railway and the weather.
- **High Noon** comes at minute 8: soldiers grow stronger and walls weaker, so no match stands still. At minute 40 the
  sun goes down and the town with more left standing wins.

There is a guided first match, skirmishes on five maps against three levels of computer, and a campaign.

| People | What only they have |
|---|---|
| Humans | Nothing to look after: the best people for your first matches |
| Elves | Groves beside the trails, which heal the soldiers near them |
| Orcs | The Ruckus: every blow fills it, and when it is full, soldiers come twice as fast |
| Glacians | Galleries under the ice: soldiers go in at home and come up near the enemy |
| Ancient Elves | The Grid: linked buildings give soldiers sparks, and a spark makes a hit jump to a second enemy |
| Hag Covens | Bargains: power now, a price later |

## For people who want to look inside

**Rights.** The code, the art and the world of Vitroseau belong to the game's creator, all rights reserved. Music and
textures by others are listed in the credits with their own licences.

Open the folder in Unity **6000.7.0f1** (Universal Render Pipeline), open `Assets/Scenes/MainMenu.unity` and press Play.

| Where | What |
|---|---|
| `Assets/Game/Sim` | The rules: plain C#, whole numbers only, ten steps a second, the same result every time. No Unity in it |
| `Assets/Game/View` | Draws the match and takes input. It changes a match only through commands |
| `Assets/Game/Data/Resources` | Every number and text that affects play |
| `docs/superpowers/GAME-PLAN.md` | What the game is meant to be |

Tests: `bash Tools/view-compile.sh` (compiles without Unity), `bash Tools/sim-test.sh` (the rules) and
`bash Tools/unity-test.sh <name> "<Tests>" <seconds>` (the screens, in Unity).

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

## Blender models

`.blend` files live under `Art/Blender`; `Tools/blender/unity_fbx_export.py` exports each one as an FBX into the
matching folder under `Assets/Art/Models`. Run `Tools/blender/export-all.sh` to re-export all of them headless.

## Credits and AI use

Whose work is in the game: [credits](Assets/Game/View/Menu/Resources/Credits/credits.md). In what ways AI was used to
make it: [how AI was used](Assets/Game/View/Menu/Resources/Credits/ai-use.md). The title screen shows the same two texts.
Anything added to the game from outside gets a line in the credits in the same commit.
