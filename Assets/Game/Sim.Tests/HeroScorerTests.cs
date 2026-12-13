using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The hero scorer and lane walking (stream B, task 4). They run only on maps with lanes (Badlands); the old layouts
    // keep the old hero AI, which HeroAiTests pins.
    public class HeroScorerTests
    {
        const int Marshal = 0, Preacher = 1, Tinkerer = 2, Prospector = 3, Outlaw = 4;

        // A calm Badlands match with a team of five: no waves, abilities never ready, the enemy heroes gone unless named,
        // and of ours only the named slots left (all, when keep is null).
        static Match Calm(int[] keep, int[] theirs = null, System.Action<GameDefs> tweak = null, bool waves = false)
        {
            var defs = TestWorld.LoadDefs();
            if (!waves) defs.rules.waveIntervalTicks = 1000000;
            foreach (var h in defs.heroes) h.ability.cooldownTicks = 1000000;
            if (tweak != null) tweak(defs);
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            foreach (var t in m.State.Team.Heroes) t.AbilityCooldown = 1000000;
            Strip(m, 1, theirs ?? new int[0]);
            if (keep != null) Strip(m, 0, keep);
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
        static HeroState State(Match m, int slot) { return Teams.At(m.State, 0, slot); }
        static TeamHero Plan(Match m, int slot) { return TeamSystem.Of(m.State, State(m, slot)); }

        static Unit Deputy(Match m, int owner, Vec2i at, int lane, bool frozen = true)
        {
            var u = TestWorld.SpawnUnit(m, owner, "deputy", new TilePos(64, 64));
            u.Pos = at; u.Damage = 0; u.Lane = lane;
            if (frozen) m.Defs.units[u.Def].speed = 0;
            return u;
        }

        static Building Tower(Match m, int owner, int lane, int tier)
        {
            foreach (var b in m.State.Buildings)
                if (b.Owner == owner && b.Lane == lane && m.Defs.buildings[b.Def].laneTier == tier) return b;
            Assert.Fail("no tower"); return null;
        }

        static bool InRange(Match m, Building tower, Vec2i p)
        {
            var def = m.Defs.buildings[tower.Def];
            long r = def.towerRange;
            int x0 = tower.Origin.X * Geo.Tile, y0 = tower.Origin.Y * Geo.Tile;
            var near = new Vec2i(System.Math.Clamp(p.X, x0, x0 + def.width * Geo.Tile), System.Math.Clamp(p.Y, y0, y0 + def.height * Geo.Tile));
            return Geo.DistSq(near, p) <= r * r;
        }

        // Player 1's outer tower of lane 0 stands at (44,110) beside the north trail, which runs along y = 115.5.
        static readonly Vec2i EightBefore = new Vec2i(36000, 115500);

        [Test]
        public void HeroesWalkTheirOwnLanes()
        {
            var m = Calm(null, null, d => { });
            foreach (var h in m.State.Heroes) h.Stance = HeroStance.Bold;
            TestWorld.Run(m, 300);
            var hall = Defence.HallCentre(m.State, m.Defs, 0);
            long minFromHall = 40L * Geo.Tile;
            var p = Hero(m, 0, Prospector).Pos;   // lane 0: up x = 12.5
            Assert.LessOrEqual(System.Math.Abs(p.X - 12500), 4000, "Prospector on the north trail: " + p.X + "," + p.Y);
            var t = Hero(m, 0, Tinkerer).Pos;     // lane 1: the diagonal x = y
            Assert.LessOrEqual(System.Math.Abs(t.X - t.Y), 4000 * 1414 / 1000, "Tinkerer on the main street: " + t.X + "," + t.Y);
            var k = Hero(m, 0, Marshal).Pos;      // lane 2: along y = 12.5
            Assert.LessOrEqual(System.Math.Abs(k.Y - 12500), 4000, "Marshal on the south trail: " + k.X + "," + k.Y);
            foreach (var q in new[] { p, t, k })
                Assert.Greater(Geo.DistSq(q, hall), minFromHall * minFromHall, "far from home: " + q.X + "," + q.Y);
        }

        [Test]
        public void SteadyHeroDoesNotWalkIntoAnUnguardedTower()
        {
            var m = Calm(new[] { Prospector });
            m.Defs.team.diveHeroes = 0; // direct test write: no group dive, so a lone healthy hero is blocked
            var hero = Hero(m, 0, Prospector);
            hero.Pos = EightBefore;
            var tower = Tower(m, 1, 0, 1);
            bool grouped = false;
            for (int tick = 0; tick < 200; tick++)
            {
                var before = hero.Pos;
                m.Tick();
                Assert.IsFalse(InRange(m, tower, hero.Pos), "never under the unguarded tower (tick " + tick + ")");
                if (State(m, Prospector).Mode == HeroMode.Group) grouped = true;
                if (grouped)
                {
                    Assert.AreEqual(HeroMode.Group, State(m, Prospector).Mode, "once blocked it stays grouped");
                    // Integration pass: it waits near the front for its wave instead of walking home.
                    Assert.AreEqual(before.X, hero.Pos.X, "and holds where it stands");
                    Assert.AreEqual(before.Y, hero.Pos.Y);
                }
                if (tick == 10) Assert.IsTrue(grouped, "it is blocked within a few steps");
            }

            var bold = Calm(new[] { Prospector });
            var bh = Hero(bold, 0, Prospector);
            bh.Pos = EightBefore;
            State(bold, Prospector).Stance = HeroStance.Bold;
            bool reached = false;
            for (int tick = 0; tick < 100 && !reached; tick++) { bold.Tick(); reached = InRange(bold, Tower(bold, 1, 0, 1), bh.Pos); }
            Assert.IsTrue(reached, "a Bold hero walks in");
        }

        [Test]
        public void SteadyHeroFollowsItsCreepUnderTheTower()
        {
            var m = Calm(new[] { Prospector });
            var hero = Hero(m, 0, Prospector);
            hero.Pos = EightBefore;
            var tower = Tower(m, 1, 0, 1);
            var creep = Deputy(m, 0, new Vec2i(42000, 115500), 0);
            creep.Hp = creep.MaxHp = 1000000;
            bool reached = false;
            for (int tick = 0; tick < 100 && !reached; tick++)
            {
                m.Tick();
                reached = InRange(m, tower, hero.Pos);
            }
            Assert.IsTrue(reached, "with its creep under the tower it walks in");
            var mode = State(m, Prospector).Mode;
            Assert.IsTrue(mode == HeroMode.Lane || mode == HeroMode.Fight, "mode " + mode);
        }

        [Test]
        public void HeroAtHomeFightsBack()
        {
            foreach (int off in new[] { 3000, 6000 })
            {
                var m = Calm(new[] { Marshal }, null, d => { foreach (var h in d.heroes) h.unit.speed = 0; });
                var h0 = State(m, Marshal);
                var hero = Hero(m, 0, Marshal);
                h0.Stance = HeroStance.Steady;
                hero.Hp = hero.MaxHp * 20 / 100;
                h0.Mode = HeroMode.Retreat;
                m.Tick();
                Assert.AreEqual(HeroMode.Heal, h0.Mode, "on its plaza a hurt hero heals");
                var start = hero.Pos;
                var enemy = Deputy(m, 1, new Vec2i(hero.Pos.X + off, hero.Pos.Y), 0);
                int hp = enemy.Hp;
                bool targeted = false;
                for (int tick = 0; tick < 20; tick++) { m.Tick(); targeted |= hero.TargetEntityId == enemy.Id; }
                Assert.AreEqual(HeroMode.Heal, h0.Mode);
                if (off == 3000)
                {
                    Assert.IsTrue(targeted, "it shoots the enemy in range");
                    Assert.Less(enemy.Hp, hp);
                }
                else Assert.IsFalse(targeted, "but does not go after one out of range");
                Assert.Less(Geo.DistSq(hero.Pos, start), 500L * 500, "it stands on its plaza");
            }
        }

        [Test]
        public void PlazaHealsFastAndPausesWhenHit()
        {
            foreach (bool hit in new[] { false, true })
            {
                var m = Calm(new[] { Marshal }, null, d => { foreach (var h in d.heroes) h.unit.speed = 0; });
                var h0 = State(m, Marshal);
                var hero = Hero(m, 0, Marshal);
                Assert.AreEqual(900, hero.MaxHp);
                h0.Stance = HeroStance.Steady;
                h0.Mode = HeroMode.Heal;
                hero.Hp = 300;
                Plan(m, Marshal).LastHp = hit ? 310 : 300;
                TestWorld.Run(m, 100);
                Assert.AreEqual(HeroMode.Heal, h0.Mode);
                // Zone regeneration 60%/min (90 in 100 ticks) plus the plaza's 180%/min (270), or 189 after a 30-tick pause.
                Assert.AreEqual(hit ? 579 : 660, hero.Hp, 2);
            }
        }

        [Test]
        public void HealEndsAtReady()
        {
            var m = Calm(new[] { Marshal }, null, d => { foreach (var h in d.heroes) h.unit.speed = 0; });
            var h0 = State(m, Marshal);
            var hero = Hero(m, 0, Marshal);
            h0.Mode = HeroMode.Heal;
            hero.Hp = hero.MaxHp * 89 / 100;
            HeroAi.Decide(m.State, m.Defs, h0);
            Assert.AreEqual(HeroMode.Heal, h0.Mode);
            hero.Hp = hero.MaxHp * 90 / 100;
            HeroAi.Decide(m.State, m.Defs, h0);
            Assert.AreEqual(HeroMode.Lane, h0.Mode);
            Assert.AreEqual(Targets.EnemyTown(m.State), h0.Goal);
        }

        [Test]
        public void RoamerJoinsTheFightThatNeedsIt()
        {
            var m = Calm(new[] { Outlaw, Tinkerer }, new[] { Prospector, Marshal },
                d => { foreach (var h in d.heroes) if (h.id != "outlaw") h.unit.speed = 0; });
            var s = m.State;
            Hero(m, 0, Outlaw).Pos = new Vec2i(64000, 64000);
            // Player 0's outer tower of lane 0 stands at (16,82); two harmless enemy heroes 8 tiles east of it.
            foreach (int slot in new[] { Prospector, Marshal })
            {
                Teams.At(s, 1, slot).Lane = 0;
                var e = Hero(m, 1, slot);
                e.Damage = 0;
                e.Pos = new Vec2i(26000, 83000 + slot * 500);
            }
            m.Tick();
            Assert.AreEqual(6, TeamSystem.LaneNeed(s, 0, 0));
            Assert.AreEqual(HeroMode.Rotate, State(m, Outlaw).Mode);
            Assert.AreEqual(0, State(m, Outlaw).Lane);
            TestWorld.Run(m, 299);
            Assert.Less(Geo.DistSq(Hero(m, 0, Outlaw).Pos, Hero(m, 1, Prospector).Pos), 6000L * 6000, "it got there");

            // One enemy creep there instead: need 1, so the Outlaw groups with its nearest team-mate and takes its lane.
            var m2 = Calm(new[] { Outlaw, Tinkerer }, null, d => { foreach (var h in d.heroes) if (h.id != "outlaw") h.unit.speed = 0; });
            Hero(m2, 0, Outlaw).Pos = new Vec2i(64000, 64000);
            Deputy(m2, 1, new Vec2i(26000, 83000), 0);
            m2.Tick();
            Assert.AreEqual(1, TeamSystem.LaneNeed(m2.State, 0, 0));
            Assert.AreEqual(HeroMode.Group, State(m2, Outlaw).Mode);
            Assert.AreEqual(State(m2, Tinkerer).Lane, State(m2, Outlaw).Lane);
        }

        [Test]
        public void HurtHeroRecallsWhenSafeAndHealsAtHome()
        {
            var m = Calm(new[] { Marshal });
            var h0 = State(m, Marshal);
            var hero = Hero(m, 0, Marshal);
            h0.Stance = HeroStance.Steady;
            hero.Pos = new Vec2i(64000, 64000);
            hero.Hp = hero.MaxHp * 30 / 100;
            Plan(m, Marshal).LastHp = hero.Hp; // hurt earlier, quiet since
            m.Tick();
            Assert.AreEqual(HeroMode.Recall, h0.Mode);
            var start = hero.Pos;
            TestWorld.Run(m, 38);
            Assert.AreEqual(start, hero.Pos, "it stands while channelling");
            TestWorld.Run(m, 2);
            Assert.IsTrue(HeroRoute.OnPlaza(m.State, m.Defs, 0, hero.Pos), "home after the channel");
            m.Tick();
            Assert.AreEqual(HeroMode.Heal, h0.Mode);
        }

        [Test]
        public void ScorerCopesWithNoEnemyStructure()
        {
            var m = Calm(null);
            int hallDef = TestWorld.Def(m, Placement.TownHallId);
            foreach (var b in m.State.Buildings)
                if (b.Owner == 1 && (b.Def == hallDef || m.Defs.buildings[b.Def].laneTier > 0)) b.Hp = 0;
            Assert.IsNull(Lanes.NextEnemyStructure(m.State, m.Defs, 0, 0));
            for (int slot = 0; slot < 5; slot++) Assert.DoesNotThrow(() => HeroAi.Decide(m.State, m.Defs, State(m, slot)));
        }

        [Test]
        public void TeamsOfFiveRunWithBots()
        {
            foreach (var layout in new[] { MapLayout.ThreeLanes, MapLayout.Badlands })
            {
                var m = TestWorld.NewMatch(1, layout, 5);
                var bots = new[] { new BotController(0, 1), new BotController(1, 2) };
                var buffer = new List<Command>();
                for (int tick = 0; tick < 1500 && m.State.Winner == Winner.None; tick++)
                {
                    if (tick % 10 == 0)
                        foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                    m.Tick();
                    if (layout != MapLayout.ThreeLanes) continue;
                    foreach (var h in m.State.Heroes) Assert.AreNotEqual(HeroMode.Rotate, h.Mode);
                    for (int lane = 0; lane < 3; lane++) Assert.AreEqual(0, TeamSystem.LaneNeed(m.State, 0, lane));
                }
                foreach (var h in m.State.Heroes)
                    TestContext.WriteLine(layout + " p" + h.Owner + " slot " + h.Slot + " lane " + h.Lane + " " + h.Mode + " xp " + h.Xp
                        + " dealt " + TeamSystem.Of(m.State, h).Dealt);
            }
        }
    }
}
