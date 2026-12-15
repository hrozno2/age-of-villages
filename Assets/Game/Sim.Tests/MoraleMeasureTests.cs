using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Morale round harness: Badlands bot matches with morale on and off (morale block removed), measured. Run with
    // --filter MoraleMeasure and a detailed console logger; it asserts only that each match ends.
    public class MoraleMeasureTests
    {
        static string Run(int seed, bool morale)
        {
            var defs = TestWorld.LoadDefs();
            if (!morale) defs.morale = null;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5, seed);
            var bots = new[] { new BotController(0, seed * 3 + 1), new BotController(1, seed * 5 + 2) };
            var buffer = new List<Command>();
            int lo = 0, hi = 0, sundown = m.Defs.lane.sundownTicks;
            while (m.State.Winner == Winner.None && m.State.Tick <= sundown + 10)
            {
                if (m.State.Tick % 10 == 0)
                    foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
                for (int p = 0; p < 2; p++)
                {
                    int t = MoraleSystem.TeamMorale(m.State, p);
                    if (t < lo) lo = t;
                    if (t > hi) hi = t;
                }
            }
            Assert.AreNotEqual(Winner.None, m.State.Winner, "seed " + seed);
            var sb = new StringBuilder();
            sb.Append("seed ").Append(seed).Append(morale ? " morale ON " : " morale off").Append(": ")
              .Append(m.State.Winner).Append(" at ").Append(m.State.Tick / 600).Append("m");
            if (!morale) return sb.ToString();
            int asked = 0, met = 0, ignored = 0;
            foreach (var h in m.State.Morale.Heroes) { asked += h.Asked; met += h.Met; ignored += h.Ignored; }
            var counts = new int[2];
            var kinds = new Dictionary<ChatEvent, int>();
            foreach (var e in m.State.Morale.Chat) { counts[e.Player]++; kinds[e.Event] = (kinds.TryGetValue(e.Event, out int k) ? k : 0) + 1; }
            float minutes = m.State.Tick / 600f;
            sb.Append(" | lines/min p0 ").Append((counts[0] / minutes).ToString("0.0")).Append(" p1 ").Append((counts[1] / minutes).ToString("0.0"))
              .Append(" | asks ").Append(asked).Append(" met ").Append(met).Append(" complaints ").Append(ignored)
              .Append(" | team morale range ").Append(lo).Append("..").Append(hi)
              .Append(" end p0 ").Append(MoraleSystem.TeamMorale(m.State, 0)).Append(" p1 ").Append(MoraleSystem.TeamMorale(m.State, 1))
              .Append(" | lines");
            foreach (var kv in kinds) sb.Append(' ').Append(kv.Key).Append('=').Append(kv.Value);
            return sb.ToString();
        }

        [Test, Explicit("measuring harness")]
        public void MoraleMeasure()
        {
            foreach (int seed in new[] { 1, 2, 3 })
            {
                TestContext.Progress.WriteLine(Run(seed, true));
                TestContext.Progress.WriteLine(Run(seed, false));
            }
        }
    }
}
