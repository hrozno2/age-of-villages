using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class EconomyTests
    {
        // Consumption is switched off in the loaded defs so these tests pin production alone.
        static Match NewMatchWithoutConsumption(System.Action<GameDefs> tweak = null)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.foodPerPersonPerMinute = 0;
            if (tweak != null) tweak(defs);
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1 }, defs);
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
            // Enlisted is derived from the board every tick: two sheriffs give six deputy tokens, enlisting all six.
            for (int i = 0; i < 2; i++)
            {
                var o = TestWorld.Spot(m, 0, Terrain.Grass);
                TestWorld.CompleteBuilding(m, 0, "sheriff", o.X, o.Y);
            }
            for (int slot = 0; slot < 6; slot++)
                m.Enqueue(new SetBoardSlot { Player = 0, Slot = slot, UnitDef = DefIndex.Unit(m.Defs, "deputy") });
            m.State.Players[0].Population = 6;
            m.Tick(); // the board fills during this tick, after the economy has already staffed the farm once
            Assert.AreEqual(6, m.State.Players[0].Enlisted);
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

        [Test] public void NonDivisibleRateLosesNothingToRounding()
        {
            // 7 food/min with 2 of 2 workers is 11.67 milli-units per tick; only the carried remainder gets to exactly 7000.
            var m = NewMatchWithoutConsumption(d => d.buildings[DefIndex.Building(d, "farm")].outputPerMinute = 7);
            Farm(m);
            m.State.Players[0].Population = 2;
            int before = m.State.Players[0].Food;
            TestWorld.Run(m, 600);
            Assert.AreEqual(7_000, m.State.Players[0].Food - before);
        }

        [Test] public void AdjacentWindmillBoostsFarmOutput()
        {
            var m = NewMatchWithoutConsumption();
            var farm = Farm(m);
            // Listed after the farm, so the farm is staffed first. Direct test write, like the farm.
            TestWorld.CompleteBuilding(m, 0, "windmill", farm.Origin.X + 2, farm.Origin.Y);
            m.State.Players[0].Population = 2;
            int before = m.State.Players[0].Food;
            TestWorld.Run(m, 600);
            Assert.AreEqual(75_000, m.State.Players[0].Food - before);
        }

        // The query matches what production actually makes over a minute at the current staffing.
        [Test] public void OutputPerMinuteMatchesProduction()
        {
            var m = NewMatchWithoutConsumption(d => d.rules.growthThreshold = 1_000_000_000); // staffing stays put
            var boosted = Farm(m);
            TestWorld.CompleteBuilding(m, 0, "windmill", boosted.Origin.X + 2, boosted.Origin.Y); // +25% to the first
            var second = Farm(m);
            m.State.Players[0].Population = 4; // the first farm and the windmill full, the second farm half-staffed
            m.Tick();
            Assert.AreEqual(1, second.Workers, "the second farm is half-staffed");
            long perMinute = EconomySystem.OutputPerMinute(m.State, m.Defs, 0, "Food");
            Assert.AreEqual(0, EconomySystem.OutputPerMinute(m.State, m.Defs, 0, "Gold"));
            Assert.AreEqual(0, EconomySystem.OutputPerMinute(m.State, m.Defs, 1, "Food"), "the other town has no farm");

            int before = m.State.Players[0].Food;
            TestWorld.Run(m, 600);
            Assert.AreEqual(perMinute, m.State.Players[0].Food - before, 1);
            Assert.GreaterOrEqual(perMinute, 75_000 + 30_000, "at least the boosted farm and half the other");
        }

        [Test] public void UnpoweredBuildingIsUnstaffedAndLeavesWorkersForOthers()
        {
            var m = NewMatchWithoutConsumption(d => d.buildings[DefIndex.Building(d, "sawmill")].requiresPower = true);
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            var sawmill = TestWorld.CompleteBuilding(m, 0, "sawmill", o.X, o.Y); // listed first, never powered
            var farm = Farm(m);
            m.State.Players[0].Population = 2;
            int wood = m.State.Players[0].Wood;
            TestWorld.Run(m, 600);
            Assert.AreEqual(0, sawmill.Workers);
            Assert.AreEqual(wood, m.State.Players[0].Wood, "an unpowered building produces nothing");
            Assert.AreEqual(2, farm.Workers);
        }
    }
}
