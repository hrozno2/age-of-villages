namespace AgeOfVillages.Sim
{
    public static class MapGenerator
    {
        public const int DuelSize = 96;
        public const int BadlandsSize = 128;
        const int ZoneRadius = 14;
        static readonly TilePos Hall0 = new TilePos(12, 12);
        static readonly TilePos Hall1 = new TilePos(81, 81);

        // One-lane decoration, in tiles off the hall-to-hall diagonal: the dirt road, the open grass shoulders beside
        // it, and the forest share of the ground beyond.
        const int LaneHalfWidth = 2, ShoulderHalfWidth = 4, OffLaneForestPercent = 30;
        // Half the side of the dirt square laid round each capture point on the lane.
        const int PlazaRadius = 3;
        // Badlands: the arroyo's dirt half-width, the clear ground beside it, how far a wedge's forest keeps from a lane
        // centre line, and the forest share of the wedge ground.
        const int ArroyoHalfWidth = 3, ArroyoClearance = 5, WedgeLaneClearance = 4, WedgeForestPercent = 55;

        /// <summary>How many towns a layout has.</summary>
        public static int Seats(MapLayout layout) { return layout == MapLayout.BlackSpire ? BlackSpire.Seats : 2; }

        /// <summary>
        /// A two-player map (96x96, Badlands 128x128) of the given layout, point-symmetric about its centre and the same for the same
        /// seed. Both layouts have the same town zones (so town tuning carries over); they differ outside them.
        /// </summary>
        public static MapDef Create(MapLayout layout, int seed)
        {
            if (layout == MapLayout.Badlands) return CreateBadlands(seed);
            if (layout == MapLayout.BlackSpire) return BlackSpire.Create(seed); // the final battle
            if (BadlandsFamily.Owns(layout)) return BadlandsFamily.Create(layout, seed); // maps round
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
                Lanes = new LaneDef[0],
                Arroyo = new TilePos[0],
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
                Lanes = new LaneDef[0],
                Arroyo = new TilePos[0],
            };
        }

        // Badlands lane geometry (tile coordinates). Hall 0 at (12,12), hall 1 at (113,113); the map turns half a circle
        // about (63.5,63.5), so a tile (x,y) pairs with (127-x,127-y) and a 2x2 origin o with 126-o.
        const int B = BadlandsSize - 1, BadlandsHall1 = B - 14;
        // Lane 0 corner (12,115) and lane 2 corner (115,12); the straight lane between (16,16) and (111,111).
        static readonly TilePos[] NorthTrail = { new TilePos(12, 16), new TilePos(12, 115), new TilePos(111, 115) };
        static readonly TilePos[] MainStreet = { new TilePos(16, 16), new TilePos(111, 111) };
        static readonly TilePos[] SouthTrail = { new TilePos(16, 12), new TilePos(115, 12), new TilePos(115, 111) };
        // Player 0's towers per lane, outer then inner, beside the dirt: the inner where the lane leaves the build
        // zone, the outer about a third of the way to the far hall. Player 1's are their point mirror on lane 2 - i.
        static readonly TilePos[][] BadlandsTowers =
        {
            new[] { new TilePos(16, 82), new TilePos(16, 27) },
            new[] { new TilePos(44, 48), new TilePos(22, 26) },
            new[] { new TilePos(82, 16), new TilePos(27, 16) },
        };

        /// <summary>
        /// The 128x128 Badlands skeleton: both base zones, three dirt lanes (north trail, main street, south trail) and
        /// twelve lane towers, all grass elsewhere. The map is the same for every seed. Stream A adds the rest.
        /// </summary>
        static MapDef CreateBadlands(int seed)
        {
            const int n = BadlandsSize;
            var tiles = new Terrain[n * n];
            var rng = new SimRandom((uint)seed);
            int half = n * n / 2;
            var sites = BadlandsTowerSites();
            for (int i = 0; i < half; i++)
            {
                int x = i % n, y = i / n;
                var t = Terrain.Grass;
                if (OnBadlandsLane(x, y, LaneHalfWidth) || OnArroyo(x, y, ArroyoHalfWidth)) t = Terrain.Dirt;
                else if (!InZone(x, y) && !OnBadlandsLane(x, y, WedgeLaneClearance) && !OnArroyo(x, y, ArroyoClearance)
                    && !NearTowerSite(sites, x, y) && rng.Next(100) < WedgeForestPercent)
                    t = Terrain.Forest;
                tiles[i] = t;
            }

            // The first gold vein moves off the main street's dirt; the zone is otherwise the other layouts'.
            AuthorZone(tiles, n, new TilePos(19, 15));
            // The town's trees are the near end of the forest east of it (owner, 25 Dec), not a stand of their own: the
            // block goes, and the forest comes in to the town's edge with a ragged side.
            Fill(tiles, n, 17, 6, 8, 4, Terrain.Grass);
            for (int y = 0; y < 8; y++)
                for (int x = 23 + (y * 5 + 3) % 4 / 2; x < 31; x++)
                    if ((x * 7 + y * 11) % 6 != 0 && !NearTowerSite(sites, x, y)) tiles[y * n + x] = Terrain.Forest;
            Mirror(tiles);
            var camps = BadlandsCamps();
            // Each camp stands in a grass clearing cut out of the wedge's forest (the boss on the arroyo's dirt).
            foreach (var c in camps)
                for (int y = c.Pos.Y - CampClearing; y <= c.Pos.Y + CampClearing; y++)
                    for (int x = c.Pos.X - CampClearing; x <= c.Pos.X + CampClearing; x++)
                        if (tiles[y * n + x] == Terrain.Forest) tiles[y * n + x] = Terrain.Grass;

            var towers = sites;
            // Gathering round: the resource points, with their claim areas dressed (the radius matches gather.claimRadius).
            var resourcePoints = ResourcePointLayout.Badlands(tiles, n, 2);

            return new MapDef
            {
                Layout = MapLayout.Badlands,
                Width = n,
                Height = n,
                Tiles = tiles,
                TownHalls = new[] { Hall0, new TilePos(BadlandsHall1, BadlandsHall1) },
                Points = new TilePos[0],
                LaneTowers = towers,
                Lanes = new[]
                {
                    new LaneDef { Waypoints = (TilePos[])NorthTrail.Clone() },
                    new LaneDef { Waypoints = (TilePos[])MainStreet.Clone() },
                    new LaneDef { Waypoints = (TilePos[])SouthTrail.Clone() },
                },
                Arroyo = new[] { new TilePos(8, 119), new TilePos(119, 8) },
                Camps = camps,
                ResourcePoints = resourcePoints,
            };
        }

        // Player 0's two wedges (beside the north trail, beside the south trail), each with two small camps and one
        // large; player 1's are their point mirror. The Thunderbird stands in the arroyo between main street and the
        // north trail, equally far from both halls.
        const int CampClearing = 2;
        static readonly TilePos[] SmallCamps = { new TilePos(24, 44), new TilePos(44, 70), new TilePos(44, 24), new TilePos(70, 44) };
        static readonly TilePos[] LargeCamps = { new TilePos(30, 64), new TilePos(64, 30) };
        static readonly TilePos ThunderbirdSite = new TilePos(52, 75);

        static CampSite[] BadlandsCamps()
        {
            var list = new System.Collections.Generic.List<CampSite>();
            for (int mirror = 0; mirror < 2; mirror++)
            {
                foreach (var p in SmallCamps) list.Add(new CampSite { Pos = mirror == 0 ? p : new TilePos(B - p.X, B - p.Y), Kind = "small" });
                foreach (var p in LargeCamps) list.Add(new CampSite { Pos = mirror == 0 ? p : new TilePos(B - p.X, B - p.Y), Kind = "large" });
            }
            list.Add(new CampSite { Pos = ThunderbirdSite, Kind = "thunderbird" });
            return list.ToArray();
        }

        static LaneTowerSite[] BadlandsTowerSites()
        {
            var towers = new LaneTowerSite[12];
            for (int owner = 0; owner < 2; owner++)
                for (int lane = 0; lane < 3; lane++)
                    for (int tier = 1; tier <= 2; tier++)
                    {
                        var o = BadlandsTowers[owner == 0 ? lane : 2 - lane][tier - 1];
                        if (owner == 1) o = new TilePos(B - 1 - o.X, B - 1 - o.Y);
                        towers[owner * 6 + lane * 2 + tier - 1] = new LaneTowerSite { Owner = owner, Lane = lane, Tier = tier, Origin = o };
                    }
            return towers;
        }

        // The arroyo: a diagonal dirt wash across the map from (8,119) to (119,8), |x + y - 127| <= band, crossing each
        // lane at its middle. It is its own point mirror.
        static bool OnArroyo(int x, int y, int band)
        {
            int d = x + y - B;
            if (d < 0) d = -d;
            return d <= band && x >= 8 && x <= 119;
        }

        // On or next to a lane tower's 2x2 footprint (the footprint grown by one tile).
        static bool NearTowerSite(LaneTowerSite[] sites, int x, int y)
        {
            for (int i = 0; i < sites.Length; i++)
            {
                var o = sites[i].Origin;
                if (x >= o.X - 1 && x <= o.X + 2 && y >= o.Y - 1 && y <= o.Y + 2) return true;
            }
            return false;
        }

        // Dirt of the three lanes, LaneHalfWidth either side of each centre line. The set is its own point mirror: the
        // two trails swap and the main street turns onto itself.
        static bool OnBadlandsLane(int x, int y, int w)
        {
            // North trail: up x = 12 from y = 16, then along y = 115 to x = 111.
            if (x >= 12 - w && x <= 12 + w && y >= 16 && y <= 115) return true;
            if (y >= 115 - w && y <= 115 + w && x >= 12 && x <= 111) return true;
            // South trail: along y = 12 from x = 16, then up x = 115 to y = 111.
            if (y >= 12 - w && y <= 12 + w && x >= 16 && x <= 115) return true;
            if (x >= 115 - w && x <= 115 + w && y >= 12 && y <= 111) return true;
            // Main street: the diagonal between (16,16) and (111,111).
            int off = x > y ? x - y : y - x;
            return off <= w && x >= 16 && x <= 111 && y >= 16 && y <= 111;
        }

        // The first player's zone: the hall's dirt footprint and ring, a forest, fertile soil and two gold veins.
        static void AuthorZone(Terrain[] tiles) { AuthorZone(tiles, DuelSize, new TilePos(18, 18)); }

        internal static void AuthorZone(Terrain[] tiles, int n, TilePos vein)
        {
            // Hall footprint and a one-tile ring around it.
            Fill(tiles, n, Hall0.X - 1, Hall0.Y - 1, 5, 5, Terrain.Dirt);
            // 8x4 = 32 forest tiles, 5x4 = 20 fertile tiles, two 2x2 gold veins (8 tiles).
            Fill(tiles, n, 17, 6, 8, 4, Terrain.Forest);
            Fill(tiles, n, 4, 17, 5, 4, Terrain.Fertile);
            Fill(tiles, n, vein.X, vein.Y, 2, 2, Terrain.GoldVein);
            Fill(tiles, n, 22, 16, 2, 2, Terrain.GoldVein);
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
        internal static bool InZone(int x, int y)
        {
            int dx = x - (Hall0.X + 1), dy = y - (Hall0.Y + 1);
            return dx * dx + dy * dy <= (ZoneRadius + 1) * (ZoneRadius + 1);
        }

        static void Fill(Terrain[] tiles, int n, int x0, int y0, int w, int h, Terrain t)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                    tiles[y * n + x] = t;
        }
    }
}
