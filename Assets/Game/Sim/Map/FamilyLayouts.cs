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
    /// <item>Bitter Flats: the two outer trails only, round a wide open salt flat with a ghost town in the middle, dune
    /// ridges and the railway across it.</item>
    /// <item>Crown Mesa: two roads ring a great central mesa; a slot canyon cuts through its crown between them.</item>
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
            }
            throw new ArgumentException("not a Badlands-family layout: " + layout);
        }

        static ResourcePoint P(int x, int y, Resource kind, int tier) { return new ResourcePoint { Pos = new TilePos(x, y), Kind = kind, Tier = tier }; }

        static TilePos T(int x, int y) { return new TilePos(x, y); }

        // The three points inside the base, as authored on Badlands (the fertile patch, the forest's edge, the gold veins).
        static ResourcePoint[] WithBase(params ResourcePoint[] outer)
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
            return new LayoutSpec
            {
                Layout = MapLayout.BitterFlats,
                Lanes = new[]
                {
                    new[] { T(12, 16), T(12, 115), T(111, 115) },
                    new[] { T(16, 12), T(115, 12), T(115, 111) },
                },
                Arroyo = true,
                ForestPercent = 50,
                Small = new[] { T(24, 44), T(44, 70), T(44, 24), T(70, 44) },
                Large = new[] { T(30, 64), T(64, 30) },
                BossULo = -33, BossUHi = -15,
                Resources = WithBase(
                    P(24, 34, Resource.Food, 1), P(34, 24, Resource.Wood, 1), P(5, 42, Resource.Gold, 1), P(42, 5, Resource.Food, 1),
                    P(20, 62, Resource.Wood, 2), P(62, 20, Resource.Gold, 2), P(40, 56, Resource.Food, 2), P(56, 40, Resource.Wood, 2),
                    P(36, 84, Resource.Gold, 3), P(84, 36, Resource.Gold, 3)),
                RocksLo = 3, RocksHi = 5,
                RockArea = (c, x, y) => c.Get(x, y) == Terrain.Salt,
                Ground = c =>
                {
                    for (int y = 18; y <= 109; y++)
                        for (int x = 18; x <= 109; x++)
                            if (MapCanvas.HallDistSq(x, y) >= 20 * 20) c.T[y * MapCanvas.N + x] = Terrain.Salt;
                },
                Extras = c =>
                {
                    // The ghost town: a ring of ruins round the middle, cut by two cross streets and the railway.
                    for (int y = 50; y <= 77; y++)
                        for (int x = 50; x <= 77; x++)
                        {
                            int dx = Math.Abs(2 * x - B), dy = Math.Abs(2 * y - B), ring = Math.Max(dx, dy);
                            if (ring < 13 || ring > 21 || dx <= 2 || dy <= 2 || Math.Abs(x + y - B) <= 4) continue;
                            if (c.Get(x, y) == Terrain.Salt && c.Chance(x, y, 810, 48)) c.Set(x, y, Terrain.Ruins);
                        }
                    c.Point("ghostTown", new TilePos(63, 63));
                    c.Point("northTrail", new TilePos(12, 115));
                    c.Point("southTrail", new TilePos(115, 12));
                    // Dune ridges drifting across the flat, the seed picks where and which way.
                    int ridges = c.Pick(2, 3);
                    for (int k = 0, tries = 0; k < ridges && tries < 40; tries++)
                    {
                        int x = c.Pick(22, 105), y = c.Pick(22, 60);
                        if (Math.Abs(x + y - B) < 12 || MapCanvas.HallDistSq(x, y) < 28 * 28) continue;
                        int dir = c.Pick(0, 3), len = c.Pick(8, 14);
                        int dx = dir == 0 ? 1 : dir == 1 ? 1 : dir == 2 ? 0 : -1, dy = dir == 0 ? 0 : 1;
                        for (int j = 0; j < len; j++)
                            c.Blob(x + dx * j, y + dy * j, 1, 1, Terrain.Dune, 90, 900 + k * 31 + j, (tx, ty) => c.Get(tx, ty) == Terrain.Salt);
                        c.Point("dunes" + (k + 1), new TilePos(x + dx * len / 2, y + dy * len / 2));
                        k++;
                    }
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
                Small = new[] { T(14, 60), T(10, 94), T(60, 14), T(94, 10) },
                Large = new[] { T(24, 84), T(84, 24) },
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
    }
}
