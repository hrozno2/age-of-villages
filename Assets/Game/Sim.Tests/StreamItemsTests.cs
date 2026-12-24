using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game has no hero gold (the owner's pick, 23 December): the town pays for items, heroes send what
    /// they earn home. The normal game keeps its purses.</summary>
    public class StreamItemsTests
    {
        static Match New(bool core, int seed = 1)
        {
            return new Match(new MatchSetup
            {
                Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = core ? "stream" : null,
            }, TestWorld.LoadDefs());
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        [Test]
        public void TheTownPaysTheWholePriceAndAHeroPaysNothing()
        {
            var m = New(true);
            foreach (var it in m.Defs.shop.items)
            {
                Assert.Greater(it.costGold, 0, it.id);
                Assert.AreEqual(0, it.price + it.costWood, it.id + ": gold from the town, nothing else");
            }
        }

        [Test]
        public void EveryItemSaysItsJobInAFewWordsAndEachPeopleHasOneGoodFirstPick()
        {
            var d = TestWorld.LoadDefs();
            CollectionAssert.IsEmpty(DefIndex.Validate(d));
            d.houseRules.stream.items[0].job = null;
            d.houseRules.stream.items[1].job = "far too many words for a tile";
            d.houseRules.stream.board.builds.First(b => b.firstPick).firstPick = false;
            var errors = DefIndex.Validate(d);
            Assert.AreEqual(2, errors.Count(e => e.Contains("needs a job")), string.Join(", ", errors));
            Assert.IsTrue(errors.Any(e => e.Contains("firstPick")), string.Join(", ", errors));
        }

        [Test]
        public void HeroesCarryNoGoldInTheCoreGameAndTheTownGetsIt()
        {
            var m = New(true);
            var twin = New(true);
            var h = m.State.Heroes.First(x => x.Owner == 0);
            m.Defs.shop.autoReserveGold = twin.Defs.shop.autoReserveGold = 1 << 28; // no item bought this tick, so the gold can be counted
            h.Purse = 300 * 1000; // as a kill or a camp pays it
            m.Tick(); twin.Tick();
            Assert.Less(h.Purse, 1000, "the purse went home (what came in later in the same tick goes the next)");
            Assert.AreEqual(300 * 1000 * m.Defs.houseRules.stream.heroGoldHomePercent / 100, m.State.Players[0].Gold - twin.State.Players[0].Gold, "the town has the hero's gold");
            Run(m, 3000);
            Assert.IsTrue(m.State.Heroes.All(x => x.Purse < 200 * 1000), "no hero saves gold up: at most one tick's earnings");
        }

        [Test]
        public void TheNormalGameKeepsItsPurses()
        {
            var plain = TestWorld.LoadDefs();
            var m = New(false);
            Assert.AreEqual(plain.shop.items[0].price, m.Defs.shop.items[0].price);
            Run(m, 3000);
            Assert.IsTrue(m.State.Heroes.Any(x => x.Purse > 0), "heroes still earn gold of their own");
        }
    }
}
