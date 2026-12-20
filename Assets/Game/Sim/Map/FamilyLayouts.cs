using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Maps round: the four Badlands-family designs. Coordinates are player 0's (hall at 12,12, bottom left); the
    /// generator mirrors everything for player 1. u = x - y runs along the anti-diagonal, v = x + y - 127 across it
    /// (0 on the line that is as far from both halls), a = |x - y| is the distance off the main diagonal and
    /// s = x + y the distance along it.
    /// <list type="bullet">
    /// <item>Splitwater: a living river splits the map between the towns; the north and south trails cross it on
    /// bridges, main street wades a ford in the middle, two side fords and two sandbars (the boss on one) cross it too.</item>
    /// <item>Sawtooth Gorge: one wide road down a canyon between jagged mesa walls; gaps in the walls open onto side
    /// passes through dune country, where the camps are.</item>
    /// <item>Bitter Flats: the two outer trails only, round a salt pan; the large camps, a ghost town of ruins and the
    /// railway are in the middle, inside a broken belt of dunes.</item>
    /// <item>Crown Mesa: two roads ring a great central mesa with large camps at its foot; a slot canyon cuts through
    /// its crown between them.</item>
    /// </list>
    /// Weather maps round, each drawn for one weather (the weather itself is set elsewhere):
    /// <list type="bullet">
    /// <item>Hoarfrost Pass (snow): mountain walls shut the far corners, two short roads run close either side of a
    /// frozen tarn and every camp is near a road.</item>
    /// <item>Thunderhead Strand (thunderstorm): three wide roads far apart over bare ground, a bay in each far corner
    /// with wadeable shallows and the boss on a tidal island.</item>
    /// <item>Windscour Prairie (hurricane): three straight roads side by side along the main diagonal (so a wind along
    /// the other diagonal crosses every road and is the same for both towns), parted by thin bluff lines with gaps.</item>
    /// <item>Ashfall Caldera (ash): a crater rim round the middle; both roads pass through gates in it and cross the
    /// bowl, where the boss and the best gold are.</item>
    /// </list>
    /// Hazards round (ice is fast but poor footing for a shot, lava burns; see <see cref="TerrainRules"/>): Hoarfrost's
    /// tarn is ice, the Caldera's best gold lies behind horseshoes of lava, and two more:
    /// <list type="bullet">
    /// <item>Longwinter Hollow (snowfall): deep snow (slow ground) over everything but the three ploughed roads, the
    /// towns and the yards round camps and gathering spots; a frozen creek between the outer roads is the fast way
    /// from lane to lane. Wood is scarce and far out.</item>
    /// <item>Hangmoss Bayou (fog, night): two twisting roads between thickets no one can pass, a black slough to ford
    /// before each town, the boss on an islet in a lagoon in the middle, and the swamp's own monsters in the camps.</item>
    /// </list>
    /// </summary>
    internal static class FamilyLayouts
    {
        const int B = MapCanvas.B;

        public static LayoutSpec Spec(MapLayout layout)
        {
            switch (layout)
            {
                case MapLayout.Splitwater: return Splitwater();
                case MapLayout.SawtoothGorge: return Gorge();
                case MapLayout.BitterFlats: return Flats();
                case MapLayout.CrownMesa: return Crown();
                case MapLayout.HoarfrostPass: return Hoarfrost();
                case MapLayout.ThunderheadStrand: return Strand();
                case MapLayout.WindscourPrairie: return Prairie();
                case MapLayout.AshfallCaldera: return Caldera();
                case MapLayout.LongwinterHollow: return Longwinter();
                case MapLayout.HangmossBayou: return Bayou();
                case MapLayout.IronhorseCut: return FrontierLayouts.Ironhorse();
                case MapLayout.Wheelhouse: return FrontierLayouts.Wheelhouse();
            }
            throw new ArgumentException("not a Badlands-family layout: " + layout);
        }

        internal static ResourcePoint P(int x, int y, Resource kind, int tier) { return new ResourcePoint { Pos = new TilePos(x, y), Kind = kind, Tier = tier }; }

        internal static TilePos T(int x, int y) { return new TilePos(x, y); }

        /// <summary>Squared distance from the map's centre in half tiles (so it is the same for a tile and its mirror).</summary>
        internal static int CentreSq(int x, int y) { int dx = 2 * x - B, dy = 2 * y - B; return dx * dx + dy * dy; }

        /// <summary>True when (x, y) is more than r tiles from every one of the spots.</summary>
        static bool Far(TilePos[] spots, int x, int y, int r)
        {
            foreach (var p in spots) if ((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y) <= r * r) return false;
            return true;
        }

        /// <summary>Up to count rough blobs of one terrain on player 0's side (and their mirrors), on grass clear of lanes, towns,
        /// the middle line and every taken spot; where says which tiles may hold a centre. None on the plain map.</summary>
        internal static void Patches(MapCanvas c, int count, Terrain t, int rLo, int rHi, int pct, int salt, string name, Func<int, int, bool> where)
        {
            if (c.Plain) return;
            for (int k = 0, tries = 0; k < count && tries < count * 14; tries++)
            {
                int x = c.Pick(8, B - 8), y = c.Pick(8, 62), r = c.Pick(rLo, rHi);
                if (!c.Open(x, y, r + 2, 5) || c.OnLane(x, y, r + 5) || MapCanvas.HallDistSq(x, y) < 24 * 24
                    || Math.Abs(x + y - B) < r + 7 || !c.Clear(x, y, r + 2)) continue;
                if (where != null && !where(x, y)) continue;
                c.Blob(x, y, r + c.Pick(0, 1), r, t, pct, salt + k * 17, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 4));
                // Water keeps camps and points off it; soft ground may be built over (their clearings turn it to grass).
                if (TerrainRules.IsBlocking(t)) c.Take(new TilePos(x, y), r + 1);
                if (name != null) c.Point(name + (k + 1), new TilePos(x, y));
                k++;
            }
        }

        // The three points inside the base, as authored on Badlands (the fertile patch, the forest's edge, the gold veins).
        internal static ResourcePoint[] WithBase(params ResourcePoint[] outer)
        {
            var all = new ResourcePoint[outer.Length + 3];
            all[0] = P(6, 18, Resource.Food, 0); all[1] = P(21, 4, Resource.Wood, 0); all[2] = P(21, 17, Resource.Gold, 0);
            Array.Copy(outer, 0, all, 3, outer.Length);
            return all;
        }

        /// <summary>An odd triangle wave in [-1000, 1000] with this period: tri(-u) = -tri(u), so a river drawn with it is its own mirror.</summary>
        internal static int Tri(int u, int period)
        {
            if (period <= 0) return 0;
            int sign = u < 0 ? -1 : 1;
            long t = Math.Abs(u) % period, q = period, v;
            if (t * 4 < q) v = 4000 * t / q;
            else if (t * 4 < 3 * q) v = 2000 - 4000 * t / q;
            else v = 4000 * t / q - 4000;
            return sign * (int)v;
        }

        // ---------------- Splitwater ----------------

        static LayoutSpec Splitwater()
        {
            int a1 = 0, p1 = 1, a2 = 0, p2 = 1;
            int Bend(int u) { return a1 * Tri(u, p1) / 1000 + a2 * Tri(u, p2) / 1000; }
            const int W = 3;
            return new LayoutSpec
            {
                Layout = MapLayout.Splitwater,
                Lanes = new[]
                {
                    new[] { T(12, 16), T(12, 80), T(47, 115), T(111, 115) },
                    new[] { T(16, 16), T(111, 111) },
                    new[] { T(16, 12), T(80, 12), T(115, 47), T(115, 111) },
                },
                LaneBridges = new[] { true, false, true },
                ForestPercent = 42,
                Small = new[] { T(24, 44), T(40, 66), T(44, 24), T(66, 40) },
                Large = new[] { T(30, 62), T(62, 30) },
                BossTwin = true,
                Resources = WithBase(
                    P(24, 34, Resource.Food, 1), P(34, 24, Resource.Wood, 1), P(5, 42, Resource.Gold, 1), P(42, 5, Resource.Food, 1),
                    P(20, 62, Resource.Wood, 2), P(62, 20, Resource.Gold, 2), P(42, 54, Resource.Food, 2), P(54, 42, Resource.Wood, 2),
                    P(30, 76, Resource.Gold, 3), P(76, 30, Resource.Gold, 3)),
                RocksLo = 2, RocksHi = 4,
                RockArea = (c, x, y) => c.Open(x, y, 7, 0),
                Ground = c =>
                {
                    // The river: |v - bend(u)| <= W, bend an odd sum of two triangle waves the seed shapes; sand banks beside it.
                    a1 = c.Pick(3, 6); p1 = c.Pick(60, 96); a2 = c.Pick(0, 2); p2 = c.Pick(22, 38);
                    for (int y = 0; y < MapCanvas.N; y++)
                        for (int x = 0; x < MapCanvas.N; x++)
                        {
                            int u = x - y, off = Math.Abs(x + y - B - Bend(u));
                            if (off <= W) c.T[y * MapCanvas.N + x] = Terrain.Water;
                            else if (off <= W + 2 && c.Chance(x, y, 311, 40)) c.T[y * MapCanvas.N + x] = Terrain.Dune;
                        }
                },
                Extras = c =>
                {
                    // Side fords between the middle ford and the bridges, and two sandbars out past the bridges: the
                    // boss's island and its twin's.
                    int uf = c.Pick(28, 48);
                    int ub = c.PickOdd(85, 97);
                    for (int y = 0; y < MapCanvas.N; y++)
                        for (int x = 0; x < MapCanvas.N; x++)
                        {
                            if (c.Get(x, y) != Terrain.Water) continue;
                            int u = x - y;
                            if (Math.Abs(u + uf) <= 2 || Math.Abs(u + ub) <= 4) c.Set(x, y, Terrain.Ford);
                        }
                    c.BossU = -ub;
                    var boss = new TilePos((B - ub) / 2, B - (B - ub) / 2);
                    for (int y = boss.Y - 2; y <= boss.Y + 2; y++)
                        for (int x = boss.X - 2; x <= boss.X + 2; x++) c.Set(x, y, Terrain.Grass);
                    // Ruins of toll houses on the near bank, one by each bridge's approach and one by the middle ford.
                    for (int k = 0; k < 2; k++)
                    {
                        int u = k == 0 ? c.Pick(-60, -50) : c.Pick(8, 18);
                        int v = -(W + 9 + c.Pick(0, 3));
                        v += Bend(u);
                        if (((u + v) & 1) != 0) v--;
                        int x = (u + v + B + 1) / 2, y = (v - u + B + 1) / 2;
                        c.Blob(x, y, 3, 2, Terrain.Ruins, 55, 520 + k, (tx, ty) => c.Get(tx, ty) == Terrain.Grass || c.Get(tx, ty) == Terrain.Dune);
                        c.Point(k == 0 ? "tollHouse" : "fordRuins", new TilePos(x, y));
                    }
                },
                NameCrossing = (c, lane, bridge, at) =>
                {
                    if (lane == 0) return "northBridge";
                    if (lane == 2) return "southBridge";
                    if (lane == 1) return "midFord";
                    int u = at.X - at.Y;
                    if (Math.Abs(u) < 64) return u < 0 ? "ford1" : "ford2";
                    return u < 0 ? "sandbar1" : "sandbar2";
                },
            };
        }

        // ---------------- Sawtooth Gorge ----------------

        static LayoutSpec Gorge()
        {
            int teeth = 3;
            var period = new int[2];
            var gaps = new int[2][];
            const int WallStart = 60, WallInner = 13, WallOuter = 28, TrailLo = 36, TrailHi = 39;
            int Side(int x, int y) { int s = x + y; return (x < y ? -1 : 1) * (s < B ? 1 : -1); }
            return new LayoutSpec
            {
                Layout = MapLayout.SawtoothGorge,
                Lanes = new[] { new[] { T(16, 16), T(111, 111) } },
                LaneHalfWidth = 4,
                ForestPercent = 32,
                Small = new[] { T(10, 58), T(30, 84), T(58, 10), T(84, 30) },
                Large = new[] { T(22, 78), T(78, 22) },
                BossULo = -79, BossUHi = -63, BossTwin = true,
                Resources = WithBase(
                    P(5, 42, Resource.Gold, 1), P(42, 5, Resource.Food, 1), P(32, 14, Resource.Wood, 1), P(14, 32, Resource.Food, 1),
                    P(8, 74, Resource.Wood, 2), P(74, 8, Resource.Gold, 2), P(18, 66, Resource.Food, 2), P(66, 18, Resource.Wood, 2),
                    P(16, 96, Resource.Gold, 3), P(96, 16, Resource.Gold, 3)),
                RocksLo = 3, RocksHi = 6,
                RockArea = (c, x, y) => Math.Abs(x - y) >= 46,
                Ground = c =>
                {
                    teeth = c.Pick(2, 4);
                    period[0] = c.Pick(9, 15); period[1] = c.Pick(9, 15);
                    gaps[0] = new[] { c.Pick(64, 80), c.Pick(96, 114) };
                    gaps[1] = new[] { c.Pick(64, 80), c.Pick(96, 114) };
                    for (int i = 0; i < MapCanvas.N * MapCanvas.N / 2; i++)
                    {
                        int x = i % MapCanvas.N, y = i / MapCanvas.N;
                        int a = Math.Abs(x - y), s = x + y, sf = Math.Min(s, 2 * B - s);
                        if (sf < WallStart) continue;
                        int side = Side(x, y), si = side < 0 ? 0 : 1;
                        // The canyon's inner edge is saw-toothed: it steps out and drops back every period tiles.
                        int inner = WallInner + (sf % period[si]) * teeth / period[si];
                        // The walls rise from the plain: thin where they start near the towns.
                        int outer = Math.Min(WallOuter, inner + 4 + (sf - WallStart));
                        if (a > inner && a <= outer)
                        {
                            bool gap = false;
                            foreach (int g in gaps[si]) if (Math.Abs(sf - g) <= 2) gap = true;
                            c.Set(x, y, gap ? Terrain.Dune : Terrain.Mesa);
                        }
                        else if (a >= TrailLo && a <= TrailHi) c.Set(x, y, Terrain.Dirt);
                    }
                    for (int si = 0; si < 2; si++)
                        for (int k = 0; k < 2; k++)
                        {
                            int g = gaps[si][k], mid = (WallInner + WallOuter) / 2;
                            // Player 0's side: left wall (side -1) has x < y; right wall (side +1) x > y.
                            int x = si == 0 ? (g - mid) / 2 : (g + mid) / 2, y = g - x;
                            c.Point((si == 0 ? "westGap" : "eastGap") + (k + 1), new TilePos(x, y));
                        }
                    c.Point("northPass", new TilePos((B - 37) / 2, B - (B - 37) / 2));
                    c.Point("southPass", new TilePos(B - (B - 37) / 2, (B - 37) / 2));
                },
                Extras = c =>
                {
                    // Wreckage on the canyon floor near the middle (cover beside the road), and dune fields in the passes.
                    for (int i = 0; i < MapCanvas.N * MapCanvas.N / 2; i++)
                    {
                        int x = i % MapCanvas.N, y = i / MapCanvas.N;
                        int a = Math.Abs(x - y), s = x + y, sf = Math.Min(s, 2 * B - s);
                        if (sf >= 104 && a >= 8 && a <= 11 && c.Get(x, y) == Terrain.Grass && c.Chance(x, y, 640, 38)) c.Set(x, y, Terrain.Ruins);
                    }
                    c.Point("wreck", new TilePos(58, 68));
                    int fields = c.Pick(2, 4);
                    for (int k = 0; k < fields; k++)
                    {
                        int along = c.Pick(66, 118), off = c.Pick(41, 56) * (k % 2 == 0 ? -1 : 1);
                        if (((along + off) & 1) != 0) along--;
                        int x = (along + off) / 2, y = along - x;
                        c.Blob(x, y, c.Pick(3, 5), c.Pick(2, 4), Terrain.Dune, 85, 700 + k,
                            (tx, ty) => c.Get(tx, ty) == Terrain.Grass && Math.Abs(tx - ty) > WallOuter + 2);
                    }
                },
            };
        }

        // ---------------- Bitter Flats ----------------

        static LayoutSpec Flats()
        {
            // The salt pan: a rough disc round the middle whose shore wobbles (every term is the same for a tile and its mirror).
            bool Pan(int x, int y)
            {
                int u = x - y, v = x + y - B;
                int r = 37 + Tri(u, 46) * Tri(v, 38) / 250000 + Math.Abs(Tri(u + v, 30)) / 500;
                return CentreSq(x, y) <= 4 * r * r;
            }
            return new LayoutSpec
            {
                Layout = MapLayout.BitterFlats,
                Lanes = new[]
                {
                    new[] { T(12, 16), T(12, 115), T(111, 115) },
                    new[] { T(16, 12), T(115, 12), T(115, 111) },
                },
                Arroyo = true,
                ForestPercent = 36,
                // The small camps on the grass by the trails; the large ones out on the pan either side of the ghost town,
                // a short ride from the other side's pair, so the middle is worth fighting over.
                Small = new[] { T(24, 44), T(30, 78), T(44, 24), T(78, 30) },
                Large = new[] { T(42, 58), T(58, 42) },
                BossULo = -41, BossUHi = -31,
                // Wood and food on the grass rim (no tree boxes on the salt); the pan itself holds only gold.
                Resources = WithBase(
                    P(24, 34, Resource.Food, 1), P(34, 24, Resource.Wood, 1), P(5, 42, Resource.Gold, 1), P(42, 5, Resource.Food, 1),
                    P(18, 60, Resource.Wood, 2), P(60, 18, Resource.Gold, 2), P(22, 94, Resource.Food, 2), P(94, 22, Resource.Wood, 2),
                    P(36, 84, Resource.Gold, 3), P(84, 36, Resource.Gold, 3)),
                RocksLo = 2, RocksHi = 4,
                RockArea = (c, x, y) => c.Get(x, y) == Terrain.Salt && CentreSq(x, y) > 68 * 68,
                Ground = c =>
                {
                    for (int y = 0; y < MapCanvas.N; y++)
                        for (int x = 0; x < MapCanvas.N; x++)
                            if (Pan(x, y)) c.T[y * MapCanvas.N + x] = Terrain.Salt;
                },
                Extras = c =>
                {
                    // The ghost town: blocks of ruins on a grid of streets round the middle, the railway through it.
                    // Painted on the lower half; the canvas mirrors it.
                    for (int y = 49; y <= 63; y++)
                        for (int x = 49; x <= 78; x++)
                        {
                            bool street = (x - 49) % 7 >= 5 || (63 - y) % 7 < 2 || Math.Abs(x + y - B) <= 4;
                            if (!street && c.Get(x, y) == Terrain.Salt && c.Chance(x, y, 810, 62)) c.Set(x, y, Terrain.Ruins);
                        }
                    c.Point("ghostTown", new TilePos(63, 63));
                    c.Point("northTrail", new TilePos(12, 115));
                    c.Point("southTrail", new TilePos(115, 12));
                    // The dune belt: a broken ring round the town, open toward each town and along the railway, so a
                    // posse riding in from a trail slogs through sand or goes round by a gap.
                    int ring = c.Pick(23, 26), gap = c.Pick(11, 15);
                    for (int y = 0; y < MapCanvas.N; y++)
                        for (int x = 0; x < MapCanvas.N; x++)
                        {
                            int d = CentreSq(x, y);
                            if (d < 4 * ring * ring || d > 4 * (ring + 5) * (ring + 5)) continue;
                            if (Math.Abs(x - y) <= gap || Math.Abs(x + y - B) <= gap) continue;
                            if (c.Get(x, y) == Terrain.Salt && c.Chance(x, y, 900, 86)) c.Set(x, y, Terrain.Dune);
                        }
                    c.Point("duneBelt1", new TilePos(63 - ring - 1, 63));
                    c.Point("duneBelt2", new TilePos(63, 63 - ring - 1));
                },
            };
        }

        // ---------------- Crown Mesa ----------------

        static LayoutSpec Crown()
        {
            int slot = 1;
            bool Crowned(MapCanvas c, int x, int y, int grow)
            {
                int dx = 2 * x - B, dy = 2 * y - B;
                int r = 13 + c.CellRoll(x, y, 8, 1201, 4) + grow;
                return dx * dx + dy * dy <= 4 * r * r;
            }
            return new LayoutSpec
            {
                Layout = MapLayout.CrownMesa,
                Lanes = new[]
                {
                    new[] { T(16, 20), T(30, 50), T(47, 80), T(77, 97), T(107, 111) },
                    new[] { T(20, 16), T(50, 30), T(80, 47), T(97, 77), T(111, 107) },
                },
                TowerSide = -1,
                ForestPercent = 45,
                // Rich camps: one small camp a side out by the edge, and four large ones, two beyond each road and two at
                // the mesa's foot inside the ring, facing each town.
                Small = new[] { T(14, 60), T(60, 14) },
                Large = new[] { T(24, 84), T(84, 24), T(42, 60), T(60, 42) },
                BossULo = -67, BossUHi = -51, BossTwin = true,
                Resources = WithBase(
                    P(6, 40, Resource.Gold, 1), P(40, 6, Resource.Food, 1), P(30, 38, Resource.Food, 1), P(38, 30, Resource.Wood, 1),
                    P(8, 70, Resource.Wood, 2), P(70, 8, Resource.Food, 2), P(16, 102, Resource.Gold, 2), P(102, 16, Resource.Gold, 2)),
                RocksLo = 2, RocksHi = 4,
                RockArea = (c, x, y) => { int dx = 2 * x - B, dy = 2 * y - B; return dx * dx + dy * dy >= 68 * 68; },
                Ground = c =>
                {
                    for (int y = 40; y <= 87; y++)
                        for (int x = 40; x <= 87; x++)
                            if (Crowned(c, x, y, 0)) c.T[y * MapCanvas.N + x] = Terrain.Mesa;
                },
                Extras = c =>
                {
                    // The slot canyon through the crown, along the line as far from both halls: sand floor, a fallen
                    // block or two, and a scree of ruins round the mesa's foot.
                    slot = c.Pick(1, 2);
                    for (int y = 40; y <= 87; y++)
                        for (int x = 40; x <= 87; x++)
                        {
                            int v = Math.Abs(x + y - B);
                            if (c.Get(x, y) == Terrain.Mesa && v <= slot) c.Set(x, y, c.Chance(x, y, 1301, 18) ? Terrain.Ruins : Terrain.Dune);
                            else if (c.Get(x, y) == Terrain.Grass && Crowned(c, x, y, 3) && !c.OnLane(x, y, 3) && c.Chance(x, y, 1302, 35))
                                c.Set(x, y, Terrain.Ruins);
                        }
                    c.Point("slot", new TilePos(63, 63));
                    c.Point("westRing", new TilePos(47, 80));
                    c.Point("eastRing", new TilePos(80, 47));
                },
            };
        }
        // ---------------- Hoarfrost Pass (snow) ----------------

        static LayoutSpec Hoarfrost()
        {
            // The mountain walls: everything further than this off the main diagonal (x - y) is rock. Wide by the towns,
            // narrowing to the saddle in the middle; the edge is ragged by 4x4 blocks.
            int Wall(MapCanvas c, int x, int y)
            {
                int s = x + y, sf = Math.Min(s, 2 * B - s);
                return 58 - Math.Max(0, sf - 40) * 14 / 87 + c.CellRoll(x, y, 4, 2101, 4);
            }
            return new LayoutSpec
            {
                Layout = MapLayout.HoarfrostPass,
                // Two short roads 15 tiles either side of the diagonal (137 tiles each; a Badlands trail is 198).
                Lanes = new[]
                {
                    new[] { T(14, 18), T(35, 57), T(70, 92), T(109, 113) },
                    new[] { T(18, 14), T(57, 35), T(92, 70), T(113, 109) },
                },
                ForestPercent = 30,
                // Every camp within a dozen tiles of a road: snow makes long walks dear.
                Small = new[] { T(38, 38), T(22, 52), T(52, 22) },
                Large = new[] { T(51, 51) },
                CampJitter = 2,
                BossULo = -35, BossUHi = -33, BossTwin = true,
                Resources = WithBase(
                    P(28, 28, Resource.Food, 1), P(8, 34, Resource.Gold, 1), P(34, 8, Resource.Wood, 1),
                    P(30, 64, Resource.Wood, 2), P(64, 30, Resource.Gold, 2), P(61, 47, Resource.Food, 2),
                    P(40, 70, Resource.Gold, 3), P(70, 40, Resource.Gold, 3)),
                PointJitter = 2,
                RocksLo = 1, RocksHi = 3,
                RockArea = (c, x, y) => Math.Abs(x - y) < 40,
                Ground = c =>
                {
                    for (int y = 0; y < MapCanvas.N; y++)
                        for (int x = 0; x < MapCanvas.N; x++)
                        {
                            int u = x - y, v = x + y - B;
                            if (Math.Abs(u) > Wall(c, x, y)) c.T[y * MapCanvas.N + x] = Terrain.Mesa;
                            // The frozen tarn on the saddle: an oval along the diagonal, between the roads.
                            // Hazards round: frozen hard, so a hero can cut across between the roads (fast, but poor footing).
                            else if (u * u * 196 + v * v * 64 <= 64 * 196) c.T[y * MapCanvas.N + x] = Terrain.Ice;
                        }
                    c.Point("tarn", new TilePos(63, 63));
                    c.Point("westRoad", new TilePos(52, 74));
                    c.Point("eastRoad", new TilePos(74, 52));
                },
                Extras = c =>
                {
                    // The old waystation: low walls between the tarn and each road, cover for whoever holds the saddle.
                    c.Blob(57, 70, 3, 2, Terrain.Ruins, 60, 2110, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 3));
                    c.Blob(70, 57, 3, 2, Terrain.Ruins, 60, 2111, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 3));
                    c.Point("waystation", new TilePos(57, 70));
                    // Snowdrifts (slow ground) off the roads.
                    Patches(c, c.Pick(3, 5), Terrain.Dune, 2, 3, 85, 2120, "drift", (x, y) => Math.Abs(x - y) < 44);
                },
            };
        }

        /// <summary>
        /// Hazards round: lava in a band rIn..rOut tiles round a spot, on the side away from the map's middle and a
        /// little past it (open toward the middle), over soft ground only, clear of the roads, camps, points and towers.
        /// </summary>
        static void LavaHorseshoe(MapCanvas c, TilePos at, int rIn, int rOut, int salt)
        {
            long ax = 2 * at.X - B, ay = 2 * at.Y - B, a2 = ax * ax + ay * ay;
            for (int dy = -rOut - 1; dy <= rOut + 1; dy++)
                for (int dx = -rOut - 1; dx <= rOut + 1; dx++)
                {
                    int x = at.X + dx, y = at.Y + dy, d2 = dx * dx + dy * dy;
                    if (!MapCanvas.In(x, y) || d2 < rIn * rIn) continue;
                    // A ragged outer edge: the last ring of tiles only now and then.
                    if (d2 > rOut * rOut && !(d2 <= (rOut + 1) * (rOut + 1) && c.Chance(x, y, salt, 35))) continue;
                    long dot = dx * ax + dy * ay;
                    if (dot < 0 && dot * dot * 16 > (long)d2 * a2) continue; // more than a little toward the middle: left open
                    var t = c.Get(x, y);
                    if (t != Terrain.Grass && t != Terrain.Dune && t != Terrain.Ruins && t != Terrain.Forest) continue;
                    if (c.OnLane(x, y, MapCheck.LavaOffLane + 1) || MapCanvas.InZone(x, y) || !c.Clear(x, y, 0)) continue;
                    c.Set(x, y, Terrain.Lava);
                }
        }

        /// <summary>Within a yard of a camp, a gathering spot or a tower (or a mirror of one): the ground there is kept clear.</summary>
        static bool Yard(MapCanvas c, int x, int y, int r)
        {
            for (int i = 0; i < c.Taken.Count; i++)
            {
                var p = c.Taken[i].Key;
                if (Math.Max(Math.Abs(p.X - x), Math.Abs(p.Y - y)) <= r) return true;
                var m = MapCanvas.Mirror(p);
                if (Math.Max(Math.Abs(m.X - x), Math.Abs(m.Y - y)) <= r) return true;
            }
            return false;
        }

        // ---------------- Longwinter Hollow (snowfall; hazards round) ----------------

        static LayoutSpec Longwinter()
        {
            int a1 = 0, p1 = 1;
            // The frozen creek: |v - bend(u)| <= W between the outer roads, bend an odd triangle wave (its own mirror).
            int Bend(int u) { return a1 * Tri(u, p1) / 1000; }
            const int W = 2, Reach = 72;
            return new LayoutSpec
            {
                Layout = MapLayout.LongwinterHollow,
                // The three Badlands roads, ploughed.
                Lanes = new[]
                {
                    new[] { T(12, 16), T(12, 80), T(47, 115), T(111, 115) },
                    new[] { T(16, 16), T(111, 111) },
                    new[] { T(16, 12), T(80, 12), T(115, 47), T(115, 111) },
                },
                ForestPercent = 14,
                Small = new[] { T(24, 44), T(40, 66), T(44, 24), T(66, 40) },
                Large = new[] { T(30, 62), T(62, 30) },
                // The Thunderbird roosts where the creek runs out, beyond the north trail.
                BossULo = -89, BossUHi = -83, BossTwin = true,
                // Fuel is the plan: no wood near town beyond the stand inside it, one contested stand by the creek and
                // one far out past the north trail.
                Resources = WithBase(
                    P(24, 34, Resource.Food, 1), P(34, 24, Resource.Food, 1), P(5, 42, Resource.Gold, 1), P(42, 5, Resource.Gold, 1),
                    P(20, 62, Resource.Gold, 2), P(62, 20, Resource.Food, 2), P(46, 56, Resource.Wood, 2),
                    P(30, 80, Resource.Wood, 3), P(80, 30, Resource.Gold, 3)),
                RocksLo = 1, RocksHi = 3,
                RockArea = (c, x, y) => Math.Abs(x + y - B) > 14,
                Ground = c =>
                {
                    a1 = c.Pick(3, 6); p1 = c.Pick(52, 84);
                    for (int y = 0; y < MapCanvas.N; y++)
                        for (int x = 0; x < MapCanvas.N; x++)
                        {
                            int u = x - y;
                            if (Math.Abs(u) <= Reach && Math.Abs(x + y - B - Bend(u)) <= W) c.T[y * MapCanvas.N + x] = Terrain.Ice;
                        }
                    c.Point("creek", new TilePos(63, 63));
                    c.Point("creekWest", new TilePos(38, 89));
                    c.Point("creekEast", new TilePos(89, 38));
                },
                Extras = c =>
                {
                    // A line shack either side of main street on the near bank: the only cover by the creek.
                    c.Blob(50, 66, 3, 2, Terrain.Ruins, 60, 2510, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 3));
                    c.Blob(66, 50, 3, 2, Terrain.Ruins, 60, 2511, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 3));
                    c.Point("lineShack", new TilePos(50, 66));
                },
                // The snow: every open tile left, but for the ploughed roads' shoulders, the towns and the yards.
                Finish = (c, points) =>
                {
                    for (int i = 0; i < MapCanvas.N * MapCanvas.N / 2; i++)
                    {
                        int x = i % MapCanvas.N, y = i / MapCanvas.N;
                        if (c.Get(x, y) != Terrain.Grass || MapCanvas.InZone(x, y) || c.OnLane(x, y, 3) || Yard(c, x, y, 3)) continue;
                        if (c.Chance(x, y, 2520, 94)) c.Set(x, y, Terrain.Dune);
                    }
                },
            };
        }

        // ---------------- Hangmoss Bayou (fog, night; hazards round) ----------------

        static LayoutSpec Bayou()
        {
            int a1 = 0, p1 = 1, uf = 62;
            // The slough before player 0's town: |v - (Slough + bend(u))| <= W; the canvas mirrors it for player 1.
            int Bend(int u) { return a1 * Tri(u, p1) / 1000; }
            const int Slough = -50, W = 2, Lagoon = 8, Islet = 4;
            // Where the camps and gathering spots are meant to stand, so the thickets and pools keep off them.
            var keep = new[]
            {
                T(30, 30), T(8, 58), T(58, 8), T(26, 70), T(70, 26), T(44, 44),
                T(26, 38), T(38, 26), T(6, 40), T(40, 6), T(14, 82), T(82, 14), T(32, 86), T(86, 32), T(54, 54),
            };
            return new LayoutSpec
            {
                Layout = MapLayout.HangmossBayou,
                // Two roads that climb the map in steps, turning six times each (160 tiles; a Badlands trail is 198).
                // Each is its own mirror across the middle line, and the other's across the main diagonal.
                Lanes = new[]
                {
                    new[] { T(14, 18), T(18, 46), T(38, 58), T(44, 83), T(69, 89), T(81, 109), T(109, 113) },
                    new[] { T(18, 14), T(46, 18), T(58, 38), T(83, 44), T(89, 69), T(109, 81), T(113, 109) },
                },
                TowerSide = -1,
                ForestPercent = 62,
                // Night stalkers in packs near the towns, a bog lurker past each slough, and Old Hollowback on the way
                // up the middle to the best gold.
                SmallKind = "stalkers", LargeKind = "lurker",
                Small = new[] { T(30, 30), T(8, 58), T(58, 8) },
                Large = new[] { T(26, 70), T(70, 26) },
                Guard = new[] { T(44, 44) }, GuardKind = "hollowback",
                CampJitter = 1,
                // The Thunderbird on the islet in the middle of the lagoon.
                BossULo = -1, BossUHi = -1,
                Resources = WithBase(
                    P(26, 38, Resource.Food, 1), P(38, 26, Resource.Wood, 1), P(6, 40, Resource.Gold, 1), P(40, 6, Resource.Food, 1),
                    P(14, 82, Resource.Wood, 2), P(82, 14, Resource.Gold, 2), P(32, 86, Resource.Food, 2), P(86, 32, Resource.Wood, 2),
                    P(54, 54, Resource.Gold, 3)),
                PointJitter = 1,
                Ground = c =>
                {
                    a1 = c.Pick(2, 5); p1 = c.Pick(40, 72);
                    for (int i = 0; i < MapCanvas.N * MapCanvas.N / 2; i++)
                    {
                        int x = i % MapCanvas.N, y = i / MapCanvas.N, u = x - y, v = x + y - B;
                        if (Math.Abs(v - Slough - Bend(u)) <= W || CentreSq(x, y) <= 4 * Lagoon * Lagoon) c.Set(x, y, Terrain.Water);
                    }
                    c.Point("lagoon", new TilePos(63, 63));
                    c.Point("nearSlough", new TilePos(38, 38));
                    c.Point("farSlough", new TilePos(88, 88));
                },
                Extras = c =>
                {
                    // Side fords over the slough: one on the main diagonal (the way up the middle) and one out by each
                    // edge; causeways along the diagonal out to the islet.
                    uf = c.Pick(58, 68);
                    for (int i = 0; i < MapCanvas.N * MapCanvas.N / 2; i++)
                    {
                        int x = i % MapCanvas.N, y = i / MapCanvas.N, u = x - y;
                        if (c.Get(x, y) != Terrain.Water) continue;
                        int d = CentreSq(x, y);
                        if (d <= 4 * Islet * Islet) c.Set(x, y, Terrain.Grass);
                        else if (d <= 4 * Lagoon * Lagoon) { if (Math.Abs(u) <= 1) c.Set(x, y, Terrain.Ford); }
                        else if (Math.Abs(u) <= 2 || Math.Abs(Math.Abs(u) - uf) <= 2) c.Set(x, y, Terrain.Ford);
                    }
                    // Stilt shacks gone to ruin by each road's ford.
                    c.Blob(21, 55, 3, 2, Terrain.Ruins, 55, 2620, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 3));
                    c.Blob(55, 21, 3, 2, Terrain.Ruins, 55, 2621, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 3));
                    c.Point("stiltShacks", new TilePos(21, 55));
                    // Thickets: cypress and cane too dense to walk, in a band beside the roads. Open lanes through them
                    // every third 8x8 block along the map (so no stretch of road is walled for more than 24 tiles), and
                    // the seed opens more.
                    for (int i = 0; i < MapCanvas.N * MapCanvas.N / 2; i++)
                    {
                        int x = i % MapCanvas.N, y = i / MapCanvas.N;
                        if (c.Get(x, y) != Terrain.Grass || c.OnLane(x, y, 4) || !c.OnLane(x, y, 8)) continue;
                        if ((x / 8 + y / 8) % 3 == 0 || c.CellRoll(x, y, 8, 2601, 100) >= 78) continue;
                        if (MapCanvas.InZone(x, y) || MapCanvas.HallDistSq(x, y) < 22 * 22 || !c.Clear(x, y, 2) || !Far(keep, x, y, 7)) continue;
                        if (Math.Abs(x + y - B - Slough) <= W + 8 || Math.Abs(x + y - B) < 4) continue; // the sloughs' banks and the middle line stay open
                        c.Set(x, y, Terrain.Mesa);
                    }
                    // Still pools back in the trees.
                    Patches(c, c.Pick(3, 5), Terrain.Water, 2, 3, 100, 2610, "pool", (x, y) => Far(keep, x, y, 10) && CentreSq(x, y) > 4 * 16 * 16);
                },
                NameCrossing = (c, lane, bridge, at) =>
                {
                    bool far = at.X + at.Y > B;
                    if (CentreSq(at.X, at.Y) <= 4 * (Lagoon + 2) * (Lagoon + 2)) return "causeway";
                    if (lane >= 0) return (far ? "far" : "near") + (lane == 0 ? "WestFord" : "EastFord");
                    return (far ? "far" : "near") + (Math.Abs(at.X - at.Y) <= 6 ? "MidFord" : "SideFord");
                },
            };
        }

        // ---------------- Thunderhead Strand (thunderstorm) ----------------

        static LayoutSpec Strand()
        {
            int sea = 36;
            // Squared distance in tiles from the nearer far corner, (0,127) or (127,0): the bays are discs round them.
            int Corner(int x, int y) { return Math.Min(x * x + (B - y) * (B - y), (B - x) * (B - x) + y * y); }
            int Shore(int x, int y) { return sea + Math.Abs(Tri(x + y - B, 26)) * 3 / 1000; }
            // Where the camps and gathering spots are meant to stand, so the tide pools keep off them.
            var keep = new[]
            {
                T(26, 46), T(40, 74), T(46, 26), T(74, 40), T(34, 62), T(62, 34),
                T(24, 34), T(34, 24), T(20, 62), T(62, 20), T(48, 58), T(58, 48), T(28, 80), T(80, 28),
            };
            return new LayoutSpec
            {
                Layout = MapLayout.ThunderheadStrand,
                // Three wide roads as far apart as the map allows; the outer two swing round the bays along the beach.
                Lanes = new[]
                {
                    new[] { T(12, 16), T(12, 74), T(53, 115), T(111, 115) },
                    new[] { T(16, 16), T(111, 111) },
                    new[] { T(16, 12), T(74, 12), T(115, 53), T(115, 111) },
                },
                LaneHalfWidth = 3,
                ForestPercent = 5,
                Small = new[] { T(26, 46), T(40, 74), T(46, 26), T(74, 40) },
                Large = new[] { T(34, 62), T(62, 34) },
                BossTwin = true,
                Resources = WithBase(
                    P(24, 34, Resource.Food, 1), P(34, 24, Resource.Wood, 1), P(5, 42, Resource.Gold, 1), P(42, 5, Resource.Food, 1),
                    P(20, 62, Resource.Wood, 2), P(62, 20, Resource.Gold, 2), P(48, 58, Resource.Food, 2), P(58, 48, Resource.Wood, 2),
                    P(28, 80, Resource.Gold, 3), P(80, 28, Resource.Gold, 3)),
                Ground = c =>
                {
                    sea = c.Pick(34, 38);
                    for (int y = 0; y < MapCanvas.N; y++)
                        for (int x = 0; x < MapCanvas.N; x++)
                        {
                            int d = Corner(x, y), r = Shore(x, y);
                            // Deep water, three tiles of shallows a unit can wade (slowly), then beach sand.
                            if (d <= (r - 3) * (r - 3)) c.T[y * MapCanvas.N + x] = Terrain.Water;
                            else if (d <= r * r) c.T[y * MapCanvas.N + x] = Terrain.Ford;
                            else if (d <= (r + 4) * (r + 4) && c.Chance(x, y, 2201, 40)) c.T[y * MapCanvas.N + x] = Terrain.Dune;
                        }
                },
                Extras = c =>
                {
                    // The boss's tidal island in the north-west bay (its twin's in the south-east): a grass islet ringed
                    // by shallows, and a causeway of shallows along the middle line back to the beach.
                    int ub = c.PickOdd(89, 95);
                    c.BossU = -ub;
                    var boss = new TilePos((B - ub) / 2, B - (B - ub) / 2);
                    int far = boss.X * boss.X + (B - boss.Y) * (B - boss.Y);
                    for (int y = MapCanvas.N / 2; y < MapCanvas.N; y++)
                        for (int x = 0; x < MapCanvas.N / 2; x++)
                        {
                            int dx = x - boss.X, dy = y - boss.Y, d = dx * dx + dy * dy;
                            if (d <= 4 * 4) c.Set(x, y, Terrain.Grass);
                            else if (c.Get(x, y) != Terrain.Water) continue;
                            else if (d <= 6 * 6) c.Set(x, y, Terrain.Ford);
                            else if (Math.Abs(x + y - B) <= 2 && x * x + (B - y) * (B - y) >= far) c.Set(x, y, Terrain.Ford);
                        }
                    c.Point("northIsland", boss);
                    c.Point("southIsland", MapCanvas.Mirror(boss));
                    // Tide pools on the open ground between the roads: the only things to walk round out there.
                    Patches(c, c.Pick(2, 4), Terrain.Water, 2, 3, 100, 2210, "pool", (x, y) => Corner(x, y) > 52 * 52 && Far(keep, x, y, 11));
                },
                NameCrossing = (c, lane, bridge, at) => at.X < at.Y ? "northShallows" : "southShallows",
            };
        }

        // ---------------- Windscour Prairie (hurricane) ----------------

        static LayoutSpec Prairie()
        {
            int period = 34, belt = 40;
            const int Gap = 10;
            return new LayoutSpec
            {
                Layout = MapLayout.WindscourPrairie,
                // Three straight roads along the main diagonal, 24 tiles apart. A wind along the other diagonal crosses
                // all three, and the map is (but for the seed's small shifts) also its own mirror across the main
                // diagonal, so that wind treats both towns alike.
                Lanes = new[]
                {
                    new[] { T(12, 16), T(16, 50), T(77, 111), T(111, 115) },
                    new[] { T(16, 16), T(111, 111) },
                    new[] { T(16, 12), T(50, 16), T(111, 77), T(115, 111) },
                },
                ForestPercent = 4,
                // The camps all lie out beyond the outer roads, by the tree lines.
                Small = new[] { T(20, 66), T(34, 86), T(66, 20), T(86, 34) },
                Large = new[] { T(16, 92), T(92, 16) },
                BossULo = -81, BossUHi = -71, BossTwin = true,
                Resources = WithBase(
                    P(26, 34, Resource.Food, 1), P(34, 26, Resource.Wood, 1), P(5, 42, Resource.Gold, 1), P(42, 5, Resource.Food, 1),
                    P(8, 62, Resource.Wood, 2), P(62, 8, Resource.Gold, 2), P(38, 64, Resource.Food, 2), P(64, 38, Resource.Wood, 2),
                    P(10, 106, Resource.Gold, 3), P(106, 10, Resource.Gold, 3)),
                Ground = c =>
                {
                    period = c.Pick(30, 38); belt = c.Pick(36, 46);
                    for (int y = 0; y < MapCanvas.N; y++)
                        for (int x = 0; x < MapCanvas.N; x++)
                        {
                            int a = Math.Abs(x - y), s = x + y, sf = Math.Min(s, 2 * B - s);
                            // Bluff lines half way between the roads: low rock three tiles thick, a gap every period
                            // (one always at the middle). They lie along the roads, so across the wind.
                            if (a >= 16 && a <= 18 && sf >= 58 && (B - sf) % period >= Gap) c.T[y * MapCanvas.N + x] = Terrain.Mesa;
                            // Shelterbelts beyond the outer roads: tree lines with gaps, passable but slow going.
                            else if (a >= 49 && a <= 52 && sf >= 72 && (B - sf + 9) % belt >= Gap) c.T[y * MapCanvas.N + x] = Terrain.Forest;
                        }
                    c.Point("westBluff", new TilePos(55, 72));
                    c.Point("eastBluff", new TilePos(72, 55));
                },
                Extras = c =>
                {
                    // A ruined homestead beside each outer road: the only cover on the prairie.
                    c.Blob(30, 72, 3, 2, Terrain.Ruins, 55, 2310, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 3));
                    c.Blob(72, 30, 3, 2, Terrain.Ruins, 55, 2311, (tx, ty) => c.Get(tx, ty) == Terrain.Grass && !c.OnLane(tx, ty, 3));
                    c.Point("westHomestead", new TilePos(30, 72));
                    c.Point("eastHomestead", new TilePos(72, 30));
                },
            };
        }

        // ---------------- Ashfall Caldera (ash) ----------------

        static LayoutSpec Caldera()
        {
            const int RimOuter = 36;
            int RimInner(MapCanvas c, int x, int y) { return 30 + c.CellRoll(x, y, 4, 2401, 3); }
            return new LayoutSpec
            {
                Layout = MapLayout.AshfallCaldera,
                // Two short roads (133 tiles) that each pass through two gates in the crater rim and cross the bowl 17
                // tiles from its middle. The lane painter cuts the gates, five tiles wide.
                Lanes = new[]
                {
                    new[] { T(16, 20), T(40, 64), T(63, 87), T(107, 111) },
                    new[] { T(20, 16), T(64, 40), T(87, 63), T(111, 107) },
                },
                TowerSide = -1,
                ForestPercent = 8,
                // One small camp inside the bowl on the town's side, one out on each flank, and a large one by each side door.
                Small = new[] { T(47, 47), T(20, 72), T(72, 20) },
                Large = new[] { T(28, 92), T(92, 28) },
                // The boss in the middle of the bowl, as far from both towns and both roads.
                BossULo = -1, BossUHi = -1,
                Resources = WithBase(
                    P(28, 28, Resource.Food, 1), P(8, 36, Resource.Gold, 1), P(36, 8, Resource.Wood, 1),
                    P(12, 58, Resource.Wood, 2), P(58, 12, Resource.Gold, 2), P(34, 34, Resource.Food, 2),
                    P(54, 60, Resource.Gold, 3), P(60, 54, Resource.Gold, 3)),
                PointJitter = 2,
                RocksLo = 2, RocksHi = 4,
                RockArea = (c, x, y) => CentreSq(x, y) >= 82 * 82,
                // Hazards round: a horseshoe of lava round each of the bowl's gold veins, open only toward the vent in
                // the middle where the Thunderbird sits: walk in past the boss, or burn across.
                Finish = (c, points) =>
                {
                    foreach (var p in points)
                        if (p.Tier == 3 && p.Kind == Resource.Gold) LavaHorseshoe(c, p.Pos, 5, 7, 2430);
                },
                Ground = c =>
                {
                    for (int y = 0; y < MapCanvas.N; y++)
                        for (int x = 0; x < MapCanvas.N; x++)
                        {
                            int d = CentreSq(x, y), inner = RimInner(c, x, y);
                            if (d < 4 * inner * inner || d > 4 * RimOuter * RimOuter) continue;
                            // The side doors: a narrow cleft at each end of the middle line, out to the flank camps.
                            c.T[y * MapCanvas.N + x] = Math.Abs(x + y - B) <= 1 ? Terrain.Dune : Terrain.Mesa;
                        }
                    c.Point("northDoor", new TilePos(40, 87));
                    c.Point("southDoor", new TilePos(87, 40));
                },
                Extras = c =>
                {
                    for (int y = 0; y < MapCanvas.N; y++)
                        for (int x = 0; x < MapCanvas.N; x++)
                        {
                            if (c.Get(x, y) != Terrain.Grass || c.OnLane(x, y, 4)) continue;
                            int d = CentreSq(x, y);
                            // Vent stones round the boss (cover), and ash drifts (slow ground) in clumps over the bowl's floor.
                            if (d >= 14 * 14 && d <= 20 * 20) { if (c.Chance(x, y, 2410, 38)) c.Set(x, y, Terrain.Ruins); }
                            else if (d > 22 * 22 && d < 56 * 56 && c.CellRoll(x, y, 4, 2411, 100) < 26 && c.Chance(x, y, 2412, 80)) c.Set(x, y, Terrain.Dune);
                        }
                    c.Point("bowl", new TilePos(63, 64));
                    // Cinder fields outside the rim.
                    Patches(c, c.Pick(3, 5), Terrain.Dune, 2, 4, 85, 2420, "cinders", (x, y) => CentreSq(x, y) >= 80 * 80);
                },
            };
        }
    }
}
