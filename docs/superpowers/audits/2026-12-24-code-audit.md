# Code audit, 24 December 2026

The rules, the plumbing of the view, the tools and the workflows, read at commit `1e667f15`. Two readings are put together here: a
sweep of the whole code by slices (212 findings, section 1) and this lane's own reading (section 2). Both were done by
reading; nothing below was found by playing.

**In short**
- The worst fault was free money: placing a building and cancelling it paid more than it cost. Fixed.
- The second worst: health from Hero Shop items was wiped a moment after the hero got it. Fixed. Heroes with coats are
  tougher now than in any match played so far, so earlier balance numbers no longer hold.
- No place was found where the same orders give two different matches (floats, clock, order of a dictionary). LAN could be
  stopped for everybody by one machine that went silent or sent nonsense. Fixed.
- Saves and the updater are sound: whole files are swapped in, sealed and checked; downloads are checked against host, size
  and hash. The hash comes from the same GitHub release as the file, so it guards against a broken download, not a stolen account.
- Tests are in `Sim.Tests/CoreAuditTests.cs`, `LockstepTests.cs`, `View.Tests/CodeAuditViewTest.cs`, `LanTest.cs`.

## 1. The 212 findings of the sweep

"Proved" and "likely" are the sweep's own words for having followed the code to the end; it ran nothing. Where the last column says fixed, a rules test failed before and passes now unless it says otherwise. The tests of the view and of LAN play (`CodeAuditViewTest`, `LanTest`) pass now, but were not run against the old view.

| # | Severity | Where | What goes wrong | Sweep | Outcome |
|---|---|---|---|---|---|
| 0 | high | `Demolition.cs:138` | Cancelling a second or third copy of a soldier building or workshop refunds more than it cost: unlimited wood and gold | proved | **Fixed.** A building remembers what was paid for it; a refund is a share of that. |
| 5 | high | `MatchLaunch.cs:139` | Play again after a loaded save starts the old (non-core) game with none of the player's setup | proved | **Fixed.** Play again keeps race, weather, difficulty and outfits, after a LAN match too. |
| 10 | high | `Demolition.cs:139` | Cancelling a soldier building or workshop site pays back more than it cost: endless wood and gold | proved | **Fixed.** A building remembers what was paid for it; a refund is a share of that. |
| 21 | high | `TargetBar.cs:186` | H key turns the whole army home in the core game, with no way to undo it | proved | With lane 12; not looked at here. |
| 30 | high | `TeamComps.cs:354` | Health from Hero Shop items is erased every tick, so all coats do nothing for health | proved | **Fixed here.** The old team comp step no longer runs in the core game. |
| 36 | high | `Demolition.cs:139` | Cancelling a copied building refunds more than was paid: unlimited wood and gold | proved | **Fixed.** A building remembers what was paid for it; a refund is a share of that. |
| 45 | high | `Demolition.cs:139` | Cancelling a second or third copy of a soldier building or workshop pays back more than it cost (endless wood and gold) | proved | **Fixed.** A building remembers what was paid for it; a refund is a share of that. |
| 58 | high | `MatchRunner.cs:221` | Play again after a LAN match starts the old, non-core game | proved | **Fixed.** Play again keeps race, weather, difficulty and outfits, after a LAN match too. |
| 74 | high | `CompareStrip.cs:131` | Core game's message log tells the player to use the board, the Meeting House, the discount and team calls, none of which exist there | proved | **Fixed here** in the rules (`EconSystem.HintLine`, `PlayHints`). `CompareStrip.HintText` still has the Drill Yard line: lane 12. |
| 75 | high | `ShopSystem.cs:963` | Heroes want items their build's shop does not sell, forever | proved | With lane 2; not looked at here. |
| 93 | high | `TargetBar.cs:183` | Pressing H in the core game sends every soldier home for the rest of the match, with no way back | proved | With lane 12; not looked at here. |
| 106 | high | `MatchLaunch.cs:139` | Play again after Continue, Load or a LAN match starts the old non-core game | proved | **Fixed.** Play again keeps race, weather, difficulty and outfits, after a LAN match too. |
| 119 | high | `BattleSetup.cs:96` | Campaign battles, the final battle and lessons do not play the core game: the stream rule is never passed in | proved | With lane 8; not looked at here. |
| 129 | high | `defs.json:3056` | Hero path cards want items the chosen build's shop never sells, so most Medicine Show heroes stop at three or four items | proved | With lane 2; not looked at here. |
| 159 | high | `Demolition.cs:139` | Cancelling a just-placed copy of a soldier building refunds more than it cost (free wood and gold) | proved | **Fixed.** A building remembers what was paid for it; a refund is a share of that. |
| 199 | high | `GameSettings.cs:45` | The built game always draws the Low terrain (and light figures), whatever the Graphics setting says | proved | With lane 11; not looked at here. |
| 1 | medium | `MatchStats.cs:111` | End screen always says soldiers "never" marched, for both sides, in the core game | proved | **Fixed.** Counts any living soldier in the core game. |
| 4 | medium | `Stream.cs:221` | In the five-town final battle, soldier buildings are set to allies' trails instead of the town's own | likely | **Fixed** on `feature/moba-stats` while this lane worked; its version is kept. |
| 6 | medium | `Snapshot.cs:487` | An update that lowers any building's health makes older saves refuse to load | proved | With lane 8; not looked at here. |
| 8 | medium | `StreamSpoils.cs:121` | Core-game brews, upgrades and board picks are saved by list position; an update that adds a brew makes a loaded match throw | proved | **Fixed here** for lists that grew or shrank. A new entry in the middle still shifts picks: only append. |
| 11 | medium | `StreamLate.cs:205` | About two thirds of airships stop a hair outside their range and never shoot a standing target | proved | **Left to lane 1:** `StreamLate`. Still true. |
| 12 | medium | `StreamSpoils.cs:205` | A strong hero with the legend and Storm Brew takes 1 damage from every soldier hit | proved | With lane 1; not looked at here. |
| 13 | medium | `CombatSystem.cs:312` | Brews and the legend do nothing against towers, monsters or abilities, and do not strengthen the hero's own abilities | proved | With lane 1; not looked at here. |
| 14 | medium | `CombatSystem.cs:134` | A splash attack on a tough hero also loses its damage on the soldiers beside him, and splash on a hero ignores his armor | proved | With lane 1; not looked at here. |
| 15 | medium | `Stream.cs:218` | Cancelling or losing the free first soldier building uses up the free one, while the hint still says it is free | proved | **Fixed.** Cancelling it leaves the next one free; the hint says "free" only while it is. |
| 16 | medium | `StreamStep.cs:64` | Late in a match the next-step line keeps offering a Sheriff's Office the town may not build | proved | **Fixed.** The hint names only a building the town may place. |
| 23 | medium | `TrainSystem.cs:281` | The railway train and ground hazards kill airships in the air | proved | With lane 1; not looked at here. |
| 24 | medium | `CombatSystem.cs:126` | A tough hero's damage reduction also shrinks the splash on the soldiers around it | proved | With lane 1; not looked at here. |
| 25 | medium | `CombatSystem.cs:355` | Hero toughness, Bearskin Salve, Storm Brew and the legend's armour are skipped for most damage | proved | With lane 1; not looked at here. |
| 26 | medium | `Abilities.cs:150` | Demolish and Rockfall blasts ignore the Town Wall shield, University upgrades and the city ward | proved | With lane 1; not looked at here. |
| 27 | medium | `HeroAi.cs:107` | Heroes and tower aggro use the base tower range after Spyglasses is researched | proved | With lane 1; not looked at here. |
| 31 | medium | `TeamSystem.cs:177` | Ability hits do not count as hits: they never break a recall, end the quiet time or pause the plaza heal | proved | With lane 1; not looked at here. |
| 32 | medium | `MovementSystem.cs:467` | A hero healing on its plaza never goes to a ready Bathhouse, although the AI plans it | proved | **Left to lane 1:** `MovementSystem` is theirs. |
| 33 | medium | `StreamPlaces.cs:177` | A relic under a rebuilt Monastery cannot be picked up, and calm heroes stand at the wall for good | proved | **Fixed.** The relic moves to the nearest open tile. |
| 37 | medium | `EconomySystem.cs:42` | Wood relief stops at 40 wood, but the only wood building the core game offers costs 50 | proved | **Fixed.** Only wood buildings the match offers set the price. |
| 38 | medium | `EconomySystem.cs:125` | A brief power cut leaves electric workshops empty for good once the player has set any worker by hand | proved | **Gone.** The core game has no workers by hand any more (Priority, merged today), and only that set it off. |
| 39 | medium | `StreamStep.cs:46` | The next-step line's 'Send one' button for an idle Generator can do nothing | proved | **Fixed** here and by the play audit; the play audit's version is kept. |
| 40 | medium | `EconSystem.cs:533` | From minute 3 the hint line tells every core-game player to use the removed token board | proved | **Fixed.** Core games get their own two lines. |
| 41 | medium | `FortSystem.cs:293` | Repair wall charges for sections that are still going up anyway | proved | **Fixed.** Sections not raised yet are not counted. |
| 46 | medium | `BotController.cs:350` | The bot permanently skips build-order steps when a level, upgrade or other purchase in the same think spent the money first | proved | **Fixed.** The bot orders its building before levels and upgrades. |
| 47 | medium | `defs.json:1` | In Medicine Show most heroes stop at three or four basic items, and the Pearl-Handled Iron it sells is wanted by nobody | proved | With lane 2; not looked at here. |
| 48 | medium | `ShopPanel.cs:842` | The Hero Shop tells the player to build a workshop for an item the chosen build never sells | proved | With lane 2; not looked at here. |
| 49 | medium | `BotController.cs:339` | Easy and new-player bots freeze their whole build order at the first soldier building, up to minute 8 | proved | **Left.** Changes how strong the easy and new-player bots are; belongs with their balance. |
| 56 | medium | `MapEventSystem.cs:596` | Airships are swept by the flash flood and run over by the train | proved | **Left to lane 1:** `TrainSystem` and `MapEventSystem` are being changed there. |
| 57 | medium | `LanGame.cs:228` | Outside determinism: a LAN core game always has the Sheriff's Hand powers, which the core game leaves out | proved | **Gone** once lane 8 merges (`LanGame.SessionFor` there no longer turns the powers on). |
| 59 | medium | `LanGame.cs:228` | LAN core matches run with the Sheriff's Hand powers on | proved | **Gone** once lane 8 merges (`LanGame.SessionFor` there no longer turns the powers on). |
| 60 | medium | `LanGame.cs:367` | A player whose machine sleeps or loses Wi-Fi freezes the LAN match for everyone, with no timeout and no way to drop them | proved | **Fixed.** The host drops a machine it has waited on for 60 s; a send gives up after 3 s. A silent host still leaves the others waiting for TCP. |
| 65 | medium | `sim-test-split.sh:7` | The split rules suite reports a pass on old code when the build fails | proved | **Fixed.** A build that fails ends the run. |
| 66 | medium | `cloud-rules.sh:9` | cloud-rules.sh can report another run's result as this branch's | proved | **Fixed** by the lead on `feature/moba-stats`. |
| 68 | medium | `CombatEffects.cs:184` | Gun smoke, soot and ability smoke show enemy fights inside the fog of war | proved | With lane 11; not looked at here. |
| 76 | medium | `GuideHud.cs:157` | Guided match: the whole trail block can stay invisible for the rest of the match | proved | With lane 12; not looked at here. |
| 77 | medium | `GuideHud.cs:32` | Guided match: the Support tab stays hidden although a build's own buildings are in it | proved | With lane 12; not looked at here. |
| 78 | medium | `EndScreen.cs:279` | Esc with the town board open opens the pause menu and leaves the board open | proved | With lane 12; not looked at here. |
| 79 | medium | `EventFeed.cs:394` | A second tower falling within 45 s gets no line of its own in the core log | proved | With lane 12; not looked at here. |
| 80 | medium | `BuildBar.cs:411` | A refused second copy of a building shows the wrong price or no reason at all | proved | With lane 12; not looked at here. |
| 82 | medium | `GameCards.cs:71` | Building card says 'Needs Town' for buildings the player's build has already opened | proved | With lane 12; not looked at here. |
| 85 | medium | `BuyPanel.cs:404` | Level card promises '+1 Deputy token', which does nothing in the core game, and leaves out what the level does | proved | With lane 12; not looked at here. |
| 87 | medium | `HeroPanel.cs:444` | Hero card and item cards still talk about hero gold, always 0 | proved | With lane 3; not looked at here. |
| 88 | medium | `MatchStats.cs:91` | End screen shows 'Soldiers first marched: never' for both towns | proved | **Fixed.** Counts any living soldier in the core game. |
| 94 | medium | `MarketBar.cs:75` | Quick clicking on Buy or Sell triggers the hold trade and trades 5 extra lots | proved | With lane 12; not looked at here. |
| 95 | medium | `LossFeedback.cs:367` | End screen always says soldiers first marched "never" for both sides | proved | **Fixed.** Counts any living soldier in the core game. |
| 96 | medium | `Scoreboard.cs:125` | Scoreboard gold column is 0 for every hero in the core game | proved | With lane 3; not looked at here. |
| 97 | medium | `MatchEvents.cs:157` | Killing the Tombstone Flyer or the Red Ghost is announced as "The Thunderbird is taken" | proved | With lane 12; not looked at here. |
| 98 | medium | `SupplyMoment.cs:70` | Lost supply wagon says its items are back on the shelf when they are gone | proved | With lane 12; not looked at here. |
| 99 | medium | `RosterStrip.cs:278` | Hero cards ask for items the chosen build's shop never sells | proved | With lane 2; not looked at here. |
| 103 | medium | `Minimap.cs:1144` | Relics on the minimap show an enemy carrier through the fog of war | proved | With lane 12; not looked at here. |
| 104 | medium | `LandHud.cs:123` | Pointing at unseen ground reveals hidden enemy camps | proved | With lane 12; not looked at here. |
| 107 | medium | `StreamBoard.cs:151` | Esc never closes the Town board: it opens the pause menu over it and the board stays open | proved | With lane 12; not looked at here. |
| 108 | medium | `LanGame.cs:228` | LAN core matches have the Sheriff's Hand powers that the core game does not have | proved | **Gone** once lane 8 merges (`LanGame.SessionFor` there no longer turns the powers on). |
| 110 | medium | `FogOfWar.cs:171` | Fog of war Off is not kept for a saved match | proved | With lane 12; not looked at here. |
| 120 | medium | `campaign.json:1` | The goal of region t23 cannot be met: four towers asked, the map has two | proved | With lane 8; not looked at here. |
| 121 | medium | `CineDirector.cs:614` | The opening cinematic states the wrong goal in campaign battles and hides the real one | proved | With lane 8; not looked at here. |
| 122 | medium | `AudioEngine.cs:411` | The defeat song keeps playing over the next match after Play again | proved | With lane 12; not looked at here. |
| 130 | medium | `defs.json:2624` | Heroes still ask in chat for bonded creeps on the old board | proved | **Fixed here.** No bond asks in the core game. |
| 131 | medium | `defs.json:2612` | Hero chat says the hero has a full purse and can pay, but heroes carry no gold | proved | With lane 12; not looked at here. |
| 132 | medium | `defs.json:2667` | Boss chat lines name the Thunderbird and a storm buff that the core game does not have | proved | With lane 12; not looked at here. |
| 133 | medium | `cine.json:81` | The Watch card for a felled boss says 'Thunderbird taken' and promises its storm | proved | With lane 12; not looked at here. |
| 134 | medium | `defs.json:1261` | The level-up card of every soldier building promises '+1 Deputy token' | proved | With lane 12; not looked at here. |
| 135 | medium | `GameCards.cs:39` | Build-menu cards show broken bonus lines: 'next to a ' with nothing after it, and 'next to a @industry' | proved | With lane 12; not looked at here. |
| 136 | medium | `defs.json:589` | Every tower has its Generator bonus switched on for good, so the card's damage is half of what it does | proved | With lane 12; not looked at here. |
| 138 | medium | `GameCards.cs:71` | Cards say 'Needs Town' or 'Needs Boomtown' for buildings the build has already opened | proved | With lane 12; not looked at here. |
| 143 | medium | `PlacementController.cs:597` | Picking a build card builds a second, uncached copy of the building model in that frame | proved | With lane 11; not looked at here. |
| 144 | medium | `PlaceholderModels.cs:74` | The first unit of each kind is modelled synchronously inside the rules-tick frame | proved | With lane 11; not looked at here. |
| 148 | medium | `MoraleSystem.cs:512` | Heroes still ask for bonded creeps on the board, which the core game does not have; nothing can meet the ask and its Show button leaves an invisible held token | proved | **Fixed here.** No bond asks in the core game. |
| 151 | medium | `ChatStrip.cs:91` | The chat log drops heroes' requests, then shows the complaint that the request was ignored | proved | With lane 12; not looked at here. |
| 160 | medium | `Stream.cs:151` | Freight Depot, Scrap post and Ledger House can never be placed in a core match, so three peoples lose their signature mechanic | proved | With lane 5; not looked at here. |
| 161 | medium | `Lattice.cs:587` | Ancient Elves' Sweep takes 140 gold and turns nobody | proved | With lane 5; not looked at here. |
| 162 | medium | `RuckusSystem.cs:81` | The Ruckus meter stays full in the soldier stream: orcs roar almost without end and their heroes stop retreating | likely | With lane 4; not looked at here. |
| 163 | medium | `Groves.cs:344` | Elves: Strike camp then Cancel gives a full refund for an old, damaged building | proved | With lane 4; not looked at here. |
| 164 | medium | `BotGrovesGalleries.cs:39` | Elf bot rests every lumber camp although the grove pay is capped for the whole town | likely | With lane 4; not looked at here. |
| 168 | medium | `LatticeView.cs:99` | Escape while picking a tile for a people's power opens the pause menu instead of only dropping the pick | proved | With lane 5; not looked at here. |
| 169 | medium | `GrovesGalleriesView.cs:101` | Right-click that drops a pick also orders the builder or cancels a planned building | proved | With lane 5; not looked at here. |
| 170 | medium | `GrovesGalleriesText.cs:48` | Strike camp cannot move a well once the main street is full, and says only "Can't set up there" | proved | With lane 4; not looked at here. |
| 171 | medium | `BargainsHud.cs:178` | Hag Covens panel tells the player to raise a Ledger House that the core game never offers | proved | With lane 5; not looked at here. |
| 172 | medium | `FrontierHud.cs:273` | Night Freight and Wheel cards tell the player to build houses the core game refuses | likely | With lane 12; not looked at here. |
| 174 | medium | `GrovesGalleriesHud.cs:198` | Grove panel tells Elves to take workers off a camp, which the core game no longer allows | proved | With lane 4; not looked at here. |
| 178 | medium | `FogOfWar.cs:171` | Continue or Load turns the fog of war back on in a match that was started with fog off | proved | With lane 12; not looked at here. |
| 179 | medium | `FogOfWar.cs:181` | Watching a replay in LAN, or the High noon duel, lifts the fog while the match runs, and the game then announces unscouted enemy buildings | proved | With lane 12; not looked at here. |
| 187 | medium | `HudCore.uss:97` | Tutorial tips with three buttons are squeezed to one word per line in the message list | proved | With lane 12; not looked at here. |
| 188 | medium | `HudCore.uss:152` | The soldier count on the chosen trail button cannot be read, and nothing else marks the chosen trail | proved | With lane 3; not looked at here. |
| 189 | medium | `StreamControls.cs:269` | Town board: the open tab, the chosen trail and any hovered button have dark words on a dark ground | proved | With lane 12; not looked at here. |
| 190 | medium | `EndScreen.cs:279` | Esc with the town board open pauses the match instead of closing the board | proved | With lane 12; not looked at here. |
| 191 | medium | `MatchScreen.cs:21` | The town board and build board cover the Hero Shop, town plan, statistics, town drawer and scoreboard | proved | With lane 3; not looked at here. |
| 193 | medium | `StreamBoard.cs:349` | The reason a town board button is greyed never shows in the game | proved | With lane 12; not looked at here. |
| 200 | medium | `MapView.cs:582` | Young trees and bushes from the wood's edge grow through buildings in town | proved | With lane 11; not looked at here. |
| 204 | medium | `ShopSystem.cs:950` | Heroes' next item is one their build never sells, and the shop tells the player to finish a building that already stands | proved | With lane 2; not looked at here. |
| 205 | medium | `defs.json:3058` | The builds do not sell the capstones of the hero paths they force, so the promised full signature is unreachable | proved | With lane 2; not looked at here. |
| 206 | medium | `EconSystem.cs:533` | The core game's message log gives old-game advice the player cannot follow (board tokens, Meeting House boon, Town plan) | proved | **Fixed here** in the rules (`EconSystem.HintLine`, `PlayHints`). `CompareStrip.HintText` still has the Drill Yard line: lane 12. |
| 208 | medium | `campaign-text.json:803` | Cadia Landing says 20 minutes of flag time wins, but the rule needs 50 | proved | With lane 8; not looked at here. |
| 2 | low | `Demolition.cs:156` | A soldier or tower upgrade is lost unpaid when its building is demolished, and can still be bought while the building is coming down | proved | **Fixed.** The running upgrade is paid back; one coming down takes no new one. |
| 3 | low | `Demolition.cs:178` | Cancelling the free first soldier building uses up the free one, while the hint still says the first is free | proved | **Fixed.** Cancelling it leaves the next one free; the hint says "free" only while it is. |
| 7 | low | `MatchRunner.cs:395` | Loading a Badlands save from the menu reuses building defs in a different order, so raw building numbers point at the wrong building | proved | **Fixed here.** Every match and every load gets fresh data. |
| 9 | low | `MatchRunner.cs:549` | The fog switch and the outfit names and logos are not in the save | proved | With lane 8; not looked at here. |
| 17 | low | `StreamUpgrades.cs:79` | Demolishing the University loses the upgrade being researched, and it still accepts new ones while it comes down | proved | **Fixed.** The running upgrade is paid back; one coming down takes no new one. |
| 18 | low | `StreamPlaces.cs:366` | The train brings soldiers of buildings that are only foundations | proved | **Fixed.** Only working buildings count. |
| 19 | low | `StreamPlaces.cs:199` | When two rival heroes reach a relic on the same tick, seat 0 always gets it | proved | **Fixed, not tested by itself.** The nearest hero takes it; a tie changes from tick to tick. |
| 20 | low | `StreamHeroes.cs:177` | An airship flying over a buried charge sets it off | proved | **Left to lane 1:** `StreamHeroes`. Still true. |
| 22 | low | `Stream.cs:222` | In the five-town battle, soldier buildings are set to roads that do not belong to their town | likely | **Fixed** on `feature/moba-stats` while this lane worked; its version is kept. |
| 28 | low | `OverlayView.cs:287` | The tower range ring is drawn too small after Spyglasses | proved | With lane 1; not looked at here. |
| 29 | low | `CombatSystem.cs:355` | Splash from melee heroes hits airships they cannot reach | proved | With lane 1; not looked at here. |
| 34 | low | `HeroAi.cs:208` | Relic and jail detours override the 'do not walk under an unguarded tower' hold | proved | With lane 1; not looked at here. |
| 35 | low | `HeroAi.cs:485` | A roamer that changes trail keeps the old trail's blocking tower and walks under the new one | proved | With lane 1; not looked at here. |
| 42 | low | `FortSystem.cs:349` | Before the wall is bought, building is refused on wall lines the core game never uses, and the preview shows the wrong line | proved | **Fixed** in the rule: 135 tiles are held instead of 369. The preview on the wall button is drawn elsewhere and was not checked. |
| 43 | low | `Walls.cs:340` | A finished Town Wall bought at hall tier 1 does not count as closed, so ranged heroes do not hold behind it | proved | **Fixed.** Measured from the size the wall is built for. |
| 44 | low | `Demolition.cs:138` | Cancelling the free first soldier building loses the free one, while the hint still says it is free | proved | **Fixed.** Cancelling it leaves the next one free; the hint says "free" only while it is. |
| 50 | low | `Demolition.cs:198` | Demolishing a building that is researching a soldier or tower upgrade loses the upgrade's price | proved | **Fixed.** The running upgrade is paid back; one coming down takes no new one. |
| 51 | low | `BotController.cs:380` | One building with no valid site stops the bot from building anything else after its order | likely | **Fixed.** A kind with no site is passed over. |
| 52 | low | `StreamPlaces.cs:116` | All five relics lie nearer player 0's town than player 1's | proved | **Fixed.** Measured from the hall centres; each second relic is the exact mirror of the first. |
| 53 | low | `RandomEvents.cs:311` | A Gold Strike can appear inside one player's own town | likely | **Gone.** Big fights do not run in the core game; deleted with group D below. |
| 54 | low | `RandomEvents.cs:303` | On Splitwater the merchant usually stops in deep river water that heroes cannot path to | likely | **Gone.** Big fights do not run in the core game; deleted with group D below. |
| 55 | low | `ObjectiveHud.cs:211` | The objective line counts enemy heroes at the fight through the fog | likely | **Gone.** Big fights do not run in the core game; deleted with group D below. |
| 61 | low | `LanGame.cs:368` | After anyone has left, a stalled LAN match no longer says who it waits for | proved | **Fixed, not tested by itself.** The waiting line shows over an older one. |
| 62 | low | `LanGame.cs:96` | Two different test builds pass the LAN version check and then play different matches | proved | **Fixed.** The version sent has a mark of the rules data. `factions.json` was not in the mark; it is gone (group G). |
| 63 | low | `Lockstep.cs:89` | A bundle's tick number is trusted, so one bad line can lock the match for good | proved | **Fixed.** Bundles are taken only in turn. |
| 64 | low | `UpdateHelper.cs:149` | The update helper checks for a running copy before the long copy, not before the swap | proved | **Fixed.** Looked for again right before the swap (checked in the script text; the race itself was not staged). |
| 67 | low | `BuildingViews.cs:112` | Loading a save while a scene plays hides the enemy's hall and lane towers | proved | With lane 11; not looked at here. |
| 69 | low | `BuildingViews.cs:116` | Play again: the last match's town collapses in dust and debris over the new one | proved | With lane 11; not looked at here. |
| 70 | low | `BuildingViews.cs:226` | Switching graphics to or from Low mid-match forgets every scouted enemy building | proved | With lane 11; not looked at here. |
| 71 | low | `RtsCamera.cs:160` | The mouse wheel zooms the camera while scrolling a HUD list or with the pause menu open | proved | **Fixed here** for the wheel over the HUD and the menu. |
| 72 | low | `CombatEffects.cs:15` | Effects of the old match play on in the loaded or restarted one | proved | With lane 11; not looked at here. |
| 73 | low | `GatherView.cs:233` | Haulers keep the last match's people after Play again with rival people set to Any | proved | With lane 11; not looked at here. |
| 81 | low | `HudController.cs:618` | Placement says 'Not enough wood' when gold is what is missing | proved | With lane 12; not looked at here. |
| 83 | low | `GameCards.cs:70` | Building at its limit tells the player to save up for another | proved | With lane 12; not looked at here. |
| 84 | low | `HudController.cs:635` | A second University, Jail or Station is refused with 'You have 3 of these already' | proved | With lane 12; not looked at here. |
| 86 | low | `GameCards.cs:155` | Town Hall card counts unlocks the core game does not have | proved | With lane 12; not looked at here. |
| 89 | low | `AdvancedStats.cs:314` | Advanced stats show rows for things the core game does not have | proved | With lane 12; not looked at here. |
| 90 | low | `EconActions.cs:171` | Tower repair card ignores the Repair Crews upgrade | proved | With lane 12; not looked at here. |
| 91 | low | `HeroPanel.cs:305` | A dead hero's card shows another hero's full health | proved | With lane 12; not looked at here. |
| 92 | low | `BuildBar.cs:447` | Build bar makes new price strings for every building every frame | proved | With lane 12; not looked at here. |
| 100 | low | `ShopPanel.cs:1050` | Items not sold by the player's build give only "Can't craft that" | proved | With lane 12; not looked at here. |
| 101 | low | `StreamBoard.cs:28` | Town board left open at the end of a match is open at the start of the next one | proved | With lane 12; not looked at here. |
| 102 | low | `StreamBoard.cs:151` | Esc with the town board open pauses the match instead of closing the board | proved | With lane 12; not looked at here. |
| 105 | low | `RosterStrip.cs:504` | The hero card's build row is a dead button in the core game | proved | With lane 12; not looked at here. |
| 109 | low | `RtsCamera.cs:135` | The WASD setting does nothing in the core game, and Settings lists keys that do not exist | proved | With lane 12; not looked at here. |
| 111 | low | `MatchRunner.cs:222` | The player's flag, outfit name and town look vanish after Continue | proved | With lane 12; not looked at here. |
| 112 | low | `MainMenu.Lan.cs:58` | A LAN match ignores the host's Fog of war choice | proved | With lane 12; not looked at here. |
| 113 | low | `RtsCamera.cs:159` | Scrolling a list in a panel also zooms the map behind it | proved | **Fixed here** for the wheel over the HUD and the menu. |
| 114 | low | `PlacementController.cs:263` | A click that slips a few pixels deselects the building it just selected | proved | With lane 12; not looked at here. |
| 115 | low | `PlacementController.cs:296` | A selection box interrupted by the pause menu fires after Resume | proved | With lane 12; not looked at here. |
| 116 | low | `SettingsPanel.cs:120` | Two foreman settings do nothing in the core game | proved | With lane 12; not looked at here. |
| 117 | low | `GameSettings.cs:41` | Leaving fullscreen with the system shortcut makes the Window setting wrong, and the menu undoes it | proved | With lane 12; not looked at here. |
| 118 | low | `SettingsPanel.cs:113` | Changed settings are lost if the game does not close cleanly | likely | With lane 12; not looked at here. |
| 123 | low | `CineDirector.cs:284` | The showdown says the town hall fell when a campaign goal or the clock ended the battle | proved | With lane 8; not looked at here. |
| 124 | low | `CineDirector.cs:799` | Muting or changing the volume during a cinematic's quiet beat is undone when the beat ends | proved | With lane 8; not looked at here. |
| 125 | low | `ObjectiveSystem.cs:64` | Region t24 runs the payroll train on a map whose data rules it out | proved | **Gone** with group D below. |
| 126 | low | `CampaignScreen.Story.cs:198` | The Banner card shows the wrong Dread rise per turn on Easy and Normal | proved | With lane 8; not looked at here. |
| 127 | low | `CampaignScreen.Map.cs:480` | The Defence number on the player's own regions includes the enemy's difficulty bonus | proved | With lane 8; not looked at here. |
| 128 | low | `CampaignScreen.Map.cs:477` | The map tooltip names the terrain's weather, not the region's | proved | With lane 8; not looked at here. |
| 137 | low | `defs.json:3020` | Railroad Station texts say every 2:30, but with Rail Raiders the train comes every 1:30 | proved | With lane 12; not looked at here. |
| 139 | low | `defs.json:1272` | The hall upgrade card promises research that the core game does not have | proved | With lane 12; not looked at here. |
| 140 | low | `defs.json:2629` | Lane-call and tower-lost chat tells the player to fill board columns | proved | With lane 12; not looked at here. |
| 141 | low | `GameCards.cs:83` | Item cards say 'A hero pays 0 gold for it' | proved | With lane 12; not looked at here. |
| 142 | low | `defs.json:3056` | Medicine Show promises 'preachers at Boomtown', which only one of its two Boomtown picks gives | proved | With lane 12; not looked at here. |
| 145 | low | `PlaceholderModels.Units.cs:301` | The title screen keeps the last match's people and build board look | proved | With lane 11; not looked at here. |
| 146 | low | `PlaceholderModels.Soldiers.cs:293` | Allied soldiers who fall leave a hat in the enemy's colour and people | proved | With lane 11; not looked at here. |
| 147 | low | `PlaceholderModels.Highlight.cs:51` | Allied heroes get the neutral monsters' diamond ring instead of the friendly circle | proved | With lane 11; not looked at here. |
| 149 | low | `MatchStats.cs:124` | End screen blames the player for idle gold because of bond asks that cannot be answered | proved | With lane 12; not looked at here. |
| 150 | low | `ShopSystem.cs:869` | On the first tick heroes complain that they rode home to an empty shelf | proved | With lane 12; not looked at here. |
| 152 | low | `AudioEvents.cs:414` | Chat sound plays for lines the log never shows | proved | With lane 12; not looked at here. |
| 153 | low | `MoraleSystem.cs:293` | In a five-town battle the heroes of a fallen town keep asking for buildings and complaining | proved | With lane 12; not looked at here. |
| 154 | low | `BotLevels.cs:59` | Tenderfoot bot throws away its free first soldier building (and stalls on the free Railroad Station): the level filter charges the list price | proved | **Fixed.** Priced as the match charges it. |
| 155 | low | `TrainSystem.cs:363` | Revival Tent does nothing for soldiers killed by the train, the Night Freight or map events | proved | **Left to lane 1:** one line in `TrainSystem.RemoveDead`. |
| 156 | low | `SheriffsHand.cs:67` | Last Round ignores what the hero owns, although its text says the price grows with it | proved | **Gone.** The powers leave LAN with lane 8, then the code with group C. |
| 157 | low | `SheriffsHand.cs:74` | Sheriff's Hand refuses ground the player can plainly see: its sight is not the fog's sight | proved | **Gone.** The powers leave LAN with lane 8, then the code with group C. |
| 158 | low | `HouseRulesHud.cs:121` | The 'Town rules' drawer always shows an empty framed strip in the core game | proved | **Fixed.** One line; not looked at in a picture. |
| 165 | low | `Groves.cs:322` | Strike camp is refused for a building when the town has the full three of that kind | proved | With lane 5; not looked at here. |
| 166 | low | `Galleries.cs:298` | A hero dragged by Called In pops back home if it was travelling through an Ice Gallery | proved | With lane 5; not looked at here. |
| 167 | low | `Bargains.cs:448` | Called In picks the first hero in the list, not the richest, because heroes carry no gold in the core game | proved | With lane 5; not looked at here. |
| 173 | low | `CompPanel.cs:123` | Comp panel lists town goals that cannot be met in the core game | proved | With lane 5; not looked at here. |
| 175 | low | `GrovesGalleriesHud.cs:78` | Deep Winter and Called In send orders the rules refuse, without a word | proved | With lane 5; not looked at here. |
| 176 | low | `BargainsText.cs:109` | Called In names a hurt enemy hero hidden by the fog, with a purse that is always 0 | proved | With lane 5; not looked at here. |
| 177 | low | `LatticeView.cs:71` | The first press of a people's power while a building ghost is up does nothing | proved | With lane 5; not looked at here. |
| 180 | low | `GuideHud.cs:169` | Loading a save during the guided tutorial hides the Defence and Support build tabs and the trail strip again | proved | With lane 12; not looked at here. |
| 181 | low | `PlacementController.cs:79` | The LAN pause menu does not block game keys: V replaces the menu with a replay, and number keys arm a building under it | proved | **Partly fixed here:** building, board and shop keys are off behind the menu. V was not touched. |
| 182 | low | `PlacementController.cs:304` | The key that skips an automatic map-event scene also acts on the game under it | proved | With lane 12; not looked at here. |
| 183 | low | `CineDirector.cs:799` | Muting or changing volume during a scene's silent beat is undone when the shot ends | proved | With lane 12; not looked at here. |
| 184 | low | `FramePacing.cs:65` | Single-player cutscenes are capped to 60 with vsync off on fast displays, because the director's hold reads as a pause menu | proved | With lane 12; not looked at here. |
| 185 | low | `CineAlertChips.cs:300` | Watching one replay or opening the pause menu uses up the other Watch cards' time | proved | With lane 12; not looked at here. |
| 186 | low | `MatchRunner.cs:553` | A loaded match loses its outfit names, logos and town look, or wears those of the match it was loaded over | proved | With lane 12; not looked at here. |
| 192 | low | `StreamBoard.cs:100` | An open town board stays open into the next match | proved | With lane 12; not looked at here. |
| 194 | low | `HudCore.uss:129` | Prices under a building's action buttons break into four stacked lines | proved | With lane 12; not looked at here. |
| 195 | low | `StreamBoard.cs:220` | Town board: the level price runs out of its button | proved | With lane 12; not looked at here. |
| 196 | low | `HudHeroFirst.uss:201` | A long building name cuts its level to 'L...' on the building card | proved | With lane 12; not looked at here. |
| 197 | low | `HudCore.uss:75` | The message list's scroll bar hangs out over the map | proved | With lane 12; not looked at here. |
| 198 | low | `HudCore.uss:182` | The glowing Build button's words fade into the button on every pulse | proved | With lane 12; not looked at here. |
| 201 | low | `MapView.cs:548` | Lumber camps and roadside buildings stand on cacti, bushes, rocks and trail posts | proved | With lane 11; not looked at here. |
| 202 | low | `MapFlora.Woods.cs:70` | Standing trees jump and change size after a nearby tree is felled, and again after a load | proved | With lane 11; not looked at here. |
| 203 | low | `WarTable.cs:419` | War table: town buttons, names and badges are left off their towns after a window resize | proved | With lane 11; not looked at here. |
| 207 | low | `MatchRunner.cs:395` | Loading a battle save on the same map after a core match runs it on the core game's changed numbers | likely | **Fixed here.** Every match and every load gets fresh data. |
| 209 | low | `OverlayView.cs:287` | The Spyglasses upgrade lengthens tower range, but the range ring does not grow | proved | With lane 12; not looked at here. |
| 210 | low | `StreamStep.cs:60` | Iron Horse's early Gun Carriage Works is left out of the next-step line, which can suggest a building that is at its cap | proved | **Fixed.** The hint names only a building the town may place. |
| 211 | low | `HouseRules.cs:267` | The core-game rule text says one soldier every 3 seconds, but the interval is 3.6 seconds | proved | **Gone** with group A below. |

## 2. Found by this lane's own reading and not in the sweep

"Traced" means every step was read in the code. None of the open ones was run.

| Severity | Where | What goes wrong | State |
|---|---|---|---|
| high | `TeamComps.cs:229, 320` | A town whose hidden comp is The Hard Riders lost 80% of its tower damage once it had three turrets, a Generator and a wall of level 2 | **Fixed**, with a test |
| medium | `MatchLogFile.cs:74` | A log file that may not be written (read-only folder, security software) froze the match for good | **Fixed**, with a test |
| medium | `LanLink.cs` | A machine could send an endless line until the memory was full; one that left while joining ended joining for all; one that stopped reading froze the host's game | **Fixed**; the first and the silent machine have a test |
| low | `LanGame.cs`, HELLO | Saying hello twice took two seats, and the second never sent orders: the match would wait for ever | **Fixed**, with a test |
| low | `EconSystem.cs:283` | An unfinished tower could be "repaired" for 150 wood | **Fixed**, with a test |
| medium | `BotEcon.cs` | The computer used Provisions, bounties and hired hands, which the player's town hall no longer has | **Fixed**, with a test |
| low | `MatchState.cs:220` | Camp monsters were saved under the soldiers' list; after a change of that list they would load as another monster or vanish, and the camp would never refill | **Fixed**, with a test |
| medium | `RaceSystem.cs:92` | "Heroes earn 8% more experience" gives nothing from soldiers: 6 points, +8%, is still 6 | Open, traced: race lanes |
| low | `RaceSystem.cs` Init | Glacians' "+10% building health" leaves the hall and lane towers at 91% health from the start | Open, traced: lane 5 |
| medium | `EconSystem.cs:531`, `StreamItems.cs` | The catch-up discount takes percents off an item price that is always 0, so it does nothing | Open, traced: hide the toggle or apply it to the town's cost |
| low | `SupplyWagons.cs` Raided | Medics and other helpers, who "hurt nobody", kill the item carrier | Open, traced: lane 2 |
| low | `LandHud.cs:94`, `Land.cs:384` | Mines read "about N minutes left" but never run out in the core game; wood lasts four times as long as it says | Open, traced: lane 12 |
| low | `WeatherSystem.cs:532` | Ashfall promises ember damage that the core game does not have | Open, traced |
| low | `FortSystem.cs:764` | A guard post from Fortify can stand on water, and can never be removed | Open, traced |
| medium | `CampaignScreen.cs:55` | A campaign save that cannot be read is written over without a word | Open, traced: lane 8 |
| low | `SaveSlots.cs:34` | A failed autosave is never told to the player | Open, traced |
| low | `MatchRunner.cs:337` | Leaving a match after one second replaces the autosave of the long one before it | Open, traced |
| low | `AudioEvents.cs:353` | A draw plays the defeat music | Open, traced: lane 11 |
| low | `RandomEvents.cs:270` | Old game only: an item from the travelling merchant makes later saves fail their check | **Gone** with group D |
| low | `TechJobs.cs` Finish | Old game only: a tower upgrade can leave more health than the maximum, and that save is refused | Open; goes with group H |
| medium | `BuildBoard.cs:472` | A stampede on a map without lanes would fail with an index error (OneLane, ThreeLanes; two campaign battles use them) | Suspected; needs lane 8's battles on those maps |

**Tools:** also fixed: `unity-test.sh` passed when no test had the name given; `perf-run.sh` always ended well; the
"must not update" checks in `other-machines` never failed. Open, low: `heavy.py` counts tickets of killed
jobs; `unity-test.sh` throws away unsaved changes to `Assets/Settings`.

**Old saves:** buildings placed before this change have no price written down, so cancelling or demolishing them in a loaded
0.4.0 match pays nothing back.

## 3. Needless complexity in code the core game keeps

Counts are from the code at `1e667f15`. Savings are estimates.

| What | Now | Simpler | Saves |
|---|---|---|---|
| **Two lists of the state** | `Snapshot` walks every field by itself; 52 hand-written `Checksum` methods (785 lines) list them again, and a field left out is a fault nobody sees | One walk: the checksum hashes what the snapshot writes. Every pin is re-recorded once; measure the time first (it runs every 20 ticks in LAN) | about 700 lines, and that whole kind of fault |
| **A match's setup copied by hand** | The same 17 values go through `SkirmishSetup`, `LanSetup`, the `MatchSession` constructor, `MatchSetup` and `SaveFile`; seven places name them one by one. "Play again" lost some of them this way | `MatchSetup` is the one object: the menu fills it, LAN and saves write it, `MatchSession` takes it | about 150 lines |
| **Data changed in place** | `Stream.Extend` rewrites prices and abilities in the loaded data, guarded by `boosted` and `priced` | The core numbers stand in `defs.json` as they are; soldiers and buildings in the normal lists | `Extend` and both flags, about 60 lines |
| **Hero health worked out twice** | `HeroSystem.ApplyLevel` and `TeamComps.HeroHealth`; the second undid the first | Only `ApplyLevel` | with comps, group E |
| **Prices with the word "faction"** | **Done** with groups B and G: `Placement.Cost` asks copies, the board and the Wheel | - | - |
| **"May this stand outside the town?"** | Seven `SkipsZone` methods, six asked again for every row of the site | One field of the building in `defs.json` | about 40 lines |
| **Find a building or unit by its number** | About a dozen private copies of the same loop. The 17 `Buildings.Find(x => x.Id == ...)`, which made garbage every tick, now use `TownTech.Find` | One `MatchState.Building(id)` and `Unit(id)` | about 90 lines |
| **The same small helper again** | Three `Filled`, `Math.Sqrt` in `Abilities.Pull`, five more square roots that round down like `Geo.ISqrt` (`HeroRoute`, `TrainSystem`, `MapEventSystem`, `Formations`, `SupplyLine`), two that round up (`Gathering`, `MovementSystem`) | One of each in `Geo` | about 75 lines |
| **Three ways to fill the Hero Shop's queue** | Hero paths, a wish list and "craft ahead" with prices that are always 0 | Paths only | several hundred lines of `ShopSystem` (1,252) |
| **The squad asks for its path** | Ask, wait and time-out in `StreamSquadPath`; the build board always answers first | The board sets the card | about 100 lines |
| **The catch-up discount** | A step ladder, a toggle, a bot rule and a hint for something that changes no price | Cut it, or one line in the item's cost | about 120 lines |
| **Loading a save two ways** | From the snapshot, or by replaying every order; the replay only lands on the same version | Snapshot only, plus the autosave as the second copy. It is the only rescue for a damaged file, so this is the owner's choice | about 200 lines |
| **Who takes an order** | `Match.Apply` asks 18 systems in turn | Fine while there are 18; after section 4 about six are left, so nothing to do now | - |

## 4. What can be deleted for the core-only game

Written by a helper that read the code; the parts marked in its last section were not verified. Three points have changed since: comps no longer act in a core match (only the choice of heroes is left), the bot no longer hires hands or posts bounties there, elites were cut, and lane 8 takes the powers out of LAN.

**Basis.** Read at commit `1e667f15`. Nothing was compiled, run or edited.
- **Callers** come from a search of `Type.Member` over all Sim, View, Editor and test code, plus reading how each caller is gated. The search does not see reflection, instance members or USS class use. "No other caller" means no hit in that search.
- **Line counts** marked "whole" are exact. Counts marked ≈ are estimates.
- Sim, View, Sim.Tests and View.Tests paths are under `Assets/Game/`. Data files are in `Assets/Game/Data/Resources/`.

### 1. Read first: old code the core game still runs

The tick order in `Sim/Core/Match.cs` calls every system in every match. "Old" is decided inside each system, and many have no `Stream.On` gate.

| Finding | Evidence | Consequence |
|---|---|---|
| **The core soldier stream runs from inside the wave system** | `WaveSystem.Step` line 13 calls `Stream.Step` | **Done (step 0).** `Match.Tick` calls `Stream.Step`, and `WaveSystem.Step` only in the old game |
| **Soldiers are made by `WaveSystem.Field` and `WaveSystem.FreeTileNear`** | Called by `Stream.cs` 321/331, `BuildBoard.cs` 481/483, `StreamPlaces.cs` 381/387 | **Done (step 0).** They are in `Soldiers.cs`; `StreamGlacians` and `Bargains` use them too |
| **Team comps still act in the core game** | `TeamComps.Step/Init` have no `Stream.On` gate | (a) They pick which five heroes play. (b) Focus bonuses are live: 3 of 5 "Defensive" parts (3 turrets, a Generator, Town Wall 2, an upgraded turret) give towers +40% damage |
| **Three heroes exist only through comps** | `team.badlandsRoster` has marshal, preacher, tinkerer, prospector, outlaw | Deleting comps removes **sapper, wrangler and sawbones** from matches. A new line-up rule is needed first |
| **Wells depend on the Meeting House** | `WellSystem.On` → `SupportSystem.HouseOn`, true only while the `meetinghouse` def exists (also `FrontierSystem.Init` line 85) | Deleting the Meeting House switches off the wells, which are kept |
| **Powder House damage goes through the town plan** | `CombatSystem` 116 → `TeamComps.AttackDamage` → `TownPlan.AttackPercent` → `WellSystem.DamagePercent` | Deleting comps or plan silently kills that well |
| **Formations are part of the town plan and are live** | `Formations.Prepare` checks `TownPlan.Active`, not `Counts`. `StreamTrimTests` says "the plan's formations stay" | Keep `Formations`, `plan.styles` and the movement numbers |
| **All building prices go through factions** | `FactionSystem.BuildingCost` holds the free first building and copy prices | **Done (step 0).** It is `Placement.Cost` |
| **The bot still fills the old board in the core game** | `BotController.FillBoard` → `Board.Place` and `BuyTech` → `FuseTokens` have no gate | Soldiers are unaffected, but the bot's board feeds the comps' "Tokens" parts. Bots can reach focus bonuses that a human cannot |
| **LAN matches have the Sheriff's Hand on** | `LanGame.SessionFor` passed `hand: true, openCalls: true` always | **Done.** Lane 8 took both out of LAN; the Hand is deleted (group C) |
| **An old hint can show in the core game** | `EconSystem.HintLine`: from 3:00, an empty board gives "put tokens on the board"; a human's core board is always empty | Goes with the board |
| **End screen row "Soldiers first marched" cannot fill** | `MatchStats.Soldiers` counts by `SlotUnitId`, which the core never sets. `EmptyWaves` also rises every tick | Rewrite both with the board. The "No soldiers are marching" prompt reads them |

**`Stream.On` always true: init order.** Solved: in a core match `CampaignMatchHook.Init` (free buildings) runs after `Stream.Init`. Everything `CreateState` calls before `Stream.Init` still sees `Stream.On(s)` as false, and has to ask `Stream.On(setup)`.

### 2. Groups

#### A. Other house rules and the picker
- **Done on 24 December.** Nothing chooses rules any more. `Stream.On` is false only in the lessons (until group J) and in a test's match with `MatchSetup.OldGame`. Corrections to the list below:
  - The menu's picker, `SkirmishSetup.CoreFirst` and `core.txt` were gone already, and no campaign battle named a rule any more.
  - Saves have version 3. One of version 2 is the core game when its `houseRules` line names `stream`, and the old game when not.
  - Not in the list and gone too: the WANTED bill over a hero, the sacks and marks on the minimap, the free upgrade on the buttons, the night sky, `MatchWiring.HouseRules`, `BAL_RULES` of the balance runs.
  - `FlowField.GetHaulPoint` and `GatherSystem.WalkTo` to a spot on the ground came with the gold sacks and stay: tree felling uses them.
  - The names `HouseRules*` stay: saves and `defs.json` have them.
  - Tests: far more than the four below. Every match a test makes was the old game unless it named `stream`; now it is the core game unless it says `OldGame = true` (72 files of rules tests, 18 of view tests).
- **Whole (429):** `Sim/HouseRules/GoldRush.cs` 185, `BountyBoard.cs` 125, `Eclipse.cs` 63, `BotHouseRules.cs` 56.
- **Parts:**
  - `HouseRules.cs`: the enum, `Parse/Read/Write/Canonical/Names/Effects`, `Step/EndStep`, and most of `Validate` and `Checksum`.
  - `MainMenu.Skirmish.cs`: `ToggleHouseRule`, most of `RefreshRules` (keep `FogSwitch`), `FightsSwitch`.
  - `HouseRulesHud.cs`: rush, bounty and eclipse labels.
  - `HouseRulesView.cs`: `Mark, DrawSacks, Ring, Sack, SackMesh`.
  - `SkirmishSetup.CoreFirst` and the `core.txt` stamp in `Editor/BuildPlayers.cs`.
- **Data and state:** `houseRules.goldRush`, `bounty`, `eclipse`, `rules`. State: `On, Sacks, Errands, NextSackId, Banked, NextPosting, Marked, MarkTicks, FreeSteps, Claimed, Lit, LitKey`. No commands.
- **Still called by kept code (inline the plain value):**
  - `BountyBoard.Price`: `StreamOrders` 85, `TownTech` 92/111/261/381, `BuildingActions`, `GameCards`. `BountyBoard.Spend`: `TechJobs` 39. `Quarry`: `CombatSystem` 182.
  - `GoldRush.TownGold`: `Gathering`, `EconomySystem`, `CaptureSystem`. `HeroPay`: `HeroSystem`. `Act`: `GatherSystem`. `ErrandOf`: `GatherView`.
  - `Eclipse.RangePercent`: `WeatherSystem` 322. `Atmosphere` line 223 also asks for Eclipse.
- **Do not delete whole:** `HouseRulesHud` creates `HouseRulesView`, which draws the core's relics and adds `HawkView`. It also posts the core's news (`StreamNews`, `BoardPick`).
- **Do not confuse:** the build board's "Bounty Board" perk is separate and stays.
- **Tests:** `HouseRulesTests` goes. Rewrite `HouseRulesViewTest` (12 stream mentions), `TeamSidesTests`, `SkirmishStepsTest`, `CoreHudTest`.
- **Hazard:** campaign battles t06, t10, t17, t30, t32 name these rules.

#### B. Pace
- **Done on 24 December.** One correction to the list below: `PlaceholderModels.Landmarks.cs` is not pace. It holds the capture point and flag models that `OverlayView` draws, so it stays.
- `pace.on` is **false** in the shipped `defs.json`, so this is off in every mode today. Tests switch it on with `TestWorld.PacedDefs`.
- **Whole (1,623):** `Sim/Pace/*` 1,249; `View/Pace/PaceHud.cs` 250, `PlaceholderModels.Pace.cs` 86; `View/Art/PlaceholderModels.Landmarks.cs` 38.
- **Data, state, commands:** `pace` block (87 lines), `MatchState.Pace`, `BuyFood`, `MakeMasterwork`, `SendSiegeTrain`.
- **Must stay:** `PaceSystem.IsOpen` → `Stream.Offered`, used by `MoraleSystem` 476/486/503. Inline it.
- **Other call sites, all inert while off:** `CombatSystem` (8), `MovementSystem` 84, `UnitStats` 10, `Camps` 253/273 (`Posse`), `Signatures` 383, `LanePressure` 44 (`SiegeTrain.Weight`), `BuilderSystem` 40, `PopulationSystem` 70, `Placement` 39, `FactionSystem` 172, `HeroRewards` 45, `BotLevels`, `BotShop`.
- **Tests:** `PaceTests`, `PaceViewTest` go. Rewrite `TestWorld.PacedDefs`, `BalanceHarness`.

#### C. Sheriff's Hand
- **Done on 25 December.** Corrections to the list below:
  - LAN had lost the powers before this step (lane 8), so no match changed.
  - The snapshot reader skips the old `Hand` block, and the save reader the old `hand` line.
  - Gone with it: the WASD setting (no screen offered it, and the letters always pan now), the icons `patch` and `lastround`, the strip in the bottom bar with its styles, `BAL_HAND`. The icon `bugle` stays for "All here", `dynamite` for the shop.
- **Whole (1,489):** `Sim/Hand/*` 720, `View/Hand/*` 769.
- **Data, state, commands:** `hand` block, `MatchState.Hand`, `MatchSetup.Hand`, `SaveFile.Hand`, `UseHand`.
- **Call sites:** `HeroAi` 211, `MovementSystem` 446/483, `CombatSystem` 26, `HeroRewards` 44, `TrainSystem` 352, `BotLevels`, `MatchLog`, `AudioEvents` 401–404, `RtsCamera` 135, `EndScreen` 277, `MatchRunner` 221, `LanGame` 228. No helper is needed by the core.
- **Random draws:** `SheriffsHand` 184 draws from `s.Rng`, but only when the Hand is on (LAN), so skirmish draws do not shift.
- **Tests:** `SheriffsHandTests`, `HandHudTest` go. Rewrite `BalanceHarness`.

#### D. Objectives, big fights, random events
- **Done on 24 December.** Corrections to the list below:
  - `ISqrt` had four users, also `StreamKinds` and `StreamAncients`. It is `Geo.ISqrt` now; `SpawnUnits` is `Spawn` in `BattleMission.cs`.
  - The campaign no longer blocked it: lane 8 left no battle with the goal `rounds`. A battle saved in the old game with `rounds` is still read, so it can start over with today's goal.
  - Not in the list and gone too: the horn `alert.objective`, the Watch card's objective, `MapFeatures.TryPoint`, `BadlandsFamily.IsFamily`, `Minimap.AddMark`, the empty lesson "The big fight". `ObjectiveChoice.cs` had 51 lines.
  - `ObjectiveWon`, `ObjectiveLost` and `PointTaken` stay: capture points and bounties play them.
  - Two cases of `BigFightTests` prove team calls, so they moved to `SupportTests` and go with group E.
- **Whole (2,356):** `Sim/Objectives/*` 1,794, `Sim/Bot/BotFights.cs` 29, `View/UI/ObjectiveHud.cs` 347, `FightCard.cs` 128, `ObjectiveChoice.cs` 58.
- **Data, state, commands:** `objectives.json` (323), `MatchState.Objective`, `MatchSetup.Objective`, `SetObjectiveCommit`.
- **Move first:**

| Helper | Used by | To |
|---|---|---|
| `ObjectiveSystem.ISqrt` | `Stream.Side` 352, `StreamPlaces` 348 | `Geo` |
| `ObjectiveRewards.SpawnUnits` + `Walkable` + offsets | `BattleMissions.Arrive` 242 (campaign troops) | `BattleMission.cs` |
| `ObjectiveSystem.Clear` | `TrainSystem` 239, `MapEventSystem` 450, `NightFreight` 116 | drop the call (always true) |

- **Blocked by the campaign:** 8 battles have goal `rounds` (t03, t04, t12, t15, t18, t24, t26, t29). Three more name an objective (t16, t21, t25).
- **Random draws:** objectives use their own generator, so `s.Rng` does not shift.
- **Tests:** `ObjectiveTests`, `ObjectiveMeasureTests`, `BigFightTests`, `BigFightMeasureTests`, `ObjectiveViewTest`, `BigFightViewTest` go. Rewrite `CampaignBattleTests`.

#### E. Team calls and team comp
- **Calls, whole (430):** `Sim/Support/TeamCalls.cs` 193, `View/UI/TeamCalls.cs` 237.
  - Move `TeamCalls.BossCamp` (`HeroAi.IsBossAt` 817) to `Camps`.
  - Keep `PlayHints.LaneNames` (`StreamStep` 73, `StreamActions` 14, `CompareStrip`). Most of the rest of `PlayHints.cs` is call and comp hints.
  - Drop `OpenCalls`, `SupportSide.Call*`, `SupportHero.Answering`, command `TeamCall`, `BotSupport.Call`.
- **Comp, whole (733):** `Sim/Team/TeamComps.cs` 533, `View/UI/CompPanel.cs` 150, `CompReadout.cs` 50.
  - Move `Draw`, `SlotFor` and `comps[].heroes` (used at `TeamSystem.Init` 136) to a line-up rule.
  - Keep `LanePressure.cs`: `HeroAi.RotateLane` reads it.
  - Other callers: `Abilities` 82/97, `CombatSystem` 47/116/127/307/336, `Camps` 279, `ShopSystem` 978/1006, `BuildPaths` 123, `BotShop` 21, `BotController.ResolveFocus`, `CineDirector` 591, `ShopPanel` 410.
  - Data: the rest of `comps` (133 lines), `TeamState.Comp`, `MatchSetup.Comps`, `MatchRunner.PinComps`.
- **Tests:** `CompTests`, `CompHarnessTests`, `CompPanelTest` go. Rewrite `GlueRoundTests`, `TeamRosterTests`, `HeroScorerTests`, `Invariants`, `StreamTrimTests`, `CineScenesTest`. `TestWorld.NewMatch` pins `TeamComps.Classic`, so every test using it changes.

#### F. Town plan and bonds
- **Whole (875):** `Sim/Plan/PlanLog.cs` 67, `Sim/Bot/BotTownPlan.cs` 110, `Sim/Team/Bonds.cs` 72, `View/UI/TownPlanLines.cs` 358, `TownPlanPanel.cs` 268. Also `HudTownPlan.uss` (159) and its line in `Hud.uxml`.
- **Split:**
  - `TownPlan.cs` (484, ≈420 go): keep `Active`, `Entry`, `Style`.
  - `PlanDefs.cs`: keep `PlanStyle` and the movement numbers.
  - `PlanState`: keep `Places, Leader, Pace, Advancing, Members`.
- **Keep:** `Formations.cs` (`MovementSystem` 24/182/502/503), `HeroAi.WaitsForWave` 343. `plan.minBonded` is 0, so its `Bonds.IsBonded` call can go.
- **Rewire:** call `WellSystem.DamagePercent` straight from combat. Drop `Soften`, `Haste`, `HeroPercent`, `RegenPercent`, `TeamPercent`; plan likes no longer count in the core.
- **Bond asks:** `MoraleSystem.FindNeed/BondOnBoard/BondUnit` and `HeroNeeds` 298 lose their Bond branch.
- **Tests:** `TownPlanTests` (keep the formation cases), `LoopTownMeasureTests`, `BondTests`, `TownPlanPanelTest` go. Rewrite `StreamCutsTests`, `StreamTrimTests`, `WellTests`, `HudLayoutTest`, `ViewHuntTest`, `PanelShotsTest`.

#### G. Faction deeds
- **Done on 25 December.** Corrections to the list below:
  - `BuildingCost` had moved already (step 0).
  - The hazard had already happened: since the campaign plays the core game, its towns wore the Compact's boards and the final battle called every nation "Volunteers". Both are repaired: `MatchSession.Factions` is only the nation whose look a town wears, `FactionLook.Nations` hands it to the view, and `BattleSetup.ToSession` fills it for every campaign battle. It is still the save's `factions` line.
  - Not in the list and gone too: the models of the four nations' own buildings, their four motifs (nothing played them), the faction chips of the setup, `FactionCatalog` with its text in `frontend.json`, `SkirmishSetup.PlayerFaction`/`RivalFaction`, the two faction places in the LAN line (the version sent carries a mark of the rules data, so no older build can join), `CineText.SideName`.
- **Whole (902):** `Sim/Faction/*` 803, `View/Menu/FactionPicker.cs` 99.
- **Move:** `FactionSystem.BuildingCost` (13 calling files, including `Match.Place`, `Placement`, `Stream`, `StreamStep`, `Demolition`, `BuildBar`, `GameCards`) to a price helper.
- **Data and state:** `factions.json` (109), `MatchState.Faction`, `MatchSetup.Factions`.
- **Kept, "factions as looks":** `FactionArt`, `FactionLook`, `Banners`.
- **Hazard:** campaign battles take their town look from `FactionSystem.Id` (`MatchWiring.Hook`). In the core that returns null and `Banners.ForMatch(null)` is empty, so campaign towns lose their nation's look. Pass the look separately.
- `SiegeHud` 146 reads `FactionSystem.Def`. The campaign has its own `FactionDef` and `FactionState`; those stay.
- **Tests:** `FactionTests` goes. Rewrite `StreamTests`, `StreamTrimTests`, `FinalBattleBatch`.

#### H. Old research list
- **No whole files.** Parts ≈300 lines:
  - `TownTech`: `ResearchList, ResearchCount, Done, ResearchIndex, ResearchPercent, ResearchPrice, CheckResearch, HasLaneTower, Researching, ResearchSoldBy, RebuildEffective`.
  - `TechJobs.StartResearch/FinishResearch`; `TechSystem.ValidateResearch`; `BotController.BuyFocusTech`; `BuildingActions.Research`; `GameCards.ForResearch`.
- **Keep:** levels, hall tiers, tower upgrades (watchtower upgrades are kept), `UnitDefOf` as a plain lookup. `StreamUpgrades` (the University) is separate.
- **Data, state, command:** `tech.research`, `TechPlayer.Done/Effective`, `StartResearch`, `TechJob.Research`.
- **Callers to edit:** `WaveSystem.Field` 128/135, `TownTech.MaxHpWith`, `Demolition` 165/204, `Snapshot` 137.
- **Tests:** `TechResearchTests` goes. Rewrite `BotTechTests`, `TowerUpgradeTests`, `TechLevelTests`, `BuySectionTest`.

#### I. Waves, board, tokens, star fusion, wave timer
- **Whole (1,704):** `Sim/War/Board.cs` 312, `Sim/Tech/Fusion.cs` 165, `View/UI/BoardPanel.cs` 964, `WaveTimer.cs` 181, `StarBadges.cs` 82.
- **Split `WaveSystem.cs` (234, ≈125 go):** `SpawnWave, IsAlive, UnlockerDamagePercent`. `SpawnTile`, `LaneStart` and `Facing` stay while old `Bargains` lives.
- **Keep:** `rules.boardRows/boardCols`, `Unit.Slot`, `Unit.Star`. `Stream.Field` packs row and trail into `Slot`; `Defence.SpotIndex` uses it for guard spots; camp monsters use `Slot` for their camp.
- **Star percent:** core elites use star 2 → `Fusion.StarPercent`. The commit note on bonds says the owner cut elites, but `Stream.Field` still makes them here. Settle that first.
- **State:** `BoardSlots, SlotActive, SlotUnitId, WaveCountdown, TokensSeen, HeldBack, Enlisted`; `TechPlayer.Stars, Forge*`. **Commands:** `SetBoardSlot, MoveBoardToken, FuseTokens, HireHands`.
- **Data:** `traits`, `waveIntervalTicks`, `tokensPerMilitaryBuilding`, `autoEnlistMinWorkers`, `starPercent`, `fuse*`, `levelTokens`.
- **Callers to edit:**
  - Sim: `BotController` 244/500–548, `BotEcon` 45, `EconSystem` hire and hint, `TownForeman.MergeSlot`, `Seats` 120–135, `Lattice.WaveFighter`, `MatchStats`, `MatchLog` 219/524, `Snapshot` 264/464–476.
  - View: `Foreman`, `MarkNeeds`, `MatchNews.Trails`, `MatchScreen`, `RosterStrip`, `EndScreen`, `AudioEvents` 313, `HudController` 274.
- **Scene hazard:** `Assets/Scenes/Match.unity` holds `WaveTimer` and `BoardPanel`. Remove them there and in `Editor/MatchSceneBuilder.cs` 128–129, or the scene has missing scripts.
- **Tests:** `BoardTests`, `AutoEnlistTests`, `WaveTests`, `TraitBalanceReport`, `FusionTests`, `BoardFusionTest` go. Rewrite `LaneRouteTests`, `LaneIdTests`, `MatchCoreTests`, `ForemanTests`, `Invariants`, `MatchSceneSmokeTest`, `LossFeedbackTests`.

#### J. Old lessons
- **Whole (1,243):** `Sim/Training/TrainingSystem.cs` 647, `View/Training/TrainingOverlay.cs` 313, `TrainingMarks.cs` 145, `TrainingHud.cs` 117, `TrainingLoader.cs` 21.
- **Keep or move:**
  - `TrainingTerm` (in `TrainingDefs.cs`): the campaign's training chapters parse with it.
  - `TrainingProgress.cs`: `CampaignScreen.Lesson` 51/332, `CampaignScreen.Notes` 32/33.
  - `TrainingOverlay.Speaker`: `GuideHud`.
  - `MainMenu.Training.cs`: `StartGuided`, the new tutorial.
- **Blocked by the campaign:** a training chapter's battle is the hidden lesson `harbour` in `training.json` (`CampaignLesson.Field` → `CampaignBattle.StartLesson`). It has soldiers, waves and no core setup. Replace it first.
- **Data and state:** `training.json` (248), `MatchState.Training`, `MatchSetup.Training`.
- **Tests:** `TrainingTests`, `TrainingPlayTest`, `TrainingViewTest` go. Rewrite `CampaignLessonTests`, `MenuFlowTest`, `ViewHuntTest`.

#### K. Old buildings, support plans, Meeting House
- **Whole (422):** `Sim/Bot/BotSupport.cs` 272, `View/UI/BoonActions.cs` 150.
- **Split `SupportSystem.cs` (634, ≈280 go).**
  - Goes: boons, perks, `Respawn, Train, BankStep, FieldRegenPercent`, level cache.
  - Stays: `Of, GritOn, GritMax, HasGrit, SpendGrit, Grit`, `HeroDef` and `GallopPercent` (the Livery's horse). The stats spec replaces grit with mana, so agree this with that lane.
- **Split `SupportCard.cs`:** keep the well text.
- **Defs:** sawmill 43, goldmine 35, docsoffice, chapel, trainingyard, stagecoach, telegraph, bank (28 each); `support.house`, `support.boons`. Command `PickBoon`.
- **Not deletable yet: the models.** Core buildings borrow them through `look`:

| Model | Used as |
|---|---|
| chapel, telegraph | one soldier-building kind each |
| stagecoach | two soldier-building kinds |
| meetinghouse | one kind and the Monastery |
| docsoffice | Magic Workshop |
| bank | `Bank(jail: true)` draws the Jail |

  Only the `Sawmill`, `GoldMine` and `TrainingYard` models are unused by the core. The menu town (`MenuShot.Town.cs`) also shows docsoffice, bank, chapel, telegraph. The same ids are used as icons in `EconActions` and `ShelfStrip`.
- **Other references:** `siege.city.buildings` (goldmine, sawmill, docsoffice, trainingyard, bank), the Saints' `siege` entry (docsoffice), `gather.replaces`, `hud.levelHelpBuilding`, `cine.keyBuildings`, `sight.json`, `frontier.storm.fireproof`.
- **Bot change:** `BotSupport.HouseSupport` still runs in core Badlands matches. It searches for a Meeting House site that is always refused, and may place an early Marketplace. Removing it changes bot play.
- **Farm, Windmill, Generator stay.**
- **Tests:** `SupportTests`, `SupportMeasureTests`, `MeetingHouseTests`, `MeetingHouseMeasureTests`, `SupportViewTest` go. Keep the grit cases. Rewrite `DefsTests`, `EconomyTests`, `ModifierTests`, `BuildingGalleryTest`, `HudLayoutTest`.

#### L. The bot's old build orders
- **Whole (36):** `Sim/Bot/BotBuildOrders.cs`. Keep the ids `Farm` and `House` (`BotController` 359, `BotGathering` 42).
- **In `BotController` (≈230):** `AnswerAsks, AnswerBondAsks, FillBoard, EmptySlot, BuyFocusTech, FocusReserve, FoodBuildingsStaffed`, the old half of `ResolveFocus`. `FocusNearest` (48 lines) can never run today: its call needs the map to be Badlands and not Badlands.
- **Random draws:** the constructor draws `OrderIndex`, then `Walls.Roll`, then `pickRoll`. Dropping the first draw changes when bots build walls. Keep a throwaway draw or re-record.
- **Tests:** rewrite `BotTests`. Its 9637 pin retires in step 2.

#### M. Further old-only code

| Code | Lines | State | Advice |
|---|---|---|---|
| `Sim/Peoples/SupplyLine.cs`, `Sim/Bot/BotPeoples.cs` | 664 | Freight Depot is not offered in the core, so it never starts | Delete after moving `PointAlong`, `OnLane`, `LaneLength` (used by freight, Wheel, `Lattice`, `FrontierView`, `AudioEvents`) |
| Other old peoples (`Sim/Peoples`, `View/Peoples`, `PeoplesHud`, `PeoplesView`) | 3,997 + 2,897 | Not gated: they start when that race is picked | **Do not delete yet.** The races design says to reuse them. The new `Stream*` race files I opened are stubs |
| Night Freight, Wheel | 551 + HUD and view parts | Start by map, not gated | Undecided by the owner. Campaign t01, t17, t24 (freight) and t10 (Wheel) use those maps |
| Storm answers | 252 | Off when `Stream.On` | **Keep:** the owner wants them in the final battle, where the gate would switch them off |
| `BotFrontier.FrontierBuild`, `Wells` | ≈70 | Never called in the core | Delete |
| `CaptureSystem`, `TargetBar` | 55 + 192 | Badlands-family maps have no capture points | Keep while campaign t09 (goal "points", ThreeLanes) exists |

### 3. Kept things that live inside doomed files

| Kept by the owner | Lives in |
|---|---|
| Wells | `SupportSystem.HouseOn`, `TownPlan.AttackPercent`, `SupportCard` |
| Watchtower upgrades | `TownTech`, `TechJobs` |
| Hero paths | `Signatures` 383 and `BuildPaths` 123 call pace and comps |
| Economy catch-up | `EconSystem` stays; only `HireHands` and the board hint go |
| Factions as looks | **Done.** `FactionLook.Nations`, from `MatchSession.Factions` |
| Campaign troops | `BattleMission.cs` (moved out of group D) |
| Final battle | storm answers; old buildings in `siege` |
| Relics, hawks | `HouseRulesHud` / `HouseRulesView`; since group A they hold nothing else |

**Morale conflicts:** the 23 December table says keep. A later code comment and commit quote the owner: "cut morale altogether". `MoraleSystem` still supplies temperaments, chat and hero requests, so do not delete the file.

### 4. For the campaign lane now

1. **Free buildings send no soldiers.** Fixed: `CampaignMatchHook.PlaceFree` and `SiegeTowns.Place` call `Stream.Placed`.
2. **`wavePercent` bonuses do nothing.** Fixed: the town's first soldiers get them (`stream.firstSoldiers`).
3. **Crash risk on lane-less maps.** `BuildBoard.Stampede` line 472 reads `s.Map.Lanes[lane]`, but OneLane and ThreeLanes have none (t19, t09).
4. **Goal names must stay readable.** `BattleMission.Parse` throws on an unknown goal, and campaign loading then fails for the **whole campaign**. No battle uses `rounds` any more, but old battle saves say it: `GoalOf` keeps the word.

### 5. Hazards for every group

- **Match saves** store fields and enums by name, so removed fields are skipped with a note. These are stored as plain numbers and must not be renumbered: `Support.Boons`, `Support.Call`, `PeoplesState.Kind`, `MoraleHero.AskKeys` (packs `AskKind`; `Bond` is last, so it can go).
- **Orders carry raw list positions** (`PlaceBuilding Def=12`). Removing a building shifts them: queued orders in an old save can name another building, and old replays stop matching.
- **`Snapshot.cs`** names doomed fields in `Repair` and `CheckAll`; edit it with each group.
- **Campaign save:** `battleTwist` needs at least 6 parts. Keep the objective and house-rule slots, even if empty.
- **LAN:** `LanSetup` is read by position (6–7 banners, 8 fog; house rules, big fights and factions are out of it), and the map travels as a number. Joining checks `Application.version` and a mark of the rules data.
- **Checksums:** `Match.Checksum` adds the board fields, and `TechSystem` adds stars and research, in every match. Building list positions are also summed. Core checksums change even when play does not, so compare end tick and winner as well.
- **Tests:** search for `OldGame = true` and `oldGame: true`. Those tests go with their group, or move to the core game when they prove something it still has. `GoldenChecksumTests` and the 9637 pin are of the old game and go with the last of it.

### 6. Safe order

| # | Step | Why here |
|---|---|---|
| 0 | **Done.** Move the helpers above, no behaviour change | Every later step becomes a plain delete; the current pins can prove it |
| 1 | B Pace | Already off everywhere |
| 2 | **Done.** A House rules and picker | Few links, after campaign battles drop them |
| 3 | **Done.** C Sheriff's Hand | No helper needed; only LAN changes |
| 4 | D Objectives | Needs the 11 campaign battles rewritten |
| 5 | E Calls, then comps | Comps read tokens and research, so before H and I. Needs the line-up rule |
| 6 | **Done.** G Factions | After `BuildingCost` has moved |
| 7 | F Town plan and bonds | Reads tokens and boons; keep formations |
| 8 | J Old lessons | Writes to the board and fusion, so before I. Needs the `harbour` battle replaced |
| 9 | H Research | Its readers are gone |
| 10 | I Waves and board | Most linked; by now few readers remain |
| 11 | K Support and old buildings | Needs wells re-gated, `siege` data changed, looks kept |
| 12 | L Bot orders | `OrderIndex` feeds support plans until K is gone |
| later | M | Owner decisions, and the new races |

Steps 5, 10, 11 and 12 change how bots or heroes play, so re-record pins there on purpose.

Where step 0 put the helpers:

| Was | Is |
|---|---|
| `ObjectiveSystem.ISqrt` | `Geo.ISqrt` |
| `ObjectiveRewards.SpawnUnits` | `BattleMissions.Spawn` |
| `WaveSystem.Field`, `FreeTileNear`, `Scale`, `Claimed`, `UnlockerDamagePercent` | `Soldiers.cs` |
| `FactionSystem.BuildingCost` | `Placement.Cost` |
| `SupplyLine.PointAlong`, `OnLane`, `LaneLength` | `Lanes.PointAlong`, `OnLane`, `Length` |
| `PlayHints.LaneNames` | `Lanes.Names` |
| `TeamCalls.BossCamp` | `Camps.BossCamp`, which was there already |
| the squads in `TeamComps` | `Stream.Squad` |
| `TrainingOverlay.Speaker`, `TrainingTerm` | `GuideHud.Speaker`, `TrainingTerm.cs` |

Left to their groups: the calls of `ObjectiveSystem.Clear` (D), `WellSystem.DamagePercent` straight from combat (F), `Fusion.StarPercent` (I), the split of `SupportSystem` (K), the ids `Farm` and `House` (L).

### 7. Size

| | Lines |
|---|---|
| Whole Sim and View files, groups A–L | **12,242** (≈100 of these move) |
| Parts of other files | ≈2,000 (estimate) |
| `objectives.json`, `training.json`, `factions.json`, `HudTownPlan.uss` | 839 |
| Whole test files | ≈6,600 Sim, ≈1,800 View |
| Later, if decided: Supply Line, freight and Wheel | 1,215 |
| Later, once the new races work: old peoples | 6,894 |

### 8. Not verified

- No match was run. The live comp bonuses, the bot's board filling, the LAN powers and the crash risk come from reading the code.
- Doomed USS rules in shared style sheets were not mapped.
- Test lists come from keyword counts; I opened only a few of those files.

### 9. Questions for the owner

1. Which heroes make up a squad once comps go?
2. Night Freight and the Wheel: keep or cut?
3. Morale: is "cut altogether" (24 December) the final word?
4. Elites: cut or keep?
