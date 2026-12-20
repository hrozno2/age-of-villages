using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The Black Spire, the final battle's map and the only one with five towns: four allied towns in the corners and
    /// the hags' city in the middle, behind a ring of black water. One road runs from each corner over a causeway to the
    /// city's gate (lane i from the i-th corner to the city), a rim road joins neighbouring corners, and shallow fords on the four
    /// sides let heroes slip between the roads. The ground is bog: black pools, shallows, dead trees.
    /// The city is seat 1, the enemy's seat in every match; the allies are seats 0, 2, 3 and 4, in the corners (12,12),
    /// (113,12), (113,113) and (12,113). One quarter is authored and turned a
    /// quarter circle three times, so every ally has the same ground. MapDef.Layout reads Badlands, as the family's do.
    /// </summary>
    public static class BlackSpire
    {
        public const int Seats = 5, City = 1;
        /// <summary>The seat of the i-th corner.</summary>
        public static int Corner(int i) { return i == 0 ? 0 : i + 1; }
        const int N = MapGenerator.BadlandsSize, B = N - 1, H = N / 2;
        // The moat's ring round the city's hall, in half tiles squared from the map's centre.
        const int MoatIn = 41 * 41, MoatOut = 48 * 48;
        // Lane dirt, what keeps clear of a lane, the rim road's rows.
        const int RoadHalf = 2, RimLo = 8, RimHi = 10;

        static readonly TilePos[] Road =
        {
            new TilePos(16, 16), new TilePos(20, 34), new TilePos(34, 42), new TilePos(44, 40), new TilePos(50, 50), new TilePos(59, 59),
        };
        // 2x2 origins: the corner town's outer and inner tower, the city's outer and inner tower on the same road.
        static readonly TilePos TownOuter = new TilePos(30, 34), TownInner = new TilePos(22, 27), CityOuter = new TilePos(48, 39), CityInner = new TilePos(55, 49);
        static readonly ResourcePoint[] Points =
        {
            Point(6, 18, Resource.Food, 0), Point(21, 4, Resource.Wood, 0), Point(21, 17, Resource.Gold, 0),
            Point(14, 43, Resource.Food, 1), Point(37, 18, Resource.Wood, 1), Point(53, 22, Resource.Gold, 2), Point(21, 56, Resource.Food, 2),
        };
        static readonly CampSite[] Monsters =
        {
            new CampSite { Pos = new TilePos(44, 27), Kind = "stalkers" }, new CampSite { Pos = new TilePos(33, 53), Kind = "lurker" },
        };
        // The city's own ground, on its four sides between the roads.
        static readonly ResourcePoint[] CityPoints =
        {
            Point(63, 54, Resource.Food, 0), Point(73, 63, Resource.Wood, 0), Point(64, 73, Resource.Gold, 0), Point(54, 64, Resource.Gold, 0),
        };

        static ResourcePoint Point(int x, int y, Resource kind, int tier) { return new ResourcePoint { Pos = new TilePos(x, y), Kind = kind, Tier = tier }; }

        /// <summary>The spot a quarter turn on: corner 0's becomes corner 1's, and so on.</summary>
        static TilePos Turn(TilePos p) { return new TilePos(B - p.Y, p.X); }
        static TilePos Turn(TilePos p, int times) { for (int i = 0; i < times; i++) p = Turn(p); return p; }
        // A 2x2 building's origin turned: the corner that becomes the lowest.
        static TilePos TurnSite(TilePos p, int times) { for (int i = 0; i < times; i++) p = new TilePos(B - 1 - p.Y, p.X); return p; }

        public static MapDef Create(int seed)
        {
            var tiles = new Terrain[N * N];
            Quarter(tiles, new SimRandom((uint)seed));
            for (int y = 0; y < H; y++)
                for (int x = 0; x < H; x++)
                {
                    var t = tiles[y * N + x];
                    var p = new TilePos(x, y);
                    for (int k = 1; k < 4; k++) { p = Turn(p); tiles[p.Y * N + p.X] = t; }
                }
            // The city: its ground after the turning, since its four sides are not alike.
            for (int y = 61; y <= 65; y++) for (int x = 61; x <= 65; x++) tiles[y * N + x] = Terrain.Dirt;
            foreach (var p in CityPoints) Dress(tiles, p, 2);

            var lanes = new LaneDef[4];
            var towers = new LaneTowerSite[16];
            var points = new ResourcePoint[Points.Length * 4 + CityPoints.Length];
            var camps = new CampSite[Monsters.Length * 4];
            for (int k = 0; k < 4; k++)
            {
                var road = new TilePos[Road.Length];
                for (int i = 0; i < road.Length; i++) road[i] = Turn(Road[i], k);
                lanes[k] = new LaneDef { Waypoints = road, A = Corner(k), B = City };
                // In owner order: the first corner's, the city's eight, the other corners'.
                int own = k == 0 ? 0 : 8 + k * 2;
                towers[own] = new LaneTowerSite { Owner = Corner(k), Lane = k, Tier = 1, Origin = TurnSite(TownOuter, k) };
                towers[own + 1] = new LaneTowerSite { Owner = Corner(k), Lane = k, Tier = 2, Origin = TurnSite(TownInner, k) };
                towers[2 + k * 2] = new LaneTowerSite { Owner = City, Lane = k, Tier = 1, Origin = TurnSite(CityOuter, k) };
                towers[3 + k * 2] = new LaneTowerSite { Owner = City, Lane = k, Tier = 2, Origin = TurnSite(CityInner, k) };
                for (int i = 0; i < Points.Length; i++)
                    points[k * Points.Length + i] = new ResourcePoint { Pos = Turn(Points[i].Pos, k), Kind = Points[i].Kind, Tier = Points[i].Tier };
                for (int i = 0; i < Monsters.Length; i++)
                    camps[k * Monsters.Length + i] = new CampSite { Pos = Turn(Monsters[i].Pos, k), Kind = Monsters[i].Kind };
            }
            CityPoints.CopyTo(points, Points.Length * 4);

            var map = new MapDef
            {
                Layout = MapLayout.Badlands, Width = N, Height = N, Tiles = tiles, Teams = new[] { 0, 1, 0, 0, 0 },
                TownHalls = new[] { new TilePos(12, 12), new TilePos(62, 62), new TilePos(113, 12), new TilePos(113, 113), new TilePos(12, 113) },
                Points = new TilePos[0], LaneTowers = towers, Lanes = lanes, Arroyo = new TilePos[0], Camps = camps, ResourcePoints = points,
            };
            map.Features = new MapFeatures { Shape = MapLayout.BlackSpire, Points = new[] { new MapPoint { Id = "mid", Pos = new TilePos(63, 63) } } };
            map.Features.Index(map);
            return map;
        }

        // The quarter x, y 0..63 with corner 0's town.
        static void Quarter(Terrain[] t, SimRandom rng)
        {
            // Dead trees: patches from a coarse grid of the seed's numbers, thicker in some cells than in others.
            const int cell = 5, cells = H / cell + 1;
            var wood = new int[cells * cells];
            for (int i = 0; i < wood.Length; i++) wood[i] = rng.Next(100) < 48 ? 62 : 6;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < H; x++)
                {
                    int roll = rng.Next(100);
                    bool open = MapGenerator.InZone(x, y) || NearRoad(x, y, 4) || Rim(x, y, 2) || NearSpot(x, y, 4) || CentreSq(x, y) < MoatOut + 400;
                    t[y * N + x] = !open && roll < wood[y / cell * cells + x / cell] ? Terrain.Forest : Terrain.Grass;
                }

            // Black pools, each with a shallow rim.
            for (int k = 0, tries = 0; k < 6 && tries < 120; tries++)
            {
                int cx = 5 + rng.Next(H - 10), cy = 5 + rng.Next(H - 10), r = 2 + rng.Next(3);
                if (!Dry(cx, cy, r + 3)) continue;
                k++;
                for (int y = cy - r - 1; y <= cy + r + 1; y++)
                    for (int x = cx - r - 1; x <= cx + r + 1; x++)
                    {
                        if (x < 0 || y < 0 || x >= H || y >= H) continue;
                        int dd = (x - cx) * (x - cx) + (y - cy) * (y - cy), rough = rng.Next(3);
                        if (dd + rough <= r * r) t[y * N + x] = Terrain.Water;
                        else if (dd <= (r + 1) * (r + 1) && t[y * N + x] != Terrain.Water) t[y * N + x] = Terrain.Ford;
                    }
            }

            // The moat, with a ford three tiles either side of each axis.
            for (int y = 0; y < H; y++)
                for (int x = 0; x < H; x++)
                {
                    int c = CentreSq(x, y);
                    if (c < MoatIn || c > MoatOut) continue;
                    t[y * N + x] = x >= H - 3 || y >= H - 3 ? Terrain.Ford : Terrain.Water;
                }

            // Roads: the rim road's two legs, then the lane over everything, a causeway where it meets the water.
            for (int y = 0; y < H; y++)
                for (int x = 0; x < H; x++)
                {
                    int i = y * N + x;
                    bool lane = NearRoad(x, y, RoadHalf);
                    if (!lane && !(Rim(x, y, 0) && !MapGenerator.InZone(x, y))) continue;
                    t[i] = t[i] == Terrain.Water || t[i] == Terrain.Ford ? Terrain.Bridge : Terrain.Dirt;
                }

            MapGenerator.AuthorZone(t, N, new TilePos(19, 15));
            foreach (var p in Points) if (p.Tier > 0) Dress(t, p, 2);
        }

        // What a gathering spot lies on: soil, trees or a vein in the middle of open ground.
        static void Dress(Terrain[] t, ResourcePoint p, int r)
        {
            var kind = p.Kind == Resource.Food ? Terrain.Fertile : p.Kind == Resource.Wood ? Terrain.Forest : Terrain.GoldVein;
            for (int y = p.Pos.Y - r; y <= p.Pos.Y + r; y++)
                for (int x = p.Pos.X - r; x <= p.Pos.X + r; x++)
                {
                    int edge = Math.Max(Math.Abs(x - p.Pos.X), Math.Abs(y - p.Pos.Y));
                    t[y * N + x] = edge <= r - 1 ? kind : Terrain.Grass;
                }
        }

        static int CentreSq(int x, int y) { int dx = 2 * x - B, dy = 2 * y - B; return dx * dx + dy * dy; }

        static bool Rim(int x, int y, int more)
        {
            return (y >= RimLo - more && y <= RimHi + more && x >= 25) || (x >= RimLo - more && x <= RimHi + more && y >= 25);
        }

        // Ground a pool may lie on.
        static bool Dry(int x, int y, int r)
        {
            int dx = x - 13, dy = y - 13;
            return dx * dx + dy * dy > (17 + r) * (17 + r) && !NearRoad(x, y, r + 2) && !Rim(x, y, r) && !NearSpot(x, y, r + 3)
                && CentreSq(x, y) > (48 + 2 * r) * (48 + 2 * r);
        }

        static bool NearSpot(int x, int y, int r)
        {
            foreach (var p in Points) if (Near(x, y, p.Pos, r)) return true;
            foreach (var c in Monsters) if (Near(x, y, c.Pos, r)) return true;
            return Near(x, y, TownOuter, r) || Near(x, y, TownInner, r) || Near(x, y, CityOuter, r) || Near(x, y, CityInner, r);
        }

        static bool Near(int x, int y, TilePos p, int r) { return Math.Max(Math.Abs(x - p.X), Math.Abs(y - p.Y)) <= r; }

        // Within r tiles of the road's centre line.
        static bool NearRoad(int x, int y, int r)
        {
            for (int k = 0; k + 1 < Road.Length; k++)
            {
                long ax = Road[k].X, ay = Road[k].Y, dx = Road[k + 1].X - ax, dy = Road[k + 1].Y - ay, len2 = dx * dx + dy * dy;
                long dot = (x - ax) * dx + (y - ay) * dy;
                if (dot < 0) dot = 0; else if (dot > len2) dot = len2;
                long ex = (x - ax) * len2 - dx * dot, ey = (y - ay) * len2 - dy * dot;
                if (ex * ex + ey * ey <= r * r * len2 * len2) return true;
            }
            return false;
        }
    }
}
