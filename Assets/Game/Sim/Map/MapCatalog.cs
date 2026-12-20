namespace AgeOfVillages.Sim
{
    /// <summary>Maps round: a layout's name, one-line description and feature chips, for the map picker.</summary>
    public sealed class MapInfo
    {
        public MapLayout Layout;
        public string Name, Line;
        public string[] Chips;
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
            MapLayout.OneLane, MapLayout.ThreeLanes,
        };

        static readonly MapInfo[] Family =
        {
            new MapInfo
            {
                Layout = MapLayout.Splitwater, Name = "Splitwater",
                Line = "A living river splits the badlands: hold the two bridges, wade the middle ford, or sneak over the side fords.",
                Chips = new[] { "3 lanes", "River", "2 bridges", "Fords", "Boss on a sandbar" },
            },
            new MapInfo
            {
                Layout = MapLayout.SawtoothGorge, Name = "Sawtooth Gorge",
                Line = "One wide road down a red canyon; gaps in the walls lead out to side passes and the camps.",
                Chips = new[] { "1 lane", "Mesa walls", "Side passes", "Dunes", "Wreck for cover" },
            },
            new MapInfo
            {
                Layout = MapLayout.BitterFlats, Name = "Bitter Flats",
                Line = "Two long trails round a white salt pan. The rich camps, the ghost town and the railway are all out in the middle, inside a belt of dunes.",
                Chips = new[] { "2 long lanes", "Contested middle", "Ghost town cover", "Dune belt", "Train" },
            },
            new MapInfo
            {
                Layout = MapLayout.CrownMesa, Name = "Crown Mesa",
                Line = "Two roads ring a great mesa with big camps at its foot; a slot canyon through its crown lets heroes cut across.",
                Chips = new[] { "2 lanes", "Central mesa", "Rich camps", "Slot canyon", "Ruins" },
            },
            // Weather maps round. Each is drawn for one weather (the mechanism that sets it is not here):
            // HoarfrostPass snow, ThunderheadStrand a thunderstorm, WindscourPrairie a hurricane, AshfallCaldera ash.
            new MapInfo
            {
                Layout = MapLayout.HoarfrostPass, Name = "Hoarfrost Pass",
                Line = "A high pass between two mountain walls. Two short roads run either side of a frozen tarn, and every camp is a short walk from one of them.",
                Chips = new[] { "2 short lanes", "Mountain walls", "Frozen tarn", "Snowdrifts", "Close camps" },
            },
            new MapInfo
            {
                Layout = MapLayout.ThunderheadStrand, Name = "Thunderhead Strand",
                Line = "Bare shore under a black sky: three wide roads far apart, no trees to hide in, and the Thunderbird out on a tidal island you wade to.",
                Chips = new[] { "3 wide lanes", "Open ground", "Two bays", "Shallows", "Boss on an island" },
            },
            new MapInfo
            {
                Layout = MapLayout.WindscourPrairie, Name = "Windscour Prairie",
                Line = "Three straight roads side by side across the wind, parted by low bluffs with gaps to slip through; the camps lie out beyond the tree lines.",
                Chips = new[] { "3 straight lanes", "Bluff lines", "Gaps", "Shelterbelts", "Outer camps" },
            },
            new MapInfo
            {
                Layout = MapLayout.AshfallCaldera, Name = "Ashfall Caldera",
                Line = "Both roads squeeze through gates in a crater rim and cross the bowl, where the Thunderbird and the gold are. Hold a gate and you hold the road.",
                Chips = new[] { "2 short lanes", "Crater rim", "4 gates", "Boss in the bowl", "Ash drifts" },
            },
        };

        /// <summary>The family layout's words, or null for Badlands and the old layouts (their words live in the menu text).</summary>
        public static MapInfo Info(MapLayout layout)
        {
            foreach (var m in Family) if (m.Layout == layout) return m;
            return null;
        }
    }
}
