# Art direction: every building, unit and patch of ground

> **Changed on 20 December, evening:** the owner drops the low poly look for cinematic detail. Free (CC0) textures and scans are allowed once approved.
> Where this page says faceted, no downloads or gives triangle limits, the game plan's section 17 wins.

The owner asked for a nicer look for all buildings and units, "inspired by games like desperados". We take the qualities
of that kind of picture, never its buildings, characters or layouts. Everything stays our own, built in code
(`PlaceholderModels.*.cs`, `MeshKit`, `Palette`), with no downloads and no generated images.

## What makes those pictures good

1. **Muted, warm ground colours; one accent.** Sun-bleached timber, plaster, dust, rust. Today bright flat red roofs
   dominate. A side's colour belongs on cloth, trim, doors and signs: 10 to 15% of a building, never its whole roof.
2. **Silhouette first.** Each building is known by its outline from the play camera: a steeple, a false front, a
   water tank, a headframe, a barrel vault. Two buildings with the same outline is a fault.
3. **Layers.** Foundation, walls with a timber frame, openings with depth, roof with overhang, then the things people
   left there: boardwalk, awning, ladder, barrels, washing, rails, a cart. Wear is uneven.
4. **The ground joins in.** Paths worn between doors, wheel ruts, grass at wall feet, stones by the edge. No building
   sits on bare flat colour.
5. **Light tells the story.** Warm low sun with cool shadow; lamps and windows glow at dusk.
6. **People are smaller than doors.** Soldiers 1.0, heroes 1.15 of a soldier. A hero stands out by a hat or coat of
   strong shape, a ring in its side's colour and a soft rim, never by size.

## Review list: each gets a before and after picture from the same camera

- Town: hall (three tiers), house, farm, windmill, sawmill, gold mine, homestead, lumber camp, mine, depot, market,
  saloon, generator, smithy, sheriff, range, stable, tesla workshop, watchtower, meeting house, the five wells, town
  wall and gates, outpost, the storm posts and tower posts, freight depot, scrap post.
- Lane: outer and inner towers, guard post, camps, objectives, rails and train.
- Units: each soldier type for each people, wagons, riders, haulers and the builder, camp monsters, bosses.
- Heroes: all eight, on foot and on horse; portraits.
- Ground: each map's surface, trees, rocks, roads, water, town ground.

## Limits

- 60 frames a second on a weak laptop is the floor. At most 1,200 triangles for a normal building, 2,500 for the hall,
  450 for a soldier, 900 for a hero. Keep the shared atlas and batching; new swatches only in free cells.
- Both sides told apart in one glance, also by people who do not see red and green well (trim pattern as well as colour).
- Peoples keep their own building language (dwarf stone, elf birch, orc scrap, glacian ice, hag swamp).
- Front is -z. Footprints and heights used by health bars and picking stay correct.

## Done means

Pictures looked at, from the play camera, against this page; not just "the tests pass".
