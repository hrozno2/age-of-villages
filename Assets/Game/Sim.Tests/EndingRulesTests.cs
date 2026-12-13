using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // High noon (minute 20 on: the tower shield weakens, creeps hit harder) and Sundown (minute 40: more structure
    // health wins), on Badlands only.
    public class EndingRulesTests
    {
        static Match Badlands()
        {
            var m = TestWorld.NewMatch(1, MapLayout.Badlands);
            TestWorld.NoHeroes(m);
            return m;
        }

        static Building Tower(Match m, int owner, int lane, int tier)
        {
            foreach (var b in m.State.Buildings)
            {
                var def = m.Defs.buildings[b.Def];
                if (b.Owner == owner && b.Lane == lane && def.laneTier == tier && def.id != Placement.TownHallId) return b;
            }
            Assert.Fail("no tower for owner " + owner + " lane " + lane + " tier " + tier);
            return null;
        }

        static Building Hall(Match m, int owner)
        {
            int id = m.State.Occupancy.BuildingAt(m.State.Map.TownHalls[owner]);
            return m.State.Buildings.Find(b => b.Id == id);
        }

        static int Steps(Match m, int tick) { m.State.Tick = tick; return LaneSystem.HighNoonSteps(m.State, m.Defs); }
        static int Shield(Match m, int tick) { m.State.Tick = tick; return LaneSystem.ShieldedDamagePercent(m.State, m.Defs); }

        static int Creep(Match m, int tick, string id)
        {
            m.State.Tick = tick;
            var u = TestWorld.SpawnUnit(m, 0, id, new TilePos(10, 10));
            return LaneSystem.CreepDamage(m.State, m.Defs, u, 100);
        }

        [Test] public void HighNoonStepsCountMinutesFromTwenty()
        {
            var m = Badlands();
            Assert.AreEqual(0, Steps(m, 11999));
            Assert.AreEqual(1, Steps(m, 12000));
            Assert.AreEqual(1, Steps(m, 12599));
            Assert.AreEqual(2, Steps(m, 12600));
            Assert.AreEqual(20, Steps(m, 23999));
        }

        [Test] public void ShieldsWeakenAtHighNoonAndStopAtNothing()
        {
            var m = Badlands();
            Assert.AreEqual(25, Shield(m, 11999));
            Assert.AreEqual(35, Shield(m, 12000));
            Assert.AreEqual(95, Shield(m, 15600));
            Assert.AreEqual(100, Shield(m, 16200));
            Assert.AreEqual(100, Shield(m, 23999));
        }

        [Test] public void CreepsHitHarderEachMinute()
        {
            var m = Badlands();
            Assert.AreEqual(100, Creep(m, 11999, "deputy"));
            Assert.AreEqual(110, Creep(m, 12000, "deputy"));
            Assert.AreEqual(120, Creep(m, 12600, "deputy"));
            var withHeroes = TestWorld.NewMatch(1, MapLayout.Badlands);
            withHeroes.State.Tick = 12600;
            var hero = HeroSystem.HeroUnit(withHeroes.State, Teams.At(withHeroes.State, 0, Teams.First(withHeroes.State, 0)));
            Assert.IsNotNull(hero);
            Assert.AreEqual(100, LaneSystem.CreepDamage(withHeroes.State, withHeroes.Defs, hero, 100));
        }

        [Test] public void AHighNoonHitOnAShieldedTowerLandsBothRules()
        {
            var m = Badlands();
            m.State.Tick = 12000;
            var target = Tower(m, 1, 1, 2);
            var def = m.Defs.buildings[target.Def];
            var u = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(target.Origin.X - 1, target.Origin.Y + def.height / 2));
            u.Damage = 100;
            u.Hp = u.MaxHp = 1000000;
            u.Cooldown = 0;
            u.Blocker = target.Id;
            int before = target.Hp, loss = 0;
            for (int t = 0; t < 40 && loss == 0; t++) { m.Tick(); loss = before - target.Hp; }
            Assert.AreEqual(110 * 35 / 100, loss);
        }

        static Match ShortDay(int sundown)
        {
            var m = Badlands();
            m.Defs.lane.sundownTicks = sundown;
            return m;
        }

        [Test] public void SundownWaitsForMinuteForty()
        {
            var m = ShortDay(100);
            TestWorld.Run(m, 99);
            Assert.AreEqual(Winner.None, m.State.Winner);
            m.Tick();
            Assert.AreEqual(100, m.State.Tick);
            Assert.AreEqual(Winner.Draw, m.State.Winner);
            Assert.IsTrue(m.State.Lane.Sundown);
        }

        [Test] public void MoreStructureHealthWinsAtSundown()
        {
            var m = ShortDay(100);
            var t = Tower(m, 1, 0, 1);
            t.Hp -= 1;
            TestWorld.Run(m, 100);
            Assert.AreEqual(Winner.Player0, m.State.Winner);
            Assert.IsTrue(m.State.Lane.Sundown);
        }

        [Test] public void AFallenTowerCountsNothing()
        {
            var m = ShortDay(100);
            var tower = Tower(m, 0, 2, 1);
            Assert.Greater(tower.Hp, 4000, "the tower is worth more than the hall damage");
            m.State.Buildings.Remove(tower);
            Hall(m, 1).Hp -= 4000;
            TestWorld.Run(m, 100);
            Assert.Greater(LaneSystem.StructureHealth(m.State, 1, m.Defs), LaneSystem.StructureHealth(m.State, 0, m.Defs));
            Assert.AreEqual(Winner.Player1, m.State.Winner);
        }

        [Test] public void AHallFallingOnTheSundownTickIsAnOrdinaryWin()
        {
            var m = ShortDay(100);
            TestWorld.Run(m, 99);
            Assert.AreEqual(Winner.None, m.State.Winner);
            Hall(m, 1).Hp = 0;
            m.Tick();
            Assert.AreEqual(Winner.Player0, m.State.Winner);
            Assert.IsFalse(m.State.Lane.Sundown);
        }

        [Test] public void EndingRulesSkipMapsWithoutLanes()
        {
            foreach (var layout in new[] { MapLayout.OneLane, MapLayout.ThreeLanes })
            {
                var m = TestWorld.NewMatch(1, layout);
                TestWorld.NoHeroes(m);
                m.Defs.lane.sundownTicks = 100;
                m.Defs.lane.highNoonStartTicks = 0;
                TestWorld.Run(m, 200);
                Assert.AreEqual(Winner.None, m.State.Winner, layout.ToString());
                Assert.IsFalse(m.State.Lane.Sundown);
                Assert.AreEqual(0, LaneSystem.HighNoonSteps(m.State, m.Defs));
                Assert.AreEqual(25, LaneSystem.ShieldedDamagePercent(m.State, m.Defs));
                var u = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(10, 10));
                Assert.AreEqual(100, LaneSystem.CreepDamage(m.State, m.Defs, u, 100));
            }
        }

        [Test] public void SundownIsInTheChecksum()
        {
            var a = Badlands();
            var b = Badlands();
            Assert.AreEqual(a.Checksum(), b.Checksum());
            b.State.Lane.Sundown = true;
            Assert.AreNotEqual(a.Checksum(), b.Checksum());
        }
    }
}
