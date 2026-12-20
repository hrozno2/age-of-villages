namespace AgeOfVillages.Sim
{
    /// <summary>A straight line of the map, tile centre to tile centre.</summary>
    public struct MapLine
    {
        public TilePos From, To;
        public MapLine(int x0, int y0, int x1, int y1) { From = new TilePos(x0, y0); To = new TilePos(x1, y1); }
    }

    /// <summary>
    /// Map events round: where a layout's event happens. Event is the id of its rules in defs.json "mapEvents". What
    /// the lines mean depends on the event's kind: a sweep runs down them (one a run in turn, or all at once), a prize
    /// travels them, strikes are aimed along them, and a closure shuts the ground within Radius tiles of them.
    /// </summary>
    public sealed class MapEventSite
    {
        public string Event;
        public MapLine[] Lines = new MapLine[0];
        public int Radius;
        /// <summary>Where to look to see it (the cutscene's camera, the minimap ping).</summary>
        public TilePos Focus;
    }

    /// <summary>
    /// Map events round: each family layout's event, in map coordinates (halls at 12,12 and 113,113; the middle line,
    /// as far from both, is x + y = 127). Every site is its own mirror through the map's centre, or takes turns
    /// between a line and its mirror, so neither town is favoured. Badlands and Bitter Flats have the railway
    /// instead; OneLane and ThreeLanes have nothing.
    /// </summary>
    public static class MapEventSites
    {
        static readonly MapEventSite[] None = new MapEventSite[0];

        public static MapEventSite[] For(MapLayout layout)
        {
            switch (layout)
            {
                // A flash flood down the river: the fords are swept (the bridges stand clear), from either end in turn.
                case MapLayout.Splitwater:
                    return One("flashFlood", 63, 63, 0, new MapLine(6, 121, 121, 6), new MapLine(121, 6, 6, 121));
                // A rockslide shuts the canyon road at its middle; the side passes stay open.
                case MapLayout.SawtoothGorge:
                    return One("rockslide", 63, 63, 2, new MapLine(46, 81, 81, 46));
                // The payroll stage runs the middle line through the slot canyon, across both roads, either way in turn.
                case MapLayout.CrownMesa:
                    return One("payrollCoach", 63, 63, 0, new MapLine(40, 87, 87, 40), new MapLine(87, 40, 40, 87));
                // An avalanche off the west wall over the west road to the tarn; next time off the east wall.
                case MapLayout.HoarfrostPass:
                    return One("avalanche", 52, 74, 0, new MapLine(42, 84, 58, 68), new MapLine(84, 42, 68, 58));
                // A storm tide comes up both beaches at once, over the outer roads where they round the bays.
                case MapLayout.ThunderheadStrand:
                    return One("stormTide", 32, 94, 0, new MapLine(22, 105, 37, 90), new MapLine(105, 22, 90, 37));
                // Buffalo run the middle line through the gaps in the bluffs, across all three roads, either way in turn.
                case MapLayout.WindscourPrairie:
                    return One("stampede", 63, 63, 0, new MapLine(20, 107, 107, 20), new MapLine(107, 20, 20, 107));
                // The mountain throws lava bombs at the two roads where they cross the bowl.
                case MapLayout.AshfallCaldera:
                    return One("lavaBombs", 63, 63, 0, new MapLine(40, 64, 63, 87), new MapLine(64, 40, 87, 63));
                // The creek ice breaks up from end to end, then freezes over again.
                case MapLayout.LongwinterHollow:
                    return One("iceBreak", 63, 63, 7, new MapLine(27, 100, 100, 27));
                // Marsh lights rise along the middle stretch of both roads.
                case MapLayout.HangmossBayou:
                    return One("marshLights", 44, 83, 0, new MapLine(38, 58, 44, 83), new MapLine(44, 83, 69, 89),
                        new MapLine(58, 38, 83, 44), new MapLine(83, 44, 89, 69));
            }
            return None;
        }

        static MapEventSite[] One(string id, int fx, int fy, int radius, params MapLine[] lines)
        {
            return new[] { new MapEventSite { Event = id, Focus = new TilePos(fx, fy), Radius = radius, Lines = lines } };
        }
    }
}
