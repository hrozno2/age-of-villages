using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Whole bot-versus-bot matches on Badlands with the shipped defs. Sundown guarantees an end; the end tick, winner,
    // Sundown flag and lane towers lost per side are written to the test output. The harness is BotTests.Play's.
    public class BadlandsMatchTests
    {
        const int ThinkInterval = 10;

        static Match NewBadlands(int seed)
        {
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 1 };
            return new Match(setup, TestWorld.LoadDefs());
        }

        // Runs until the match has a winner or passes maxTicks. Each bot thinks every ThinkInterval ticks, from tick 0.
        static void Play(Match m, BotController bot0, BotController bot1, int maxTicks)
        {
            var bots = new[] { bot0, bot1 };
            var buffer = new List<Command>();
            while (m.State.Winner == Winner.None && m.State.Tick <= maxTicks)
            {
                if (m.State.Tick % ThinkInterval == 0)
                    foreach (var bot in bots)
                    {
                        if (bot == null) continue;
                        buffer.Clear();
                        bot.Think(m, buffer);
                        foreach (var c in buffer) m.Enqueue(c);
                    }
                m.Tick();
            }
        }

        // Standing lane towers (not the hall) of this player.
        static int StandingTowers(Match m, int player)
        {
            int count = 0;
            foreach (var b in m.State.Buildings)
            {
                var def = m.Defs.buildings[b.Def];
                if (b.Owner == player && b.Hp > 0 && def.laneTier > 0 && def.id != Placement.TownHallId) count++;
            }
            return count;
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void BotVersusBotOnBadlandsEnds(int seed)
        {
            var m = NewBadlands(seed);
            int sundown = m.Defs.lane.sundownTicks;
            int towers0 = StandingTowers(m, 0), towers1 = StandingTowers(m, 1);
            Play(m, new BotController(0, seed), new BotController(1, seed + 1), sundown);
            int lost0 = towers0 - StandingTowers(m, 0), lost1 = towers1 - StandingTowers(m, 1);
            TestContext.Out.WriteLine("Badlands seed " + seed + ": ended at tick " + m.State.Tick + ", winner " + m.State.Winner
                + ", sundown " + m.State.Lane.Sundown + ", lane towers lost: player 0 " + lost0 + ", player 1 " + lost1);
            Assert.AreNotEqual(Winner.None, m.State.Winner, "seed " + seed + " did not finish");
            Assert.LessOrEqual(m.State.Tick, sundown, "seed " + seed + " ran past Sundown");
        }

        [Test]
        public void BadlandsBotMatchesAreDeterministic()
        {
            var a = NewBadlands(1);
            var b = NewBadlands(1);
            int sundown = a.Defs.lane.sundownTicks;
            Play(a, new BotController(0, 1), new BotController(1, 2), sundown);
            Play(b, new BotController(0, 1), new BotController(1, 2), sundown);
            Assert.AreNotEqual(Winner.None, a.State.Winner, "the match ended");
            Assert.AreEqual(a.State.Tick, b.State.Tick, "end tick");
            Assert.AreEqual(a.State.Winner, b.State.Winner, "winner");
            Assert.AreEqual(a.Checksum(), b.Checksum(), "checksum");
        }

        [Test]
        public void BotThinkNeverChangesTheStateOnBadlands()
        {
            var m = NewBadlands(1);
            var bots = new[] { new BotController(0, 1), new BotController(1, 101) };
            var buffer = new List<Command>();
            int issued = 0;
            for (int t = 0; t < 3000; t++)
            {
                if (t % ThinkInterval == 0)
                    foreach (var bot in bots)
                    {
                        buffer.Clear();
                        ulong before = m.Checksum();
                        bot.Think(m, buffer);
                        Assert.AreEqual(before, m.Checksum(), "tick " + t + ": Think itself changed the state");
                        issued += buffer.Count;
                        foreach (var c in buffer) m.Enqueue(c);
                    }
                m.Tick();
            }
            Assert.Greater(issued, 0, "the bots issued commands");
        }
    }
}
