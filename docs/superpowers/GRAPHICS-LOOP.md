# The graphics loop

The owner, 2026-12-20: "with every graphics pass, render some actions shots of town and game and compare to screenshots
and keep updating until it looks as cool as the screenshots." And: "when comparing screenshots analyze what is missing,
lighting shadows, models, terrain, weather, detail, everything."

## One round

1. `bash Tools/action-shots.sh <round-name> [layout]`: a real match that bots play, the same seed and the same spots each
   time. Fights in motion, the town, the streets, woods, mine and rock.
2. Open every sheet in `~/.cache/age-of-villages/looks/<round-name>/sheets/`: style picture | this round | the round before.
3. Score each line below from 0 to 10, where the style picture is 10. Write what is missing in one sentence that names the
   thing, not "more detail". Add the round to `~/.cache/age-of-villages/looks/scores.md`.
4. The three lowest lines become the next tasks. Fix, then start again at 1.
5. Done when every line is at 8 or more and nobody can name a fault at first glance. The owner has the last word.

A round with a lower frame rate than 60 on Low, or a unit harder to find than before, is a failed round however it looks.

## What is compared

| Line | Ask |
|---|---|
| Light | Direction, warmth, brightness range; is the sunny side clearly sunny; light bouncing from the ground; glow at dusk |
| Shadows | Long and soft enough, cool in colour, never black; does everything touch the ground (dark contact line); cloud and tree shade |
| Colour | One clear palette per map; three tones apart: ground, buildings, people; accents rare |
| Air and weather | Dust, haze with distance, smoke, drifting light, rain, snow, wind in cloth and trees |
| Terrain | Height, worn paths, change at every scale, soft edges between kinds of ground, no pattern that repeats |
| Rock | Layers, cracks, clusters, rubble at the foot |
| Plants | Species, trunk and crown shape, ragged edges, undergrowth, natural groups |
| Buildings | Outline, roof and wall tones, plank size, depth of openings, porches, wear |
| People | Shape at play height, stride, pose, hats and coats, both sides told apart |
| Fight | Muzzle flash, tracers, dust, hits, falls, powers; can you follow who is winning |
| Small things | Barrels, carts, fences, signs, washing, tools, animals, litter; placed for a reason |
| Composition | Crowded and quiet places, nothing floating, no markings or numbers the moment does not need |
| Sharpness | Jagged edges, shimmering, blurry textures, hard seams |

Our own models and scenes only. The style pictures stay outside the repository.
