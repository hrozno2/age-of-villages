using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Recall to the hall on Badlands (stream B, task 5): where a channel ends and what a death clears.
    public class RecallTests
    {
        static Match Calm()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            foreach (var h in defs.heroes) h.ability.cooldownTicks = 1000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            foreach (var t in m.State.Team.Heroes) t.AbilityCooldown = 1000000;
            for (int slot = 0; slot < 5; slot++) Remove(m, 1, slot);
            return m;
        }

        static void Remove(Match m, int owner, int slot)
        {
            var h = Teams.At(m.State, owner, slot);
            var unit = HeroSystem.HeroUnit(m.State, h);
            if (unit != null) m.State.Units.Remove(unit);
            h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000000000;
        }

        // Puts our hero in this slot hurt and quiet at the given spot, so the scorer recalls it on the next tick.
        static Unit Hurt(Match m, int slot, Vec2i at)
        {
            var h = Teams.At(m.State, 0, slot);
            var u = HeroSystem.HeroUnit(m.State, h);
            h.Stance = HeroStance.Steady;
            u.Pos = at;
            u.Hp = u.MaxHp * 30 / 100;
            TeamSystem.Of(m.State, h).LastHp = u.Hp;
            return u;
        }

        [Test]
        public void TeamMatesArriveOnDifferentTiles()
        {
            var m = Calm();
            Remove(m, 0, 3); Remove(m, 0, 4);
            var units = new[]
            {
                Hurt(m, 0, new Vec2i(64000, 64000)), Hurt(m, 1, new Vec2i(64000, 60000)), Hurt(m, 2, new Vec2i(60000, 64000)),
            };
            m.Tick();
            for (int slot = 0; slot < 3; slot++) Assert.AreEqual(HeroMode.Recall, Teams.At(m.State, 0, slot).Mode, "slot " + slot);
            TestWorld.Run(m, 40);
            for (int i = 0; i < 3; i++)
            {
                var p = units[i].Pos;
                var tile = new TilePos(p.X / Geo.Tile, p.Y / Geo.Tile);
                Assert.IsTrue(HeroRoute.OnPlaza(m.State, m.Defs, 0, p), "slot " + i + " home");
                Assert.AreEqual(0, m.State.Occupancy.BuildingAt(tile), "slot " + i + " not on a building");
                for (int j = 0; j < i; j++)
                {
                    var q = units[j].Pos;
                    Assert.IsFalse(q.X / Geo.Tile == tile.X && q.Y / Geo.Tile == tile.Y, "slots " + j + " and " + i + " share a tile");
                }
            }
        }

        [Test]
        public void DeathClearsThePlan()
        {
            var m = Calm();
            var u = Hurt(m, 0, new Vec2i(64000, 64000));
            var h = Teams.At(m.State, 0, 0);
            var t = TeamSystem.Of(m.State, h);
            m.Tick();
            TestWorld.Run(m, 19);
            Assert.AreEqual(HeroMode.Recall, h.Mode);
            Assert.AreEqual(20, t.RecallTicks);
            u.Hp = 0;
            m.Tick();
            Assert.AreEqual(HeroMode.Dead, h.Mode);
            Assert.AreEqual(0, t.RecallTicks);
            Assert.IsFalse(t.RecallArrive);
            Assert.IsFalse(t.HasWalk);
            Assert.AreEqual(0, t.FollowId);

            // A hero following something: the plan goes with it.
            var g = Teams.At(m.State, 0, 4);
            var gt = TeamSystem.Of(m.State, g);
            TestWorld.Run(m, 5);
            Assert.IsTrue(gt.HasWalk, "the outlaw walks a plan");
            HeroSystem.HeroUnit(m.State, g).Hp = 0;
            m.Tick();
            Assert.IsFalse(gt.HasWalk);
            Assert.AreEqual(0, gt.FollowId);

            h.RespawnTicks = 1;
            m.Tick();
            Assert.IsNotNull(HeroSystem.HeroUnit(m.State, h), "respawned");
            m.Tick();
            Assert.AreNotEqual(HeroMode.Recall, h.Mode);
            Assert.AreNotEqual(HeroMode.Dead, h.Mode);
        }
    }
}
