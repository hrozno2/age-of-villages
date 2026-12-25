# Working on Age of Villages

The game itself is described on the [front page](../README.md). The code, the art and the world of Vitroseau belong to the
game's creator, all rights reserved.

Open the folder in Unity **6000.7.0f1** (Universal Render Pipeline), open `Assets/Scenes/MainMenu.unity` and press Play.

| Where | What |
|---|---|
| `Assets/Game/Sim` | The rules: plain C#, whole numbers only, ten steps a second, the same result every time. No Unity in it |
| `Assets/Game/View` | Draws the match and takes input. It changes a match only through commands |
| `Assets/Game/Data/Resources` | Every number and text that affects play |
| `docs/superpowers/GAME-PLAN.md` | What the game is meant to be |

Tests: `bash Tools/view-compile.sh` (compiles without Unity), `bash Tools/sim-test.sh` (the rules) and
`bash Tools/unity-test.sh <name> "<Tests>" <seconds>` (the screens, in Unity). A test run has settings and saves of its own; if one was cut off, `git checkout -- ProjectSettings` brings your own back.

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
   To try it on other machines before anybody gets it, publish it as a pre-release first: [how](OTHER-MACHINES.md).

People who play on a LAN all need the same version; a different one is turned away with both numbers.

## Blender models

`.blend` files live under `Art/Blender`; `Tools/blender/unity_fbx_export.py` exports each one as an FBX into the
matching folder under `Assets/Art/Models`. Run `Tools/blender/export-all.sh` to re-export all of them headless.

## Credits

Anything added to the game from outside gets a line in the
[credits](../Assets/Game/View/Menu/Resources/Credits/credits.md) in the same commit.
