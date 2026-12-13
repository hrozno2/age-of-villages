using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Bonds: a hero makes the creeps of its bonded kind in its lane stronger (stream B, task 2).
    public class BondTests
    {
        static readonly Vec2i Spot = Geo.TileCenter(new TilePos(64, 30));

        // A calm Badlands match with a team of five where every creep and hero stands still.
        static Match Calm(MapLayout layout = MapLayout.Badlands, int team = 5)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            foreach (var u in defs.units) u.speed = 0;
            foreach (var h in defs.heroes) h.unit.speed = 0;
            var m = TestWorld.NewMatch(defs, layout, team);
            // These tests are about bonds, not abilities: every ability is held on a cooldown that outlasts them.
            foreach (var t in m.State.Team.Heroes) t.AbilityCooldown = 1000000000;
            return m;
        }

        static void RemoveHeroesOf(Match m, int owner)
        {
            m.State.Units.RemoveAll(u => u.IsHero && u.Owner == owner);
            foreach (var h in m.State.Heroes)
                if (h.Owner == owner) { h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000000000; }
        }

        // Player 0's hero in this slot, placed at Spot, harmless unless the test says otherwise.
        static Unit Place(Match m, int slot, int damage = 0)
        {
            var h = Teams.At(m.State, 0, slot);
            var u = HeroSystem.HeroUnit(m.State, h);
            u.Pos = Spot;
            u.Damage = damage;
            return u;
        }

        static Unit Creep(Match m, int owner, string id, int dx, int lane, int damage = -1)
        {
            var u = TestWorld.SpawnUnit(m, owner, id, new TilePos(64 + dx, 30));
            u.Lane = lane;
            if (damage >= 0) u.Damage = damage;
            return u;
        }

        static Unit Target(Match m, int dx)
        {
            var t = Creep(m, 1, "deputy", dx, 2, 0);
            t.Hp = t.MaxHp = 100000;
            return t;
        }

        static int Lost(Match m, Unit target, int ticks = 1)
        {
            int before = target.Hp;
            TestWorld.Run(m, ticks);
            return before - target.Hp;
        }

        [Test]
        public void BondsFollowTheDesignTable()
        {
            var m = Calm();
            var d = m.Defs;
            HeroDef Hero(string id) => d.heroes.Find(h => h.id == id);
            Unit Of(string id, int slot = -1)
            {
                var u = TestWorld.SpawnUnit(m, 0, id, new TilePos(10, 10));
                u.Slot = slot;
                return u;
            }

            Assert.IsTrue(Bonds.IsBonded(d, Hero("marshal"), Of("deputy")));
            Assert.IsTrue(Bonds.IsBonded(d, Hero("marshal"), Of("gunslinger")));
            Assert.IsTrue(Bonds.IsBonded(d, Hero("preacher"), Of("deputy", 2)));
            Assert.IsTrue(Bonds.IsBonded(d, Hero("tinkerer"), Of("sparker")));
            Assert.IsTrue(Bonds.IsBonded(d, Hero("prospector"), Of("gunslinger")));
            Assert.IsTrue(Bonds.IsBonded(d, Hero("prospector"), Of("sparker")));
            Assert.IsTrue(Bonds.IsBonded(d, Hero("outlaw"), Of("rider")));

            Assert.IsFalse(Bonds.IsBonded(d, Hero("marshal"), Of("rider")));
            Assert.IsFalse(Bonds.IsBonded(d, Hero("preacher"), Of("deputy", 8)));
            Assert.IsFalse(Bonds.IsBonded(d, Hero("preacher"), Of("deputy", -1)));
            Assert.IsFalse(Bonds.IsBonded(d, Hero("prospector"), Of("deputy")));
            var heroUnit = HeroSystem.HeroUnit(m.State, Teams.At(m.State, 0, 0));
            foreach (var h in d.heroes) Assert.IsFalse(Bonds.IsBonded(d, h, heroUnit), h.id);
        }

        [Test]
        public void ABondedCreepNearItsHeroHitsHarder()
        {
            var m = Calm();
            RemoveHeroesOf(m, 1);
            Place(m, 0);
            var deputy = Creep(m, 0, "deputy", 2, 2);
            var target = Target(m, 3);
            Assert.AreEqual(deputy.Damage * 120 / 100, Lost(m, target));
        }

        [Test]
        public void NoBonusFarDeadOrElsewhere()
        {
            for (int variant = 0; variant < 4; variant++)
            {
                var m = Calm();
                RemoveHeroesOf(m, 1);
                var marshal = Place(m, 0);
                var creep = Creep(m, 0, variant == 3 ? "rider" : "deputy", variant == 0 ? 9 : 2, variant == 2 ? 1 : 2);
                if (variant == 0) marshal.Pos = Geo.TileCenter(new TilePos(55, 30));
                if (variant == 1)
                {
                    m.State.Units.Remove(marshal);
                    var h = Teams.At(m.State, 0, 0);
                    h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000000000;
                }
                var target = Target(m, variant == 0 ? 10 : 3);
                Assert.AreEqual(creep.Damage, Lost(m, target), "variant " + variant);
            }
        }

        [Test]
        public void TheBonusReachesTheSplash()
        {
            var m = Calm();
            RemoveHeroesOf(m, 1);
            Place(m, 2);
            var sparker = Creep(m, 0, "sparker", 2, 1);
            var a = Target(m, 4);
            var b = Target(m, 5);
            int before = b.Hp;
            int expected = sparker.Damage * 120 / 100;
            Assert.AreEqual(expected, Lost(m, a));
            Assert.AreEqual(expected, before - b.Hp);
        }

        [Test]
        public void CountNearStopsAtTheCap()
        {
            var m = Calm();
            RemoveHeroesOf(m, 1);
            var marshal = Place(m, 0);
            var h = Teams.At(m.State, 0, 0);
            var d = m.Defs;
            Assert.AreEqual(0, Bonds.CountNear(m.State, d, h, marshal, 4));
            Creep(m, 0, "deputy", 2, 1);
            Assert.AreEqual(0, Bonds.CountNear(m.State, d, h, marshal, 4));
            Creep(m, 0, "deputy", 3, 2);
            Creep(m, 0, "deputy", 4, 2);
            Assert.AreEqual(2, Bonds.CountNear(m.State, d, h, marshal, 4));
            for (int i = 0; i < 4; i++) Creep(m, 0, "deputy", 5 + i, 2);
            Assert.AreEqual(4, Bonds.CountNear(m.State, d, h, marshal, 4));
        }

        [Test]
        public void OldMapsHaveNoBonds()
        {
            var m = Calm(MapLayout.ThreeLanes, 1);
            var marshal = Place(m, 0);
            var deputy = Creep(m, 0, "deputy", 2, 0);
            Assert.AreEqual(0, TeamSystem.AttackBonusPercent(m.State, m.Defs, deputy));
            Assert.AreEqual(0, Bonds.CountNear(m.State, m.Defs, Teams.At(m.State, 0, 0), marshal, 4));
        }

        [Test]
        public void BadlandsBondsTheSamePairing()
        {
            var m = Calm(MapLayout.Badlands, 5);
            var marshal = Place(m, 0);
            var deputy = Creep(m, 0, "deputy", 2, 2);
            Assert.AreEqual(20, TeamSystem.AttackBonusPercent(m.State, m.Defs, deputy));
            deputy.Pos = Geo.TileCenter(new TilePos(73, 30));
            Assert.AreEqual(0, TeamSystem.AttackBonusPercent(m.State, m.Defs, deputy));
            Assert.AreEqual(0, TeamSystem.AttackBonusPercent(m.State, m.Defs, marshal));
        }

        [Test]
        public void HeroHitsAreCounted()
        {
            var m = Calm();
            RemoveHeroesOf(m, 1);
            var marshal = Place(m, 0, 32);
            var target = Target(m, 2);
            Assert.AreEqual(32, Lost(m, target));
            Assert.AreEqual(32, TeamSystem.Of(m.State, Teams.At(m.State, 0, 0)).Dealt);
        }
    }
}
