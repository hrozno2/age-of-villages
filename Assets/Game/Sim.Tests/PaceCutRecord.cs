using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Throw-away: what six core matches and three old ones do, before and after the pace system is cut.</summary>
    public class PaceCutRecord
    {
        [Test] public void Record()
        {
            var lines = new string[9];
            Parallel.For(0, 9, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => lines[i] = Play(i < 6, i < 6 ? i + 1 : i - 5));
            TestContext.Out.WriteLine(string.Concat(lines));
        }

        static string Play(bool core, int seed)
        {
            var session = new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(), houseRules: core ? "stream" : null) { BotPlaysHuman = true };
            var s = session.Match.State;
            var sb = new StringBuilder();
            string name = "REC " + (core ? "core" : "old") + " seed " + seed + " ";
            void Row(string what)
            {
                sb.Append(name).Append(what).Append(s.Tick);
                for (int p = 0; p < 2; p++) sb.Append(" | p").Append(p).Append(" gold ").Append(s.Players[p].Gold).Append(" wood ").Append(s.Players[p].Wood).Append(" units ").Append(s.Units.Count(u => u.Owner == p));
                sb.Append(" | sum ").Append(session.Match.Checksum()).Append('\n');
            }
            while (s.Winner == Winner.None && s.Tick < 40000) { session.Step(); if (s.Tick % 1000 == 0) Row("tick "); }
            Row("END " + s.Winner + " tick ");
            return sb.ToString();
        }
    }
}
