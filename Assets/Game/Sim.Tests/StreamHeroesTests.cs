using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's heroes: a second ability on a crowd of soldiers, and the Sapper's hidden charges.</summary>
    public class StreamHeroesTests
    {
        static Match New(int seed = 1)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5 }, TestWorld.LoadDefs());
        }

        static int nextId = 900000;

        static Unit Soldier(Match m, int owner, Vec2i at)
        {
            var u = new Unit { Id = nextId++, Owner = owner, Def = DefIndex.Unit(m.Defs, "deputy"), Lane = 1, Pos = at, Hp = 5000, MaxHp = 5000, Damage = 1, CooldownTicks = 10 };
            m.State.Units.Add(u);
            return u;
        }

        // Only this hero acts: the others wait, and no soldier but the test's own stands on the field.
        static Unit Alone(Match m, HeroState h, Vec2i at)
        {
            var s = m.State;
            s.Units.RemoveAll(u => !u.IsHero);
            for (int i = 0; i < s.Heroes.Length; i++) { s.HouseRules.AreaWait[i] = 99999; s.HouseRules.TrapWait[i] = 99999; }
            s.HouseRules.AreaWait[h.Index] = 0;
            h.Mode = HeroMode.Lane;
            var hu = HeroSystem.HeroUnit(s, h);
            hu.Pos = at;
            hu.StunTicks = 0;
            foreach (var other in s.Heroes)
            {
                var ou = HeroSystem.HeroUnit(s, other);
                if (ou != null && other != h) ou.Pos = new Vec2i(at.X + 60000 * (other.Index + 1), at.Y);
            }
            return hu;
        }

        static Vec2i Middle(Match m) { return Geo.TileCenter(m.State.Map.Lanes[1].Waypoints[m.State.Map.Lanes[1].Waypoints.Length / 2]); }

        [Test]
        public void EveryHeroHasASecondAbilityInTheCoreGame()
        {
            var m = New();
            for (int i = 0; i < m.Defs.heroes.Count; i++)
            {
                var a = StreamHeroes.AreaOf(m.Defs, i);
                Assert.IsNotNull(a, m.Defs.heroes[i].id);
                Assert.IsFalse(string.IsNullOrEmpty(a.name));
                Assert.Greater(a.damage, 0);
                Assert.Greater(a.radius, 0);
                Assert.Greater(a.cooldownTicks, 0);
            }
            Assert.AreEqual(1, Enumerable.Range(0, m.Defs.heroes.Count).Count(i => StreamHeroes.LaysTraps(m.Defs, i)), "one hero lays charges");
        }

        [Test]
        public void TheAreaAttackHitsEverySoldierInItsCircleAndNoFriend()
        {
            var m = New();
            var s = m.State;
            var h = s.Heroes.First(x => x.Owner == 0);
            var a = StreamHeroes.AreaOf(m.Defs, h.Def);
            var at = Middle(m);
            Alone(m, h, at);
            var centre = new Vec2i(at.X + a.range / 2, at.Y);
            var inside = Enumerable.Range(0, 5).Select(k => Soldier(m, 1, new Vec2i(centre.X + (k - 2) * a.radius / 4, centre.Y + (k % 2) * a.radius / 4))).ToList();
            var outside = Soldier(m, 1, new Vec2i(centre.X, centre.Y + a.radius * 3));
            var friends = new[] { Soldier(m, 0, centre), Soldier(m, 0, new Vec2i(centre.X + 300, centre.Y)) };
            var enemyHero = HeroSystem.HeroUnit(s, s.Heroes.First(x => x.Owner == 1));
            enemyHero.Pos = centre;
            int heroHp = enemyHero.Hp;
            int total = s.HouseRules.Total;
            StreamHeroes.Step(s, m.Defs);
            int hit = StreamStats.Hit(s, m.Defs, HeroSystem.HeroUnit(s, h), inside[0], a.damage + a.perLevel * (h.Level - 1), HitFrom.Ability); // less the deputy's resist
            foreach (var u in inside) Assert.AreEqual(5000 - hit, u.Hp, "every enemy soldier in the circle");
            Assert.AreEqual(5000, outside.Hp, "none outside it");
            foreach (var f in friends) Assert.AreEqual(5000, f.Hp, "no friend");
            Assert.AreEqual(heroHp, enemyHero.Hp, "soldiers only");
            Assert.AreEqual(a.cooldownTicks, s.HouseRules.AreaWait[h.Index], "then it waits");
            Assert.AreEqual(total + 1, s.HouseRules.Total);
            Assert.AreEqual(HouseRuleEventKind.HeroArea, s.HouseRules.Events.Last().Kind, "the view is told");
            StreamHeroes.Step(s, m.Defs);
            foreach (var u in inside) Assert.AreEqual(5000 - hit, u.Hp, "not again before its cooldown");
        }

        [Test]
        public void TheAreaAttackWaitsForACrowd()
        {
            var m = New();
            var s = m.State;
            var h = s.Heroes.First(x => x.Owner == 0);
            var a = StreamHeroes.AreaOf(m.Defs, h.Def);
            var at = Middle(m);
            Alone(m, h, at);
            var few = Enumerable.Range(0, a.least - 1).Select(k => Soldier(m, 1, new Vec2i(at.X + 1000 + k * 200, at.Y))).ToList();
            StreamHeroes.Step(s, m.Defs);
            foreach (var u in few) Assert.AreEqual(5000, u.Hp, "too few to spend it on");
            Assert.AreEqual(0, s.HouseRules.AreaWait[h.Index]);
        }

        [Test]
        public void ThePreachersLightMendsFriends()
        {
            var m = New();
            var s = m.State;
            var h = s.Heroes.First(x => x.Owner == 0);
            h.Def = m.Defs.heroes.FindIndex(x => x.id == "preacher");
            var a = StreamHeroes.AreaOf(m.Defs, h.Def);
            Assert.Greater(a.heal, 0);
            var at = Middle(m);
            Alone(m, h, at);
            for (int k = 0; k < a.least; k++) Soldier(m, 1, new Vec2i(at.X + 1000 + k * 200, at.Y));
            var friend = Soldier(m, 0, new Vec2i(at.X + 1000, at.Y));
            friend.Hp = 100;
            StreamHeroes.Step(s, m.Defs);
            Assert.AreEqual(100 + a.heal, friend.Hp);
        }

        [Test]
        public void TheSapperLaysChargesAndAChargeGoesOffOnceAndOnlyForAnEnemy()
        {
            var m = New();
            var s = m.State;
            var t = m.Defs.houseRules.stream.heroTrap;
            var h = s.Heroes.First(x => x.Owner == 0);
            h.Def = m.Defs.heroes.FindIndex(x => x.id == t.hero);
            var at = Middle(m);
            var hu = Alone(m, h, at);
            s.HouseRules.AreaWait[h.Index] = 99999;
            s.HouseRules.TrapWait[h.Index] = 0;
            StreamHeroes.Step(s, m.Defs);
            Assert.AreEqual(1, s.HouseRules.Traps.Count, "a charge where the hero stands");
            var trap = s.HouseRules.Traps[0];
            Assert.AreEqual(at, trap.Pos);
            Assert.AreEqual(t.everyTicks, s.HouseRules.TrapWait[h.Index]);
            hu.Pos = new Vec2i(at.X + 50000, at.Y); // the hero walks on

            var friend = Soldier(m, 0, at);
            StreamHeroes.Step(s, m.Defs);
            Assert.AreEqual(1, s.HouseRules.Traps.Count, "a friend walks over it");
            Assert.AreEqual(5000, friend.Hp);

            var enemy = Soldier(m, 1, new Vec2i(at.X + t.trigger / 2, at.Y));
            var near = Soldier(m, 1, new Vec2i(at.X - t.radius / 2, at.Y));
            var far = Soldier(m, 1, new Vec2i(at.X + t.radius * 2, at.Y));
            var enemyHero = HeroSystem.HeroUnit(s, s.Heroes.First(x => x.Owner == 1));
            enemyHero.Pos = new Vec2i(at.X, at.Y + t.radius / 2);
            int heroHp = enemyHero.Hp;
            StreamHeroes.Step(s, m.Defs);
            int full = t.damage + t.perLevel * (h.Level - 1), hit = StreamStats.Hit(s, m.Defs, hu, enemy, full, HitFrom.Ability); // less the deputy's armor
            Assert.AreEqual(0, s.HouseRules.Traps.Count, "set off and gone");
            Assert.AreEqual(5000 - hit, enemy.Hp);
            Assert.AreEqual(5000 - hit, near.Hp, "everything round it");
            Assert.AreEqual(heroHp - StreamStats.Hit(s, m.Defs, hu, enemyHero, full, HitFrom.Ability), enemyHero.Hp, "a hero too");
            Assert.AreEqual(5000, far.Hp);
            Assert.AreEqual(5000, friend.Hp, "never a friend");
            Assert.AreEqual(HouseRuleEventKind.TrapBlast, s.HouseRules.Events.Last().Kind);
            StreamHeroes.Step(s, m.Defs);
            Assert.AreEqual(5000 - hit, enemy.Hp, "once");
        }

        [Test]
        public void ChargesAreFewAndFadeAway()
        {
            var m = New();
            var s = m.State;
            var t = m.Defs.houseRules.stream.heroTrap;
            var h = s.Heroes.First(x => x.Owner == 0);
            h.Def = m.Defs.heroes.FindIndex(x => x.id == t.hero);
            var at = Middle(m);
            var hu = Alone(m, h, at);
            s.HouseRules.AreaWait[h.Index] = 99999;
            for (int k = 0; k < t.most + 2; k++)
            {
                s.HouseRules.TrapWait[h.Index] = 0;
                hu.Pos = new Vec2i(at.X + k * t.apart * 2, at.Y);
                StreamHeroes.Step(s, m.Defs);
            }
            Assert.AreEqual(t.most, s.HouseRules.Traps.Count, "at most a few");
            s.HouseRules.TrapWait[h.Index] = 99999;
            for (int k = 0; k < t.lifeTicks; k++) StreamHeroes.Step(s, m.Defs);
            Assert.AreEqual(0, s.HouseRules.Traps.Count, "they vanish after a while");
        }

        [Test]
        public void ASaveKeepsTheCharges()
        {
            var s = new MatchSession(MapLayout.Badlands, 5, 5, 0, TestWorld.LoadDefs()) { BotPlaysHuman = true };
            for (int i = 0; i < 600; i++) s.Step();
            var st = s.Match.State.HouseRules;
            st.Traps.Add(new HeroTrap { Owner = 0, Hero = 0, Ticks = 321, Pos = new Vec2i(12345, 23456) });
            st.AreaWait[1] = 77;
            var file = SaveFile.Parse(SaveFile.From(s).Write());
            var notes = new System.Collections.Generic.List<string>();
            var back = SaveFile.Load(file, TestWorld.LoadDefs(), null, out string error, notes);
            Assert.IsNotNull(back, error + " NOTES " + string.Join("; ", notes));
            var bt = back.Match.State.HouseRules;
            Assert.AreEqual(st.Traps.Count, bt.Traps.Count);
            var last = bt.Traps.Last();
            Assert.AreEqual(321, last.Ticks);
            Assert.AreEqual(new Vec2i(12345, 23456), last.Pos);
            Assert.AreEqual(77, bt.AreaWait[1]);
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum());
        }

        [Test]
        public void InAPlayedMatchTheHeroesUseThemOnBothSides()
        {
            var s = new MatchSession(MapLayout.Badlands, 5, 5, 0, TestWorld.LoadDefs()) { BotPlaysHuman = true };
            var st = s.Match.State.HouseRules;
            var areas = new int[2];
            int traps = 0, seen = 0;
            bool sapper = s.Match.State.Heroes.Any(h => StreamHeroes.LaysTraps(s.Match.Defs, h.Def));
            for (int i = 0; i < 9000; i++)
            {
                s.Step();
                for (; seen < st.Total; seen++)
                {
                    if (seen < st.Dropped) continue;
                    var e = st.Events[seen - st.Dropped];
                    if (e.Kind == HouseRuleEventKind.HeroArea && e.Player >= 0 && e.Player < 2) areas[e.Player]++;
                    if (e.Kind == HouseRuleEventKind.TrapBlast) traps++;
                }
            }
            TestContext.WriteLine("area attacks " + areas[0] + " / " + areas[1] + ", charges set off " + traps + (sapper ? "" : " (no Sapper in this match)"));
            Assert.Greater(areas[0], 3, "the first town's heroes use it");
            Assert.Greater(areas[1], 3, "and the computer's");
        }

        [Test]
        public void HeroesLeaveATowerAloneUntilTheirSoldiersAreThere()
        {
            foreach (int seed in new[] { 1, 2, 3 })
            {
                var m = New(seed); // two towns that build nothing, so nobody but the heroes is on the trails
                var towers = m.State.Buildings.Where(b => m.Defs.buildings[b.Def].laneTier > 0).ToDictionary(b => b.Id, b => b.Hp);
                TestWorld.Run(m, 2400);
                foreach (var b in m.State.Buildings) if (towers.TryGetValue(b.Id, out int hp)) Assert.GreaterOrEqual(b.Hp, hp, "seed " + seed + ": the " + m.Defs.buildings[b.Def].name + " on trail " + b.Lane);
                Assert.AreEqual(towers.Count, m.State.Buildings.Count(b => towers.ContainsKey(b.Id)), "seed " + seed + ": every tower stands");
            }
        }

        // The hero of player 0, ready to use its first ability, with nobody else on the field but this enemy hero (null: none).
        static HeroState Ready(Match m, string id, out Unit hu, out Unit enemy, bool alone = false)
        {
            foreach (var u in m.Defs.units) u.speed = 0;
            foreach (var x in m.Defs.heroes) x.unit.speed = 0;
            var h = Teams.At(m.State, 0, 0);
            var foe = Teams.At(m.State, 1, 0);
            h.Def = m.Defs.heroes.FindIndex(x => x.id == id);
            var mine = hu = HeroSystem.HeroUnit(m.State, h);
            var theirs = enemy = alone ? null : HeroSystem.HeroUnit(m.State, foe);
            m.State.Units.RemoveAll(u => u != mine && u != theirs);
            foreach (var o in m.State.Heroes) if (o != h && (alone || o != foe)) { o.UnitId = 0; o.Mode = HeroMode.Dead; o.RespawnTicks = 1000000; }
            var halls = m.State.Map.TownHalls;
            hu.Pos = Geo.TileCenter(new TilePos((halls[0].X + halls[1].X) / 2, (halls[0].Y + halls[1].Y) / 2));
            hu.MaxHp = hu.Hp = 100000; hu.Damage = 0;
            if (enemy != null) { enemy.Pos = new Vec2i(hu.Pos.X + 4500, hu.Pos.Y); enemy.MaxHp = enemy.Hp = 100000; enemy.Damage = 0; }
            h.Mode = HeroMode.Fight;
            SupportSystem.Of(m.State, h).Grit = 1000000;
            return h;
        }

        [Test]
        public void TheLassoHurtsStunsAndDragsAnEnemyHero()
        {
            var m = New();
            var h = Ready(m, "wrangler", out var hu, out var enemy);
            m.Tick();
            Assert.Less(Geo.DistSq(hu.Pos, enemy.Pos), 1000L * 1000, "pulled to the Wrangler");
            Assert.Greater(enemy.StunTicks, 0);
            Assert.Less(enemy.Hp, 100000);
            Assert.Greater(TeamSystem.Of(m.State, h).AbilityCooldown, 0);
        }

        // QA 2 M2: a wall between the Wrangler and its mark stops the pull (the rope still hurts and stuns).
        [Test]
        public void TheLassoDoesNotDragAcrossAWall()
        {
            var m = New();
            Ready(m, "wrangler", out var hu, out var enemy);
            var at = enemy.Pos;
            for (int dy = -3; dy <= 3; dy++) TestWorld.CompleteBuilding(m, 1, "wall", hu.Pos.X / Geo.Tile + 2, hu.Pos.Y / Geo.Tile + dy);
            m.Tick();
            Assert.Greater(enemy.StunTicks, 0, "the rope still lands");
            Assert.Less(enemy.Hp, 100000);
            Assert.AreEqual(at.X, enemy.Pos.X, "not dragged through the wall");
        }

        [Test]
        public void ThePowderKegHitsTheNearestEnemyTower()
        {
            var m = New();
            Ready(m, "sapper", out var hu, out _, alone: true);
            var tower = m.State.Buildings.First(b => b.Owner == 1 && m.Defs.buildings[b.Def].laneTier == 1);
            var def = m.Defs.buildings[tower.Def];
            hu.Pos = new Vec2i(tower.Origin.X * Geo.Tile + def.width * Geo.Tile / 2, (tower.Origin.Y + def.height) * Geo.Tile + 3000);
            int hp = tower.Hp;
            m.Tick();
            Assert.Less(tower.Hp, hp);
        }

        [Test]
        public void FieldSurgeryHealsTheHurt()
        {
            var m = New();
            Ready(m, "sawbones", out var hu, out _, alone: true);
            var friend = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(64, 30));
            friend.Pos = new Vec2i(hu.Pos.X + 1000, hu.Pos.Y);
            friend.MaxHp = 1000; friend.Hp = 400;
            m.Tick();
            Assert.Greater(friend.Hp, 400);
        }
    }
}
