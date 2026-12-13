# Later — the parking list

Two rules (owner, 2026-12-13), to keep the game feasible:

1. **Park it.** A new idea goes on this list, not into the round being built. Nothing is added to a round
   once it has started.
2. **Play before adding.** No new system starts until the owner has played the previous round and bot
   matches on the Badlands map end with a winner.

The destination is `specs/2026-12-13-builder-behind-the-team-master-design.md`. The first cut builds only:
the shared shapes (round 0), then the Badlands map with the ending rule, the team of five heroes, and town
tech with star fusion and research.

## Next, in this order (already designed in the master design)
0. Badlands camps and the Thunderbird boss (§4), and the Outlaw as a true jungler. Left out of the first cut
   (designer's call, 2026-12-13) because neutral units touch every system; until then the Outlaw roams between lanes.
1. The Hero Shop: recipes, queue, shelf, wish lists, serving order (§9).
2. Gathering from the map: resource points, camps, haulers, Depot, raids (§7).
3. Support buildings and team calls: Doc's Office, Training Yard, Stagecoach Station, Telegraph Office, Bank (§8, §5).
4. Personalities, morale, praise and flame, scripted chat with slots and conditions (§10).
5. The bot builder plays every system; tuning to 20–30 minute matches (§11).

## Parked ideas (not designed in detail, or deliberately left out)
- A small local language model that rephrases a picked chat line in character, with the scripted line as the fallback.
- Free western art in place of the placeholder models (candidates: the itch.io "Low Poly Wild West" pack,
  the OpenGameArt western props pack, KayKit and Quaternius characters). Licences to be confirmed and the
  downloads approved by the owner first.
- Barracks and super creeps; the payroll stagecoach; shrines; the Lookout post.
- More heroes than five, and drawing the team at random from a larger roster.
- Walls, gates, traps, defence doctrines, tower ammunition (older base-defence design).
- Shop-keeping: price-setting, haggling, goodwill, credit, item quality, wear and repair, the peddler.
- Water and irrigation; hall abilities (bell, volley); districts, roads and the layout overlay.
- Hero mana ("grit").
- Several builders per side, and multiplayer.

## Playtest notes, 2026-12-13 (owner played the first cut; notes only, nothing changed)

Owner's verdict on the screen: "this visually is incoherent." From the owner's screenshot (top left of the HUD,
hero panel, roster column, Town Hall card open):

- **Panels overlap.** The roster column of five hero tiles sits on top of the building info card: it covers the
  card's right half, hiding the values for Health, Workers, Housing and Power and the end of the subtitle line.
  The info card itself starts under the hero panel and runs beneath the roster.
- **Three different panel looks in one corner.** The hero panel is dark wood with gold text; the roster tiles are
  dark, semi-transparent and flat; the info card is pale, translucent and washed out. They do not read as one HUD.
- **Text is clipped or collides.** "Lv 2" runs off the selected roster tile; "Waiting for the creeps" is cut at the
  tile edge; lane name and gold touch with no gap ("Main street320 gold"); the Buy row "Become a Town — 200 wood,
  250 go…" is cut off; a red "Busy: …" note overlaps the row's right edge.
- **Buy section is hard to read.** Disabled rows are pale grey on a pale card; the progress line ("Becoming a
  Town — 28%") repeats the row beneath it; "Reinforced lane towers" is listed although it needs Town.
- **No layout plan for the left side.** Hero panel, roster, info card and Buy section all want the same corner.
  Needs one decision: where each lives, what collapses when another opens, and a single panel style
  (colours, opacity, type sizes, spacing) applied to all of them. A proper HUD layout pass, with a mockup first.
- Earlier known items for the same pass: the Smithy card has seven buttons and may run off a short screen; star
  and pip symbols may not be in the font; the four new hero models have not been checked.

## Save and load (asked for 2026-12-13, then put on hold by the owner the same day; not started)

Purpose: stop a match and continue it another day, to spread out playtesting. Design agreed in outline:
a save is a replay (match setup, seed, the player's commands with their ticks, the tick and checksum reached);
loading re-runs the match to that tick and checks the checksum. F5 quick save, F9 quick load, an autosave every
2 minutes and on quit, Save and Load entries in the existing HUD menu with no other visual change, saves kept in
the app's own data folder. Known limit: a save stops matching once the rules or numbers change; the game says so.
