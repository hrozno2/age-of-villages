# Age of Villages: the whole game plan

Written 20 December 2026; core idea, simple match and road ahead rewritten 21 December (sections 1, 2, 6, 14, 21 to 24).
One document for the entire game: what it is, how every part works, how far each part is, and what comes next.
It draws on the master plan, the design notes in `specs/`, the parked ideas in `LATER.md` and the game's own data. Numbers are today's
data and will move with balancing.

**How far along a part is**

| Mark | Means |
|---|---|
| **In** | in the version in your Unity folder today |
| **Tonight** | written for the build of 21 December. Much of it is in 0.3.3, but these marks have not been checked line by line since |
| **Building** | an agent is working on it now |
| **Planned** | designed, not started |
| **Later** | an idea we keep, not designed in full |

## Contents

1. [The game in short](#1-the-game-in-short)
2. [How a match goes](#2-how-a-match-goes)
3. [The town](#3-the-town)
4. [The land and Outposts](#4-the-land-and-outposts)
5. [The heroes](#5-the-heroes)
6. [Soldiers and the army board](#6-soldiers-and-the-army-board)
7. [Defence](#7-defence)
8. [Your own powers](#8-your-own-powers)
9. [Big fights and map events](#9-big-fights-and-map-events)
10. [Peoples](#10-peoples)
11. [Nations](#11-nations)
12. [Maps and weather](#12-maps-and-weather)
13. [The campaign](#13-the-campaign)
14. [Learning the game](#14-learning-the-game)
15. [Ways to play](#15-ways-to-play)
16. [The screen](#16-the-screen)
17. [The look](#17-the-look)
18. [Sound, voices and scenes](#18-sound-voices-and-scenes)
19. [The computer player](#19-the-computer-player)
20. [Technology and releases](#20-technology-and-releases)
21. [The road ahead](#21-the-road-ahead)
22. [How we know it is good](#22-how-we-know-it-is-good)
23. [Decisions](#23-decisions)
24. [What we will not do](#24-what-we-will-not-do)

---

## 1. The game in short

**You run a Wild West boomtown. Five heroes fight for it, on their own.** You never command a hero. You decide what the town gives them:
gear, soldiers, healing, walls and horses.

**The town is a factory, and what it makes is a won hero fight.** Something goes in, something walks out of the gate, and you look for where
it is stuck.

It mixes two kinds of game: the building and economy of a classic strategy game, and the lanes, towers and heroes of a MOBA. The setting is
Kade, the New World of your own fantasy world Vitroseau: cowboys, railways and gold, with elves, orcs, ice folk and hags.

**The core loop**

1. **Goes in:** people, food, wood and gold. Three materials, no more.
2. **The town works:** training buildings make soldiers, the Hero Shop makes gear, Main Street heals.
3. **Goes out of the gate:** soldiers on the trails, the supply wagon with gear, rested heroes.
4. **You see what it did** on the trail.
5. **Find what is stuck,** fix that one thing, and look again.

The factory is something you **see**, not more to manage: ammunition, bottles and horses never become goods with stocks of their own.

**The two best moments** to protect, in your words: watching resources you locked down run up until a batch of items gives the heroes a
power spike, and getting a whole town together that works well.

**The test for every feature:** does it change what leaves the gate, how fast it moves, or how fast it recovers, and can the player see that?
If not, it stays out. If it makes the screen busier, something else has to go.

### What asks for your attention

This table is about the Full game; the simple match (section 2) needs only the buildings, the soldiers and the line that says what is stuck.
Every part is simple alone; together they are a lot. So each one gets a place in this table, and a new part must say which row it joins.
The third column is being built as a **town foreman** that does the routine for you, with a switch for each job in the settings. **Building**

| You do this all match | You choose this a few times | This runs by itself, and you may step in |
|---|---|---|
| place buildings | the opening, the town's direction, the landmark | three alike soldiers merge at the Smithy |
| place soldiers on three lanes | one build for each hero | heroes shop, use wells and drink bottles |
| the four powers | ride or hold at each big fight | the builder sets up tower helpers of the kind you picked once |
| | which Outpost to claim, and its three places | sets and neighbours show on the building card, never as a list to learn |

The test: a player who touches only the first two columns plays a full match and can win on normal. The third column is the difference
between good and excellent, never between working and broken.

---

## 2. How a match goes

### The simple match: the standard, and first to be finished

"I think we have too much going on." So a normal match has only what the core loop needs. **Planned**, first in the road ahead.

| Simple match | Only in the "Full game" (a switch) |
|---|---|
| Humans on Badlands, three trails, fog of war | other peoples and maps, marked "Experimental" |
| town sites that do not run dry | land that runs out, Outposts |
| training buildings, soldiers on the board, no merging | three alike merging into a better one |
| five heroes whose builds pick themselves; you may change them | provisions, discounts, bounties, escorts |
| Hero Shop; the supply wagon leaves by itself | sending the wagon by hand |
| wall and towers | the four powers, objectives, weather with effects |

For new players, one part of the Full game comes in after each match, with a sentence of its own.

**Three things make the factory readable.** **Planned**

- **What is stuck:** one line that is always there, naming the most useful next step, with a button. "No soldiers on the north trail. Build a
  Sheriff's Office."
- **What leaves the gate:** soldiers walk out of the building that trained them, and the wagon can be followed from the shop to the hero.
- **What it did:** a short line at the moment it counts, such as "Healed at the Bathhouse" or "First kill with the Hangman's Rifle". Only
  what really happened in the rules, and never more than one at a time.

No alarm without an answer: "Mine empty. You still have 2,300 gold. A new mine can stand here", and the place lights up.

The rest of this section describes the Full game. What the simple match keeps of the openings and late goals is settled when it is built.

### The three acts

A match takes 22 to 28 minutes and ends when a Town Hall falls. Each act opens with the Town Hall's next level. **Tonight**

| | Settle, 0 to 5 min | Grow, 5 to 12 min | Boomtown, from 12 min |
|---|---|---|---|
| You learn | people, materials, soldiers | a direction for town and heroes | how to finish |
| New in town | House, Farm, Homestead, Lumber camp, Sawmill, mines, Sheriff's Office, Smithy | Range, Stable, Saloon, Marketplace, Watchtower, Town Wall, Meeting House, Windmill | Generator, Tesla Workshop, big turrets, a landmark, the siege train |
| Fights | first wave at 1:15, one small fight near 4:00 | a big fight about every 3 minutes | bigger prizes |

**High noon** comes at minute 20: towers lose their protection and soldiers hit harder, step by step. **Sundown** at minute 40 ends a match
nobody has won, on the health of towers and halls. **In**

### Four ways to open

The first of these four you finish is your founding building. It keeps its gift all match; the others can still be built. **Tonight**

| Founding building | Gift | What you do without |
|---|---|---|
| Homestead | people come 40% faster | soldiers: the first wave is thin |
| Lumber camp | buildings cost 15% less and rise 30% faster | gold: heroes shop late |
| Mine | each hero starts with 60 gold; gold buys food | walls and people |
| Sheriff's Office | a posse clears monster camps, which pay food and gold | a steady income |

Nobody can starve to a dead end any more: hunger stops at the last three people, and the builder can gather by hand. **Tonight**

### Things worth saving for late

All three are **Tonight**.

- **Masterworks.** A hero with a finished build has one item remade by name, for 2,000 gold from its own purse.

  | Masterwork | What it does |
  |---|---|
  | The Last Word | hits also strike everyone round the target; 20% more damage |
  | The Widow's Coat | the hero stands up again once, with half its health |
  | Old Thunder | lightning strikes the five nearest enemies every 6 seconds |
  | The Pale Horse | the hero and everyone riding with it move 25% faster |
  | Judgement Day | 80% more damage to buildings |
  | The Mercy Bell | friends nearby take less damage and heal |

- **The siege train.** One big engine rolls down a lane you choose, and both sides see it coming. Ride with it, or ride against it.
- **A landmark**, one a town: Mercy Hospital (heroes come back sooner and heal anywhere), The Ironworks (a free siege train every 4
  minutes), Trophy Lodge (18% more damage), The Citadel (35% less damage to your buildings).

---

## 3. The town

**Materials:** food feeds people, wood builds, gold pays for gear. Workers staff buildings; Houses bring people. **In**

**Buildings** **In**

| Kind | Buildings |
|---|---|
| Town | Town Hall, House, Saloon, Marketplace, Meeting House |
| Economy | Farm, Homestead, Windmill, Lumber camp, Sawmill, Mine, Gold Mine, Generator, Depot |
| Military | Sheriff's Office, Shooting Range, Stable, Tesla Workshop, Smithy |
| Defence | Town Wall, Watchtower, Gatling tower, Sharpshooter tower |

Buildings have three levels, the hall has three tiers, and there are eleven pieces of research (weapons, coats, horses, towers).

**The town grows:** building land reaches 14 tiles, then 17, then 20 with the Town Hall. **Tonight**

### Main street: wells for heroes

Your idea: "active cooldown effects for heroes, like the wells in HotS." A hero in need walks to a ready well by itself and uses the charge;
then the building recharges. You decide what stands where: 2, 3, then 4 places, at most two of a kind. **Tonight**

| Well | What the hero gets at levels 1, 2, 3 |
|---|---|
| Bathhouse | 40, 55, 70% health and 40, 60, 80 grit at once |
| Apothecary | a bottle to carry, drunk when nearly down: 25, 35, 45% health |
| Clock Tower | 60, 80, 100% off the ability's wait |
| Livery | a fresh horse: 30, 40, 50% faster until hit |
| Powder House | 12, 16, 20% more damage for 45 seconds |

**The Meeting House** stays beside them, one a town, with passive help you pick: Doctor's Room, Chapel Bell, Drill Yard, Relay Horses,
Telegraph Desk or Strongbox. **In**

### A town that fits together

The **Town plan** panel ticks these off, so nothing has to be remembered. **In**

- **Direction:** Defensive, Aggressive, Healer or Jungle. Each posse has one that suits it best and one that suits it badly.
- **Liked buildings:** every hero likes two or three buildings and gets a small bonus from each.
- **Sets:** Main Street (heroes hit harder), The Garrison (soldiers hit harder), Lightning Works (soldiers against buildings), Homestead
  Spread (heroes heal).
- **Neighbours:** six pairs, such as a Windmill on a Homestead's field or a Smithy touching a military building.

---

## 4. The land and Outposts

Your idea: cut real trees instead of working a circle, let the land run out, and lean on Outposts late. **Tonight**

- **Trees are the wood.** Each tree holds wood, is felled one by one, and the clearing becomes new building land.
- **Gold is in the rock** and the vein visibly shrinks. **Wild food** is rich and runs out; fields give little but go on for ever.
- **Home ground holds 3,000 of each**, so it thins around minutes 10 to 12. Sites outside hold 4,000 to 8,000.
- **Never zero:** spent home land still gives a quarter of its old speed, so a side under siege can come back.

**Outposts** claim a site outside the town: 1, then 2, then 4 with the Town Hall. Each has three places:

| Building | What it does |
|---|---|
| Storehouse | loads are handed in here, no long walk home |
| Bunkhouse | four more people work at the camp |
| Sawpit, Stamp mill | 25% more wood or gold from this site |
| Ranch | food that never runs out |
| Guard post | shoots raiders |
| Relay station | heroes keep their horse between town and here |
| Deep shaft | a spent vein gives half again |

**Next for the land: crops and woods without rectangles.** **Planned**, after the graphics pass and the first round of balance. You turn any open ground into
fields, in uneven shapes, with real furrows; woods grow in natural shapes on every map; no fixed circles anywhere.

---

## 5. The heroes

Eight heroes, five a side. They fight, level up, retreat, shop and ride home by themselves. Each has a role, an ability that costs **grit**,
three builds and one sidequest. **In**

| Hero | Role | Ability | Sidequest |
|---|---|---|---|
| The Marshal | damage | Fan the hammer: hits three enemies | Sheriff's Office and 3 Deputies |
| The Preacher | support | Hymn: heals friends nearby | Meeting House level 2 |
| The Tinkerer | mage | Chain lightning: jumps between enemies | Tesla Workshop and 3 Sparkers |
| The Prospector | tank | Dynamite: stuns a group | Town Wall level 2 |
| The Outlaw | roamer | Ambush: one heavy blow from hiding | Stable and 3 Riders |
| The Wrangler | diver | Lasso: pulls and stuns | two camps outside held for 3 minutes |
| The Sapper | siege | Powder keg: breaks buildings | Smithy, Range and 3 Gunslingers |
| The Sawbones | healer | Field surgery: a big heal for the badly hurt | Saloon and 3 Deputies |

### Builds

You pick one of three builds a hero; the shop crafts the six items and the hero collects them at home or from a supply wagon. Halfway the
build's own power wakes up, and it is complete at six items. **In**

| Hero | Builds and what they end in |
|---|---|
| Marshal | **Deadeye** hits 5 targets, **Lawman's Iron** heals with every hit, **Quick Draw** shoots more often and stuns |
| Preacher | **Steadfast** protects those healed, **Long Sermon** reaches further, **Circuit Rider** speeds friends up |
| Tinkerer | **Live Wire** jumps twice more, **Insulated** stuns, **Long Range** reaches further and doubles the first hit |
| Prospector | **Rockfall** triples damage to buildings, **Bedrock** stuns longer and toughens, **Mule Train** blasts wider |
| Outlaw | **Getaway** rides off faster, **Bushwhacker** hurts heroes more, **Ambusher** stuns and resets on a kill |
| Wrangler | **Stampede** drives Riders on, **Rawhide** holds longer, **Lasso Hand** catches two |
| Sapper | **Demolition** breaks towers, **Short Fuse** throws more often, **Powder Monkey** clears soldiers |
| Sawbones | **House Calls** reaches further, **Field Kit** heals more, **Rider Doc** speeds the healed |

**Items:** 17 in three grades, from the Trail Knife to the Hangman's Rifle, in seven families (weapon, coat, sight, horse, gadget, trinket,
powder).

### Posses

| Posse | Plan | Strong | Lacks |
|---|---|---|---|
| The Hard Riders | dive and snowball | minutes 5 to 15 | breaking towers |
| The Powder Gang | siege | minutes 10 to 20 | hunting heroes |
| The Revival | outlast every brawl | from minute 20 | early pressure |

### What heroes get next

- **A showstopper at level 6**, one a hero, with its own look and sound. **Planned**
- **A choice of two at levels 3 and 9.** **Planned**
- **Teamwork:** cover a friend in retreat, shoot one target, defend what is being hit. **Planned**
- **Prices on heads**, streaks, first blood and an announcer. **Planned**
- A fourth and fifth posse; more heroes, and heroes of each people's own. **Later**

---

## 6. Soldiers and the army board

Waves march every 45 seconds. You place soldiers on a board; three alike become a better one, up to three stars. **In**

**In the simple match nothing merges.** In your match, four training buildings gave three soldiers, because a merged soldier keeps all three
places of its building. In the Full game the button has to say so: "3 become 1 stronger. This building sends no more." **Planned**

| Soldier | From | Place | Traits |
|---|---|---|---|
| Deputy | Sheriff's Office | front | Lawman |
| Gunslinger | Shooting Range | back | Lawman, Sharpshooter |
| Rider | Stable | front | Maverick |
| Sparker | Tesla Workshop | back | Sharpshooter, Maverick |

- Traits pay at 2 and 4 of a kind.
- Soldiers support heroes: each ability grows with the right ones beside it, and they walk in the shape their hero likes (shield line, firing
  line, ring of wagons, wedge, flanks).
- The board shows **three lanes, named and coloured like the lanes on the map**. You said you never understood that the columns were
  lanes; this fixes it. **Building**

---

## 7. Defence

- **Lane towers:** outer and inner, then the hall. While the tower in front stands, the next one is protected. **In**
- **The Town Wall** in three levels, with gates that really stand open and walls that need no workers. **Tonight**
- **Turrets:** up to four, with two big kinds late. **In**
- **By the lane towers:** two places at an outer one, one at an inner one, for a Water Wagon, Ammunition Crate or Hitching Post. Small help
  only; the big bonuses stay in town. **Tonight**
- **Alerts on the minimap** when a tower or building is under attack. **In**
- Barricade, bandage tent and signal lamp beside towers. **Planned**
- Traps and more kinds of ammunition. **Later**

---

## 8. Your own powers

**The Sheriff's Hand:** four aimed powers on Q, W, E, R, paid for by the town. A good economy is something you can throw at a fight.
**Tonight**

| Key | Power | What it does | Price |
|---|---|---|---|
| Q | Patch Up | heals heroes in a circle | 100 food |
| W | Dynamite Drop | lands after 1.5 seconds; the enemy sees the mark too | 120 wood |
| E | Bugle | nearby heroes ride to the mark | free, long wait |
| R | Last Round | a fallen hero gets up at once | gold, more the more it owns |

**Team calls** work from the first minute: Group up, Back off, Take the Thunderbird. The Telegraph makes them faster. **Tonight**

---

## 9. Big fights and map events

A countdown at the top names the next big fight, and thirty seconds before it one question appears: **ride for it, or hold the lanes?**
**Tonight**

| Fight | Prize |
|---|---|
| Water Rights | stronger waves; the other town goes thirsty |
| The Payroll Train | gold, and a posse that fights like it was paid |
| Dust Storm | the other town's towers fire half blind |
| Bounty Board | a hired gun |
| The First Landing Relic | an old machine fires on the enemy's front tower |
| Cattle Drive | food and a stampede |

- **Camps** in the wild and **the Thunderbird**, the great boss. **In**
- **Events of the land:** train, flash flood, rockslide, payroll stage, avalanche, storm tide, buffalo stampede, eruption, breaking ice,
  marsh lights. Each is announced by a short scene. **In**
- **House rules** to switch on for a match: Gold Rush Fever, The Bounty Board, Eclipse. **Tonight**

---

## 10. Peoples

Any people can play any nation. Each has one mechanic that changes how you build.

| People | Plays like | Own mechanic | Where it stands |
|---|---|---|---|
| **Humans** | steady, strong pushes | **Supply Line:** a Freight Depot lays roads; supplied buildings send tougher soldiers | In |
| **Orcs** | constant brawling; pistols that shoot fists | **The Ruckus:** blows fill a meter, and the full town roars | In |
| **Elves** | patient, mobile, wins long games | **Standing Groves:** trees left standing pay wood; buildings can move | In |
| **Glacians** | slow fortress, sudden appearances | **Ice Galleries:** tunnels between mouths, sinkholes, Deep Winter | In, unlocked in the campaign |
| **Ancient Elves** | a fortress of light, late power | **The Lattice:** three Spires close a triangle that protects and pays | Tonight, unlocked in the campaign |
| **Hag Covens** | high risk, sharp spikes | **The Bargain:** a lasting gift with a lasting price, nine to choose from | Built on its own branch; merge under way |
| **The Dustbound** | attrition; heroes who keep coming back | **Last breaths:** every death near a grave marker is saved and spent | Planned |

Every people gets its own building style and figures: dwarf stone, birch, scrap, ice, crooked swamp houses. First versions exist; the
graphics pass redraws them. **Building**

---

## 11. Nations

| Nation | Who they are | Strength | Own building |
|---|---|---|---|
| **The Frontier Compact** | lawmen and homesteaders, led by Tamsin Hollis | cheap, fast-growing towns; heroes return 20% sooner | Courthouse: pays for every enemy hero brought down |
| **The Rust Saints** | salvagers who keep the old machines holy | strip whatever breaks near town for gold | Reliquary: abilities recharge faster |
| **The Dune Kin** | nomad riders and herders | cheap, light camps; fast riders | Waystation: speeds up heroes riding past |
| **The Brass Dominion** | a steam and rail company state | dear but very tough; pays heroes wages | Boiler House: towers hit 30% harder |

**In**

---

## 12. Maps and weather

| Map | What makes it different | |
|---|---|---|
| Badlands | three lanes, camps, the Thunderbird: the home map | In |
| Splitwater | a river with two bridges and fords | In |
| Sawtooth Gorge | one wide road through a red canyon | In, being repaired |
| Bitter Flats | a salt pan, a ghost town and the railway in the middle | In |
| Crown Mesa | two roads round a mesa, with a canyon through its crown | In |
| Hoarfrost Pass | a frozen lake you can cross | In |
| Thunderhead Strand | a storm shore with a boss on an island | In |
| Windscour Prairie | three roads across the wind, twisters | In |
| Ashfall Caldera | gates in a crater rim, lava round the gold | In |
| Longwinter Hollow | snowed in, with three ploughed roads | In |
| Hangmoss Bayou | night in a swamp, with worse things than coyotes | In |
| Ironhorse Cut | three rail beds, a night freight and a switch to throw | Tonight |
| The Wheelhouse | the boss turns a wheel: one of six events for everyone | Tonight |
| Three and four bases | triangle and square, alone or in teams | Tonight |
| The Black Spire | four towns against one hag city | Tonight |
| Gnomon Basin | the shadow of a great sundial moves from lane to lane | Planned |
| Ropewalk Mesas | rope bridges you can blow up and rebuild | Planned |
| Thin ice, rising lava | the ground itself changes during the match | Planned |
| Glowdeep Diggings, The Drowned Bell, The Surveyors' Vault, The Sleeper's Back | a glowing mine, a sunken saloon, a vault of echoes, a sleeping giant | Later |

**Sawtooth Gorge fault:** on one road all five heroes reached the enemy hall before any soldier did, and matches could end after two minutes.
With the fix, twelve test matches ran 12 to 25 minutes. The second town won nine of the twelve, so the sides still
need a look.

**Weather with rules of its own:** dust, blizzard, heat, rain, ash, thunder, twisters, snow and fog. **In**
Your town's answers to it: Lightning Rod, Brazier, Bucket Brigade. **Tonight**

**Fog of war:** what you have never seen is a black and white map that shows the land, the enemy Town Hall and towers, but not who or what is
where. You see around your own heroes, units, buildings and towers. Your heroes always show on the minimap. The first pictures show it
working. **Tonight**

---

## 13. The campaign

**The Race for Kade.** Four nations race for the relics of a lost age in unknown lands. What they wake on the way is worse than any rival.

**The board:** 32 regions on your own Vitroseau map; four nations with leaders who remember what
you did; trade, pacts, demands, betrayal; 13 relics; the story up to the endings. **In**

Three levels of difficulty, a battle of its own for every region, training at the start and the last battle for four towns. **Tonight**

| Act | What happens |
|---|---|
| **I. The Race** | Nations ride into the white, unknown lands. Relics, cairns and a trail of old surveys lead south-east. |
| **II. What Sleeps** | Under the Great Tree you thaw the last **ancient elves**. At Frostvault the **Glacians** wake, and one hold joins you. Both become playable. The mark on a broken gate shows who emptied these lands: the hags. |
| **III. One Banner** | The **Hag Covens** of southern Bomyardia lead the Elder Pact. The Glacians fight for them because they were lied to. Each turn the **Dread** grows. |

**Joining the nations:** by oath or by force, both worth the same. Each one you bring gives its own bonus in the last battle.

**The last battle: four towns against one hag city** that starts fully built. The only map of its kind in the game.

**Endings:** The Open Hand (all by oath), The Iron Road (all by force), The Long Table (some of each), and three ways to lose.

**The living map:** the flat picture is replaced by a 3D war table with real coastlines, borders that move, flags, towns, marching armies and
clouds over unknown land. After your critique of the first picture: more room for the map, names that never cover it, a right panel you can
read at a glance. **Building**

**The Long Winter**, a short bonus campaign from the hags' side, four or five battles. Finishing it unlocks the Hag Covens for skirmish.
**Planned**

---

## 14. Learning the game

**Next: the lessons become one guided match.** A normal match on Badlands against the gentlest computer, which brings up one thing at a time
when the match gives a reason for it. Nothing is staged to be lost and nobody waits for a scene. The draft is in `LATER.md`; you agree it
before it is built. **Planned**

What exists today:

**Tutorial, eight small missions of 3 to 5 minutes.** You see a fight go wrong, change one thing, and see it go right. **Tonight**

| 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|
| Your hero | Soldiers | Workers | Items | Defence | Your powers | The big fight | Builds: Lawman's Iron |

Missions 6 and 7 still have to be written, now that the powers and big fights exist.

**Campaign training at Boomtown Harbour**, seven short chapters on their own small map: taking ground, living off it, holding it, preparing a
battle, dealing, friends, then on your own. **Tonight**

Still to do: update the wording for wells, hand gathering, land that runs out and the new screen, and have someone new to the game play
mission 1.

---

## 15. Ways to play

| Mode | |
|---|---|
| **Skirmish** against the computer: map, people, nation, rival, difficulty, weather | In; house rules tonight |
| **Campaign** | In, much larger tonight |
| **LAN for 2, 3 or 4 people**, on either side, sharing a town or against each other | In; not yet tried between a Mac and a Windows machine |
| **Teams and free-for-all** with three or four towns, the computer in empty seats | Tonight |
| **Saves, quick save, replays** | In |
| **Records:** posses played, maps won, best moments, one suggestion after each match | Planned |

---

## 16. The screen

Wood as the frame, dark leather as the page, brass for what you can click. No paper. As dense as Warcraft III and League, and as calm.
**Building**

- **As in your target picture:** one dark console along the bottom, with pictures on the building cards, the powers as square buttons, the team
  calls beside the minimap, and under each hero two words on what it is doing: "Fighting North", "Heading to Well".
- **Always there:** minimap and building at the bottom, your powers, the next wave by lane, resources, score with the next big fight, five
  hero faces.
- **Only when asked:** hero card, shop, army board, town plan, statistics. One at a time; Escape closes it.
- **One place for messages,** three lines at most: red for losing something, brass for something you can do, grey for good to know.
- **Details on hover,** always the same card.
- **In a fight** the panels fold away; afterwards one line says what your town did for it. **Planned**
- **Small things from your playtests:** double-click selects every building of a kind; a building that cannot be built says why; hidden
  bonuses show when they pay; repeated level-ups become one button. **Planned**
- Every screen is checked on a small laptop, full HD and ultrawide.

---

## 17. The look

**Goal:** cinematic and detailed, as rich as your Desperados pictures and the town you sent on 20 December. **The low poly look goes.** Smooth
shapes, surfaces with real grain, rust and dust, light like a film. The buildings and people stay our own design; free photo textures and scanned rocks,
shrubs and props (free for any use, kept in a list with their source) may be used on them.

**The main target** is the town picture you sent on 20 December. What we take from it: rust-orange earth with cart tracks from door to door;
grey, sun-bleached wood and patched tin roofs; very little side colour; signs with real letters; a wall of pointed logs with open gates; red
layered cliffs beside the town; smoke, sparks and people on every street; wide streets that let the town breathe. We leave out the flag of a
real country and anything that costs the 60 frames on Low.

**How we work:** after every graphics pass the game renders the same fights and streets, puts them next to your pictures, and scores 13 points
from 0 to 10. The three lowest are fixed first. The finish line has two heights, because a fight's light is quick to improve and a cliff is
slow:

- **8 or more:** light, shadows, colour, air and weather, buildings, people, fights, composition, sharpness.
- **6 to 7 for now, 8 later:** rock, plants, small things, terrain. They may not hold up the rest of the game.

You have the last word on both.

| Point | Now (round 3) | What is being done |
|---|---|---|
| Light | 4 | low warm sun, cool shade, less glare |
| Shadows | 3 | sharper, true to the building, never black |
| Colour | 5 | earthier buildings; people stay bright |
| Air and weather | 1 | haze, drifting dust, smoke |
| Terrain | 3 | worn paths, gravel, mud, grass at several scales |
| Rock | 1 | layered red cliffs and rubble |
| Plants | 2 | several kinds of tree, undergrowth, natural groups |
| Buildings | 6 | lighter roofs, boardwalks, every people's own style |
| People | 4 | clear figures in their side's colour |
| Fights | 2 | muzzle flash, smoke, dust, falls |
| Small things | 3 | barrels, carts, fences, washing lines |
| Composition | 5 | lines and circles only when needed |
| Sharpness | 5 | smoother edges, no blurry ground |

**Order,** from your Gemini notes: light and colour, ground, weathered materials, clutter. Then crops and woods without rectangles.

---

## 18. Sound, voices and scenes

- **Music and sound** made for the game, for every map, monster and attack. **In**
- **Audiologs:** 38 short recordings while you read the menus. Two are voiced; the rest wait for your yes to the script. **In**
- **Scenes:** the opening, map events, the High noon showdown. **In**
- **Replays as scenes:** a great kill shown again, always optional. The opening scene's camera still has to be fixed. **Planned**

---

## 19. The computer player

- Plays every system in the game, at four levels from new player to hard. **In**
- It follows the same rules as you. It will not play blind in the fog for now: the fog is for your screen only.
- **Planned:** harder levels that are cleverer, not richer, and rival towns with a character: the rusher, the hoarder, the fortress, the raider.

---

## 20. Technology and releases

- **60 frames a second is the floor,** also on weak laptops at Low.
- **Mac, Windows and Linux.** Windows and Linux builds exist but have never run on a real machine.
- **The same match gives the same result every time.** Replays, saves and LAN rest on that. The rules count in whole numbers (only a few
  square roots use decimals), which avoids the usual trouble between Mac and Windows. It is still unproven: the first test is a full match
  to the end between an Apple Mac and a Windows PC, comparing both sides every two seconds.
- **The game updates itself** from the public playtest page once this version is installed. Friends on 0.2.0 install the new one by hand
  once. **Tonight**
- A release goes out whenever finished features are ready and checked.

---

## 21. The road ahead

Easy to understand first, then pretty, then more.

| Step | What | Done when |
|---|---|---|
| **1** | **The simple match:** the standard, with the "Full game" switch and the line that says what is stuck | a match can be won by following the line alone |
| **2** | **See the factory:** soldiers from their building, the wagon by itself, what it did | you can say why a fight was won or lost |
| **3** | **The guided first match** | someone new says after ten minutes what they are doing and why |
| **4** | **Fair and smooth:** even sides, blind computer opponents, heroes who pass their soldiers, corner gates, star badges | 60 or more matches a question, 60 frames a second |
| **5** | **Looks:** peoples screen, building pictures you can tell apart, light and air, the map review | Humans on Badlands match the target pictures |
| **6** | **Bring the Full game back,** one part at a time, each through the test in section 1 | each part is missed when it is switched off |
| **7** | Fights worth watching: showstoppers, level choices, teamwork, announcer | |
| **8** | Campaign, more maps, more peoples (after your lore) | |
| **9** | Ready for strangers: real Windows and Linux machines, credits, public release | |

Work of step 4 that is already written is reviewed and merged as it passes, also before step 1. Each step ends with something to play. New
ideas go on the list in `LATER.md`, not into the step being built.

---

## 22. How we know it is good

| | Last measured | Goal |
|---|---|---|
| Someone new says after ten minutes what they are doing and why | nobody asked yet | yes |
| First soldiers in a new player's match | 5:51 (your match) | before 2:00 |
| Gold lying idle in a new player's match | up to 3,000 (your match) | under 500 |
| Different openings seen | nearly one | four, none above 40% of matches |
| Wood and gold from outside the town after minute 12 | not measured | half |
| Hero gold unspent at the end | about 20,800 a side | under 4,000 |
| Big contested fights in the first 12 minutes | 0 | 3 |
| Side behind at minute 8 still wins | about 37% of 120 matches | 35 to 45% |
| Match length, middle value | 28 minutes | 22 to 28 |
| Any people, nation, posse or seat wins | not settled | 40 to 60% |
| Frames a second on Low | to be measured on tonight's build | never under 60 |

**Two of these numbers need care**

- **Hero gold, 20,800 a side,** was measured before Masterworks, landmarks and the siege train existed. All three spend it: five Masterworks
  alone cost 10,000. Target: a hero's six items are complete around minute 15 to 17, and the rest of the match pays for late things. If
  more than 4,000 is still left after 60 matches, the next step is spare gold flowing to the town by itself.
- **Comebacks, about 37%,** come from 120 matches on Badlands (41% and 32% in two halves). The older 63% came from 12 matches and no longer
  counts. With heroes who pass their soldiers, not merged yet, it is 53% and 46%: that has to be looked at before the merge.

The real test is you saying "one more match".

---

## 23. Decisions

Settled on 20 December, when you left them to my judgement. Say so if you want one changed.

| Question | Decision | Where it stands |
|---|---|---|
| Names | Mother Wrack (hags), Isholt (Glacians) and Saelin Orrow (ancient elves) stay | done |
| Losing the campaign for good | only on Hard | built, being tested |
| Attacking the Spire with fewer than three nations | allowed once the Dread is full, with a warning; on Hard it stays closed | built, being tested |
| Colours | each town has its own colour; people sharing a town share it | built, being tested |
| The hags' homeland | becomes a region of its own in southern Bomyardia | after the living map is in |
| The Long Winter | four or five battles instead of six to eight | step 8 |
| Audiologs | no voices until you approve the script and the names in the game stop changing | waiting |
| Peoples | ten in the end: four at the start (Humans, Elves, Orcs, Undead), four from the campaign, two from skirmish (dwarves, goblins) | after your lore; until then only Humans on Badlands are finished |

Settled on 21 December:

| Question | Decision |
|---|---|
| Core idea | the town is a factory whose product is a won hero fight |
| Standard match | the simple one, with fog; everything else behind "Full game" |
| Merging soldiers | not in the simple match |
| Computer opponents | see only what a player would see |
| `main` on GitHub | gets all finished work, and is the one page for players |

**Still yours to say:** whether the eight short lessons go or stay as a list to look things up, and whether the campaign is marked
"Experimental" too.

---

## 24. What we will not do

- Command heroes by hand. The town is your voice.
- Play over the internet, accounts or matchmaking. LAN only.
- Use another game's names, art or characters.
- Win by clicking fastest.
- Add a system without taking something off the screen.
- Turn supplies into bookkeeping: food, wood and gold are the only materials.
