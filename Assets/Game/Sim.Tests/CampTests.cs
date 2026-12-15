using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Neutral camps, the Thunderbird and the Outlaw as jungler on Badlands (stream A, camps round).
    public class CampTests
    {
        const int Outlaw = 4;

        // A Badlands five-a-side match with no waves and abilities never ready; of each side only the named slots live.
        static Match Calm(int[] ours, int[] theirs)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            foreach (var h in defs.heroes) h.ability.cooldownTicks = 1000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            foreach (var t in m.State.Team.Heroes) t.AbilityCooldown = 1000000;
            Strip(m, 0, ours);
            Strip(m, 1, theirs);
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

        static List<Unit> Monsters(Match m, int camp)
        {
            var list = new List<Unit>();
            foreach (var u in m.State.Units) if (u.Owner == Camps.Neutral && u.Slot == camp && u.Hp > 0) list.Add(u);
            return list;
        }

        static int CampOfKind(Match m, string kind)
        {
            for (int c = 0; c < m.State.Lane.Camps.Length; c++)
                if (m.Defs.lane.campKinds[m.State.Lane.Camps[c].Kind].id == kind) return c;
            Assert.Fail("no " + kind + " camp"); return -1;
        }

        [Test]
        public void BadlandsHasTwelveCampsAndTheThunderbirdAndTheOldLayoutsNone()
        {
            var m = Calm(new int[0], new int[0]);
            Assert.AreEqual(13, m.State.Lane.Camps.Length);
            foreach (var layout in new[] { MapLayout.OneLane, MapLayout.ThreeLanes })
                Assert.AreEqual(0, TestWorld.NewMatch(1, layout).State.Lane.Camps.Length);
        }

        [Test]
        public void ACampPaysOnceAndRespawnsOnTime()
        {
            var m = Calm(new[] { Outlaw }, new int[0]);
            var kind = m.Defs.lane.campKinds[0];
            TestWorld.Run(m, kind.firstSpawnTicks);
            var monsters = Monsters(m, 0);
            Assert.AreEqual(kind.count, monsters.Count, "the camp came up at its first spawn");

            var h = Teams.At(m.State, 0, Outlaw);
            var hero = Hero(m, 0, Outlaw);
            hero.Pos = monsters[0].Pos;
            int xp = h.Xp, purse = h.Purse;
            foreach (var u in monsters) u.Hp = 0;
            m.Tick();
            Assert.AreEqual(xp + kind.xp, h.Xp, "the clear pays its xp");
            Assert.GreaterOrEqual(h.Purse, purse + kind.purse * 1000);
            Assert.AreEqual(1, m.State.Lane.CampsCleared[0]);
            Assert.IsFalse(m.State.Lane.Camps[0].Up);
            Strip(m, 0, new int[0]);

            TestWorld.Run(m, kind.respawnTicks - 2);
            Assert.AreEqual(xp + kind.xp, h.Xp, "paid once");
            Assert.AreEqual(0, Monsters(m, 0).Count, "not back yet");
            TestWorld.Run(m, 2);
            Assert.AreEqual(kind.count, Monsters(m, 0).Count, "back after respawnTicks");
            Assert.AreEqual(1, m.State.Lane.CampsCleared[0]);
        }

        [Test]
        public void TheThunderbirdComesAtItsTimeAndItsBuffArmsTheSide()
        {
            var m = Calm(new[] { Outlaw }, new int[0]);
            int boss = CampOfKind(m, "thunderbird");
            var kind = m.Defs.lane.campKinds[m.State.Lane.Camps[boss].Kind];
            TestWorld.Run(m, kind.firstSpawnTicks - 1);
            Assert.AreEqual(0, Monsters(m, boss).Count, "not before its minute");
            m.Tick();
            var bird = Monsters(m, boss);
            Assert.AreEqual(1, bird.Count);

            var hero = Hero(m, 0, Outlaw);
            hero.Pos = bird[0].Pos;
            bird[0].Hp = 0;
            m.Tick();
            Assert.AreEqual(1, m.State.Lane.BossKills[0]);
            Assert.IsTrue(Camps.Buffed(m.State, 0));
            Assert.IsFalse(Camps.Buffed(m.State, 1));
            var r = m.Defs.lane;
            Assert.AreEqual(100 * (100 + r.bossBuffDamagePercent) / 100, Camps.BuffDamage(m.State, m.Defs, hero, 100, false));
            Assert.AreEqual(100 * (100 + r.bossBuffDamagePercent + r.bossBuffStructurePercent) / 100,
                Camps.BuffDamage(m.State, m.Defs, hero, 100, true));
            TestWorld.Run(m, r.bossBuffTicks);
            Assert.IsFalse(Camps.Buffed(m.State, 0), "the buff runs out");
            Assert.AreEqual(100, Camps.BuffDamage(m.State, m.Defs, hero, 100, false));
        }

        [Test]
        public void NeutralsAreNoTargetForTowersAndDoNotCountAtSundown()
        {
            var m = Calm(new int[0], new int[0]);
            TestWorld.Run(m, m.Defs.lane.campKinds[0].firstSpawnTicks);
            var coyote = Monsters(m, 0)[0];
            Building tower = null;
            foreach (var b in m.State.Buildings) if (b.Owner == 1 && m.Defs.buildings[b.Def].laneTier == 1) { tower = b; break; }
            coyote.Pos = Geo.TileCenter(new TilePos(tower.Origin.X - 1, tower.Origin.Y));
            int hp = coyote.Hp;
            Assert.AreEqual(-1, CombatSystem.TowerTarget(m.State, m.Defs, tower));
            TestWorld.Run(m, 30);
            Assert.AreEqual(hp, coyote.Hp, "the tower never shot it");

            // At Sundown the untouched, equal towns draw, whatever neutrals stand on the map.
            m.State.Tick = m.Defs.lane.sundownTicks - 1;
            m.Tick();
            Assert.Greater(Monsters(m, 1).Count, 0);
            Assert.AreEqual(Winner.Draw, m.State.Winner);
        }

        [Test]
        public void TheOutlawJunglesWhenTheLanesAreQuietAndLeavesForAFight()
        {
            var m = Calm(new[] { Outlaw }, new int[0]);
            var s = m.State;
            var h = Teams.At(s, 0, Outlaw);
            TestWorld.Run(m, m.Defs.lane.campKinds[0].firstSpawnTicks + 1);
            Assert.AreEqual(HeroMode.Jungle, h.Mode, "quiet lanes: off to a camp");
            int cleared = s.Lane.CampsCleared[0];
            TestWorld.Run(m, 600);
            Assert.Greater(s.Lane.CampsCleared[0], cleared, "it clears camps");

            // Three harmless enemy creeps at player 0's outer tower of lane 0 (16,82): the lane needs help.
            for (int i = 0; i < 3; i++)
            {
                var e = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(64, 64));
                e.Pos = new Vec2i(26000, 83000 + i * 500); e.Damage = 0; e.Lane = 0;
                m.Defs.units[e.Def].speed = 0;
            }
            var hero = Hero(m, 0, Outlaw);
            hero.Hp = hero.MaxHp;
            hero.Pos = Geo.TileCenter(new TilePos(30, 60));
            var t = TeamSystem.Of(s, h);
            t.RecallTicks = 0; t.RecallArrive = false;
            t.ModeTicks = m.Defs.team.modeDwellTicks; // past the calm-mode dwell, whatever the jungle run's timing
            m.Tick();
            Assert.AreEqual(HeroMode.Rotate, h.Mode, "a fight beats the jungle");
        }

        [Test]
        public void TwoBadlandsRunsWithCampsGiveTheSameChecksum()
        {
            ulong a = Play(out int campsA), b = Play(out int campsB);
            Assert.AreEqual(a, b);
            Assert.AreEqual(campsA, campsB);
            Assert.Greater(campsA, 0);
        }

        static ulong Play(out int camps)
        {
            var m = TestWorld.NewMatch(3, MapLayout.Badlands, 5);
            var bots = new[] { new BotController(0, 3), new BotController(1, 4) };
            var buffer = new List<Command>();
            for (int tick = 0; tick < 8400 && m.State.Winner == Winner.None; tick++)
            {
                if (tick % 10 == 0)
                    foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
            }
            camps = m.State.Lane.CampsCleared[0] + m.State.Lane.CampsCleared[1];
            return m.Checksum();
        }
    }
}
