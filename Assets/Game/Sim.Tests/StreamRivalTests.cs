using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The computer opponent plays the whole core game: its people work, its soldiers defend the town, and it uses the wall, the better towers, the workshops and the heroes' houses.</summary>
    public class StreamRivalTests
    {
        // A rich town of the first seat with its Town Hall at this level and these buildings.
        static Match Town(int hall, params string[] buildings)
        {
            var m = StreamPeoplesKit.New("human");
            TestWorld.NoHeroes(m);
            m.State.Tech.Players[0].HallTier = hall;
            foreach (var id in buildings) StreamPeoplesKit.Put(m, id);
            return m;
        }

        // What the computer orders for that town now.
        static List<Command> Orders(Match m, int seed = 1)
        {
            var orders = new List<Command>();
            new BotController(0, seed).Think(m, orders);
            return orders;
        }

        [Test]
        public void ItOpensCampsWhileTheBuilderIsAtWork()
        {
            var m = Town(1);
            for (int jobs = 1; jobs <= 3; jobs++)
            {
                StreamPeoplesKit.Send(m, new PlaceBuilding { Player = 0, Def = TestWorld.Def(m, "house"), Origin = StreamPeoplesKit.Site(m, "house") });
                Assert.AreEqual(jobs, m.State.Builders[0].Queue.Count);
                var orders = new List<Command>();
                BotGathering.Think(m.State, m.Defs, 0, 100, orders);
                Assert.AreEqual(jobs < 3, orders.Exists(c => c is PlaceBuilding p && Gathering.IsCamp(m.Defs, p.Def)), "with " + jobs + " jobs in hand");
            }
        }

        [Test]
        public void ItsBuilderHasOneCampInHandAndTheTownBesides()
        {
            var m = Town(1, "homestead", "lumbercamp", "mine");
            m.State.Players[0].Population = 40;
            for (int jobs = 0; jobs < 3; jobs++)
            {
                var place = Orders(m).Find(c => c is PlaceBuilding) as PlaceBuilding;
                Assert.IsNotNull(place, "with " + jobs + " jobs in hand");
                Assert.AreEqual(jobs == 0, Gathering.IsGatherBuilding(m.Defs, place.Def), m.Defs.buildings[place.Def].id + " with " + jobs + " jobs in hand");
                StreamPeoplesKit.Send(m, place);
            }
        }

        [Test]
        public void ItBuildsNoHouseWhilePeopleStandIdle()
        {
            var m = Town(1, "homestead", "lumbercamp", "mine");
            var p = m.State.Players[0];
            bool House(int people)
            {
                p.Population = people;
                StreamPeoplesKit.Run(m, 20);
                p.Wood = 45000; // enough for a House and nothing else
                return Orders(m).Exists(c => c is PlaceBuilding b && m.Defs.buildings[b.Def].id == "house");
            }
            Assert.IsTrue(House(12), "twelve people, twelve places in the camps");
            Assert.IsFalse(House(20), "eight people have no work");
        }

        [Test]
        public void WhenItsTownIsStormedEverySoldierBuildingDefends()
        {
            var m = Town(1, "sheriff", "range", "stable", "saloon");
            var s = m.State;
            s.Tick = 5400;
            foreach (var b in s.Buildings) if (b.Owner == 0 && b.Lane == 2 && m.Defs.buildings[b.Def].laneTier < 3 && m.Defs.buildings[b.Def].laneTier > 0) b.Hp = 0;
            m.Tick();
            Assert.IsTrue(Orders(m).Exists(c => c is SendAll), "in quiet times everybody goes to one enemy trail now and then");
            var hall = Defence.HallCentre(s, m.Defs, 0);
            for (int i = 0; i < 12; i++) StreamPeoplesKit.Soldier(m, 1, "deputy", new Vec2i(hall.X + 7000, hall.Y + (i - 6) * 500)).Lane = 2;

            var orders = Orders(m);
            Assert.IsFalse(orders.Exists(c => c is SendAll), "nobody is sent to another trail");
            foreach (var c in orders) if (c is SetBuildingLane) m.Enqueue(c);
            m.Tick();
            Assert.IsTrue(s.HouseRules.Posts.All(p => p.Lane == 2), "all go down the trail the enemy comes on: " + string.Join(" ", s.HouseRules.Posts.Select(p => p.Lane)));

            s.Units.RemoveAll(u => u.Owner == 1);
            orders = Orders(m);
            Assert.IsTrue(orders.Exists(c => c is SendAll) && orders.Exists(c => c is SetBuildingLane l && l.Lane != 2), "and out again afterwards");
        }

        [Test]
        public void EveryTownWallsByMinuteSixAndRaisesTheWallWithItsTownHall()
        {
            var m = Town(1);
            m.State.Tick = 3600;
            for (int seed = 1; seed <= 8; seed++) Assert.IsTrue(Orders(m, seed).Exists(c => c is BuyTownWall), "seed " + seed);
            StreamPeoplesKit.Send(m, new BuyTownWall { Player = 0 });
            Assert.IsFalse(Orders(m).Exists(c => c is UpgradeTownWall));
            m.State.Tech.Players[0].HallTier = 2;
            Assert.IsTrue(Orders(m).Exists(c => c is UpgradeTownWall));
        }

        [Test]
        public void MasonryWaitsForAWall()
        {
            var m = Town(2, "university");
            int masonry = m.Defs.houseRules.stream.upgrades.FindIndex(u => u.id == "masonry");
            // Every ten seconds it looks at another upgrade first: a minute shows them all.
            bool Asks() { return Enumerable.Range(20, 6).Any(k => { m.State.Tick = k * 100; return Orders(m).Exists(c => c is BuyUpgrade b && b.Upgrade == masonry); }); }
            Assert.IsFalse(Asks(), "without a wall");
            StreamPeoplesKit.Send(m, new BuyTownWall { Player = 0 });
            Assert.IsTrue(Asks(), "with one");
        }

        [Test]
        public void ItTurnsOneWatchtowerAfterAnotherIntoBothKinds()
        {
            var m = Town(2, "watchtower", "watchtower", "watchtower");
            var into = new List<int>();
            for (int i = 0; i < 2; i++)
            {
                var turn = Orders(m).Find(c => c is UpgradeTower) as UpgradeTower;
                Assert.IsNotNull(turn, "tower " + (i + 1));
                StreamPeoplesKit.Send(m, turn);
                Assert.IsFalse(Orders(m).Exists(c => c is UpgradeTower), "one at a time");
                StreamPeoplesKit.Run(m, 200);
                into.Add(turn.Into);
            }
            CollectionAssert.AreEquivalent(new[] { TestWorld.Def(m, "gatlingtower"), TestWorld.Def(m, "sharpshootertower") }, into);
        }

        [Test]
        public void SpareGoldRaisesItsWorkshops()
        {
            var m = Town(2, "sheriff", "smithy");
            var smithy = m.State.Buildings.Find(b => m.Defs.buildings[b.Def].id == "smithy");
            for (int i = 0; i < 60 && TownTech.Level(m.State, smithy) < 2; i++)
            {
                foreach (var c in Orders(m)) if (c is BuyLevel) m.Enqueue(c);
                StreamPeoplesKit.Run(m, 10);
            }
            Assert.AreEqual(2, TownTech.Level(m.State, smithy));
        }

        [Test]
        public void ItsOrderNamesEveryBuildingOfTheCoreGameButTheCamps()
        {
            var d = TestWorld.LoadDefs();
            var r = d.houseRules.stream;
            CollectionAssert.AreEquivalent(new[] { "homestead", "lumbercamp", "mine" }, r.buildings.Except(r.botOrder), "camps go where people are free; the others would never stand in a computer's town");
        }
    }
}
