using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class PlacementTests
    {
        // Player 0's hall covers tiles 12..14 on both axes; the builder starts on (15,15).
        // Inside the zone the only Dirt is the one-tile ring around the hall, so no 2x2 fits wholly on Dirt;
        // the open buildable ground there is Grass.

        static PlacementResult Check(Match m, string id, int x, int y, int player = 0)
        {
            return Placement.Validate(m.State, m.Defs, player, TestWorld.Def(m, id), new TilePos(x, y));
        }

        static PlacementResult Check(Match m, string id, TilePos at)
        {
            return Check(m, id, at.X, at.Y);
        }

        [Test] public void ValidSpotIsOk()
        {
            var m = TestWorld.NewMatch();
            Assert.AreEqual(PlacementResult.Ok, Check(m, "house", TestWorld.Spot(m, 0, Terrain.Grass)));
        }

        [Test] public void OutsideZoneRefused()
        {
            var m = TestWorld.NewMatch();
            Assert.AreEqual(PlacementResult.OutOfZone, Check(m, "house", 48, 40));
        }

        [Test] public void OffMapRefused()
        {
            var m = TestWorld.NewMatch();
            Assert.AreEqual(PlacementResult.OutOfMap, Check(m, "house", -1, 0));
            Assert.AreEqual(PlacementResult.OutOfMap, Check(m, "house", 95, 95));
        }

        [Test] public void OverlapRefused()
        {
            var m = TestWorld.NewMatch();
            Assert.AreEqual(PlacementResult.Occupied, Check(m, "house", 12, 12));
        }

        [Test] public void FarmNeedsFertile()
        {
            var m = TestWorld.NewMatch();
            Assert.AreEqual(PlacementResult.WrongTerrain, Check(m, "farm", TestWorld.Spot(m, 0, Terrain.Grass)));
            Assert.AreEqual(PlacementResult.Ok, Check(m, "farm", TestWorld.Spot(m, 0, Terrain.Fertile)));
        }

        [Test] public void MineNeedsFullVein()
        {
            var m = TestWorld.NewMatch();
            // The vein covers (18..19, 18..19); one tile to the left puts half the mine on Grass.
            Assert.AreEqual(PlacementResult.WrongTerrain, Check(m, "goldmine", 17, 18));
            Assert.AreEqual(PlacementResult.Ok, Check(m, "goldmine", 18, 18));
        }

        [Test] public void ForestCannotBeBuiltOn()
        {
            var m = TestWorld.NewMatch();
            Assert.AreEqual(PlacementResult.WrongTerrain, Check(m, "house", TestWorld.Spot(m, 0, Terrain.Forest)));
        }

        [Test] public void CannotAffordRefused()
        {
            var m = TestWorld.NewMatch();
            TestWorld.Give(m, 0, 0, 0, 0);
            Assert.AreEqual(PlacementResult.CannotAfford, Check(m, "house", TestWorld.Spot(m, 0, Terrain.Grass)));
        }

        [Test] public void TownHallCannotBePlaced()
        {
            var m = TestWorld.NewMatch();
            Assert.AreEqual(PlacementResult.UnknownBuilding, Check(m, "townhall", TestWorld.Spot(m, 0, Terrain.Grass)));
        }

        [Test] public void SealingTheHallRefused()
        {
            var m = TestWorld.NewMatch();
            // Towers on every tile of the ring around the hall except (13,11).
            for (int y = 11; y <= 15; y++)
                for (int x = 11; x <= 15; x++)
                {
                    bool hall = x >= 12 && x <= 14 && y >= 12 && y <= 14;
                    if (hall || (x == 13 && y == 11)) continue;
                    TestWorld.CompleteBuilding(m, 0, "watchtower", x, y);
                }
            Assert.AreEqual(PlacementResult.BlocksTownHall, Check(m, "watchtower", 13, 11));
        }

        [Test] public void UnreachableSiteRefused()
        {
            var m = TestWorld.NewMatch();
            TestWorld.CompleteBuilding(m, 0, "watchtower", 16, 15);
            TestWorld.CompleteBuilding(m, 0, "watchtower", 14, 15);
            TestWorld.CompleteBuilding(m, 0, "watchtower", 15, 16);
            TestWorld.CompleteBuilding(m, 0, "watchtower", 15, 14);
            Assert.AreEqual(PlacementResult.Unreachable, Check(m, "house", TestWorld.Spot(m, 0, Terrain.Grass)));
        }

        [Test] public void ShuttingTheBuilderInRefused()
        {
            var m = TestWorld.NewMatch();
            // The builder stands on (20,20) with towers on three sides; a tower on the fourth side is beside it, so
            // the builder could reach its site, but would then be shut in for good.
            m.State.Builders[0].Pos = Geo.TileCenter(new TilePos(20, 20));
            TestWorld.CompleteBuilding(m, 0, "watchtower", 21, 20);
            TestWorld.CompleteBuilding(m, 0, "watchtower", 19, 20);
            TestWorld.CompleteBuilding(m, 0, "watchtower", 20, 21);
            Assert.AreEqual(PlacementResult.Unreachable, Check(m, "watchtower", 20, 19));
            Assert.AreEqual(PlacementResult.Ok, Check(m, "watchtower", 20, 18), "one tile further leaves it a way out");
        }

        [Test] public void StrandingAQueuedSiteRefused()
        {
            var m = TestWorld.NewMatch();
            var site = TestWorld.Spot(m, 0, Terrain.Grass); // (8,0): on the map's top edge
            m.Enqueue(new PlaceBuilding { Player = 0, Def = TestWorld.Def(m, "house"), Origin = site });
            m.Tick();
            // Wall every tile beside the queued house except the one below its origin.
            TestWorld.CompleteBuilding(m, 0, "watchtower", site.X - 1, site.Y);
            TestWorld.CompleteBuilding(m, 0, "watchtower", site.X - 1, site.Y + 1);
            TestWorld.CompleteBuilding(m, 0, "watchtower", site.X + 2, site.Y);
            TestWorld.CompleteBuilding(m, 0, "watchtower", site.X + 2, site.Y + 1);
            TestWorld.CompleteBuilding(m, 0, "watchtower", site.X + 1, site.Y + 2);
            Assert.AreEqual(PlacementResult.Unreachable, Check(m, "watchtower", site.X, site.Y + 2));
        }

        [Test] public void LaneTowersCannotBePlaced()
        {
            var m = TestWorld.NewMatch();
            TestWorld.Give(m, 0, 9999, 9999, 9999);
            var at = TestWorld.Spot(m, 0, Terrain.Grass);
            foreach (string id in new[] { "outertower", "innertower" })
            {
                Assert.AreEqual(PlacementResult.UnknownBuilding, Check(m, id, at), id);
                int buildings = m.State.Buildings.Count;
                long gold = m.State.Players[0].Gold;
                m.Enqueue(new PlaceBuilding { Player = 0, Def = TestWorld.Def(m, id), Origin = at });
                m.Tick();
                Assert.AreEqual(buildings, m.State.Buildings.Count, id + " building count");
                Assert.AreEqual(gold, m.State.Players[0].Gold, id + " gold");
            }
        }

        [Test] public void QueuedSiteReservesTiles()
        {
            var m = TestWorld.NewMatch();
            var at = TestWorld.Spot(m, 0, Terrain.Grass);
            m.Enqueue(new PlaceBuilding { Player = 0, Def = TestWorld.Def(m, "house"), Origin = at });
            m.Tick();
            Assert.AreEqual(PlacementResult.Occupied, Check(m, "house", at));
        }
    }
}
