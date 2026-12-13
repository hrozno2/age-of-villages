using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Heroes as teams: TeamSize heroes per player, player 0's first, on the Badlands map with a team of three unless a
    // test says otherwise.
    public class TeamTests
    {
        const int Team = 3;

        static Match Badlands(int teamSize = Team) { return TestWorld.NewMatch(1, MapLayout.Badlands, teamSize); }

        // No waves, heroes that stand still and earn no passive purse: nothing moves but what the test moves.
        static Match Quiet()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            defs.rules.heroPursePerMinute = 0;
            foreach (var h in defs.heroes) h.unit.speed = 0;
            return TestWorld.NewMatch(defs, MapLayout.Badlands, Team);
        }

        static Unit UnitOf(Match m, int owner, int slot)
        {
            return HeroSystem.HeroUnit(m.State, Teams.At(m.State, owner, slot));
        }

        static TilePos TileOf(Vec2i p) { return new TilePos(p.X / Geo.Tile, p.Y / Geo.Tile); }

        [Test]
        public void ATeamOfThreeFieldsSixHeroes()
        {
            var m = Badlands();
            var s = m.State;
            Assert.AreEqual(Team, s.TeamSize);
            Assert.AreEqual(2 * Team, s.Heroes.Length);
            int living = 0;
            foreach (var u in s.Units) if (u.IsHero && u.Hp > 0) living++;
            Assert.AreEqual(2 * Team, living, "six living hero units");
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                Assert.AreEqual(i, h.Index, "Index is the array position");
                Assert.AreEqual(i / Team, h.Owner, "player 0's heroes first");
                Assert.AreEqual(i % Team, h.Slot);
                Assert.AreEqual(i % Team, h.Lane, "lanes 0, 1, 2");
                Assert.AreSame(h, Teams.At(s, h.Owner, h.Slot));
                var unit = HeroSystem.HeroUnit(s, h);
                Assert.IsNotNull(unit, "hero " + i + " has a living unit");
                Assert.AreEqual(i, unit.HeroIndex, "the unit points at its state");
                Assert.AreSame(h, Teams.Of(s, unit));
                Assert.AreEqual(h.Lane, unit.Lane);
                Assert.AreEqual(h.Owner, unit.Owner);
            }
            Assert.AreEqual(0, Teams.First(s, 0));
            Assert.AreEqual(Team, Teams.First(s, 1));
            Assert.IsNull(Teams.At(s, 0, -1));
            Assert.IsNull(Teams.At(s, 0, Team));
            foreach (var u in s.Units) if (!u.IsHero) Assert.AreEqual(-1, u.HeroIndex, "no other unit is a hero");
        }

        [Test]
        public void TeamMatesStartOnDifferentTiles()
        {
            var s = Badlands().State;
            var seen = new HashSet<long>();
            foreach (var u in s.Units)
            {
                if (!u.IsHero) continue;
                var t = TileOf(u.Pos);
                Assert.IsTrue(seen.Add(t.X * 100000L + t.Y), "two heroes on tile " + t.X + "," + t.Y);
            }
            Assert.AreEqual(2 * Team, seen.Count);
        }

        [Test]
        public void TeamSizeIsClamped()
        {
            var small = Badlands(0).State;
            Assert.AreEqual(1, small.TeamSize);
            Assert.AreEqual(2, small.Heroes.Length);
            var big = Badlands(9).State;
            Assert.AreEqual(5, big.TeamSize);
            Assert.AreEqual(10, big.Heroes.Length);
        }

        [Test]
        public void OneHeroDiesTheOthersCarryOn()
        {
            var m = Badlands();
            var s = m.State;
            var h0 = Teams.At(s, 0, 0); var h1 = Teams.At(s, 0, 1); var h2 = Teams.At(s, 0, 2);
            h0.Level = 3; h2.Level = 4;
            h0.Purse = 5000; h2.Purse = 9000; h1.Purse = 7000;
            int unit0 = h0.UnitId, unit2 = h2.UnitId;
            var mode0 = h0.Mode; var mode2 = h2.Mode;
            UnitOf(m, 0, 1).Hp = 0;
            m.Tick();

            Assert.AreEqual(HeroMode.Dead, h1.Mode);
            Assert.Greater(h1.RespawnTicks, 0);
            Assert.AreEqual(0, h1.UnitId);
            int passive = h1.Purse - 7000; // the dead hero earns the passive purse too, and nothing else this tick
            foreach (var h in new[] { h0, h2 })
            {
                Assert.AreNotEqual(HeroMode.Dead, h.Mode);
                Assert.AreEqual(0, h.RespawnTicks);
                Assert.IsNotNull(HeroSystem.HeroUnit(s, h), "slot " + h.Slot + " is still alive");
            }
            Assert.AreEqual(unit0, h0.UnitId); Assert.AreEqual(unit2, h2.UnitId);
            Assert.AreEqual(3, h0.Level); Assert.AreEqual(4, h2.Level);
            Assert.AreEqual(5000 + passive, h0.Purse); Assert.AreEqual(9000 + passive, h2.Purse);
            Assert.AreEqual(mode0, h0.Mode); Assert.AreEqual(mode2, h2.Mode);
        }

        [Test]
        public void ADeadHeroComesBackOnAFreeTile()
        {
            var m = Badlands();
            var s = m.State;
            var h1 = Teams.At(s, 0, 1);
            var best = TileOf(UnitOf(m, 0, 0).Pos); // slot 0 starts on the ring tile nearest the map centre
            var start = TileOf(UnitOf(m, 0, 1).Pos);
            UnitOf(m, 0, 1).Hp = 0;
            m.Tick();
            Assert.AreEqual(HeroMode.Dead, h1.Mode);
            TestWorld.Run(m, h1.RespawnTicks - 1);
            Assert.AreEqual(HeroMode.Dead, h1.Mode, "still dead one tick early");

            // Crowd the hall's ring: a team-mate on the best tile, and a creep on the tile the dead hero started on.
            var mate = UnitOf(m, 0, 0);
            Assert.IsNotNull(mate);
            mate.Pos = Geo.TileCenter(best);
            TestWorld.SpawnUnit(m, 0, "deputy", start);
            m.Tick();

            var back = HeroSystem.HeroUnit(s, h1);
            Assert.IsNotNull(back, "the hero is back");
            Assert.AreEqual(1, back.HeroIndex);
            var tile = TileOf(back.Pos);
            foreach (var u in s.Units)
                if (u != back && u.Hp > 0)
                    Assert.IsFalse(TileOf(u.Pos).X == tile.X && TileOf(u.Pos).Y == tile.Y, "unit " + u.Id + " shares the respawn tile");
        }

        [Test]
        public void StanceNamesOneHero()
        {
            var m = Badlands();
            var s = m.State;
            m.Enqueue(new SetHeroStance { Player = 0, Hero = 2, Stance = HeroStance.Bold });
            m.Enqueue(new SetHeroFocus { Player = 0, Hero = 2, Focus = HeroFocus.Hunt });
            m.Tick();
            foreach (var h in s.Heroes)
            {
                bool named = h.Owner == 0 && h.Slot == 2;
                Assert.AreEqual(named ? HeroStance.Bold : HeroStance.Steady, h.Stance, "hero " + h.Index);
                Assert.AreEqual(named ? HeroFocus.Hunt : HeroFocus.Push, h.Focus, "hero " + h.Index);
            }
        }

        [Test]
        public void ACommandForAMissingHeroIsIgnored()
        {
            var a = Badlands();
            var b = Badlands();
            foreach (int hero in new[] { -1, Team })
                for (int player = 0; player < 2; player++)
                {
                    b.Enqueue(new SetHeroStance { Player = player, Hero = hero, Stance = HeroStance.Bold });
                    b.Enqueue(new SetHeroFocus { Player = player, Hero = hero, Focus = HeroFocus.Guard });
                }
            Assert.DoesNotThrow(() => b.Tick());
            a.Tick();
            Assert.AreEqual(a.Checksum(), b.Checksum());
        }

        [Test]
        public void EveryNearbyEnemyHeroIsPaidForADeath()
        {
            var m = Quiet();
            var s = m.State;
            var near0 = UnitOf(m, 0, 0); var near1 = UnitOf(m, 0, 1); var far = UnitOf(m, 0, 2);
            var at = near0.Pos;
            near1.Pos = at;
            far.Pos = Geo.TileCenter(new TilePos(s.Map.Width / 2, s.Map.Height / 2));
            var creep = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(0, 0));
            creep.Pos = new Vec2i(at.X + 3000, at.Y);
            creep.Hp = 0;
            long r = (long)m.Defs.rules.heroXpRadius * Geo.Tile;
            Assert.Greater(Geo.DistSq(far.Pos, creep.Pos), r * r, "the third hero stands outside the reward radius");
            m.Tick();

            var rules = m.Defs.rules;
            foreach (int slot in new[] { 0, 1 })
            {
                var h = Teams.At(s, 0, slot);
                Assert.AreEqual(rules.heroXpCreep, h.Xp, "slot " + slot + " xp in full");
                Assert.AreEqual(rules.heroPurseCreep * 1000, h.Purse, "slot " + slot + " purse in full");
            }
            Assert.AreEqual(0, Teams.At(s, 0, 2).Xp);
            Assert.AreEqual(0, Teams.At(s, 0, 2).Purse);
        }

        [Test]
        public void TheTowerPurseGoesToTheWholeEnemyTeam()
        {
            var m = Quiet();
            var s = m.State;
            int def = DefIndex.LaneTower(m.Defs, 1);
            var tower = s.Buildings.Find(b => b.Owner == 1 && b.Def == def);
            Assert.IsNotNull(tower);
            tower.Hp = 0;
            m.Tick();
            Assert.IsFalse(s.Buildings.Contains(tower), "the tower is gone");
            for (int slot = 0; slot < Team; slot++)
            {
                Assert.AreEqual(m.Defs.rules.heroPurseTower * 1000, Teams.At(s, 0, slot).Purse, "player 0 slot " + slot);
                Assert.AreEqual(0, Teams.At(s, 1, slot).Purse, "player 1 slot " + slot);
            }
        }

        // UnitStats, CombatSystem and MovementSystem read Teams.Of(s, u) for every hero unit without a null check: in a
        // running match every unit with IsHero must point, by HeroIndex, at the state whose UnitId is that unit.
        [Test]
        public void EveryHeroUnitPointsAtItsOwnState()
        {
            var m = Badlands();
            var bots = new[] { new BotController(0, 1), new BotController(1, 2) };
            var buffer = new List<Command>();
            int checkedUnits = 0, respawns = 0;
            for (int t = 0; t < 6000; t++)
            {
                if (t % 10 == 0)
                    foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                // Force one death so the respawn path is exercised however the match plays.
                if (t == 1000) UnitOf(m, 0, 1).Hp = 0;
                m.Tick();
                foreach (var u in m.State.Units)
                {
                    if (!u.IsHero) continue;
                    var h = Teams.Of(m.State, u);
                    Assert.IsNotNull(h, "tick " + m.State.Tick + ": hero unit " + u.Id + " has no state");
                    Assert.AreEqual(u.HeroIndex, h.Index);
                    if (u.Hp > 0) Assert.AreEqual(u.Id, h.UnitId, "tick " + m.State.Tick + ": hero unit " + u.Id);
                    checkedUnits++;
                }
                foreach (var h in m.State.Heroes) if (h.Mode == HeroMode.Dead && h.RespawnTicks == 1) respawns++;
            }
            Assert.Greater(checkedUnits, 0);
            Assert.Greater(respawns, 0, "the hero killed at tick 1000 came back");
        }

        [Test]
        public void OnlyAHeroUnitHasAState()
        {
            var m = Badlands();
            var hero = UnitOf(m, 0, 1);
            Assert.AreSame(Teams.At(m.State, 0, 1), Teams.Of(m.State, hero));
            var creep = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(0, 0));
            Assert.IsNull(Teams.Of(m.State, creep), "HeroIndex -1");
            creep.HeroIndex = 1;
            Assert.IsNull(Teams.Of(m.State, creep), "a unit that is no hero has no state, whatever its HeroIndex");
            hero.HeroIndex = m.State.Heroes.Length;
            Assert.IsNull(Teams.Of(m.State, hero), "an index past the roster");
            Assert.IsNull(Teams.Of(m.State, null));
        }

        [Test]
        public void TeamFieldsAreInTheChecksum()
        {
            var changes = new Dictionary<string, System.Action<Match>>
            {
                { "Lane", m => m.State.Heroes[4].Lane = 0 },
                { "Slot", m => m.State.Heroes[4].Slot = 0 },
                { "Index", m => m.State.Heroes[4].Index = 0 },
                { "TeamSize", m => m.State.TeamSize = 2 },
                { "HeroIndex", m => HeroSystem.HeroUnit(m.State, m.State.Heroes[4]).HeroIndex = 0 },
            };
            foreach (var kv in changes)
            {
                var a = Badlands();
                var b = Badlands();
                Assert.AreEqual(a.Checksum(), b.Checksum());
                kv.Value(b);
                Assert.AreNotEqual(a.Checksum(), b.Checksum(), kv.Key + " must change the checksum");
            }
        }
    }
}
