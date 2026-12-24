using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>What wood, food and gold are good for late in a match: a full store sends out a column of wagons.</summary>
    public class StreamColumnTests
    {
        static Match New(string rules = "stream")
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = rules }, TestWorld.LoadDefs());
        }

        static ColumnRules Rules(Match m) { return m.Defs.houseRules.stream.column; }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        // The town's store of this resource, all but so many units full.
        static void Fill(Match m, int player, Resource r, int free = 0)
        {
            var p = m.State.Players[player];
            int milli = (EconSystem.StorageCap(m.State, m.Defs, player) - free) * 1000;
            if (r == Resource.Food) p.Food = milli; else if (r == Resource.Wood) p.Wood = milli; else p.Gold = milli;
        }

        static int Stock(Match m, int player, Resource r) { var p = m.State.Players[player]; return (r == Resource.Food ? p.Food : r == Resource.Wood ? p.Wood : p.Gold) / 1000; }

        static List<HouseRuleEvent> Columns(Match m) { return m.State.HouseRules.Events.FindAll(e => e.Kind == HouseRuleEventKind.Column); }

        [Test]
        public void AFullStoreSendsAColumnOfWagonsAndPaysForIt([Values(Resource.Food, Resource.Wood, Resource.Gold)] Resource full, [Values(0, 1)] int player)
        {
            var m = New();
            var r = Rules(m);
            Run(m, r.everyTicks); // the next tick is the town's first look into its stores
            Fill(m, player, full, -500); // over: people eat and the shop buys before that look
            m.Tick();
            var column = Columns(m).Single();
            var wagons = m.State.Units.Where(u => u.Def == DefIndex.Unit(m.Defs, r.unit)).ToList();
            Assert.AreEqual(player, column.Player);
            Assert.AreEqual(r.count, column.Gold);
            Assert.AreEqual(r.count, wagons.Count(u => u.Owner == player && u.Lane == column.Hero), "all of them on the trail the news names");
            Assert.AreEqual(r.count, wagons.Count, "and none for the other town");
            Assert.LessOrEqual(Stock(m, player, full), r.store + 600 - r.cost, "the store paid for them (and may have taken in a little)");
        }

        [Test]
        public void NoColumnLeavesInTheFirstHalfMinute()
        {
            var m = New();
            foreach (var x in new[] { Resource.Food, Resource.Wood, Resource.Gold }) Fill(m, 0, x, -500);
            Run(m, Rules(m).everyTicks);
            CollectionAssert.IsEmpty(Columns(m));
        }

        [Test]
        public void TheColumnTakesTheTrailWithTheFewestEnemySoldiers([Values(0, 1, 2)] int quiet)
        {
            var m = New();
            var s = m.State;
            for (int i = 0; i < 6; i++) // two enemies on every trail, one on the quiet one
                if (i != quiet) s.Units.Add(new Unit { Id = 900000 + i, Owner = 1, Def = DefIndex.Unit(m.Defs, "deputy"), Lane = i % 3, Pos = Geo.TileCenter(s.Map.TownHalls[1]), Hp = 5000, MaxHp = 5000, Damage = 1, CooldownTicks = 10 });
            Fill(m, 0, Resource.Wood);
            Run(m, Rules(m).everyTicks + 1);
            Assert.AreEqual(quiet, Columns(m).Single().Hero);
        }

        [Test]
        public void AStoreWithRoomLeftKeepsWhatItHas()
        {
            var m = New();
            Fill(m, 0, Resource.Gold, 200);
            Run(m, Rules(m).everyTicks + 1);
            CollectionAssert.IsEmpty(Columns(m));
            Assert.Greater(Stock(m, 0, Resource.Gold), Rules(m).store - Rules(m).cost, "nothing was paid (the town spends a little by itself)");
        }

        [Test]
        public void ThreeFullStoresSendOneColumnAtATime()
        {
            var m = New();
            var r = Rules(m);
            var all = new[] { Resource.Food, Resource.Wood, Resource.Gold };
            m.Tick();
            for (int n = 1; n <= 3; n++)
            {
                foreach (var x in all) Fill(m, 0, x);
                Run(m, r.everyTicks);
                Assert.AreEqual(n, Columns(m).Count);
                Assert.AreEqual(1, all.Count(x => Stock(m, 0, x) <= r.store - r.cost + 100), "one store pays");
            }
        }

        [Test]
        public void AStoreHoldsTheSameAtEveryHallLevelOnlyInTheCoreGame()
        {
            var core = New();
            var old = New(null);
            for (int tier = 1; tier <= 3; tier++)
            {
                core.State.Tech.Players[0].HallTier = old.State.Tech.Players[0].HallTier = tier;
                Assert.AreEqual(Rules(core).store, EconSystem.StorageCap(core.State, core.Defs, 0));
                Assert.AreEqual(old.Defs.econ.storage.hall[tier - 1], EconSystem.StorageCap(old.State, old.Defs, 0));
            }
            Fill(old, 0, Resource.Wood);
            Run(old, Rules(old).everyTicks + 1);
            CollectionAssert.IsEmpty(Columns(old), "the old game's haulers just wait");
        }

        [Test]
        public void BadNumbersAreCaughtWithAWord()
        {
            string Faults(System.Action<ColumnRules> spoil)
            {
                var d = TestWorld.LoadDefs();
                CollectionAssert.IsEmpty(DefIndex.Validate(d));
                spoil(d.houseRules.stream.column);
                return string.Join("\n", DefIndex.Validate(d));
            }
            StringAssert.Contains("stream.column", Faults(c => c.cost = c.store + 1));
            StringAssert.Contains("stream.column", Faults(c => c.count = 0));
            StringAssert.Contains("stream.column", Faults(c => c.everyTicks = 0));
            StringAssert.Contains("'cart'", Faults(c => c.unit = "cart"));
        }
    }
}
