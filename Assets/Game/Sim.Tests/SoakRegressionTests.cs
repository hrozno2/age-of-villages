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
    }
}
