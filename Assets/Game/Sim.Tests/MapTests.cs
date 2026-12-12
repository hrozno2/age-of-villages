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

        // Three points on the straight line between the two hall centres: a quarter of the way from each hall and
        // the middle; the set maps onto itself under the map's point symmetry (the middle point to within a tile,
        // as no tile sits at the exact centre of an even map).
        [Test]
        public void OneLanePointsLieOnTheLineBetweenTheHalls()
        {
            var m = MapGenerator.Create(MapLayout.OneLane, 1);
            Assert.AreEqual(3, m.Points.Length);
            // Hall centres in half-tiles.
            long ax = m.TownHalls[0].X * 2 + 3, ay = m.TownHalls[0].Y * 2 + 3;
            long bx = m.TownHalls[1].X * 2 + 3, by = m.TownHalls[1].Y * 2 + 3;
            var along = new long[3];
            for (int i = 0; i < 3; i++)
            {
                long px = m.Points[i].X * 2 + 1, py = m.Points[i].Y * 2 + 1;
                Assert.AreEqual(0, (bx - ax) * (py - ay) - (by - ay) * (px - ax), "point " + i + " is on the line");
                along[i] = (px - ax) * (bx - ax) + (py - ay) * (by - ay);
            }
            long full = (bx - ax) * (bx - ax) + (by - ay) * (by - ay);
            System.Array.Sort(along);
            // A quarter, a half and three quarters of the way, each to within a tile.
            Assert.AreEqual(full / 4, along[0], full / 25);
            Assert.AreEqual(full / 2, along[1], full / 25);
            Assert.AreEqual(full * 3 / 4, along[2], full / 25);

            foreach (var p in m.Points)
            {
                bool mirrored = false;
                foreach (var q in m.Points)
                    if (System.Math.Abs(q.X - (95 - p.X)) <= 1 && System.Math.Abs(q.Y - (95 - p.Y)) <= 1) mirrored = true;
                Assert.IsTrue(mirrored, "point " + p.X + "," + p.Y + " has a mirror image");
            }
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
                for (int i = 0; i < m.State.Points.Length; i++)
                    Assert.AreNotEqual(FlowField.Unreachable,
                        FlowField.Get(m.State, m.Defs, p, i).Cost(new TilePos(own.X - 1, own.Y - 1)), "player " + p + " point " + i);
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
