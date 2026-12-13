using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Watchtower upgrades (stream C, task 2): a one-way swap of a finished watchtower's def for a gatling tower (good
    // against creeps) or a sharpshooter tower (good against heroes, which it shoots first). Bought from tier 2.
    public class TowerUpgradeTests
    {
        // ThreeLanes has no lane towers, so the open ground at (40, 40) is far from anything else that shoots.
        static Match NewMatch(bool heroes = false, bool still = true, int tier = 2)
        {
            var defs = TestWorld.LoadDefs();
            if (still) foreach (var u in defs.units) u.speed = 0;
            var m = TestWorld.NewMatch(defs, MapLayout.ThreeLanes, 1);
            if (!heroes) TestWorld.NoHeroes(m);
            for (int p = 0; p < 2; p++)
            {
                m.State.Players[p].WaveCountdown = 1000000; // direct test write: no waves
                m.State.Tech.Players[p].HallTier = tier; // direct test write
                TestWorld.Give(m, p, 1000, 1000, 1000);
            }
            return m;
        }

        static int Def(Match m, string id) { return TestWorld.Def(m, id); }

        static void AssertUnchanged(Match m, int player, int wood, int gold, string why)
        {
            Assert.AreEqual(wood * 1000, m.State.Players[player].Wood, why + ": wood unchanged");
            Assert.AreEqual(gold * 1000, m.State.Players[player].Gold, why + ": gold unchanged");
        }

        static void Upgrade(Match m, Building b, string into)
        {
            m.Enqueue(new UpgradeTower { Player = b.Owner, BuildingId = b.Id, Into = Def(m, into) });
        }

        [Test]
        public void AWatchtowerBecomesAGatlingTower()
        {
            Building Raise(int hp)
            {
                var m = NewMatch();
                var tower = TestWorld.CompleteBuilding(m, 0, "watchtower", 20, 20);
                tower.Hp = hp; // direct test write
                Assert.AreEqual(TechResult.Ok, TownTech.CheckUpgrade(m.State, m.Defs, 0, tower.Id, Def(m, "gatlingtower")));
                Upgrade(m, tower, "gatlingtower");
                m.Tick();
                AssertUnchanged(m, 0, 920, 850, "80 wood and 150 gold");
                TestWorld.Run(m, 198);
                Assert.AreEqual(Def(m, "watchtower"), tower.Def, "199 ticks: not yet");
                m.Tick();
                Assert.AreEqual(Def(m, "gatlingtower"), tower.Def, "200 ticks: a gatling tower");
                Assert.AreEqual(TechJob.None, TownTech.Entry(m.State, tower.Id).Job);
                Assert.AreEqual(600, TownTech.MaxHp(m.State, m.Defs, tower));
                return tower;
            }
            Assert.AreEqual(600, Raise(500).Hp, "undamaged stays full");
            Assert.AreEqual(500, Raise(400).Hp, "damaged gains the same 100");

            var levelled = NewMatch();
            var two = TestWorld.CompleteBuilding(levelled, 0, "watchtower", 20, 20);
            levelled.State.Tech.Buildings.Add(new BuildingTech { BuildingId = two.Id, Level = 2 }); // direct test write
            Upgrade(levelled, two, "gatlingtower");
            TestWorld.Run(levelled, 200);
            Assert.AreEqual(Def(levelled, "gatlingtower"), two.Def);
            Assert.AreEqual(2, TownTech.Level(levelled.State, two), "the level is kept");
        }

        [Test]
        public void GatlingShredsCreepsAndTicklesHeroes()
        {
            var m = NewMatch(heroes: true);
            var gatling = TestWorld.CompleteBuilding(m, 1, "gatlingtower", 40, 40);
            var deputy = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(44, 40));
            var hero = m.State.Units.Find(u => u.IsHero && u.Owner == 0);
            Assert.IsNotNull(hero);
            Assert.AreEqual(12, TownTech.TowerDamage(m.State, m.Defs, gatling, deputy), "8 x 150%");
            Assert.AreEqual(4, TownTech.TowerDamage(m.State, m.Defs, gatling, hero), "8 x 50%");

            var shot = NewMatch();
            TestWorld.CompleteBuilding(shot, 1, "gatlingtower", 40, 40);
            var target = TestWorld.SpawnUnit(shot, 0, "deputy", new TilePos(44, 40));
            shot.Tick();
            Assert.AreEqual(12, target.MaxHp - target.Hp, "one real shot");
        }

        [Test]
        public void SharpshooterPrefersHeroesAndHitsHard()
        {
            var m = NewMatch(heroes: true);
            var tower = TestWorld.CompleteBuilding(m, 1, "sharpshootertower", 40, 40);
            var creep = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(43, 40));
            var hero = m.State.Units.Find(u => u.IsHero && u.Owner == 0);
            hero.Pos = new Vec2i(41000 + 7500, 40500); // direct test write: 7.5 tiles from the tower's edge
            Assert.AreEqual(m.State.Units.IndexOf(hero), CombatSystem.TowerTarget(m.State, m.Defs, tower), "the farther hero first");
            Assert.AreEqual(90, TownTech.TowerDamage(m.State, m.Defs, tower, hero), "45 x 200%");
            Assert.AreEqual(33, TownTech.TowerDamage(m.State, m.Defs, tower, creep), "45 x 75%");

            // A watchtower in the same spot shoots the nearer creep.
            var plain = TestWorld.CompleteBuilding(m, 1, "watchtower", 40, 36);
            hero.Pos = new Vec2i(42500, 36500);
            creep.Pos = new Vec2i(41800, 36500);
            Assert.AreEqual(m.State.Units.IndexOf(creep), CombatSystem.TowerTarget(m.State, m.Defs, plain));

            var far = NewMatch(heroes: true);
            var sharp = TestWorld.CompleteBuilding(far, 1, "sharpshootertower", 40, 40);
            var h = far.State.Units.Find(u => u.IsHero && u.Owner == 0);
            h.Pos = new Vec2i(41000 + 7500, 40500);
            Assert.AreEqual(far.State.Units.IndexOf(h), CombatSystem.TowerTarget(far.State, far.Defs, sharp));
            int before = h.Hp;
            far.Tick();
            Assert.AreEqual(30, sharp.Cooldown, "it fired");
            Assert.LessOrEqual(h.Hp, before - 90 + 5, "the hero takes the shot");
        }

        [Test]
        public void AnUpgradedTowersBonusMultipliesAfterThePowerPercent()
        {
            // Sharpshooter: 45 damage, +100% against heroes. Powered, the Powered modifier adds 100%, so the shot is
            // 45 x 200 / 100 = 90 and the hero bonus then multiplies it: 90 x 200 / 100 = 180. Adding the two percents
            // instead (45 x 300 / 100) would give 135.
            var m = NewMatch(heroes: true);
            m.State.Players[1].Population = 4; // direct test write: people to staff the generator
            var gen = TestWorld.CompleteBuilding(m, 1, "generator", 36, 40);
            gen.Workers = m.Defs.buildings[gen.Def].workers; // direct test write
            var tower = TestWorld.CompleteBuilding(m, 1, "sharpshootertower", 40, 40);
            var hero = m.State.Units.Find(u => u.IsHero && u.Owner == 0);
            hero.Pos = new Vec2i(41000 + 7500, 40500); // direct test write: 7.5 tiles from the tower's edge, in its 8-tile range
            m.Tick();
            Assert.IsTrue(tower.Powered, "the generator powers the tower");
            Assert.AreEqual(180, TownTech.TowerDamage(m.State, m.Defs, tower, hero));
            var creep = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(43, 40));
            Assert.AreEqual(67, TownTech.TowerDamage(m.State, m.Defs, tower, creep), "45 x 200% x 75%, rounded down at each step");

            var real = NewMatch(heroes: true);
            real.State.Players[1].Population = 4;
            var g = TestWorld.CompleteBuilding(real, 1, "generator", 36, 40);
            g.Workers = real.Defs.buildings[g.Def].workers;
            var t = TestWorld.CompleteBuilding(real, 1, "sharpshootertower", 40, 40);
            var h = real.State.Units.Find(u => u.IsHero && u.Owner == 0);
            h.Pos = new Vec2i(41000 + 7500, 40500);
            real.Tick(); // the generator powers the tower
            Assert.IsTrue(t.Powered);
            int drop = 0;
            for (int i = 0; i < 40 && drop <= 0; i++)
            {
                h.Pos = new Vec2i(41000 + 7500, 40500); // direct test write: the hero stays in range
                int before = h.Hp;
                real.Tick();
                drop = before - h.Hp;
            }
            Assert.AreEqual(180, drop, "the hero takes the multiplied shot");
        }

        [Test]
        public void UpgradeRefusals()
        {
            Match Town(out Building tower, int tier = 2)
            {
                var m = NewMatch(tier: tier);
                tower = TestWorld.CompleteBuilding(m, 0, "watchtower", 20, 20);
                return m;
            }

            void Refused(Match m, int buildingId, int into, TechResult expected, int wood = 1000, int gold = 1000)
            {
                Assert.AreEqual(expected, TownTech.CheckUpgrade(m.State, m.Defs, 0, buildingId, into), expected.ToString());
                m.Enqueue(new UpgradeTower { Player = 0, BuildingId = buildingId, Into = into });
                m.Tick();
                AssertUnchanged(m, 0, wood, gold, expected.ToString());
            }

            var a = Town(out _);
            Refused(a, 9999, Def(a, "gatlingtower"), TechResult.Unknown);

            var b = Town(out _);
            var theirs = TestWorld.CompleteBuilding(b, 1, "watchtower", 60, 60);
            Refused(b, theirs.Id, Def(b, "gatlingtower"), TechResult.NotOwned);

            var c = Town(out var site);
            site.Complete = false; // direct test write: still a site
            site.BuildProgress = 0;
            Refused(c, site.Id, Def(c, "gatlingtower"), TechResult.Unfinished);

            var d = Town(out _);
            var house = TestWorld.CompleteBuilding(d, 0, "house", 24, 24);
            Refused(d, house.Id, Def(d, "gatlingtower"), TechResult.NotATower);
            var gatling = TestWorld.CompleteBuilding(d, 0, "gatlingtower", 28, 28);
            Refused(d, gatling.Id, Def(d, "sharpshootertower"), TechResult.NotATower);

            var e = Town(out var te);
            Refused(e, te.Id, Def(e, "watchtower"), TechResult.NotAnUpgrade);
            Refused(e, te.Id, Def(e, "outertower"), TechResult.NotAnUpgrade);
            Refused(e, te.Id, Def(e, "house"), TechResult.NotAnUpgrade);
            Refused(e, te.Id, -1, TechResult.NotAnUpgrade);
            Refused(e, te.Id, e.Defs.buildings.Count, TechResult.NotAnUpgrade);

            var f = Town(out var tf, tier: 1);
            Refused(f, tf.Id, Def(f, "gatlingtower"), TechResult.NeedsTier);

            var g = Town(out var tg);
            g.Enqueue(new BuyLevel { Player = 0, BuildingId = tg.Id });
            g.Tick();
            AssertUnchanged(g, 0, 955, 910, "the level is paid");
            Refused(g, tg.Id, Def(g, "gatlingtower"), TechResult.Busy, 955, 910);
            Refused(g, tg.Id, Def(g, "sharpshootertower"), TechResult.Busy, 955, 910);

            var h = Town(out var th);
            TestWorld.Give(h, 0, 1000, 1000, 149);
            Refused(h, th.Id, Def(h, "gatlingtower"), TechResult.CannotAfford, 1000, 149);
            TestWorld.Give(h, 0, 1000, 79, 1000);
            Refused(h, th.Id, Def(h, "gatlingtower"), TechResult.CannotAfford, 79, 1000);
        }

        [Test]
        public void UpgradeLookups()
        {
            var m = NewMatch();
            var into = new List<int>();
            TownTech.UpgradesOf(m.Defs, Def(m, "watchtower"), into);
            CollectionAssert.AreEqual(new[] { Def(m, "gatlingtower"), Def(m, "sharpshootertower") }, into);
            TownTech.UpgradesOf(m.Defs, Def(m, "house"), into);
            Assert.AreEqual(0, into.Count);
            var price = TownTech.UpgradePrice(m.Defs, Def(m, "sharpshootertower"));
            Assert.AreEqual(80, price.Wood);
            Assert.AreEqual(180, price.Gold);
            Assert.AreEqual(200, price.Ticks);
        }

        [Test]
        public void UpgradeDefsCannotBePlaced()
        {
            var m = NewMatch();
            var at = TestWorld.Spot(m, 0, Terrain.Grass);
            Assert.AreEqual(PlacementResult.UnknownBuilding, Placement.Validate(m.State, m.Defs, 0, Def(m, "gatlingtower"), at));
            Assert.AreEqual(PlacementResult.UnknownBuilding, Placement.Validate(m.State, m.Defs, 0, Def(m, "sharpshootertower"), at));
            Assert.AreEqual(PlacementResult.Ok, Placement.Validate(m.State, m.Defs, 0, Def(m, "watchtower"), at));
        }

        [Test]
        public void UpgradeAndResearchDefsValidate()
        {
            CollectionAssert.IsEmpty(DefIndex.Validate(TestWorld.LoadDefs()), "the shipped defs");

            void OneError(System.Action<GameDefs> tweak, string what)
            {
                var d = TestWorld.LoadDefs();
                tweak(d);
                var errors = DefIndex.Validate(d);
                Assert.AreEqual(1, errors.Count, what + ": " + string.Join("; ", errors));
                StringAssert.StartsWith("tech.", errors[0]);
            }

            BuildingDef Gatling(GameDefs d) { return d.buildings[DefIndex.Building(d, "gatlingtower")]; }
            ResearchDef Weapons(GameDefs d) { return d.tech.research[0]; }

            OneError(d => Gatling(d).upgradeOf = "palace", "an unknown upgradeOf");
            OneError(d => { Gatling(d).width = 2; Gatling(d).height = 2; }, "a 2x2 upgrade of the 1x1 watchtower");
            OneError(d => Gatling(d).towerDamage = 0, "an upgrade that does not shoot");
            OneError(d => Gatling(d).upgradeOf = "sharpshootertower", "an upgrade of an upgrade");
            OneError(d => Weapons(d).building = "palace", "research at an unknown building");
            OneError(d => Weapons(d).requires = "alchemy", "an unknown requires");
            OneError(d => Weapons(d).stat = "Mana", "an unknown stat");
            OneError(d => Weapons(d).unit = "ghost", "an unknown unit");
            OneError(d => Weapons(d).hallTier = 4, "hallTier above the last tier");
            OneError(d => Weapons(d).ticks = -1, "negative ticks");
            OneError(d => Weapons(d).amount = -5, "a negative amount");
            OneError(d => d.tech.research[d.tech.research.Count - 1].id = d.tech.research[0].id, "a duplicate id");
        }
    }
}
