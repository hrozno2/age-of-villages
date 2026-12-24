# Build board (owner, 24 Dec)

## Why

There were too many small choices spread over many buildings: research in each building, items in the shop, and paths for heroes. The owner wants one board instead, with a few big moments. Each pick changes how the town plays and how it looks, never just a stat.

## What the player sees

- A **Build** button on the bottom bar. It **never opens by itself**. It glows when a choice is waiting; clicking it opens the board.
- The board holds three **builds**. Under each build are its two **medium** choices (each a pair: pick one). Below those are the **minor** picks, bought with points.
- Order of choices, all driven by progress, not by the clock:
  1. **Big choice at the start:** pick one of three builds. It glows from the first tick. Until it is picked, the town has no build.
  2. **Medium choice 1** opens when the town hall reaches **Town**: one of two.
  3. **Medium choice 2** opens when it reaches **Boomtown**: one of two.
  4. **Minor choices (two):** the town earns a **point** each time it grows (my call: one point for every 4 buildings finished, houses and walls excepted). A minor pick costs 2 points. You get at most two minor picks.
- Every pick is permanent for the match.

## The three builds (first content; numbers live in defs.json)

Each build sets four things:
1. **Soldiers:** which special soldier kinds and buildings the town can have.
2. **Shop:** which items the shop sells; heroes then build from those items only.
3. **Hero path card:** replaces the separate squad-card pick.
4. **Look:** a roof colour and a prop on the town's buildings.

| Build | Soldiers it opens | Shop leans to | Hero card | Look |
|---|---|---|---|---|
| **Iron Horse** (steel and steam) | iron wagons, Gatling wagons, field cannons | blasting caps, dynamite, nitro crate, scope, hangman rifle, ironclad | Gunpowder | dark iron roofs, smoking stacks |
| **Open Range** (riders) | riders come more often, hawkers, ammo mules | spurs, horseshoe, saddle, pony express, trail knife, buffalo coat | Fast Horses | red barn roofs, fence and banner |
| **Medicine Show** (healing and sparks) | medics, sparkers, tonic sellers, preachers, airships | pearl grips, lightning coil, telegraph key, duster coat, spyglass | Grit | striped canvas, lanterns |

The medium choices, as **A or B**:

| Build | At Town | At Boomtown |
|---|---|---|
| Iron Horse | **Gatling Line:** Gatling wagons come twice as often. **Rail Raiders:** the Railroad Station is free and its train drops soldiers on your trail | **Siege Works:** field cannons join every other squad. **Armored Column:** an iron wagon leads every squad |
| Open Range | **Stampede:** every 2 minutes a pack of riders charges the busiest trail. **Posse:** riders go for enemy heroes first, and a downed hero pays the town | **Hawk Eyes:** a hawker walks with every squad. **Supply Train:** an ammo mule walks with every squad |
| Medicine Show | **Revival Tent:** a soldier that falls comes back once, at home. **Storm Callers:** sparkers come twice as often | **Sermon:** a preacher walks with every squad. **Sky Dock:** airships come out |

**Minor picks** (one shared list; my call): Bell Tower (one more soldier in every squad), Bounty Board (gold for each enemy hero downed), Wanted Posters (enemy heroes show on the map), Water Tower (your buildings mend slowly), Lookout (towers see further). Each one does something you can see; none is a hidden percentage.

## Goes away

- The soldier stat research in the Smithy, Magic Workshop, Church and the soldier buildings ("Sharper Lead I–III" and the rest) is removed from the core game, along with its buttons. University research stays for now (my call: it is the defence place the owner added on 23 Dec); say so to the owner.
- The separate squad-card pick, which the build's hero card replaces.

## Town hall

Upgrading to Town and to Boomtown gets dearer, so it takes gathering. Target, measured by a 24-match batch with bots: Town at about minute 10 on average (now about 8), Boomtown at about minute 17 (now about 13–14). Show the before and after tables.

## Rules for the build

- Rules in `Assets/Game/Sim/HouseRules` (core game). Choices are commands: `PickBuild`, `PickBranch`, `PickPerk`. State lives in `MatchState`, so it goes into saves, replays and LAN. All numbers and texts are in `defs.json` under `houseRules.stream.board`.
- Reuse what exists (kinds, places, trains, hero path cards, the shop). Where a choice needs new code, keep it small.
- Bots pick a build at the start (spread by seed and seat), pick branches when offered, and spend points.
- Fun first: playable before balanced. One balance pass on the town hall only.

## Approaches considered

1. **A board with fixed moments tied to progress (chosen):** a big pick at the start, two medium picks at the town hall upgrades, and two minor picks for points. Few choices, and each is easy to see.
2. A tree you spend points on all match: more freedom, but back to many small choices.
3. Picks on the clock: simpler, but the owner wants progress, not time.
