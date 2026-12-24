# The races, built out for the core game (owner, 24 Dec)

Owner, 24 Dec: "build out the variants of buildings for the builds, build out the races, build out everything in the app."
Earlier decisions that still hold (from `2026-12-22-peoples-plan.md`): **one style of game per race, one central mechanic each**;
Humans are vanilla and versatile; Orcs are rage; Elves are a small living forest (Groves); Glacians are tunnels, with guards;
one race is "super about electricity". New on 24 Dec: every race has **three builds of its own** on the build board.

Names are the owner's own world (Vitroseau) or plain words. No names, units or creatures from other games.

## Rules for all
- Same materials, heroes, item list, towers, town hall levels. A race changes how its stream works, its builds and its look.
- The mechanic must be something a player sees and uses, never a hidden percentage. A race's old stat trait is dropped in the core game.
- Each build works like the Humans' three: opens soldier buildings, sets the shop's leaning and the hero card, has a Town pair and a
  Boomtown pair, and dresses the town. Existing soldier kinds are reused with the race's own names and looks (a kind may be
  renamed per race in data); at most one new soldier kind per race.
- Every option does something a player can point at. Every number is in defs.json. The bot uses the mechanic, and every use is counted.
- All six races can be picked in skirmish. (Glacians, Ancient Elves and Hags were locked behind the campaign; they open now so the
  owner can playtest them. The campaign keeps its own order.)

## The races

| Race (id) | Central mechanic | Its builds: name (id, look) and theme |
|---|---|---|
| Humans (human) | none: every building, an answer to anything | Iron Horse (ironhorse, ironroofs); Open Range (openrange, redbarns); Medicine Show (medicineshow, stripedcanvas) |
| Orcs (orc) | **The Ruckus:** blows given and taken fill a meter; full, every soldier building sends faster for a while. It runs out; it never feeds itself while it roars | Brawl Pit (brawlpit, spikedhides): fists up front; Scrap Yard (scrapyard, scrapplate): junk machines that go off with a bang; Wild Hunt (wildhunt, hidetents): riders and tamed camp beasts |
| Elves (elf) | **Groves:** a cheap building by a trail in your town's reach, at most 3; your soldiers passing it heal. Enemies can attack it. No Church | Heartwood (heartwood, livingwood): Groves and staying alive; Long Shot (longshot, silverleaf): far shooters who hold ground; Wind Riders (windriders, leafsails): fast raids |
| Glacians (glacian) | **Galleries:** one trail's stream at a time goes under the ice and comes up at a Gallery Mouth. The mouth is visible and attackable, gives a few seconds' warning, and soldiers come up dazed for 2 s. No Stable | Deep Road (deeproad, icegate): tunnels; Frozen Wall (frozenwall, rimewall): towers and walls that mend; Long Winter (longwinter, snowdrift): cold that slows |
| Ancient Elves (ancient_elf) | **The Grid:** buildings near each other link and hold a charge. Soldiers leaving a linked building carry a spark that jumps to a second enemy on their first hits. Cutting a link (razing a building) weakens it | Storm Spire (stormspire, stormcopper): magic damage; Bright Grid (brightgrid, glassgrid): shields; Walking Light (walkinglight, lanternarch): speed and short jumps |
| Hag Covens (hag) | **Bargains:** at set moments take power now for a price later, both said plainly on the card | Black Kettle (blackkettle, kettlesmoke): brews and curses; Crooked Court (crookedcourt, crookedthatch): turning enemy soldiers; Night Market (nightmarket, nightstalls): gold for blood |

## Where the code goes
- `StreamRaces.cs` hands the moments on; `StreamOrcs.cs`, `StreamElves.cs`, `StreamGlacians.cs`, `StreamAncients.cs`, `StreamHags.cs` hold the
  mechanics. Reuse what `Assets/Game/Sim/Peoples` already has (RuckusSystem, Groves, Galleries, Lattice, Bargains) where it fits.
- Builds are entries in `houseRules.stream.board.builds` with `race` set. `BuildBoard.Offers` shows each player only its own.
- Looks: `PlaceholderModels.BoardLooks.cs` and one file per race.

## Balance
Pass mark: every race wins 40 to 60% against Humans, every build 40 to 60%, on 60 or more seeds with seats swapped, and at most one match
in five goes to Sundown.

## As built: Glacians, Ancient Elves, Hag Covens (24 Dec)

Rules in `StreamGlacians.cs`, `StreamAncients.cs`, `StreamHags.cs`, shared parts in `StreamDeep.cs`; numbers and words in
`houseRules.stream.deep`; the builds' powers are fields of `BoardOption`. The view is `DeepRacesHud.cs` and `DeepRacesView.cs`.
The old Galleries, Lattice and Ledger House stay shut in the core game; only the Gallery Mouth building is reused.

- **Galleries:** open a mouth on one trail; for 90 seconds its soldiers go under the ice and come up there together, dazed for
  2 seconds after a 4 second warning. Everybody sees the mouth (fog too). Razed, it ends and the next wait doubles.
- **The Grid:** buildings with at most 1 tile between them link; a soldier carries a spark for each link of its building
  (3 at most), and a spark makes one hit jump to a second enemy.
- **Bargains:** from minute 2, every 4 minutes, two bargains wait behind the Bargain button; one may be taken, one runs at a time.
- No new soldier kinds: the builds use the ones there are.
- **Names on screen** (owner, 24 Dec: a build's name says what you play; the ids stay): deeproad Tunnel Attack, frozenwall Ice Fortress,
  longwinter Slow and Freeze, stormspire Lightning Strikes, brightgrid Shielded Soldiers, walkinglight Jump Attack, blackkettle Curses and
  Cures, crookedcourt Steal Soldiers, nightmarket Gold for the Dead.
