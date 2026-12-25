namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Where the Badlands' resource points lie (gathering round). Player 0's thirteen are authored here and turned half a
    /// circle for player 1's: three small ones in the base on its authored ground (the fertile patch, the forest's
    /// edge, the gold veins), four richer ones just outside it, four in the badlands wedges and two gold veins by the
    /// arroyo. Every point keeps at least nine tiles from a neutral camp. Outside the bases each claim area is cleared
    /// of forest and dressed for its kind (fertile soil, a gold vein, or forest round it); the bases are left as authored.
    /// </summary>
    public static class ResourcePointLayout
    {
        const int B = MapGenerator.BadlandsSize - 1;

        static readonly ResourcePoint[] PlayerZero =
        {
            P(6, 18, Resource.Food, 0), P(20, 4, Resource.Wood, 0), P(21, 17, Resource.Gold, 0),
            P(24, 34, Resource.Food, 1), P(34, 24, Resource.Wood, 1), P(5, 42, Resource.Gold, 1), P(42, 5, Resource.Food, 1),
            P(20, 62, Resource.Wood, 2), P(62, 20, Resource.Gold, 2), P(40, 56, Resource.Food, 2), P(56, 40, Resource.Wood, 2),
            P(36, 84, Resource.Gold, 3), P(84, 36, Resource.Gold, 3),
        };

        static ResourcePoint P(int x, int y, Resource kind, int tier)
        {
            return new ResourcePoint { Pos = new TilePos(x, y), Kind = kind, Tier = tier };
        }

        /// <summary>The Badlands points, player 0's then their mirrors in the same order; dresses the tiles round the outer ones.</summary>
        public static ResourcePoint[] Badlands(Terrain[] tiles, int n, int claimRadius)
        {
            var points = new ResourcePoint[PlayerZero.Length * 2];
            for (int i = 0; i < PlayerZero.Length; i++)
            {
                var p = PlayerZero[i];
                points[i] = p;
                points[PlayerZero.Length + i] = new ResourcePoint { Pos = new TilePos(B - p.Pos.X, B - p.Pos.Y), Kind = p.Kind, Tier = p.Tier };
                if (p.Tier > 0) Dress(tiles, n, p, claimRadius);
            }
            return points;
        }

        // Sets a tile and its point mirror.
        static void Set(Terrain[] tiles, int n, int x, int y, Terrain t)
        {
            if (x < 0 || y < 0 || x >= n || y >= n) return;
            tiles[y * n + x] = t;
            tiles[(B - y) * n + (B - x)] = t;
        }

        static void Dress(Terrain[] tiles, int n, ResourcePoint p, int r)
        {
            int px = p.Pos.X, py = p.Pos.Y;
            for (int y = py - r; y <= py + r; y++)
                for (int x = px - r; x <= px + r; x++)
                    if (x >= 0 && y >= 0 && x < n && y < n && tiles[y * n + x] == Terrain.Forest) Set(tiles, n, x, y, Terrain.Grass);
            switch (p.Kind)
            {
                case Resource.Food:
                    for (int y = py - 1; y <= py + 1; y++)
                        for (int x = px - 1; x <= px + 1; x++) Set(tiles, n, x, y, Terrain.Fertile);
                    break;
                case Resource.Gold:
                    for (int y = py; y <= py + 1; y++)
                        for (int x = px; x <= px + 1; x++) Set(tiles, n, x, y, Terrain.GoldVein);
                    break;
                case Resource.Wood:
                    // A stand of forest in the ring just outside the claim area.
                    for (int y = py - r - 2; y <= py + r + 2; y++)
                        for (int x = px - r - 2; x <= px + r + 2; x++)
                        {
                            int dx = x - px, dy = y - py;
                            bool ring = (dx < -r || dx > r || dy < -r || dy > r);
                            if (ring && x >= 0 && y >= 0 && x < n && y < n && tiles[y * n + x] == Terrain.Grass && ClearOfLanes(x, y))
                                Set(tiles, n, x, y, Terrain.Forest);
                        }
                    break;
            }
        }

        // More than four tiles from every lane's centre line and five from the arroyo's, as the wedge forest keeps.
        static bool ClearOfLanes(int x, int y)
        {
            int off = x > y ? x - y : y - x;
            int arroyo = x + y - B;
            if (arroyo < 0) arroyo = -arroyo;
            return off > 4 && arroyo > 5 && System.Math.Abs(x - 12) > 4 && System.Math.Abs(y - 12) > 4
                && System.Math.Abs(x - 115) > 4 && System.Math.Abs(y - 115) > 4;
        }
    }
}
