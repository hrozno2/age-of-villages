# The hero, the lane and walls — design

**Direction (owner, 2026-12-13).** The game becomes "build the town that supports your MOBA hero": each town
has one AI-played hero fighting on a lane; the player never drives the hero, only sets preferences; the
town's buildings are the hero's shop, trainer and healer. Walls become a build item.

**Approaches considered for the existing army.** (1) Waves stay as weaker lane creeps beside the hero —
chosen: gives the MOBA picture and keeps the formation board and everything built so far. (2) Hero only, no
waves — lane too empty, board removed. (3) Hero with a small party — more a party game than a lane.

Every number below lives in defs.json. The win condition is unchanged: destroy the enemy town hall.

## 1. The hero

- One hero per player, defined in a new `heroes` list in defs.json; the PoC ships one, **The Marshal**
  (ranged revolver), used by both sides in team colours. Stats at level 1: hp 900, damage 32, range 4
  tiles, attack every 8 ticks, speed a little above a Rider's. Distinct, larger model with a hat, coat and
  team-colour bandana, a level number and health bar above, readable at default zoom.
- Spawns at the hall at match start. On death, respawns at the hall after
  `rules.heroRespawnBaseTicks` (100) + `rules.heroRespawnPerLevelTicks` (40) per level.
- **Experience:** enemy units dying within 6 tiles give xp (creep 20, militia 10, hero 150, building
  destroyed 60). Levels 1–10 on a rising curve in defs; each level +12% hp and +10% damage of base, and
  heals 30%.
- **Purse:** the hero has their own gold, separate from the town's. Bounties: creep 6, hero 120, tower 80,
  and 10 a minute passively. Dying loses nothing.
- **Regeneration:** slow in the field; fast inside their own build zone; full heal on visiting a Saloon.

## 2. The town as the hero's shop

The hero spends their purse at the player's own complete, staffed buildings, walking home to do it. The
price paid goes into the town's gold: the town earns from its hero. What the player has built decides what
the hero can buy.

| Building | Offers | Effect |
|---|---|---|
| Blacksmith | Revolver I / II / III (120 / 220 / 360) | +15% damage each |
| Blacksmith | Long coat I / II / III (120 / 220 / 360) | +15% health each |
| Stable | Good horse (200) | +30% speed, and rides home faster |
| Shooting Range | Dead eye (250) | +1 tile range |
| Sheriff's Office | Fan the hammer (300) | ability: burst of 5 shots at up to 3 targets, 20 s cooldown |
| Tesla Workshop (powered) | Arc pistol (400) | ability: chain lightning over 4 enemies, 25 s cooldown |
| Saloon | Whiskey (40, repeatable) | full heal and +15% attack speed for 60 s |

Higher tiers need the building at a higher level once building levels exist; until then tier II and III
need a second / third building of that kind. Abilities fire automatically by the hero AI.
The earlier "army-wide Blacksmith upgrades" idea is replaced by this gear table, plus one army item kept:
Blacksmith adjacency still gives +20% creep damage.

## 3. Hero AI and the player's preferences

The hero runs a small deterministic state machine in the sim: **Lane** (advance with the wave toward the
focus), **Fight** (pick targets, use abilities), **Retreat** (below a health threshold, go home), **Shop**
(at home with enough purse for the next item on the route), **Defend** (enemies in the home zone),
**Dead**. It moves by the existing flow fields.

The player sets three preferences on the hero panel; each is a leaning the AI weighs, never a direct order:

- **Stance:** Bold / Steady / Careful — retreat threshold 20 / 35 / 50% health, whether to fight under
  enemy towers, whether to chase.
- **Focus:** Push the lane / Hunt the enemy hero / Take points / Guard the town — what Lane advances
  toward and which targets Fight prefers.
- **Gear route:** Gunfighter (damage first) / Ironclad (health first) / Trailblazer (horse and range
  first) — the order the hero buys in. The panel shows the next item and its price, and "can't buy: no
  Blacksmith" when the town lacks the building, which is the player's cue to build it.

Commands `SetHeroStance`, `SetHeroFocus`, `SetHeroRoute`. All hero state is checksummed.

## 4. The lane as a MOBA

- The one-lane map is the main map. Each side starts with two **lane towers** on its half of the lane
  (outer near the first point, inner near the zone edge): tough, cannot be rebuilt, shoot units and the
  hero. The enemy hall takes 75% less damage while its inner tower stands.
- Waves become **creeps**: the formation board and military buildings work as now, with unit health and
  damage reduced (about 60% of today's) so the hero is the main damage dealer. Creeps never earn purse.
- Capture points stay, paying the town.
- The "March on" target bar sets where creeps go; the hero follows their own focus.

## 5. HUD

- **Hero panel** (bottom-left, above the minimap or beside it): portrait, name, level and xp bar, health,
  purse, gear icons, current intent in words ("Heading home to buy Long coat II"), respawn countdown, and
  the three preference selectors.
- Hero marked distinctly on the minimap; Space jumps the camera to the hero; an alert when the hero dies
  or levels up; the enemy hero's level and gear visible by selecting them.

## 6. Walls and gates

- **Wall** (1x1, wood 15, hp 600, no workers): blocks everyone. Placed by dragging a line; the builder
  builds the segments in order. Walls auto-join visually (posts and rails / adobe segments).
- **Gate** (1x1, wood 40, hp 500): the owner's units, hero and builder pass through; enemies do not.
- Placement keeps the existing rule that the builder and the hall's door must never be sealed in; a town
  fully enclosed without a gate is refused with that reason. Enemies with no way in attack the nearest
  wall or gate on their path (the existing blocker rule).
- Watchtowers and lane towers shoot over walls.

## 7. Bot

Plays the same rules: Steady stance, focus chosen by situation (Guard when its hall is attacked, otherwise
Push), a gear route picked from the seed, and its build orders gain the buildings its route needs. It
builds no walls.

## Tests

Sim: xp, levels, respawn timing; purse and bounties; each shop item's requirement, price, effect, and
that payment reaches the town; each stance / focus / route changes behaviour measurably; retreat and
shop round trip; lane-tower hall protection; walls block enemies and gates pass owners; enclosure
refusal; checksum covers all hero state; bot-versus-bot finishes on the one-lane map (report end ticks —
bounds will move; report, don't retune silently). View: hero panel shows state and sends the three
commands; Space focuses the hero.

## Build order

Hero core (1) with lane towers and creep scaling (4) → shop and gear (2) → preferences and hero panel (3,
5) → walls and gates (6) → bot (7). Building levels, water and irrigation, point taper and the hall
abilities follow from the earlier design; its "Blacksmith upgrades" section is superseded by section 2.
