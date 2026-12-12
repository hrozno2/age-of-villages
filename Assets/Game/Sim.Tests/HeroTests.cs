using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class HeroTests
    {
        static Unit HeroOf(Match m, int player)
        {
            Unit found = null;
            foreach (var u in m.State.Units)
                if (u.IsHero && u.Owner == player) { Assert.IsNull(found, "exactly one hero per town"); found = u; }
            Assert.IsNotNull(found);
            return found;
        }

        [TestCase(MapLayout.ThreeLanes)]
        [TestCase(MapLayout.OneLane)]
        public void EachTownStartsWithItsHero(MapLayout layout)
        {
            var m = TestWorld.NewMatch(1, layout);
            var s = m.State;
            int heroes = 0;
            foreach (var u in s.Units) if (u.IsHero) heroes++;
            Assert.AreEqual(2, heroes);
            for (int p = 0; p < 2; p++)
            {
                var u = HeroOf(m, p);
                Assert.AreEqual(-1, u.Def);
                Assert.AreEqual(-1, u.Slot);
                Assert.AreEqual(900, u.Hp);
                Assert.AreEqual(900, u.MaxHp);
                Assert.AreEqual(32, u.Damage);
                Assert.AreEqual(8, u.CooldownTicks);
                Assert.AreEqual(s.Builders[p].Pos, u.Pos, "on the builder's start tile centre");
                var h = s.Heroes[p];
                Assert.AreEqual(u.Id, h.UnitId);
                Assert.AreEqual(p, h.Owner);
                Assert.AreEqual(1, h.Level);
                Assert.AreEqual(0, h.Xp);
                Assert.AreEqual(0, h.Purse);
                Assert.AreEqual(HeroMode.Lane, h.Mode);
                Assert.AreEqual(HeroStance.Steady, h.Stance);
                Assert.AreEqual(HeroFocus.Push, h.Focus);
                Assert.AreEqual(Targets.EnemyTown(s), h.Goal);
            }
        }

        [Test]
        public void UnitStatsReadsHeroAndCreepDefs()
        {
            var m = TestWorld.NewMatch();
            var s = m.State;
            Assert.AreSame(m.Defs.heroes[0].unit, UnitStats.Of(s, m.Defs, HeroOf(m, 0)));

            var deputy = new Unit { Id = s.NextEntityId++, Owner = 0, Def = DefIndex.Unit(m.Defs, "deputy"), Slot = 0, Hp = 1, MaxHp = 1 };
            s.Units.Add(deputy);
            Assert.AreSame(m.Defs.units[deputy.Def], UnitStats.Of(s, m.Defs, deputy));
        }

        static bool Changed(System.Action<Match> change)
        {
            var m = TestWorld.NewMatch();
            ulong before = m.Checksum();
            change(m);
            return before != m.Checksum();
        }

        [Test]
        public void ChecksumCoversHeroState()
        {
            var changes = new System.Collections.Generic.Dictionary<string, System.Action<Match>>
            {
                { "Level", m => m.State.Heroes[1].Level++ },
                { "Xp", m => m.State.Heroes[1].Xp++ },
                { "Purse", m => m.State.Heroes[1].Purse++ },
                { "PurseRemainder", m => m.State.Heroes[1].PurseRemainder++ },
                { "RespawnTicks", m => m.State.Heroes[1].RespawnTicks++ },
                { "RegenRemainder", m => m.State.Heroes[1].RegenRemainder++ },
                { "SaloonCooldown", m => m.State.Heroes[1].SaloonCooldown++ },
                { "Mode", m => m.State.Heroes[1].Mode = HeroMode.Fight },
                { "Stance", m => m.State.Heroes[1].Stance = HeroStance.Bold },
                { "Focus", m => m.State.Heroes[1].Focus = HeroFocus.Guard },
                { "AggroTicks", m => m.State.Heroes[1].AggroTicks++ },
                { "Goal", m => m.State.Heroes[1].Goal++ },
                { "UnitId", m => m.State.Heroes[1].UnitId++ },
                { "IsHero", m => HeroOf(m, 1).IsHero = false },
            };
            foreach (var kv in changes)
                Assert.IsTrue(Changed(kv.Value), kv.Key + " must change the checksum");
        }
    }
}
