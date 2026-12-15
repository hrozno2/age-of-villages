using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Hero-first round: heroes that play well with no hero command from their player (Badlands).
    public class HeroFirstTests
    {
        static Match Badlands() { return TestWorld.NewMatch(1, MapLayout.Badlands, 5); }

        static Unit Put(Match m, HeroState h, int x, int y)
        {
            var u = HeroSystem.HeroUnit(m.State, h);
            u.Pos = Geo.TileCenter(new TilePos(x, y));
            return u;
        }

        static HeroState Roamer(Match m, int player)
        {
            for (int slot = 0; slot < m.State.TeamSize; slot++)
            {
                var h = Teams.At(m.State, player, slot);
                if (TeamSystem.Of(m.State, h).Roams) return h;
            }
            return null;
        }

        [Test]
        public void TheTwoNearestHeroesDefendByThemselves()
        {
            var m = Badlands();
            var s = m.State;
            // Every hero far out on the lanes, slots 3 and 4 nearest home.
            int[,] at = { { 82, 16 }, { 80, 20 }, { 16, 82 }, { 44, 48 }, { 46, 46 } };
            for (int slot = 0; slot < 5; slot++) Put(m, Teams.At(s, 0, slot), at[slot, 0], at[slot, 1]);
            var raider = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(0, 0));
            raider.Pos = Defence.HallCentre(s, m.Defs, 0);
            m.Tick();
            for (int slot = 0; slot < 5; slot++)
                Assert.AreEqual(slot >= 3, Teams.At(s, 0, slot).Mode == HeroMode.Defend, "slot " + slot);
            Assert.AreEqual(2, m.Defs.team.defendNearest);
        }

        [Test]
        public void ATryhardRoamerLeavesAnEmptyLaneAlone()
        {
            var m = Badlands();
            var s = m.State;
            var roamer = Roamer(m, 0);
            Assume.That(roamer, Is.Not.Null);
            s.Morale.Heroes[roamer.Index].Personality = m.Defs.morale.personalities.FindIndex(p => p.id == "tryhard");
            Put(m, roamer, 40, 40);
            for (int t = 0; t < 40; t++)
            {
                m.Tick();
                Assert.AreNotEqual(HeroMode.Rotate, roamer.Mode, "no lane needs help, so nothing to rotate to (tick " + s.Tick + ")");
            }
        }

        [Test]
        public void AnOutmatchedHeroWithdrawsSooner()
        {
            var m = Badlands();
            var s = m.State;
            var h = Teams.At(s, 0, 0);
            s.Morale.Heroes[h.Index].Personality = m.Defs.morale.personalities.FindIndex(p => p.id == "troll");
            var u = Put(m, h, 64, 64);
            u.Hp = u.MaxHp * 55 / 100;
            m.Tick();
            Assert.AreNotEqual(HeroMode.Retreat, h.Mode, "alone at 55% a Steady hero stays");

            for (int slot = 0; slot < 2; slot++)
            {
                var e = Teams.At(s, 1, slot);
                e.Level = 6;
                Put(m, e, 66, 64 + slot);
            }
            Assert.IsTrue(HeroAi.Outmatched(s, m.Defs, h, u));
            m.Tick();
            Assert.AreEqual(HeroMode.Retreat, h.Mode, "two higher heroes next to it: it pulls out");
        }

        // ---- Pressure: the town under attack ----

        static void Raid(Match m, int heroes)
        {
            var hall = Defence.HallCentre(m.State, m.Defs, 0);
            for (int slot = 0; slot < heroes; slot++)
                HeroSystem.HeroUnit(m.State, Teams.At(m.State, 1, slot)).Pos = new Vec2i(hall.X + 3000, hall.Y + 1000 * slot);
        }

        [Test]
        public void TwoEnemyHeroesAtTheHallAreAnAttackOneCreepIsNot()
        {
            var m = Badlands();
            for (int slot = 0; slot < 5; slot++) Put(m, Teams.At(m.State, 1, slot), 100, 100);
            var creep = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(0, 0));
            creep.Pos = Geo.TileCenter(new TilePos(22, 14));
            Assert.IsFalse(HeroAi.UnderSiege(m.State, m.Defs, 0, out _));
            Raid(m, 2);
            Assert.IsTrue(HeroAi.UnderSiege(m.State, m.Defs, 0, out _));
        }

        [Test]
        public void UnderAttackTheNearestComeHomeAndAPushInTheEnemyHalfGoesOn()
        {
            var m = Badlands();
            var s = m.State;
            int[,] at = { { 30, 30 }, { 40, 40 }, { 90, 90 }, { 16, 82 }, { 90, 20 } };
            for (int slot = 0; slot < 5; slot++) Put(m, Teams.At(s, 0, slot), at[slot, 0], at[slot, 1]);
            Raid(m, 2);
            m.Tick();
            for (int slot = 0; slot < 2; slot++)
            {
                var mode = Teams.At(s, 0, slot).Mode;
                Assert.IsTrue(mode == HeroMode.Defend || mode == HeroMode.Group, "slot " + slot + " comes to the town, was " + mode);
            }
            var deep = Teams.At(s, 0, 2).Mode;
            Assert.IsFalse(deep == HeroMode.Defend || deep == HeroMode.Group || deep == HeroMode.Recall, "the hero in the enemy half keeps on, was " + deep);
            Assert.AreEqual(HeroMode.Recall, Teams.At(s, 0, 3).Mode, "the third nearest, far out, recalls");
            Assert.AreNotEqual(HeroMode.Recall, Teams.At(s, 0, 4).Mode, "two attackers need three defenders, not four");
        }

        [Test]
        public void InTheTownUnderAttackAHeroGoesForTheEnemyHeroThatHasDoneMostDamage()
        {
            var m = Badlands();
            var s = m.State;
            var hall = Defence.HallCentre(s, m.Defs, 0);
            var me = HeroSystem.HeroUnit(s, Teams.At(s, 0, 0));
            me.Pos = hall;
            Raid(m, 2);
            TeamSystem.Of(s, Teams.At(s, 1, 0)).Dealt = 100;
            TeamSystem.Of(s, Teams.At(s, 1, 1)).Dealt = 5000;
            int pick = HeroAi.SiegeTarget(s, m.Defs, me, 6000);
            Assert.AreSame(HeroSystem.HeroUnit(s, Teams.At(s, 1, 1)), s.Units[pick]);
        }
    }
}
