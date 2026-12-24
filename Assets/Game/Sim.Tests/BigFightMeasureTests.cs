using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Big fights: bot against bot, five a side, on any skirmish map, with them ("fights"), with open team calls alone
    // ("calls") or without either ("off"), as a skirmish would set it up. One line a match, written as it ends.
    // BF_MAPS=Badlands,Splitwater (default: all), BF_SEEDS=6, BF_FROM=1, BF_MODES=off,fights, BF_OUT=/path/lines.csv, BF_END=ticks
    // (play only so far; 0: to the end).
    [Explicit("measuring harness: big fights")]
    public class BigFightMeasureTests
    {
        static string EnvS(string k, string def) { var v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? def : v; }

        public const string Head = "mode,map,seed,winner,ticks,sundown,fights12,fights,noWinner,won0,won1,sent0,sent1,clash,deaths0,deaths1,calls0,calls1,kinds";

        static string Play(string mode, MapLayout map, int seed, int end)
        {
            var d = TestWorld.LoadDefs();
            var m = new Match(new MatchSetup
            {
                OldGame = true, Map = MapGenerator.Create(map, seed), Seed = seed, TeamSize = 5,
                Objective = mode == "fights" ? ObjectiveSystem.Fights : null, OpenCalls = mode != "off",
            }, d);
            var bots = new[] { new BotController(0, seed + 7919), new BotController(1, seed) };
            var buffer = new List<Command>();
            var s = m.State;
            var st = s.Objective;
            int cap = end > 0 ? end : d.lane.sundownTicks + 3000, seen = 0, at12 = 0, fights = 0, none = 0, clash = 0;
            var sent = new int[2];
            var kinds = new Dictionary<int, int[]>();
            while (s.Winner == Winner.None && s.Tick < cap)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    foreach (var b in bots) { buffer.Clear(); b.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
                bool fight = st.Phase == ObjectivePhase.Warning || st.Phase == ObjectivePhase.Active;
                if (fight && mode == "fights" && (GroundKit.MapBusy(s) || RandomEvents.Live(s) != null)) clash++;
                for (int n = Math.Max(seen, st.Dropped); n < st.Dropped + st.Events.Count; n++)
                {
                    var e = st.Events[n - st.Dropped];
                    if (e.Kind == ObjectiveEventKind.Start)
                        for (int p = 0; p < 2; p++) if (st.Sent[p] != 0) sent[p]++;
                    if (e.Kind != ObjectiveEventKind.Won) continue;
                    fights++;
                    if (e.Tick <= 7200) at12++;
                    if (e.Player < 0) none++;
                    if (!kinds.TryGetValue(e.Objective, out var k)) kinds[e.Objective] = k = new int[3];
                    k[e.Player < 0 ? 2 : e.Player]++;
                }
                seen = st.Dropped + st.Events.Count;
            }
            var deaths = new int[2];
            foreach (var h in s.Heroes) deaths[h.Owner] += KillCredit.Deaths(s, h);
            return string.Join(",", mode, map, seed, s.Winner == Winner.Player0 ? 0 : s.Winner == Winner.Player1 ? 1 : -1, s.Tick, s.Lane.Sundown ? 1 : 0, at12, fights, none,
                st.Wins[0], st.Wins[1], sent[0], sent[1], clash, deaths[0], deaths[1], s.Support.Sides[0].CallsIssued, s.Support.Sides[1].CallsIssued,
                string.Join(" ", kinds.OrderBy(k => k.Key).Select(k => ObjectiveDefs.Shipped.objectives[k.Key].id + ":" + string.Join("/", k.Value))));
        }

        [Test]
        public void Measure()
        {
            ObjectiveKit.Load();
            int seeds = int.Parse(EnvS("BF_SEEDS", "6")), from = int.Parse(EnvS("BF_FROM", "1")), end = int.Parse(EnvS("BF_END", "0"));
            var maps = EnvS("BF_MAPS", "") == "" ? BigFightTests.Maps().ToArray() : EnvS("BF_MAPS", "").Split(',').Select(n => (MapLayout)Enum.Parse(typeof(MapLayout), n)).ToArray();
            var jobs = new List<(string mode, MapLayout map, int seed)>();
            for (int seed = from; seed < from + seeds; seed++)
                foreach (var map in maps)
                    foreach (var mode in EnvS("BF_MODES", "off,fights").Split(',')) jobs.Add((mode, map, seed));
            string path = EnvS("BF_OUT", "");
            var gate = new object();
            if (path != "" && !File.Exists(path)) File.WriteAllText(path, Head + "\n");
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 2 }, i =>
            {
                var line = Play(jobs[i].mode, jobs[i].map, jobs[i].seed, end);
                lock (gate) { TestContext.Progress.WriteLine(line); if (path != "") File.AppendAllText(path, line + "\n"); }
            });
            ObjectiveDefs.Shipped = null;
        }
    }
}
