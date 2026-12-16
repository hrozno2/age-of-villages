using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The comp-and-town loop, measured (explicit: about a hundred five-against-five Badlands matches). For each comp,
    // one side builds each town focus (or the generic town) against the same comp building the generic town; the side
    // swaps seats between seeds. Then each comp, building its best focus, meets each other comp building its best.
    // Writes a table to the test output; asserts only that matches end.
    [Explicit("long: run with --filter CompHarness")]
    public class CompHarnessTests
    {
        static readonly string[] Comps = { "hardriders", "powdergang", "revival" };
        static readonly string[] Towns = { BotController.Generic, "defensive", "siege", "sustain", "jungle" };
        // COMP_SEEDS overrides the seeds per cell (default 6); the seeds of a cell run in parallel.
        static readonly int Seeds = int.TryParse(System.Environment.GetEnvironmentVariable("COMP_SEEDS"), out var n) && n > 0 ? n : 6;

        sealed class Cell { public int Wins, Games, Halls, Minutes, InWindow, Focus; }

        static Cell Play(string comp, string town, string otherComp, string otherTown)
        {
            var c = new Cell();
            var runs = new BadlandsTeamMeasureTests.Report[Seeds + 1];
            System.Threading.Tasks.Parallel.For(1, Seeds + 1, seed => runs[seed] = seed % 2 == 1
                ? BadlandsTeamMeasureTests.Run(seed, seed, seed + 1, comp, otherComp, town, otherTown)
                : BadlandsTeamMeasureTests.Run(seed, seed + 1, seed, otherComp, comp, otherTown, town));
            for (int seed = 1; seed <= Seeds; seed++)
            {
                bool first = seed % 2 == 1;
                var r = runs[seed];
                Assert.AreNotEqual(Winner.None, r.Winner);
                var mine = first ? Winner.Player0 : Winner.Player1;
                c.Games++;
                if (r.Winner == mine) c.Wins++;
                if (!r.Sundown) c.Halls++;
                int min = r.Tick / 600;
                c.Minutes += min;
                if (!r.Sundown && min >= 15 && min < 35) c.InWindow++;
                c.Focus += first ? r.FocusShare0 : r.FocusShare1;
            }
            return c;
        }

        static string Text(Cell c)
        {
            return (c.Wins + "/" + c.Games).PadRight(5) + " " + (c.Minutes / c.Games + "m").PadRight(4) + " f" + (c.Focus / c.Games + "%").PadRight(5);
        }

        [Test]
        public void EachCompAgainstEachTownFocus()
        {
            var sb = new StringBuilder("\nwins/games, mean minutes, % of match the aimed focus was active; opponent: same comp, generic town\n");
            sb.Append("comp".PadRight(12));
            foreach (var t in Towns) sb.Append(t.PadRight(20));
            sb.Append('\n');
            int halls = 0, window = 0, games = 0;
            foreach (var comp in Comps)
            {
                sb.Append(comp.PadRight(12));
                foreach (var town in Towns)
                {
                    var c = Play(comp, town, comp, BotController.Generic);
                    halls += c.Halls; window += c.InWindow; games += c.Games;
                    sb.Append(Text(c).PadRight(20));
                }
                sb.Append('\n');
            }
            sb.Append("ended by a hall " + halls + "/" + games + ", by a hall in minutes 15-35 " + window + "/" + games + "\n");
            TestContext.Out.Write(sb.ToString());
        }

        [Test]
        public void EachCompWithItsBestTownAgainstEachOther()
        {
            var sb = new StringBuilder("\nrow comp (best focus) vs column comp (best focus): row wins/games, mean minutes\n");
            for (int i = 0; i < Comps.Length; i++)
            {
                sb.Append(Comps[i].PadRight(12));
                for (int j = 0; j < Comps.Length; j++)
                {
                    if (i == j) { sb.Append("-".PadRight(20)); continue; }
                    sb.Append(Text(Play(Comps[i], null, Comps[j], null)).PadRight(20));
                }
                sb.Append('\n');
            }
            TestContext.Out.Write(sb.ToString());
        }
    }
}
