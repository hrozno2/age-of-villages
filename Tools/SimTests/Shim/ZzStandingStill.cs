using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Throw-away: bots build both towns, random extra houses go up beside the trails, and every soldier that stands
    // still for more than five seconds without a fight is written down.
    public class ZzStandingStill
    {
        static readonly MapLayout[] Maps = { MapLayout.Badlands, MapLayout.Splitwater, MapLayout.LongwinterHollow, MapLayout.BitterFlats, MapLayout.AshfallCaldera };
        static int Env(string n, int or) { return int.TryParse(Environment.GetEnvironmentVariable(n), out int v) ? v : or; }

        sealed class Seen { public Vec2i At; public int Since, Hp; public bool Counted; }

        [Test]
        public void Count()
        {
            int from = Env("BAL_FROM", 1), seeds = Env("BAL_SEEDS", 1), ticks = Env("BAL_TICKS", 7000);
            var jobs = new List<(MapLayout, int, bool)>();
            for (int s = from; s < from + seeds; s++) foreach (var m in Maps) { jobs.Add((m, s, true)); jobs.Add((m, s, false)); }
            var rows = new ConcurrentBag<string>();
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = Env("BAL_THREADS", 2) }, j => rows.Add(Play(j.Item1, j.Item2, ticks, j.Item3)));
            File.WriteAllText(Environment.GetEnvironmentVariable("BAL_OUT") ?? "/tmp/standing.txt", string.Join("\n", rows.OrderBy(r => r)) + "\n");
        }

        static readonly string[] Races = { "human", "orc", "elf", "glacian", "ancient_elf", "hag" };

        // How far off the middle line of its trail it walks.
        static bool Off(MatchState s, Unit u, out long off)
        {
            off = long.MaxValue;
            if (u.Lane < 0 || u.Lane >= s.Map.Lanes.Length) return false;
            var w = s.Map.Lanes[u.Lane].Waypoints;
            for (int i = 0; i + 1 < w.Length; i++)
            {
                double ax = w[i].X * 1000 + 500, ay = w[i].Y * 1000 + 500, dx = w[i + 1].X * 1000 + 500 - ax, dy = w[i + 1].Y * 1000 + 500 - ay, l = dx * dx + dy * dy;
                double t = Math.Max(0, Math.Min(1, ((u.Pos.X - ax) * dx + (u.Pos.Y - ay) * dy) / l));
                off = Math.Min(off, (long)Math.Sqrt(Math.Pow(ax + t * dx - u.Pos.X, 2) + Math.Pow(ay + t * dy - u.Pos.Y, 2)));
            }
            return off < 6000;
        }

        static string Play(MapLayout layout, int seed, int ticks, bool old)
        {
            var d = TestWorld.LoadDefs();
            Stream.OldSide = old; // this thread's
            var races = new[] { Races[seed % 6], Races[(seed + 1 + seed / 6) % 6] };
            var run = new MatchSession(layout, seed, MatchSession.DefaultTeamSize(layout), 0, d, races: races, weather: MapCatalog.Weather(d, layout), houseRules: "stream") { BotPlaysHuman = true };
            var s = run.Match.State;
            var rnd = new Random(seed * 31 + (int)layout);
            int house = DefIndex.Building(d, "house"), houses = 0;
            var seen = new Dictionary<int, Seen>();
            var stood = new List<string>();
            long soldierTicks = 0, stoodTicks = 0;
            int all = 0, longest = 0, led = 0;
            long marching = 0, across = 0, outer = 0;
            while (s.Tick < ticks && s.Winner == Winner.None)
            {
                if (s.Tick % 150 == 75)
                    for (int p = 0; p < 2; p++)
                    {
                        s.Players[p].Wood += d.buildings[house].costWood * 1000;
                        // Half of them right on a trail, the rest anywhere in the town.
                        var free = new List<TilePos>();
                        var hall = s.Map.TownHalls[p];
                        for (int y = hall.Y - 16; y <= hall.Y + 16; y++)
                            for (int x = hall.X - 16; x <= hall.X + 16; x++)
                                if (Placement.Validate(s, d, p, house, new TilePos(x, y)) == PlacementResult.Ok) free.Add(new TilePos(x, y));
                        var near = free.Where(t => Enumerable.Range(0, s.Map.Lanes.Length).Any(l => LaneCorridor.Contains(s.Map, l, t.X, t.Y, 2))).ToList();
                        var pick = rnd.Next(2) == 0 && near.Count > 0 ? near : free;
                        if (pick.Count == 0) continue;
                        run.Match.Enqueue(new PlaceBuilding { Player = p, Def = house, Origin = pick[rnd.Next(pick.Count)] });
                        houses++;
                    }
                run.Step();
                foreach (var u in s.Units)
                {
                    if (u.IsHero || u.Owner < 0 || u.Owner > 1 || u.Hp <= 0) continue;
                    soldierTicks++;
                    if (!seen.TryGetValue(u.Id, out var k)) { all++; seen[u.Id] = k = new Seen { At = u.Pos, Since = s.Tick, Hp = u.Hp }; }
                    bool fight = u.TargetEntityId != 0 || u.Blocker != 0 || u.StunTicks > 0 || u.Hp < k.Hp;
                    if (!fight) foreach (var o in s.Units) if (o.Hp > 0 && Sides.Hostile(s, o.Owner, u.Owner) && Geo.DistSq(o.Pos, u.Pos) < 6000L * 6000L) { fight = true; break; }
                    k.Hp = u.Hp;
                    if (!fight && s.Tick % 10 == 0 && !Defence.InZone(s, d, u.Owner, u.Pos) && Off(s, u, out long off)) { marching++; across += off; if (off > 1000) outer++; }
                    if (fight || Geo.DistSq(u.Pos, k.At) > 1000L * 1000L) { k.At = u.Pos; k.Since = s.Tick; k.Counted = false; continue; }
                    int still = s.Tick - k.Since;
                    if (still <= 50) continue;
                    if (Formations.PlaceOf(s, u, out _)) { led++; continue; }
                    stoodTicks++;
                    if (still > longest) longest = still;
                    if (k.Counted) continue;
                    k.Counted = true;
                    var t = new TilePos(u.Pos.X / 1000, u.Pos.Y / 1000);
                    int own = 0;
                    for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) if (s.Map.InBounds(t.X + x, t.Y + y) && s.Occupancy.BuildingAt(new TilePos(t.X + x, t.Y + y)) != 0) own++;
                    var f = LaneRoutes.Field(s, d, u.Owner, u.Lane, s.Players[u.Owner].TargetId);
                    var n = f == null ? t : f.Next(t);
                    stood.Add((old ? "before " : "after ") + layout + " s" + seed + " t" + s.Tick + " p" + u.Owner + " " + d.units[u.Def].id + " " + u.Pos.X + "," + u.Pos.Y + " lane " + u.Lane + " next " + (n.X - t.X) + "," + (n.Y - t.Y)
                        + (own > 0 ? " BUILDING" : " open") + (Defence.InZone(s, d, u.Owner, u.Pos) ? " town" : " away") + (f != null && f.Cost(t) == FlowField.Unreachable ? " NOROUTE" : ""));
                }
            }
            return "ROW " + (old ? "before" : "after") + " " + layout + " seed " + seed + " " + races[0] + "-" + races[1] + " walls " + s.Buildings.Count(b => d.buildings[b.Def].id.Contains("wall")) + " marching " + marching + " across " + across + " outer " + outer + " ticks " + s.Tick + " houses " + houses + " soldiers " + all + " soldierTicks " + soldierTicks + " STOOD " + stood.Count + " stoodTicks " + stoodTicks + " longest " + longest + " led " + led
                + string.Concat(stood.Select(x => "\n  " + x));
        }
    }
}
