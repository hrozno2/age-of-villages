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

        /// <summary>The square root, rounded down.</summary>
        internal static long ISqrt(long v)
        {
            if (v <= 0) return 0;
            long r = (long)System.Math.Sqrt(v);
            while (r * r > v) r--;
            while ((r + 1) * (r + 1) <= v) r++;
            return r;
        }
    }

    /// <summary>The ground a building stands on, looked up once to measure many points against it.</summary>
    internal struct Footprint
    {
        public readonly int Left, Right;
        readonly int top, bottom;

        public Footprint(GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            Left = b.Origin.X * Geo.Tile; top = b.Origin.Y * Geo.Tile;
            Right = Left + def.width * Geo.Tile; bottom = top + def.height * Geo.Tile;
        }

        /// <summary>From the point to its nearest point (see MovementSystem.NearestPoint), squared; 0 inside.</summary>
        public long DistSq(Vec2i p)
        {
            long dx = p.X < Left ? Left - p.X : p.X > Right ? p.X - Right : 0, dy = p.Y < top ? top - p.Y : p.Y > bottom ? p.Y - bottom : 0;
            return dx * dx + dy * dy;
        }
    }
}
