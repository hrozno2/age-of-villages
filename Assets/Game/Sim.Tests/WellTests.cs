using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Wells: buildings a hero walks up to for an effect at once, which then recharge.
    public class WellTests
    {
        static Match New()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            return TestWorld.NewMatch(defs, MapLayout.Badlands, 5, 1);
        }

        static Building Stand(Match m, string id)
        {
            var at = TestWorld.Spot(m, 0, Terrain.Dirt);
            var b = TestWorld.CompleteBuilding(m, 0, id, at.X, at.Y);
            if (m.Defs.buildings[b.Def].workers > 0) { b.Assigned = 1; b.HandSet = true; b.Opened = true; b.Workers = 1; }
            return b;
        }

        static HeroState HeroBy(Match m, Building b, int hpPercent, out Unit u)
        {
            var h = m.State.Heroes[0];
            u = HeroSystem.HeroUnit(m.State, h);
            u.Pos = new Vec2i((b.Origin.X + 1) * Geo.Tile, (b.Origin.Y - 1) * Geo.Tile);
            u.Hp = u.MaxHp * hpPercent / 100;
            return h;
        }

        // The other four out of reach, so the test knows who uses the well.
        static void Alone(Match m)
        {
            for (int i = 1; i < 5; i++) HeroSystem.HeroUnit(m.State, m.State.Heroes[i]).Pos = Geo.TileCenter(new TilePos(64, 64));
        }

        [Test]
        public void TheBathhouseHealsAtOnceThenRecharges()
        {
            var m = New(); Alone(m);
            var b = Stand(m, "bathhouse");
            HeroBy(m, b, 30, out var u);
            WellSystem.Step(m.State, m.Defs);
            var w = WellSystem.Of(m.State, m.Defs, b.Def);
            Assert.GreaterOrEqual(u.Hp, u.MaxHp * 69 / 100);
            Assert.AreEqual(w.rechargeTicks[0], b.Cooldown);
            u.Hp = u.MaxHp * 30 / 100;
            int hurt = u.Hp;
            WellSystem.Step(m.State, m.Defs);
            Assert.AreEqual(hurt, u.Hp, "nothing while it recharges");
            b.Cooldown = 1;
            WellSystem.Step(m.State, m.Defs);
            Assert.Greater(u.Hp, hurt, "ready again");
        }

        [Test]
        public void AHealthyHeroLeavesTheChargeForOthers()
        {
            var m = New(); Alone(m);
            var b = Stand(m, "bathhouse");
            HeroBy(m, b, 100, out _);
            WellSystem.Step(m.State, m.Defs);
            Assert.AreEqual(0, b.Cooldown);
        }

        [Test]
        public void ATiredHeroGetsGritAtTheBathhouse()
        {
            var m = New(); Alone(m);
            var b = Stand(m, "bathhouse");
            var h = HeroBy(m, b, 100, out _);
            SupportSystem.Of(m.State, h).Grit = 5000;
            WellSystem.Step(m.State, m.Defs);
            Assert.AreEqual(45000, SupportSystem.Of(m.State, h).Grit);
            Assert.Greater(b.Cooldown, 0);
        }

        [Test]
        public void AHeroOnItsWayToASiegeOrACallDoesNotTurnAsideUnlessHurt()
        {
            var m = New(); Alone(m);
            var livery = Stand(m, "livery");
            livery.Cooldown = 2;
            var h = HeroBy(m, livery, 100, out var u);
            WellSystem.Step(m.State, m.Defs); // the first building makes the system live; still recharging
            u.Pos = new Vec2i((livery.Origin.X + 1) * Geo.Tile, (livery.Origin.Y - 6) * Geo.Tile);
            livery.Cooldown = 0;
            Assert.IsTrue(WellSystem.Steer(m.State, m.Defs, h, u, HeroMode.Group, false, out _));
            Assert.IsFalse(WellSystem.Steer(m.State, m.Defs, h, u, HeroMode.Group, true, out _));
            livery.Cooldown = 1000;
            Stand(m, "bathhouse");
            u.Hp = u.MaxHp * 30 / 100;
            Assert.IsTrue(WellSystem.Steer(m.State, m.Defs, h, u, HeroMode.Heal, true, out _));
        }

        [Test]
        public void TheClockMakesTheAbilityReadySooner()
        {
            var m = New(); Alone(m);
            var b = Stand(m, "clocktower");
            var h = HeroBy(m, b, 100, out _);
            TeamSystem.Of(m.State, h).AbilityCooldown = 200;
            WellSystem.Step(m.State, m.Defs);
            Assert.AreEqual(80, TeamSystem.Of(m.State, h).AbilityCooldown);
        }

        [Test]
        public void ABottleIsCarriedAndDrunkWhenNearlyDown()
        {
            var m = New(); Alone(m);
            var b = Stand(m, "apothecary");
            var h = HeroBy(m, b, 100, out var u);
            WellSystem.Step(m.State, m.Defs);
            Assert.AreEqual(25, WellSystem.Hero(m.State, h).Bottle);
            u.Hp = u.MaxHp * 20 / 100;
            WellSystem.Step(m.State, m.Defs);
            Assert.GreaterOrEqual(u.Hp, u.MaxHp * 44 / 100);
            Assert.AreEqual(1, WellSystem.Hero(m.State, h).Drunk);
        }

        [Test]
        public void AFreshHorseIsFasterUntilTheHeroIsHit()
        {
            var m = New(); Alone(m);
            var b = Stand(m, "livery");
            var h = HeroBy(m, b, 100, out var u);
            int foot = UnitStats.Of(m.State, m.Defs, u).speed;
            WellSystem.Step(m.State, m.Defs);
            SupportSystem.Step(m.State, m.Defs);
            Assert.Greater(UnitStats.Of(m.State, m.Defs, u).speed, foot * 125 / 100);
            b.Cooldown = 1000;
            u.Hp -= 5;
            WellSystem.Step(m.State, m.Defs);
            Assert.AreEqual(0, WellSystem.MountPercent(m.State, h));
        }

        [Test]
        public void FreshPowderRaisesTheHerosDamage()
        {
            var m = New(); Alone(m);
            var b = Stand(m, "powderhouse");
            HeroBy(m, b, 100, out var u);
            int before = TownPlan.AttackPercent(m.State, u, false);
            WellSystem.Step(m.State, m.Defs);
            Assert.AreEqual(before + 12, TownPlan.AttackPercent(m.State, u, false));
        }

        [Test]
        public void MainStreetHasFewPlacesAndTheHallAddsMore()
        {
            var m = New();
            TestWorld.Give(m, 0, 0, 5000, 5000);
            Stand(m, "bathhouse"); Stand(m, "livery");
            int def = DefIndex.Building(m.Defs, "apothecary");
            var at = TestWorld.Spot(m, 0, Terrain.Dirt);
            Assert.AreEqual(PlacementResult.StreetFull, Placement.Validate(m.State, m.Defs, 0, def, at));
            m.State.Tech.Players[0].HallTier = 2;
            Assert.AreEqual(PlacementResult.Ok, Placement.Validate(m.State, m.Defs, 0, def, at));
        }

        [Test]
        public void ATowerHasRoomForTwoPosts()
        {
            var m = New();
            var s = m.State; var d = m.Defs;
            TestWorld.Give(m, 0, 0, 5000, 5000);
            int def = DefIndex.Building(d, "waterwagon");
            Building tower = null;
            foreach (var b in s.Buildings) if (b.Owner == 0 && d.buildings[b.Def].laneTier == 1) { tower = b; break; }
            int placed = 0;
            var last = PlacementResult.Ok;
            for (int y = -4; y <= 4; y++)
                for (int x = -4; x <= 4; x++)
                {
                    var at = new TilePos(tower.Origin.X + x, tower.Origin.Y + y);
                    if (!s.Map.InBounds(at.X, at.Y) || WellSystem.TowerAt(s, d, 0, at) != tower) continue;
                    var r = Placement.Validate(s, d, 0, def, at);
                    if (r == PlacementResult.Ok) { TestWorld.CompleteBuilding(m, 0, "waterwagon", at.X, at.Y); placed++; }
                    else if (r == PlacementResult.TowerPostsFull) last = r;
                }
            Assert.AreEqual(2, placed);
            Assert.AreEqual(PlacementResult.TowerPostsFull, last);
            Assert.AreEqual(PlacementResult.NeedsLaneTower, Placement.Validate(s, d, 0, def, new TilePos(s.Map.Width / 2, 2)));
        }

        [Test]
        public void AHurtHeroWalksToAReadyWell()
        {
            var m = New(); Alone(m);
            var b = Stand(m, "bathhouse");
            var h = HeroBy(m, b, 60, out var u);
            u.Pos = new Vec2i(u.Pos.X + 6 * Geo.Tile, u.Pos.Y);
            for (int i = 0; i < 200 && WellSystem.Hero(m.State, h).Used == 0; i++) m.Tick();
            Assert.AreEqual(1, WellSystem.Hero(m.State, h).Used);
        }

        [Test]
        public void OldMapsHaveNoWells()
        {
            var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.ThreeLanes, 1);
            Assert.AreEqual(-1, DefIndex.Building(m.Defs, "bathhouse"));
            Assert.AreEqual(0, m.State.Frontier.Wells.Heroes.Length);
        }

        [Test]
        public void TheBotBuildsThemAndItsHeroesUseThem()
        {
            var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 5, 3);
            var bots = new[] { new BotController(0, 1), new BotController(1, 2) };
            var output = new System.Collections.Generic.List<Command>();
            for (int i = 0; i < 14000 && m.State.Winner == Winner.None; i++)
            {
                output.Clear();
                foreach (var b in bots) b.Think(m, output);
                foreach (var c in output) m.Enqueue(c);
                m.Tick();
            }
            int street = WellSystem.Taken(m.State, m.Defs, 0) + WellSystem.Taken(m.State, m.Defs, 1), posts = 0, used = 0, drunk = 0;
            foreach (var b in m.State.Buildings) { var w = WellSystem.Of(m.State, m.Defs, b.Def); if (w != null && w.byTower) posts++; }
            foreach (var g in m.State.Frontier.Wells.Heroes) { used += g.Used; drunk += g.Drunk; }
            TestContext.WriteLine("tick " + m.State.Tick + ", main street " + street + ", tower posts " + posts + ", used " + used + ", bottles drunk " + drunk);
            Assert.Greater(street, 0);
            Assert.Greater(used, 0);
        }
    }
}
