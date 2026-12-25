using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class BadlandsTerrainTests
    {
        const int N = 128;
        const int ZoneRadius = 14;

        static MapDef Badlands(int seed) { return MapGenerator.Create(MapLayout.Badlands, seed); }

        static bool InAnyZone(MapDef m, int x, int y)
        {
            for (int i = 0; i < m.TownHalls.Length; i++)
            {
                int dx = x - (m.TownHalls[i].X + 1), dy = y - (m.TownHalls[i].Y + 1);
                if (dx * dx + dy * dy <= (ZoneRadius + 1) * (ZoneRadius + 1)) return true;
            }
            return false;
        }

        static int DistToSegment(int x, int y, TilePos a, TilePos b)
        {
            // Chebyshev distance to an axis-aligned or diagonal segment, by walking its tiles.
            int best = int.MaxValue;
            int steps = System.Math.Max(System.Math.Abs(b.X - a.X), System.Math.Abs(b.Y - a.Y));
            for (int i = 0; i <= steps; i++)
            {
                int px = a.X + (b.X - a.X) * i / (steps == 0 ? 1 : steps);
                int py = a.Y + (b.Y - a.Y) * i / (steps == 0 ? 1 : steps);
                int d = System.Math.Max(System.Math.Abs(x - px), System.Math.Abs(y - py));
                if (d < best) best = d;
            }
            return best;
        }

        static int DistToLanes(MapDef m, int x, int y)
        {
            int best = int.MaxValue;
            foreach (var lane in m.Lanes)
                for (int i = 0; i + 1 < lane.Waypoints.Length; i++)
                {
                    int d = DistToSegment(x, y, lane.Waypoints[i], lane.Waypoints[i + 1]);
                    if (d < best) best = d;
                }
            return best;
        }

        [Test]
        public void ArroyoCrossesEveryLaneAtItsMiddle()
        {
            var m = Badlands(1);
            Assert.AreEqual(2, m.Arroyo.Length);
            Assert.AreEqual(new TilePos(8, 119), m.Arroyo[0]);
            Assert.AreEqual(new TilePos(119, 8), m.Arroyo[1]);
            for (int x = 8; x <= 119; x++) Assert.AreEqual(Terrain.Dirt, m.At(x, 127 - x), "x " + x);
            Assert.AreEqual(Terrain.Dirt, m.At(12, 115));
            Assert.AreEqual(Terrain.Dirt, m.At(63, 64));
            Assert.AreEqual(Terrain.Dirt, m.At(64, 63));
            Assert.AreEqual(Terrain.Dirt, m.At(115, 12));
        }

        [Test]
        public void OldLayoutsHaveNoArroyo()
        {
            Assert.AreEqual(0, MapGenerator.Create(MapLayout.OneLane, 1).Arroyo.Length);
            Assert.AreEqual(0, MapGenerator.Create(MapLayout.ThreeLanes, 1).Arroyo.Length);
        }

        [Test]
        public void EveryWedgeIsWooded()
        {
            var m = Badlands(1);
            var forest = new int[4];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    if (m.At(x, y) != Terrain.Forest) continue;
                    int a = x - y, b = x + y - 127;
                    if (a == 0 || b == 0) continue;
                    forest[(a > 0 ? 1 : 0) + (b > 0 ? 2 : 0)]++;
                }
            for (int w = 0; w < 4; w++) Assert.GreaterOrEqual(forest[w], 500, "wedge " + w);
            // (x < y, x + y < 127) mirrors to (x > y, x + y > 127); (x > y, x + y < 127) to (x < y, x + y > 127).
            Assert.AreEqual(forest[0], forest[3]);
            Assert.AreEqual(forest[1], forest[2]);
        }

        [Test]
        public void TheMapIsPointSymmetricOnEverySeed()
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                var m = Badlands(seed);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                        Assert.AreEqual(m.At(x, y), m.At(N - 1 - x, N - 1 - y), "seed " + seed + " tile " + x + "," + y);
            }
        }

        [Test]
        public void TheSeedVariesTheWedgesOnly()
        {
            var a = Badlands(1);
            var b = Badlands(2);
            bool differs = false;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    if (a.At(x, y) != b.At(x, y)) differs = true;
                    if (InAnyZone(a, x, y)) Assert.AreEqual(a.At(x, y), b.At(x, y), "zone tile " + x + "," + y);
                }
            Assert.IsTrue(differs);
        }

        [Test]
        public void TheZonesKeepTheirAuthoredGround()
        {
            var m = Badlands(1);
            int forest = 0, fertile = 0, gold = 0;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int dx = x - (m.TownHalls[0].X + 1), dy = y - (m.TownHalls[0].Y + 1);
                    if (dx * dx + dy * dy > (ZoneRadius + 1) * (ZoneRadius + 1)) continue;
                    var t = m.At(x, y);
                    if (t == Terrain.Forest) forest++;
                    else if (t == Terrain.Fertile) fertile++;
                    else if (t == Terrain.GoldVein) gold++;
                }
            Assert.AreEqual(11, forest); // 25 December: the town's trees joined the forest east of it
            Assert.AreEqual(20, fertile);
            Assert.AreEqual(8, gold);
        }

        [Test]
        public void LanesAndTowerSitesStayClear()
        {
            var m = Badlands(1);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    if (m.At(x, y) != Terrain.Forest) continue;
                    Assert.Greater(DistToLanes(m, x, y), 2, "forest on a lane at " + x + "," + y);
                    foreach (var site in m.LaneTowers)
                        Assert.IsFalse(x >= site.Origin.X - 1 && x <= site.Origin.X + 2 && y >= site.Origin.Y - 1 && y <= site.Origin.Y + 2,
                            "forest by the tower at " + site.Origin.X + "," + site.Origin.Y);
                }
        }
    }
}
