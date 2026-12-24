# Graphics audit, 24 December 2026

Core game, all five offered maps, seed 7, Medium. Start, minute 10 and later, fair sky and the map's own weather, with
the screen at 1366x768 and 1920x1080. Taken in the editor by `AuditShotsTest`, not in a built game.
Judged against `specs/2026-12-20-art-direction.md` and the town picture the owner approved.

Pictures: `~/.cache/age-of-villages/looks/audit-24dec/before` and `/after`, same names, same camera, same tick.
Again: `AOV_AUDIT_SHOTS=<folder> AOV_AUDIT_MAPS=<one map> bash Tools/unity-test.sh <name> AuditShotsTest 3600`.

## The big one

**The built game drew the Low land and light heroes on every setting.** The code asked Unity for its quality number. Our
desktop build holds one Unity quality level ("PC"; "Mobile" is left out), so the number is always 0, which the code took
for Low. Checked in the installed app's `globalgamemanagers`: "PC" is there, "Mobile" is not. Now one thing decides: the player's Graphics setting. The
`after` pictures show the land the app will draw from now on: more rock and scrub, shadows on ruins and stones.
The app gets heavier on Medium and High, so the frame rate must be measured again (last section).

## Findings

| # | What a player sees | Picture | Severity | What was done |
|---|---|---|---|---|
| 1 | Built game: plain land, fewer props, light heroes on Medium and High | none, proved in the app's files | high | fixed |
| 2 | Splitwater's bridges are a stair-stepped slab of planks | `Splitwater-1start-ground-bridge` | high | fixed: a straight deck along the trail, with rails |
| 3 | Heavy Rain turns noon into night; monsters are black shapes | `Splitwater-2mid-weather-town` | high | fixed: lighter |
| 4 | Ashfall Caldera is too dark to read, worse in Ashfall | `AshfallCaldera-2mid-weather-fight-1366` | high | fixed: more light, same colours |
| 5 | Trees and cliffs turn violet or green where known land ends | `BitterFlats-2mid-fight-1366` | medium | fixed: they ask the fog about the same ground as the fog's own sheet |
| 6 | Gun smoke of unseen fights glows through the fog | `before/smoke-in-fog`, and a test | medium | fixed |
| 7 | A dashed line runs straight over lava, river and woods from hall to hall | `AshfallCaldera-1start-ground-lava` | medium | removed; the way still shows when asked for |
| 8 | Hero area attacks, buried charges and a rival hero's death make no sound | by code | medium | fixed |
| 9 | Young trees grow through buildings beside a wood | test | medium | fixed |
| 10 | A hitch the first time a build card is picked | test | medium | fixed: the card's own model is used |
| 11 | Flat brown puddles under every ruin | `BitterFlats-1start-middle` | medium | removed |
| 12 | Resting monsters stand in bright yellow squares | `Badlands-2mid-camp1` | low | removed at rest; the mark comes with a fight |
| 13 | Square paper-like stones in the ford | `Splitwater-1start-middle` | low | fixed: round boulders |
| 14 | Ashfall's rock tops are bare brown plates | `AshfallCaldera-1start-ground-mesa` | low | fixed: they wear the map's ground |
| 15 | A carried relic jerks ten times a second over a smooth rider | by code | low | fixed |
| 16 | After Play again or a load: old hats, scorches and blasts go on; the old town falls in dust | by code | low | fixed |
| 17 | The mouse wheel zooms the camera while a list is scrolled | by code | low | fixed |
| 18 | Stutter late in a match: the core game's screen made 4.7 KB of garbage a frame, five times our own limit | test | medium | fixed: two parts of the screen made strings every frame (see below) |
| 19 | Towns have one roof colour and no street by minute 25 | `Badlands-3late-town-1366` | medium | left: buildings are lanes 6 and 7 |
| 20 | Red soldiers on red earth and red-lit ash are hard to find | `AshfallCaldera-2mid-close` | medium | better with 4; the figures are lane 7 |
| 21 | Map-edge cliffs look like smooth clay, not cracked stone | `round2/cliffs.jpg` | medium | fixed: the photographed stone now shows on the worn tops too, finer and deeper; the same number of texture reads |
| 22 | The opening scene looks warmer than the match | | medium | fixed by another lane: play uses the scene's colours |
| 23 | Bare trail posts, cacti and rocks can stand inside a Lumber camp put on open country | by code | low | posts fixed; scatter left, it is one merged mesh |
| 24 | Switching to or from Low in a match forgets scouted enemy houses | by code | low | left: rare, and the first look at the town brings them back |
| 25 | Opening scene: level plates and health bars over the heroes and the title | `round2/opening-scene.jpg` | medium | fixed: marks have a layer of their own, which no scene's camera sees |
| 26 | Opening scene: the heroes' close-ups are nearly black | `round2/opening-scene.jpg` | medium | fixed: a low sun over the camera's shoulder in that shot (`"sun"` in cine.json); the names fit on one line |
| 27 | Dusk is so dark and red that nobody can be found | `round2/dusk-night-title.jpg` | high | fixed |
| 28 | Tumbleweeds are tumbling boxes | `round2/opening-scene.jpg` | low | fixed: balls of twigs |
| 29 | Title: the version touches the credits button | `round2/dusk-night-title.jpg` | low | fixed |

Good as they are: Longwinter Hollow and Bitter Flats (ground, light, snow, heat), trails, woods, rail and trestle, dust
storm, towers, fields, minimap at both sizes.

My first pictures showed late armies as red heaps. That was my own doing: everybody who fell while the match was wound
forward lay there at once. With three seconds of real time before each picture the fights read well.

## Memory and cost in a long match

- Nothing leaks over five maps in one sitting: materials 163 to 165, textures the same, meshes about 1,200 (each model is
  made once and kept).
- Garbage a frame at minute 21, core game, 340 units, 202 buildings: 4,714 bytes before, 1,940 after. Limit in the
  test: 2,048. Of what is left, about 700 are the rules': `Stream.cs` searches the building list with a fresh lambda for
  every soldier building, every tick. The rules lanes own that file.
- Fixed pools hold shots, dust, scorches, hats and numbers; the oldest is reused. None grows.
- The first soldier of each kind is modelled in the frame it appears: soldiers next to nothing, a camp
  monster 1 to 3 ms, a hero in the saddle 9 to 27 ms. Heroes in the saddle are now made while the match loads.

## Drawing code that is more complicated than what it shows

- Three names for the player's level: `GraphicsQuality.Applied`, `TownLife.Detail` (read again every second) and
  `FigureStyle.Level` (every 60 frames). One would do; `GraphicsQuality.Applied` is the one.
- `Atmosphere` lays four colour volumes over each other and `WeatherView` pulls sun, ambient and filter at once. That is why
  the rain came out three times as dark as its numbers. One table row per map and weather would do.
- `FogOfWar.Neutral` follows Unity's whole colour grading by hand, to undo it for grey.
- `MarkNeeds` and `OverlayView` still carry the old game's target line and capture points.

## Round three: the other cutscenes

Every scene the core game can show, in one match at minute eight on the Badlands, plus the opening on Splitwater
(`EverySceneOfTheCoreGameInPictures`, pictures in `round3/`).

| Scene | Before | Now |
|---|---|---|
| Stand-off (High noon card) | camera low behind trees; dark faces; two extreme close-ups showed a hat and other soldiers | camera above the trees, faces lit, those two shots removed |
| Replay of a kill | trees in front of the fight; "Preacher drops Preacher" when both sides have the hero | camera higher; "drops their" / "drops your" |
| Showdown and end scene | "Victory" over empty land in the middle of the map; showdown camera low | stays over the fallen town |
| Opening | said The Badlands or The Frontier on every map | the map's own name |
| Map event (train), staged alert | "creeps" in the words | "soldiers" |

Seen and left: soldiers can still walk in front of a hero's close-up, one hero looked half see-through in it, the pair stands near the picture's edges
in the wide stand-off shot, and roofs hide part of the fallen hall.

No longer reachable, for the clean-up: scenes `leader` and `territory` (`CineCampaign.LeaderCard`, `TerritoryTaken`,
`PlayLeader`, `PlayTerritory`: only tests call them) and the alert `objective` (`CineMoments.Report`: only tests call it).

## Not looked at

The stand-off's two other opening shots and the other close-up variants (one of each is picked per match), a defeat, a draw, the replay of a tower or
break-in, map events other than the train, and every sound: nobody has listened. The title
screen looks good. Night (the Eclipse rule, which the app does not offer now) is dark but readable. The opening scene ends on the player's town in the picture and in its test.

## What must be measured

No frame rate is claimed here: the Mac was busy and the pictures come from the editor. Two reasons to measure anew: the
app now draws the real land, and the measuring mode (`PerfLog`) played the old game. It now plays the core game with fog
and the map's weather.

On a quiet, awake, unlocked Mac:

1. `AOV_BUILD_ONLY=mac AOV_FRAME_TIMING=1 bash Tools/build-release.sh perf`, then copy the app out of `Builds/`.
2. For each of Medium, High and Low:
   `AOV_APP=<app> AOV_NATIVE_W=1920 AOV_NATIVE_H=1080 bash Tools/perf-run.sh <out>.log native -perfSeconds 20 -perfGraphics Medium -perfVolume 0`
3. The same on Medium with `-perfMap Splitwater`, `LongwinterHollow`, `BitterFlats` and `AshfallCaldera`.
4. Again on Medium at 2560x1440.

Pass on Medium at 1080p, `late` phase: 60 frames a second, main thread at most 11.8 ms (aim 10), GPU at most 13.9 ms
(aim 12), almost no frame over 16.7 ms. Look first at Badlands (most trees and props) and at `late` with 400 units.
If it fails, cut in this order: prop density on Medium, rock detail, ground texture size.
