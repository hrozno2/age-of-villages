using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Regression tests for the QA findings of 2026-12-13 (docs/superpowers/qa-2026-12-13.md), on five-against-five
    // Badlands bot matches.
    public class QaFixTests
    {
        static Match NewBadlands(int seed)
        {
            var setup = new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5 };
            return new Match(setup, TestWorld.LoadDefs());
        }

        // Plays the two bots (thinking every 10 ticks) up to the tick; onTick runs after every tick.
        static void Play(Match m, BotController a, BotController b, int until, System.Action onTick = null, List<Command> issued = null)
        {
            var buffer = new List<Command>();
            while (m.State.Winner == Winner.None && m.State.Tick < until)
            {
                if (m.State.Tick % 10 == 0)
                    foreach (var bot in new[] { a, b })
                    {
                        buffer.Clear();
                        bot.Think(m, buffer);
                        foreach (var c in buffer) { m.Enqueue(c); if (issued != null) issued.Add(c); }
                    }
                m.Tick();
                onTick?.Invoke();
            }
        }

        static HeroState Outlaw(Match m, int owner)
        {
            foreach (var h in m.State.Heroes)
                if (h.Owner == owner && m.Defs.heroes[h.Def].id == "outlaw") return h;
            return null;
        }

        // I2: seed 1 with bots 2/1 swapped the Outlaw's lane every tick from tick 2695 (p0) and 3053 (p1).
        [Test]
        public void TheOutlawHoldsItsLane()
        {
            var m = NewBadlands(1);
            int swaps = 0;
            var last = new int[2];
            BotController a = new BotController(0, 2), b = new BotController(1, 1);
            Play(m, a, b, 2600);
            for (int p = 0; p < 2; p++) last[p] = Outlaw(m, p).Lane;
            Play(m, a, b, 3200, () =>
            {
                for (int p = 0; p < 2; p++)
                {
                    int lane = Outlaw(m, p).Lane;
                    if (lane != last[p]) swaps++;
                    last[p] = lane;
                }
            });
            Assert.LessOrEqual(swaps, 6, "lane swaps of both Outlaws in ticks 2600..3200");
        }
    }
}
