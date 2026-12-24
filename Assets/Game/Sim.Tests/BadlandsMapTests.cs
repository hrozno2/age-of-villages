using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class BadlandsMapTests
    {
        const int N = 128;

        static MapDef Badlands() { return MapGenerator.Create(MapLayout.Badlands, 1); }

        static TilePos Mirror(TilePos p) { return new TilePos(N - 1 - p.X, N - 1 - p.Y); }

        [Test]
        public void BadlandsIs128WithTwoHallsAndThreeLanes()
        {
            var m = Badlands();
            Assert.AreEqual(MapLayout.Badlands, m.Layout);
            Assert.AreEqual(128, MapGenerator.BadlandsSize);
            Assert.AreEqual(128, m.Width);
            Assert.AreEqual(128, m.Height);
            Assert.AreEqual(N * N, m.Tiles.Length);
            Assert.AreEqual(2, m.TownHalls.Length);
            Assert.AreEqual(3, m.Lanes.Length);
            Assert.AreEqual(0, m.Points.Length);
        }

        [Test]
        public void BadlandsIsPointSymmetric()
        {
            var m = Badlands();
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                    Assert.AreEqual(m.At(x, y), m.At(N - 1 - x, N - 1 - y), "tile " + x + "," + y);

            // 3x3 footprints mirror: origin o pairs with 125 - o.
            Assert.AreEqual(125 - m.TownHalls[0].X, m.TownHalls[1].X);
            Assert.AreEqual(125 - m.TownHalls[0].Y, m.TownHalls[1].Y);

            for (int i = 0; i < 3; i++)
            {
                var a = m.Lanes[i].Waypoints;
                var b = m.Lanes[2 - i].Waypoints;
                Assert.AreEqual(a.Length, b.Length, "lane " + i);
                for (int k = 0; k < a.Length; k++)
                {
                    var mirrored = Mirror(a[a.Length - 1 - k]);
                    Assert.AreEqual(b[k].X, mirrored.X, "lane " + i + " waypoint " + k);
                    Assert.AreEqual(b[k].Y, mirrored.Y, "lane " + i + " waypoint " + k);
                }
            }

            foreach (var site in m.LaneTowers)
            {
                if (site.Owner != 0) continue;
                bool found = false;
                foreach (var other in m.LaneTowers)
                    if (other.Owner == 1 && other.Lane == 2 - site.Lane && other.Tier == site.Tier
                        && other.Origin.X == N - 2 - site.Origin.X && other.Origin.Y == N - 2 - site.Origin.Y)
                        found = true;
                Assert.IsTrue(found, "no mirror for tower lane " + site.Lane + " tier " + site.Tier);
            }
        }

        [Test]
        public void EveryLaneIsWalkableDirtFromHallToHall()
        {
            var m = Badlands();
            var c0 = new TilePos(m.TownHalls[0].X + 1, m.TownHalls[0].Y + 1);
            var c1 = new TilePos(m.TownHalls[1].X + 1, m.TownHalls[1].Y + 1);
            for (int i = 0; i < 3; i++)
            {
                var w = m.Lanes[i].Waypoints;
                Assert.GreaterOrEqual(w.Length, 2, "lane " + i);
                Assert.LessOrEqual(Cheb(w[0], c0), 4, "lane " + i + " start");
                Assert.LessOrEqual(Cheb(w[w.Length - 1], c1), 4, "lane " + i + " end");
                for (int k = 0; k + 1 < w.Length; k++)
                {
                    int x = w[k].X, y = w[k].Y;
                    int dx = System.Math.Sign(w[k + 1].X - x), dy = System.Math.Sign(w[k + 1].Y - y);
                    while (true)
                    {
                        Assert.AreEqual(Terrain.Dirt, m.At(x, y), "lane " + i + " tile " + x + "," + y);
                        if (x == w[k + 1].X && y == w[k + 1].Y) break;
                        if (x != w[k + 1].X) x += dx;
                        if (y != w[k + 1].Y) y += dy;
                    }
                }
            }
        }

        static int Cheb(TilePos a, TilePos b)
        {
            return System.Math.Max(System.Math.Abs(a.X - b.X), System.Math.Abs(a.Y - b.Y));
        }

        [Test]
        public void TwelveLaneTowersTwoPerLanePerOwner()
        {
            var m = Badlands();
            Assert.AreEqual(12, m.LaneTowers.Length);
            for (int owner = 0; owner < 2; owner++)
                for (int lane = 0; lane < 3; lane++)
                    for (int tier = 1; tier <= 2; tier++)
                    {
                        int count = 0;
                        foreach (var s in m.LaneTowers)
                            if (s.Owner == owner && s.Lane == lane && s.Tier == tier) count++;
                        Assert.AreEqual(1, count, "owner " + owner + " lane " + lane + " tier " + tier);
                    }

            // Order: owner, then lane, then outer before inner.
            for (int i = 0; i < 12; i++)
            {
                Assert.AreEqual(i / 6, m.LaneTowers[i].Owner);
                Assert.AreEqual(i % 6 / 2, m.LaneTowers[i].Lane);
                Assert.AreEqual(i % 2 + 1, m.LaneTowers[i].Tier);
            }

            for (int i = 0; i < 12; i++)
            {
                var o = m.LaneTowers[i].Origin;
                for (int y = o.Y; y < o.Y + 2; y++)
                    for (int x = o.X; x < o.X + 2; x++)
                        Assert.AreNotEqual(Terrain.Dirt, m.At(x, y), "tower " + i + " on dirt at " + x + "," + y);
                for (int h = 0; h < 2; h++)
                    Assert.IsFalse(Overlap(o, 2, m.TownHalls[h], 3), "tower " + i + " on hall " + h);
                for (int j = i + 1; j < 12; j++)
                    Assert.IsFalse(Overlap(o, 2, m.LaneTowers[j].Origin, 2), "towers " + i + " and " + j);
            }
        }

        static bool Overlap(TilePos a, int sa, TilePos b, int sb)
        {
            return a.X < b.X + sb && b.X < a.X + sa && a.Y < b.Y + sb && b.Y < a.Y + sa;
        }

        [Test]
        public void OldLayoutsHaveNoLanes()
        {
            Assert.AreEqual(0, MapGenerator.Create(MapLayout.OneLane, 1).Lanes.Length);
            Assert.AreEqual(0, MapGenerator.Create(MapLayout.ThreeLanes, 1).Lanes.Length);
            foreach (var s in MapGenerator.Create(MapLayout.OneLane, 1).LaneTowers) Assert.AreEqual(0, s.Lane);
        }

        [Test]
        public void AMatchOnBadlandsRunsAMinute()
        {
            ulong Play()
            {
                var defs = TestWorld.NewMatch(1).Defs;
                var m = new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1 }, defs);
                for (int i = 0; i < 600; i++) m.Tick();
                return m.Checksum();
            }
            Assert.AreEqual(Play(), Play());
        }
    }
}
