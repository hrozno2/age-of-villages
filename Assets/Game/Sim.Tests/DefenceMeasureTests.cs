using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Measuring harness for town defence (Balance3): Badlands 5v5 bot matches, both seats. "shape": drawn comps and
    // income per minute at 10 and 20 minutes; "walldef"/"wallgen": a walled town against the same town without a wall.
    // DEF_SUITE=shape,walldef,wallgen,hold DEF_SEEDS=12 DEF_OUT=file Tools/sim-test.sh -c Release --filter DefenceMeasureTests
    [Explicit("defence harness")]
    public class DefenceMeasureTests
    {
        public sealed class Cfg
        {
            public int Seed, Bot0, Bot1;
            public string Focus0, Focus1;
            public BotWallMode Wall0 = BotWallMode.Default, Wall1 = BotWallMode.Default;
            public bool Hold0 = true, Hold1 = true;
            public string Tag = "";
        }

        public sealed class Res
        {
            public Cfg C;
            public int Tick; public Winner Winner; public bool Sundown;
            public int[] CampsLost = new int[2], CampsBuilt = new int[2], Towers = new int[2], WallLevel = new int[2];
            public int[] Bought = { -1, -1 };
            public int[] Filled15 = new int[2], Owned15 = new int[2], Free15 = new int[2];
            public int[] Slots15 = new int[2], Food15 = new int[2], Wood15 = new int[2], Mil15 = new int[2];
            public long[] CreepIn = new long[2], CreepAll = new long[2], CreepStill = new long[2];
            public int[] Creeps = new int[2], LaneLost = new int[2], Builds15 = new int[2], HeroDeaths = new int[2], Pop15 = new int[2];
            public long[,] Income = new long[2, 6]; // side, [food10, wood10, gold10, food20, wood20, gold20] per minute
        }

        public static Res Run(Cfg c)
        {
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, c.Seed), Seed = c.Seed, TeamSize = 5 };
            var defs = TestWorld.LoadDefs();
            Override(defs);
            var m = new Match(setup, defs);
            var s = m.State;
            var bots = new[] { new BotController(0, c.Bot0) { Focus = c.Focus0 }, new BotController(1, c.Bot1) { Focus = c.Focus1 } };
            bots[0].Walls.Mode = c.Wall0; bots[1].Walls.Mode = c.Wall1;
            HoldHook(bots[0], c.Hold0); HoldHook(bots[1], c.Hold1);
            var r = new Res { C = c };
            var buffer = new List<Command>();
            var known = new Dictionary<int, int>();
            var seen = new HashSet<int>();
            long[] at = new long[6];
            int lastUnit = 0; var wasDead = new bool[s.Heroes.Length];
            int sundown = m.Defs.lane.sundownTicks;
            while (s.Winner == Winner.None && s.Tick <= sundown + 10)
            {
                if (s.Tick % 10 == 0)
                    for (int b = 0; b < 2; b++) { buffer.Clear(); bots[b].Think(m, buffer); foreach (var cmd in buffer) m.Enqueue(cmd); }
                m.Tick();
                foreach (var u in s.Units) if (!u.IsHero && u.Owner >= 0 && u.Owner < 2 && u.Id > lastUnit) { r.Creeps[u.Owner]++; }
                foreach (var u in s.Units) if (u.Id > lastUnit) lastUnit = u.Id;
                for (int i = 0; i < s.Heroes.Length; i++) { bool dead = s.Heroes[i].Mode == HeroMode.Dead; if (dead && !wasDead[i]) r.HeroDeaths[s.Heroes[i].Owner]++; wasDead[i] = dead; }
                if (s.Tick == 9000) for (int p = 0; p < 2; p++) { foreach (var a in s.Players[p].SlotActive) if (a) r.Slots15[p]++; foreach (var bs in s.Players[p].BoardSlots) if (bs != -1) r.Filled15[p]++; for (int ud = 0; ud < m.Defs.units.Count; ud++) r.Owned15[p] += Board.TokensOwned(s, m.Defs, p, ud); r.Free15[p] = s.Players[p].Population - s.Players[p].Enlisted; r.Food15[p] = s.Players[p].Food / 1000; r.Wood15[p] = s.Players[p].Wood / 1000; foreach (var b in s.Buildings) if (b.Owner == p && b.Complete && !string.IsNullOrEmpty(m.Defs.buildings[b.Def].unlocksUnit)) r.Mil15[p]++; r.Pop15[p] = s.Players[p].Population; foreach (var b in s.Buildings) if (b.Owner == p && b.Complete) r.Builds15[p]++; }
                if (s.Tick % 10 == 0)
                    foreach (var u in s.Units)
                    {
                        if (u.IsHero || u.Owner < 0 || u.Owner > 1 || u.Hp <= 0) continue;
                        r.CreepAll[u.Owner]++;
                        if (Walls.Behind(s, m.Defs, u.Owner, u.Pos)) r.CreepIn[u.Owner]++;
                        if (u.TargetEntityId == 0) r.CreepStill[u.Owner]++;
                    }
                if (s.Tick % 10 == 0)
                {
                    seen.Clear();
                    foreach (var b in s.Buildings)
                    {
                        if (!Gathering.IsGatherBuilding(m.Defs, b.Def) || b.Hp <= 0) continue;
                        seen.Add(b.Id);
                        if (b.Complete && !known.ContainsKey(b.Id)) { known[b.Id] = b.Owner; r.CampsBuilt[b.Owner]++; }
                    }
                    foreach (var kv in known.ToList())
                        if (!seen.Contains(kv.Key)) { r.CampsLost[kv.Value]++; known.Remove(kv.Key); }
                }
                foreach (int mark in new[] { 5400, 6000, 11400, 12000 })
                    if (s.Tick == mark)
                    {
                        int k = mark < 7000 ? 0 : 3;
                        for (int p = 0; p < 2; p++)
                            for (int res = 0; res < 3; res++)
                            {
                                long v = s.Gather.Delivered[p * 3 + res];
                                if (mark == 5400 || mark == 11400) r.Income[p, k + res] = -v; else r.Income[p, k + res] += v;
                            }
                    }
            }
            r.Tick = s.Tick; r.Winner = s.Winner; r.Sundown = s.Lane.Sundown;
            for (int p = 0; p < 2; p++) foreach (var site in s.Map.LaneTowers) { }
            foreach (var b in s.Buildings) { }
            for (int p = 0; p < 2; p++) { int n = 0; foreach (var b in s.Buildings) if (b.Owner == p && b.Hp > 0 && m.Defs.buildings[b.Def].laneTier > 0 && m.Defs.buildings[b.Def].id != Placement.TownHallId) n++; r.LaneLost[p] = s.Map.LaneTowers.Length / 2 - n; }
            for (int p = 0; p < 2; p++) { r.WallLevel[p] = FortSystem.WallLevel(s, p); r.Towers[p] = FortSystem.Side(s, p).Lost; }
            foreach (var e in s.Fort.Events) if (e.Kind == FortEventKind.WallBought) r.Bought[e.Player] = e.Tick;
            return r;
        }

        static void HoldHook(BotController b, bool on) { b.GuardsHoldings = on; }

        public static void Override(GameDefs defs)
        {
            var set = Environment.GetEnvironmentVariable("DEF_SET");
            if (string.IsNullOrEmpty(set)) return;
            foreach (var kv in set.Split(';'))
            {
                if (kv.Trim() == "") continue;
                var parts = kv.Split('=');
                var path = parts[0].Trim().Split('.');
                object o = defs;
                for (int i = 0; i < path.Length - 1; i++)
                {
                    var seg = path[i];
                    int idx = -1;
                    if (seg.Contains("[")) { idx = int.Parse(seg.Substring(seg.IndexOf('[') + 1).TrimEnd(']')); seg = seg.Substring(0, seg.IndexOf('[')); }
                    o = o.GetType().GetField(seg).GetValue(o);
                    if (idx >= 0) o = ((System.Collections.IList)o)[idx];
                }
                var last = path[path.Length - 1];
                var v = parts[1].Trim();
                if (last.Contains("["))
                {
                    int li = int.Parse(last.Substring(last.IndexOf('[') + 1).TrimEnd(']'));
                    var list = (System.Collections.Generic.List<int>)o.GetType().GetField(last.Substring(0, last.IndexOf('['))).GetValue(o);
                    list[li] = int.Parse(v);
                    continue;
                }
                var f = o.GetType().GetField(last);
                if (f.FieldType == typeof(int)) f.SetValue(o, int.Parse(v));
                else if (f.FieldType == typeof(bool)) f.SetValue(o, bool.Parse(v));
                else if (f.FieldType == typeof(string)) f.SetValue(o, v);
                else throw new Exception("cannot set " + kv);
            }
        }

        static List<Res> RunAll(List<Cfg> cfgs)
        {
            var res = new Res[cfgs.Count];
            Parallel.For(0, cfgs.Count, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => res[i] = Run(cfgs[i]));
            return res.ToList();
        }

        static int Seeds { get { return int.TryParse(Environment.GetEnvironmentVariable("DEF_SEEDS"), out var x) ? x : 12; } }
        static string M(double ticks) { return (ticks / 600.0).ToString("0.0"); }

        static string Shape(string title, List<Res> rs)
        {
            int n = rs.Count;
            int halls = rs.Count(r => !r.Sundown && r.Winner != Winner.None && r.Winner != Winner.Draw);
            int p0 = rs.Count(r => r.Winner == Winner.Player0), p1 = rs.Count(r => r.Winner == Winner.Player1);
            var inc = new double[6];
            for (int k = 0; k < 6; k++) inc[k] = rs.Where(r => r.Income[0, k] >= 0).Average(r => (r.Income[0, k] + r.Income[1, k]) / 2000.0);
            return "== " + title + " (" + n + ")\n  by hall " + halls + "/" + n + ", length mean " + M(rs.Average(r => r.Tick)) + "m, p0 wins " + p0 + " p1 wins " + p1
                + "\n  camps lost per side " + rs.Average(r => (r.CampsLost[0] + r.CampsLost[1]) / 2.0).ToString("0.00") + " of built " + rs.Average(r => (r.CampsBuilt[0] + r.CampsBuilt[1]) / 2.0).ToString("0.0")
                + "\n  income/min at 10m f/w/g " + inc[0].ToString("0") + "/" + inc[1].ToString("0") + "/" + inc[2].ToString("0")
                + ", at 20m " + inc[3].ToString("0") + "/" + inc[4].ToString("0") + "/" + inc[5].ToString("0") + "\n";
        }

        static string Arm(string title, Action<Cfg, int> subject, Action<Cfg, int> other)
        {
            var cfgs = new List<Cfg>();
            for (int seed = 1; seed <= Seeds; seed++)
                for (int seat = 0; seat < 2; seat++)
                {
                    var c = new Cfg { Seed = seed, Bot0 = seed, Bot1 = seed + 1, Tag = title + " seat" + seat };
                    subject(c, seat); other(c, 1 - seat);
                    cfgs.Add(c);
                }
            var rs = RunAll(cfgs);
            double[] dS = new double[5], dO = new double[5]; double fi0 = 0, fi1 = 0, ow0 = 0, ow1 = 0, fr0 = 0, fr1 = 0, sl0 = 0, sl1 = 0, fo0 = 0, fo1 = 0, wo0 = 0, wo1 = 0, mi0 = 0, mi1 = 0, inS = 0, allS = 0, allO = 0, idS = 0, idO = 0;
            int wins = 0; double lostS = 0, lostO = 0, bought = 0, nb = 0, secLost = 0, incS = 0, incO = 0;
            for (int i = 0; i < rs.Count; i++)
            {
                int seat = i % 2;
                if (rs[i].Winner == (seat == 0 ? Winner.Player0 : Winner.Player1)) wins++;
                lostS += rs[i].CampsLost[seat]; lostO += rs[i].CampsLost[1 - seat];
                if (rs[i].Bought[seat] >= 0) { bought += rs[i].Bought[seat]; nb++; secLost += rs[i].Towers[seat]; }
                int o = 1 - seat; var R = rs[i];
                dS[0] += R.Creeps[seat] * 600.0 / R.Tick; dO[0] += R.Creeps[o] * 600.0 / R.Tick; dS[1] += R.LaneLost[seat]; dO[1] += R.LaneLost[o]; fi0 += R.Filled15[seat]; fi1 += R.Filled15[o]; ow0 += R.Owned15[seat]; ow1 += R.Owned15[o]; fr0 += R.Free15[seat]; fr1 += R.Free15[o]; sl0 += R.Slots15[seat]; sl1 += R.Slots15[o]; fo0 += R.Food15[seat]; fo1 += R.Food15[o]; wo0 += R.Wood15[seat]; wo1 += R.Wood15[o]; mi0 += R.Mil15[seat]; mi1 += R.Mil15[o]; inS += R.CreepIn[seat] * 100.0 / Math.Max(1, R.CreepAll[seat]); allS += R.CreepAll[seat] * 10.0 / R.Tick; allO += R.CreepAll[o] * 10.0 / R.Tick; idS += R.CreepStill[seat] * 100.0 / Math.Max(1, R.CreepAll[seat]); idO += R.CreepStill[o] * 100.0 / Math.Max(1, R.CreepAll[o]);
                dS[2] += R.Builds15[seat]; dO[2] += R.Builds15[o]; dS[3] += R.HeroDeaths[seat]; dO[3] += R.HeroDeaths[o]; dS[4] += R.Pop15[seat]; dO[4] += R.Pop15[o];
                for (int k = 0; k < 3; k++) { incS += Math.Max(0, rs[i].Income[seat, k]); incO += Math.Max(0, rs[i].Income[1 - seat, k]); }
            }
            return title.PadRight(32) + " subject wins " + wins + "/" + rs.Count + ", mean " + M(rs.Average(r => r.Tick)) + "m, by hall "
                + rs.Count(r => !r.Sundown && r.Winner != Winner.None && r.Winner != Winner.Draw) + ", camps lost subject " + (lostS / rs.Count).ToString("0.00") + " other " + (lostO / rs.Count).ToString("0.00")
                + "; subject walled " + nb + " at " + (nb > 0 ? M(bought / nb) : "-") + "m, sections lost " + (nb > 0 ? (secLost / nb).ToString("0") : "-")
                + "\n    creeps/min " + (dS[0] / rs.Count).ToString("0.0") + "/" + (dO[0] / rs.Count).ToString("0.0") + " lanetowers lost " + (dS[1] / rs.Count).ToString("0.0") + "/" + (dO[1] / rs.Count).ToString("0.0")
                + " buildings@15m " + (dS[2] / rs.Count).ToString("0") + "/" + (dO[2] / rs.Count).ToString("0") + " pop@15m " + (dS[4] / rs.Count).ToString("0") + "/" + (dO[4] / rs.Count).ToString("0") + " herodeaths " + (dS[3] / rs.Count).ToString("0.0") + "/" + (dO[3] / rs.Count).ToString("0.0")
                + "; income/min at 10m subject " + (incS / 1000 / rs.Count).ToString("0") + " other " + (incO / 1000 / rs.Count).ToString("0")
                + "\n    creeps alive " + (allS / rs.Count).ToString("0.0") + "/" + (allO / rs.Count).ToString("0.0") + ", subject's behind its wall " + (inS / rs.Count).ToString("0") + "%, no target " + (idS / rs.Count).ToString("0") + "%/" + (idO / rs.Count).ToString("0") + "%"
                + "\n    at 15m: tokens owned " + (ow0 / rs.Count).ToString("0.0") + "/" + (ow1 / rs.Count).ToString("0.0") + " filled " + (fi0 / rs.Count).ToString("0.0") + "/" + (fi1 / rs.Count).ToString("0.0") + " unenlisted people " + (fr0 / rs.Count).ToString("0") + "/" + (fr1 / rs.Count).ToString("0") + "; active slots " + (sl0 / rs.Count).ToString("0.0") + "/" + (sl1 / rs.Count).ToString("0.0") + " military bldgs " + (mi0 / rs.Count).ToString("0.0") + "/" + (mi1 / rs.Count).ToString("0.0")
                + " food " + (fo0 / rs.Count).ToString("0") + "/" + (fo1 / rs.Count).ToString("0") + " wood " + (wo0 / rs.Count).ToString("0") + "/" + (wo1 / rs.Count).ToString("0") + "\n";
        }

        [Test]
        public void Suite()
        {
            string suite = Environment.GetEnvironmentVariable("DEF_SUITE") ?? "shape";
            var sb = new StringBuilder();
            foreach (var part in suite.Split(','))
            {
                switch (part)
                {
                    case "shape":
                    {
                        var l = new List<Cfg>();
                        for (int seed = 1; seed <= Seeds; seed++)
                            for (int seat = 0; seat < 2; seat++) l.Add(new Cfg { Seed = seed + 100 * seat, Bot0 = seed + seat, Bot1 = seed + 1 - seat });
                        sb.Append(Shape("drawn comps, default bots", RunAll(l)));
                        break;
                    }
                    case "walldef":
                        sb.Append(Arm("defensive wall v defensive none", (c, side) => { c.Focus0 = c.Focus1 = "defensive"; if (side == 0) c.Wall0 = BotWallMode.Ring; else c.Wall1 = BotWallMode.Ring; },
                            (c, side) => { if (side == 0) c.Wall0 = BotWallMode.Off; else c.Wall1 = BotWallMode.Off; }));
                        break;
                    case "wallgen":
                        sb.Append(Arm("generic wall v generic none", (c, side) => { c.Focus0 = c.Focus1 = BotController.Generic; if (side == 0) c.Wall0 = BotWallMode.Ring; else c.Wall1 = BotWallMode.Ring; },
                            (c, side) => { if (side == 0) c.Wall0 = BotWallMode.Off; else c.Wall1 = BotWallMode.Off; }));
                        break;
                    case "hold":
                        sb.Append(Arm("holdings v none", (c, side) => { }, (c, side) => { if (side == 0) c.Hold0 = false; else c.Hold1 = false; }));
                        break;
                }
            }
            TestContext.Out.Write(sb.ToString());
            System.IO.File.WriteAllText(Environment.GetEnvironmentVariable("DEF_OUT") ?? "/tmp/def.txt", sb.ToString());
        }
    }
}
