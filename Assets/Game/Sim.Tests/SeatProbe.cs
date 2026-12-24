using System; using System.Collections.Generic; using System.Linq; using NUnit.Framework;
namespace AgeOfVillages.Sim.Tests
{
    public class SeatProbe
    {
        const int N = 127;
        static TilePos T(TilePos p) { return new TilePos(N - p.X, N - p.Y); }
        static Match New(int seed, bool turned, MapLayout lay = MapLayout.Badlands)
        {
            var map = MapGenerator.Create(lay, seed);
            if (turned)
            {
                Array.Reverse(map.TownHalls);
                foreach (var l in map.Lanes) l.Waypoints = l.Waypoints.Select(T).ToArray(); // each trail still starts at seat 0's town
                map.LaneTowers = map.LaneTowers.Select(x => { x.Origin = new TilePos(N - 1 - x.Origin.X, N - 1 - x.Origin.Y); return x; }).ToArray();
                map.Camps = map.Camps.Select(c => { c.Pos = T(c.Pos); return c; }).ToArray();
                map.ResourcePoints = map.ResourcePoints.Select(c => { c.Pos = T(c.Pos); return c; }).ToArray();
                map.Arroyo = map.Arroyo.Select(T).ToArray();
            }
            var defs = TestWorld.LoadDefs(); if (turned) { defs.shop.siteOffsetX = 5; defs.shop.siteOffsetY = 1; } // the shop behind the far hall
            return new Match(new MatchSetup { Map = map, Seed = seed, TeamSize = 5, HouseRules = "stream" }, defs);
        }
        [Test, Explicit] public void Turn()
        {
            var log = new System.Text.StringBuilder(); int upto = int.Parse(Environment.GetEnvironmentVariable("BAL_TICKS") ?? "3600"), from = int.Parse(Environment.GetEnvironmentVariable("BAL_FROM") ?? "1"), many = int.Parse(Environment.GetEnvironmentVariable("BAL_SEEDS") ?? "1");
            for (int seed = from; seed < from + many; seed++)
            {
                Match a = New(seed, false), b = New(seed, true); var seen = new HashSet<int>(); int shown = 0;
                var ba = new[] { new BotController(1, seed), new BotController(0, seed + 7919) }; var bb = new[] { new BotController(1, seed), new BotController(0, seed + 7919) }; var o = new List<Command>();
                foreach (var u in a.State.Units) b.State.Units.Find(k => k.Id == u.Id).Pos = new Vec2i(128000 - u.Pos.X, 128000 - u.Pos.Y); // the same start
                while (a.State.Tick < upto)
                {
                    foreach (var (m, bs) in new[] { (a, ba), (b, bb) }) if (m.State.Tick % MatchSession.BotThinkInterval == 0) foreach (var x in bs) { o.Clear(); x.Think(m, o); foreach (var c in o) m.Enqueue(c); }
                    a.Tick(); b.Tick(); var of = b.State.Units.ToDictionary(u => u.Id);
                    foreach (var x in a.State.Buildings) { if (seen.Contains(-x.Id)) continue; var y = b.State.Buildings.Find(k => k.Id == x.Id); var bd = a.Defs.buildings[x.Def];
                        string p = y == null ? "none" : a.Defs.buildings[y.Def].id + " " + (128 - bd.width - y.Origin.X) + "," + (128 - bd.height - y.Origin.Y); string q = bd.id + " " + x.Origin.X + "," + x.Origin.Y; if (p != q) { seen.Add(-x.Id); if (shown++ < 16) log.Append("seed " + seed + " tick " + a.State.Tick + " seat " + x.Owner + " building " + q + " turned: " + p + "\n"); } }
                    foreach (var u in a.State.Units) { if (seen.Contains(u.Id) || u.Owner > 1) continue; string who = "seat " + u.Owner + " " + (u.IsHero ? "hero " + a.Defs.heroes[a.State.Heroes[u.HeroIndex].Def].id + " " + a.State.Heroes[u.HeroIndex].Mode : u.Owner < 0 ? "monster" : a.Defs.units[u.Def].id);
                        string p = of.TryGetValue(u.Id, out var w) ? (128000 - w.Pos.X) + "," + (128000 - w.Pos.Y) : "none", q = u.Pos.X + "," + u.Pos.Y; int off = w == null ? 0 : Math.Abs(128000 - w.Pos.X - u.Pos.X) + Math.Abs(128000 - w.Pos.Y - u.Pos.Y);
                        if (w == null || off > 0) { seen.Add(u.Id); if (shown++ < 16) log.Append("seed " + seed + " tick " + a.State.Tick + " " + who + " #" + u.Id + " trail " + u.Lane + " at " + q + " turned: " + p + "\n"); } }
                }
            }
            Console.WriteLine("## Balance batch turn\n" + log);
        }

        [Test, Explicit] public void Builds()
        {
            var log = new System.Text.StringBuilder(); int upto = int.Parse(Environment.GetEnvironmentVariable("BAL_TICKS") ?? "3600"), from = int.Parse(Environment.GetEnvironmentVariable("BAL_FROM") ?? "1"), many = int.Parse(Environment.GetEnvironmentVariable("BAL_SEEDS") ?? "1");
            for (int seed = from; seed < from + many; seed++)
            {
                var lines = new Dictionary<int, string>[4]; var sum = new string[4];
                for (int run = 0; run < 2; run++)
                {
                    var m = New(seed, run == 1); var s = m.State; var bots = new[] { new BotController(1, seed), new BotController(0, seed + 7919) }; var o = new List<Command>();
                    for (int p = 0; p < 2; p++) lines[run * 2 + p] = new Dictionary<int, string>(); var nth = new int[2]; var made = new Dictionary<int, int>(); var done = new HashSet<int>(); foreach (var b in s.Buildings) done.Add(b.Id); var idle = new int[2]; var walk = new int[2]; var was = s.Builders.Select(b => b.Pos).ToArray();
                    while (s.Tick < upto)
                    {
                        if (s.Tick % MatchSession.BotThinkInterval == 0) foreach (var x in bots) { o.Clear(); x.Think(m, o); foreach (var c in o) m.Enqueue(c); }
                        m.Tick();
                        for (int p = 0; p < 2; p++) { if (s.Builders[p].Queue.Count == 0) idle[p]++; else if (s.Builders[p].Pos.X != was[p].X || s.Builders[p].Pos.Y != was[p].Y) walk[p]++; was[p] = s.Builders[p].Pos; }
                        foreach (var b in s.Buildings) { if (!made.ContainsKey(b.Id)) made[b.Id] = s.Tick; if (b.Complete && done.Add(b.Id)) { bool near = (b.Owner == 0) == (run == 0); var bd = m.Defs.buildings[b.Def]; string at = near ? b.Origin.X + "," + b.Origin.Y : (128 - bd.width - b.Origin.X) + "," + (128 - bd.height - b.Origin.Y); lines[run * 2 + b.Owner][nth[b.Owner]++] = bd.id + " " + at + " " + made[b.Id] + "-" + s.Tick; } }
                    }
                    for (int p = 0; p < 2; p++) sum[run * 2 + p] = " people " + s.Players[p].Population + " levels " + s.Heroes.Where(h => h.Owner == p).Sum(h => h.Level) + " builder idle " + idle[p] + " walking " + walk[p] + " buildings " + nth[p];
                }
                for (int p = 0; p < 2; p++) { log.Append("seed " + seed + " seat " + p + "\n   near:" + sum[p == 0 ? 0 : 3] + "\n   far: " + sum[p == 0 ? 2 : 1] + "\n"); if (seed == from) for (int k = 0; k < 14; k++) log.Append("     " + (lines[p == 0 ? 0 : 3].TryGetValue(k, out var n) ? n : "-").PadRight(44) + (lines[p == 0 ? 2 : 1].TryGetValue(k, out var f) ? f : "-") + "\n"); }
            }
            Console.WriteLine("## Balance batch builds\n" + log);
        }
    }
}
