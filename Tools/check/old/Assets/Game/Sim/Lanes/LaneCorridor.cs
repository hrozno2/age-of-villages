namespace AgeOfVillages.Sim
{
    /// <summary>
    /// A lane's corridor: the band of tiles within a half-width of the lane's waypoint line. A lane's flow field costs
    /// more outside its corridor, so creeps keep to their lane and come back to it after a chase.
    /// </summary>
    public static class LaneCorridor
    {
        /// <summary>
        /// True when tile (x, y) lies within halfWidth tiles of any segment of the lane's waypoints (of the one
        /// waypoint, for a lane of one). False for a lane out of range. Integer only.
        /// </summary>
        public static bool Contains(MapDef map, int lane, int x, int y, int halfWidth)
        {
            if (lane < 0 || lane >= map.Lanes.Length) return false;
            var w = map.Lanes[lane].Waypoints;
            if (w == null || w.Length == 0) return false;
            long hw2 = (long)halfWidth * halfWidth;
            if (w.Length == 1) return DistSq(w[0], x, y) <= hw2;
            for (int k = 0; k + 1 < w.Length; k++)
                if (NearSegment(w[k], w[k + 1], x, y, hw2)) return true;
            return false;
        }

        /// <summary>The lane's corridor over the whole map, row-major, for the rules' half-width; made once per match.</summary>
        internal static bool[] Mask(MatchState s, GameDefs d, int lane)
        {
            var cache = FlowFieldCache.Of(s, d);
            var mask = cache.Corridors[lane];
            if (mask != null) return mask;
            var map = s.Map;
            mask = new bool[map.Width * map.Height];
            int halfWidth = Stream.On(s) ? 2 : d.lane.corridorHalfWidth; // the stream keeps to the middle of the trail (Stream.Side)
            for (int y = 0, i = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++, i++)
                    mask[i] = Contains(map, lane, x, y, halfWidth);
            cache.Corridors[lane] = mask;
            return mask;
        }

        // With a, b the ends and p the tile: L2 = |b - a|^2, t = (p - a).(b - a). Before a or past b the nearest end
        // decides; between them the squared cross product against halfWidth^2 * L2.
        static bool NearSegment(TilePos a, TilePos b, int x, int y, long hw2)
        {
            long bx = b.X - a.X, by = b.Y - a.Y, px = x - a.X, py = y - a.Y;
            long l2 = bx * bx + by * by;
            long t = px * bx + py * by;
            if (t <= 0) return px * px + py * py <= hw2;
            if (t >= l2) return DistSq(b, x, y) <= hw2;
            long cross = bx * py - by * px;
            return cross * cross <= hw2 * l2;
        }

        static long DistSq(TilePos a, int x, int y)
        {
            long dx = x - a.X, dy = y - a.Y;
            return dx * dx + dy * dy;
        }
    }
}
