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
            /// <summary>With fog, so with blind bots.</summary>
            public bool Fog;
            /// <summary>The checksum at each of <see cref="Checkpoints"/>; once the match has ended, the checksum it ended with.</summary>
            public ulong[] Sums;
            /// <summary>The tick the run stopped at: the last checkpoint, or earlier if the match ended.</summary>
            public int EndTick;
            public Winner Winner;
        }

        static Golden Row(MapLayout layout, ulong a, ulong b, ulong c, int endTick, Winner winner, string[] races = null, string weather = null, int seed = DefaultSeed, bool fog = false)
        {
            string name = layout.ToString() + (races != null ? " " + string.Join("/", races) : "") + (weather != null ? " " + weather : "") + (seed != DefaultSeed ? " seed " + seed : "") + (fog ? " fog" : "");
            return new Golden { Name = name, Layout = layout, Seed = seed, Races = races, Weather = weather, Fog = fog, Sums = new[] { a, b, c }, EndTick = endTick, Winner = winner };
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
            Row(MapLayout.Badlands, 2221486510656673364UL, 6247734662927914121UL, 8242624227556939765UL, 9000, Winner.None), // feature-mix: re-recorded (hand-gather: bot hall and wall saving and the Freight Depot; gorge-fix: a lone hero barely hurts towers; land: haulers that no longer freeze, used-up sites keep 15%; cheaper capstones, outposts add 35%)
            Row(MapLayout.Splitwater, 14113428383327139037UL, 16594853730257788546UL, 17956423192126982788UL, 9000, Winner.None), // feature-mix: re-recorded (as Badlands)
            Row(MapLayout.SawtoothGorge, 17593920526692765771UL, 15901836587027830478UL, 13166249160276726602UL, 9000, Winner.None), // feature-mix: re-recorded (as Badlands; gorge-fix: nobody wins by 1294 any more)
            Row(MapLayout.BitterFlats, 6599692755511450576UL, 11250648347367415937UL, 2213407729435230834UL, 9000, Winner.None), // feature-mix: re-recorded (as Badlands)
            Row(MapLayout.CrownMesa, 14447982410535778418UL, 5091122469853225282UL, 11289863106373251774UL, 9000, Winner.None), // feature-mix: re-recorded (as Badlands)
            Row(MapLayout.SawtoothGorge, 5130393005105436414UL, 10548669491538259793UL, 12062175855258843630UL, 9000, Winner.None, seed: 1), // feature-mix: re-recorded (as Badlands)
            Row(MapLayout.Badlands, 2257199159910290660UL, 17624005943036947293UL, 17061992801009720367UL, 9000, Winner.None, new[] { "orc", "glacian" }, "dust"),
            Row(MapLayout.Badlands, 16201819047600655304UL, 4064164514592828642UL, 8002288534160570811UL, 9000, Winner.None, fog: true), // blind bots: a new row, recorded with them // feature-mix: re-recorded (as Badlands)
        };

        [Test] public void EveryTwoSideLayoutKeepsItsChecksum()
        {
            // The weather and hazard maps are still being built (their matches change with every content pass), so
            // only the layouts up to Crown Mesa must have a row for now. Record rows for the rest once they settle.
            foreach (MapLayout layout in System.Enum.GetValues(typeof(MapLayout)))
            {
                if (layout > MapLayout.CrownMesa) continue;
                bool covered = false;
                foreach (var r in Rows) if (r.Layout == layout && r.Races == null && r.Weather == null && !r.Fog && r.Seed == DefaultSeed) covered = true;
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
                if (row.Fog) actual.Append(", fog: true");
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
                races: row.Races, weather: row.Weather, fog: row.Fog) { BotPlaysHuman = true };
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
