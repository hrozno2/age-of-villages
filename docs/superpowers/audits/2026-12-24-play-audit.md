# Play audit, 24 December 2026

How it was done: `PlayAuditTest` drove the real screens in Unity as a new player (menus, the guided match, a normal match), took pictures at
1366x768 and 1920x1080, and wrote down every word, every hover text and every line of the message log with its time. Run it again with
`AOV_AUDIT=<folder> bash Tools/unity-test.sh audit "PlayAuditTest" 5400`. The guided player picked a build and then pressed only what the
next-step line offered, once every five seconds. A read-only audit of the code gave 86 more claims, each checked; they are at the end.

**Not judged:** sound and music (nobody listened), the two-machine side of LAN (lobby and join screens only), the campaign beyond its first screen,
the races other than Humans.

## The five things that hurt the fun most

1. **The help led a new player into a dead end.** From 5:36 the next-step line offered "Send one" worker to a Generator, and pressing it did
   nothing. It stood in front of every other step for the rest of the match: the town never became a Town, wood stood at 0 from minute 10,
   and the player lost to the *easiest* opponent at 17:42. **Fixed:** the line never offers a press that does nothing, and it grows the hall.
   The same guided player now reaches Town at minute 4 and Boomtown at minute 10, and wins, but only at Sundown (40:00).
2. **A town could get stuck for good.** Every soldier building took its first worker before the Homestead and the Lumber camp did. In one
   normal match the player's side, run by the computer player, fell to 3 people at minute 5, had no food for seven minutes and lost at 17:28.
   With the food mended it stood at 8 people until it lost, with 4,000 gold: no wood, and no House because the bot waited for more food first.
   **Fixed** in both places: food, wood and gold get the first workers, and the bot builds a House once today's people are fed. A Generator
   also leaves the town its last 100 wood. This will change bot matches, so balance numbers from before it are out of date.
3. **The help could not be read, and half of it was about a game that is gone.** Tips stood one word to a line beside their three buttons.
   Around them came "put tokens on the board", "take the Telegraph Desk boon (Meeting House)" and "turn on the catch-up discount".
   **Fixed:** words take the full width, tips are half as long, and advice comes from one place.
4. **From minute 15 a match between two healthy towns stands still.** In the guided match after the fixes both sides stood at 210 to 240
   soldiers from minute 21 to Sundown at 40:00. No tower fell in the last twenty minutes, and up to 8,900 gold lay unspent. Before that, from
   minute 8, the only real decisions are hall, build-board pick and trail, minutes apart. **Open:** lane 9 works on matches that do not end; the
   player also needs something worth buying late.
5. **You cannot see that your choices worked.** A level, a perk or a build pick gives one grey line. Nothing on the trail or over the
   building says "these soldiers are stronger now". **Open.**

## What a match feels like, minute by minute

From the logs and pictures of three guided and two normal matches on Badlands; so few say nothing about balance.

| Minutes | What happens | Feel |
|---|---|---|
| 0 to 1 | The build pick, the free soldier building, Homestead, Lumber camp, Mine | The best minute: every press does something |
| 1 to 3 | Soldiers walk, first camp and brew, first heroes fall | Good; the tips and the first fights come at the same time |
| 3 to 5 | Waiting for gold, one building at a time | **Slow.** The income pays for about one building a minute |
| 5 to 8 | The Tombstone Flyer, first gear, a first tower, the first perk | Good when the town works; this is where the dead end struck |
| 8 to 12 | High noon, Town, the first pair on the build board | One good decision, then **waiting** |
| 12 to 15 | Towers fall, relics, more of the same buildings | **The dullest stretch:** much gold, little to choose |
| 15 to 20 | The Red Ghost, Boomtown, the last push | A good finish if one side is ahead |
| 20 to 40 | Two full armies in the middle of the trails | **A standstill.** Nothing the player does shows |

## Every feature

"One sentence" is the owner's test of 24 December: can a new player say it in one sentence? Verdicts: good, unclear, broken, cut (for the owner to
decide). "Fixed" means changed in this branch.

### Menus

| Feature | One sentence | Verdict | Severity | What to do |
|---|---|---|---|---|
| Title | yes | good | | |
| First-time tutorial offer | yes | good | | |
| Setup 1, map | yes | unclear | low | Named a Thunderbird and a train as dangers. Fixed. The "Rules: Core game" cell says nothing now: cut |
| Setup 2, people | no | broken | high | Every card describes the old mechanics and traits. Lane 3 and the race lanes |
| Setup 3, flag and rival | yes | good | | The rival's name is drawn from the seed; nobody will miss "A new seed, a new rival" |
| Seed and dice | yes | good | | |
| Fog of war switch | yes | broken | medium | Came back on after Continue. Fixed |
| Loading screen | yes | broken | medium | Most of 18 tips were about the old game. All rewritten |
| Settings | yes | broken | medium | Three switches did nothing (merge soldiers, tower helpers, WASD): hidden in the core game. The key list named powers that are gone and left out B, G, Tab: rewritten. The other switches change and store what they say |
| Load a save, Continue | yes | broken | medium | Lost the flag and the fog, and Play again after a loaded match started the *old* game. Fixed |
| LAN lobby and join | yes | broken | low | The host's fog choice did not reach the others. Fixed |
| Credits, how AI was used | yes | good | | |
| Campaign's first screen | yes | good | | Lane 8 |
| Audiolog player on every menu screen | yes | unclear | low | It stands on every screen, also over Settings. Keep it on the title and the campaign only |

### The match screen

| Feature | One sentence | Verdict | Severity | What to do |
|---|---|---|---|---|
| Message log | yes | broken | high | See above. Fixed; weather is told once, level-ups are left to the hero squares |
| Next step | yes | broken | high | Fixed, with a test that plays by it for 15 minutes on two seeds. It also kept asking for Houses with nobody left to feed: now only when everybody has work |
| Deputy's tips | yes | unclear | high | All 13 rewritten. Nothing is hidden until its tip any more: that hid panels for good in two cases |
| Stocks, with Buy and Sell on hover | yes | unclear | medium | Few will find trading by hovering. A second click within half a second traded five extra lots: fixed |
| Score, clock, weather line | yes | good | | Its card named the Thunderbird and hero gold. Fixed |
| Minimap | yes | good | low | Showed an enemy carrying a relic through the fog. Fixed |
| Hero squares | yes | unclear | medium | The "!" is on every hero all match, so it means nothing. Lane 3 |
| Hero card | no | unclear | medium | Has Bold, Steady, Careful and Lane, Hunt, Guard, while the game says you give heroes no orders. Cut both rows. Lane 3 |
| Build bar | yes | broken | low | Number keys had gaps (1 to 5, then 8), cards said "Needs Town" for open buildings. Fixed |
| "Main street 0 / 2" | no | unclear | medium | Nobody can guess it, and a trail had the same name. Now "Hero stops", shown once one stands |
| Trail buttons | yes | unclear | medium | Had no hover text and dark words on dark. Fixed. The middle trail had three names, now one |
| Town board (B) | yes | broken | medium | Esc paused the game instead, prices ran out of their buttons, greyed buttons never said why. Fixed |
| Build board | yes | good | | The clearest screen in the game |
| Hero Shop (G) | no | unclear | medium | "A hero pays 0 gold" fixed; "lava burn and ice slip" and "Can't craft that" are lane 2 and 3 |
| Statistics (I) | yes | unclear | low | Six rows of the old game. Hidden |
| Scoreboard (Tab) | yes | good | | "0 hero gold" removed |
| Pause menu | yes | broken | medium | Resign gave up the match on one click. Now it asks |
| End screen | yes | broken | medium | "Soldiers first marched: never" for both sides, advice about waves and feasts. Fixed |

### Playing

| Feature | One sentence | Verdict | Severity | What to do |
|---|---|---|---|---|
| Click, box, double-click | yes | good | low | A click that slipped a few pixels dropped its own selection. Fixed |
| Placing, with the reason for a refusal | yes | good | | |
| Demolish and cancel | yes | good | | Asks twice, says what comes back |
| Building levels | yes | broken | medium | The card promised "+1 Deputy token". Now "Its soldiers get 40% stronger" |
| Workers: +, -, Fill, Empty, Auto | no | unclear | medium | The town staffs itself. Simpler: an on/off switch per building |
| Generator | yes | broken | high | See above |
| "Placement bonuses" on cards | no | unclear | medium | Several rules nobody sees. Cut them in the core game |
| Food, wood and gold sites | yes | good | | |
| Fortify a camp | no | cut | low | A shield icon without a word |
| Hauler escorts | no | cut | low | 30 gold a minute for something nobody sees |
| Feast | no | cut | low | Only found by hovering the food stock |
| Storage limit | yes | unclear | medium | Food sat at its limit for 12 minutes with nothing said |
| Towers, wall, repair | yes | good | | |
| University | yes | good | | |
| Marketplace | yes | good | | |
| All here (bugle) | yes | unclear | medium | One icon on each soldier building with no words. It has a hover text now; its place is beside the trail buttons (lane 3) |
| Trail for one building | yes | good | | |
| Camps and brews | yes | good | | |
| Tombstone Flyer | yes | broken | medium | Felled, it was called the Thunderbird. Fixed |
| Red Ghost and the legendary item | yes | good | | Its coming was told three times in one second: now twice, by the log and the deputy |
| Hero stops (five wells) | no | unclear | medium | Five buildings with five small effects. Simpler: one Bathhouse that restores health and mana |
| Wagon with gear | yes | broken | medium | Lost, it said its items were back on the shelf; they are gone. Fixed |
| Relics and Monastery | no | unclear | low | Two unrelated jobs in one building (relics for gold, preachers). Pick one |
| Jail and prison break | yes | not seen | | Neither match reached one |
| Railroad Station | yes | not seen | | Its card gave a fixed 2:30 that one pick changes. Fixed |
| Hawks | no | not seen | | "Put out" and "fed" need two sentences. Simpler: a Hawk House shows the fog round its trail |
| High noon | yes | broken | low | Said "creeps hit harder"; soldiers walk faster. Fixed |
| Weather | yes | unclear | low | -6% health is a hidden number. Make it matter or make it scenery |
| Hero chat | yes | broken | medium | Asked for soldiers on the board and offered to pay. Fixed |
| H key | no | broken | high | Sent the whole army home for good, with nothing on screen. Gone |
| Watch (V) replays | yes | unclear | low | A button on every death. Keep it for towers and great monsters |
| Pause | yes | good | | |
| Game speed | | missing | medium | There is none. A 1x and 2x switch would shorten the slow stretches |

## To cut or make simpler: the owner decides

1. **Workers by hand:** the town staffs itself; keep one on/off switch.
2. **Hero stance and focus** on the hero card: heroes act on their own.
3. **Fortify, hauler escorts, Feast:** hidden, small, never missed.
4. **Placement bonuses:** hidden percentages.
5. **Five hero stops to one.**
6. **Hawk feeding.**
7. **Weather numbers:** scenery, or one effect you can see.
8. **Watch buttons on hero deaths.**
9. **"Rules" cell in the setup, and the audiolog player outside the title and campaign.**
10. **Old words still in the files:** `menu.json`'s hero tips and `frontend.json`'s faction texts are shown nowhere.

What to add instead, both small: a **game speed** switch, and **a sign over a building** when its soldiers get stronger.

## The 86 claims of the code audit

Fixed (74): 21, 74, 76, 77, 78, 79, 80, 81, 82, 83, 84, 85, 86, 88, 89, 90, 92, 93, 94, 95, 97, 98, 101, 102, 103, 104, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 118, 122, 130, 131, 132, 133, 134, 135, 137, 138, 139, 140, 141, 142, 148, 150, 151, 153, 178, 179, 181, 183, 184, 186, 187, 189, 190, 192, 193, 194, 195, 196, 197, 198, 206, 207, 209, 210.

Gone with another fix (2):

| No. | Why |
|---|---|
| 149 | no such request is made any more |
| 180 | the tutorial hides no panels any more |

Left (10):

| No. | What | Who or why |
|---|---|---|
| 91 | A dead hero's card shows another hero's full health | lane 3 (hero card) |
| 100 | Items not sold by the player's build give only "Can't craft that" | lane 3 (shop) |
| 105 | The hero card's build row is a dead button in the core game | lane 3 (hero card) |
| 117 | Leaving fullscreen with the system shortcut makes the Window setting wrong, and the menu undoes it | open: only after the system's own fullscreen shortcut |
| 136 | Every tower has its Generator bonus switched on for good, so the card's damage is half of what it does | lane 1 sets tower damage; the card no longer names the bonus |
| 152 | Chat sound plays for lines the log never shows | open: a blip too many |
| 172 | Night Freight and Wheel cards tell the player to build houses the core game refuses | lane 8 (campaign maps) |
| 182 | The key that skips an automatic map-event scene also acts on the game under it | open: only while a map event's scene plays |
| 185 | Watching one replay or opening the pause menu uses up the other Watch cards' time | open: replays only |
| 211 | The core-game rule text says one soldier every 3 seconds, but the interval is 3.6 seconds | not shown to players any more |
