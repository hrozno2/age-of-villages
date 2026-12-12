using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class MapTests
    {
        [Test]
        public void DuelMapIsSymmetric()
        {
            var m = MapGenerator.CreateDuel(1);
            for (int y = 0; y < 96; y++)
                for (int x = 0; x < 96; x++)
                    Assert.AreEqual(m.Tiles[y * 96 + x], m.Tiles[(95 - y) * 96 + (95 - x)]);
        }

        [Test]
        public void EachZoneHasResources()
        {
            var m = MapGenerator.CreateDuel(1);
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
        public void HallFootprintAndRingAreDirt()
        {
            var m = MapGenerator.CreateDuel(7);
            foreach (var hall in m.TownHalls)
                for (int y = hall.Y - 1; y <= hall.Y + 3; y++)
                    for (int x = hall.X - 1; x <= hall.X + 3; x++)
                        Assert.AreEqual(Terrain.Dirt, m.At(x, y));
        }

        [Test]
        public void SameSeedSameMap()
        {
            CollectionAssert.AreEqual(MapGenerator.CreateDuel(5).Tiles, MapGenerator.CreateDuel(5).Tiles);
        }

        [Test]
        public void DifferentSeedsGiveDifferentMaps()
        {
            var a = MapGenerator.CreateDuel(1);
            var b = MapGenerator.CreateDuel(2);
            CollectionAssert.AreNotEqual(a.Tiles, b.Tiles);
        }
    }
}
