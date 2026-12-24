# Good neighbours: building synergy in the core game (24 Dec 2026)

The owner: "the placement bonuses are fun, and are shown when placing buildings. building synergy is something id like to expand."

## The rule
If two friends touch wall to wall, they help each other. Corners and gaps do not count, a second copy of the same friend
adds nothing, and no neighbour ever hurts. The choice is the wall: a Saloon, a Smithy or a Range has room for few friends.

## The pairs
One list: `houseRules.stream.neighbours` in `defs.json`. It replaces the buildings' own building-to-building and power
modifiers and `plan.pairs` in the core game; the old game keeps both.

| Pair | Gains | Friend | What it does |
|---|---|---|---|
| Saloon Row | House | Saloon | people move in twice as fast |
| Mill Field | Farm, Homestead | Windmill | half again as much food (the numbers are in `mills`) |
| Smith's Yard | every fighting soldier building | Smithy | its soldiers +40% damage (added to the building's level) |
| Storm Tower | the three built towers | Generator, running | shots leap to the enemies round the one hit |
| Second Gun | the three built towers | Shooting Range | half again as much damage |
| Last Call | Sheriff's Office | Saloon | every third Deputy brings one more |
| Powder Keg | Shooting Range | Powder House | each soldier's first shot explodes |
| Storm Cellar | Tesla Workshop | Magic Workshop | each Sparker's first bolt stuns soldiers |
| Full Charge | Stable | Farm, Homestead | each Rider's first hit knocks a soldier down |
| Lock and Key | Jail | Sheriff's Office | a hero locked up: four Deputies |
| Troop Train | Railroad Station | any soldier building | four more on every train |
| Peddler's Stop | Marketplace | Saloon | a chest of gold a minute, one a town |
| Called to Arms (Humans) | House | Sheriff's Office | enemies in town: a Deputy from each such House, then half a minute of rest |
| Shoulder to Shoulder (Orcs) | any soldier building | another kind | the Ruckus roars: two more soldiers each |
| Rooted Tower (Elves) | a trail tower | Grove | the Grove mends the tower |

## A new pair is one line of data
`a` gains, `b` is the friend ("@soldiers": every soldier building), `effect` is one of growth, mill, soldierDamage,
towerDamage, towerSplash, extraSoldiers (with `when`: sent, train, jail, raid, roar), firstBlast, firstStun, gold, mend.
`race` keeps it to one people, `room` lets the town have the extra soldiers alive, `worth` is what the bot gives the
spot. The defs validation names every mistake. The rules are in `Sim/HouseRules/StreamNeighbours.cs`.

Waiting for the Glacians', Ancient Elves' and Hags' rules (origin/lane/deep-races): Hot Spring (soldier building +
Bathhouse), The Grid (their links, by this touching rule) and Slow Candle (Apothecary + Saloon). Each needs one effect.

## True numbers
Power counted as "on" for every building that needs none, so towers always had +100% damage and camps and Farms +50%.
Those bonuses are gone and the numbers hold them: `houseRules.stream.numbers` (Watchtower 18, Gatling 12, Sharpshooter
68, Farm 90) and `haulerLoad` 18. At level 1 all are as strong as before. Bonuses in percent now count from the true
number, so a level or a mill gives a little more than it did (a level 3 Watchtower 45 a shot, was 42). Built towers lose
the splash they always had unless they stand by a running Generator; the trails' own towers keep it.

## On the screen
- Placing: friends in town get a gold outline, tiles that would touch one glow gold (only where the rules allow the
  building), each friend carries the pair's name, and one sentence a pair stands by the pointer; else "No neighbour here".
- Standing: a plank path and a small sign between the two, half laid while one is not finished. Only in the player's own
  town, built once when the links change; nothing moves and nothing costs time each frame.
- Cards: "Good beside: ..." with icons in the build menu, the active links on a standing building.
- Soldiers: the weapon glows, gold for steel, red, blue or pale for a first hit still to come.
- The guide teaches Smith's Yard only.

## Changed from the design
- The sign does not move: "without cost per frame" came first.
- One glow in four colours instead of four different figures (steel, barrel, coil, lance).
- Extra soldiers leave by the door of the building that gains (a Jail's four Deputies come out of the Jail).
- A Grove mends its tower 1% every two seconds, not at the soldiers' 8% a second, which no attack could beat.

## Measured
30 bot matches (seeds 1 to 30, Badlands, Humans, seats swapped) before and after, on the same base: links working a town at the end
14.4 and 28.6; median length 40 and 33 minutes; matches that ran to the 40-minute end 19 and 13; seats won 13:17 and 12:17 with
a draw; builds won Iron Horse 13 and 12 of 20, Medicine Show 11 and 11 of 16, Open Range 6 and 6 of 24.
