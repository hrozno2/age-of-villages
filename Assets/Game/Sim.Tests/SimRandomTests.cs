using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class SimRandomTests
    {
        [Test] public void SameSeedSameSequence()
        {
            var a = new SimRandom(42); var b = new SimRandom(42);
            for (int i = 0; i < 100; i++) Assert.AreEqual(a.Next(1000), b.Next(1000));
        }

        [Test] public void NextStaysInRange()
        {
            var r = new SimRandom(7);
            for (int i = 0; i < 1000; i++) Assert.That(r.Next(10), Is.InRange(0, 9));
        }

        [Test] public void ZeroSeedStillProducesValues()
        {
            var r = new SimRandom(0);
            Assert.AreNotEqual(r.Next(1000000), r.Next(1000000));
        }
    }
}
