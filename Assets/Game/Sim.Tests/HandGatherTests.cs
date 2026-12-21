using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The builder gathers by hand at a resource point, with no building.
    public class HandGatherTests
    {
        static Match Calm(bool eats = false)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            if (!eats) defs.rules.foodPerPersonPerMinute = 0;
            defs.rules.growthThreshold = 1000000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            TestWorld.NoHeroes(m);
            m.Enqueue(new SetShopAuto { Player = 0, On = false });
            m.Enqueue(new SetShopAuto { Player = 1, On = false });
            return m;
        }

        // The point of this kind nearest to player 0's hall.
        static int Near(Match m, Resource kind)
        {
            var points = m.State.Map.ResourcePoints;
            var hall = m.State.Map.TownHalls[0];
            int best = -1, dist = int.MaxValue;
            for (int i = 0; i < points.Length; i++)
            {
                int d = System.Math.Abs(points[i].Pos.X - hall.X) + System.Math.Abs(points[i].Pos.Y - hall.Y);
                if (points[i].Kind == kind && d < dist) { best = i; dist = d; }
            }
            return best;
        }

        static int Stock(Match m, Resource kind)
        {
            var p = m.State.Players[0];
            return kind == Resource.Food ? p.Food : kind == Resource.Wood ? p.Wood : p.Gold;
        }

        [TestCase(Resource.Food)]
        [TestCase(Resource.Wood)]
        [TestCase(Resource.Gold)]
        public void TheBuilderBringsEachResourceHome(Resource kind)
        {
            var m = Calm();
            TestWorld.Give(m, 0, 0, 0, 0);
            m.Enqueue(new GatherByHand { Player = 0, Point = Near(m, kind) });
            TestWorld.Run(m, 590); // before the first minute's emergency wood
            int got = Stock(m, kind), load = m.Defs.gather.handLoad * 1000;
            TestContext.WriteLine(kind + " by hand in the first 59 s: " + got / 1000);
            Assert.GreaterOrEqual(got, load);
            if (kind != Resource.Wood) Assert.AreEqual(0, got % load, "only whole loads arrive"); // land round: a tree's last armful may be a small one
        }

        [Test]
        public void SlowerThanAStaffedCamp()
        {
            var m = Calm();
            TestWorld.Give(m, 0, 0, 0, 0);
            int point = Near(m, Resource.Food);
            m.Enqueue(new GatherByHand { Player = 0, Point = point });
            TestWorld.Run(m, 1800);
            int byHand = m.State.Players[0].Food;

            var c = Calm();
            TestWorld.Give(c, 0, 0, 0, 0);
            var at = c.State.Map.ResourcePoints[point].Pos;
            TestWorld.CompleteBuilding(c, 0, "homestead", at.X, at.Y);
            TestWorld.Run(c, 1800);
            TestContext.WriteLine("three minutes: by hand " + byHand / 1000 + ", camp " + c.State.Players[0].Food / 1000);
            Assert.Less(byHand * 2, c.State.Players[0].Food);
        }

        [Test]
        public void ABuildingOrderComesFirstAndTheBuilderGoesBack()
        {
            var m = Calm();
            int point = Near(m, Resource.Food);
            m.Enqueue(new GatherByHand { Player = 0, Point = point });
            TestWorld.Run(m, 60);
            var spot = TestWorld.Spot(m, 0, Terrain.Grass);
            m.Enqueue(new PlaceBuilding { Player = 0, Def = TestWorld.Def(m, "house"), Origin = spot });
            m.Tick();
            Assert.AreEqual(1, m.State.Builders[0].Queue.Count);
            for (int i = 0; i < 1200 && m.State.Builders[0].Queue.Count > 0; i++) m.Tick();
            Assert.AreEqual(0, m.State.Builders[0].Queue.Count, "the house was finished");
            int food = m.State.Players[0].Food;
            TestWorld.Run(m, 900);
            Assert.Greater(m.State.Players[0].Food, food);
        }

        [Test]
        public void StopAndForbiddenPoints()
        {
            var m = Calm();
            int food = Near(m, Resource.Food);
            m.Enqueue(new GatherByHand { Player = 0, Point = food });
            m.Tick();
            Assert.AreEqual(food + 1, m.State.Builders[0].HandPoint);
            int enemy = -1;
            for (int i = 0; i < m.State.Map.ResourcePoints.Length; i++) if (Gathering.InEnemyBase(m.State, m.Defs, 0, i)) enemy = i;
            Assert.GreaterOrEqual(enemy, 0);
            foreach (int bad in new[] { enemy, 9999, -2 })
            {
                m.Enqueue(new GatherByHand { Player = 0, Point = bad });
                m.Tick();
                Assert.AreEqual(food + 1, m.State.Builders[0].HandPoint, "point " + bad);
            }
            m.Enqueue(new GatherByHand { Player = 0, Point = -1 });
            TestWorld.Run(m, 600);
            Assert.AreEqual(0, m.State.Builders[0].HandPoint);
            Assert.AreEqual(0, m.State.Builders[0].HandCarry);
        }

        // The owner's dead end: nothing in store, no camp, no food. One order must bring the town back.
        [Test]
        public void AStarvedTownWithNothingWorksItsWayOut()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            TestWorld.NoHeroes(m);
            TestWorld.Give(m, 0, 0, 0, 0);
            TestWorld.Run(m, 1200);
            Assert.AreEqual(defs.rules.starveFloor, m.State.Players[0].Population);
            m.Enqueue(new GatherByHand { Player = 0, Point = Near(m, Resource.Food) });
            TestWorld.Run(m, 2400);
            Assert.Greater(m.State.Players[0].Food, 0);
            Assert.Greater(m.State.Players[0].Population, defs.rules.starveFloor);
        }

        [Test]
        public void OnlyTheOrderChangesTheChecksum()
        {
            var a = Calm(); var b = Calm();
            b.Enqueue(new GatherByHand { Player = 0, Point = Near(b, Resource.Food) });
            a.Tick(); b.Tick();
            Assert.AreNotEqual(a.Checksum(), b.Checksum());
            b.State.Builders[0].HandPoint = 0; b.State.Builders[0].Pos = a.State.Builders[0].Pos;
            Assert.AreEqual(a.Checksum(), b.Checksum());
        }
    }
}
