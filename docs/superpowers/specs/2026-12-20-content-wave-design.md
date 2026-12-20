# Content wave: maps, peoples and the campaign story

Date: 2026-12-20. Written from the owner's idea lists of the same day, kept word for word in
`docs/superpowers/reference/2026-12-20-owner-ideas-maps-races.md`. Not yet approved by the owner: the verdicts,
names and numbers here are proposals. Questions only the owner can answer are at the end.

## What the owner asked for

- Evaluate the map and race ideas for fit, and build as much as fits.
- Make it all match the owner's world (Vitroseau, the D&D notes).
- Campaign: nations race for the treasures of unknown lands, pulp-adventure tone. Halfway they uncover the Glacians
  and the ancient elves; both become playable. Then the fight is to unite the nations, by force or by diplomacy,
  against the Glacians, ancient elves and hags. After the main campaign, a small bonus campaign from the other side.
- Unique mechanics and a unique playstyle for each race, differing the way the four sides of a classic fantasy RTS do.

## Measures every idea is judged by

1. **North star:** the player runs the town; heroes fight on their own. An idea fits when it gives the town something
   to build, time or aim that changes how the hero team's fight goes. Direct control of a hero does not fit.
2. **Determinism:** timed rules, seeded RNG (`s.Rng`), no floats, terrain changes only at fixed ticks.
3. **60 fps on low-end machines:** per-unit cost is a terrain or table lookup; anything that re-paths does it at
   most once per event, never per tick.
4. **Rule code needed:** "data" (numbers and text), "one system" (a new small system with tests), "engine"
   (touches pathing, vision or the save format widely).
5. **Bots can play it:** every new lever needs a bot rule or the bots lose to it for free.

## Naming rule and replacements

Nothing owned by another game, film, book or published tabletop setting ships: no names, creatures, terms or
recognisable designs. The idea lists use such references as shorthand; each is replaced below. Folklore words in
common use (thunderbird, banshee, golem, ghost) are allowed; the game already has a Thunderbird boss.

| In the idea list | Used instead | Why |
|---|---|---|
| Dead Man's Express, Iron Leviathan | **Ironhorse Cut**, the **Night Freight** | original names; "leviathan" kept out to avoid a monster train |
| High Noon at the Sundial | **Gnomon Basin** | "High noon" is already the game's own end-phase term; keep it for that |
| Hanging Gardens of Perdition | **Ropewalk Mesas** | original |
| Brimstone Gulch, Balrog-style demons | **Ashfall Caldera** (already built), **cinder brutes** | the demon type is owned; a plain fire beast is not |
| The Tesla Frontier, Volt-Troopers, Isu-style strike, Necron pylons | **Thunderhead Strand** (built) with **lightning rods**; "charged" troops | a real inventor's name and three owned terms |
| Frostbite Pass, Wendigo | **Hoarfrost Pass** (built), **rimewalkers** | the creature belongs to living peoples' tradition; an original ice stalker instead |
| Underdark Boomtown, Mind Flayer, Drow, Kobold | **Glowdeep Diggings**, **the Lamplighter** (a boss), **Cantian deep crews** | owned setting terms and creatures |
| Davy Jones' Saloon, Kraken | **The Drowned Bell**, **the Reach** (a many-armed thing in the breach) | owned/famous names |
| Vault of the First Sheriffs, Pieces of Eden, Desynchronization, Memory Echoes, Glyph Nodes | **The Surveyors' Vault**, **Advancement relics**, **the Recall**, **echoes**, **seal stones** | owned terms; the owner's world already has the Age of Advancement |
| Boneyard Roulette, titan god | **The Wheelhouse** | original; no dead god needed |
| High Noon on a Dying God, Lovecraftian, Acupuncture Spires | **The Sleeper's Back**, **nerve spikes** | original; an Outer Cabals wonder |
| Ironclad Syndicate, Warforged, Eberron | **Humans** of the four nations (the Brass Dominion is already the rail company) | fits the world as written |
| Pale Riders, Strahd, Vampire Counts, Zerg creep, Boot Hill | **the Dustbound** (the dead of the Dust Calamity), **grave soil** | owned names; ties to the owner's own calamity |
| Badlands Horde, Orks, Grots, WAAAGH, Mad Max | **Orcs of Bomyardia's dry south**, **powder boys**, **the Ruckus** | owned terms; the owner already defined these orcs and their fist-pistols |
| Wild Spirit Clans, Night Elves, Wood Elves, Skinwalker, tepees and totems | **Elves** (Ingen and Qiaatian groves), **shapetaker**, **wagon-halls** | owned names; the last two belong to living peoples and are not ours to use |
| Brimstone Cult, Tieflings, Chaos Cultists, Gambit, the Repo Man | **the Hag Covens** and their **bargains**; **the Collector** | owned terms; the owner named hags as an enemy, and bargains suit them |
| Gilded Precursors, Isu, Necrons, Warforged, holograms | **the Ancient Elves** (Elvenkin of the Age of Advancement), **brass sentinels**, **echoes** | owned terms; the owner's elves are the heirs of the old machines |
| Deep-Earth Prospectors, Underdark, Drow, Kobolds, Mind Flayers | **Glacians** and their **ice galleries**; Cantian deep crews as map flavour | owned terms; the Glacians slept under the ice |

## A. Verdicts

### Maps

| Idea | Verdict | Reason |
|---|---|---|
| Dead Man's Express | **Build smaller** as Ironhorse Cut | The train rule exists (`defs.json` `train`, Bitter Flats). Three rail lanes and a town-built switch are small. Loading siege onto the train: later. |
| High Noon at the Sundial | **Build smaller** as Gnomon Basin | A shadow that moves lane to lane on a clock is a timed lane modifier (one system). Mirror pylons become one town building. Vaporising bosses: no. |
| Hanging Gardens of Perdition | **Build smaller, wave 2** as Ropewalk Mesas | Blowing a bridge changes pathing mid-match. Needs the shared "shifting ground" system first. |
| Brimstone Gulch | **Already covered**, plus a surge in wave 2 | Ashfall Caldera and lava flows are in the hazard lane. The rising lava is a shifting-ground event. Dams: later. Buildings catching fire: build smaller as ashfall damage to wooden buildings unless a Bucket Brigade is built. |
| The Tesla Frontier | **Build smaller** on Thunderhead Strand | Lightning exists. Add a town-built Lightning Rod (protects, and charges the next wave when struck) and electrified fords during a storm. Orbital strike anywhere: no (a free global nuke is not a town-design choice). |
| Frostbite Pass | **Already covered**, plus thin ice in wave 2 | Hoarfrost Pass, ice and a snowed-in map are in the hazard lane. Add Braziers now (one building). Thin ice that breaks is a shifting-ground event. Near-zero visibility needs fog of war: later. |
| Underdark Boomtown | **Later** as Glowdeep Diggings | Cave-ins are shifting ground; the look (dark cavern, glowing crystal) is new art; "sound fog" needs fog of war, which is not built. |
| Davy Jones' Saloon | **Later** as The Drowned Bell | The current (units pushed sideways) is today's wind push, so the rule is cheap; the underwater dome look is a whole new scene. Low priority. |
| Vault of the First Sheriffs | **Build smaller, wave 3**; direct hero control **does not fit** | Echoes of fallen heroes fighting for 15 seconds is one system. Rewinding a quadrant is engine work for little gain. Taking control of a hero breaks the north star. Best used as a campaign set-piece map. |
| Boneyard Roulette | **Build now** as The Wheelhouse | The game has seeded random events (`RandomEvents.cs`, `objectives.json` `events`). A boss kill that draws one of six map-wide events is data plus a trigger. |
| High Noon on a Dying God | **Later, smaller** as The Sleeper's Back | Breathing ground is shifting ground again. Heroes turning on their own troops is confusing when the player cannot steer them; replace with a lane-wide fear (troops fall back). Fits the Outer Cabals. |

### Global modifiers ("house rules" for skirmish and campaign battles)

| Idea | Verdict | Reason |
|---|---|---|
| Gold Rush Fever | **Build now** | Gold income multiplier is data. Dropped gold sacks: the dead hero's purse share is left on the ground as a pickup a hauler collects (one small system; haulers already carry). |
| The Bounty Board | **Build now** | A `bounty_board` objective and the Compact's bounty already exist. Generalise: on a timer a Wanted mark lands on the richest hero of each side; the town whose hero lands the kill gets a free upgrade step. |
| Eclipse Mode | **Build smaller** now, full version later | Now: a permanent night look plus shorter ranged reach away from lit buildings (uses the weather range hook). Real darkness and ambushes need fog of war. |

The campaign already has battle modifiers (`openGround`, `deepSand`, `highGround`, `narrowPass`, `fords`,
`glassGlare`, `scrapHeaps`, `capitalWalls`). House rules use the same plumbing and appear as a pick on the skirmish
setup screen.

## B. Maps to build

All are Badlands-family layouts (128x128, the Badlands towns, `MapDef.Layout` reads Badlands), appended to the END
of `MapLayout`, with a `MapCatalog` entry and a `MapLook`.

### Ironhorse Cut (wave 1)

- **Layout:** a wide canyon with three straight rail beds as the lanes, low cuttings between them with gaps every 20
  tiles, camps in side gulches. Trestles where the outer lanes cross dry washes.
- **Set piece, the Night Freight:** first run at tick 2400, then every 2400 ticks (4 minutes), 100 ticks of warning
  whistle and a ground marker. It runs the middle lane by default with today's train damage rule.
- **The town's answer:** a **Switch House** (one per side, built at a marked siding near each town). The side that
  has thrown its switch most recently sends the next freight down the outer lane on the enemy's side of the map
  instead. Throwing costs gold and has a cooldown; the HUD shows where the next freight runs. Bots throw it when the
  enemy has more fighters on that lane than they do.
- **Default weather:** dust.
- **Reuses:** train rule and view, lane roads, the alert system.

### The Wheelhouse (wave 1)

- **Layout:** a square map, two long lanes round a gambling hall built into a great paddle-wheel in the middle; the
  Thunderbird roosts on it. Camps in the four corners.
- **Set piece, the Wheel:** each time a side kills the boss, the wheel draws one of six events from the seeded RNG
  and it lasts 600 ticks: Powder Night (fighters burst for area damage on death), Gravecall (a neutral pack rises at
  every ruin and walks the nearest lane), Gold Rain (all building costs minus 40%), Dead Calm (weather cleared),
  Double Stakes (hero purses doubled), Snake Eyes (both sides' towers stop firing for 150 ticks).
- **The town's answer:** a **Croupier's Post** (support building): each one you hold removes one event of your
  choice from the draw (max two). The draw stays seeded; only its table changes.
- **Default weather:** clear.
- **Reuses:** boss camp, `RandomEvents`, building cost and purse hooks.

### Storm answers on existing maps (wave 1)

- **Lightning Rod** (any race, defence building): lightning that would land within its radius strikes the rod
  instead; when struck, the next wave on the nearest lane gets +15% damage for its life. Thunderhead Strand's
  description points at it.
- **Brazier** (cheap, 1x1): removes the blizzard/snowfall movement and work slow in a small radius, for both sides'
  units standing in it, so placement along your own lane matters.
- **Bucket Brigade** (upgrade at the hall): ashfall and lava-adjacent buildings stop taking ember damage. Needs the
  ember-damage rule added to `ash` first (wooden buildings lose a little health during ashfall).
- **Electrified fords:** during `thunder`, Ford tiles deal light damage per second. Data on the weather.

### Gnomon Basin (wave 2)

- **Layout:** a round sun-bleached basin; three lanes fan out and rejoin round a sunken bronze dial with a tall
  pointer in the middle.
- **Set piece, the Shadow:** every 900 ticks the pointer's shadow moves to the next lane (north, middle, south,
  repeat). The shaded lane: both sides' fighters deal 15% less and a neutral dusk pack spawns at its midpoint once
  per pass. The other two lanes are "sunlit": heroes on them regenerate 1% health a second.
- **The town's answer:** a **Heliograph** (tower): once per shadow pass, flash a lane to make it count as sunlit for
  your side only for 300 ticks.
- **Default weather:** heat. **Reuses:** lane modifiers, camps.

### Shifting ground, then Ropewalk Mesas, thin ice and the lava surge (wave 2)

One shared system: a map may declare up to four **ground states** (lists of tiles that swap terrain) and a
timetable or triggers for them. A swap happens on a fixed tick, units on a tile that becomes impassable are moved to
the nearest walkable tile and take the state's damage, and flow fields are rebuilt once. It is in the save.

- **Ropewalk Mesas:** two plateaus joined by three rope bridges (the lanes) over a gorge. Each side can build a
  **Powder Plunger** at its end of a bridge; firing it (gold, long cooldown) drops that bridge for 900 ticks.
  Fighters on it fall (die); heroes are thrown back hurt. Either side can pay wood at a **Bridgewright** to bring it
  back early. At least one bridge always stands.
- **Thin ice (Hoarfrost Pass and the snowed-in map):** the tarn's ice breaks when more than N fighters or a siege
  unit stand on it; the hole stays water for 1200 ticks.
- **Lava surge (Ashfall Caldera):** every 2400 ticks the low side paths flood with lava for 600 ticks and the camps
  there walk to the nearest lane and fight whoever is on it.

### Later

Glowdeep Diggings (cave-ins, needs the dark look and fog of war), The Drowned Bell (currents), The Surveyors' Vault
(echoes; campaign set piece), The Sleeper's Back (breathing ground; Outer Cabals).

## C. Peoples

### How races and factions fit together

Today a race is a look, a name list and one small trait, layered beside four faction charters (Frontier Compact,
Rust Saints, Dune Kin, Brass Dominion). That stays: any race can still play any charter. What changes is that each
race gains **one signature mechanic** (a new small system), **one map tool** and **one town-wide ability**, so the
choice of people changes how you build, the way the charter changes what you are good at.

Rule that keeps the old matches unchanged: every new mechanic hangs off a building or button the old bots do not
use, and Humans keep "no change" until their mechanic's building is built. The pinned match (`...StillEndsAt9637`)
and the golden rows must not move.

### Mapping the seven pasted factions

| Pasted faction | Becomes | New or deepening |
|---|---|---|
| Ironclad Syndicate | **Humans** (the settlers of all four nations; dwarves and gnomes fold into "Cantian engineers" as flavour) | deepening |
| Badlands Horde | **Orcs** of Bomyardia's dry south | deepening |
| Wild Spirit Clans | **Elves** (today's elves: the surviving Elvenkin in the Ingen and Qiaatian woods) | deepening |
| Deep-Earth Prospectors | **Glacians** (their tunnels are ice galleries; they slept under the ground) | deepening |
| Gilded Precursors | **Ancient Elves** (Elvenkin who never fell: makers of the Age of Advancement machines, found in the Outer Cabals) | new |
| Brimstone Cult | **Hag Covens** (bargains with a price) | new |
| Pale Riders | **the Dustbound** (the dead of the Dust Calamity) | new, last, needs the owner's lore |

### Humans: the Supply Line

- **Mechanic:** a **Depot** building. Any training or hero building joined to the Depot by road tiles is "supplied":
  +10% wave size from it and hero respawn 10% faster. Roads are laid free by workers along the shortest path when a
  building is placed within reach; cut the road (an enemy raid, a hazard) and the bonus stops.
- **Map tool:** **Rail spur**: once a match, extend your road to a camp or objective site; haulers and wagons on
  roads move 20% faster.
- **Troops:** deputies with rifles, a wagon gun, the supply wagon that heals near it.
- **Hero archetypes:** the lawman marksman (stronger while a Wanted mark is up), the smith who upgrades nearby
  fighters, the powder engineer who is best against buildings and bridges.
- **Town ability, Armoured Freight:** call one freight down a lane of your choice (uses the train rule at half
  damage). Long cooldown.
- **Weakness:** slow to set up; a town with no Depot is plain.
- **Bots need:** place the Depot near the hall, prefer building sites within road reach, use the freight when the
  enemy has the larger wave on a lane.

### Orcs: the Ruckus

- **Mechanic:** a town meter, 0 to 100. It rises when orc fighters or heroes deal or take damage and falls over
  time. At 50: workers build 15% faster. At 100, for as long as it holds: wave fighters attack 15% faster and heroes
  ignore the "retreat at low health near a tower" rule. The meter is on the HUD.
- **Map tool:** **Powder Run**: send a powder boy (a fast fighter who bursts on reaching a building) down a lane;
  costs wood; fills Ruckus.
- **Troops:** fist-pistol gunhands (short reach, knock-back), bull riders, powder boys.
- **Hero archetypes:** the huge two-gun bruiser, the moonshine fire-thrower, the storm-caller on a great coyote.
- **Town ability, Scrap-Sling:** throw a ready-built guard post onto a spot you can see in the camps; it decays.
- **Weakness:** the Ruckus dies in a quiet game; orcs must keep fighting or they are Humans with thicker skin.
- **Bots need:** send Powder Runs when Ruckus is under 50 and wood is spare; sling the post at a contested camp.
- The Rust Saints charter already strips scrap for gold, so scrap stays a charter feature, not a second orc one.

### Elves: the Standing Groves

- **Mechanic:** every uncut Forest tile within reach of an elf lumber camp pays a trickle of wood ("the grove
  gives") instead of being chopped down; chopping still works and is faster income now but ends the trickle. Wells
  and rivers near the hall add a food trickle. Leave the land alone and the income outlasts everyone's.
- **Map tool:** **Regrow**: turn a stump or dune tile into Forest (blocks sight lines and slows fighters, as forest
  does) once every few minutes: a hedge across a lane edge, or a new grove.
- **Movable buildings:** support buildings (not the hall, not towers) can **strike camp**: pack into a wagon-hall,
  roll to a new site and unpack, at half their health until rebuilt. Uses the existing building-placement rules.
- **Troops:** wolf packs, thorn-bark walkers (slow front line), wind riders (mounted bows).
- **Hero archetypes:** the storm-caller who shifts the weather over one lane for a spell, the shapetaker who takes
  the form (and attack) of the last camp beast it killed, the long-bow ranger with the longest reach in the game.
- **Town ability, the Stampede:** a herd runs one lane from your end, pushing back everything and leaving forest
  tiles along its edges for a while.
- **Weakness:** thin walls and few fighters early; land that is burned or cut is income lost for good.
- **Bots need:** do not chop inside the grove radius while trickle income is higher; Regrow on the lane the enemy
  pushes; move a threatened support building rather than lose it.

### Glacians: the Ice Galleries

- **Mechanic:** **Gallery Mouths** (cheap 1x1). Any two of your mouths are joined underground: workers, haulers and
  retreating heroes step into one and come out of the other after a short delay. A mouth may be built anywhere your
  side has had a unit stand for 10 seconds, so the network grows where the heroes go.
- **Map tool:** **Sinkhole**: collapse the ground under a spot near one of your mouths: a crater of slow ground for
  a few minutes that also destroys enemy walls on it.
- **Troops:** shield-wall ice dwarves (slow, very tough), rime beetles (armoured, pull tower fire), crossbow crews.
- **Hero archetypes:** the mole-drill pilot who surfaces behind towers, the frost warden who slows a whole wave, the
  gallery scout who is invisible to towers while moving.
- **Town ability, Deep Winter:** start a `snowfall` spell over the enemy's half for 400 ticks.
- **Weakness:** slow on the surface and expensive; a broken mouth strands whoever relied on it.
- **Bots need:** keep one mouth at the hall and one behind the forward hero; retreat through the nearest mouth.
- Keeps today's trait (buildings +10% health).

### Ancient Elves: the Lattice (new; unlocked at the campaign's midpoint)

- **Who:** the Elvenkin who did not fall: keepers of the Age of Advancement, hidden behind the blue wall in the
  Outer Cabals, white stone and gold wire. Today's Elves are their lost cousins.
- **Mechanic:** **Spires** (pylons). Three Spires within range of each other close a triangle; your buildings and
  units inside it are **in the Lattice**: buildings regain health, towers reach 10% further, and a wave formed
  inside it marches out with a small shield. Break one Spire and the triangle opens. No gold mines needed inside a
  Lattice: each closed triangle pays gold by its area, up to a cap.
- **Map tool:** **Recall**: a fallen tower inside the Lattice stands again as an echo for 15 seconds.
- **Troops:** brass sentinels (shielded line), tending lamps (floating healers), prism posts (a wave fighter that
  plants itself as a small turret).
- **Hero archetypes:** the First Warden (a gilded gunhand who, once per life, returns to where and how he was five
  seconds earlier instead of dying), the surveyor who freezes a wave in place, the standing stone (a giant who is a
  Spire wherever he stands).
- **Town ability, the Sweep:** a beam crosses one lane; enemy fighters it touches fight for you for 10 seconds.
- **Weakness:** everything depends on three fragile points; slow, costly start; weak outside the Lattice.
- **Bots need:** a triangle template round the hall, then one toward the middle; rebuild a lost Spire first.

### Hag Covens: the Bargain (new; playable in the bonus campaign, then in skirmish)

- **Who:** the hags who kept the sleepers asleep and the unknown lands unknown. Crooked stilt-houses, lanterns,
  ledgers. They keep their word exactly.
- **Mechanic:** **Bargains**, struck at a **Ledger House**. Each is a strong, permanent boon with a permanent price,
  chosen from three offered (seeded): a hero deals +30% damage and loses 1% health a second in a fight; your waves
  are 25% larger and your towers 25% weaker; a camp beast fights for you and your next wave is not sent. At most
  four Bargains a match; they cannot be undone.
- **Map tool:** **Black water**: turn a ford or pond into a bog (slow, and it hides your units from towers).
- **Troops:** bog lurkers, crow swarms (fast, fragile), bound debtors (cheap fighters that pay a little gold on death).
- **Hero archetypes:** the card-reader (each cast draws a seeded boon or bane), the tar-witch (lays tar on a lane,
  then lights it), the Collector (a huge bailiff who is drawn to the richest enemy hero).
- **Town ability, Called In:** the richest enemy hero below 25% health is dragged to your hall's doorstep.
- **Weakness:** every strength is bought with a lasting cost; a hag town that bargains badly cannot recover.
- **Bots need:** a ranked list of Bargains per hero team; never take a price that hits the team's carry.

### The Dustbound (new; last, and only with the owner's yes on the lore)

- **Who (proposal):** those the Dust Calamity buried, who got up again. Lantern-eyed, sand in their coats.
- **Mechanic:** **Last breaths**: every death near a Dustbound **grave marker** (towers double as markers) banks one
  breath. Spend breaths to halve a hero's respawn or to add a rank of risen outlaws to the next wave. **Grave soil**
  spreads slowly from their buildings; their units regain health on it.
- **Map tool:** **Dusk**: a short eclipse over one quarter of the map (the night look plus the fog range rule).
- **Troops:** risen outlaws (slow, come back once), bone riders, wailers (lower enemy attack speed).
- **Hero archetypes:** the ghost gunhand who walks through walls, the grave preacher who raises fallen fighters, the
  pale baron who heals by hitting towers.
- **Town ability, the Long Drive:** a spectral herd runs a lane (the Stampede's rule, with a fear instead of a push).
- **Weakness:** weak when nothing is dying; needs a long, bloody match.

### Playstyle at a glance

| People | Resource twist | Map tool | Plays like |
|---|---|---|---|
| Humans | roads and a Depot | rail spur, freight | steady build-up, heavy pushes down supplied lanes |
| Orcs | the Ruckus meter | powder runs, slung outposts | constant brawling; strongest mid-fight |
| Elves | income from land left alone | regrow, moving buildings | patient, mobile, wins the long game |
| Glacians | gallery network | sinkholes | slow fortress with sudden appearances |
| Ancient Elves | Lattice triangles pay gold | recall, the Sweep | geometric fortress, late power |
| Hag Covens | Bargains (boon with a price) | black water | high risk, sharp spikes |
| Dustbound | last breaths from deaths | dusk | attrition; heroes that keep coming back |

## D. Campaign: "The Race for Kade"

Tone: pulp expedition adventure. Rival nations with maps, crates, rivals who arrive one day late, and things that
should have stayed buried. Told in the journal, the leaders' lines and discovery cards the campaign already has.

What exists and is kept: 32 regions on the owner's world map, four nations with leaders and temperaments, relations,
trades, pacts, peace and betrayal, unknown lands with discoveries, an eight-step "spine" of discoveries leading to
The Black Spire, and the Glacian unlock at Frostvault.

### Acts

**Act I, The Race (turns 1 to about 12).** Four nations race across the unknown west and south of Kade and on to the
Outer Cabals. New: every unknown region hides a **treasure** (an Advancement relic) as well as its discovery card.
The first nation to hold the region takes it. Each treasure is a small standing boon in battles (a free building, a
wave bonus, a hero item) and counts toward the ending. Rivals race for the same treasures: the AI values treasure
regions, and a rival taking one from under you is a journal beat.

- Beats: Westreach Isle (the first cairns, someone was here before); Shatterpine (the old survey, spine 1); Ironpass
  (the ledger for a harbour that does not exist, spine 2); Eastwatch Cape (the blue beacon pointing south-east,
  spine 3); Greenharbour (landing past the mist, spine 4).

**Act II, What Sleeps (the midpoint).** Two discoveries change the war.

- **Goldcrown, Under the Great Tree (spine 5):** the Ancient Elves' house under the tree. First contact; whoever
  discovers it unlocks **Ancient Elves** as a playable race (in skirmish, and as a people the player may field in
  campaign battles from then on).
- **Frostvault, the Sleepers' Vault (spine 7):** as built: the Glacians wake; **Glacians** unlock.
- **Redbough, the Broken Seawall (spine 6):** the wall was broken from the sea side, the forges are cold. The hags'
  mark is on the gate: they have kept both peoples asleep and the lands empty on purpose.
- The turn after both wakings, the **Elder Pact** enters the map as a fifth power holding Goldcrown, Redbough,
  Frostvault and The Black Spire (regions the player holds there are contested by an immediate battle, not simply
  taken). A waking house of each people sides with whoever woke them, which is why the player can field them.

**Act III, One Banner (to the end).** Each turn the Elder Pact gains **Dread** (a number) and attacks outward along
the spine. No single nation can take The Black Spire alone: the final assault needs the **Banner**.

### Uniting the nations: force or diplomacy (rules)

Each rival nation is in one of three states toward the player: **apart**, **sworn** (joined by diplomacy) or
**taken** (joined by force).

- **Sworn:** relation at or above the pact threshold, a pact in place, and the nation's **demand** met. Each nation
  has one demand, fixed by its temperament: the Compact wants a region returned and no broken pact on record; the
  Dominion wants gold and a treasure handed over; the Kin want food and safe passage (no attack on them for six
  turns); the Saints want every relic region you hold that has a ruin left unfortified for them. A sworn nation
  keeps its lands, sends an allied wave to your Elder Pact battles and lends its leader's hero for the final assault.
- **Taken:** the player holds the nation's capital. Its lands and income are the player's, but each taken nation
  adds **unrest**: its former regions cost food each turn and Dread rises faster while any nation is taken (the
  nations fought each other while the ice walked).
- **The Banner** flies when all three rivals are sworn or taken. Mixed is allowed.
- **Endings:** all sworn: "The Open Hand" (the best ending). All taken: "The Iron Road". Mixed: "The Long Table". Failing to raise the
  Banner before Dread reaches its cap is the loss condition alongside the existing ones.
- **Rules terms:** new state per faction (`Unity`: apart, sworn, taken), new `demand` per faction in
  `campaign.json`, new `dread` and `dreadPerTurn`, `dreadPerTaken`, `unrestFood`; `Wins` requires the Banner and The
  Black Spire. The AI nations may also swear to each other; a nation sworn to a rival counts against the player
  until won over or taken.

### Bonus campaign: "The Long Winter" (unlocks on any ending of the main campaign)

Played as the Elder Pact: Glacians, Ancient Elves and the Hag Covens. Six to eight battles on the same map, starting
at Frostvault and The Black Spire and moving out. Goal: stop the Banner from ever flying: hold the four Outer Cabals
regions for a set number of turns and take or bargain away two of the four capitals. The Hags' campaign tool is the
Bargain at map scale: offer a nation a boon with a price to keep it apart from the others. Finishing it unlocks the
Hag Covens in skirmish.

### Unlock table

| Unlock | Condition |
|---|---|
| Glacians (skirmish) | discover Frostvault (built today) |
| Ancient Elves (skirmish) | discover Goldcrown |
| The Long Winter | finish the main campaign, any ending |
| Hag Covens (skirmish) | finish The Long Winter |
| Dustbound | owner's call (see questions) |

## E. Build order

Rules for every lane: own worktree; touch only the files listed; in `defs.json`, `campaign.json`,
`campaign-text.json` and `MapLook.cs` only append new blocks or entries; commit `.meta` files; never push. Checks are
basic only (the owner's instruction of 2026-12-20): `bash Tools/view-compile.sh` with 0 errors, a filtered rules test
for the new system, one PlayMode "the match starts and runs a minute without errors" test, and a UI screenshot looked
at by the agent. No full suites, no balance batches. At most five lanes at once. Wave 1 starts when the four map
lanes now running (cliffs, props, storm visuals, hazards and two maps) are merged, because wave 1's map lane builds
on them.

### Wave 1

1. **House rules.** Gold Rush Fever, Bounty Board, Eclipse (small). Owns: new `Assets/Game/Sim/HouseRules/*`, a
   `houseRules` block in `defs.json`, `MatchSetup` (one new field), the skirmish setup screen's last step (a row of
   toggles), HUD chip. Done: each rule can be switched on in skirmish, shows on the HUD, a match with none on is
   unchanged.
2. **Orcs and Humans.** The Ruckus; the Depot and Supply Line; their town abilities. Owns: new
   `Assets/Game/Sim/Peoples/Ruckus*.cs`, `SupplyLine*.cs`, new buildings and numbers in the `races` block and
   `buildings`, HUD meter, bot rules for both, race cards' text. Done: an orc town shows and fills the meter; a human
   town with a Depot shows supplied buildings; Human against Human with no Depot is unchanged.
3. **Elves and Glacians.** Standing Groves, Regrow, strike camp; Gallery Mouths, Sinkhole, Deep Winter. Owns: new
   `Assets/Game/Sim/Peoples/Groves*.cs`, `Galleries*.cs`, their buildings and numbers, bot rules, views for the
   mouth and the wagon-hall. Done: each mechanic works in a match and the bots use it.
4. **Maps and storm answers.** Ironhorse Cut with the Switch House; The Wheelhouse with the Wheel and the
   Croupier's Post; Lightning Rod, Brazier, Bucket Brigade, electrified fords. Owns: `FamilyLayouts.cs`,
   `MapCatalog.cs`, `MapDef.cs` (layouts at the end), train rule extension, `RandomEvents.cs`, the three buildings,
   `MapLook` entries, thumbnails. Done: both maps start, bots finish a short match on each, the gallery test
   pictures them.
5. **Campaign story, part one.** Treasures, the Goldcrown unlock, the Elder Pact as a fifth power, Dread, Unity
   states, demands, the Banner, endings; journal and leader text. Owns: `Assets/Game/Sim/Campaign/*`,
   `campaign.json`, `campaign-text.json`, the campaign screen's panels (not the map view). Done: a campaign can be
   played from turn 1 to an ending by the auto-player; the screen shows treasures, Dread and each nation's state.

### Wave 2

6. Shifting ground (the shared system), then thin ice and the lava surge on the existing maps.
7. Ropewalk Mesas and Gnomon Basin.
8. Ancient Elves: looks, buildings, the Lattice, bot rules.
9. Hag Covens: looks, buildings, Bargains, bot rules.
10. The Long Winter bonus campaign.

### Wave 3 and later

The Dustbound; The Surveyors' Vault with echoes; Glowdeep Diggings, The Drowned Bell and The Sleeper's Back; full
Eclipse and sound-fog once fog of war exists; race hero rosters (three archetypes each as real heroes rather than
re-skinned existing ones) once the hero-design pass is done.

Dependencies to watch: lanes 2 and 3 both add buildings and bot rules (split by file, both append to `defs.json`);
lane 4 and the running hazard lane both edit `FamilyLayouts.cs` and `MapCatalog.cs` (start lane 4 after the hazard
lane is merged); the golden checksum test covers layouts up to Crown Mesa only until the new maps settle.

## Questions only the owner can answer

1. **Peoples and charters.** Keep "any race can play any nation's charter" with a signature mechanic per race (this
   design), or tie races to nations (orcs only as Bomyardian settlers, and so on)?
2. **Undead.** Do the risen dead exist in Vitroseau? Is "the dead of the Dust Calamity" right, or is there a better
   origin in your notes? Without your yes the Dustbound stay parked.
3. **Hags.** Who are the hags in your world (a named coven, a place)? The design makes them the wardens who kept
   the sleepers asleep; correct that if your notes say otherwise.
4. **Ancient elves.** Are they the Elvenkin of the Age of Advancement, living behind the blue wall in the Outer
   Cabals, as assumed here? Any names for their house, city or leader?
5. **Glacians as enemies.** Your notes say they do not seek war and have never lost one. Here most of them march
   with the hags while one waking hold sides with the player. Is that the split you want, or are the Glacians
   deceived, or bound by a bargain?
6. **Dwarves, gnomes, goblins, ogres, centaurs.** Do they exist in Vitroseau as peoples, or should they stay out
   (this design folds them into flavour only)?
7. **Demon-folk.** The Brimstone Cult's bargains went to the hags and its horned people were dropped. Do you want a
   horned or infernal people at all?
8. **Direct hero control** (from the Vault idea) is left out because it works against the core loop. Confirm.
9. **Endings.** Is "all sworn" the true ending, or should force and diplomacy be equal?
10. **Order.** Wave 1 puts peoples' mechanics and two maps ahead of the two new races. If you would rather see the
    Ancient Elves or the Hags on screen first, swap lane 3 with lane 8 or 9.

## Owner's answers, 2026-12-20 (these override anything above that disagrees)

1. Any race can play any nation's charter: "for now yes".
2. Risen dead exist in Vitroseau: "yes, add that as a race". The Dustbound lane is no longer parked.
3. The hags: "a nation of hag covens in south of bomyardia".
4. The ancient elves: "they are mostly died out, but are awakened by players from frozen state."
5. Glacians: "glacians are deceived by teh hags. hags are main villain."
6. Endings: force and diplomacy are equal. "depending on how many nations you convince or force you get bonuses
   for the final battle, which should be the only 5 player map, with four players against one enemy, but the one
   being the hags, so they have essentially a full built city, and the five players have to combine forces to
   defeat the hags, since they start with a huge advantage."

What this changes (my reading):
- The Elder Pact is led by the hags; the Glacians fight for it because they were lied to, and learning the truth is a
  story beat (and a natural way for a Glacian hold to change sides). The ancient elves are few: the player's own
  expedition thaws them, so their unlock is something the player causes, not an enemy that marches.
- The hag nation needs a home on the campaign board in the south of Bomyardia.
- The final battle is a four-against-one match on its own map: four allied towns (the player plus up to three
  nations, sworn or taken, each bringing a bonus) against one hag city that starts fully built. It needs the teams
  work (stages 2 and up of `2026-12-20-n-player-teams-plan.md`) and five seats, so it is its own lane after that.
- The Dustbound (risen dead) become a playable race lane.
