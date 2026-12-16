using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Bugs the overnight soak (SoakTests, Tools/soak.sh) found, each pinned by a short test. The seed and tick the
    // harness first saw it at are in each test's comment.
    public class SoakRegressionTests
    {
        static Match Badlands(int seed = 1)
        {
            return TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 5, seed);
        }

        // Soak: Badlands seed 3, human p1, comps revival/classic, tick 8540: the shelf held 7 of 5. The shop crafted into
        // the slots the supply wagon had emptied, then the wagon came home (or was lost) and put its load back.
        [Test]
        public void TheShelfNeverOverfillsWhenTheWagonBringsItsLoadBack()
        {
            var m = Badlands();
            TestWorld.NoHeroes(m);
            m.Tick(); // the shops are put down
            var s = m.State;
            var sp = ShopSystem.Of(s, 0);
            int slots = m.Defs.shop.shelfSlots;
            sp.Shelf.Clear(); sp.ShelfIdle.Clear(); sp.ShelfFor.Clear(); sp.ShelfAt.Clear();
            for (int i = 0; i < slots - 2; i++) { sp.Shelf.Add(0); sp.ShelfIdle.Add(0); sp.ShelfFor.Add(-1); sp.ShelfAt.Add(0); }
            sp.Queue.Clear(); sp.QueueFor.Clear();
            sp.Queue.Add(0); sp.QueueFor.Add(-1);
            sp.Progress = 1000000; // the head craft is done and only waits for a free slot
            var home = Defence.HallCentre(s, m.Defs, 0);
            var cart = new Wagon { Id = s.NextEntityId++, Pos = home, Hp = 100, MaxHp = 100, Leg = WagonLeg.Home };
            cart.Items.Add(0); cart.For.Add(0);
            cart.Items.Add(0); cart.For.Add(1);
            sp.Wagon.Cart = cart;
            for (int t = 0; t < 5; t++)
            {
                m.Tick();
                Assert.LessOrEqual(sp.Shelf.Count, slots, "tick " + s.Tick);
            }
            Assert.IsNull(sp.Wagon.Cart, "the wagon came home");
            Assert.AreEqual(slots, sp.Shelf.Count, "its load is back on the shelf");
            Assert.AreEqual(1, sp.Queue.Count, "the finished craft waits for a slot");
        }

        // Wild fuzz: Badlands seeds 18, 21 and 26: the Town Wall's RaiseTimer went to -1. Once every section stands, the
        // raise step leaves the timer at 0; a repair restarts the raise from the first section and the next step counted
        // it below zero.
        [Test]
        public void TheTownWallRaiseTimerNeverGoesNegativeAfterRepairs()
        {
            var m = Badlands();
            TestWorld.NoHeroes(m);
            var s = m.State;
            var f = FortSystem.Side(s, 0);
            TestWorld.Give(m, 0, 5000, 5000, 5000);
            m.Enqueue(new BuyTownWall { Player = 0 });
            for (int t = 0; t < 3000 && (f.Level == 0 || f.Raise < f.Ring.Count); t++) m.Tick();
            Assert.Greater(f.Ring.Count, 0, "the wall was bought");
            Assert.AreEqual(f.Ring.Count, f.Raise, "the wall is up");
            for (int round = 0; round < 3; round++)
            {
                foreach (var b in s.Buildings) if (b.Owner == 0 && Walls.IsPieceDef(s, b.Def)) { b.Hp -= 10; break; }
                TestWorld.Give(m, 0, 5000, 5000, 5000);
                m.Enqueue(new RepairTownWall { Player = 0 });
                for (int t = 0; t < 60; t++)
                {
                    m.Tick();
                    Assert.GreaterOrEqual(f.RaiseTimer, 0, "round " + round + " tick " + s.Tick);
                }
            }
        }

        // Soak: Badlands seed 19, human p1, comps classic/powdergang, from tick ~3450: a stable was put down over a hero
        // healing beside the hall, and with the hall and another building on its other sides the hero stood inside the
        // stable for the rest of the match. A unit caught on a new site could only step onto a free tile next to its
        // own, and the flow field never routes through a building, so with no free neighbour it never moved again.
        [Test]
        public void AUnitCaughtInsideANewBuildingWalksOutThroughIt()
        {
            var m = TestWorld.NewMatch(1, MapLayout.ThreeLanes);
            TestWorld.NoHeroes(m);
            var s = m.State;
            // A clear 7x7 away from both towns.
            int ox = -1, oy = -1;
            for (int y = s.Map.Height / 2 - 10; y < s.Map.Height / 2 + 10 && ox < 0; y++)
                for (int x = 2; x < s.Map.Width - 9 && ox < 0; x++)
                {
                    bool clear = true;
                    for (int dy = 0; dy < 7 && clear; dy++)
                        for (int dx = 0; dx < 7 && clear; dx++) clear = s.Occupancy.BuildingAt(new TilePos(x + dx, y + dy)) == 0;
                    if (clear) { ox = x; oy = y; }
                }
            Assert.GreaterOrEqual(ox, 0, "a clear spot");
            int cx = ox + 3, cy = oy + 3;
            var unit = TestWorld.SpawnUnit(m, 0, m.Defs.units[0].id, new TilePos(cx, cy));
            // The unit's tile is in the first house; its other three sides are two more houses; diagonals cut corners.
            TestWorld.CompleteBuilding(m, 0, "house", cx - 1, cy - 1);
            TestWorld.CompleteBuilding(m, 0, "house", cx + 1, cy - 1);
            TestWorld.CompleteBuilding(m, 0, "house", cx - 1, cy + 1);
            for (int t = 0; t < 120; t++) m.Tick();
            Assert.AreEqual(0, s.Occupancy.BuildingAt(new TilePos(unit.Pos.X / Geo.Tile, unit.Pos.Y / Geo.Tile)), "the unit walked out of the house");
        }
    }
}
