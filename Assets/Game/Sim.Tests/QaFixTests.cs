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
            // Today's five (the Outlaw these fixes are about), as team comps pins for the tests written before it.
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5,
                Comps = new[] { TeamComps.Classic, TeamComps.Classic } };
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

        static bool Calm(HeroMode x)
        {
            return x == HeroMode.Lane || x == HeroMode.Rotate || x == HeroMode.Group || x == HeroMode.Jungle;
        }

        // I3: seed 8 with bots 8/9 had the Outlaws switch between Rotate and Jungle within a few ticks, about ten times by tick 5200.
        [Test]
        public void TheOutlawDoesNotFlickerBetweenCalmModes()
        {
            var m = NewBadlands(8);
            BotController a = new BotController(0, 8), b = new BotController(1, 9);
            var last = new HeroMode[2];
            var since = new int[2];
            int quick = 0;
            Play(m, a, b, 1400);
            for (int p = 0; p < 2; p++) last[p] = Outlaw(m, p).Mode;
            Play(m, a, b, 5200, () =>
            {
                for (int p = 0; p < 2; p++)
                {
                    var mode = Outlaw(m, p).Mode;
                    if (mode == last[p]) continue;
                    if (Calm(mode) && Calm(last[p]) && m.State.Tick - since[p] < 30) quick++;
                    last[p] = mode;
                    since[p] = m.State.Tick;
                }
            });
            Assert.LessOrEqual(quick, 2, "calm-to-calm mode switches of both Outlaws within 30 ticks of the last, ticks 1400..5200");
        }

        // I7: the bot sent all five heroes to Guard on any intruder and back, about 100 to 200 focus commands a match.
        [Test]
        public void TheBotGuardsWithItsNearestHeroesOnly()
        {
            var m = NewBadlands(1);
            BotController a = new BotController(0, 1), b = new BotController(1, 2);
            var issued = new List<Command>();
            int mostGuarding = 0;
            Play(m, a, b, 12000, () =>
            {
                for (int p = 0; p < 2; p++)
                {
                    int guarding = 0;
                    foreach (var h in m.State.Heroes) if (h.Owner == p && h.Focus == HeroFocus.Guard) guarding++;
                    if (guarding > mostGuarding) mostGuarding = guarding;
                }
            }, issued);
            int focus = 0;
            foreach (var c in issued) if (c is SetHeroFocus) focus++;
            Assert.LessOrEqual(mostGuarding, 3, "most heroes of one side on Guard at once");
            Assert.LessOrEqual(focus, 40, "focus commands of both bots in 20 minutes");
        }
    }
}
