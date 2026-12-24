using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Throw-away, comes out again: how straight soldiers walk on every trail, and whether a hero that stands at the corner of a house holds them up.
    public class ZzWalk
    {
        static readonly string Out = Environment.GetEnvironmentVariable("BAL_OUT") ?? "/tmp/standing.txt";
        static readonly int Part = int.Parse(Environment.GetEnvironmentVariable("PART") ?? "0"), Parts = int.Parse(Environment.GetEnvironmentVariable("PARTS") ?? "1"); // a map or a kind for each machine
        static readonly string[] Names = { "", "old", "2", "3", "3+tile", "tile", "tile+ahead" };
        static readonly MapLayout[] Maps = { MapLayout.Badlands, MapLayout.Splitwater, MapLayout.LongwinterHollow, MapLayout.BitterFlats, MapLayout.AshfallCaldera };

        static Match New(MapLayout map) { return new Match(new MatchSetup { Map = MapGenerator.Create(map, 1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs()); }
        static void Rich(Match m) { foreach (var p in m.State.Players) { p.Wood = p.Gold = p.Food = 5000000; } }

        static Building Put(Match m, int player, string id)
        {
            int def = DefIndex.Building(m.Defs, id);
            var hall = m.State.Map.TownHalls[player];
            for (int r = 4; r < 14; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(m.State, m.Defs, player, def, at) != PlacementResult.Ok) continue;
                        m.Enqueue(new PlaceBuilding { Player = player, Def = def, Origin = at });
                        m.Tick();
                        return m.State.Buildings.Last(b => b.Owner == player && b.Def == def);
                    }
            throw new Exception("no room");
        }

        static bool Off(MatchState s, Unit u, out int piece, out double off, out double along)
        {
            var w = s.Map.Lanes[u.Lane].Waypoints;
            piece = -1; off = 6000; along = 0;
            for (int k = 0; k + 1 < w.Length; k++)
            {
                var a = Geo.TileCenter(w[k]); var b = Geo.TileCenter(w[k + 1]);
                double dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Sqrt(dx * dx + dy * dy), px = u.Pos.X - a.X, py = u.Pos.Y - a.Y, t = (px * dx + py * dy) / l, o = (dx * py - dy * px) / l;
                if (l == 0 || t <= 0 || t >= l || Math.Abs(o) >= Math.Abs(off)) continue;
                off = o; piece = k; along = t;
            }
            return piece >= 0;
        }

        sealed class Track { public int Piece = -1, Dir, Reversals; public double Off, Along, Turn, Side, Way, Miss; public int N; }

        [Test]
        public void Straight()
        {
            var o = new StringWriter();
            foreach (var map in Maps.Where((x, i) => i % Parts == Part))
                for (int rule = 1; rule < Names.Length; rule++)
                {
                    Stream.SideRule = rule;
                    var m = New(map); var s = m.State; Rich(m);
                    var from = new[] { Put(m, 0, "sheriff"), Put(m, 1, "sheriff") };
                    s.HouseRules.Posts.Clear();
                    var kinds = new[] { DefIndex.Unit(m.Defs, "deputy"), DefIndex.Unit(m.Defs, "gatlingwagon"), DefIndex.Unit(m.Defs, "ironwagon") };
                    var ours = new Dictionary<int, Track>();
                    int sent = 0;
                    for (int tick = 0; tick < 1100; tick++)
                    {
                        if (tick % 15 == 0 && sent < 15)
                        {
                            for (int p = 0; p < 2; p++) for (int lane = 0; lane < s.Map.Lanes.Length; lane++) { var u = Stream.Field(s, m.Defs, from[p], lane, kinds[sent % 3]); if (u != null) ours[u.Id] = new Track(); }
                            sent++;
                        }
                        m.Tick();
                        foreach (var u in s.Units)
                        {
                            if (!ours.TryGetValue(u.Id, out var t)) continue;
                            if (u.TargetEntityId != 0 || u.Hp <= 0 || !Off(s, u, out int piece, out double off, out double along)) { t.Piece = -1; continue; }
                            double miss = Math.Abs(off - (u.Id * 7 % 5 - 2) * 700);
                            if (t.Piece == piece)
                            {
                                t.Side += Math.Abs(off - t.Off); t.Way += Math.Abs(along - t.Along); t.Miss += miss; t.N++;
                                // A swing: the other way by more than a tenth of a tile.
                                if (t.Dir >= 0 && off > t.Turn) t.Turn = off; else if (t.Dir <= 0 && off < t.Turn) t.Turn = off;
                                if (t.Dir >= 0 && t.Turn - off > 100) { if (t.Dir > 0) t.Reversals++; t.Dir = -1; t.Turn = off; }
                                else if (t.Dir <= 0 && off - t.Turn > 100) { if (t.Dir < 0) t.Reversals++; t.Dir = 1; t.Turn = off; }
                            }
                            else { t.Dir = 0; t.Turn = off; }
                            t.Piece = piece; t.Off = off; t.Along = along;
                        }
                    }
                    var all = ours.Values.Where(t => t.Way > 5000).ToList();
                    double way = all.Sum(t => t.Way) / 1000;
                    o.WriteLine("WALK " + map + " " + Names[rule] + " soldiers " + all.Count + " tiles " + way.ToString("F0") + " swings/10tiles " + (all.Sum(t => t.Reversals) / way * 10).ToString("F2") + " sideways/tile " + (all.Sum(t => t.Side) / 1000 / way).ToString("F3") + " off own place " + (all.Sum(t => t.Miss) / all.Sum(t => t.N)).ToString("F0") + " speed " + (way * 1000 / all.Sum(t => t.N)).ToString("F1"));
                }
            File.WriteAllText(Out + ".walk", o.ToString());
        }

        [Test]
        public void HeroInTheWay()
        {
            var o = new StringWriter();
            foreach (string kind in new[] { "gatlingwagon", "ironwagon", "deputy" }.Where((x, i) => (i + 5) % Parts == Part))
                for (int rule = 1; rule < Names.Length; rule++)
                {
                    Stream.SideRule = rule;
                    var m = New(MapLayout.Badlands); var s = m.State; Rich(m);
                    foreach (var (id, x, y) in new[] { ("mine", 19, 15), ("house", 21, 13) }) { m.Enqueue(new PlaceBuilding { Player = 0, Def = DefIndex.Building(m.Defs, id), Origin = new TilePos(x, y) }); m.Tick(); }
                    var from = Put(m, 0, "sheriff");
                    s.HouseRules.Posts.Clear();
                    var hero = s.Units.First(u => u.IsHero && u.Owner == 0);
                    int held = 0, all = 0; var where = new List<string>();
                    for (int hx = 18500; hx <= 23500; hx += 500)
                        for (int hy = 11000; hy <= 14000; hy += 500)
                        {
                            if (s.Occupancy.BuildingAt(new TilePos(hx / 1000, hy / 1000)) != 0) continue;
                            var five = new List<Unit>();
                            for (int tick = 0; tick < 500; tick++)
                            {
                                if (tick % 20 == 0 && five.Count < 5) { var u = Stream.Field(s, m.Defs, from, 2, DefIndex.Unit(m.Defs, kind)); u.Pos = new Vec2i(17200, 13900); five.Add(u); }
                                hero.Pos = new Vec2i(hx, hy);
                                m.Tick();
                            }
                            int n = five.Count(u => u.Hp > 0 && u.Pos.X < 23000);
                            held += n; all += 5; if (n > 0) where.Add(hx / 1000.0 + "," + hy / 1000.0 + ":" + n);
                            s.Units.RemoveAll(u => five.Contains(u));
                        }
                    o.WriteLine("HERO " + kind + " " + Names[rule] + " held up " + held + " of " + all + " | " + string.Join(" ", where));
                }
            File.WriteAllText(Out + ".hero", o.ToString());
        }
    }
}
