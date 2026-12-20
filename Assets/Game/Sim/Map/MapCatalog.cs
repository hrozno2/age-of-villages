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
                Line = "Two far trails round a wide salt flat, a ghost town in the middle and the railway across it.",
                Chips = new[] { "2 lanes", "Open middle", "Ghost town", "Dune ridges", "Train" },
                Weather = "heat", // a salt flat under a hard sun
            },
            new MapInfo
            {
                Layout = MapLayout.CrownMesa, Name = "Crown Mesa",
                Line = "Two roads ring a great mesa; a slot canyon through its crown lets heroes cut across.",
                Chips = new[] { "2 lanes", "Central mesa", "Slot canyon", "Ruins", "Boss" },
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

        /// <summary>Whether the setup can offer this weather: it is in the defs and comes on at some time.</summary>
        public static bool Offered(GameDefs d, string id)
        {
            if (string.IsNullOrEmpty(id) || d == null || d.weather == null || d.weather.weather == null) return false;
            foreach (var w in d.weather.weather) if (w != null && w.id == id && w.onTicks > 0) return true;
            return false;
        }
    }
}
