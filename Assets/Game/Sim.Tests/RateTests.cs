using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // EconomySystem.RatePerMinute: what a stock gains a minute at the town's present state, production less upkeep.
    public class RateTests
    {
        static Building Complete(Match m, string id, Terrain terrain = Terrain.Grass)
        {
            var o = TestWorld.Spot(m, 0, terrain);
            return TestWorld.CompleteBuilding(m, 0, id, o.X, o.Y);
        }

        [Test]
        public void FoodIsWhatTheFarmsMakeLessWhatPeopleEat()
        {
            var m = TestWorld.NewMatch();
            Complete(m, "farm");
            Complete(m, "farm");
            m.Tick(); // staff them
            var s = m.State;
            long made = EconomySystem.OutputPerMinute(s, m.Defs, 0, "Food");
            long eaten = (long)s.Players[0].Population * m.Defs.rules.foodPerPersonPerMinute * 1000;
            Assert.Greater(made, 0);
            Assert.AreEqual(made - eaten, EconomySystem.RatePerMinute(s, m.Defs, 0, "Food"));
        }

        [Test]
        public void GoldCountsTheCapturePointsHeld()
        {
            var m = TestWorld.NewMatch();
            var s = m.State;
            Assert.AreEqual(EconomySystem.OutputPerMinute(s, m.Defs, 0, "Gold"), EconomySystem.RatePerMinute(s, m.Defs, 0, "Gold"));
            s.Points[0].Owner = 0; // direct test write
            s.Points[2].Owner = 0;
            s.Points[1].Owner = 1;
            Assert.AreEqual(EconomySystem.OutputPerMinute(s, m.Defs, 0, "Gold") + 2L * m.Defs.rules.pointGoldPerMinute * 1000,
                EconomySystem.RatePerMinute(s, m.Defs, 0, "Gold"));
        }

        [Test]
        public void WoodLosesWhatARunningGeneratorBurns()
        {
            var m = TestWorld.NewMatch();
            m.State.Players[0].Population = 10; // direct test write: people to staff it
            var gen = Complete(m, "generator");
            m.Tick();
            Assert.Greater(gen.Workers, 0);
            var s = m.State;
            int burn = m.Defs.buildings[gen.Def].woodBurnPerMinute;
            long made = EconomySystem.OutputPerMinute(s, m.Defs, 0, "Wood");
            Assert.AreEqual(made - burn * 1000L, EconomySystem.RatePerMinute(s, m.Defs, 0, "Wood"));

            s.Players[0].Wood = 0; // direct test write: out of wood, it burns nothing
            Assert.AreEqual(made, EconomySystem.RatePerMinute(s, m.Defs, 0, "Wood"));
        }

        [Test]
        public void TheRateIsWhatTheStockGains()
        {
            // A town that spends nothing: its stocks move by the rate over a minute (within carried fractions).
            var m = TestWorld.NewMatch();
            Complete(m, "farm");
            Complete(m, "sawmill", Terrain.Grass);
            m.Tick();
            var s = m.State;
            s.Points[0].Owner = 0;
            m.Defs.rules.growthThreshold = int.MaxValue; // direct test write: the town does not grow meanwhile
            long food = EconomySystem.RatePerMinute(s, m.Defs, 0, "Food");
            long wood = EconomySystem.RatePerMinute(s, m.Defs, 0, "Wood");
            long gold = EconomySystem.RatePerMinute(s, m.Defs, 0, "Gold");
            int f0 = s.Players[0].Food, w0 = s.Players[0].Wood, g0 = s.Players[0].Gold;
            TestWorld.Run(m, 600);
            Assert.AreEqual(food, s.Players[0].Food - f0, 2);
            Assert.AreEqual(wood, s.Players[0].Wood - w0, 2);
            Assert.AreEqual(gold, s.Players[0].Gold - g0, 2);
        }

        [Test]
        public void TheQueryChangesNothing()
        {
            var m = TestWorld.NewMatch();
            Complete(m, "farm");
            m.Tick();
            ulong before = m.Checksum();
            EconomySystem.RatePerMinute(m.State, m.Defs, 0, "Food");
            EconomySystem.RatePerMinute(m.State, m.Defs, 0, "Wood");
            EconomySystem.RatePerMinute(m.State, m.Defs, 0, "Gold");
            Assert.AreEqual(before, m.Checksum());
            Assert.AreEqual(0, EconomySystem.RatePerMinute(m.State, m.Defs, 0, "Water"), "an unknown resource");
        }
    }
}
