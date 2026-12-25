using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class PopulationTests
    {
        // The hall (growthPoints 10) plus one house (growthPoints 10) grow the town by 20 points a tick, so one person
        // takes 6000 / 20 = 300 ticks. Tests that pin tick counts or food amounts rely on this and on there being no
        // farms: nothing produces food, so every food change comes from eating.

        static Match NewMatchWith(System.Action<GameDefs> tweak)
        {
            var defs = TestWorld.LoadDefs();
            tweak(defs);
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1 }, defs);
        }

        // Direct test write: a finished house on any free ground, found fresh each call so houses never overlap.
        static Building House(Match m)
        {
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            return TestWorld.CompleteBuilding(m, 0, "house", o.X, o.Y);
        }

        static Match HouseAndFood(int population = 6)
        {
            var m = TestWorld.NewMatch();
            House(m);
            TestWorld.Give(m, 0, 10_000, 0, 0);
            m.State.Players[0].Population = population;
            return m;
        }

        [Test] public void CapIsHallPlusHouses()            // hall 8 + one house 5 == 13
        {
            var m = TestWorld.NewMatch();
            m.Tick();
            Assert.AreEqual(8, m.State.Players[0].PopulationCap);
            House(m);
            m.Tick();
            Assert.AreEqual(13, m.State.Players[0].PopulationCap);
        }

        [Test] public void GrowsWhenFedAndHoused()          // 1 house, plenty of food: Population rises by 1 after ceil(6000/20) = 300 ticks
        {
            var m = HouseAndFood();
            TestWorld.Run(m, 299);
            Assert.AreEqual(6, m.State.Players[0].Population);
            m.Tick();
            Assert.AreEqual(7, m.State.Players[0].Population);
            Assert.AreEqual(0, m.State.Players[0].GrowthProgress, "the threshold is subtracted, leaving the exact remainder");
        }

        [Test] public void SaloonSpeedsGrowth()             // same setup with saloon in radius reaches +1 in fewer ticks
        {
            var m = HouseAndFood();
            var house = m.State.Buildings[m.State.Buildings.Count - 1];
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            TestWorld.CompleteBuilding(m, 0, "saloon", o.X, o.Y);
            Assert.AreEqual(50, Modifiers.Percent(m.State, m.Defs, house, Stat.Growth), "the saloon must be close enough to count");

            // hall 10 + house 10 * 150 / 100 = 25 points a tick: 6000 / 25 = 240 ticks.
            TestWorld.Run(m, 239);
            Assert.AreEqual(6, m.State.Players[0].Population);
            m.Tick();
            Assert.AreEqual(7, m.State.Players[0].Population);
        }

        [Test] public void NegativeGrowthModifierNeverMakesAHouseCostPoints()
        {
            // A -1000% terrain modifier would give the house 10 * (100 - 1000) / 100 = -90 points a tick unclamped.
            var m = NewMatchWith(d =>
            {
                var house = d.buildings.Find(b => b.id == "house");
                house.modifiers.Add(new ModifierDef { stat = "Growth", source = "TerrainInRadius", sourceId = "Grass", radius = 1, percentEach = -1000, maxPercent = -1000 });
            });
            var h = House(m);
            Assert.AreEqual(-1000, Modifiers.Percent(m.State, m.Defs, h, Stat.Growth), "the modifier must apply for this test to mean anything");
            TestWorld.Give(m, 0, 10_000, 0, 0);
            // Only the hall counts: 10 points a tick, 600 ticks per person.
            TestWorld.Run(m, 599);
            Assert.AreEqual(6, m.State.Players[0].Population);
            m.Tick();
            Assert.AreEqual(7, m.State.Players[0].Population);
        }

        [Test] public void NoGrowthAtCap()                  // Population == cap stays put for 2000 ticks
        {
            var m = TestWorld.NewMatch();
            TestWorld.Give(m, 0, 10_000, 0, 0);
            m.State.Players[0].Population = 8; // the hall alone houses 8
            TestWorld.Run(m, 2000);
            Assert.AreEqual(8, m.State.Players[0].Population);
            Assert.AreEqual(0, m.State.Players[0].GrowthProgress, "progress must not pile up while the town is full");
        }

        [Test] public void PeopleEatFood()                  // 10 people, 600 ticks: food drops by 60_000
        {
            var m = TestWorld.NewMatch();
            TestWorld.Give(m, 0, 500, 0, 0);
            m.State.Players[0].Population = 10; // above the hall's cap of 8, so nobody is born during the run
            TestWorld.Run(m, 600);
            Assert.AreEqual(500_000 - 60_000, m.State.Players[0].Food);
            Assert.AreEqual(10, m.State.Players[0].Population);
        }

        [Test] public void EatingKeepsFractionsAcrossTicks()
        {
            // One person eating 1 food a minute is 1000 / 600 milli-units a tick; rounding each tick would lose it.
            var m = NewMatchWith(d => d.rules.foodPerPersonPerMinute = 1);
            TestWorld.Give(m, 0, 500, 0, 0);
            m.State.Players[0].Population = 9; // above the cap: no births
            TestWorld.Run(m, 600);
            Assert.AreEqual(500_000 - 9_000, m.State.Players[0].Food);
        }

        [Test] public void FoodRemainderIsPartOfTheChecksum()
        {
            var a = TestWorld.NewMatch();
            var b = TestWorld.NewMatch();
            Assert.AreEqual(a.Checksum(), b.Checksum());
            b.State.Players[0].FoodRemainder = 1;
            Assert.AreNotEqual(a.Checksum(), b.Checksum());
        }

        [Test] public void StarvationKillsOnePer50Ticks()   // Food 0, Population 6: after 150 ticks Population == 3
        {
            var m = TestWorld.NewMatch();
            TestWorld.Give(m, 0, 0, 0, 0);
            TestWorld.Run(m, 49);
            Assert.AreEqual(6, m.State.Players[0].Population);
            TestWorld.Run(m, 101);
            Assert.AreEqual(3, m.State.Players[0].Population);
        }

        [Test] public void StarvationProgressResetsWhenFoodReturns()
        {
            var m = TestWorld.NewMatch();
            TestWorld.Give(m, 0, 0, 0, 0);
            TestWorld.Run(m, 40);
            Assert.AreEqual(40, m.State.Players[0].StarveProgress);
            TestWorld.Give(m, 0, 100, 0, 0);
            m.Tick();
            Assert.AreEqual(0, m.State.Players[0].StarveProgress);
            Assert.AreEqual(6, m.State.Players[0].Population);
        }

        [Test] public void HungerStopsAtTheFloor()          // 1000 ticks at Food 0: rules.starveFloor people are left
        {
            var m = TestWorld.NewMatch();
            TestWorld.Give(m, 0, 0, 0, 0);
            TestWorld.Run(m, 1000);
            Assert.AreEqual(3, m.Defs.rules.starveFloor);
            Assert.AreEqual(3, m.State.Players[0].Population);
            Assert.AreEqual(0, m.State.Players[0].Food);
        }

        [Test] public void WithoutAFloorItReachesZeroAndStays()
        {
            var m = TestWorld.NewMatch();
            m.Defs.rules.starveFloor = 0;
            TestWorld.Give(m, 0, 0, 0, 0);
            Assert.DoesNotThrow(() => TestWorld.Run(m, 1000));
            Assert.AreEqual(0, m.State.Players[0].Population);
        }

        [Test] public void RecoversWhenFoodReturns()        // after the hunger, Give food: Population grows again (hall's base growth)
        {
            var m = TestWorld.NewMatch();
            TestWorld.Give(m, 0, 0, 0, 0);
            TestWorld.Run(m, 1000);
            int left = m.State.Players[0].Population;
            TestWorld.Give(m, 0, 100, 0, 0);
            // Hall only: 10 points a tick, 600 ticks for the next person.
            TestWorld.Run(m, 599);
            Assert.AreEqual(left, m.State.Players[0].Population);
            m.Tick();
            Assert.AreEqual(left + 1, m.State.Players[0].Population);
        }

        [Test] public void NoGrowthWhenThisTicksMealEmptiesTheStore()
        {
            var m = HouseAndFood();
            m.State.Players[0].Food = 10; // 6 people eat 60 milli-units this tick, which is more than is left
            m.Tick();
            Assert.AreEqual(0, m.State.Players[0].Food);
            Assert.AreEqual(0, m.State.Players[0].GrowthProgress, "growth is gated on food left after eating");
            Assert.AreEqual(1, m.State.Players[0].StarveProgress);
        }

        [Test] public void LosingHousingDoesNotKill()       // remove a house: Population unchanged, growth stops
        {
            var m = HouseAndFood(10);
            var house = m.State.Buildings[m.State.Buildings.Count - 1];
            TestWorld.Run(m, 100);
            Assert.AreEqual(2000, m.State.Players[0].GrowthProgress, "with room to grow, progress builds");

            // Direct test write: remove the house and free its tiles.
            m.State.Buildings.Remove(house);
            m.State.Occupancy.Clear(house, m.Defs.buildings[house.Def]);

            TestWorld.Run(m, 1000);
            Assert.AreEqual(8, m.State.Players[0].PopulationCap);
            Assert.AreEqual(10, m.State.Players[0].Population);
            Assert.AreEqual(2000, m.State.Players[0].GrowthProgress);
        }

        // Round 2 review: what people eat, shared by this system and the rate query.
        [Test] public void FoodEatenPerMinuteIsPopulationTimesTheRule()
        {
            var m = TestWorld.NewMatch();
            var p = m.State.Players[0];
            p.Population = 7; // direct test write
            Assert.AreEqual(7L * m.Defs.rules.foodPerPersonPerMinute * 1000, PopulationSystem.FoodEatenPerMinute(p, m.Defs));
            p.Population = 0;
            Assert.AreEqual(0, PopulationSystem.FoodEatenPerMinute(p, m.Defs));
        }
    }
}
