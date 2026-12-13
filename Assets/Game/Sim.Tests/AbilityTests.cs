using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Hero abilities and the stun (stream B, task 3). Abilities and stuns exist only on maps with lanes.
    public class AbilityTests
    {
        static readonly Vec2i Spot = Geo.TileCenter(new TilePos(64, 30));
        const int Marshal = 0, Preacher = 1, Tinkerer = 2, Prospector = 3, Outlaw = 4;

        // A calm Badlands match with a team of five: no waves, every unit still, the enemy heroes gone, and of ours only
        // the named slots left. The kept heroes stand at Spot and do no damage of their own.
        static Match Calm(params int[] keep) { return CalmBoth(keep, new int[0]); }

        // The same with these heroes of the enemy team kept too (harmless, standing at Spot).
        static Match CalmBoth(int[] keep, int[] theirs, System.Action<GameDefs> tweak = null)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            foreach (var u in defs.units) u.speed = 0;
            foreach (var h in defs.heroes) h.unit.speed = 0;
            if (tweak != null) tweak(defs);
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            Strip(m, 1, theirs);
            Strip(m, 0, keep);
            foreach (int slot in keep) { var u = Hero(m, 0, slot); u.Pos = Spot; u.Damage = 0; }
            foreach (int slot in theirs) { var u = Hero(m, 1, slot); u.Pos = Spot; u.Damage = 0; }
            return m;
        }

        static void Strip(Match m, int owner, int[] keep)
        {
            for (int slot = 0; slot < 5; slot++)
            {
                if (System.Array.IndexOf(keep, slot) >= 0) continue;
                var h = Teams.At(m.State, owner, slot);
                var unit = HeroSystem.HeroUnit(m.State, h);
                if (unit != null) m.State.Units.Remove(unit);
                h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000000000;
            }
        }

        static Unit Hero(Match m, int owner, int slot) { return HeroSystem.HeroUnit(m.State, Teams.At(m.State, owner, slot)); }
        static TeamHero Plan(Match m, int slot) { return TeamSystem.Of(m.State, Teams.At(m.State, 0, slot)); }

        // A harmless enemy deputy with lots of hp, dx and dy milli-tiles from Spot.
        static Unit Dummy(Match m, int dx, int dy = 0, int owner = 1)
        {
            var u = TestWorld.SpawnUnit(m, owner, "deputy", new TilePos(64, 30));
            u.Pos = new Vec2i(Spot.X + dx, Spot.Y + dy);
            u.Damage = 0;
            u.Hp = u.MaxHp = 2000;
            u.Lane = 2;
            return u;
        }

        static int Lost(Unit u, int before) { return before - u.Hp; }

        [Test]
        public void FanTheHammerHitsTheThreeNearest()
        {
            var m = Calm(Marshal);
            var a = Dummy(m, 1000); var b = Dummy(m, 2000); var c = Dummy(m, 3000); var far = Dummy(m, 3500);
            TestWorld.Run(m, 1);
            Assert.AreEqual(45, Lost(a, 2000)); Assert.AreEqual(45, Lost(b, 2000)); Assert.AreEqual(45, Lost(c, 2000));
            Assert.AreEqual(0, Lost(far, 2000));
            Assert.AreEqual(80, Plan(m, Marshal).AbilityCooldown);
            TestWorld.Run(m, 79);
            Assert.AreEqual(45, Lost(a, 2000), "not yet fired again 79 ticks after");
            TestWorld.Run(m, 1);
            Assert.AreEqual(90, Lost(a, 2000), "fires on the 80th tick after");
        }

        [Test]
        public void FanTheHammerGrowsWithLawmen()
        {
            var m = Calm(Marshal);
            foreach (int dx in new[] { 2000, -2000 })
            {
                var deputy = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(64, 30));
                deputy.Pos = new Vec2i(Spot.X + dx, Spot.Y + 2000);
                deputy.Damage = 0; deputy.Lane = 2;
            }
            var a = Dummy(m, 1000); var b = Dummy(m, 2000); var c = Dummy(m, 3000);
            TestWorld.Run(m, 1);
            Assert.AreEqual(54, Lost(a, 2000)); Assert.AreEqual(54, Lost(b, 2000)); Assert.AreEqual(54, Lost(c, 2000));
        }

        [Test]
        public void HymnHealsHurtAlliesInItsRadius()
        {
            var m = Calm(Preacher, Marshal);
            var marshal = Hero(m, 0, Marshal);
            marshal.Damage = 0;
            marshal.Pos = new Vec2i(Spot.X + 3000, Spot.Y);
            marshal.Hp = 400;
            var far = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(64, 30));
            far.Pos = new Vec2i(Spot.X + 6000, Spot.Y);
            far.Damage = 0; far.Hp = far.MaxHp / 2;
            int farHp = far.Hp;
            TestWorld.Run(m, 1);
            Assert.AreEqual(490, marshal.Hp);
            Assert.AreEqual(farHp, far.Hp);
            Assert.AreEqual(120, Plan(m, Preacher).AbilityCooldown);

            var calm = Calm(Preacher, Marshal);
            Hero(calm, 0, Marshal).Pos = new Vec2i(Spot.X + 3000, Spot.Y);
            TestWorld.Run(calm, 1);
            Assert.AreEqual(0, Plan(calm, Preacher).AbilityCooldown, "everyone is whole, so nothing is cast");
            var hurt = Hero(calm, 0, Marshal);
            hurt.Hp = hurt.MaxHp * 75 / 100;
            TestWorld.Run(calm, 1);
            Assert.AreEqual(0, Plan(calm, Preacher).AbilityCooldown, "75% is not below 75%");
        }

        [Test]
        public void ChainLightningJumpsAndGrowsWithSparkers()
        {
            var m = Calm(Tinkerer);
            var row = new Unit[5];
            for (int i = 0; i < 5; i++) row[i] = Dummy(m, 3000 + 2000 * i);
            TestWorld.Run(m, 1);
            for (int i = 0; i < 3; i++) Assert.AreEqual(60, Lost(row[i], 2000), "link " + i);
            for (int i = 3; i < 5; i++) Assert.AreEqual(0, Lost(row[i], 2000), "link " + i);

            var m2 = Calm(Tinkerer);
            for (int k = 0; k < 2; k++)
            {
                var sparker = TestWorld.SpawnUnit(m2, 0, "sparker", new TilePos(64, 30));
                sparker.Pos = new Vec2i(Spot.X - 2000, Spot.Y + 1000 * k);
                sparker.Damage = 0; sparker.Lane = 1;
            }
            var row2 = new Unit[5];
            for (int i = 0; i < 5; i++) row2[i] = Dummy(m2, 3000 + 2000 * i);
            TestWorld.Run(m2, 1);
            for (int i = 0; i < 5; i++) Assert.AreEqual(60, Lost(row2[i], 2000), "link " + i);
        }

        [Test]
        public void DynamiteStunsTheCrowd()
        {
            var m = Calm(Prospector);
            var crowd = new[] { Dummy(m, 4000, 0), Dummy(m, 4000, 1000), Dummy(m, 4500, 500) };
            var lone = Dummy(m, -3000, 0);
            TestWorld.Run(m, 1);
            foreach (var u in crowd) { Assert.AreEqual(40, Lost(u, 2000)); Assert.AreEqual(20, u.StunTicks); }
            Assert.AreEqual(0, Lost(lone, 2000));
            Assert.AreEqual(0, lone.StunTicks);
        }

        [Test]
        public void AStunnedWalkerStandsStillForTwentyTicks()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            foreach (var h in defs.heroes) h.unit.speed = 0;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            Strip(m, 1, new int[0]);
            Strip(m, 0, new[] { Prospector });
            var hero = Hero(m, 0, Prospector);
            hero.Pos = Spot; hero.Damage = 0;
            var walker = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(64, 30));
            walker.Pos = new Vec2i(Spot.X + 4000, Spot.Y);
            walker.Damage = 0; walker.Hp = walker.MaxHp = 5000; walker.Lane = 2;
            var start = walker.Pos;
            for (int tick = 1; tick <= 20; tick++)
            {
                TestWorld.Run(m, 1);
                Assert.AreEqual(start, walker.Pos, "stunned on tick " + tick);
            }
            TestWorld.Run(m, 1);
            Assert.AreNotEqual(start, walker.Pos, "walks again on the 21st");
        }

        [Test]
        public void AStunnedUnitDoesNotAttack()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            foreach (var u in defs.units) u.speed = 0;
            foreach (var h in defs.heroes) h.unit.speed = 0;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            Strip(m, 1, new int[0]);
            Strip(m, 0, new[] { Prospector });
            var hero = Hero(m, 0, Prospector);
            hero.Pos = Spot; hero.Damage = 0; hero.MaxHp = hero.Hp = 100000;
            var shooter = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(64, 30));
            shooter.Pos = new Vec2i(Spot.X + 1000, Spot.Y);
            shooter.Damage = 50; shooter.Hp = shooter.MaxHp = 5000; shooter.Lane = 2;
            for (int tick = 1; tick <= 20; tick++)
            {
                TestWorld.Run(m, 1);
                Assert.AreEqual(100000, hero.Hp, "no hit while stunned, tick " + tick);
            }
            TestWorld.Run(m, 1);
            Assert.Less(hero.Hp, 100000, "it shoots again on the 21st");
        }

        [Test]
        public void AmbushWaitsForQuiet()
        {
            var m = CalmBoth(new[] { Outlaw }, new[] { Preacher });
            var foe = Hero(m, 1, Preacher);
            foe.Pos = new Vec2i(Spot.X + 1500, Spot.Y);
            var creep = Dummy(m, 1000);
            creep.Hp = creep.MaxHp = 100;
            int hp = foe.Hp;
            Assert.AreEqual(850, hp);
            Plan(m, Outlaw).QuietTicks = 30;
            TestWorld.Run(m, 1);
            Assert.AreEqual(200, hp - foe.Hp, 10, "the hero, not the weaker creep");
            Assert.AreEqual(100, creep.Hp);
            Assert.AreEqual(120, Plan(m, Outlaw).AbilityCooldown);

            // Hit: the quiet starts over. Ready again, it still waits 30 ticks.
            Plan(m, Outlaw).QuietTicks = 0;
            Plan(m, Outlaw).AbilityCooldown = 0;
            int before = foe.Hp;
            TestWorld.Run(m, 29);
            Assert.AreEqual(0, Plan(m, Outlaw).AbilityCooldown, "still waiting after 29 ticks");
            Assert.AreEqual(before, foe.Hp, 10, "regeneration only");
            TestWorld.Run(m, 1);
            Assert.AreEqual(120, Plan(m, Outlaw).AbilityCooldown, "fires on the 30th");
            Assert.AreEqual(200, before - foe.Hp, 10);
        }

        [Test]
        public void NoAbilityWhenItCannot()
        {
            var m = Calm(Marshal);
            Dummy(m, 1000);
            var hero = Hero(m, 0, Marshal);
            hero.Hp = 1;
            TestWorld.Run(m, 3);
            Assert.AreEqual(HeroMode.Retreat, Teams.At(m.State, 0, Marshal).Mode);
            Assert.AreEqual(0, Plan(m, Marshal).AbilityCooldown, "retreating");

            var stunned = Calm(Marshal);
            Dummy(stunned, 1000);
            Hero(stunned, 0, Marshal).StunTicks = 5;
            TestWorld.Run(stunned, 4);
            Assert.AreEqual(0, Plan(stunned, Marshal).AbilityCooldown, "stunned");
            TestWorld.Run(stunned, 1);
            Assert.AreEqual(80, Plan(stunned, Marshal).AbilityCooldown, "fires once the stun is over");

            Assert.IsFalse(Abilities.CanFireIn(HeroMode.Recall));
            Assert.IsFalse(Abilities.CanFireIn(HeroMode.Retreat));
            Assert.IsFalse(Abilities.CanFireIn(HeroMode.Dead));
            Assert.IsTrue(Abilities.CanFireIn(HeroMode.Heal));
        }

        [Test]
        public void AbilitiesLandTogether()
        {
            var m = CalmBoth(new[] { Marshal }, new[] { Marshal }, d => { for (int i = 0; i < 3; i++) d.rules.heroRetreatPercent[i] = 0; });
            var mine = Hero(m, 0, Marshal);
            var theirs = Hero(m, 1, Marshal);
            theirs.Pos = new Vec2i(Spot.X + 2000, Spot.Y);
            mine.Hp = theirs.Hp = 40;
            TestWorld.Run(m, 1);
            Assert.AreEqual(HeroMode.Dead, Teams.At(m.State, 0, Marshal).Mode);
            Assert.AreEqual(HeroMode.Dead, Teams.At(m.State, 1, Marshal).Mode);
        }

        [Test]
        public void AbilitiesSkipTheDead()
        {
            var m = Calm(Marshal);
            var dead = Dummy(m, 500);
            dead.Hp = 0;
            var a = Dummy(m, 1000); var b = Dummy(m, 2000); var c = Dummy(m, 3000); var d = Dummy(m, 3500);
            TestWorld.Run(m, 1);
            Assert.AreEqual(45, Lost(a, 2000)); Assert.AreEqual(45, Lost(b, 2000)); Assert.AreEqual(45, Lost(c, 2000));
            Assert.AreEqual(0, Lost(d, 2000));
        }

        [Test]
        public void NothingHappensOnTheOldLayouts()
        {
            foreach (var layout in new[] { MapLayout.OneLane, MapLayout.ThreeLanes })
            {
                var defs = TestWorld.LoadDefs();
                defs.rules.waveIntervalTicks = 1000000;
                var m = TestWorld.NewMatch(defs, layout, 1);
                var hero = HeroSystem.HeroUnit(m.State, Teams.At(m.State, 0, 0));
                hero.Pos = Spot; hero.Damage = 0;
                var foe = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(65, 30));
                foe.Damage = 0; foe.Hp = foe.MaxHp = 2000;
                TestWorld.Run(m, 1);
                Assert.AreEqual(0, Plan(m, 0).AbilityCooldown, layout.ToString());
                Assert.AreEqual(0, foe.StunTicks, layout.ToString());
            }
        }

        [Test]
        public void AnAbilityOnAHeroUnderItsTowerMarks()
        {
            var m = CalmBoth(new[] { Marshal }, new[] { Preacher });
            Building tower = null;
            foreach (var b in m.State.Buildings)
                if (b.Owner == 1 && m.Defs.buildings[b.Def].laneTier > 0 && m.Defs.buildings[b.Def].towerDamage > 0 && b.Complete) { tower = b; break; }
            Assert.IsNotNull(tower);
            var at = Geo.TileCenter(tower.Origin);
            var mine = Hero(m, 0, Marshal);
            mine.Pos = new Vec2i(at.X, at.Y + 2000);
            Hero(m, 1, Preacher).Pos = new Vec2i(at.X + 1000, at.Y + 2000);
            TestWorld.Run(m, 1);
            Assert.AreEqual(m.Defs.rules.towerAggroTicks, Teams.At(m.State, 0, Marshal).AggroTicks);
        }
    }
}