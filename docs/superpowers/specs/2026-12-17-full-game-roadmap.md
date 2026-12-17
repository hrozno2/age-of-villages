# Full game roadmap (owner request, 2026-12-17)

The owner asked to grow the prototype into a full game: factions, a conquest campaign on a desert world,
more and more varied maps, a redone UI, prettier and livelier art, cinematics, and much more replayability.
This file fixes the shared names so that many agents can build in parallel. It is the binding source for ids.

## North star (unchanged)

Everything serves the heroes. The town, the waves, the economy and the map exist to help the hero team win.
Each hero team has a comp and the town has to be designed around it.

## Rules that hold for every lane

- Original work only. Other games are inspiration for kinds of mechanics (a meta map where battles win
  territory, maps with their own objective, a scavenger tone). Never copy a name, faction, character, unit,
  map, icon, layout, quote or look from any other game or film.
- No downloaded assets and no AI-generated images. Art is built in code (meshes, textures, shaders) the way
  `Assets/Game/View/Art` does today. Sound is synthesised in code.
- Deterministic sim: ints only, no floats, no wall clock, no unordered iteration; everything that changes the
  match goes through Commands and is in the checksum unless stated otherwise.
- The old layouts (OneLane, ThreeLanes) stay unchanged and `BotTests.ATeamOfOneOnThreeLanesStillEndsAt9637`
  holds. A match with no faction chosen plays exactly as today.
- 60 frames a second is a floor on the owner's Mac at native resolution late in a match, and the Low preset
  must stay cheap for weak machines. Every visual addition has a Low-preset path (fewer or none).
- Tunables live in data files, not code.

## The world

- Planet: **Caldera**. One inhabited continent, all desert: **the Long Dry**. Salt flats, dune seas, red mesas,
  dry riverbeds with a few living rivers, canyon country, glass craters and the rusting ruins of an older
  settlement wave ("the First Landing").
- Tone: frontier Western on another world, with scavenged old machines. Dry humour, hard people.

## Factions (ids are fixed)

| id | name | idea | builder bonus (starting point, tune freely) |
|---|---|---|---|
| `compact` | The Frontier Compact | lawmen and homesteaders; today's game is their baseline | houses and walls cheaper, towns grow faster |
| `saints` | The Rust Saints | salvagers who worship First Landing machines | scrap back from anything destroyed near their town; machine buildings (Tesla, Smithy) cheaper and stronger |
| `kin` | The Dune Kin | nomad riders and herders of the deep desert | Stable cheaper, units faster, buildings cheaper but weaker, gather from further away |
| `dominion` | The Brass Dominion | a steam-and-rail company state | buildings dearer but much tougher, trains and wagons carry more, towers hit harder |

Each faction also gets: one unique building, one changed wave unit, one faction passive, its own colour pair
and banner mark. Heroes stay shared for now; each faction has two heroes it favours.

## Campaign: "The Long Dry"

- A continent map of 24 territories, ids `t01` .. `t24`, joined in a graph. Each has a terrain kind, a map
  layout to fight on, an income and one special (a river crossing, a First Landing ruin, a rail head, a well).
- Four factions start in the corners. The player picks one. Turns: every faction moves once per turn; an
  attack on a neighbouring territory is fought as a match (the player's) or resolved by rule (AI against AI).
- Winning takes the territory. Territories give income between battles and battle bonuses (extra starting
  gold, a free building, a stronger first wave) to their holder.
- Between battles: trade with other leaders (gold, food, a territory's special), make and break pacts,
  ask an ally for help in the next battle. Leaders remember what you did.
- Each faction has a leader with a name, a title and spoken lines for greeting, trade, pact, war, winning
  and losing.
- Win: hold the capital territories of all rivals, or hold 18 territories.
- Campaign text lives in `Assets/Game/Data/Resources/campaign-text.json`:
  `{ "factions": { "<id>": { "name", "leader", "title", "blurb", "quotes": { "greet": [], "trade": [], "pact": [], "betray": [], "war": [], "win": [], "lose": [], "taunt": [] } } }, "territories": { "t01": { "name", "blurb" } } }`
- Campaign numbers live in `Assets/Game/Data/Resources/campaign.json` (owned by the campaign sim lane).

## Maps

- More Badlands-family layouts, each with its own shape and its own objective.
- Per-seed variation inside a layout (same seed, same map).
- Terrain features that matter: rivers with fords and bridges, mesas that block, dunes that slow, ruins.
- Map objectives and events that pull heroes out of lane at set times.

## Feel

- Units and buildings animate; the map has ambient life; the HUD and menus are restyled as one design.
- Cinematics: a match intro, a high-noon duel scene, clickable alerts when the enemy makes a big advance
  that play a short scene of it, victory and defeat scenes, and campaign scenes with leader lines.
