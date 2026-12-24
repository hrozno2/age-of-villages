# Build plan: stages 1 and 2 of "more fun"

Spec: `docs/superpowers/specs/2026-12-20-more-fun-plan.md` (approved by the owner 2026-12-20). Two lanes, one folder each.

**Lane 1 was cut on 24 December 2026;** its code is deleted, except the team calls without a Telegraph Office (point 5).

## Rules for both lanes

- The player never commands a hero directly. Everything added replaces, folds or removes something on screen.
- Deterministic rules in `Assets/Game/Sim`, plain C#, integers only; every number lives in the JSON data, none in code.
- New state goes in the save (`Snapshot`), the checksum (silent when the feature is not in play) and the match log.
- New player actions are ordinary commands, so saves, replays and LAN carry them.
- With the feature off, a match plays exactly as before: `BotTests.ATeamOfOneOnThreeLanesStillEndsAt9637` must hold, and no
  checksum of an existing test changes unless the test turns the feature on.
- No text under 13 px; nothing covers the fight; works at 1366x768 and 1920x1080. Original Western style; no downloaded assets.
- Never add child elements to a UI Toolkit Button or Label that shows text. `WaitForEndOfFrame` hangs in batch mode.
- Heavy work only through `bash Tools/sim-test.sh --filter "A|B"`, `bash Tools/view-compile.sh`,
  `bash Tools/unity-test.sh <name> "<Test>" [seconds]`. They queue, and Unity runs wait while the owner plays. Never call
  dotnet or Unity directly, never in parallel.

## Lane 1: the next fight matters (branch feature/fun-1-big-fights)

1. Skirmish matches get contested events by default. `ObjectiveChoice` defaults to off and no menu sets it; make "on" the
   default, with a clear Off in the skirmish setup next to the house rules. The tutorial and campaign battles stay as they are.
   Check that every skirmish map can hold each event (sites on open ground, reachable from both towns); an event that does not
   fit a map is left out of that map's draw in data.
2. Timing: first fight starts about 3:00, then about every 3:00, data only. Rewards must stay worth a fight and not decide the
   match alone: first one small, growing. The random small events must not land on top of a big one.
3. One line at the top centre, always there: what is next, where, countdown; during the fight who holds it; after it who won
   and what they got. It replaces the separate objective readout. A click moves the camera there. The minimap marks the place.
4. The question, 30 s before: a small card, "Ride for it" or "Hold the lanes", two keys, default stated and taken when it
   runs out. It uses the existing `SetObjectiveCommit`. It says in a few words what riding costs (which lanes go thin).
5. Team calls work from the first minute in skirmish. The Telegraph Office (and the Telegraph Desk boon) shortens their
   cooldown instead of unlocking them. The bot gets the same right.

Done when: rules tests cover default on/off, timing, no overlap, both sides' choice, calls without an office; a bot match on
every skirmish map sees at least 3 big fights in 12 minutes with no event stuck or unreachable; win rate by seat within noise on a
batch of 40 or more; Unity tests show line and card at both sizes.

## Lane 2: the Sheriff's Hand (branch feature/fun-2-sheriffs-hand)

Four powers on Q, W, E, R, aimed with the mouse, in a slim bar that is part of the existing bottom bar.

| Key | Power | Effect | Paid with |
|---|---|---|---|
| Q | Patch Up | heals your heroes in a small circle | food |
| W | Dynamite Drop | lands 1.5 s later; both sides see the mark; hurts enemy heroes and fighters, not buildings | wood |
| E | Bugle | your heroes near the mark ride to it for 8 s | nothing, cooldown only |
| R | Last Round | a dead hero of yours gets up at your Town Hall at once; price grows with what it owns; its next wait is longer | gold |

1. Press to aim (circle on the ground, range and price shown), click to use, right click or Escape to drop it. R on the
   replay card moves to another key; the build bar's number keys do not change. Buttons work without the keys.
2. Only on ground your side can see. Powers are refused, with the reason in words, when out of reach, on cooldown, not affordable.
3. The bot uses all four, with its level deciding how well: easy rarely, regular sensibly, hard well. It never dodges
   perfectly; heroes step out of a Dynamite mark only sometimes, by their own temper.
4. Each use is seen and heard: mark, fall, blast, dust; healing light; bugle ring; the hero rising. Use the game's own sounds.
5. First prices and cooldowns are data and a starting point: a save or a kill a few times a match, never a stream.

Done when: rules tests cover each power, refusals, save and replay, LAN order; bot against bot with the powers on both sides stays
within noise by seat on 40 or more matches and the median length moves by under 15%; Unity tests show bar and aiming at both sizes.

## Afterwards

Merge lane 1, then lane 2, each with the full rules tests and a Unity check. Then the owner plays before stage 3.
