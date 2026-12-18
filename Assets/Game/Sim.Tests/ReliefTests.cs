using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Playtest 4: spending the starting wood on the wrong buildings must not leave a town unable to build for good.
    public class ReliefTests
    {
        [Test]
        public void ATownWithNoWoodBuildingAndNoWoodIsGivenEnoughForOne()
        {
            var m = TestWorld.NewMatch();
            m.State.Players[0].Wood = 0;
            int cost = System.Math.Min(m.Defs.buildings[TestWorld.Def(m, "lumbercamp")].costWood, m.Defs.buildings[TestWorld.Def(m, "sawmill")].costWood);
            TestWorld.Run(m, 600 * (cost / m.Defs.rules.reliefWoodPerMinute + 1) + 1);
            Assert.AreEqual(cost * 1000, m.State.Players[0].Wood, "exactly the price of the cheapest wood building, and no more");
        }

        [Test]
        public void ATownWithAWoodBuildingGetsNoRelief()
        {
            var m = TestWorld.NewMatch();
            var at = TestWorld.Spot(m, 0, Terrain.Grass);
            var camp = TestWorld.CompleteBuilding(m, 0, "lumbercamp", at.X, at.Y);
            camp.Assigned = 0; camp.HandSet = true;
            m.State.Players[0].Wood = 0;
            TestWorld.Run(m, 700);
            Assert.AreEqual(0, m.State.Players[0].Wood);
        }
    }
}
