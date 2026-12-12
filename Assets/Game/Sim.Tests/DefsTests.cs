using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class DefsTests
    {
        [Test]
        public void DefsFileLoadsAndIsConsistent()
        {
            var d = TestWorld.LoadDefs();
            Assert.AreEqual(15, d.buildings.Count);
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

        // Rules the systems divide by, count down from or loop over must be at least 1.
        [Test]
        public void ValidateReportsNonPositiveRules()
        {
            string[] rules =
            {
                "waveIntervalTicks", "boardRows", "boardCols", "growthThreshold", "starveIntervalTicks", "captureTicks",
                "tokensPerMilitaryBuilding", "builderSpeed", "enemyBuildingPathCost",
                "marketLot", "marketSellGold", "marketBuyGold", "marketCooldownTicks",
            };
            foreach (string name in rules)
                foreach (int value in new[] { 0, -1 })
                {
                    var d = TestWorld.LoadDefs();
                    typeof(RulesDef).GetField(name).SetValue(d.rules, value);
                    var errors = DefIndex.Validate(d);
                    Assert.AreEqual(1, errors.Count, name + " = " + value);
                    StringAssert.Contains(name, errors[0]);
                }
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
