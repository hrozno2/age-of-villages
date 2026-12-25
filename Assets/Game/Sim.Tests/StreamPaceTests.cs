using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>An open match of the core game: the quiet opening, the end without a draw, the easy computer. How long matches last is PaceBatch's to measure.</summary>
    public class StreamPaceTests
    {
        static Match New(string mission = null, MapLayout layout = MapLayout.Badlands)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(layout, 1), Seed = 1, TeamSize = 5, HouseRules = Stream.Id, Mission = mission }, TestWorld.LoadDefs(true));
        }

        static void Bots(Match m, int until, System.Action look)
        {
            var bots = new[] { new BotController(0, 1), new BotController(1, 2) };
            var buffer = new List<Command>();
            while (m.State.Tick < until && m.State.Winner == Winner.None)
            {
                if (m.State.Tick % MatchSession.BotThinkInterval == 0)
                    foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
                look();
            }
        }

        static long Far(MatchState s, Unit u, int town) { return Geo.ISqrt(Geo.DistSq(u.Pos, Geo.TileCenter(s.Map.TownHalls[town]))); }

        static void Fell(Match m, int player, int most)
        {
            foreach (var b in m.State.Buildings) if (b.Owner == player && m.Defs.buildings[b.Def].laneTier > 0 && m.Defs.buildings[b.Def].laneTier < 3 && most-- > 0) b.Hp = 0;
        }

        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Splitwater)]
        [TestCase(MapLayout.BitterFlats)]
        public void InTheOpeningNoSoldierLeavesAndNoHeroCrossesTheMiddle(MapLayout layout)
        {
            var m = New(null, layout);
            var s = m.State;
            int open = StreamPace.TicksToOpen(s, m.Defs);
            Assert.AreEqual(m.Defs.houseRules.stream.pace.openingTicks, open, "the view reads when it ends");
            Bots(m, open, () =>
            {
                Assert.IsFalse(s.Units.Any(u => !u.IsHero && u.Owner >= 0 && u.Owner < 2), "a soldier at tick " + s.Tick);
                foreach (var u in s.Units) 
                    if (u.IsHero && u.Hp > 0) Assert.Less(Far(s, u, u.Owner), Far(s, u, 1 - u.Owner) + 3 * Geo.Tile, "a hero more than a few pushes past the middle at tick " + s.Tick);
            });
            Assert.AreEqual(0, StreamPace.TicksToOpen(s, m.Defs));
            Bots(m, open + 200, () => { });
            Assert.IsTrue(s.Units.Any(u => !u.IsHero && u.Owner == 0) && s.Units.Any(u => !u.IsHero && u.Owner == 1), "then both towns send");
        }

        // Two of five heroes stood at their front towers for up to 333 seconds of the first six minutes.
        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Splitwater)]
        [TestCase(MapLayout.LongwinterHollow)]
        public void InTheOpeningHeroesMakeRoundsAndStandReadyWhenTheGatesOpen(MapLayout layout)
        {
            var m = New(null, layout);
            var s = m.State;
            var at = s.Heroes.Select(h => HeroSystem.HeroUnit(s, h).Pos).ToArray();
            var since = new int[at.Length];
            Bots(m, StreamPace.TicksToOpen(s, m.Defs), () =>
            {
                foreach (var h in s.Heroes)
                {
                    var u = HeroSystem.HeroUnit(s, h);
                    if (u == null || h.Mode != HeroMode.Lane || Geo.DistSq(u.Pos, at[h.Index]) > 700L * 700) { since[h.Index] = s.Tick; if (u != null) at[h.Index] = u.Pos; }
                    Assert.Less(s.Tick - since[h.Index], 150, "hero " + h.Index + " stands about at tick " + s.Tick);
                }
            });
            foreach (var h in s.Heroes)
            {
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null || h.Mode != HeroMode.Lane || TeamSystem.Of(s, h).Roams) continue;
                var tower = Lanes.Front(s, m.Defs, h.Owner, h.Lane);
                Assert.Less(Geo.DistSq(u.Pos, Geo.TileCenter(tower.Origin)), 64L * Geo.Tile * Geo.Tile, "hero " + h.Index + " is at its front tower");
            }
        }

        // With an enemy hero in sight across the river it walked at the middle and was put back every tick, up to 320 seconds.
        [TestCase(MapLayout.Splitwater)]
        [TestCase(MapLayout.LongwinterHollow)]
        public void InTheOpeningAHeroLeavesAnEnemyPastTheMiddleAlone(MapLayout layout)
        {
            var m = New(null, layout);
            var s = m.State;
            // Along the first trail, a point a tile: the last on this side of the middle, and the first out of reach past it.
            var way = s.Map.Lanes[0].Waypoints.Select(w => Geo.TileCenter(w)).ToArray();
            var points = new List<Vec2i>();
            for (int k = 0; k + 1 < way.Length; k++)
            {
                int n = (int)(Geo.ISqrt(Geo.DistSq(way[k], way[k + 1])) / Geo.Tile);
                for (int i = 0; i < n; i++) points.Add(new Vec2i(way[k].X + (way[k + 1].X - way[k].X) * i / n, way[k].Y + (way[k + 1].Y - way[k].Y) * i / n));
            }
            Vec2i hall = Geo.TileCenter(s.Map.TownHalls[0]), theirs = Geo.TileCenter(s.Map.TownHalls[1]);
            int middle = points.FindLastIndex(x => Geo.DistSq(x, hall) < Geo.DistSq(x, theirs));
            var hero = HeroSystem.HeroUnit(s, Teams.At(s, 0, 0));
            var foe = HeroSystem.HeroUnit(s, Teams.At(s, 1, 0));
            long reach = UnitStats.Of(s, m.Defs, hero).range + 1000;
            Vec2i from = points[middle], to = points.Skip(middle).First(x => Geo.DistSq(x, from) > reach * reach);
            hero.Pos = from;
            for (int i = 0; i < 200; i++) { foe.Pos = to; foe.Hp = foe.MaxHp; hero.Hp = hero.MaxHp; m.Tick(); }
            Assert.Greater(Geo.DistSq(hero.Pos, from), 25L * Geo.Tile * Geo.Tile, "it has gone on with its round");
        }

        [Test]
        public void ASaveInTheOpeningGoesOnTheSame()
        {
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, TestWorld.LoadDefs(true), houseRules: Stream.Id);
            for (int i = 0; i < 1500; i++) live.Step();
            var loaded = SaveFile.Load(SaveFile.Parse(SaveFile.From(live).Write()), TestWorld.LoadDefs(true), null, out var error, null);
            Assert.IsNull(error, error);
            for (int i = 0; i < 2300; i++) { live.Step(); loaded.Step(); }
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
        }

        [Test]
        public void AHeroDoesNotSlipSidewaysAcrossTheMiddle()
        {
            var m = New();
            var s = m.State;
            var a = Geo.TileCenter(s.Map.TownHalls[0]); var b = Geo.TileCenter(s.Map.TownHalls[1]);
            int ax = (b.X - a.X) / 2, ay = (b.Y - a.Y) / 2; // home to the middle
            var was = new Vec2i(a.X + ax * 9 / 10 - ay, a.Y + ay * 9 / 10 + ax); // short of it, far out to the side
            var over = new Vec2i(a.X + ax * 11 / 10, a.Y + ay * 11 / 10);          // past it, and yet nearer home
            var hero = s.Units.First(u => u.IsHero && u.Owner == 0);
            hero.Pos = over;
            StreamPace.Hold(s, m.Defs, hero, was);
            Assert.AreEqual(was, hero.Pos);
            hero.Pos = was;
            StreamPace.Hold(s, m.Defs, hero, over);
            Assert.AreEqual(was, hero.Pos, "back home it may go");
        }

        [Test]
        public void TheEasyComputerStartsItsSoldiersAndItsTownAfterTheOpening()
        {
            var d = New().Defs;
            var easy = BotLevels.Get(d, BotLevels.Easy);
            Assert.Greater(easy.soldiersFromTicks, d.houseRules.stream.pace.openingTicks);
            Assert.IsTrue(easy.lateTech);
            Assert.Less(BotLevels.Get(TestWorld.LoadDefs(), BotLevels.Easy).soldiersFromTicks, d.houseRules.stream.pace.openingTicks, "a battle's easy computer stays as it was");
        }

        [Test]
        public void ABattleOfTheCampaignKeepsItsOwnPace()
        {
            var plain = TestWorld.LoadDefs();
            var m = New("goal:hold;side:1;limit:6000");
            Assert.AreEqual(plain.houseRules.stream.everyTicks, m.Defs.houseRules.stream.everyTicks);
            Assert.AreEqual(plain.lane.sundownTicks, m.Defs.lane.sundownTicks);
            Assert.AreEqual(0, StreamPace.TicksToOpen(m.State, m.Defs));
            var older = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5 }, TestWorld.LoadDefs(true));
            Assert.AreEqual(plain.lane.sundownTicks, older.Defs.lane.sundownTicks, "nor does the older game change");
        }

        [Test]
        public void AtSundownMoreTowersStandingWinsAndNothingIsADraw()
        {
            var m = New();
            m.State.Tick = m.Defs.lane.sundownTicks - 1;
            Fell(m, 0, 2); Fell(m, 1, 1);
            foreach (var b in m.State.Buildings) if (b.Owner == 1 && b.Hp > 0) b.Hp = 1; // hurt all over, but one tower more
            m.Tick();
            Assert.AreEqual(Winner.Player1, m.State.Winner);
            Assert.IsTrue(m.State.Lane.Sundown);

            m = New();
            m.State.Tick = m.Defs.lane.sundownTicks - 1;
            m.Tick();
            Assert.AreNotEqual(Winner.Draw, m.State.Winner, "two towns alike to the last stone");
            Assert.AreNotEqual(Winner.None, m.State.Winner);

            m = New();
            Fell(m, 1, 1);
            foreach (var b in m.State.Buildings) if (m.Defs.buildings[b.Def].laneTier == 3) b.Hp = 0;
            m.Tick();
            Assert.AreEqual(Winner.Player0, m.State.Winner, "both halls in one moment");
        }

        [TestCase(1, 400)]
        [TestCase(3, 900)]
        public void HoweverManyAttackATowerOrHallTakesItsTimeToFall(int tier, int ticks)
        {
            var m = New();
            var s = m.State;
            var b = s.Buildings.First(x => x.Owner == 1 && m.Defs.buildings[x.Def].laneTier == tier);
            int hall = DefIndex.Building(m.Defs, Placement.TownHallId), start = s.Tick = 6000;
            while (b.Hp > 0) { b.Hp -= CombatSystem.StructureTakes(s, m.Defs, b, hall, 100000); s.Tick++; }
            Assert.GreaterOrEqual(s.Tick - start, ticks - 10);
            Assert.Less(s.Tick - start, ticks + 30);
        }

        [Test]
        public void FromHighNoonTheTownWithMoreTowersHitsHarderStill()
        {
            var m = New();
            var soldier = new Unit { Owner = 0 };
            Fell(m, 1, 2);
            Assert.AreEqual(100, LaneSystem.CreepDamage(m.State, m.Defs, soldier, 100), "nothing before it");
            m.State.Tick = m.Defs.houseRules.stream.noonTicks + m.Defs.lane.highNoonStepTicks;
            int noon = 100 + 2 * m.Defs.lane.highNoonCreepDamageStepPercent;
            Assert.AreEqual((100 + 2 * m.Defs.houseRules.stream.pace.leadPercent) * noon / 100, LaneSystem.CreepDamage(m.State, m.Defs, soldier, 100), "two towers ahead");
            Fell(m, 0, 2);
            Assert.AreEqual(100 + 2 * m.Defs.lane.highNoonCreepDamageStepPercent, LaneSystem.CreepDamage(m.State, m.Defs, soldier, 100));
        }

        [Test]
        public void NobodyRepairsATrailTowerAfterHighNoon()
        {
            var m = New();
            var s = m.State;
            var tower = s.Buildings.First(b => b.Owner == 0 && EconSystem.IsLaneTower(m.Defs, b));
            tower.Hp /= 2; s.Players[0].Wood = 1000000;
            s.Tick = m.Defs.houseRules.stream.noonTicks - 1;
            Assert.AreEqual(EconResult.Ok, EconSystem.CheckRepair(s, m.Defs, 0, tower.Id));
            s.Tick++;
            Assert.AreEqual(EconResult.HighNoon, EconSystem.CheckRepair(s, m.Defs, 0, tower.Id));
        }

        [Test]
        public void TheEasyComputerNeverThrowsEverythingDownOneTrail()
        {
            var m = New();
            foreach (var id in new[] { BotLevels.Easy, BotLevels.NewPlayer, BotLevels.Hard })
            {
                var output = new List<Command> { new SendAll { Player = 1, Lane = 0 } };
                BotLevels.Filter(m.State, m.Defs, 1, BotLevels.Get(m.Defs, id), output, 0);
                Assert.AreEqual(id == BotLevels.Hard ? 1 : 0, output.Count, id);
            }
        }

        [Test]
        public void AHeroAloneBarelyHurtsATower()
        {
            var m = New();
            var s = m.State;
            var hero = s.Units.First(u => u.IsHero && u.Owner == 0);
            var tower = s.Buildings.First(b => b.Owner == 1 && m.Defs.buildings[b.Def].laneTier == 1);
            Assert.AreEqual(m.Defs.lane.loneHeroStructurePercent, LaneSystem.LoneHeroDamage(s, m.Defs, hero, tower, 100));
        }
    }
}
