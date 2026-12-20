# The tutorial: four small missions (proposal)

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
