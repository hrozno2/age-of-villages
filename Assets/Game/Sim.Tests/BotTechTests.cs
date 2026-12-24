using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The bot buys tech (stream C, task 4): on maps with lanes it fuses tokens and buys hall tiers, Smithy research and
    // military levels, one purchase a think, always leaving a reserve. On the old maps it buys nothing.
    public class BotTechTests
    {
        const int ThinkInterval = 10;

        static Match NewMatch(MapLayout layout = MapLayout.ThreeLanes)
        {
            var m = TestWorld.NewMatch(1, layout);
            TestWorld.NoHeroes(m);
            for (int p = 0; p < 2; p++)
            {
                m.State.Players[p].Population = 40; // direct test write: people to work and to enlist
                m.State.Players[p].PopulationCap = 50;
                m.State.Players[p].WaveCountdown = 1000000; // direct test write: no waves
            }
            return m;
        }

        // Direct test write: a finished, staffed building on free grass in the player's zone, with an empty tile all round.
        static Building Place(Match m, string id, int player = 0)
        {
            var s = m.State;
            var def = m.Defs.buildings[DefIndex.Building(m.Defs, id)];
            for (int y = 1; y + def.height < s.Map.Height; y++)
                for (int x = 1; x + def.width < s.Map.Width; x++)
                    if (Fits(m, player, def, x, y))
                    {
                        var b = TestWorld.CompleteBuilding(m, player, id, x, y);
                        b.Workers = def.workers; // direct test write
                        return b;
                    }
            throw new System.InvalidOperationException("no room for " + id);
        }

        static bool Fits(Match m, int player, BuildingDef def, int x, int y)
        {
            var s = m.State;
            for (int dy = -1; dy <= def.height; dy++)
                for (int dx = -1; dx <= def.width; dx++)
                {
                    var t = new TilePos(x + dx, y + dy);
                    if (s.Occupancy.BuildingAt(t) != 0) return false;
                    bool inside = dx >= 0 && dy >= 0 && dx < def.width && dy < def.height;
                    if (inside && (s.Map.At(t.X, t.Y) != Terrain.Grass || !Placement.InZone(s, m.Defs, player, t))) return false;
                }
            return true;
        }

        static List<Command> Think(Match m, BotController bot)
        {
            var output = new List<Command>();
            bot.Think(m, output);
            return output;
        }

        static T First<T>(List<Command> output) where T : Command
        {
            foreach (var c in output) if (c is T t) return t;
            return null;
        }

        static int Count<T>(List<Command> output) where T : Command
        {
            int n = 0;
            foreach (var c in output) if (c is T) n++;
            return n;
        }

        static void SetLevel(Match m, Building b, int level)
        {
            m.State.Tech.Buildings.Add(new BuildingTech { BuildingId = b.Id, Level = level }); // direct test write
        }

        [Test]
        public void BotBuysNoTechOnTheOldMaps()
        {
            var m = TestWorld.NewMatch(1, MapLayout.ThreeLanes);
            var bot = new BotController(0, 1);
            Assert.IsNull(bot.BuysTech);
            var buffer = new List<Command>();
            while (m.State.Tick < 6000 && m.State.Winner == Winner.None)
            {
                if (m.State.Tick % ThinkInterval == 0)
                {
                    buffer.Clear();
                    bot.Think(m, buffer);
                    foreach (var c in buffer) m.Enqueue(c);
                }
                m.Tick();
            }
            Assert.AreEqual(1, m.State.Tech.Players[0].HallTier);
            foreach (var done in m.State.Tech.Players[0].Done) Assert.IsFalse(done);
            Assert.AreEqual(0, m.State.Tech.Buildings.Count);
        }

        [Test]
        public void BotThinkWithTechNeverChangesTheState()
        {
            var m = TestWorld.NewMatch(1, MapLayout.ThreeLanes);
            var bots = new[] { new BotController(0, 1) { BuysTech = true }, new BotController(1, 2) { BuysTech = true } };
            var buffer = new List<Command>();
            foreach (int at in new[] { 3000, 6000 })
            {
                while (m.State.Tick < at && m.State.Winner == Winner.None)
                {
                    if (m.State.Tick % ThinkInterval == 0)
                        foreach (var bot in bots)
                        {
                            buffer.Clear();
                            bot.Think(m, buffer);
                            foreach (var c in buffer) m.Enqueue(c);
                        }
                    m.Tick();
                }
                ulong before = m.Checksum();
                foreach (var bot in bots) Think(m, bot);
                Assert.AreEqual(before, m.Checksum(), "tick " + at);
            }
        }

        [Test]
        public void BotKeepsAReserve()
        {
            // Town costs 200 wood and 250 gold; the bot also keeps 100 of each.
            var m = NewMatch();
            var bot = new BotController(0, 1) { BuysTech = true };
            TestWorld.Give(m, 0, 1000, 250, 1000);
            Assert.AreEqual(TechResult.Ok, TownTech.CheckTier(m.State, m.Defs, 0));
            Assert.IsNull(First<BuyHallTier>(Think(m, bot)), "wood 250 is under 200 + 100");
            TestWorld.Give(m, 0, 1000, 1000, 340);
            Assert.IsNull(First<BuyHallTier>(Think(m, bot)), "gold 340 is under 250 + 100");
            TestWorld.Give(m, 0, 1000, 300, 350);
            var buy = First<BuyHallTier>(Think(m, bot));
            Assert.IsNotNull(buy);
            Assert.AreEqual(0, buy.Player);
        }

        [Test]
        public void BotFusesWhenThreeMatch()
        {
            var m = NewMatch();
            var bot = new BotController(0, 1) { BuysTech = true };
            TestWorld.Give(m, 0, 1000, 0, 0);
            Place(m, "smithy");
            int deputy = DefIndex.Unit(m.Defs, "deputy");
            var slots = m.State.Players[0].BoardSlots;
            for (int i = 0; i < slots.Length; i++) slots[i] = -1; // direct test write
            slots[2] = slots[4] = slots[9] = deputy; // direct test write
            Assert.AreEqual(TechResult.Ok, Fusion.Check(m.State, m.Defs, 0, 2));
            var fuse = First<FuseTokens>(Think(m, bot));
            Assert.IsNotNull(fuse);
            Assert.AreEqual(2, fuse.Slot, "the lowest slot of the three");
            Assert.AreEqual(1, Count<FuseTokens>(Think(m, bot)));

            slots[9] = -1; // direct test write: only two match
            Assert.IsNull(First<FuseTokens>(Think(m, bot)));
        }

        [Test]
        public void BotFollowsItsList()
        {
            // Tier 2, with too little gold for the 500 + 100 of tier 3.
            var m = NewMatch();
            var bot = new BotController(0, 1) { BuysTech = true };
            m.State.Tech.Players[0].HallTier = 2; // direct test write
            TestWorld.Give(m, 0, 1000, 350, 450);
            var smithy = Place(m, "smithy");
            int weapons1 = TownTech.ResearchIndex(m.Defs, "weapons1"), coats1 = TownTech.ResearchIndex(m.Defs, "coats1");
            m.State.Tech.Players[0].Done[weapons1] = true; // direct test write
            var buy = First<StartResearch>(Think(m, bot));
            Assert.IsNotNull(buy);
            Assert.AreEqual(coats1, buy.Research, "Coats I follows Weapons I");
            Assert.AreEqual(smithy.Id, buy.BuildingId);
            Assert.AreEqual(1, Think(m, bot).FindAll(c => c is StartResearch || c is BuyLevel || c is BuyHallTier).Count);

            // All six done: a level on the lowest-level military building, the earliest built among equals.
            foreach (var id in new[] { "weapons1", "coats1", "weapons2", "coats2", "weapons3", "coats3" })
                m.State.Tech.Players[0].Done[TownTech.ResearchIndex(m.Defs, id)] = true; // direct test write
            var range = Place(m, "range");
            var sheriff = Place(m, "sheriff");
            var stable = Place(m, "stable");
            SetLevel(m, range, 2);
            var level = First<BuyLevel>(Think(m, bot));
            Assert.IsNotNull(level);
            Assert.AreEqual(sheriff.Id, level.BuildingId, "level 1 before level 2, then building order");
            Assert.IsNull(First<StartResearch>(Think(m, bot)));
            Assert.IsNull(First<UpgradeTower>(Think(m, bot)));
            Assert.AreNotEqual(stable.Id, level.BuildingId);
        }

        [Test]
        public void BothBotsGrowAlike()
        {
            var m = TestWorld.NewMatch(1, MapLayout.ThreeLanes);
            var bots = new[] { new BotController(0, 1) { BuysTech = true }, new BotController(1, 1) { BuysTech = true } };
            var buffer = new List<Command>();
            while (m.State.Winner == Winner.None && m.State.Tick < 15000)
            {
                if (m.State.Tick % ThinkInterval == 0)
                    foreach (var bot in bots)
                    {
                        buffer.Clear();
                        bot.Think(m, buffer);
                        foreach (var c in buffer) m.Enqueue(c);
                    }
                m.Tick();
            }
            var counts = new int[2];
            for (int p = 0; p < 2; p++)
            {
                var tp = m.State.Tech.Players[p];
                foreach (var done in tp.Done) if (done) counts[p]++;
                bool leveled = false;
                foreach (var e in m.State.Tech.Buildings)
                {
                    var b = m.State.Buildings.Find(x => x.Id == e.BuildingId);
                    if (b != null && b.Owner == p && e.Level >= 2 && !string.IsNullOrEmpty(m.Defs.buildings[b.Def].unlocksUnit)) leveled = true;
                }
                Assert.GreaterOrEqual(tp.HallTier, 2, "player " + p + " hall tier");
                Assert.GreaterOrEqual(counts[p], 2, "player " + p + " research");
                Assert.IsTrue(leveled, "player " + p + " has a military building at level 2");
            }
            Assert.LessOrEqual(System.Math.Abs(counts[0] - counts[1]), 2);
            TestContext.Out.WriteLine("ended at tick " + m.State.Tick + "; research " + counts[0] + "/" + counts[1]
                + "; tiers " + m.State.Tech.Players[0].HallTier + "/" + m.State.Tech.Players[1].HallTier);
        }

        [Test]
        public void BotBuysTechOnBadlandsByDefault()
        {
            var bot = new BotController(0, 1);
            var badlands = new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1 }, TestWorld.LoadDefs());
            Assert.IsTrue(bot.BuysTechOn(badlands.State));
            Assert.IsFalse(bot.BuysTechOn(TestWorld.NewMatch(1, MapLayout.OneLane).State));
            Assert.IsFalse(bot.BuysTechOn(TestWorld.NewMatch(1, MapLayout.ThreeLanes).State));
            Assert.IsFalse(new BotController(0, 1) { BuysTech = false }.BuysTechOn(badlands.State));
            Assert.IsTrue(new BotController(0, 1) { BuysTech = true }.BuysTechOn(TestWorld.NewMatch(1, MapLayout.OneLane).State));
        }
    }
}
