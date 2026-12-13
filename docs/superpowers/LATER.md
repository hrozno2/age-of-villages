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
