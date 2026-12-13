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
    }
}
