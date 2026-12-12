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

        // The build bar's tabs: each building names its category, and the tabs list them in the design's order.
        [Test]
        public void EachBuildingHasABuildBarCategory()
        {
            var d = TestWorld.LoadDefs();
            string[][] tabs =
            {
                new[] { "house", "saloon", "market" },
                new[] { "farm", "windmill", "sawmill", "goldmine", "generator" },
                new[] { "sheriff", "range", "stable", "teslaworkshop", "smithy" },
                new[] { "watchtower" },
            };
            for (int t = 0; t < tabs.Length; t++)
            {
                var inDefsOrder = new System.Collections.Generic.List<string>();
                foreach (var b in d.buildings)
                    if (b.category == DefIndex.Categories[t] && b.id != Placement.TownHallId) inDefsOrder.Add(b.id);
                CollectionAssert.AreEqual(tabs[t], inDefsOrder, DefIndex.Categories[t]);
            }

            d.buildings[2].category = "Saloons";
            d.buildings[3].category = null;
            Assert.AreEqual(2, DefIndex.Validate(d).Count);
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

        [Test]
        public void TheBuildBarCategoriesAreReadOnly()
        {
            var list = (System.Collections.Generic.IList<string>)DefIndex.Categories;
            string first = list[0];
            try
            {
                Assert.Throws<System.NotSupportedException>(() => list[0] = "Changed");
            }
            finally
            {
                if (list[0] != first) list[0] = first; // keep the shared list intact for later tests if this one fails
            }
        }
    }
}
