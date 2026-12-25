using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// SoakTests' runs on the core game as the app ships it: every offered map with its own weather, every pair of peoples.
    /// SOAK_FROM and SOAK_SEEDS pick the matches; 180 seeds in a row meet every map with every pair.
    /// </summary>
    [Explicit("long: in the cloud, --filter FullyQualifiedName~CoreSoakTests --parts 16 --set SOAK_SEEDS=12")]
    public class CoreSoakTests
    {
        static readonly int Longest = SoakTests.Env("SOAK_TICKS", 36600); // Sundown is at 36000
        static readonly int Seeds = SoakTests.Env("SOAK_SEEDS", 4), From = SoakTests.Env("SOAK_FROM", 1), Threads = SoakTests.Env("SOAK_THREADS", 4);
        static readonly string[] Levels = { null, "easy", "newplayer", "hard" };

        static SoakHarness.Spec Spec(int seed)
        {
            var d = SoakHarness.Defs();
            var maps = d.maps.offered; var ids = d.races.races;
            int k = seed - 1, pair = k / maps.Count % (ids.Count * ids.Count);
            var layout = (MapLayout)Enum.Parse(typeof(MapLayout), maps[k % maps.Count]);
            return new SoakHarness.Spec
            {
                Core = true, Layout = layout, Seed = seed, TeamSize = 5, Human = seed % 2, MaxTicks = Longest,
                Races = new[] { ids[pair / ids.Count].id, ids[pair % ids.Count].id }, Weather = MapCatalog.Weather(d, layout),
            };
        }

        static void Run(string name, Action<SoakHarness.Spec> change, bool bare, int replayEvery)
        {
            var specs = new List<SoakHarness.Spec>();
            for (int i = 0; i < Seeds; i++) { var x = Spec(From + i); change(x); specs.Add(x); }
            SoakTests.Soak(name, specs, bare, replayEvery);
        }

        [Test, Order(1)] public void EveryMapWithEveryPeople()
        {
            Run("matrix", x => { if (x.Seed % 6 == 0) { x.SaveChecks = 1; x.TwinTicks = Longest; } }, true, 6);
        }

        [Test, Order(2)] public void IdleHuman()
        {
            Run("idle", x => { x.HumanBot = false; x.BotLevel = Levels[x.Seed % 4]; x.SaveChecks = 1; }, false, 0);
        }

        [Test, Order(3)] public void WildFuzz()
        {
            Run("wild", x => { x.Fuzzer = SoakHarness.Fuzz.Wild; x.FuzzPercent = 30; x.CheckEvery = 5; x.HumanBot = x.Seed % 3 != 0; }, true, 4);
        }

        [Test, Order(4)] public void PlausibleFuzz()
        {
            Run("plausible", x => { x.Fuzzer = SoakHarness.Fuzz.Plausible; x.FuzzPercent = 5 + x.Seed % 3 * 15; x.HumanBot = x.Seed % 4 < 2; x.BotLevel = Levels[x.Seed % 4]; }, true, 4);
        }

        [Test, Order(5)] public void InvalidCommandsLeaveNoTrace()
        {
            var failures = new List<string>();
            Parallel.For(0, Seeds, new ParallelOptions { MaxDegreeOfParallelism = Threads }, i =>
            {
                var x = Spec(From + i); x.Fuzzer = SoakHarness.Fuzz.Wild;
                string why = SoakTests.Lockstep(x, Longest, out int t, out int n);
                if (why != null) lock (failures) failures.Add(x + ": " + why);
                SoakTests.Write("[lockstep] " + (why == null ? "ok   " : "FAIL ") + x + " ticks " + t + " invalid commands " + n + (why == null ? "" : "\n  " + why));
            });
            if (failures.Count > 0) Assert.Fail(string.Join("\n", failures));
        }

        [Test, Order(6)] public void ExtremeStates()
        {
            var failures = new List<string>();
            int kinds = SoakTests.Extremes.Length;
            Parallel.For(0, Seeds * kinds, new ParallelOptions { MaxDegreeOfParallelism = Threads }, i =>
            {
                var x = Spec(From + i / kinds); int kind = i % kinds, at = 1000 + x.Seed * 997 % 20000;
                string tag = x + " at t" + at + ": " + SoakTests.Extremes[kind];
                string why = SoakTests.Extreme(x.Layout, x.Seed, 5, kind, at, 1500, out int played, true, x.Races, x.Weather);
                if (why != null) lock (failures) failures.Add(tag + ": " + why);
                SoakTests.Write("[extreme] " + (why == null ? "ok   " : "FAIL ") + tag + " played " + played + (why == null ? "" : "\n  " + why));
            });
            if (failures.Count > 0) Assert.Fail(string.Join("\n", failures));
        }

        [Test, Order(7)] public void HostileSaves()
        {
            var x = Spec(From * 5 + From % 5); int tick = 1000 + x.Seed * 733 % 1500; // short: a damaged file is played again from the start
            var session = SoakHarness.NewSession(x); session.BotPlaysHuman = true;
            while (session.Match.State.Tick < tick && session.Match.State.Winner == Winner.None) session.Step();
            var rng = new SimRandom((uint)(From * 17 + 3));
            var cases = new List<KeyValuePair<string, string>>(SoakTests.Mutations(SaveFile.From(session).Write(), rng, 12));
            var failures = new List<string>();
            int loaded = 0, refused = 0;
            Parallel.For(0, cases.Count * 2, new ParallelOptions { MaxDegreeOfParallelism = Threads }, k =>
            {
                // Half the files are sealed anew: a wrong seal alone sends the loader to the replay and hides the snapshot's own faults.
                var o = SoakTests.TryLoad(k % 2 == 0 ? cases[k / 2].Value : SaveFile.Reseal(cases[k / 2].Value), 200, k % 4 >= 2);
                lock (failures)
                {
                    if (o.Loaded) loaded++;
                    if (o.Refused) refused++;
                    if (o.Problem == null) return;
                    failures.Add((k % 2 == 0 ? "" : "[resealed] ") + (k % 4 >= 2 ? "[changed defs] " : "") + cases[k / 2].Key + ": " + o.Problem);
                }
            });
            foreach (var f in failures) SoakTests.Write("[hostile] FAIL " + x + " at " + tick + " " + f);
            SoakTests.Write("[hostile] " + x + " at " + tick + ": " + cases.Count + " files twice, " + loaded + " loaded, " + refused + " refused, " + failures.Count + " failed");
            if (failures.Count > 0) Assert.Fail(failures.Count + " failed:\n" + string.Join("\n", failures));
        }
    }
}
