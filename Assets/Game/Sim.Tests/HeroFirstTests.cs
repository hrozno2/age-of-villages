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
    }
}
