using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Sides on today's two-seat match: every answer is the two-side one the rules used to write out by hand.</summary>
    public class SidesTests
    {
        [Test] public void WithTwoSeatsRivalIsTheOther()
        {
            var s = TestWorld.NewMatch().State;
            Assert.AreEqual(2, Sides.Count(s));
            Assert.AreEqual(1, Sides.Rival(s, 0));
            Assert.AreEqual(0, Sides.Rival(s, 1));
            // The rules it replaced wrote 1 - x for any x (a neutral owner included); it stays that sum exactly.
            for (int x = -2; x <= 3; x++) Assert.AreEqual(1 - x, Sides.Rival(s, x), "x " + x);
            for (int p = 0; p < 2; p++) Assert.AreEqual(p, Sides.TeamOf(s, p), "each seat is its own team");
        }

        [Test] public void WonMatchesTheOldEnum()
        {
            var s = TestWorld.NewMatch().State;
            foreach (Winner w in System.Enum.GetValues(typeof(Winner)))
            {
                s.Winner = w;
                for (int human = -1; human <= 2; human++)
                {
                    // The expression the view's readers used before Sides.Won.
                    bool old = (s.Winner == Winner.Player0 && human == 0) || (s.Winner == Winner.Player1 && human == 1);
                    Assert.AreEqual(old, Sides.Won(s, human), w + " for seat " + human);
                    Assert.AreEqual(old, Sides.Won(w, human), w + " for seat " + human + ", from the enum alone");
                }
            }
        }

        [Test] public void HostileIsNotMine()
        {
            var s = TestWorld.NewMatch().State;
            for (int a = 0; a < 2; a++)
                for (int b = 0; b < 2; b++)
                    Assert.AreEqual(a != b, Sides.Hostile(s, a, b), a + " and " + b);
            Assert.IsTrue(Sides.Hostile(s, 0, -1), "a neutral owner is nobody's team mate");
        }

        [Test] public void EnemiesOfATwoSeatMatchIsTheOther()
        {
            var s = TestWorld.NewMatch().State;
            var buffer = new int[Sides.MaxSeats];
            for (int p = 0; p < 2; p++)
            {
                for (int i = 0; i < buffer.Length; i++) buffer[i] = -7;
                Assert.AreEqual(1, Sides.Enemies(s, p, buffer), "seat " + p);
                Assert.AreEqual(Sides.Rival(s, p), buffer[0], "seat " + p);
                Assert.AreEqual(-7, buffer[1], "nothing written past the count");
            }
        }

        [Test] public void EnemiesAllocatesNothing()
        {
            var s = TestWorld.NewMatch().State;
            var buffer = new int[Sides.MaxSeats];
            int sum = Sides.Enemies(s, 0, buffer) + Sides.Rival(s, 0); // warm up
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                sum += Sides.Enemies(s, i & 1, buffer) + Sides.Rival(s, i & 1) + Sides.TeamOf(s, i & 1) + Sides.Count(s);
                if (Sides.Hostile(s, 0, i & 1) || Sides.Won(s, 0) || Sides.Alive(s, 1)) sum++;
            }
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before; // read before the assert boxes its arguments
            Assert.AreEqual(0L, allocated, "Sides sits in per-tick loops (sum " + sum + ")");
        }

        [Test] public void AliveFollowsTheHallAndResigning()
        {
            var m = TestWorld.NewMatch();
            var s = m.State;
            Assert.IsTrue(Sides.Alive(s, 0));
            Assert.IsTrue(Sides.Alive(s, 1));
            Assert.IsFalse(Sides.Alive(s, -1));
            Assert.IsFalse(Sides.Alive(s, 2));

            int hallId = s.Occupancy.BuildingAt(s.Map.TownHalls[1]);
            s.Buildings.Find(b => b.Id == hallId).Hp = 0;
            Assert.IsFalse(Sides.Alive(s, 1), "its hall is at 0");
            Assert.IsTrue(Sides.Alive(s, 0));
            m.Tick();
            Assert.IsTrue(Sides.Won(s, 0), "and the rules agree: the other seat won");
            Assert.IsFalse(Sides.Alive(s, 1), "the fallen hall stays in the list at 0");

            var r = TestWorld.NewMatch().State;
            r.Players[0].Resigned = true;
            Assert.IsFalse(Sides.Alive(r, 0), "it resigned");
            Assert.IsTrue(Sides.Alive(r, 1));
        }
    }
}
