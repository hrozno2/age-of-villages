namespace AgeOfVillages.Sim
{
    public static class MapGenerator
    {
        public const int DuelSize = 96;
        const int ZoneRadius = 14;
        static readonly TilePos Hall0 = new TilePos(12, 12);
        static readonly TilePos Hall1 = new TilePos(81, 81);

        // One-lane decoration, in tiles off the hall-to-hall diagonal: the dirt road, the open grass shoulders beside
        // it, and the forest share of the ground beyond.
        const int LaneHalfWidth = 2, ShoulderHalfWidth = 4, OffLaneForestPercent = 30;
        // Half the side of the dirt square laid round each capture point on the lane.
        const int PlazaRadius = 3;

        /// <summary>
        /// A 96x96 two-player map of the given layout, point-symmetric about its centre and the same for the same
        /// seed. Both layouts have the same town zones (so town tuning carries over); they differ outside them.
        /// </summary>
        public static MapDef Create(MapLayout layout, int seed)
        {
            return layout == MapLayout.OneLane ? CreateOneLane(seed) : CreateThreeLanes(seed);
        }

        /// <summary>
        /// Three capture points (centre, and one toward each side corner) in open, lightly wooded ground. Both resource
        /// zones are authored in the first player's half and mirrored; the seed only varies decoration outside the zones.
        /// </summary>
        static MapDef CreateThreeLanes(int seed)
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

            AuthorZone(tiles);
            Mirror(tiles);

            return new MapDef
            {
                Layout = MapLayout.ThreeLanes,
                Width = n,
                Height = n,
                Tiles = tiles,
                TownHalls = new[] { Hall0, Hall1 },
                Points = new[] { new TilePos(48, 48), new TilePos(24, 72), new TilePos(72, 24) },
                LaneTowers = new LaneTowerSite[0],
            };
        }

        /// <summary>
        /// One dirt lane straight from hall to hall along the diagonal with no capture points: two lane towers a side
        /// (the outer on the old Near point's dirt plaza, the inner at the edge of the build zone). Off the lane the ground is wooded, so the lane reads clearly and is
        /// the quick way across (forest costs more to cross); there is no dirt off it.
        /// </summary>
        static MapDef CreateOneLane(int seed)
        {
            const int n = DuelSize;
            var tiles = new Terrain[n * n];
            var rng = new SimRandom((uint)seed);
            int half = n * n / 2;
            // Hall centre tiles (13,13) and (82,82).
            var near = new TilePos(30, 30);
            // 2x2 origins; the second player's are the point mirror of the first's (o -> 94 - o).
            var towers = new[]
            {
                new LaneTowerSite { Owner = 0, Tier = 1, Origin = new TilePos(29, 29) },
                new LaneTowerSite { Owner = 0, Tier = 2, Origin = new TilePos(22, 22) },
                new LaneTowerSite { Owner = 1, Tier = 1, Origin = new TilePos(65, 65) },
                new LaneTowerSite { Owner = 1, Tier = 2, Origin = new TilePos(72, 72) },
            };

            for (int i = 0; i < half; i++)
            {
                int x = i % n, y = i / n;
                var t = Terrain.Grass;
                if (!InZone(x, y))
                {
                    int off = x > y ? x - y : y - x;
                    if (off <= LaneHalfWidth || NearPoint(x, y, near) || NearCentre(x, y)) t = Terrain.Dirt;
                    else if (off > ShoulderHalfWidth && rng.Next(100) < OffLaneForestPercent) t = Terrain.Forest;
                }
                tiles[i] = t;
            }

            AuthorZone(tiles);
            Mirror(tiles);

            return new MapDef
            {
                Layout = MapLayout.OneLane,
                Width = n,
                Height = n,
                Tiles = tiles,
                TownHalls = new[] { Hall0, Hall1 },
                Points = new TilePos[0],
                LaneTowers = towers,
            };
        }

        // The first player's zone: the hall's dirt footprint and ring, a forest, fertile soil and two gold veins.
        static void AuthorZone(Terrain[] tiles)
        {
            // Hall footprint and a one-tile ring around it.
            Fill(tiles, Hall0.X - 1, Hall0.Y - 1, 5, 5, Terrain.Dirt);
            // 8x4 = 32 forest tiles, 5x4 = 20 fertile tiles, two 2x2 gold veins (8 tiles).
            Fill(tiles, 17, 6, 8, 4, Terrain.Forest);
            Fill(tiles, 4, 17, 5, 4, Terrain.Fertile);
            Fill(tiles, 18, 18, 2, 2, Terrain.GoldVein);
            Fill(tiles, 22, 16, 2, 2, Terrain.GoldVein);
        }

        // Copies the first half onto the second, turned half a circle about the map centre.
        static void Mirror(Terrain[] tiles)
        {
            int count = tiles.Length;
            for (int i = 0; i < count / 2; i++) tiles[count - 1 - i] = tiles[i];
        }

        static bool NearPoint(int x, int y, TilePos p)
        {
            int dx = x - p.X, dy = y - p.Y;
            return dx >= -PlazaRadius && dx <= PlazaRadius && dy >= -PlazaRadius && dy <= PlazaRadius;
        }

        // Within PlazaRadius of the map's centre, measured in half-tiles so the square is its own mirror image.
        static bool NearCentre(int x, int y)
        {
            int dx = x * 2 + 1 - DuelSize, dy = y * 2 + 1 - DuelSize;
            int r = PlazaRadius * 2 + 1;
            return dx >= -r && dx <= r && dy >= -r && dy <= r;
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
