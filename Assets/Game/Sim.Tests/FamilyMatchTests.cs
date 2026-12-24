using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Maps round: whole bot-versus-bot matches on the Badlands-family layouts, at the shipped team size.
    public class FamilyMatchTests
    {
        const int ThinkInterval = 10;

        static IEnumerable<MapLayout> Family() { return BadlandsFamily.Layouts; }

        static Match New(MapLayout layout, int seed, int teamSize)
        {
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = teamSize };
            return new Match(setup, TestWorld.LoadDefs());
        }

        static void Play(Match m, BotController bot0, BotController bot1, int maxTicks)
        {
            var bots = new[] { bot0, bot1 };
            var buffer = new List<Command>();
            while (m.State.Winner == Winner.None && m.State.Tick <= maxTicks)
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
        }

        [TestCaseSource(nameof(Family))]
        public void TwoHundredSeedsAreSound(MapLayout layout)
        {
            int retried = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var m = MapGenerator.Create(layout, seed);
                Assert.IsTrue(MapCheck.Sound(m, out var why), layout + " seed " + seed + ": " + why);
                if (m.Features.Variant < 0) retried++;
            }
            TestContext.Out.WriteLine(layout + ": 200 seeds sound, " + retried + " fell back to the plain map");
            Assert.LessOrEqual(retried, 10, "too many seeds fell back to the plain map");
        }

        [TestCaseSource(nameof(Family))]
        public void AFiveAsideBotMatchEnds(MapLayout layout)
        {
            var m = New(layout, 1, MatchSession.DefaultTeamSize(layout));
            int sundown = m.Defs.lane.sundownTicks;
            Play(m, new BotController(0, 1), new BotController(1, 2), sundown);
            TestContext.Out.WriteLine(layout + ": ended at tick " + m.State.Tick + ", winner " + m.State.Winner + ", sundown " + m.State.Lane.Sundown);
            Assert.AreNotEqual(Winner.None, m.State.Winner);
            Assert.LessOrEqual(m.State.Tick, sundown);
        }

        [Test]
        public void FamilyBotMatchesAreDeterministic()
        {
            var a = New(MapLayout.Splitwater, 5, 2);
            var b = New(MapLayout.Splitwater, 5, 2);
            int sundown = a.Defs.lane.sundownTicks;
            Play(a, new BotController(0, 1), new BotController(1, 2), sundown);
            Play(b, new BotController(0, 1), new BotController(1, 2), sundown);
            Assert.AreEqual(a.State.Tick, b.State.Tick);
            Assert.AreEqual(a.State.Winner, b.State.Winner);
            Assert.AreEqual(a.Checksum(), b.Checksum());
        }

        // The batch for the report: 12 seeds per layout, five a side. Slow, so run by hand.
        [Test, Explicit("batch for the report")]
        public void TwelveSeedBatch()
        {
            foreach (var layout in Family())
            {
                int w0 = 0, w1 = 0, draws = 0, sundowns = 0; long ticks = 0;
                for (int seed = 1; seed <= 12; seed++)
                {
                    var m = New(layout, seed, MatchSession.DefaultTeamSize(layout));
                    int sundown = m.Defs.lane.sundownTicks;
                    Play(m, new BotController(0, seed), new BotController(1, seed + 1000), sundown);
                    ticks += m.State.Tick;
                    if (m.State.Lane.Sundown) sundowns++;
                    if (m.State.Winner == Winner.Player0) w0++;
                    else if (m.State.Winner == Winner.Player1) w1++;
                    else draws++;
                    TestContext.Out.WriteLine(layout + " seed " + seed + ": tick " + m.State.Tick + " winner " + m.State.Winner + " sundown " + m.State.Lane.Sundown);
                }
                TestContext.Out.WriteLine("== " + layout + ": west " + w0 + ", east " + w1 + ", other " + draws + ", sundowns " + sundowns
                    + ", average " + (ticks / 12) + " ticks (" + (ticks / 12 / 600) + " min)");
            }
        }
    }
}
