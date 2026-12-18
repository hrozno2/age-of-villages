# Vitroseau, races and a staged skirmish setup

Date: 2026-12-18. Approved by the owner in conversation ("Looks plus one trait").

## Why

The owner wants the game to live in their own D&D world, Vitroseau (Obsidian vault `Chris_Dnd/02_Vitroseau`), to
have fantasy races beside humans, and to pick a skirmish in three steps: map, then race, then faction.

## Goals

- The game is set on Kade, the New World of Vitroseau: a frontier being settled from the old continents.
- Each of the four factions is tied to one of the owner's nations, in its text only.
- Four races: Humans, Elves, Orcs, Glacians. A race gives a look, names and one small trait.
- Any race can play any faction.
- Skirmish setup is three steps in this order: map, race, faction. The opponent is chosen on the last step.

## Not goals

- No campaign, no new maps, no new units or buildings.
- The Western look and the four factions' rules stay as they are.
- No race-specific buildings or unit rosters.

## Must not happen

- No name owned by a published game. The vault uses some (Umberlee, Kossuth, Asmodeus, Zhentarim, Gith, Aasimar,
  Shiva as written there). Only the owner's own names are used: Vitroseau, Kade, Estig, Cantia, Ingen, Qiaatia,
  Bomyardia, Glacians, the Dust Calamity, the Age of Advancement, the Judge.
- A match with both sides Human and the old setup choices plays exactly as today: same checksum, pin 9637 holds.
- Old saves and replays still load (a save without a race is Human).

## Approaches considered

1. **Race replaces faction** (each race has its own factions). Closest to the usual fantasy strategy game, but it
   needs race-specific buildings and rosters: many times the work, and it throws away four balanced factions.
2. **Race is looks and names only.** Cheapest, but the choice would not matter in play.
3. **Race is a layer beside faction: look, names, one trait.** Chosen. The choice matters a little, the factions keep
   their balance, and every pairing is allowed.

## Design

### World text

| Faction | Tie to Vitroseau (blurb text only) |
|---|---|
| The Frontier Compact | Bomyardian crown settlers: the King's law, carried across the sea |
| The Brass Dominion | An Estig guild house's company state |
| The Dune Kin | Ingen river folk and Qiaatian riders who crossed together |
| The Rust Saints | Keepers of machines from the Age of Advancement, found at the First Landing |

Faction ids, names, colours and rules do not change. Menu and loading text may name Kade and Vitroseau.

### Races

Data in the `races` block of `defs.json` (`GameDefs.races`), so every tool and test that reads the defs has it. Each race:
id, name, blurb, one trait with its number in data, and a name list for heroes.

| Race | From the vault | Trait (number in data, proposed) |
|---|---|---|
| Humans | The dominant people of the Age of Humanity | None: the baseline, so today's matches are unchanged |
| Elves | Survivors of the fallen Elvenkin, heirs of the old machines | Heroes earn 8% more experience |
| Orcs | The owner, 2026-12-18: Bomyardia's western south has orcs whose pistols shoot fists | The town's wave fighters have 8% more health |
| Glacians | The owner's ice folk, once called ice dwarves, who "have never lost" a war | Buildings have 10% more health |

Traits are deliberately small and are applied through hooks the rules already have (hero experience, wave fighters'
health, building max health). They are checked with `Tools/balance.sh` per race against Humans; a trait that moves
the win rate more than a few points is cut down in data.

The setup carries a race per side (`MatchSetup.Races`, default Human). The race is part of the save.

### Looks (later, not in this pass)

Every figure is drawn in code. A race changes body proportions, skin colour and one or two features (ears, tusks,
height) of people and heroes; clothes and faction colours stay. One race is drawn first and looked at before the
others. Until then all races use today's figures and the choice shows only in text and trait.

### Staged setup

The skirmish screen becomes three steps with Back and Next and a strip showing where you are:

1. **Map**: the map cards as today, with seed and size.
2. **Race**: four cards (name, two lines of lore, the trait in plain numbers).
3. **Faction**: the four faction cards as today, the opponent's race and faction (or Random) and difficulty, then Start.

Next is disabled until the step has a choice; Back keeps what was chosen. The keyboard and gamepad path works on
every step.

## Order of work

1. Races in data and rules, with tests (Human is unchanged; each trait does what its text says; saves keep the race).
2. World text for factions, menu and loading screen.
3. The three-step setup screen, with a PlayMode test that walks it and starts a match.
4. Later: race looks, one race first.

## Added by the owner the same day

- Bomyardia has a western south, and its orcs live there; their pistols shoot fists. Alalbata has a huge desert.
  Neither is written in the vault yet.
- The world map of Vitroseau is to serve as the campaign map, and the campaign is to be built out. That is its own
  piece of work with its own design (the campaign rules exist in `Assets/Game/Sim/Campaign`; there is no screen).
