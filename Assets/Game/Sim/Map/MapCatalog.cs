namespace AgeOfVillages.Sim
{
    /// <summary>Maps round: a layout's name, one-line description and feature chips, for the map picker.</summary>
    public sealed class MapInfo
    {
        public MapLayout Layout;
        public string Name, Line;
        public string[] Chips;
        /// <summary>
        /// Weather mechanics round: the id of the weather (defs.json "weather") a skirmish on this layout starts with
        /// until the player picks another; null or empty for clear skies.
        /// </summary>
        public string Weather;
    }

    /// <summary>
    /// Maps round: the layouts a skirmish can be played on, in picker order (Badlands first, then its family, then
    /// the old test maps), and the family's names and lines. The old layouts' words stay in the menu's own text.
    /// </summary>
    public static class MapCatalog
    {
        public static readonly MapLayout[] Menu =
        {
            MapLayout.Badlands, MapLayout.Splitwater, MapLayout.SawtoothGorge, MapLayout.BitterFlats, MapLayout.CrownMesa,
            MapLayout.HoarfrostPass, MapLayout.ThunderheadStrand, MapLayout.WindscourPrairie, MapLayout.AshfallCaldera,
            MapLayout.LongwinterHollow, MapLayout.HangmossBayou, MapLayout.IronhorseCut, MapLayout.Wheelhouse,
            MapLayout.OneLane, MapLayout.ThreeLanes,
        };

        static readonly MapInfo[] Family =
        {
            new MapInfo
            {
                Layout = MapLayout.Splitwater, Name = "Splitwater",
                Line = "A living river splits the badlands: hold the two bridges, wade the middle ford, or sneak over the side fords.",
                Chips = new[] { "3 trails", "River", "2 bridges", "Fords", "Boss on a sandbar" },
            },
            new MapInfo
            {
                Layout = MapLayout.SawtoothGorge, Name = "Sawtooth Gorge",
                Line = "One wide road down a red canyon; gaps in the walls lead out to side passes and the camps.",
                Chips = new[] { "1 trail", "Mesa walls", "Side passes", "Dunes", "Wreck for cover" },
            },
            new MapInfo
            {
                Layout = MapLayout.BitterFlats, Name = "Bitter Flats",
                Line = "Two long trails round a white salt pan. The rich camps, the ghost town and the railway are all out in the middle, inside a belt of dunes.",
                Chips = new[] { "2 long trails", "Contested middle", "Ghost town cover", "Dune belt", "Train" },
                Weather = "heat", // a salt flat under a hard sun
            },
            new MapInfo
            {
                Layout = MapLayout.CrownMesa, Name = "Crown Mesa",
                Line = "Two roads ring a great mesa with big camps at its foot; a slot canyon through its crown lets heroes cut across.",
                Chips = new[] { "2 trails", "Central mesa", "Rich camps", "Slot canyon", "Ruins" },
            },
            // Weather maps: each is drawn for the weather it declares, which a skirmish on it starts with by default.
            new MapInfo
            {
                Layout = MapLayout.HoarfrostPass, Name = "Hoarfrost Pass",
                Line = "A high pass between two mountain walls. Two short roads run either side of a frozen tarn you can cross on the ice, and every camp is a short walk from one of them.",
                Chips = new[] { "2 short trails", "Mountain walls", "Ice to cross", "Snowdrifts", "Close camps" },
                Weather = "snow", // a pass that blizzards close
            },
            new MapInfo
            {
                Layout = MapLayout.ThunderheadStrand, Name = "Thunderhead Strand",
                Line = "Bare shore under a black sky: three wide roads far apart, no trees to hide in, and the Thunderbird out on a tidal island you wade to. Plant Lightning Rods, and keep out of the fords while it storms.",
                Chips = new[] { "3 wide trails", "Open ground", "Two bays", "Shallows", "Boss on an island" },
                Weather = "thunder", // open shore, nowhere to hide from lightning
            },
            new MapInfo
            {
                Layout = MapLayout.WindscourPrairie, Name = "Windscour Prairie",
                Line = "Three straight roads side by side across the wind, parted by low bluffs with gaps to slip through; the camps lie out beyond the tree lines.",
                Chips = new[] { "3 straight trails", "Bluff lines", "Gaps", "Shelterbelts", "Outer camps" },
                Weather = "twister", // the wind crosses all three roads
            },
            new MapInfo
            {
                Layout = MapLayout.AshfallCaldera, Name = "Ashfall Caldera",
                Line = "Both roads squeeze through gates in a crater rim and cross the bowl, where the great monster sits and lava rings the gold. Hold a gate and you hold the road.",
                Chips = new[] { "2 short trails", "Crater rim", "4 gates", "Boss in the bowl", "Lava round the gold" },
                Weather = "ash", // the mountain is still smoking
            },
            // Hazards round: a snowed-in map and a night swamp.
            new MapInfo
            {
                Layout = MapLayout.LongwinterHollow, Name = "Longwinter Hollow",
                Line = "Snowed in to the eaves. Only the three ploughed roads and a few cleared yards are quick going; the frozen creek is the fast way between them, and firewood is a long haul.",
                Chips = new[] { "3 ploughed trails", "Deep snow", "Frozen creek", "Scarce wood", "Boss up the creek" },
                Weather = "snowfall", // quiet, heavy snow: everything takes longer
            },
            new MapInfo
            {
                Layout = MapLayout.HangmossBayou, Name = "Hangmoss Bayou",
                Line = "Night in the swamp. Two crooked roads between thickets nobody walks through, a black slough to ford before each town, and things in the trees that are worse than coyotes.",
                Chips = new[] { "2 twisting trails", "Night", "Thickets", "Fords", "Swamp monsters" },
                Weather = "fog", // it never quite lifts down here
            },
            // Content wave: the railway canyon and the gambling hall.
            new MapInfo
            {
                Layout = MapLayout.IronhorseCut, Name = "Ironhorse Cut",
                Line = "Three rail beds down one canyon, and every one of them is a road. The night freight takes the middle line unless somebody throws the switch, so build a Switch House and send it where the enemy stands.",
                Chips = new[] { "3 rail trails", "Night freight", "Switch House", "Cuttings", "Trestles" },
                Weather = "dust", // cinders and blown sand down the cut
            },
            new MapInfo
            {
                Layout = MapLayout.Wheelhouse, Name = "The Wheelhouse",
                Line = "Two long roads round a gambling hall on a mill pond, with the Thunderbird in the middle of the floor. Every time it falls the great Wheel turns and one of six things happens to everyone.",
                Chips = new[] { "2 long trails", "The Wheel", "6 events", "Mill pond", "Boss at the hub" },
            },
            // Not in Menu: only the campaign's final battle is fought here.
            new MapInfo
            {
                Layout = MapLayout.BlackSpire, Name = "The Black Spire",
                Line = "The covens' city on its island of black water. Four roads, four causeways, and no way in that one town can hold open alone.",
                Chips = new[] { "5 towns", "4 against 1", "Black water", "Causeways", "Built city" },
            },
        };

        /// <summary>The family layout's words, or null for Badlands and the old layouts (their words live in the menu text).</summary>
        public static MapInfo Info(MapLayout layout)
        {
            foreach (var m in Family) if (m.Layout == layout) return m;
            return null;
        }

        /// <summary>
        /// Weather mechanics round: the weather id a layout is designed around, or "" for clear skies. A layout declares
        /// it with <see cref="MapInfo.Weather"/> in its <see cref="Family"/> entry; Badlands and the two old test maps
        /// have no entry and are clear.
        /// </summary>
        public static string DefaultWeather(MapLayout layout)
        {
            var info = Info(layout);
            return info == null || string.IsNullOrEmpty(info.Weather) ? "" : info.Weather;
        }

        /// <summary>
        /// The weather a skirmish on a layout starts with: the player's own pick ("" for clear) when it was made for
        /// this layout (<paramref name="pickedFor"/> is the layout's name), else the layout's default. An id today's
        /// defs do not offer (unknown, or one that never comes on) counts as clear. Never null.
        /// </summary>
        public static string StartWeather(GameDefs d, MapLayout layout, string picked, string pickedFor)
        {
            string id = pickedFor == layout.ToString() ? picked : DefaultWeather(layout);
            return Offered(d, id) ? id : "";
        }

        /// <summary>The layouts the setup offers: defs.json maps.offered in its order (unknown names skipped), or every
        /// layout of <see cref="Menu"/> when the list is missing or empty.</summary>
        public static System.Collections.Generic.List<MapLayout> Picker(GameDefs d)
        {
            var list = new System.Collections.Generic.List<MapLayout>();
            if (d != null && d.maps != null && d.maps.offered != null)
                foreach (var name in d.maps.offered)
                    if (System.Enum.TryParse(name, out MapLayout l) && System.Array.IndexOf(Menu, l) >= 0 && !list.Contains(l)) list.Add(l);
            if (list.Count == 0) list.AddRange(Menu);
            return list;
        }

        /// <summary>A map's own weather, which every match on it plays (the setup no longer picks one): defs.json
        /// maps.weather, else the layout's designed <see cref="DefaultWeather"/>; "" for clear skies. Never null.</summary>
        public static string Weather(GameDefs d, MapLayout layout)
        {
            string id = DefaultWeather(layout);
            if (d != null && d.maps != null && d.maps.weather != null)
                foreach (var w in d.maps.weather) if (w != null && w.map == layout.ToString()) id = w.weather;
            return Offered(d, id) ? id : "";
        }

        /// <summary>Whether the setup can offer this weather: it is in the defs and comes on at some time.</summary>
        public static bool Offered(GameDefs d, string id)
        {
            if (string.IsNullOrEmpty(id) || d == null || d.weather == null || d.weather.weather == null) return false;
            foreach (var w in d.weather.weather) if (w != null && w.id == id && w.onTicks > 0) return true;
            return false;
        }
    }
}
