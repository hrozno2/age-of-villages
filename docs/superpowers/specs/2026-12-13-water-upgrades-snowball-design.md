# Water, upgrades and a gentler snowball — design

Owner's decisions (2026-12-13): add water as a fourth resource with irrigation for new farmland; building
levels plus Blacksmith unit upgrades; smaller point income that tapers over time; one or two emergency
town-hall abilities on a long cooldown. Built after the marketplace / worker assignment / one-lane work.
Every number below goes in defs.json; none in code.

## A. Water and irrigation

- **Water** is a fourth stockpiled resource, shown in the HUD between food and wood, with its net rate.
  `rules.startWater` 150.
- **Well** (new building, 1x1, wood 40, 1 worker, hotkey chosen to fit): makes 60 water a minute. May be
  built on any buildable ground in the zone. Windmill adjacency gives it +25% (a wind pump), max +25%.
- **Use:** each person drinks `rules.waterPerPersonPerMinute` (2). Each working farm uses
  `farm.waterPerMinute` (10), scaled by staffing.
- **Running dry:** at 0 water, farms stop producing and population growth stops. Nobody dies of thirst
  (food starvation stays the only death). The HUD shows a "NO WATER" banner like the food one, and the
  farm card says "stopped: no water".
- **Irrigation plot** (new build item, 2x2, wood 30 and water 120, built by the master builder like a
  building): may be placed on plain buildable ground inside the zone that touches fertile soil or lies
  within 2 tiles of a well. When finished it turns its four tiles into fertile soil and disappears,
  leaving ground a farm can be built on. This makes map terrain mutable: changed tiles are match state
  and must be in the checksum; the view redraws the ground when tiles change.
- Marketplace trades water too (sell and buy at the same lot/price rules as wood and food).
- Bot: builds a well before its first farm and keeps water production at 130% of use, the same way it
  handles food; it does not irrigate.
- Tests: water produced and consumed exactly; farms stop and growth stops at 0 water and resume; nobody
  dies of thirst; irrigation placement rules; finished plot converts tiles and frees the footprint; a farm
  can then be placed there; checksum covers changed terrain; bot matches finish in bounds on both maps.

## B. Upgrades

### Building levels
- Every building except the town hall, irrigation plots and the marketplace has levels 1 to 3. Command
  `UpgradeBuilding(buildingId)`; refused if not owned, incomplete, already upgrading, at level 3, or
  unaffordable.
- Cost: the building's own wood and gold cost times `rules.levelCostPercent` ([150, 250] for level 2
  and 3). Takes `rules.levelUpgradeTicks` (300 = 30 s); the building keeps working meanwhile and no
  builder trip is needed. Paid up front.
- Each level above 1 gives, by building kind (percentages are of the base value, per level):
  producers and wells +40% output; houses +50% housing; military buildings +1 recruit token;
  watchtowers +30% damage; generator +2 power radius; all buildings +30% health.
- Seen in the world as one or two level pips/banners on the building and a visibly larger or more
  elaborate model; the card shows "Level 2 → 3: 200 wood, 150 gold — +40% output".
- Level and upgrade progress are checksummed state.

### Blacksmith upgrades (army-wide)
- Bought on the selected Blacksmith's card. Command `BuyUpgrade(upgradeId)`; needs a complete, staffed
  Blacksmith; one upgrade researches at a time per Blacksmith, each taking `researchTicks`; paid up
  front; permanent for the match; lost with nothing (they are the player's, not the building's).
- Data list `upgrades` in defs.json:
  - Sharpened weapons I / II / III: +10% unit damage each; gold 100 / 180 / 280; 300 ticks each.
  - Reinforced coats I / II / III: +10% unit health each; gold 100 / 180 / 280; 300 ticks each.
  - Tin stars (Deputy +25% health), Long barrels (Gunslinger +1 tile range), Fresh horses (Rider +25%
    speed), Overcharge (Sparker +25% damage, needs a powered Blacksmith): gold 150 each, 400 ticks,
    each requires the matching military building.
- Upgrades apply to units already on the field and to new ones. The existing "+20% damage for a military
  building beside a Blacksmith" stays.
- Bot: when it has a staffed Blacksmith and over 300 gold, buys the cheapest available weapon or coat
  upgrade. It does not level buildings.
- Tests: each refusal case; costs and timing exact; each effect measured; upgrades stack with trait and
  smithy bonuses in a defined order (document it); checksum; rules validation.

## C. Gentler snowball

- `rules.pointGoldPerMinute` 90 → 40.
- **Taper:** a point pays 100% when captured, falling linearly to `rules.pointMinPercent` (40) over
  `rules.pointTaperTicks` (3000 = 5 min) of unbroken ownership. Changing owner resets it. The HUD target
  button shows the point's current pay. Hold time is checksummed.
- **Town-hall emergency abilities**, two buttons on the HUD near the hall alert, each with its own
  cooldown of `rules.hallAbilityCooldownTicks` (1800 = 3 min), usable from the start, free:
  - **Ring the bell:** `rules.militiaCount` (6) militia appear around the hall for
    `rules.militiaTicks` (300 = 30 s), then go home. Militia are a unit def in defs.json (sturdy, weak
    damage), cost nothing, take no population, and only fight inside the build zone.
  - **Hall volley:** for `rules.volleyTicks` (150) the hall shoots enemy units inside the build zone:
    `rules.volleyDamage` (30) to up to `rules.volleyTargets` (3) units every 10 ticks.
  Commands `HallAbility(kind)`; refused on cooldown. Cooldowns and active timers are checksummed.
  Clear visuals: a bell ring pulse and militia in plain clothes; muzzle flashes and tracers from the hall.
- Bot: uses the bell when three or more enemy units are in its zone, and the volley when its hall is
  below 70% health and enemies are in the zone.
- Tests: income at capture, mid-taper and floor; reset on owner change; each ability's refusal, effect,
  duration and cooldown; militia never leave the zone and vanish on time; bot matches finish in bounds
  on both maps (report end ticks; the bound may need to rise because defence is stronger — report
  rather than retune).

## Order

A, then B, then C; each its own commits, tests first, README and screenshots updated per part.
