using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Objectives lane: bot against bot on Badlands five-a-side, OBJ_SEEDS seeds (default 12) per objective (OBJ_ONLY=id for
    // one). Reports whether matches still end, their mean length, rounds fought and won, and how often the side that won
    // more rounds won the match (target 55-70%). OBJ_NONE=1 adds the same seeds without an objective, for comparison.
    // Run: OBJ_OUT=/path/out.txt Tools/sim-test.sh -c Release --filter ObjectiveMeasureTests
    [Explicit("measuring harness: objectives")]
    public class ObjectiveMeasureTests
    {
        public sealed class Res
        {
            public string Objective;
            public int Seed, Tick, Rounds, NoWinner;
            public Winner Winner;
            public bool Sundown;
            public int[] Wins = new int[2];
            public int Events;
        }

        public static Res Run(string objective, int seed, ObjectiveDefs defs)
        {
            var d = TestWorld.LoadDefs();
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, Objective = objective };
            ObjectiveDefs.Shipped = defs;
            var m = new Match(setup, d);
            var bots = new[] { new BotController(0, seed + 7919), new BotController(1, seed) };
            var buffer = new List<Command>();
            int end = d.lane.sundownTicks + 10;
            var st = m.State.Objective;
            var r = new Res { Objective = objective ?? "none", Seed = seed };
            while (m.State.Winner == Winner.None && m.State.Tick < end)
            {
                if (m.State.Tick % MatchSession.BotThinkInterval == 0)
                    foreach (var b in bots) { buffer.Clear(); b.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
            }
            r.Tick = m.State.Tick;
            r.Winner = m.State.Winner;
            r.Sundown = m.State.Lane.Sundown;
            r.Wins[0] = st.Wins[0]; r.Wins[1] = st.Wins[1];
            r.Rounds = st.Round;
            r.NoWinner = st.Round - st.Wins[0] - st.Wins[1] - (st.Phase == ObjectivePhase.Idle ? 0 : 1);
            r.Events = st.Schedule.Count(e => e.Done);
            return r;
        }

        [Test]
        public void Measure()
        {
            var defs = ObjectiveKit.Load();
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("OBJ_SEEDS"), out int n) ? n : 12;
            string only = Environment.GetEnvironmentVariable("OBJ_ONLY");
            var ids = defs.objectives.Select(o => o.id).Where(id => string.IsNullOrEmpty(only) || id == only).ToList();
            if (Environment.GetEnvironmentVariable("OBJ_NONE") == "1") ids.Add(null);
            var jobs = new List<(string, int)>();
            foreach (var id in ids) for (int seed = 1; seed <= seeds; seed++) jobs.Add((id, seed));
            var results = new Res[jobs.Count];
            Parallel.For(0, jobs.Count, i => results[i] = Run(jobs[i].Item1, jobs[i].Item2, defs));
            var sb = new StringBuilder();
            int allDecided = 0, allAgree = 0;
            foreach (var g in results.GroupBy(x => x.Objective))
            {
                var list = g.ToList();
                int ended = list.Count(x => x.Winner == Winner.Player0 || x.Winner == Winner.Player1);
                int byHall = list.Count(x => (x.Winner == Winner.Player0 || x.Winner == Winner.Player1) && !x.Sundown);
                var decided = list.Where(x => x.Wins[0] != x.Wins[1] && (x.Winner == Winner.Player0 || x.Winner == Winner.Player1)).ToList();
                int agree = decided.Count(x => (x.Wins[0] > x.Wins[1]) == (x.Winner == Winner.Player0));
                allDecided += g.Key == "none" ? 0 : decided.Count; allAgree += g.Key == "none" ? 0 : agree;
                sb.AppendLine(string.Format("{0,-20} ended {1}/{2} (hall {3}), mean {4:0.0} min, rounds {5:0.0}, no-winner rounds {6}, p0 wins {7}, objective winner wins match {8}/{9} ({10:0}%)",
                    g.Key, ended, list.Count, byHall, list.Average(x => x.Tick) / 600.0, list.Average(x => x.Rounds), list.Sum(x => x.NoWinner),
                    list.Count(x => x.Winner == Winner.Player0), agree, decided.Count, decided.Count == 0 ? 0 : 100.0 * agree / decided.Count));
                foreach (var x in list)
                    sb.AppendLine(string.Format("   seed {0,2}: {1} at {2:0.0} min{3}, rounds won {4}-{5} of {6}, events {7}",
                        x.Seed, x.Winner, x.Tick / 600.0, x.Sundown ? " (Sundown)" : "", x.Wins[0], x.Wins[1], x.Rounds, x.Events));
            }
            sb.AppendLine(string.Format("ALL: objective winner wins match {0}/{1} ({2:0}%)", allAgree, allDecided, allDecided == 0 ? 0 : 100.0 * allAgree / allDecided));
            TestContext.WriteLine(sb.ToString());
            var path = Environment.GetEnvironmentVariable("OBJ_OUT");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, sb.ToString());
            ObjectiveDefs.Shipped = null;
        }
    }
}
