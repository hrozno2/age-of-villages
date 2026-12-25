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

        // One row per MapLayout value, each with the team size a new match in the game uses,
        // then one Badlands match with a race pair and a weather (the two newest systems). With the default seed
        // the Sawtooth Gorge match ends at tick 1299 (player 1's hall falls that early on some seeds, as the code
        // stood when this was recorded), so a second Sawtooth row with seed 1 covers that map to the last checkpoint.
        // 2026-12-20: the third column recorded again at 8cbd548 (wells and hand gathering had moved it there before the
        // teams merge); the merge with the teams lane gives the same numbers.
        // 2026-12-25: every row recorded again: the team calls and the comps left the rules and the checksum. These are
        // matches of the old game; they now always play with team.badlandsRoster, with no focus bonus and no calls.
        static readonly Golden[] Rows =
        {
            Row(MapLayout.OneLane, 9800187942678730945UL, 185921137869947462UL, 12887532557596920248UL, 9000, Winner.None),
            Row(MapLayout.ThreeLanes, 10211316373020742373UL, 10050763942164271983UL, 14936200932276124272UL, 9000, Winner.None),
            Row(MapLayout.Badlands, 488167895591691666UL, 15714950260214239772UL, 14942899787645876109UL, 9000, Winner.None),
            Row(MapLayout.Splitwater, 1320344797375760422UL, 16476385185492662585UL, 14844170248739652635UL, 9000, Winner.None),
            Row(MapLayout.SawtoothGorge, 11323240129711182911UL, 10974388436199063206UL, 14404656458857689338UL, 9000, Winner.None),
            Row(MapLayout.BitterFlats, 9019154705324215804UL, 375084226092938748UL, 7853439566206452781UL, 9000, Winner.None),
            Row(MapLayout.CrownMesa, 1729537399276125762UL, 3612439542747796374UL, 10936815757683812203UL, 9000, Winner.None),
            Row(MapLayout.SawtoothGorge, 11282610515609588442UL, 2935714345323997196UL, 17387777640273037713UL, 9000, Winner.None, seed: 1),
            Row(MapLayout.Badlands, 8849667506763877089UL, 17623226203082973636UL, 12491954623175678094UL, 9000, Winner.None, new[] { "orc", "glacian" }, "dust"),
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
                races: row.Races, weather: row.Weather, oldGame: true) { BotPlaysHuman = true };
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
