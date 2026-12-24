namespace AgeOfVillages.Sim
{
    /// <summary>Tile coordinates.</summary>
    public struct TilePos
    {
        public int X, Y;
        public TilePos(int x, int y) { X = x; Y = y; }
    }

    /// <summary>Position in milli-tiles (1 tile = 1000).</summary>
    public struct Vec2i
    {
        public int X, Y;
        public Vec2i(int x, int y) { X = x; Y = y; }
    }

    public static class Geo
    {
        public const int Tile = 1000;

        /// <summary>Squared distance in milli-tiles. long: a 96-tile map overflows int when squared.</summary>
        public static long DistSq(Vec2i a, Vec2i b)
        {
            long dx = a.X - b.X, dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }

        public static Vec2i TileCenter(TilePos p)
        {
            return new Vec2i(p.X * Tile + Tile / 2, p.Y * Tile + Tile / 2);
        }

        /// <summary>The integer square root: the largest r with r * r not above v; 0 for v of 0 or less.</summary>
        internal static long Sqrt(long v)
        {
            if (v <= 0) return 0;
            long r = (long)System.Math.Sqrt(v);
            while (r * r > v) r--;
            while ((r + 1) * (r + 1) <= v) r++;
            return r;
        }
    }
}
