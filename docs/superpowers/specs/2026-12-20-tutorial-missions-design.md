# The tutorial: four small missions, and a training section in the campaign

Owner, 2026-12-20: "i think the tutorial doesnt work at all. it should teach by showing, and ahve limited scenarios with
only a few relevant things to teach."

## What is wrong with ours

- It is a full match on the Badlands (three lanes, five heroes, every panel, a live rival) with 11 text cards over it.
- Four of the 11 cards can be passed with Next, and others also count a click or an opened panel. A player can finish
  without seeing anything work.
- Nothing shows why. No card is followed by a fight that goes differently because of what the player did.
- It goes through the interface (market, boons, calls, stats) instead of the one idea of the game: the town makes the heroes win.

## What the others do

Seen in play (Warcraft III "Chasing Visions", League tutorial part 1) and read (League wiki, two walkthroughs):

| | Warcraft III | League |
|---|---|---|
| Size | a small squad, no base, no money to spend | one closed-off lane, one champion |
| Held back | most of the game; the retail prologue has two chapters | shop and items are off in part 1; levelling is part 2, items part 3 |
| How it teaches | a character speaks one line, then the next stretch of road needs exactly that | an enemy appears that needs the thing just learnt |
| Frame | a story with a reason to walk on | win each part by breaking the enemy base |

## Approaches

1. **Four scripted small missions (recommended).** Own scenario data on small ground, panels locked until taught, real rules.
2. Cut the 11 cards to 5 in the same match. Cheap, but it is still a full match with everything on screen.
3. Teach inside the first campaign battles. Good story, but every campaign change can break the teaching.

## The four missions

About 3 to 5 minutes each. At most three new things each. One character talks: an old deputy, one short line at a time, text
only until the owner has approved a script.

| Mission | You see first | You do | You see it work |
|---|---|---|---|
| 1. One Rider | one hero, one lane; they meet a gang alone and lose | build the Sheriff's Office (the only thing in the build bar) | soldiers march with the next wave; the same gang loses; the tower falls |
| 2. Something to Carry | a rival hero with better gear beats yours | put workers on wood and gold, craft one item in the shop | your hero rides home, picks it up and wins the same duel |
| 3. The Sheriff's Hand | your hero holds a pass and is close to falling | Patch Up, then Dynamite Drop on a packed gang | your hero stands, the gang is blown apart |
| 4. Ride or Hold | three lanes, three heroes, the Payroll Train on its countdown | answer the question; call them together; break the hall | the train is yours, the purse becomes items, you win |

Then a button starts a first skirmish on easy. Each mission can be picked, replayed or skipped.

## Rules

- Show, then do, then see. The first fight is lost on purpose and the player knows it is a lesson, not a failure.
- What has not been taught is not on screen. Each panel arrives with a short glow when its lesson comes.
- A step ends only when the result has happened in the match, never on Next and never on a click alone.
- One line of text at a time, 12 words at most. The world points: a light on the ground, a ghost building, an arrow on the lane.
- No way to lose or get stuck: the scene repeats, missing materials are given, and after 20 s of nothing the hint gets clearer.
- The clock holds while the player is being shown something new.

## How it is built

- Scenario data per mission (ground, heroes, starting town, gangs, allowed buildings and panels, steps), played by the normal
  rules with the fixed seed. Missions 1 to 3 on one-lane ground, mission 4 on three lanes.
- Steps listen to what happens in the match (a building stands, a gang falls, an item is bought) instead of to clicks.
- The old overlay, its 11 cards and its full match go away.
- Missions 1 and 2 need nothing new. Mission 3 needs stage 2, mission 4 needs stage 1, so build after those are merged.

## Done when

- A scripted player finishes all four; a player who does nothing is never stuck and never loses.
- Nothing untaught is visible in any mission, at 1366x768 and 1920x1080.
- One person who has never seen the game finishes mission 1 without help and can say why the second fight was won.

---

# The campaign's training section

Owner, 2026-12-20: "the missions in campaign should also start with like a in training section with a few missions that show of
all the campaign stuff, one thing at a time." Then: "build the tutorial that way too." Both are approved to build.

Today a new campaign opens on 32 regions and five nations with gold, food, forts, purchases, trades, pacts, treasures and oaths
all available on turn one. The only help is single lines such as "Pick a region on the map."

## Boomtown Harbour: four chapters before the race

A new campaign offers "Learn the ropes" (first choice for a player who has not done it) or "Straight to the race". Training runs
on its own small map of the harbour country, new regions with their own names, never on the real map. Same rules, same screen,
same drawing. Everything not yet taught is hidden. About 3 to 6 minutes a chapter. Barnaby Quill, the chronicler, says one short
line at a time.

| Chapter | Map | You see first | You do | You see it work |
|---|---|---|---|---|
| 1. New Ground | 3 regions | your one region and the white unknown beside it | ride into the unknown; food is the price; play one short battle | the region takes your colour, income goes up, a treasure is found |
| 2. Hold It | 4 regions | a raid takes a region with no fort | win it back, fortify it, buy one thing for the next battle | the next raid breaks on the fort |
| 3. A Handshake | 5 regions, one neighbour | a region too strong to take alone; the chance is shown low | trade, make a pact, ask for help | the neighbour rides along and the chance rises; you take it |
| 4. Word and Iron | 6 regions, two neighbours | one neighbour likes you, the other does not | win one over by dealing, the other by force; end the turn and read what changed | both ways work, and the map is yours |

Then the prologue scene plays and the real campaign starts, the same for a player who trained and one who did not.

- Oaths, the Banner and the Dread are not in training: they would give away the middle of the story. Each gets one line and a
  glow at the moment the story first brings it in.
- Battles in training are short: one lane, a weak rival, and the tutorial's shown-then-done helpers for anything new. A player can
  also let the battle be settled without playing it, once chapter 1 has shown a played one.
- No chapter can be lost: a lost battle offers the same turn again. Progress is kept per chapter, apart from the campaign save.

## One shared runner

Both use the same small piece: a list of steps in data, each with a line, what to point at, what is unlocked, and the result in
the game that ends it. The tutorial listens to a match; the campaign training listens to the campaign's own events.

## Build order

1. The runner, tutorial missions 1 and 2, and campaign chapters 1 to 4 (nothing else is needed for these).
2. Tutorial mission 3 after stage 2 is merged, mission 4 after stage 1 is merged.

---

# Revision 1: one concept per mission, its details inside, then builds

Owner, 2026-12-20: "first introduce every core concept one at a time in missions where there isnt this overwhelming ammount of
stuff. second lets talk about the details of it within the mission of each core concept. third, lets teach the player briefly
about builds, and then show one build in detail, a basic all rounder."

**This replaces both mission tables above.** Everything else (rules, runner, saves, "done when") stays.

## Shape of every mission

1. **The idea.** Show the problem, do one thing, see the same scene go differently. Only that one thing is on screen.
2. **The details.** Same place, same calm, no new concept: two or three facts about this one thing, each shown in the world and
   each tried once. Never a list to read.
3. **Alone.** One small task that uses it without any hint, then the mission is won.

## Tutorial: eight missions, 3 to 5 minutes each

| # | Concept | The idea | The details, in the same mission |
|---|---|---|---|
| 1 | Your hero | you do not steer them; they fight, level and ride home by themselves | health and level on the card; they retreat when hurt; towers hurt |
| 2 | Soldiers | a hero alone loses, with a Sheriff's Office behind them they win | the wave clock; which soldiers march is set on the board; three alike become a better one |
| 3 | Workers | an empty building makes nothing; people make wood, food and gold | nearer is faster; Houses give people; what each material is for |
| 4 | Items | a better-equipped rival wins until yours carries something | heroes buy at home; small parts become a big item; hero gold is not town gold |
| 5 | Defence | a raid walks in through open ground, a wall and a turret stop it | where a turret reaches; gates; the minimap warning |
| 6 | Your own hand | the aimed powers save a losing hero | price, cooldown and reach; heal in a fight, dynamite on a packed gang |
| 7 | The big fight | a prize on a countdown: ride or hold | what leaving a lane costs; calling heroes together; the prize grows |
| 8 | Builds | see below | see below |

Each mission uses what came before without explaining it again. Missions 6 and 7 wait for stages 2 and 1.

## Mission 8: builds

**Briefly, one minute.** What a build is: six items, a home building and soldiers that all push one hero the same way. The same
duel is shown twice with two different builds, so the difference is seen, not read. Every hero has three; none is wrong.

**One build in detail: the Marshal's "Lawman's Iron", the all-rounder.** The Marshal brings the damage, the
items bring toughness (one weapon, five pieces for health, healing and speed), so together they do a bit of everything and forgive
mistakes. No build in the game is balanced by its items alone; the lesson says it this way. Its home is the Sheriff's Office, which
the player knows since mission 2. They play it from first item to finished, on quick time between beats:

| Beat | The player does | What they see |
|---|---|---|
| Start | picks Lawman's Iron; the first item is the Trail Knife | quicker kills on the lane |
| Not dying | the Duster Coat, with one word on why now | a fight that was lost before is survived |
| The town helps | a Sheriff's Office and three Deputies on the board | the Marshal's own town task is ticked and they hit harder |
| It comes alive | the third piece wakes the build | every fan of the hammer gives some health back |
| Finished | the last big items | they hold a lane against two, and the hall falls |

Numbers and item order come from the game's data at run time, so a later balance change never makes the lesson wrong. At the end:
"Next time, try another." and a button to a first skirmish on easy with this build already picked.

## Campaign training: seven chapters, 2 to 4 minutes each

| # | Concept | The idea | The details, in the same chapter |
|---|---|---|---|
| 1 | Taking ground | ride into white, unknown land and it becomes yours | which regions can be reached; food is the price |
| 2 | Living off it | end the turn and the land pays | gold and food per region; special places; treasures |
| 3 | Holding it | a raid takes bare ground and breaks on a fort | fort levels; which ground is worth one |
| 4 | Ready for battle | the same battle with and without one purchase | what each purchase does; the chance shown before you ride |
| 5 | Dealing | a trade gives what you lack and warms a neighbour | what they value; how liking moves; a broken word is remembered |
| 6 | Friends | a region too strong alone falls with an ally | making a pact, asking for help, what it costs |
| 7 | On your own | two neighbours, one friendly, one not; win the map your way | nothing new, no hints |

## Build order

1. Runner, tutorial 1 to 5 and 8, campaign chapters 1 to 7.
2. Tutorial 6 after stage 2 is merged, 7 after stage 1 is merged. Until then the menu shows only what exists.
