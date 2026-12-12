using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class BuilderTests
    {
        // Comfortably more than walking from (15,15) to any site in the zone and then building a house.
        const int EnoughTicks = 400;

        static Building PlaceHouse(Match m, TilePos at)
        {
            int before = m.State.Buildings.Count;
            m.Enqueue(new PlaceBuilding { Player = 0, Def = TestWorld.Def(m, "house"), Origin = at });
            m.Tick();
            Assert.AreEqual(before + 1, m.State.Buildings.Count, "the house was not placed");
            return m.State.Buildings[before];
        }

        [Test] public void PlacingDeductsCostImmediately()
        {
            var m = TestWorld.NewMatch();
            int wood = m.State.Players[0].Wood;
            PlaceHouse(m, TestWorld.Spot(m, 0, Terrain.Grass));
            Assert.AreEqual(wood - 40 * 1000, m.State.Players[0].Wood);
        }

        [Test] public void BuilderWalksThenBuilds()
        {
            var m = TestWorld.NewMatch();
            var house = PlaceHouse(m, TestWorld.Spot(m, 0, Terrain.Grass));
            TestWorld.Run(m, EnoughTicks);
            Assert.IsTrue(house.Complete);
            Assert.AreEqual(m.Defs.buildings[house.Def].hp, house.Hp);
            Assert.AreEqual(0, m.State.Builders[0].Queue.Count);
        }

        [Test] public void OrdersRunInQueueOrder()
        {
            var m = TestWorld.NewMatch();
            var first = PlaceHouse(m, TestWorld.Spot(m, 0, Terrain.Grass));
            var second = PlaceHouse(m, TestWorld.Spot(m, 0, Terrain.Grass));
            for (int i = 0; i < EnoughTicks && !first.Complete; i++)
            {
                Assert.AreEqual(0, second.BuildProgress, "second house started before the first was complete");
                m.Tick();
            }
            Assert.IsTrue(first.Complete);
            TestWorld.Run(m, EnoughTicks);
            Assert.IsTrue(second.Complete);
        }

        // Ticks until the builder has started work on the house, then a few more.
        static void RunUntilBuilding(Match m, Building house)
        {
            for (int i = 0; i < EnoughTicks && house.BuildProgress < 10; i++) m.Tick();
            Assert.AreEqual(10, house.BuildProgress, "the builder never started the house");
        }

        [Test] public void DamageDuringConstructionPersists()
        {
            var m = TestWorld.NewMatch();
            var house = PlaceHouse(m, TestWorld.Spot(m, 0, Terrain.Grass));
            RunUntilBuilding(m, house);
            const int damage = 30;
            Assert.Greater(house.Hp, damage);
            house.Hp -= damage;
            TestWorld.Run(m, EnoughTicks);
            Assert.IsTrue(house.Complete);
            Assert.AreEqual(m.Defs.buildings[house.Def].hp - damage, house.Hp);
        }

        [Test] public void DestroyedSiteIsNotFinished()
        {
            var m = TestWorld.NewMatch();
            var house = PlaceHouse(m, TestWorld.Spot(m, 0, Terrain.Grass));
            RunUntilBuilding(m, house);
            house.Hp = 0;
            TestWorld.Run(m, EnoughTicks);
            Assert.IsFalse(house.Complete);
            Assert.AreEqual(10, house.BuildProgress);
            Assert.AreEqual(0, house.Hp);
            Assert.AreEqual(0, m.State.Builders[0].Queue.Count);
        }

        [Test] public void IncompleteBuildingGivesNoHousing()
        {
            var m = TestWorld.NewMatch();
            int cap = m.State.Players[0].PopulationCap;
            var house = PlaceHouse(m, TestWorld.Spot(m, 0, Terrain.Grass));
            for (int i = 0; i < EnoughTicks && !house.Complete; i++)
            {
                Assert.AreEqual(cap, m.State.Players[0].PopulationCap);
                m.Tick();
            }
            Assert.IsTrue(house.Complete);
            Assert.AreEqual(cap + m.Defs.buildings[house.Def].housing, m.State.Players[0].PopulationCap);
        }

        [Test] public void InvalidPlaceCommandChangesNothing()
        {
            var m = TestWorld.NewMatch();
            var fresh = TestWorld.NewMatch();
            var at = new TilePos(48, 40);
            int house = TestWorld.Def(m, "house");
            Assert.AreEqual(PlacementResult.OutOfZone, Placement.Validate(m.State, m.Defs, 0, house, at));
            m.Enqueue(new PlaceBuilding { Player = 0, Def = house, Origin = at });
            TestWorld.Run(m, 20);
            TestWorld.Run(fresh, 20);
            Assert.AreEqual(fresh.Checksum(), m.Checksum());
        }
    }
}
