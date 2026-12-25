using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class PowerTests
    {
        // Consumption is switched off in the loaded defs so these tests pin power and production alone.
        static Match NewMatchWithoutConsumption()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.foodPerPersonPerMinute = 0;
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1 }, defs);
        }

        // A generator for player 0 on free ground, staffed (Population 4: 2 for the generator, 2 for a farm).
        static Building Generator(Match m)
        {
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            var gen = TestWorld.CompleteBuilding(m, 0, "generator", o.X, o.Y);
            TestWorld.Give(m, 0, 1000, 100, 0);
            m.State.Players[0].Population = 4;
            return gen;
        }

        // A 2x2 farm for the player whose footprint is exactly `gap` tiles from the generator's (1 = touching),
        // to its right on the same rows.
        static Building FarmAtGap(Match m, int player, Building gen, int gap)
        {
            return TestWorld.CompleteBuilding(m, player, "farm", gen.Origin.X + 2 + (gap - 1), gen.Origin.Y);
        }

        // Power comes on one tick after the generator is first staffed (it needs Workers > 0 from the previous
        // tick), so tests that need power run one warm-up tick first.
        static void WarmUp(Match m) { m.Tick(); }

        [Test] public void BuildingInRadiusIsPowered()
        {
            var m = NewMatchWithoutConsumption();
            var gen = Generator(m);
            var near = FarmAtGap(m, 0, gen, 4);
            var far = FarmAtGap(m, 0, gen, 9);
            WarmUp(m);
            m.Tick();
            Assert.IsTrue(near.Powered, "farm 4 tiles away");
            Assert.IsFalse(far.Powered, "farm 9 tiles away");
            Assert.IsTrue(gen.Powered, "a generator powers itself");
        }

        [Test] public void RadiusBoundaryIsInclusive()
        {
            var m = NewMatchWithoutConsumption();
            var gen = Generator(m);
            int radius = m.Defs.buildings[gen.Def].powerRadius;
            var atRadius = FarmAtGap(m, 0, gen, radius);
            var beyond = FarmAtGap(m, 0, gen, radius + 1);
            WarmUp(m);
            m.Tick();
            Assert.IsTrue(atRadius.Powered, "gap == powerRadius");
            Assert.IsFalse(beyond.Powered, "gap == powerRadius + 1");
        }

        // The one about to place an electric building is told before paying for it.
        [Test] public void APlaceInReachOfAGeneratorIsKnownBeforeAnythingStandsThere()
        {
            var m = NewMatchWithoutConsumption();
            var gen = Generator(m);
            var farm = m.Defs.buildings[DefIndex.Building(m.Defs, "farm")];
            int radius = m.Defs.buildings[gen.Def].powerRadius;
            bool At(int gap, int player = 0) { return PowerSystem.InReach(m.State, m.Defs, player, farm, new TilePos(gen.Origin.X + 2 + (gap - 1), gen.Origin.Y)); }
            Assert.IsTrue(At(radius));
            Assert.IsFalse(At(radius + 1));
            Assert.IsFalse(At(radius, 1), "another town's");
            gen.Complete = false;
            Assert.IsTrue(At(radius), "one that is going up counts");
        }

        [Test] public void IncompleteBuildingIsNotPowered()
        {
            var m = NewMatchWithoutConsumption();
            var gen = Generator(m);
            var farm = FarmAtGap(m, 0, gen, 2);
            farm.Complete = false;
            WarmUp(m);
            m.Tick();
            Assert.IsFalse(farm.Powered);
        }

        [Test] public void PoweredFarmMakesHalfAgain()
        {
            var m = NewMatchWithoutConsumption();
            var gen = Generator(m);
            FarmAtGap(m, 0, gen, 2);
            WarmUp(m); // the generator is staffed during this tick, so it powers the farm from the next one
            int before = m.State.Players[0].Food;
            TestWorld.Run(m, 600);
            Assert.AreEqual(90_000, m.State.Players[0].Food - before, 1);
        }

        [Test] public void GeneratorBurnsWood()
        {
            var m = NewMatchWithoutConsumption();
            Generator(m);
            WarmUp(m); // the generator only burns once it was staffed on the previous tick
            int before = m.State.Players[0].Wood;
            TestWorld.Run(m, 600);
            Assert.AreEqual(30_000, before - m.State.Players[0].Wood);
        }

        [Test] public void NoWoodNoPower()
        {
            var m = NewMatchWithoutConsumption();
            var gen = Generator(m);
            var farm = FarmAtGap(m, 0, gen, 2);
            WarmUp(m);
            m.Tick();
            Assert.IsTrue(farm.Powered, "precondition: powered while there is wood");
            m.State.Players[0].Wood = 0;
            m.Tick();
            Assert.IsFalse(farm.Powered);
            Assert.IsFalse(gen.Powered);
            Assert.AreEqual(0, m.State.Players[0].Wood);
        }

        [Test] public void RunningOutOfWoodMidRunCutsPowerSameTickAndDoesNotThrow()
        {
            var m = NewMatchWithoutConsumption();
            var gen = Generator(m);
            var farm = FarmAtGap(m, 0, gen, 2);
            var p = m.State.Players[0];
            p.Wood = 1000; // 50 milli per tick: gone after 20 burning ticks
            WarmUp(m);
            bool sawPowered = false, sawUnpowered = false;
            Assert.DoesNotThrow(() =>
            {
                for (int i = 0; i < 40; i++)
                {
                    int woodBefore = p.Wood;
                    m.Tick();
                    Assert.GreaterOrEqual(p.Wood, 0, "wood floors at 0");
                    // Power follows whether there was wood to burn at the start of the tick.
                    Assert.AreEqual(woodBefore > 0, farm.Powered, "tick " + i + ", wood before " + woodBefore);
                    if (farm.Powered) sawPowered = true; else sawUnpowered = true;
                }
            });
            Assert.IsTrue(sawPowered && sawUnpowered, "the run covered both powered and out-of-wood ticks");
            Assert.AreEqual(0, p.Wood);
        }

        [Test] public void UnstaffedGeneratorGivesNoPower()
        {
            var m = NewMatchWithoutConsumption();
            var gen = Generator(m);
            var farm = FarmAtGap(m, 0, gen, 2);
            m.State.Players[0].Population = 0;
            int wood = m.State.Players[0].Wood;
            TestWorld.Run(m, 10);
            Assert.AreEqual(0, gen.Workers);
            Assert.IsFalse(farm.Powered);
            Assert.IsFalse(gen.Powered);
            Assert.AreEqual(wood, m.State.Players[0].Wood, "an unstaffed generator burns nothing");
        }

        [Test] public void DestroyedGeneratorCutsPower()
        {
            var m = NewMatchWithoutConsumption();
            var gen = Generator(m);
            var farm = FarmAtGap(m, 0, gen, 2);
            WarmUp(m);
            m.Tick();
            Assert.IsTrue(farm.Powered, "precondition");
            m.State.Buildings.Remove(gen);
            m.Tick();
            Assert.IsFalse(farm.Powered);
        }

        [Test] public void PowerDoesNotCrossTeams()
        {
            var m = NewMatchWithoutConsumption();
            var gen = Generator(m);
            var enemyFarm = FarmAtGap(m, 1, gen, 2);
            var ownFarm = FarmAtGap(m, 0, gen, 3);
            WarmUp(m);
            m.Tick();
            Assert.IsTrue(ownFarm.Powered, "precondition: own building in the same radius is powered");
            Assert.IsFalse(enemyFarm.Powered);
        }

        [Test] public void BurnRemainderIsPartOfTheChecksum()
        {
            var a = NewMatchWithoutConsumption();
            var b = NewMatchWithoutConsumption();
            var ga = Generator(a);
            var gb = Generator(b);
            Assert.AreEqual(a.Checksum(), b.Checksum());
            gb.BurnRemainder = 7;
            Assert.AreNotEqual(a.Checksum(), b.Checksum());
        }

        // Round 1 review: a building set by hand keeps its people while it has no power; they work again when it returns.
        [Test] public void AHandSetBuildingKeepsItsPeopleWhenItLosesPower()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.foodPerPersonPerMinute = 0;
            defs.rules.growthThreshold = 1_000_000_000;
            defs.buildings[DefIndex.Building(defs, "farm")].requiresPower = true;
            var m = new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1 }, defs);
            var gen = Generator(m);
            var farm = FarmAtGap(m, 0, gen, 1);
            WarmUp(m);
            m.Tick();
            Assert.AreEqual(2, farm.Workers, "precondition: powered and staffed");
            m.Enqueue(new SetWorkers { Player = 0, BuildingId = farm.Id, Count = 2 });
            m.Tick();
            Assert.IsTrue(farm.HandSet);

            m.State.Players[0].Wood = 0; // direct test write: the generator runs dry
            TestWorld.Run(m, 5);
            Assert.IsFalse(farm.Powered);
            Assert.AreEqual(2, farm.Assigned, "its people stay, waiting for power");
            Assert.AreEqual(0, farm.Workers);
            Assert.AreEqual(0, EconomySystem.FreeWorkers(m.State, m.Defs, 0));

            m.State.Players[0].Wood = 100_000; // direct test write
            TestWorld.Run(m, 2);
            Assert.IsTrue(farm.Powered);
            Assert.AreEqual(2, farm.Workers, "they work again");
        }

        // Round 2 review: the generator's "is running" test and burn, shared by this system and the rate query.
        [Test] public void IsRunningMeansCompleteStaffedAndTheTownHasWood()
        {
            var m = NewMatchWithoutConsumption();
            var gen = Generator(m);
            var farm = FarmAtGap(m, 0, gen, 1);
            var s = m.State; var d = m.Defs;
            Assert.IsFalse(PowerSystem.IsRunning(s, d, gen), "not staffed yet");
            m.Tick();
            Assert.IsTrue(PowerSystem.IsRunning(s, d, gen));
            Assert.IsFalse(PowerSystem.IsRunning(s, d, farm), "a farm is no generator");
            s.Players[0].Wood = 0; // direct test writes
            Assert.IsFalse(PowerSystem.IsRunning(s, d, gen), "no wood");
            s.Players[0].Wood = 1000;
            gen.Complete = false;
            Assert.IsFalse(PowerSystem.IsRunning(s, d, gen), "a site");
            Assert.AreEqual(d.buildings[gen.Def].woodBurnPerMinute * 1000L, PowerSystem.BurnPerMinute(d.buildings[gen.Def]));
            Assert.AreEqual(0, PowerSystem.BurnPerMinute(d.buildings[farm.Def]));
        }
    }
}
