# From two sides to two to four seats with teams: plan

Written 2026-12-20 from a planning agent's read of the code. Line numbers are grep results from that day and have
not been checked one by one. Paths are under `Assets/Game/`. This serves items 1, 2 and 4 of the last section of
`2026-12-17-full-game-roadmap.md`.

## Three findings that shape the plan

1. Hostility is mostly "not mine", not "the other one". The rules have about 35 `1 - owner` sites but about 170
   `Owner != x.Owner` comparisons in 53 files. Those already work for free-for-all and are wrong only for allies,
   so most of the work is one substitution: `Sides.Hostile(a, b)`.
2. High noon has no duel in the rules. It is a global escalation (`LaneSystem.HighNoonSteps`) and does not care
   how many sides there are. The duel is only a scene in `View/Cine/CineDirector.cs`; pairing is a view decision.
3. The lane model is the real two-side assumption. `LaneDef` is "player 0's hall to player 1's" (`MapDef.cs:31`),
   `HeroRoute.cs:84` walks it backwards for owner 1, `Lanes.OfSlot` divides board columns by the lane count, and
   `FlowField.cs:100,349` keys by `player * LanesPerPlayer + lane`.

## Where two sides are assumed (M mechanical, D needs a decision)

| Subsystem | Where | Rating |
|---|---|---|
| Match creation | `Sim/Core/Match.cs:8,191-288` (`const PlayerCount = 2`) | M: take from `map.TownHalls.Length` |
| Checksum | `Sim/Core/Match.cs:373,378` | M: new state hashed only when seats > 2 or teams set |
| Winner | `Sim/Core/MatchState.cs:7`, `Sim/War/VictorySystem.cs:14-22` | D |
| Winner readers | `BattleSetup.cs:92`, `AudioEvents.cs:318`, `CineDirector.cs:344-347`, `EndScreen.cs:312,338`, `MatchSession.cs:237,333,358` | M via `Sides.Won(s, player)` |
| Wave target | `MovementSystem.cs:43`, `Targets.cs:9`, `Lanes.cs:30-43` | D |
| Lanes and routes | `MapDef.cs:17-35`, `HeroRoute.cs:84`, `Lanes.cs:17-22`, `FlowField.cs:96-110,347-354`, `WaveSystem.cs:44-49` | D: lane graph |
| Tower bounty | `CombatSystem.cs:341-344` | D |
| Combat targeting | `CombatSystem.cs:170,209,284,306`, `Defence.cs:48`, `CaptureSystem.cs:40-41`, `Abilities.cs`, `KillCredit.cs`, `Bonds.cs` | M: `Sides.Hostile` |
| Hero AI | `HeroAi.cs:326,446,731,772`, `HeroRewards.cs:68`, `LanePressure.cs:24,28`, `TeamCalls.cs:146`, `TeamComps.cs:463` | M for hostility, D for "which enemy" |
| Camps, boss buff | `Camps.cs:74-76,239-261,295,394`, `LaneSystem.cs:14`, `TrainSystem.cs:221` | M to resize, D for ties |
| Objectives, events | `ObjectiveState.cs:120-124`, `ObjectiveRounds.cs:130-341`, `ObjectiveSystem.cs:349`, `RandomEvents.cs:179,225,240,327` | D: off on multi-base maps at first |
| Catch-up, hints | `EconSystem.cs:56,63,139-149`, `PlayHints.cs:52,93,191` (already gated on two players) | leave off above two |
| Morale, chat | `MoraleSystem.cs:311-348`, `ChatVoice.cs:74-75` | M |
| Gathering, wagons | `Gathering.cs:167,340`, `GatherSystem.cs:61`, `BotGathering.cs:167`, `GatherState.cs:35`, `SupplyWagons.cs:282,306`, `ShopSystem.cs:269` | M |
| Forts, placement | `FortSystem.cs:317,343`, `BotWalls.cs:240` | M |
| Bots | `MatchSession.cs:61-72,95-120`, `BotController.cs:675-780` | D |
| Saves | `MatchSession.cs:181,228,324,360`, `Snapshot.cs:92-93,116-117,370,1323` | M with care |
| Campaign | `BattleSetup.cs:77,92`, `CampaignBattle.cs:79-82` | stays two-sided |
| Map generation | `MapGenerator.cs`, `BadlandsFamily.cs`, `MapCanvas.cs`, `MapCheck.cs` | D: new generators, old ones untouched |
| Lockstep, lobby | `Lockstep.cs:140,147-155`, `LanGame.cs:22-37,270-277`, `MainMenu.Lan.cs:134` | D |
| View, "them" | `1 - me` in CompareStrip, AdvancedStats, EnemyRoster, ObjectiveHud, ScoreHeader, Scoreboard, CompPanel, LossFeedback, Minimap, OverlayView, CineDirector, CineMoments, MatchEvents, MatchWiring, FactionPicker | D per panel: a "focus enemy" |
| View, colours | `Palette.cs:132-177`, `UnitView.cs:84`, `PlaceholderModels.cs:190-192`, `Minimap.cs:29`, `MapView.cs:172`, `OverlayView.cs:246`, `BuildingViews.cs:195,204`, `MatchAudio.cs:117` | M: four seat colours |

## Decisions (recommended; the owner has not confirmed them)

- Wave targets: lanes decide. A lane is an edge between two seats (`LaneDef.A`, `LaneDef.B`); a unit on it attacks
  the far seat. If the far seat is an ally or is out, that lane's board columns feed the player's next live enemy
  lane (lowest index). Without lanes: nearest living hostile hall, ties to the lowest seat.
- Win: last team standing. A seat is out when its hall is at 0 or it resigned (derived, not stored). All remaining
  teams out on one tick is a draw. At Sundown the team with the most summed structure health wins; a tie is a draw.
- `Winner` enum: keep today's values, append `Player2, Player3` after `Draw`, read it as a team.
- Elimination: the seat's units die, its towers fall, its hall stays at 0. Tower bounty goes to the killing blow's owner.
- New maps: triangle has three edge lanes (two per seat), boss in the centre. Square has four edges and two
  diagonals (three per seat, like Badlands). In 2v2 allies sit side by side; the lane to an ally folds into the others.
- High noon duel scene: the local seat's top hero against the top hero of the strongest enemy team.
- Allies: no friendly fire, shared win; separate gold, builders and boards. Boss buff and camp credit go to the
  nearest hero's seat only.
- Bots: one per seat with nobody on it, today's logic against a "focus enemy" (the hostile seat with the least
  structure health, chosen at each think, ties to the lowest seat).
- Lockstep and lobby: a seat with no live machine is bot-run; the lobby is one row per town (person or bot, team,
  flag, people). Sharing a town stays allowed. `LanSetup.Write` gets a version prefix and per-seat lists.

## Stages (each ends green with the pinned match unchanged)

| # | Stage | New tests | Risk | Size |
|---|---|---|---|---|
| 0 | Golden net: `Sim.Tests/GoldenChecksumTests.cs`, bot against bot on all seven layouts, checksums at ticks 600, 3000, 9000 recorded from today's code | `EveryTwoSideLayoutKeepsItsChecksum` | none | S |
| 1 | `Sim/Core/Sides.cs`: `Count`, `TeamOf`, `Hostile`, `Rival`, `Enemies`, `Alive`, `Won`; swap the `1 - x` sites and Winner readers | `SidesTests` | low | M |
| 2 | Replace hostile compares with `Sides.Hostile` (still two seats) | `AlliesTests.ATowerDoesNotShootAnAllysCreep` | medium, wide | L |
| 3 | N seats in state: `MatchSetup.Teams`, player count from the map, `[2]` arrays, victory, elimination, a bot per seat, save header | `NSeatTests` (last team standing, sundown, old save loads, three-seat save round trip) | high | L |
| 4 | Lane graph, then `MapLayout.Triangle` and `Square` | `MultiBaseMapTests`, `LaneGraphTests` | high | L |
| 5 | Bots and hero AI against several enemies | `MultiBotTests` | medium | M |
| 6 | View: four colours, facing, focus-enemy HUD, minimap, end screen, seat picker | `MultiBaseSmokeTest` | medium | L |
| 7 | Lockstep seats and lobby | `FourMachinesFourSeatsStayInStep`, `ASeatLeftEmptyGoesToItsBot` | medium | M |
| 8 | Duel pairing, objectives on new maps, balance batches | by batch | low | M |

First playtest against bots after stage 6; LAN with a town each after stage 7.

## What can run in parallel

- Stage 0 alone, then stage 1 alone.
- Stage 2 by folder: `Sim/War` + `Sim/Lanes`; `Sim/Hero` + `Sim/Team` + `Sim/Support`; `Sim/Town` + `Sim/Gather` +
  `Sim/Shop` + `Sim/Tech` + `Sim/Plan`; `Sim/Bot` + `Sim/Morale` + `Sim/Faction` + `Sim/Econ`.
- The map generator half of stage 4 (`Sim/Map/MultiBase.cs`) alongside stages 2 and 3.
- After stage 3: stages 5, 6 and 7 touch different folders.
- Not together: stage 3 and the lane-graph half of stage 4 (both touch `Match.cs`, `FlowField.cs`, `Lanes.cs`).
