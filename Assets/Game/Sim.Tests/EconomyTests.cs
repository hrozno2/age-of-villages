using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class EconomyTests
    {
        // Consumption is switched off in the loaded defs so these tests pin production alone.
        static Match NewMatchWithoutConsumption()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.foodPerPersonPerMinute = 0;
            return new Match(new MatchSetup { Map = MapGenerator.CreateDuel(1), Seed = 1 }, defs);
        }

        // Direct test write: a farm on any free ground (not Fertile), found fresh each call so farms never overlap.
        static Building Farm(Match m)
        {
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            return TestWorld.CompleteBuilding(m, 0, "farm", o.X, o.Y);
        }

        [Test] public void FullyStaffedFarmMakes60PerMinute()
        {
            var m = NewMatchWithoutConsumption();
            Farm(m);
            m.State.Players[0].Population = 2;
            int before = m.State.Players[0].Food;
            TestWorld.Run(m, 600);
            Assert.AreEqual(60_000, m.State.Players[0].Food - before, 1);
        }

        [Test] public void HalfStaffedProducesHalf()
        {
            var m = NewMatchWithoutConsumption();
            Farm(m);
            m.State.Players[0].Population = 1;
            int before = m.State.Players[0].Food;
            TestWorld.Run(m, 600);
            Assert.AreEqual(30_000, m.State.Players[0].Food - before, 1);
        }

        [Test] public void WorkersGoToEarlierBuildingsFirst()
        {
            var m = NewMatchWithoutConsumption();
            var first = Farm(m);
            var second = Farm(m);
            m.State.Players[0].Population = 2;
            m.Tick();
            Assert.AreEqual(2, first.Workers);
            Assert.AreEqual(0, second.Workers);
        }

        [Test] public void EnlistedPeopleDoNotWork()
        {
            var m = NewMatchWithoutConsumption();
            var farm = Farm(m);
            m.State.Players[0].Population = 6;
            m.State.Players[0].Enlisted = 6;
            int before = m.State.Players[0].Food;
            TestWorld.Run(m, 10);
            Assert.AreEqual(0, farm.Workers);
            Assert.AreEqual(before, m.State.Players[0].Food);
        }

        [Test] public void ZeroPopulationProducesNothingAndDoesNotThrow()
        {
            var m = NewMatchWithoutConsumption();
            var farm = Farm(m);
            m.State.Players[0].Population = 0;
            int before = m.State.Players[0].Food;
            Assert.DoesNotThrow(() => TestWorld.Run(m, 10));
            Assert.AreEqual(0, farm.Workers);
            Assert.AreEqual(before, m.State.Players[0].Food);
        }

        [Test] public void IncompleteBuildingGetsNoWorkersAndLeavesThemForOthers()
        {
            var m = NewMatchWithoutConsumption();
            var unfinished = Farm(m);
            unfinished.Complete = false;
            var finished = Farm(m);
            m.State.Players[0].Population = 2;
            m.Tick();
            Assert.AreEqual(0, unfinished.Workers);
            Assert.AreEqual(2, finished.Workers);
        }
    }
}
