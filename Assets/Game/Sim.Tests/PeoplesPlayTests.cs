using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// Every people of the core game against itself, the computer on both sides, saved and loaded on the way. In every suite the
    /// first five minutes, each people on one map and every map of the setup page at least once. The long version, every people
    /// on every map and to the end: Tools/cloud-rules.sh &lt;branch&gt; --filter "FullyQualifiedName~PeoplesPlayTests" --set "SOAK_SEEDS=1".
    /// </summary>
    public class PeoplesPlayTests
    {
        static int Env(string name, int fallback) { return int.TryParse(Environment.GetEnvironmentVariable(name), out int n) ? n : fallback; }

        static readonly int Seeds = Env("SOAK_SEEDS", 0), From = Env("SOAK_FROM", 1);

        // By name: the data cannot be read yet when the rows are made.
        internal static readonly string[] Peoples = { StreamRaces.Human, StreamRaces.Elf, StreamRaces.Orc, StreamRaces.Glacian, StreamRaces.AncientElf, StreamRaces.Hag };
        static readonly MapLayout[] Maps = { MapLayout.Badlands, MapLayout.Splitwater, MapLayout.LongwinterHollow, MapLayout.BitterFlats, MapLayout.AshfallCaldera };

        static IEnumerable<TestCaseData> Matches()
        {
            for (int r = 0; r < Peoples.Length; r++)
                for (int k = 0; k < Maps.Length; k++)
                    for (int seed = From; seed < From + Math.Max(1, Seeds); seed++)
                        if (Seeds > 0 || k == r % Maps.Length) yield return new TestCaseData(Peoples[r], Maps[k], seed);
        }

        [Test]
        public void TheRowsNameEveryPeopleAndEveryMapOfTheSetupPage()
        {
            var d = TestWorld.LoadDefs();
            CollectionAssert.AreEquivalent(d.races.races.ConvertAll(r => r.id), Peoples);
            CollectionAssert.AreEquivalent(MapCatalog.Picker(d), Maps);
        }

        [TestCaseSource(nameof(Matches)), Parallelizable(ParallelScope.Children)]
        public void APeopleAgainstItselfPlaysWithoutAFault(string people, MapLayout map, int seed)
        {
            bool toTheEnd = Seeds > 0;
            var d = TestWorld.LoadDefs();
            var match = new MatchSession(map, seed, MatchSession.DefaultTeamSize(map), 0, d, races: new[] { people, people }, weather: MapCatalog.Weather(d, map), houseRules: "stream") { BotPlaysHuman = true };
            var s = match.Match.State;
            while (s.Winner == Winner.None && s.Tick < (toTheEnd ? 36000 : 3000))
            {
                match.Step();
                if (s.Tick % 100 == 0) Invariants.Assert(s, d);
                if (s.Tick == (toTheEnd ? 6000 : 1500)) StreamPeoplesKit.SavesAndPlaysOn(match);
            }
            TestContext.WriteLine(people + " on " + map + ", seed " + seed + ": " + s.Winner + " after " + s.Tick / 600 + " minutes");
            if (toTheEnd) Assert.AreNotEqual(Winner.None, s.Winner, "it ends within the hour");
        }
    }
}
