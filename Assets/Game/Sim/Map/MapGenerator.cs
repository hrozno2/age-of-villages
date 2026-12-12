namespace AgeOfVillages.Sim
{
    public static class MapGenerator
    {
        public const int DuelSize = 96;
        const int ZoneRadius = 14;
        static readonly TilePos Hall0 = new TilePos(12, 12);
        static readonly TilePos Hall1 = new TilePos(81, 81);

        /// <summary>
        /// 96x96 two-player map, point-symmetric about its centre. Both resource zones are authored in the
        /// first player's half and mirrored; the seed only varies decoration outside the zones.
        /// </summary>
        public static MapDef CreateDuel(int seed)
        {
            const int n = DuelSize;
            var tiles = new Terrain[n * n];
            var rng = new SimRandom((uint)seed);
            int half = n * n / 2;

            // Decorate the first half only; the second half is its mirror image.
            for (int i = 0; i < half; i++)
            {
                int x = i % n, y = i / n;
                var t = Terrain.Grass;
                if (!InZone(x, y))
                {
                    int roll = rng.Next(100);
                    if (roll < 12) t = Terrain.Forest;
                    else if (roll < 16) t = Terrain.Dirt;
                }
                tiles[i] = t;
            }

            // Hall footprint and a one-tile ring around it.
            Fill(tiles, Hall0.X - 1, Hall0.Y - 1, 5, 5, Terrain.Dirt);
            // 8x4 = 32 forest tiles, 5x4 = 20 fertile tiles, two 2x2 gold veins (8 tiles).
            Fill(tiles, 17, 6, 8, 4, Terrain.Forest);
            Fill(tiles, 4, 17, 5, 4, Terrain.Fertile);
            Fill(tiles, 18, 18, 2, 2, Terrain.GoldVein);
            Fill(tiles, 22, 16, 2, 2, Terrain.GoldVein);

            for (int i = 0; i < half; i++) tiles[n * n - 1 - i] = tiles[i];

            return new MapDef
            {
                Width = n,
                Height = n,
                Tiles = tiles,
                TownHalls = new[] { Hall0, Hall1 },
                Points = new[] { new TilePos(48, 48), new TilePos(24, 72), new TilePos(72, 24) },
            };
        }

        // Within ZoneRadius of the first hall's centre tile (13,13).
        static bool InZone(int x, int y)
        {
            int dx = x - (Hall0.X + 1), dy = y - (Hall0.Y + 1);
            return dx * dx + dy * dy <= (ZoneRadius + 1) * (ZoneRadius + 1);
        }

        static void Fill(Terrain[] tiles, int x0, int y0, int w, int h, Terrain t)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                    tiles[y * DuelSize + x] = t;
        }
    }
}
