using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The golden net under the work that takes the game from two sides to several seats with teams: a bot against a
    /// bot on every two-side layout, with the checksum pinned at three ticks. The constants were recorded from the
    /// code as it stood before that work began (2026-12-20). A stage of that work that changes one of them has
    /// changed how a two-side match plays, which none of them may: find the cause, do not edit the constant.
    /// A deliberate rules or balance change does move them; then record them again (the failure message prints the
    /// rows to paste) and say so in the commit.
    /// </summary>
    public class GoldenChecksumTests
    {
        const int DefaultSeed = 20261220;
        static readonly int[] Checkpoints = { 600, 3000, 9000 };

        struct Golden
        {
            public string Name;
            public MapLayout Layout;
            public int Seed;
            public string[] Races;
            public string Weather;
            /// <summary>The checksum at each of <see cref="Checkpoints"/>; once the match has ended, the checksum it ended with.</summary>
            public ulong[] Sums;
            /// <summary>The tick the run stopped at: the last checkpoint, or earlier if the match ended.</summary>
            public int EndTick;
            public Winner Winner;
        }

        static Golden Row(MapLayout layout, ulong a, ulong b, ulong c, int endTick, Winner winner, string[] races = null, string weather = null, int seed = DefaultSeed)
        {
            string name = layout.ToString() + (races != null ? " " + string.Join("/", races) : "") + (weather != null ? " " + weather : "") + (seed != DefaultSeed ? " seed " + seed : "");
            return new Golden { Name = name, Layout = layout, Seed = seed, Races = races, Weather = weather, Sums = new[] { a, b, c }, EndTick = endTick, Winner = winner };
        }

        // One row per MapLayout value, each with the team size a new match in the game uses and comps drawn from the
        // seed, then one Badlands match with a race pair and a weather (the two newest systems). With the default seed
        // the Sawtooth Gorge match ends at tick 1299 (player 1's hall falls that early on some seeds, as the code
        // stood when this was recorded), so a second Sawtooth row with seed 1 covers that map to the last checkpoint.
        // 2026-12-20: the third column recorded again at 8cbd548 (wells and hand gathering had moved it there before the
        // teams merge); the merge with the teams lane gives the same numbers.
        static readonly Golden[] Rows =
        {
            Row(MapLayout.OneLane, 1367037493208979361UL, 13663327235106149990UL, 18057268017654834232UL, 9000, Winner.None),
            Row(MapLayout.ThreeLanes, 15250468892629931973UL, 13041561705259483151UL, 9170347733110945936UL, 9000, Winner.None),
            Row(MapLayout.Badlands, 16084135631097902621UL, 8936906144974517003UL, 12866249634371038908UL, 9000, Winner.None),
            Row(MapLayout.Splitwater, 8856853602160056876UL, 2254675601504541188UL, 18186013045620252198UL, 9000, Winner.None), // map events round: re-recorded (flash flood)
            Row(MapLayout.SawtoothGorge, 12180535581538477904UL, 5277451032975295105UL, 5277451032975295105UL, 1299, Winner.Player0), // map events round: re-recorded (rockslide)
            Row(MapLayout.BitterFlats, 12633555125158665311UL, 15269963433668158144UL, 18418517501209232561UL, 9000, Winner.None),
            Row(MapLayout.CrownMesa, 6113018719887276644UL, 1840445852978037214UL, 8830628141762864009UL, 9000, Winner.None), // map events round: re-recorded (payroll stage)
            Row(MapLayout.SawtoothGorge, 13454347321365210095UL, 1179759451202967260UL, 10176928579870351184UL, 9000, Winner.None, seed: 1), // map events round: re-recorded (rockslide)
            Row(MapLayout.Badlands, 5748931559852418319UL, 2837455094708047174UL, 12161955067530524134UL, 9000, Winner.None, new[] { "orc", "glacian" }, "dust"), // peoples round: the Ruckus and the Ice Galleries are on in this match
        };

        [Test] public void EveryTwoSideLayoutKeepsItsChecksum()
        {
            // The weather and hazard maps are still being built (their matches change with every content pass), so
            // only the layouts up to Crown Mesa must have a row for now. Record rows for the rest once they settle.
            foreach (MapLayout layout in System.Enum.GetValues(typeof(MapLayout)))
            {
                if (layout > MapLayout.CrownMesa) continue;
                bool covered = false;
                foreach (var r in Rows) if (r.Layout == layout && r.Races == null && r.Weather == null && r.Seed == DefaultSeed) covered = true;
                Assert.IsTrue(covered, "no golden row for layout " + layout + ": record one");
            }

            var actual = new StringBuilder();
            bool same = true;
            foreach (var row in Rows)
            {
                var got = Play(row);
                actual.Append("            Row(MapLayout.").Append(row.Layout);
                for (int i = 0; i < got.Sums.Length; i++) actual.Append(", ").Append(got.Sums[i]).Append("UL");
                actual.Append(", ").Append(got.EndTick).Append(", Winner.").Append(got.Winner);
                if (row.Races != null) actual.Append(", new[] { \"").Append(string.Join("\", \"", row.Races)).Append("\" }");
                if (row.Weather != null) actual.Append(", \"").Append(row.Weather).Append('"');
                if (row.Seed != DefaultSeed) actual.Append(", seed: ").Append(row.Seed);
                actual.Append("),\n");
                same &= got.EndTick == row.EndTick && got.Winner == row.Winner;
                for (int i = 0; i < got.Sums.Length; i++) same &= got.Sums[i] == row.Sums[i];
            }
            TestContext.Out.WriteLine(actual.ToString());
            if (same) return;

            // Name the first difference, then show every row as measured.
            foreach (var row in Rows)
            {
                var got = Play(row);
                for (int i = 0; i < Checkpoints.Length; i++)
                    Assert.AreEqual(row.Sums[i], got.Sums[i], row.Name + ": checksum at checkpoint " + Checkpoints[i] + " (the run stopped at tick " + got.EndTick + ")\nmeasured now:\n" + actual);
                Assert.AreEqual(row.EndTick, got.EndTick, row.Name + ": the tick the run stopped at\nmeasured now:\n" + actual);
                Assert.AreEqual(row.Winner, got.Winner, row.Name + ": winner\nmeasured now:\n" + actual);
            }
        }

        // A session with a bot on each side (the enemy bot and the bot that plays the human's side), stepped to the
        // last checkpoint or to the match's end.
        static Golden Play(Golden row)
        {
            var session = new MatchSession(row.Layout, row.Seed, MatchSession.DefaultTeamSize(row.Layout), 0, TestWorld.LoadDefs(),
                races: row.Races, weather: row.Weather) { BotPlaysHuman = true };
            var got = new Golden { Sums = new ulong[Checkpoints.Length] };
            var s = session.Match.State;
            for (int i = 0; i < Checkpoints.Length; i++)
            {
                while (s.Tick < Checkpoints[i] && s.Winner == Winner.None) session.Step();
                got.Sums[i] = session.Match.Checksum();
            }
            got.EndTick = s.Tick;
            got.Winner = s.Winner;
            return got;
        }
    }
}
