using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Land round, stage 1: the build zone grows with the town hall, and the Town Wall moves out with its next level.
    public class TownGrowthTests
    {
        static Match Calm(MapLayout layout = MapLayout.Badlands) { return Session(layout).Match; }

        static MatchSession Session(MapLayout layout = MapLayout.Badlands)
        {
            var live = new MatchSession(layout, 5, 1, 0, Defs(), oldGame: true);
            TestWorld.NoHeroes(live.Match);
            return live;
        }

        static GameDefs Defs()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            defs.rules.foodPerPersonPerMinute = 0;
            defs.rules.growthThreshold = 1000000000;
            return defs;
        }

        static int Tiles(Match m, int player)
        {
            int n = 0;
            for (int y = 0; y < m.State.Map.Height; y++)
                for (int x = 0; x < m.State.Map.Width; x++) if (Placement.InZone(m.State, m.Defs, player, new TilePos(x, y))) n++;
            return n;
        }

        static void Buy(Match m, Command c)
        {
            TestWorld.Give(m, 0, 500, 3000, 3000);
            m.Enqueue(c);
            m.Tick();
        }

        static void HallTier(Match m, int tier)
        {
            while (TownTech.HallTier(m.State, 0) < tier)
            {
                int before = TownTech.HallTier(m.State, 0);
                Buy(m, new BuyHallTier { Player = 0 });
                for (int i = 0; i < 3000 && TownTech.HallTier(m.State, 0) == before; i++) m.Tick();
                Assert.AreEqual(before + 1, TownTech.HallTier(m.State, 0));
            }
        }

        [Test]
        public void TheZoneGrowsWithTheHallOnBadlandsOnly()
        {
            var m = Calm();
            var s = m.State;
            var d = m.Defs;
            Assert.AreEqual(d.rules.buildZoneRadius, TownGrowth.Radius(s, d, 0), "tier 1 is today's town");
            int one = Tiles(m, 0), theirs = Tiles(m, 1);
            var edge = new TilePos(s.Map.TownHalls[0].X + 1, s.Map.TownHalls[0].Y + 17);
            Assert.IsFalse(Placement.InZone(s, d, 0, edge));
            Assert.IsFalse(Defence.InZone(s, d, 0, Geo.TileCenter(edge)));
            HallTier(m, 2);
            Assert.AreEqual(17, TownGrowth.Radius(s, d, 0));
            Assert.IsTrue(Placement.InZone(s, d, 0, edge), "building ground");
            Assert.IsTrue(Defence.InZone(s, d, 0, Geo.TileCenter(edge)), "and home ground");
            int two = Tiles(m, 0);
            HallTier(m, 3);
            int three = Tiles(m, 0);
            Assert.AreEqual(20, TownGrowth.Radius(s, d, 0));
            Assert.Greater(two, one);
            Assert.Greater(three, two);
            Assert.AreEqual(theirs, Tiles(m, 1), "the other town has not grown");
            TestContext.WriteLine("zone tiles " + one + ", " + two + ", " + three);

            var old = Calm(MapLayout.ThreeLanes);
            int before = Tiles(old, 0);
            HallTier(old, 3);
            Assert.AreEqual(before, Tiles(old, 0), "the old maps keep their zone");
        }

        static int Standing(Match m, List<TilePos> ring)
        {
            int n = 0;
            foreach (var t in ring)
            {
                int id = m.State.Occupancy.BuildingAt(t);
                var b = id == 0 ? null : m.State.Buildings.Find(x => x.Id == id);
                if (b != null && b.Owner == 0 && Walls.IsPieceDef(m.State, b.Def)) n++;
            }
            return n;
        }

        [Test]
        public void TheWallMovesOutWithItsNextLevelAndTheOldRingStandsUntilTheNewOneIsUp()
        {
            var live = Session();
            var m = live.Match;
            var s = m.State;
            var d = m.Defs;
            Buy(m, new BuyTownWall { Player = 0 });
            var f = FortSystem.Side(s, 0);
            for (int i = 0; i < 3000 && f.Raise < f.Ring.Count; i++) m.Tick();
            var old = new List<TilePos>(f.Ring);
            HallTier(m, 2);
            Assert.AreEqual(old.Count, f.Ring.Count, "the hall alone does not move the wall");
            Assert.AreEqual(0, f.NextTier);
            Buy(m, new UpgradeTownWall { Player = 0 });
            for (int i = 0; i < 3000 && f.NextTier == 0; i++) m.Tick();
            Assert.AreEqual(2, f.Level);
            TestWorld.Run(m, 12 * d.fort.raiseTicksPerSection);
            Assert.Greater(Standing(m, f.NextRing), 5, "the new ring goes up section by section");
            Assert.Greater(f.NextRing.Count, f.NextRaise);
            int stood = Standing(m, old);
            Assert.AreEqual(f.Sections, stood, "the old ring still stands");
            Assert.IsTrue(Walls.Enclosed(s, d, 0), "and closes the town");
            Assert.AreEqual(FortResult.Busy, FortSystem.CheckUpgrade(s, d, 0));

            // A match saved halfway goes on as the one it was saved from.
            var other = SaveFile.Load(SaveFile.Parse(SaveFile.From(live).Write()), Defs(), null, out var error);
            Assert.IsNull(error, error);
            for (int i = 0; i < 4000 && f.NextTier != 0; i++) { live.Step(); other.Step(); }
            Assert.AreEqual(m.Checksum(), other.Match.Checksum());
            Assert.AreEqual(0, f.NextTier);
            Assert.AreEqual(2, f.RingTier);
            Assert.Greater(f.Ring.Count, old.Count);
            Assert.AreEqual(f.Ring.Count, f.Raise);
            Assert.AreEqual(0, Standing(m, old.FindAll(t => !f.Ring.Contains(t))), "the old ring is down");
            Assert.IsTrue(Walls.Enclosed(s, d, 0), "the new ring closes the town");
            Assert.AreEqual(0, f.Lost, "no section was lost");
            foreach (var b in s.Buildings) if (b.Owner == 0 && Walls.IsPieceDef(s, b.Def)) Assert.AreEqual(d.fort.wallLevels[1].sectionHp, b.Hp);
            TestContext.WriteLine("ring " + old.Count + " -> " + f.Ring.Count);

            // The ground of the old ring is building land again; the new line is not.
            int house = TestWorld.Def(m, "house"), free = 0;
            TestWorld.Give(m, 0, 500, 3000, 3000);
            foreach (var t in old) if (Placement.Validate(s, d, 0, house, t) == PlacementResult.Ok) free++;
            Assert.Greater(free, 0);
            foreach (var t in f.Ring) Assert.AreNotEqual(PlacementResult.Ok, Placement.Validate(s, d, 0, house, t));
        }
    }
}
