using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class MapTests
    {
        static readonly MapLayout[] Layouts = { MapLayout.ThreeLanes, MapLayout.OneLane };

        [Test]
        public void DuelMapIsSymmetric([ValueSource(nameof(Layouts))] MapLayout layout)
        {
            var m = MapGenerator.Create(layout, 1);
            for (int y = 0; y < 96; y++)
                for (int x = 0; x < 96; x++)
                    Assert.AreEqual(m.Tiles[y * 96 + x], m.Tiles[(95 - y) * 96 + (95 - x)]);
        }

        [Test]
        public void EachZoneHasResources([ValueSource(nameof(Layouts))] MapLayout layout)
        {
            var m = MapGenerator.Create(layout, 1);
            foreach (var hall in m.TownHalls)
            {
                int forest = 0, fertile = 0, gold = 0;
                // Hall centre in tile-corner coordinates is origin + 1.5; compare in half-tiles to stay integer.
                int cx = hall.X * 2 + 3, cy = hall.Y * 2 + 3;
                for (int y = 0; y < m.Height; y++)
                    for (int x = 0; x < m.Width; x++)
                    {
                        int dx = x * 2 + 1 - cx, dy = y * 2 + 1 - cy;
                        if (dx * dx + dy * dy > 28 * 28) continue;
                        switch (m.At(x, y))
                        {
                            case Terrain.Forest: forest++; break;
                            case Terrain.Fertile: fertile++; break;
                            case Terrain.GoldVein: gold++; break;
                        }
                    }
                Assert.GreaterOrEqual(forest, 30);
                Assert.GreaterOrEqual(fertile, 16);
                Assert.GreaterOrEqual(gold, 8);
            }
        }

        [Test]
        public void HallFootprintAndRingAreDirt([ValueSource(nameof(Layouts))] MapLayout layout)
        {
            var m = MapGenerator.Create(layout, 7);
            foreach (var hall in m.TownHalls)
                for (int y = hall.Y - 1; y <= hall.Y + 3; y++)
                    for (int x = hall.X - 1; x <= hall.X + 3; x++)
                        Assert.AreEqual(Terrain.Dirt, m.At(x, y));
        }

        [Test]
        public void SameSeedSameMap([ValueSource(nameof(Layouts))] MapLayout layout)
        {
            CollectionAssert.AreEqual(MapGenerator.Create(layout, 5).Tiles, MapGenerator.Create(layout, 5).Tiles);
        }

        [Test]
        public void DifferentSeedsGiveDifferentMaps([ValueSource(nameof(Layouts))] MapLayout layout)
        {
            var a = MapGenerator.Create(layout, 1);
            var b = MapGenerator.Create(layout, 2);
            CollectionAssert.AreNotEqual(a.Tiles, b.Tiles);
        }

        [Test]
        public void EachMapSaysWhichLayoutItIs([ValueSource(nameof(Layouts))] MapLayout layout)
        {
            Assert.AreEqual(layout, MapGenerator.Create(layout, 1).Layout);
        }

        // The town zones are the same on both layouts, so town tuning carries over.
        [Test]
        public void OneLaneTownZonesMatchThreeLanes()
        {
            var one = MapGenerator.Create(MapLayout.OneLane, 3);
            var three = MapGenerator.Create(MapLayout.ThreeLanes, 3);
            CollectionAssert.AreEqual(three.TownHalls, one.TownHalls);
            foreach (var hall in one.TownHalls)
            {
                int cx = hall.X * 2 + 3, cy = hall.Y * 2 + 3;
                for (int y = 0; y < 96; y++)
                    for (int x = 0; x < 96; x++)
                    {
                        int dx = x * 2 + 1 - cx, dy = y * 2 + 1 - cy;
                        if (dx * dx + dy * dy > 28 * 28) continue;
                        Assert.AreEqual(three.At(x, y), one.At(x, y), "tile " + x + "," + y);
                    }
            }
        }

        // Two lane towers a side on the line between the hall centres, outer farther out than inner; no points.
        [Test]
        public void OneLaneTowersLieOnTheLaneInOrder()
        {
            var m = MapGenerator.Create(MapLayout.OneLane, 1);
            Assert.AreEqual(0, m.Points.Length);
            Assert.AreEqual(4, m.LaneTowers.Length);
            var expect = new[] { (0, 1, 29), (0, 2, 22), (1, 1, 65), (1, 2, 72) };
            for (int i = 0; i < 4; i++)
            {
                var t = m.LaneTowers[i];
                Assert.AreEqual(expect[i].Item1, t.Owner, "owner " + i);
                Assert.AreEqual(expect[i].Item2, t.Tier, "tier " + i);
                Assert.AreEqual(new TilePos(expect[i].Item3, expect[i].Item3), t.Origin, "origin " + i);
            }
            int radius = TestWorld.LoadDefs().rules.buildZoneRadius;
            for (int p = 0; p < 2; p++)
            {
                // Hall and tower centres in half-tiles.
                long hx = m.TownHalls[p].X * 2 + 3, hy = m.TownHalls[p].Y * 2 + 3;
                long[] dist = new long[3];
                foreach (var t in m.LaneTowers)
                {
                    if (t.Owner != p) continue;
                    long cx = t.Origin.X * 2 + 2, cy = t.Origin.Y * 2 + 2;
                    Assert.LessOrEqual(System.Math.Abs(cx - cy), 2, "tower on the diagonal");
                    dist[t.Tier] = (cx - hx) * (cx - hx) + (cy - hy) * (cy - hy);
                }
                Assert.Greater(dist[1], dist[2], "outer is farther out than inner, player " + p);
                Assert.LessOrEqual(dist[2], (long)radius * 2 * radius * 2, "inner is inside the build zone");
                Assert.Greater(dist[1], (long)radius * 2 * radius * 2, "outer is outside the build zone");
            }
            for (int i = 0; i < 2; i++)
            {
                Assert.AreEqual(94 - m.LaneTowers[i].Origin.X, m.LaneTowers[i + 2].Origin.X, "mirror x " + i);
                Assert.AreEqual(94 - m.LaneTowers[i].Origin.Y, m.LaneTowers[i + 2].Origin.Y, "mirror y " + i);
                Assert.AreEqual(m.LaneTowers[i].Tier, m.LaneTowers[i + 2].Tier);
            }
        }

        [Test]
        public void ThreeLanesHasNoLaneTowers()
        {
            var m = MapGenerator.Create(MapLayout.ThreeLanes, 1);
            Assert.AreEqual(0, m.LaneTowers.Length);
            Assert.AreEqual(3, m.Points.Length);
        }

        // The lane reads clearly: open dirt from one zone's edge to the other along the line between the halls, and no
        // stray dirt patches elsewhere outside the zones.
        [Test]
        public void OneLaneIsADirtRoadBetweenTheZones()
        {
            var m = MapGenerator.Create(MapLayout.OneLane, 4);
            for (int i = 0; i < 96; i++)
            {
                if (InAnyZone(m, i, i)) continue;
                Assert.AreEqual(Terrain.Dirt, m.At(i, i), "lane tile " + i);
            }
            int strayDirt = 0;
            for (int y = 0; y < 96; y++)
                for (int x = 0; x < 96; x++)
                    if (!InAnyZone(m, x, y) && System.Math.Abs(x - y) > 8 && m.At(x, y) == Terrain.Dirt) strayDirt++;
            Assert.AreEqual(0, strayDirt, "dirt off the lane");
        }

        [Test]
        public void OneLaneHallsCanReachEachOther()
        {
            var m = TestWorld.NewMatch(1, MapLayout.OneLane);
            for (int p = 0; p < 2; p++)
            {
                var field = FlowField.Get(m.State, m.Defs, p, m.State.Points.Length);
                var own = m.State.Map.TownHalls[p];
                Assert.AreNotEqual(FlowField.Unreachable, field.Cost(new TilePos(own.X - 1, own.Y - 1)), "player " + p);
                foreach (var t in m.State.Map.LaneTowers)
                {
                    // A free tile beside the tower: left of its origin, on the lane's dirt.
                    var beside = new TilePos(t.Origin.X - 1, t.Origin.Y);
                    Assert.AreNotEqual(FlowField.Unreachable, field.Cost(beside), "player " + p + " beside tower tier " + t.Tier);
                }
            }
        }

        static bool InAnyZone(MapDef m, int x, int y)
        {
            foreach (var hall in m.TownHalls)
            {
                int dx = x * 2 + 1 - (hall.X * 2 + 3), dy = y * 2 + 1 - (hall.Y * 2 + 3);
                if (dx * dx + dy * dy <= 30 * 30) return true;
            }
            return false;
        }
    }
}
