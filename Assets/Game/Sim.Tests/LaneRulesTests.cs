using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The "lane" rules block: the shipped numbers validate and a bad one is refused with a "lane." error.
    public class LaneRulesTests
    {
        [Test]
        public void ShippedLaneRulesValidate()
        {
            CollectionAssert.IsEmpty(DefIndex.Validate(TestWorld.LoadDefs()));
        }

        [Test]
        public void ANarrowCorridorIsRefused()
        {
            var d = TestWorld.LoadDefs();
            d.lane.corridorHalfWidth = 2;
            var errors = DefIndex.Validate(d);
            Assert.AreEqual(1, errors.Count, string.Join("; ", errors));
            StringAssert.StartsWith("lane.corridorHalfWidth", errors[0]);
        }

        [Test]
        public void AnOffLaneFactorBelowOneIsRefused()
        {
            var d = TestWorld.LoadDefs();
            d.lane.offLanePathFactor = 0;
            var errors = DefIndex.Validate(d);
            Assert.AreEqual(1, errors.Count, string.Join("; ", errors));
            StringAssert.StartsWith("lane.offLanePathFactor", errors[0]);
        }

        static void OneError(System.Action<GameDefs> bad, string prefix)
        {
            var d = TestWorld.LoadDefs();
            bad(d);
            var errors = DefIndex.Validate(d);
            Assert.AreEqual(1, errors.Count, string.Join("; ", errors));
            StringAssert.StartsWith(prefix, errors[0]);
        }

        [Test] public void AZeroHighNoonStepIsRefused() { OneError(d => d.lane.highNoonStepTicks = 0, "lane.highNoonStepTicks"); }
        [Test] public void SundownBeforeHighNoonIsRefused() { OneError(d => d.lane.sundownTicks = d.lane.highNoonStartTicks, "lane.sundownTicks"); }
        [Test] public void ANegativeShieldStepIsRefused() { OneError(d => d.lane.highNoonShieldStepPercent = -1, "lane.highNoonShieldStepPercent"); }
        [Test] public void ANegativeCreepStepIsRefused() { OneError(d => d.lane.highNoonCreepDamageStepPercent = -1, "lane.highNoonCreepDamageStepPercent"); }
        [Test] public void ANegativeHighNoonStartIsRefused() { OneError(d => d.lane.highNoonStartTicks = -1, "lane.highNoonStartTicks"); }
    }
}
