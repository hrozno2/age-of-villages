using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class DefsTests
    {
        [Test]
        public void DefsFileLoadsAndIsConsistent()
        {
            var d = TestWorld.LoadDefs();
            Assert.AreEqual(14, d.buildings.Count);
            Assert.AreEqual(4, d.units.Count);
            Assert.AreEqual(3, d.traits.Count);
            CollectionAssert.IsEmpty(DefIndex.Validate(d));
        }

        [Test]
        public void ValidateReportsUnknownReferences()
        {
            var d = TestWorld.LoadDefs();
            d.buildings[1].modifiers[0].sourceId = "nope";
            Assert.AreEqual(1, DefIndex.Validate(d).Count);
        }

        [Test]
        public void PoweredTowerSplashRadiusComesFromDefs()
        {
            Assert.AreEqual(1500, TestWorld.LoadDefs().rules.poweredTowerSplashRadius);
        }

        [Test]
        public void UnknownIdReturnsMinusOne()
        {
            Assert.AreEqual(-1, DefIndex.Building(TestWorld.LoadDefs(), "nope"));
        }
    }
}
