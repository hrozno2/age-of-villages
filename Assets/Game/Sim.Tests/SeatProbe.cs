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
            return new Match(new MatchSetup { Map = map, Seed = seed, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
        }
        [Test, Explicit] public void Walks()
        {
            var log = new System.Text.StringBuilder(); var m = New(1, false); var s = m.State; var bots = new[] { new BotController(1, 1), new BotController(0, 1) }; var o = new List<Command>(); var last = new string[2];
            int hd = DefIndex.Building(m.Defs, Placement.TownHallId);
            log.Append("start " + s.Builders[0].Pos.X + "," + s.Builders[0].Pos.Y + " / turned " + (128000 - s.Builders[1].Pos.X) + "," + (128000 - s.Builders[1].Pos.Y) + "\n");
            foreach (var b in s.Buildings) log.Append("  has " + m.Defs.buildings[b.Def].id + " of " + b.Owner + " " + b.Origin.X + "," + b.Origin.Y + "\n");
            while (s.Tick < 400)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0) foreach (var x in bots) { o.Clear(); x.Think(m, o); foreach (var c in o) m.Enqueue(c); }
                m.Tick();
                for (int p = 0; p < 2; p++) { var b = s.Builders[p]; string path = b.Path == null ? "none" : string.Join(" ", b.Path.Select(q => p == 0 ? q : T(q)).Select(q => q.X + "," + q.Y)); if (path != last[p]) log.Append("tick " + s.Tick + " seat " + p + " path (as from the near corner) " + path + "\n"); last[p] = path; }
            }
            Console.WriteLine("## Balance batch walks\n" + log);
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
