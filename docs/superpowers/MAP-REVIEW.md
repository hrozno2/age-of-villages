# Map review: what other games do, and what our 14 maps need

21 December 2026. Study only, no code changed. Pictures of our maps: real matches of this night
(`~/.cache/age-of-villages/night-20/`, version 0.3.1) and one fresh run of the map gallery and the weather pictures today at 13:40.

## 1. Summary

**In one sentence:** the ground, the trees and the rock are much better than a week ago, but most maps still share one
orange light, one road, one kind of round brown spot and one flat height, so they look like one map in different paint.

### Ranking, worst first

Seven marks of 1 to 10 for each map, 70 is the best possible. A mark of 10 means "as good as Desperados III".

| # | Map | Points | In one line |
|---|---|---|---|
| 1 | The Black Spire | 23 | The final battle is dark olive soup. No spire: a cross of small huts on an empty lawn. |
| 2 | Thunderhead Strand | 26 | A storm coast that looks like a dry, empty field, even while the storm is on. |
| 3 | Windscour Prairie | 27 | A prairie without grass: bare tan ground with a few tufts, and hills like bread rolls. |
| 4 | Hoarfrost Pass | 29 | The mountains, the whole idea of the map, are broken white sheets with torn grey triangles. |
| 5 | The Wheelhouse | 30 | The wheel in the middle is wonderful. Around it a green valley has turned mustard. |
| 6 | Ironhorse Cut | 32 | A good idea (rails as roads), drowned in brown. The "canyon" is a few long loaves of rock. |
| 7 | Crown Mesa | 33 | Good evening light, but the great mesa is an empty table. |
| 8 | Hangmoss Bayou | 33 | A forest at dusk more than a swamp. Hardly any water, and green origami on the rocks. |
| 9 | Ashfall Caldera | 36 | Strong mood. The lava looks like a giraffe and lights nothing; the ash cannot be seen. |
| 10 | Bitter Flats | 38 | The salt is a clear, new idea. Too much of it is empty, and heat is only an orange filter. |
| 11 | Sawtooth Gorge | 38 | The best cliffs we have. The ground is one red-brown, and the rock arch is folded paper. |
| 12 | Longwinter Hollow | 40 | The best light. One ice cube in the woods and empty white ground. |
| 13 | Splitwater | 41 | The best colours, and a river boat. The bridges are a staircase of tiles. |
| 14 | Badlands | 41 | A solid home map. Nothing is wrong, nothing is remembered. |

The points of maps close together (for example 38, 40 and 41) mean nothing; the five at the top are clearly behind.

### The ten changes that help most

Sizes: S is up to half a day, M one to two days, L more.

| # | Change | Why | Where | Size | Helps |
|---|---|---|---|---|---|
| 1 | **Stop the warm tint on maps that are not desert.** Give each `MapSky` a "warmth" share; the sun, the noon and dusk filters and the white balance only push orange by that share. | This is the "poopy" fault. The Wheelhouse's paint is green (`#6F8C56`), but 0% of its picture is green and 91% is orange to yellow. | `Atmosphere.cs`, `terrain.json` | S | Wheelhouse, Strand, Prairie, both snow maps, Splitwater |
| 2 | **Turn down the white flashes.** No burst may be solid white over a figure; colour at the rim, clear in the middle, gone quickly. | In 9 of the 14 maps a white ball hides the people in a fight. On snow they vanish. | `CombatEffects.cs`, `HeroEffects.cs` | S–M | all |
| 3 | **Weather that lies on the ground.** One shared value set (wet, snow, ash, dust) read by the ground, rock and tree shaders: rain darkens and shines and fills the ruts, snow and ash gather on the flat and on roofs. | Today our weather is only a colour filter and a few flakes. Rain falls on dry sand; the ground in our storm picture is the same as before it. | `WeatherView.cs`, `DesertGround.shader`, `DesertRock.shader`, `Flora.shader`, `Weathered.shader` | L (wet alone: M) | Strand, Hoarfrost, Longwinter, Ashfall, Bayou |
| 4 | **Real bridges.** One deck along the road with straight edges, planks across, posts, rails and a shadow on the water, in place of one block per tile. | The zigzag edge shows the tile grid. It is the most "unfinished" thing on screen. | `MapTerrainView.cs` (bridge tiles), `FrontierView.cs` | M | Splitwater, Wheelhouse, Spire, Ironhorse |
| 5 | **Water with a shore.** A wide shallow band in a lighter tone, mud or sand, reeds and stones over the edge, foam that comes and goes; no hard grey ring. | Our ponds look like plates put on the ground. | `MapTerrainView.cs` (Water), `DesertWater.cs` and shader, `MapFlora.cs` | M | Bayou, Strand, Spire, Splitwater, Wheelhouse |
| 6 | **Remove the last low-poly pieces.** The Hoarfrost mountain tops, leaf crowns on the thicket rocks, the rock arch, the rock towers with honeycomb tops, the crater cones, the ice block, the flat ruin floors, the black birds. | They break the film look at once. The landmarks were skipped when the rest got its new look. | `HazardTerrainView.cs`, `MapLandmarks.cs`, `MapRelief.cs`, `MapTerrainView.cs`, `AmbientLife.cs` | M (parts are S) | Hoarfrost, Bayou, Ashfall, Gorge, Ironhorse, Crown, Longwinter |
| 7 | **A second and a third ground in big patches.** Patches as wide as a third of the screen, with ragged edges and a clear step in brightness. | Our ground is one tone with fine noise. From the play camera that is flat. | `MapLook.cs` (zones), `DesertZones.cs`, `GroundMaterials.cs` | M | Prairie, both snow maps, Strand, Gorge, Spire |
| 8 | **Camp sites that are places.** Replace the round brown disc and the yellow boxes by a trodden clearing with a shape: a lean-to, a mine mouth, a corral, a wreck. Cut the dark crop squares down. | The same disc appears on all 14 maps, often four on one screen. | `LandView.cs`, `GatherView.cs`, `Clutter/ClutterPlan.cs` | M | all |
| 9 | **One big thing in sight of every road.** Three to five times the height of a house, and different on every map. | The landmarks exist, but they are small and stand off the road. No match picture shows one that says where we are. | `MapLandmarks.cs` | M–L | all, first Badlands, Prairie, Strand, Spire |
| 10 | **A road for each country.** Ruts, width, edge and litter per map: mud with puddles, sleepers and cinders, packed snow with banks, wheel lines in grass. | The same pale road with two black cracks runs through nearly all maps (only Ironhorse has rails). It is the strongest "same map again" sign. | road painter (`MapView.cs`, ground texture), `MapLook.cs` | M | all |

If there is time for only one day: 1, the Hoarfrost tops, the ice block and the ruin floors from 6, and 2.

### How this was done, and what is not certain

- Looked at as pictures: **82 of Desperados III and 8 of the first Desperados**, **109 of the Dawn of War series**,
  **60 of Warcraft III** (about 40 of them snow and ice, most of the rest blight and felwood). A few are the same scene
  twice (about 15 in Desperados III). Many Dawn of War store pictures are close-ups where the ground is only half the
  picture, and about half of the Warcraft pictures were small.
- Colours below are measured from the pictures on the web page, not from the games. Take them as a direction, not as
  exact values.
- Each map is judged on its 4 to 6 night match pictures and on 5 to 8 new gallery pictures (whole map, middle, a lane, the
  landmarks, the north edge). The new run also shows the weather on Badlands, Bitter Flats, Hoarfrost, Ashfall,
  the Prairie and the Strand. The weather of Longwinter, Ironhorse and the Bayou was seen only in part (fog on the Bayou).
- The pictures are for learning only. No art, name or layout may be copied.

## 2. Lessons by landscape

### What holds everywhere

These five came back in all three series.

1. **The picture has a full range from dark to light.** In the Desperados III desert the ground is bright and the shade
   goes really dark ([desert town](https://steamcommunity.com/sharedfiles/filedetails/?id=3558353134): from 31 to 169 of
   255). Our Wheelhouse uses only 68 to 143. That is why it looks like dust on the lens.
2. **Few colours, but always one against the rest.** Red rock with green water
   ([goldmine](https://www.mobygames.com/game/146501/desperados-iii/screenshots/playstation-4/1070104/)), blue ice with
   orange lava ([Dawn of War III](https://store.steampowered.com/app/285190/)), blue night with one fire
   ([camp](https://steamcommunity.com/sharedfiles/filedetails/?id=3714174618)). The second colour is small and sits where
   the player should look.
3. **Blocked ground is higher or lower, not only darker.** Cliffs, water, walls, dense wood. Nobody has to guess.
4. **Height is everywhere.** Desperados puts every place on a ledge, a terrace or an island. Even a flat town has
   porches, steps and stacked goods.
5. **The map ends inside the country.** Seen as a whole, a Desperados III map fades into forest and mist
   ([town](https://steamcommunity.com/sharedfiles/filedetails/?id=3647179148),
   [river islands](https://steamcommunity.com/sharedfiles/filedetails/?id=3684596769),
   [falls](https://steamcommunity.com/sharedfiles/filedetails/?id=3577328542)). There is no border line.

### 2.1 Desert

Sources: Desperados III [mission fort](https://steamcommunity.com/sharedfiles/filedetails/?id=3534882051),
[desert town](https://steamcommunity.com/sharedfiles/filedetails/?id=3558353134),
[dusk railway](https://steamcommunity.com/sharedfiles/filedetails/?id=3237077726); Desperados 1
[ranch and town](https://store.steampowered.com/app/260730/); Dawn of War II Retribution
[red desert](https://store.steampowered.com/app/56400/); Dawn of War III [dust plain](https://store.steampowered.com/app/285190/).

- **Colours:** light sand `#DDA170`, sand `#C88F64`, trodden earth `#8D6C50`, shade `#34261E`; accent dry olive `#6B6640`.
- **Light and sky:** low sun, shadows two or three times as long as the thing. Dust hangs in the light, not over the
  whole picture. At dusk Desperados goes to dark red-brown with a few bright pools, not to flat orange.
- **Paths:** only a little lighter and smoother than the ground. What marks them is what stands beside them: walls,
  fences, scrub, stones. No outline.
- **Edge:** a rock wall, a town wall, or dust that swallows the ground.
- **Landmarks:** one large building or rock on each screen, then a group of small things (cactus, barrels, a broken cart)
  every 5 to 8 steps of a person, with real gaps between.
- **Ground:** three layers: smooth sand, cracked earth, gravel with stones. The change is ragged and follows walls and
  rocks. Grass grows in the shade of things, not evenly.
- **Weather on the ground:** sand in soft tongues against walls and rails. In the Desperados III railway town the dust in
  the train's lamp does more than a storm would.
- **Units read because** clothes are blue, white or dark red on orange, and the long shadow points to them.
- **Never:** an orange filter over buildings and people too; the same scrub at the same distance everywhere.

### 2.2 Canyon and rock

Sources: Desperados III [cliff mission](https://steamcommunity.com/sharedfiles/filedetails/?id=3759534923),
[goldmine](https://www.neoseeker.com/desperados-iii/walkthrough/Mission_13:_DeVitt_Goldmine),
[train gorge from above](https://steamcommunity.com/sharedfiles/filedetails/?id=3851659980); Desperados 1
[rope bridge canyon](https://store.steampowered.com/app/260730/).

- **Colours:** sunlit rock `#C19771`, red rock `#A96D51`, crack `#764C38`, pale floor `#DDBA90`; accent green `#6E7A3C` in
  the cracks, or water `#3F8A6A`.
- **Light and sky:** the top edge of the rock is the brightest line in the picture. Deep down it gets hazy and paler, and
  that haze is what makes it deep.
- **Paths:** the floor is pale and smooth, the wall is darker and layered. Ways up are made of wood: ladders, stairs,
  planks. The eye finds yellow wood on red rock at once.
- **Edge:** the ground simply falls away into bright dust, with a rope bridge leading out.
- **Landmarks:** rock comes in **families**: one column of 3 to 5 people high, two of half that, then rubble. A top is
  never empty; there is a tower, a chapel, a guard.
- **Ground:** every foot of a wall has fallen stones in the same colour, big ones close, small ones far.
- **Weather on the ground:** dust in the cracks and ledges, paler on top.
- **Units read because** the floor is kept quiet; the detail is on the walls.
- **Never:** long smooth loaves of rock, a flat top without anything on it, stones of one size at equal distance.

### 2.3 Lava and ash

Sources: Dawn of War III [lava river and lava with snow](https://store.steampowered.com/app/285190/); Dawn of War II
Chaos Rising [lava gorge](https://store.steampowered.com/app/20570/); Retribution
[burning ground from above](https://store.steampowered.com/app/56400/), and a
[play view with the full screen](https://vadegamers.blogspot.com/2013/04/analisis-warhammer-40000-dawn-of-war-2.html).

- **Colours:** black rock `#1B0B07`, warm ash `#473435`, cool ash `#454254`, dark melt `#8A2A12`, hot melt `#F26A1E`; only
  the very middle is yellow.
- **Light and sky:** two lights. A cold, weak violet-blue one from the sky, and a strong orange one from below. The orange
  touches the rock beside the lava, the smoke over it and the people near it.
- **Paths:** the walkable ground is dull grey-brown plates. Danger is bright. Nobody needs a sign.
- **Edge:** the lava **is** the edge. The ground breaks off in a cliff, and the glow comes from below.
- **Landmarks:** lava comes in rivers, one third of the screen wide, with islands, not in puddles. Between them black
  spikes, up to 5 people high.
- **Ground:** near the lava black and cracked with thin glowing lines; further off grey ash in soft drifts; far away
  normal earth.
- **Weather on the ground:** ash lies grey on the tops of things. Sparks rise from the lava. The air shakes above it.
- **Units read because** the ground is dark and dull, and a light edge falls on them.
- **Never:** yellow lines in a net of even cells (that is a giraffe, not lava); glow that lights nothing; one
  red-brown for ground, sky and buildings together.

### 2.4 Snow and ice

Main source Warcraft III: [snow town](https://www.youtube.com/watch?v=jtFL8ejB8Qs),
[ice needles at night](https://www.youtube.com/watch?v=JGMyn1g3tm4), [snowstorm](https://www.youtube.com/watch?v=00fT-03qz6Y),
[ice coast](https://www.youtube.com/watch?v=2W0-3AnCfs0), [ice crystals](https://www.youtube.com/watch?v=24kSLM0TOA0),
[snow village in Reforged](https://www.youtube.com/watch?v=9GSlOF0TxDI),
[frozen lake in Reforged](https://www.youtube.com/watch?v=aPb4y8ks3K4),
[whole snow map from above](http://classic.battle.net/war3/maps/war3xbonusmaps6.shtml). Also Dawn of War
[Winter Assault](https://store.steampowered.com/app/9310/), [Chaos Rising](https://store.steampowered.com/app/20570/) and
[Dawn of War III](https://store.steampowered.com/app/285190/).

- **Colours:** snow in light `#B8C7D8`, snow in shade `#708BBF`, dead grass `#39433C`, ice `#88AAD3`, deep ice shade
  `#112636`. Snow is **blue**: 62 to 86% of the Reforged and late snow pictures is blue, against 22% (Hoarfrost) and 31%
  (Longwinter) of ours.
- **Light and sky:** dim, not glaring. The snow is about as bright as a cloudy sky. That leaves room for windows, fires
  and magic to be brighter than the ground.
- **Paths:** Warcraft's trick is great: the open, walkable ground is **half snow, half dark frozen grass** in big soft
  patches. The snow map seen from above is almost half dark. Blocked ground is dense dark trees with thick white caps.
- **Edge:** walls of blue ice, or sea with ice floes that get smaller further out.
- **Landmarks:** ice needles, 2 to 5 people high, in groups of 5 to 9 that all lean slightly apart. Frozen bones of a giant,
  half as wide as the screen. A ship stuck at the shore.
- **Ground:** snow, thin snow with grass, bare earth, ice. Four kinds, and every screen shows three.
- **Weather on the ground:** white caps on roofs and trees on one side; footprints ([small example](https://gaming-tools.com/warcraft-3/screenshots/));
  Winter Assault has brown craters and wheel tracks where people fought. Snow blows in thin veils along the ground.
- **Units read because** they stand on dark patches or have a dark ring of shadow. Buildings melt a dark ring around them.
- **Never:** white fire effects on white ground; grey speckles all over the snow; clean snow over the whole screen; cream or
  pink snow at noon.

### 2.5 Swamp and bayou

Sources: Desperados III [waterfall and boats](https://steamcommunity.com/sharedfiles/filedetails/?id=3762251677),
[islands from above](https://steamcommunity.com/sharedfiles/filedetails/?id=3684596769),
[swamp island on the store page](https://store.steampowered.com/app/610370/); Dawn of War II
[jungle world](https://www.youtube.com/watch?v=arBPbg1LvKg).

- **Colours:** water `#2F3C36`, shallow `#42524B`, dry grass `#92907E`, leaf `#6E705D`, lit leaf `#A9B6B0`; accents: red
  tent, yellow boat.
- **Light and sky:** pale, grey-green, soft. Light falls through mist in shafts. Colour is low (saturation 0.2), and the
  brightness is still wide (47 to 180).
- **Paths:** islands. **Water is the wall.** Dry ground is pale straw, water is dark green. Planks and broken bridges
  join the islands.
- **Edge:** more water and a wood that goes into mist.
- **Landmarks:** hanging willows that lean over the water, fallen trunks, waterfalls, boat houses on poles.
- **Ground:** the shore has steps: straw grass, mud, stones, reeds, shallow, lily pads, deep.
- **Weather on the ground:** white spray under falls, wet dark stones, mist lying on the water, not on the land.
- **Units read because** the islands are pale and nearly empty.
- **Never:** an even carpet of the same bush; a perfect round pond; water without anything growing at the edge.

### 2.6 Grass and farmland

Sources: Desperados 1 [ranches](https://store.steampowered.com/app/260730/); Desperados III
[morning at the fence](https://steamcommunity.com/sharedfiles/filedetails/?id=3616483625),
[autumn wood](https://steamcommunity.com/sharedfiles/filedetails/?id=3377060935), [church](https://store.steampowered.com/app/610370/),
[flower meadow](https://steamcommunity.com/sharedfiles/filedetails/?id=3718827742).

- **Colours:** dry grass in light `#E0BE73`, grass `#C5A55E`, olive `#78613D`, tree green `#3E4A26`, shade `#322A1A`; accents
  autumn orange `#C46A2A`, white flowers.
- **Light and sky:** morning light from the side; each blade edge is bright on one side.
- **Paths:** wheel lines worn into the grass, with grass left in the middle. They bend around trees and yards. Fences follow.
- **Edge:** wood, a stream, a hedge, a wall of rocks.
- **Landmarks:** a farm with barn, pump and fence on each screen; between the farms a single large tree.
- **Ground:** grass is a **standing** thing: long along fences and walls, short on the meadow, gone in the yards.
- **Weather on the ground:** wind shows as waves of lighter grass running over the field.
- **Units read because** the meadow is short where people walk; the tall grass is a hiding place and looks like one.
- **Never:** bare tan ground with tufts and the word "prairie" on it; bright pure green beside autumn trees.

### 2.7 Night

Sources: Desperados III [blue night](https://steamcommunity.com/sharedfiles/filedetails/?id=3575752248),
[New Orleans](https://steamcommunity.com/sharedfiles/filedetails/?id=3762950933),
[camp fire](https://steamcommunity.com/sharedfiles/filedetails/?id=3714174618),
[villa at night](https://www.neoseeker.com/desperados-iii/walkthrough/Mission_15:_Casa_DeVitt); Desperados 1
[town by night](https://store.steampowered.com/app/260730/).

- **Colours:** night blue `#1B2834`, moonlit ground `#2E404E`, moonlit stone `#405363`; lamp `#97704C`, lamp core `#FFD08A`.
- **Light and sky:** the night is **one colour**, clean blue, 99% of the picture. Then lamps make warm islands, 3 to 5 people
  wide, with a hard drop outside.
- **Paths:** the lit street is the road. Lamps every 6 to 10 steps.
- **Edge:** black. It costs nothing and looks right.
- **Landmarks:** windows and terraces with light. By night a landmark is a light, not a shape.
- **Ground:** stones and wet earth show thanks to the light that touches them at a low angle.
- **Weather on the ground:** mist in the lamp light.
- **Units read because** they cross lamp light, and have a pale moon edge outside it.
- **Never:** a greenish-brown darkness, or a dark day with grey fog.

### 2.8 Storm and rain

Sources: Dawn of War III [flooded stone and storm](https://store.steampowered.com/app/285190/); Soulstorm
[rain in the red desert](https://store.steampowered.com/app/9450/); Desperados III
[the muddy town](https://www.neoseeker.com/desperados-iii/walkthrough/Mission_8:_Baton_Rouge). We found no heavy rain in Desperados III.

- **Colours:** storm shade `#1D252E`, wet ground `#34404F`, wet light `#5B6574`, glint `#9EAAAA`; mud `#453C38`.
- **Light and sky:** dark, cold, **high contrast**. The wet ground carries the light: long pale glints on dark ground.
- **Paths:** the road is the wettest place: ruts full of water, planks laid across the mud.
- **Edge:** grey curtains of rain; the far ground disappears.
- **Landmarks:** a lighthouse beam, a broken pier, a burning tree. Things that give light in the dark.
- **Ground:** dark mud, pale straw, puddles in the low places, stones that shine.
- **Weather on the ground:** this **is** the weather. Everything flat gets 30 to 40% darker and shiny; small rings on the puddles;
  drops from roofs; foam where water runs.
- **Units read because** the ground is dark, and lamps and shots mirror in it.
- **Never:** rain lines over dry sand.

### 2.9 Water and bridges

Sources: Desperados III [great trestle](https://steamcommunity.com/sharedfiles/filedetails/?id=3616483578),
[goldmine river](https://www.mobygames.com/game/146501/desperados-iii/screenshots/playstation-4/1070104/),
[swamp falls and rope bridge](https://store.steampowered.com/app/610370/); Dawn of War III
[water over a dam](https://store.steampowered.com/app/285190/).

- **Colours:** green-blue river `#3F8A6A`, deep `#24504A`, foam `#E6EFE9`, wet stone `#3B4447`, wood `#A98A5C`.
- **Light and sky:** the water is lighter than the ground near the shore and darker in the middle. Foam is the brightest thing.
- **Paths:** a bridge is a **drawing in wood**: posts, cross beams, sleepers, a rail. It has height; one sees below it.
- **Edge:** the river leaves through a gorge or into mist.
- **Landmarks:** a water wheel, a flume, a mill. Something that moves.
- **Ground:** grass, gravel bank, wet stones, shallow with visible bottom, deep.
- **Weather on the ground:** spray makes the stones near falls dark.
- **Units read because** a crossing is narrow and light in colour against dark water.
- **Never:** a plank sheet with steps cut by the grid; a river of one width with two equal lines beside it.

### 2.10 Corrupted land

Sources: Warcraft III [blight](https://warcraft.wiki.gg/wiki/Blight_(plague)),
[undead base](http://classic.battle.net/war3/undead/basics.shtml), [felwood](https://www.nexusmods.com/warcraft3/images/346),
[undead army on dead ground](https://www.hiveworkshop.com/threads/battle-for-icecrown-glacier.247086/); Dawn of War III
[dead forest](https://store.steampowered.com/app/285190/).

- **Colours:** dead soil `#131716`, dead grass `#1A241F`, bone `#65725D`; accents poison green `#5DFF8A` and violet `#6B4A9A`.
- **Light and sky:** the ground is nearly black, the light comes from the bad things themselves.
- **Paths:** corrupted ground **spreads**: it has a ragged border to healthy ground. Seeing both side by side tells the story.
- **Edge:** black trunks without leaves, close together.
- **Landmarks:** tall, thin, with one bright point each. In Warcraft each green cauldron can be counted from afar.
- **Ground:** cracked soil with bones and roots; mushrooms; pools that glow.
- **Weather on the ground:** low mist that glows near the pools.
- **Units read because** every unit is lighter than the soil.
- **Never:** olive green over everything. When all is green, nothing is poisoned.

## 3. Our maps one by one

Marks, in this order: **I** landscape identity, **C** colour, **L** light, **G** ground, **M** landmarks, **W** weather and effects,
**R** readability.

| Map | I | C | L | G | M | W | R | Sum |
|---|---|---|---|---|---|---|---|---|
| The Black Spire | 5 | 3 | 3 | 3 | 2 | 4 | 3 | 23 |
| Thunderhead Strand | 4 | 3 | 3 | 4 | 4 | 2 | 6 | 26 |
| Windscour Prairie | 4 | 4 | 4 | 4 | 3 | 4 | 4 | 27 |
| Hoarfrost Pass | 6 | 4 | 4 | 4 | 2 | 4 | 5 | 29 |
| The Wheelhouse | 6 | 2 | 4 | 4 | 6 | 3 | 5 | 30 |
| Ironhorse Cut | 6 | 4 | 5 | 5 | 5 | 3 | 4 | 32 |
| Crown Mesa | 5 | 4 | 6 | 4 | 4 | 3 | 7 | 33 |
| Hangmoss Bayou | 6 | 5 | 5 | 4 | 3 | 5 | 5 | 33 |
| Ashfall Caldera | 7 | 5 | 5 | 5 | 4 | 5 | 5 | 36 |
| Bitter Flats | 7 | 6 | 6 | 5 | 4 | 2 | 8 | 38 |
| Sawtooth Gorge | 7 | 5 | 6 | 5 | 5 | 3 | 7 | 38 |
| Longwinter Hollow | 7 | 6 | 7 | 5 | 4 | 4 | 7 | 40 |
| Splitwater | 7 | 7 | 6 | 6 | 5 | 3 | 7 | 41 |
| Badlands | 6 | 6 | 6 | 6 | 5 | 5 | 7 | 41 |

### What the pictures share

Measured over all match pictures of a map: the share of the picture that is orange to yellow-brown.

| Orange-brown share | Maps |
|---|---|
| over 90% | Gorge 99, Crown Mesa 97, Ironhorse 97, Bitter Flats 97, Ashfall 96, **Wheelhouse 91** |
| 70 to 90% | Windscour 86, Badlands 78, **Strand 70** |
| under 60% | Splitwater 52, Bayou 13, Black Spire 6, Longwinter 6, Hoarfrost 2 |

For a desert that is right; Desperados III has 95 to 99% there too. For a mill valley and a storm coast it is wrong.
**Why it happens:** the base sun is orange (`sunColor` 1.0, 0.89, 0.76 in `terrain.json`). `ApplySky` multiplies every
map's own sun with it, so a rose or grey sky still comes out orange. On top come a warm filter and a warm white balance
at noon and at dusk, the same on every map, snow too. Longwinter's snow is blue early in the match and cream at the end.

Also on nearly every map: pale road with two black cracks, round brown camp discs, yellow box outlines on them, dark crop
squares, white bursts, trees at equal distance without a dense heart or a clear edge, groups of brown hoops on the ground
that look like barrel rings.

**The north edge is the same on every map.** The same chain of rocks with the same gap stands behind Badlands, Splitwater, Gorge, Crown
Mesa, Hoarfrost, Longwinter, Strand, Bayou and Spire, only in another colour. Behind it lies an empty plain. A shore should have sea there, a pass
mountains, a bayou more swamp. `RockScape.cs` (the cliff runs outside the edge) needs a different seed and a different kind per country (M).

**What the weather pictures show.** Heat and dust are an orange filter over everything, the exact fault from summary change 1. Fog in the wide
view is one grey without any dark. Snowfall on Badlands leaves the ground brown. Ash cannot be seen; the picture only gets darker and redder. In the
thunderstorm no rain is visible in the picture and the ground is dry; the lightning is two white pipes. The blizzard on Hoarfrost has some ten large
flakes, but its blue light is right and better than the map's normal light. **The twister on the Prairie is the best weather we have:** green-grey light, long
streaks, dark sky. It proves that a cool filter helps: the prairie looks more like grass in the storm than in the sun.

### 1. The Black Spire (23)

- **Idea:** last battle, the covens' city on an island in black water, four causeways.
- **Good:** moat and wall give the clearest layout of all maps. Black trunks. Everybody knows at once: this is the evil place.
- **Weak:** 89% of the picture is yellow-green to green, dark and without any contrast colour. The city is a cross of about 15 to 25 small
  houses on a bare lawn; no spire is to be seen in any picture, not even in the one of the exact middle. The spikes on the wall are single flat cones.
  Undergrowth glows yellow under black trees, as if lit by torches. Black ponds with a white fringe look like holes with lace.
  Causeways are stair-step crosses in bright pine wood.
- **Changes:**
  1. Colour by contrast: ground to near black `#15191A` and `#23271F`, cold violet haze, poison green only for pools and
     windows (`MapLook` Spire, `Atmosphere` HagSky, S).
  2. The spire itself: 5 times as high as a house, in the middle, with one green light; four smaller towers at the gates
     (`BlackSpireView`, L). This is the final battle; it is worth it.
  3. City ground: black paving, roots and bones, no lawn; ragged border where the corruption meets grass (`BlackSpireView`,
     zone painting, M).
  4. Undergrowth to grey-violet; remove the brown hoops between the trees (`MapFlora` Bog, S).
  5. Causeways of black stone, glowing water edge in place of white fringe (M).
  6. Team colours lighter than on other maps, or a pale edge around figures (`UnitView`, S–M).

### 2. Thunderhead Strand (26)

- **Idea:** bare coast under a black storm sky, wide roads, two bays, an island with the Thunderbird.
- **Good:** wide open ground, one reads every unit. The wind-bent trees. The lighthouse and the ship wreck are the best landmarks of all maps, but they stand in the far bays where hardly anybody looks. Driftwood tells of the sea.
- **Weak:** even in the storm picture the ground is dry and no rain is seen. The ground is dry beige with a chalky green stain. White planks lie
  everywhere like dropped matches. The sea is a dark sheet with a hard-edged darker field in it and square crumbs. The
  round ponds are blue plates. The foam round the lighthouse is a ring of white planks, round the rocks a white octagon. Beyond the north edge the sea stops in a straight line. No surf, no cliff, no pier.
- **Changes:**
  1. Wet ground: much darker sand and earth, glints, puddles in the ruts; darkest while it storms (`MapLook` Strand colours
     now, S; the wet value in `DesertGround.shader`, M).
  2. Cold light: warmth 0 for the `Anvil` sky; sand to `#6E6A5C`, grass to `#4A5448` (`Atmosphere.cs`, `MapLook.cs`, S).
  3. Surf: a wide shallow band, moving foam lines, wet sand; soften the hard field and remove the crumbs (`DesertWater`, M).
  4. A third of the driftwood, but in tide lines along the shore (`DesertProps`/`WildFinds`, S).
  5. Move the lighthouse to the beach beside the north road, twice as large, with a turning beam; soft foam in place of the plank ring; a broken pier in the south bay
     (`MapLandmarks`, M).
  6. Low dark cliffs between beach and grass (`FamilyLayouts` and `MapRelief` Strand, L; check paths and balance).

### 3. Windscour Prairie (27)

- **Idea:** golden grass to the horizon, wind across three roads, twisters.
- **Good:** warm afternoon in the early pictures. Bluffs with gaps are a good play idea. The twister light is the best weather of the game.
- **Weak:** there is no grass, only tufts on bare earth. The bluffs look like long bread rolls, sliced flat, eight of them in rows. The grass does not bend
  in the wind. In the storm picture ground, town and trees sink into the same dark grey-brown; the lit fight is all one sees.
  One flat black bird, as large as a tree, looks like a crashed aeroplane.
- **Changes:**
  1. Real grass: knee-high grass in wide drifts beside the roads and in the outer fields, short where people walk; three
     tones `#D8B96A`, `#A88D4E`, `#6F6A3A` (`MapFlora`, `PlantGroups`, `Flora.shader`, L; draw it in chunks and measure).
  2. Until then: paint the field as grass with large light and dark waves that move with the wind (`DesertGround.shader`, M).
  3. Bluffs as grass banks: a soft slope on one side, a crumbling earth edge on the other (`MapRelief` Prairie: more
     slope, more rough, S–M).
  4. Haze pale blue-grey, not yellow; warmth 0.5 (`Atmosphere` YellowHaze, S).
  5. A farm belt: big barn, wind pump at double size, torn fences lying in wind direction (`MapLandmarks`, M).
  6. Birds smaller and higher, with wing shape as on the title screen (`AmbientLife`, S).

### 4. Hoarfrost Pass (29)

- **Idea:** high pass between mountain walls, frozen tarn, blizzard.
- **Good:** one knows at once: winter. Muddy roads read very well. Snow on the trees is good.
- **Weak:** the snow is grey with fine black speckles, like dirty wool. Flat overcast light without shadow. Ice is a net of large
  even honeycombs. The mountains are the
  worst thing in the whole set of pictures: a smooth white sheet where single triangles show striped grey rock, so the slope looks torn. Green elf town and
  green leaf trees without any snow stand in the middle of winter. White bursts on white ground: in two pictures one cannot see the
  fighters at all.
- **Changes:**
  1. **First: mend the mountain.** Each triangle now chooses snow or rock for itself (`SteepNy`, `Rough` in `MapRelief` Hoarfrost). Blend by
     slope and height in the material, use the snow ground shader on the tops, and add ridges (`MapRelief.cs`, M).
  2. Bursts must darken the snow or be coloured on snow maps (change 2 in the summary, S–M).
  3. Snow in blue, two tones, no speckles: `#B8C7D8` in light, `#7F93B4` in shade (`MapLook` Hoarfrost, gravel share in
     `GroundMaterials`, S).
  4. Large patches of dark frozen grass and rock where wind has swept the snow away, about one third of the open ground
     (`MapLook` zones, `DesertZones`, M).
  5. Snow on roofs and on **all** trees; melted dark ring around houses (`Weathered.shader`, `Flora.shader`, M).
  6. Ice: uneven cracks, dark depth, snow blown over it in tongues, a rough bank with ice slabs (`MapRelief.IceTexture`,
     `HazardTerrainView`, S–M).
  7. Groups of ice needles, 2 to 4 people high, at the foot of the walls and at the tarn (`MapLandmarks`, `RockScape`, M).

### 5. The Wheelhouse (30)

- **Idea:** evening fun fair in a green valley: mill pond, gambling floor with a giant wheel, paddle boats, lamps.
- **Good:** the idea is the most original one. Autumn trees and boat are charming. The wheel floor with its
  lamps on the pond is the best centre of any map: one picture and one knows the game.
- **Weak:** the plan says "deep clover green, plum-dark roads, teal water". The picture is mustard, mud-pink and brown.
  The brightness range is the smallest of all maps. The lamps glow at the wheel only and light
  nothing. The five match pictures never show the wheel, so a normal match hardly sees the heart of the map. The boat pond is a square with rounded corners. Stair-step bridges. Tree
  rings like planted hoops. A giant playing card stands in the meadow without reason.
- **Changes:**
  1. Warmth 0.2, less rose in the filter; check that the meadow really is green on screen, about `#4E6A3C` in light
     (`Atmosphere.cs` Gaslight, `MapLook.cs`, S). The biggest win for the least work in the whole review.
  2. True evening: dim blue-violet ambient, lamps on posts along both roads with warm pools of light (`Atmosphere`,
     `FrontierView`, M). Light pools as painted ground glow, not as real lights, for the 60 fps.
  3. Straight bridges with rails and strings of lamps (M, shared with Splitwater).
  4. Pull people to the middle: signs, bunting and a plank road from each lane to the wheel; the wheel twice as high so that
     one sees it from the road (`FrontierView`, M).
  5. Shore, reeds and lilies at the pond; round the square boat basins (`FrontierLayouts`, `MapFlora`, M).

### 6. Ironhorse Cut (32)

- **Idea:** three rail beds are the three roads; a night freight drives through; slate canyon.
- **Good:** the rails are the best "road" of all maps: with ballast, sleepers and shadows. Water tower and loading ruins fit.
- **Weak:** dark brown on brown on brown, 97% warm, although the plan was blue-grey slate. No canyon: five long loaves lie in a
  bush field. Their tops are flat, with odd grey zigzag stripes at the edge. The rock towers are hexagon posts with a honeycomb lid. The trestles are stair-step sheets over dry yellow
  sand. Ruins are black pipes on a flat brown shape. The last pictures are so dark red that brown figures disappear.
- **Changes:**
  1. Slate blue rock and cinder-grey ground beside the rails, sage in silver-green; warmth 0.5 (`MapLook` Ironhorse,
     `Atmosphere` CoalDusk, S).
  2. A real cut: long unbroken walls close to the beds, 2 to 3 times as high as now, with the gaps staying where they are
     (`FrontierLayouts`, `MapRelief` Ironhorse, L; or as scenery only on tiles that are blocked now, M).
  3. A true trestle over the wash, 2 people deep, after the lesson in 2.9 (`FrontierView`, M).
  4. Signals with red and green lamps, steam and smoke over the beds, coal heaps (`FrontierView`, S–M).
  5. Two thirds of the bushes; keep them away from the beds (`MapFlora` density, S).

### 7. Crown Mesa (33)

- **Idea:** two roads round a great mesa, a slot canyon through its crown.
- **Good:** the best evening light of the desert maps: long blue shade, amber ground. Red strata on the cliff.
- **Weak:** the mesa is the star and its top is an empty beige sheet with six potatoes on it. The standing stones are small bent
  planks. The rock arch is a stack of folded paper boxes. The slot is a smooth pale trench with a black line beside it. From the road one sees the wall as a thin red band; the
  thing is not "great". The woods are pines, which do not say "mesa".
- **Changes:**
  1. The top: benches, cracks, scrub, dead trees, an old camp or cliff houses at the rim (`MapRelief` Crown, `RockScape`,
     `MapLandmarks`, M).
  2. Wall twice as high towards the middle, with columns standing in front and rubble at the foot. Check that it hides
     no units: the camera looks from the south, so raise the north side more (M).
  3. The slot as a red gorge: dark floor, light from above, hanging plants (`MapTerrainView`, M).
  4. Stone crown 3 times as large, as a silhouette on the top (`MapLandmarks`, S).
  5. Juniper and saguaro in place of half of the pines (`MapFlora` Mesa, S).

### 8. Hangmoss Bayou (33)

- **Idea:** night in the swamp, thickets as walls, black water, monsters.
- **Good:** the densest wood of all; one feels shut in. The road is easy to follow. Boss island in the pond is a strong place.
- **Weak:** no night: it looks like a cloudy afternoon. No swamp: dry earth with bushes at equal distance and a few round ponds.
  The rock walls carry green paper crowns with flat sides, the last piece of the old look and the ugliest detail in the game now. No
  hanging moss that one could see. The slough simply ends in the middle of the wood with a rounded cap. Fog turns the picture into one grey (saturation 0.06, no dark at all).
- **Changes:**
  1. Remove the faceted crowns; use real trees and vines on the thicket rock (`HazardTerrainView` thicket, S–M).
  2. True night: blue-green, a third darker, lamps on posts at the fords and in the towns, fireflies (`Atmosphere` BogMoon,
     M). Figures need the pale moon edge.
  3. More water: ponds joined to long arms beside the roads; shallow reed belts on tiles that are blocked now
     (`FamilyLayouts`, M–L; check paths).
  4. Shore after lesson 2.5: mud, reeds, lilies, roots (`MapTerrainView`, `MapFlora`, M).
  5. Giant cypresses, 3 times as high as the bushes, with hanging moss, one group per screen (`MapFlora`, M).
  6. Fog lies low over water and in the wood and leaves the roads clearer; keep dark tones (`WeatherView` Fog grade, S).

### 9. Ashfall Caldera (36)

- **Idea:** crater with gates, lava around the gold, ash rain.
- **Good:** the strongest mood after Bitter Flats. Dark ground, light road, small glowing vents. Lamps in the town at last.
- **Weak:** lava is a dark lozenge with a yellow honeycomb net and a hard rim; it gives no light to its surroundings. The crater
  rock has flat faceted tops, the cone is a folded paper hat. The ring rock round the bowl is a smooth brown sausage. Orange hoops lie at the feet of the trees and look like a mistake. All
  the rest is one red-brown. The ash weather makes the picture darker and redder; no ash is seen. The brown town disappears on the brown ground.
- **Changes:**
  1. Lava: rivers with a broad orange-red body, dark crust islands, yellow only in the middle, slow flow; a wide soft orange
     glow on the ground next to it and on the cliff (`HazardTerrainView`, `LavaGlow`, M).
  2. Cold against hot: sky light and shade blue-violet, ash grey `#454254`; orange only from the lava (`Atmosphere`
     RedSmoke, `MapLook` Caldera, S).
  3. New crater tops: use the ground shader for the caps like the other mesas, black broken rock; a real cone with smoke
     (`MapRelief` Caldera `GroundCaps`, `MapLandmarks`, S–M).
  4. Remove the hoops (S).
  5. Ash lies: grey tops on rocks, roofs and wagons; foot tracks in it (part of change 3, M).
  6. Make lava bigger where it is only a small pool: two rivers down from the rim (`FamilyLayouts`, M; it burns units, so test).

### 10. Bitter Flats (38)

- **Idea:** white salt pan in the middle, long roads around it, ghost town, railway.
- **Good:** the salt is unlike every other map. Units read best here. Pale rock at the edge is good.
- **Weak:** the salt is tan (`#D8C5AA`), not white, so there is no glare. The cracks are thin brown lines without height. The
  ghost town is knee-high wall stumps in a clean grid, like a floor plan. A large part of the middle is empty, with one dry orange
  dune patch. Heat is not visible in a still picture. With the heat weather on, the whole picture turns yellow-orange. The great skeleton is good, but thin and pale on pale ground.
- **Changes:**
  1. White salt `#E8E6E0` with blue shade, brown only at the rim (`MapLook` Flats, `Atmosphere` Glare with warmth 0.4, S).
  2. Raised salt edges: crack plates with small ridges, ring by ring towards the middle; a shallow pool of mirror water in the
     centre (`GroundMaterials` or `DesertGround.shader`, M).
  3. Ghost town: 6 to 8 real broken houses, man-high walls, roof beams, a church tower (`MapTerrainView.RuinWalls`,
     `MapLandmarks`, M).
  4. Skeleton and salt wagons at double size beside the paths, with dark shade (S).
  5. Heat as shimmer and hard white light, not as an orange filter (`WeatherView` Heat grade, S).
  6. Dunes with a wind edge and shadow, not a flat orange stain (`MapRelief`/zone relief, M).

### 11. Sawtooth Gorge (38)

- **Idea:** one wide road down a red canyon.
- **Good:** the cliff in the first picture is the best rock in the game: layers, height, shade, boulders on the rim. The road is wide and
  clear. The camp has life.
- **Weak:** the ground is one red-brown, the same as the rock (99% warm, saturation the highest). Away from the wall it is no gorge
  at all. The last picture has a large smooth striped sheet, a patch without texture. The rock is so dark red that it looks like
  liver in shade. Yellow-green bushes fight with the red. Seen from above the walls are two dotted lines of equal boxes. The rock arch and the rock towers
  are the old look: flat paper sides.
- **Changes:**
  1. The bare sheet: paint ruin and dune floors into the ground (`DriftInGround = true` and the same for ruin floors,
     `MapLook` Gorge, `MapTerrainView` Patch, S). Crown Mesa, Ironhorse and Hoarfrost gain too.
  2. Pale floor against red wall: floor `#DDBA90`, rock lighter in the sun `#C19771` and `#A96D51` (`MapLook`, `MapRelief`, S).
  3. Rock families and rubble at the wall's foot, and columns on the outer passes (`RockScape`, M).
  4. A thin green line of water in the side pass with real green around it: the second colour (`FamilyLayouts`, M).
  5. Wooden stairs, ladders and a rope bridge on the walls, scenery only (`MapLandmarks`, M).

### 12. Longwinter Hollow (40)

- **Idea:** snowed in; ploughed roads are fast, a frozen creek is the short cut.
- **Good:** the best light of all: low sun, long blue shadows on snow. This is close to the Warcraft lesson. The creek reads well.
- **Weak:** the "rock" is one square ice cube with rounded corners in the wood. **Cause:** `MapRelief.For` has no entry for
  Longwinter, so the desert's default rock is used. Bayou, Black Spire, Bitter Flats and Splitwater have none either. Ice is the same
  honeycomb, and the creek breaks off with round ends at the road. A lot of clean snow without anything. At the end the snow is cream-coloured. The blue shadows are weaker then too.
- **Changes:**
  1. Own rock for Longwinter: snowed-in boulders and icy ledges, not a cube (`MapRelief.cs`, S).
  2. Warmth 0.2, so the snow stays blue to the end; let dusk go violet (`Atmosphere`, S).
  3. Snow relief: drifts with a wind edge and blue shade against fences, trees and houses, tracks beside the roads, ploughed
     banks (`DesertGround.shader` relief, M).
  4. Dark patches of grass and earth under the trees (M, shared with Hoarfrost).
  5. Life against the cold: smoking chimneys, windows with light, a snowed-in train or sawmill (`MapLandmarks`, `TownLife`, M).

### 13. Splitwater (41)

- **Idea:** a river cuts the map; bridges and fords decide.
- **Good:** the best palette: green, autumn orange, pale road, blue water. The old steamer on the river is lovely and well visible. The river gives each picture a direction.
- **Weak:** the bridge is a plank carpet with steps, without rail or height. The river has the same width everywhere, two equal grey
  lines beside it and dark blue lozenges between the fords, like swimming pools. The ford hardly differs from water. Late in the match
  the green turns to mustard.
- **Changes:**
  1. Two real bridges with rails, posts and a clear road onto them (M).
  2. Shore: gravel banks inside the bends, reeds, fallen trunks, stones with foam; fords with visible stones and white
     water (`MapTerrainView`, `DesertWater`, `MapFlora`, M).
  3. Water greener and lighter near the shore: `#3F8A6A` to `#24504A` (`MapLook`, S).
  4. Warmth 0.4, so the green stays (S).
  5. A water mill with a turning wheel at the middle ford (`MapLandmarks`, M).

### 14. Badlands (41)

- **Idea:** the home map: three lanes, railway in the dry river, desert with scrub.
- **Good:** town, woods, rail and red cliffs at the edge fit together. Clear light and shade. Nothing disturbs.
- **Weak:** nothing one would tell a friend about. The middle is a bush field; the dry river is only a slope beside the rails.
  The water tower is good, but stands deep in the wood where no road shows it. Fog makes one flat grey: in that picture one can hardly play.
- **Changes:**
  1. One big sign of the map: a rock arch or a high wooden railway bridge where the main street crosses the rails
     (`MapLandmarks`, `RailBed`, M–L).
  2. A real arroyo: cut banks, cracked mud, stones, a few green spots (`MapRelief`/`WorldGround`, M).
  3. Bushes in groups with clearings; dense heart, thin edge (`MapFlora` spacing, S–M).
  4. Fog that keeps dark tones and thins around units (`WeatherView` Fog, S).
  5. Pale sand near the road, red gravel at the cliffs, so that one sees where one is (`MapLook` zones, S).

## 4. Order of work

1. **One day, all maps:** warmth share, white bursts, ruin and dune floors, own rock for Longwinter, the Hoarfrost tops, hoops and birds, colours of Wheelhouse,
   Spire, Strand and both snow maps. Then new match pictures and new marks.
2. **One week:** bridges, shores, wet ground, lava, camp sites, roads per map.
3. **After that, one map at a time with one large landmark each:** Spire first (final battle), then Strand, Prairie, Badlands.

Test for each step: put the new picture next to the source named in the lesson, at the same size. Then ask someone who does not know the
map: "Where is this?" If the answer is not the map's idea, it is not finished. Every step keeps the 60 fps floor (`PERF-TARGET.md`).
