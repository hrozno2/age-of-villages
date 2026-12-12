# Age of Villages — match proof of concept

Date: 2026-12-12. Status: awaiting approval.

Items marked **(call)** were decided by the designer-assistant, not stated by the
game's author. Everything else is the author's.

## Intent

An RTS where you are the mayor, not the general. You build and run a Wild West
town with early electricity; the town produces an army that marches and fights by
itself. The player who builds the smartest town wins, not the one who clicks
fastest. Inspirations: Warcraft 3 custom maps in the Castle Fight style, Dawn of
War strategic points, Age of Empires building, Frostpunk's survival squeeze,
Teamfight Tactics' formation board, Ball x Pit's building synergies.

This document covers the first of three stacked projects:

1. **The match** (this document): one 20–30 minute game against a bot.
2. Multiplayer with teams.
3. A campaign: a world map of cities, trade routes and factions where each
   battle is a match and its result moves borders.

## Goals for the proof of concept

- One complete match, single-player against a bot, on one simple map, with one
  faction, lasting about 20–30 minutes.
- The town is the main game: population, resources, buildings whose placement
  matters.
- The war grows out of the town: buildings unlock units, population fills the
  army, a formation board shapes each wave, and waves fight on their own.
- Playing it answers: is laying out the town satisfying, and does the battle
  feel like *my* doing even though I never command a soldier?

Success looks like: two noticeably different town layouts produce noticeably
different matches; letting the town starve visibly stalls the army; a board
synergy is something you can see win a fight.

## Non-goals (planned later, must not be blocked)

Heroes and hero abilities, races and factions, building-granted active
abilities, building on captured points, trade routes and marketplaces, bandit
raids, "buildings protect other buildings" sieges and choosing siege targets,
walls in layers and multi-level bases, economic victory, multiplayer, campaign,
final art, sound, saving.

## Anti-goals

- The player must never be able to select or order a combat unit.
- No design that makes the proof of concept a throwaway: multiplayer and the
  campaign must be able to plug in without rewriting the match rules.

## The match

### Map **(call)**

A square tile grid, roughly 96×96. Two towns in opposite corners. Three capture
points spread across the middle. Each town hall has a circular **build zone**
around it (about 14 tiles radius); nothing can be built outside it. Inside or at
the edge of each zone: forest tiles, one or two gold veins, fertile ground.
Mirror-symmetric so the bot and player start equal.

### What the player controls

- **The master builder**: the only unit that takes orders. Choose a building,
  place it on the grid; the builder walks there and builds it over time. Orders
  queue. In the proof of concept the builder has no abilities and cannot die
  **(call)**.
- **Production choices**: which unit types are on the formation board.
- **The target**: which capture point, or the enemy town, the waves march on.

### Resources

- **Food, wood, gold**: stockpiled numbers.
- **Electricity**: arrives mid-match. Not stockpiled **(call)**: a generator
  burns wood and powers every building within a radius; powered buildings work
  better or unlock a stronger mode.

### Population

- People are the one number everything runs on.
- Houses set the cap. Population grows while there is spare food and housing.
- With no food, people die over time.
- Every working building needs workers; understaffed buildings produce
  proportionally less. Workers are assigned automatically **(call)**.
- Each filled slot on the formation board enlists one person, who stops being a
  worker. If population falls below the number enlisted, slots go inactive from
  the back row forward until it fits **(call)**. So starvation stalls the war.
- A soldier dying in battle does not reduce population in the proof of concept
  **(call)**; the enlisted person is reused next wave. Revisit after playtesting.
- Electricity is gated only by the Generator's price **(call)**, which is set
  high enough that it arrives mid-match.

### Buildings **(call: this specific list and its synergies)**

About a dozen, every one with at least one placement rule. Numbers are data to
be tuned by the builder.

| Building | Does | Placement synergy |
|---|---|---|
| Town Hall | Start building; lose it and you lose | Centre of the build zone |
| House | Raises population cap | Grows faster near a Saloon; penalised next to Sawmill, Mine or Generator |
| Farm | Food | Must be on fertile ground; boosted by an adjacent Windmill |
| Windmill | Boosts adjacent Farms | — |
| Sawmill | Wood | Output scales with forest tiles within a short radius |
| Gold Mine | Gold | Must sit on a gold vein |
| Saloon | Speeds population growth nearby | Radius effect on Houses |
| Generator | Electricity; burns wood | Powers buildings within its radius |
| Smithy | Stronger units | Boosts military buildings adjacent to it |
| Sheriff's Office | Unlocks Deputies (tough, short range) | — |
| Shooting Range | Unlocks Gunslingers (ranged damage) | — |
| Stable | Unlocks Riders (fast, hit the back line) | — |
| Tesla Workshop | Unlocks Sparkers (area damage) | Only works while powered |
| Watchtower | Shoots enemy units in range | Becomes a Tesla tower while powered |

The House penalty is deliberate: it makes industry and housing compete for the
same ground, so no layout is free.

### The war

- **Waves.** On a fixed interval (about 45 seconds **(call)**) each town spawns
  one wave at its town hall: one unit per active slot on its formation board.
- **Formation board** (TFT-like, in the UI). A grid of slots, 3 rows × 6 columns
  **(call)**: front, middle, back. Each military building you own provides a
  number of unit tokens of its type; drag tokens onto slots. The wave spawns in
  that arrangement and keeps it loosely while marching.
- **Board synergies.** Every unit type carries traits **(call: 4 unit types, 3
  traits for the proof of concept)**. Having enough units of a trait on the
  board grants the whole wave a bonus, with thresholds like 2 and 4.
- **Standing army, not a flood (call).** Each board slot has at most one living
  unit. A wave only respawns the slots whose unit has died, so the army never
  exceeds the board and unit counts stay bounded.
- **Wave cost.** The author wants the town to have to keep the units going. Each
  unit spawned costs a little food and gold **(call: these two, per spawn)**. If
  the town can't pay, that slot stays empty this wave. This is the gold sink
  that keeps the economy mattering all match.
- **Behaviour (call).** All of a side's living units march toward its current
  target and redirect when the player changes it. On the way they fight any
  enemy unit or tower in range. At a capture point they take it and hold it
  until retargeted. Sent at the enemy town, they head for the town hall,
  fighting towers and units in range and breaking any building that blocks
  the way.
- **Buildings can be destroyed (call).** A destroyed building stops giving its
  effect at once: lost Houses lower the cap, a lost military building removes
  its tokens from the board. It can be rebuilt at full price. No repair yet.
- **Buildings block movement.** Layout is defence as well as economy. A
  placement is refused if it would cut the town hall off from the edge of the
  build zone **(call)**. Units push apart softly rather than colliding hard
  **(call)**; rows matter through who meets the enemy first, and Riders reach
  the back line through their targeting rule.
- **Capture points.** A side holding a point uncontested for a few seconds owns
  it. Owned points pay a gold trickle **(call)**. Nothing can be built there yet.
- **Ending.** Destroy the enemy town hall to win; lose yours and you lose. The
  player can resign. "Hold all points" victory is planned, not in this slice
  **(call)**.

### The bot **(call)**

A scripted opponent: follows one of a few fixed build orders, fills its board
with what it has unlocked, and retargets its waves on a simple rule (nearest
point it doesn't own, else the enemy town). It plays through the same commands
the player does and gets no cheats. It needs to be a fair sparring partner, not
clever.

### Screen

Desktop only (Linux and Windows), mouse and keyboard. Angled top-down RTS
camera with pan and zoom **(call)**. On screen: resource and
population bar, building menu, formation board panel, next-wave timer, target
selector, and the map with the build zone outlined. Placing a building previews
its synergies (which neighbours it would boost or hurt) before you commit; this
preview matters, since placement is the core decision.

## Approaches considered

1. **Ordinary Unity objects**, each building and unit a scripted object using
   Unity's pathfinding and physics. Fastest to first pixels. Results are not
   exactly repeatable across machines, so multiplayer later means rewriting the
   core. Rejected for that reason.
2. **Rules separate from visuals** (chosen). The match runs as plain rules code
   on a fixed clock; Unity only draws it; every player action is a command.
   Slightly more structure up front; the bot, automated tests, replays,
   multiplayer and the campaign all hang off the same command stream.
3. **Unity's entity system (DOTS) with its networking.** Built for tens of
   thousands of units; this game has a few hundred. Too slow to iterate on.

The author approved choice 2.

## Look

Placeholder art, but not grey blobs: the author wants enough colour and texture
to imagine the finished game. Every building and unit type must be recognisable
at a glance by silhouette and colour; the ground shows dirt, grass, forest,
fertile soil and gold veins as distinct textured surfaces; the two sides have
clear team colours; the palette reads as Wild West (dusty earth, timber, brass,
with electric blue for anything powered). Simple shapes and simple materials are
fine. How this is achieved is left to the builder.

## How it is built **(all calls)**

- **Simulation**: a C# assembly with no reference to `UnityEngine`. Holds all
  match state and advances it in fixed ticks (10 per second). State uses
  integers or fixed-point numbers, not floats, so identical commands give
  identical results on any machine.
- **Commands**: the only way to change the simulation from outside
  (place building, set board slot, set target, resign). The player's UI and the
  bot both produce commands.
- **Match boundary**: a match is created from a setup description (map, starting
  towns, who plays each side) and ends by reporting a result. That is the seam
  the campaign and multiplayer will use.
- **Movement**: units path over the tile grid toward their target; no Unity
  physics or NavMesh in the rules.
- **View**: Unity scenes and scripts that read simulation state each frame,
  smooth between ticks, and draw the placeholder art (see Look). Real models come later
  through the existing Blender export in `Tools/blender/`.
- **Definitions**: buildings, units, traits and all numbers live in data, not
  code, so tuning needs no programming.
- **Tests**: the simulation is covered by Unity EditMode tests that run without
  opening a scene (economy, population, synergies, wave spawning, combat, win
  conditions, and the bot completing a match against itself).
- **Existing project**: Unity 6000.7, URP 3D template, Input System and
  Cinemachine already installed. The cloud sign-in, save and config scripts that
  project creation added (`Assets/PlayerAuthentication`, `Assets/PlayerSave`,
  `Assets/LiveOps`) are left untouched and unused.

## Left to the builder

Exact numbers and balance; tile sizes and map layout details; the pathfinding
method; worker-assignment order; UI framework and layout; how definitions are
authored and loaded; placeholder visuals; code structure inside the two layers.
