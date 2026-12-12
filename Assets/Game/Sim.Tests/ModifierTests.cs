using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class ModifierTests
    {
        // CompleteBuilding is a direct test write, so these tests place buildings on whatever free ground
        // TestWorld.Spot finds (grass), not on the terrain the real placement rules would demand. Terrain only
        // matters in SawmillCountsForestInRadius, which counts it on purpose.

        static int Output(Match m, Building b) { return Modifiers.Percent(m.State, m.Defs, b, Stat.Output); }
        static int Growth(Match m, Building b) { return Modifiers.Percent(m.State, m.Defs, b, Stat.Growth); }

        [Test] public void FarmNextToWindmillGets25()
        {
            var m = TestWorld.NewMatch();
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            var farm = TestWorld.CompleteBuilding(m, 0, "farm", o.X, o.Y);
            Assert.AreEqual(0, Output(m, farm));
            TestWorld.CompleteBuilding(m, 0, "windmill", o.X + 2, o.Y);
            Assert.AreEqual(25, Output(m, farm));
            TestWorld.CompleteBuilding(m, 0, "windmill", o.X + 2, o.Y + 1);
            Assert.AreEqual(50, Output(m, farm));
            TestWorld.CompleteBuilding(m, 0, "windmill", o.X, o.Y + 2);
            Assert.AreEqual(50, Output(m, farm), "the modifier's own maxPercent caps it");
        }

        [Test] public void DiagonalIsNotAdjacent()
        {
            var m = TestWorld.NewMatch();
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            var farm = TestWorld.CompleteBuilding(m, 0, "farm", o.X, o.Y);
            TestWorld.CompleteBuilding(m, 0, "windmill", o.X + 2, o.Y + 2);
            Assert.AreEqual(0, Output(m, farm));
        }

        [Test] public void SawmillCountsForestInRadius()
        {
            var m = TestWorld.NewMatch();
            var o = TestWorld.Spot(m, 0, Terrain.Forest);
            var sawmill = TestWorld.CompleteBuilding(m, 0, "sawmill", o.X, o.Y);

            int forest = 0;
            for (int y = o.Y - 3; y < o.Y + 2 + 3; y++)
                for (int x = o.X - 3; x < o.X + 2 + 3; x++)
                {
                    bool inside = x >= o.X && x < o.X + 2 && y >= o.Y && y < o.Y + 2;
                    if (!inside && m.State.Map.InBounds(x, y) && m.State.Map.At(x, y) == Terrain.Forest) forest++;
                }
            Assert.Greater(forest, 0, "the spot should have forest around it");
            Assert.AreEqual(System.Math.Min(150, 10 * forest), Output(m, sawmill));
        }

        [Test] public void HouseNearSaloonAndIndustry()
        {
            var m = TestWorld.NewMatch();
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            int hx = o.X + 2, hy = o.Y + 2; // leaves room on every side
            var house = TestWorld.CompleteBuilding(m, 0, "house", hx, hy);
            Assert.AreEqual(0, Growth(m, house));

            TestWorld.CompleteBuilding(m, 0, "saloon", hx + 5, hy);
            Assert.AreEqual(50, Growth(m, house), "saloon within 5 tiles");
            TestWorld.CompleteBuilding(m, 0, "saloon", hx + 5, hy + 3);
            Assert.AreEqual(50, Growth(m, house), "a second saloon does not stack past the cap");

            TestWorld.CompleteBuilding(m, 0, "sawmill", hx + 2, hy);
            Assert.AreEqual(20, Growth(m, house), "+50 saloon, -30 adjacent industry");
            TestWorld.CompleteBuilding(m, 0, "goldmine", hx, hy + 2);
            Assert.AreEqual(-10, Growth(m, house), "+50 saloon, -60 two industries");
            TestWorld.CompleteBuilding(m, 0, "sawmill", hx - 2, hy);
            Assert.AreEqual(-10, Growth(m, house), "three industries still floor at -60");
        }

        [Test] public void IncompleteSourceDoesNotCount()
        {
            var m = TestWorld.NewMatch();
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            var farm = TestWorld.CompleteBuilding(m, 0, "farm", o.X, o.Y);
            var windmill = TestWorld.CompleteBuilding(m, 0, "windmill", o.X + 2, o.Y);
            windmill.Complete = false;
            Assert.AreEqual(0, Output(m, farm));
            windmill.Complete = true;
            Assert.AreEqual(25, Output(m, farm));
        }

        [Test] public void PreviewReportsBothDirections()
        {
            var m = TestWorld.NewMatch();
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            var farm = TestWorld.CompleteBuilding(m, 0, "farm", o.X, o.Y);
            int windmill = TestWorld.Def(m, "windmill");

            // Direction (b): a windmill beside the farm would add 25 to the farm.
            var list = Modifiers.Preview(m.State, m.Defs, 0, windmill, new TilePos(o.X + 2, o.Y));
            Assert.AreEqual(1, list.Count, "a windmill has no modifiers of its own and only the farm changes");
            Assert.AreEqual(farm.Id, list[0].BuildingId);
            Assert.AreEqual(farm.Def, list[0].Def);
            Assert.AreEqual(Stat.Output, list[0].Stat);
            Assert.AreEqual(25, list[0].Percent);

            // Direction (a): a new farm beside an existing windmill would itself get 25.
            TestWorld.CompleteBuilding(m, 0, "windmill", o.X + 2, o.Y);
            var own = Modifiers.Preview(m.State, m.Defs, 0, TestWorld.Def(m, "farm"), new TilePos(o.X + 3, o.Y));
            Assert.AreEqual(1, own.Count);
            Assert.AreEqual(0, own[0].BuildingId);
            Assert.AreEqual(Stat.Output, own[0].Stat);
            Assert.AreEqual(25, own[0].Percent);

            // Previewing changes nothing.
            Assert.AreEqual(25, Output(m, farm));
        }
    }
}
