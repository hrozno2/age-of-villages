# Age of Villages: master plan to a full game

Written 2026-12-20 at the owner's request: "make a comprehensive master plan including everything weve discussed to make a full featured
game. then build it." This is the one list to work from. Each line links to its own design where there is one; if two disagree, the newer
wins, and this file says so. Parked ideas stay in `LATER.md`.

## The game in four sentences

You run a Wild West boomtown; five heroes fight for it on their own. You never command a hero: you decide what the town gives them. Read
your posse, build the town that posse needs, send soldiers that set up its abilities, and watch the fight turn because of something you
built. A match takes 22 to 28 minutes and ends with a fallen Town Hall.

**The test for every feature:** does it visibly help a hero win, and does it make the screen calmer or busier? Busier needs something
else taken away.

## What exists now

Three lanes with towers, High noon and Sundown; eight heroes with build paths, items and one ability; a town with research, levels,
walls, gathering, market and wagons; an army board; weather and ground hazards; over 20 maps; four factions; humans, orcs, elves,
Glacians, with ancient elves and hags built but not merged; a campaign map with 24 regions and story; LAN for two to four; saves, replays,
audiologs, music and sound; Mac, Windows and Linux builds (the last two never run on a real machine).

## The order

Each phase ends with something to play. "Done" means: rules tests green, screens looked at on three sizes, 60 frames a second on Low, the
Unity project and the installed app updated.

### Phase 1. Land what is finished

1. Heroes near soldier size with a ring and glow instead; gates that stand open; walls and gates that need no workers.
2. Builder gathers by hand; hunger stops at three people.
3. Hag Covens, ancient elves and two maps; teams, three and four bases, the five-seat final battle.
4. Big fights on a countdown (fun stage 1) and the Sheriff's Hand powers (fun stage 2).
5. Training missions that teach one thing at a time (8 tutorial missions, 7 campaign chapters).

### Phase 2. The town worth building

Design: `specs/2026-12-20-land-and-buildings-design.md`, `specs/2026-12-20-openings-design.md`, `specs/2026-12-20-match-pace-design.md`.

1. Main street: nine hero buildings, 2, 4, then 5 places. Replaces the Meeting House.
2. The town grows: radius 14, 17, 20.
3. Trees, veins and herds that run out; felled woods become building land. No rings.
4. Outposts with three places each: Storehouse, Bunkhouse, Sawpit, Stamp mill, Ranch, Guard post, Relay station, Deep shaft.
5. Two places at outer towers, one at inner: water wagon, ammunition, barricade, bandages, signal lamp.
6. Four openings with a gift for the founding building. **Changed:** no camp limit, the land does that job.
7. The calmer pace: three acts, first wave at 1:15, hero builds asked one at a time. **Changed:** this replaces the fun plan's "first
   choice within 30 seconds".
8. The bot plays all of it. One balance pass.

### Phase 3. A screen you can read

Design: `specs/2026-12-20-ui-redesign-design.md`, in wood.

1. One wood style. Resources on top, one console below with minimap and building, one message place. Everything else opens on demand.
2. The army board shows three separate lanes, named and coloured like the lanes on the map.
3. Details on hover, everywhere, the same card. New menus in wood and leather; the paper is gone.
4. Every building, soldier and item gets its own picture.
5. From playtests: double-click selects all of a kind and upgrades them together; a building that cannot be built says why; a building
   with a hidden benefit shows when it pays; repeated level-ups become one button.
6. Fog of war on screen and minimap; own heroes always shown.

### Phase 4. A world that looks like a place

Design: `specs/2026-12-20-art-direction.md`. Qualities to reach, from the owner's reference pictures: small people beside real buildings,
low sun and long shadows, layered red rock, worn planks, clutter in every yard. Our own shapes throughout.

1. Light and colour first: it changes every picture at once.
2. Every building redrawn in families (homes, trade, law, industry, hero buildings, defence), then each people's version.
3. Soldiers, then heroes: clear outlines from the play camera.
4. Canyon walls, bridges, rail spurs, graveyards, wells, wagons. Each map its own landmark.
5. Dust, smoke, washing on lines, birds: things that move while nothing happens.

### Phase 5. Fights worth watching

1. A showstopper per hero at level 6; a choice of two at levels 3 and 9.
2. Heroes help each other: cover a friend in retreat, shoot one target, stop trading places. Defenders go to what is being hit.
3. Prices on heads, streaks, the announcer; panels fold away in a fight; one line afterwards says what your town did for it.
4. Late goals: Masterworks, the siege train, a landmark.
5. Replays of great moments as short scenes, always optional; the opening scene's camera fixed.

### Phase 6. The campaign, whole

1. Main story from the land race to the final battle of four against the hags, with training chapters at the front.
2. Nations joined by force or by treaty, both equal; what you bring decides the last battle's bonuses.
3. Glacians and ancient elves unlocked on the way. Then the bonus campaign "The Long Winter" from the other side.
4. Dialogue, a character for every leader, difficulty that climbs; coastline and regions clear on the map.
5. Voices for the 38 audiologs, only after the owner approves the script.

### Phase 7. More to come back for

1. Maps, second wave: Gnomon Basin, Ropewalk Mesas, thin ice, the lava surge. Every town answers its map's danger with gear, buildings
   and soldiers.
2. The Dustbound people.
3. A fourth and fifth kind of posse; enemy towns with different characters (rusher, hoarder, fortress, raider).
4. Records between matches: posses played, maps won, best moments, one suggestion.
5. Harder bots that are cleverer, not richer.

### Phase 8. Ready for other people

1. Balance on 60 or more matches per question. Seats, peoples, factions, posses and openings inside 40 to 60%.
2. Long runs overnight: crashes, stuck units, memory, saves.
3. Windows and Linux on real machines, then LAN between different systems. A weak laptop holds 60 on Low.
4. Settings: keys, text size, colour-blind team colours, sound levels. Credits.
5. Public release on the playtest page with notes and a way to report a bug.

Not planned: play over the internet, commanding heroes by hand, other games' art or names.

## How we know

| | Today | Goal |
|---|---|---|
| Different openings among matches | nearly one | four, none above 40% |
| Wood and gold from outside the town after minute 12 | not measured | half |
| Hero gold left at the end | about 20,800 a side | under 4,000 |
| Big contested fights in 12 minutes | 0 | 3 |
| Side behind at minute 8 still wins | 63% of 12 matches | 35 to 45% |
| Match length, middle value | 28 minutes | 22 to 28 |

The real test stays the owner saying "one more match".

## How it is built

- Two or three builders at once, one area each, because the Mac froze with more. Rules first, then screen.
- One merge at a time, with the full rules tests and then Unity.
- After each phase: Unity folder and installed app updated, short note on what to try.
- Pushing, merging to main, publishing and making voices each wait for the owner's yes. Work pauses at 90% of weekly use.

## Waiting for the owner, not blocking

Fog of war: does the bot also play blind (recommended: no, screen only). LAN: own colours or always red and blue. Audiolog script. Names
for dwarves, gnomes and goblins as peoples.

## Running side by side (20 December, evening)

The owner asked for as much as possible in parallel, a look at each little thing in the game, and a release at the end.

| Lane | Branch | Part of the plan |
|---|---|---|
| Hand gathering, hero size, gates, wells | feature/hand-gather | 1 and 2 |
| Big fights | feature/fun-1-big-fights | 1 |
| The Sheriff's Hand | feature/fun-2-sheriffs-hand | 1 |
| Training missions | feature/training | 1 |
| Resources that run out, town growth, outposts | feature/land | 2 |
| Every building's look | feature/art-buildings | 4 |
| Every unit, hero and monster | feature/art-units | 4 |
| The game updates itself | feature/auto-update | 8 |
| Screens in wood | starts when big fights and the Sheriff's Hand are merged (same files) | 3 |

Then: full rules tests and Unity, the local Unity folder and the installed app, push to GitHub, and a playtest release
that installed copies update themselves to. After that, a release whenever finished features are ready.
