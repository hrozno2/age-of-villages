using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Throw-away: watches one hero of a measured match (the seeds and sides of ZzHeroLife). BAL_PROBE=seed.owner.hero.from.to.step,...
    public class ZzHeroProbe
    {
        static readonly MapLayout[] Maps = { MapLayout.Badlands, MapLayout.Splitwater, MapLayout.LongwinterHollow, MapLayout.BitterFlats, MapLayout.AshfallCaldera };
        static readonly string[] Races = { "human", "elf", "orc", "glacian", "ancient_elf", "hag" };

        [Test, Explicit("throw-away probe")]
        public void Probe()
        {
            var asks = (Environment.GetEnvironmentVariable("BAL_PROBE") ?? "").Split(',').Where(x => x.Length > 0).Select(x => x.Split('.')).ToList();
            var texts = new string[asks.Count];
            Parallel.For(0, asks.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k => { texts[k] = One(asks[k]); });
            var path = Environment.GetEnvironmentVariable("BAL_OUT");
            foreach (var t in texts) { if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, t); else TestContext.Progress.WriteLine(t); }
        }

        // What the way fields cost: BAL_COST=seed,seed,... to BAL_TICKS.
        [Test, Explicit("throw-away probe")]
        public void Cost()
        {
            int ticks = int.TryParse(Environment.GetEnvironmentVariable("BAL_TICKS"), out var n) ? n : 9000;
            foreach (var a in (Environment.GetEnvironmentVariable("BAL_COST") ?? "1").Split(','))
            {
                int seed = int.Parse(a), i = seed - 1;
                var map = Maps[i % 5];
                string level = (i + i / 6) % 2 == 0 ? "normal" : "hard";
                var d = SoakHarness.Defs();
                var m = new Match(new MatchSetup { Map = MapGenerator.Create(map, seed), Seed = seed, TeamSize = 5, Races = new[] { Races[i % 6], Races[(i / 6 + i) % 6] }, HouseRules = "stream", Weather = MapCatalog.Weather(d, map), BotLevel = level }, d);
                var s = m.State;
                var bots = new[] { new BotController(1, seed) { Level = level }, new BotController(0, seed + 7919) { Level = level } };
                var buffer = new List<Command>();
                var watch = new System.Diagnostics.Stopwatch();
                double worst = 0; int slow = 0;
                while (s.Winner == Winner.None && s.Tick < ticks)
                {
                    if (s.Tick % MatchSession.BotThinkInterval == 0) foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                    double before = watch.Elapsed.TotalMilliseconds;
                    watch.Start(); m.Tick(); watch.Stop();
                    double took = watch.Elapsed.TotalMilliseconds - before;
                    if (took > worst) worst = took;
                    if (took > 5) slow++;
                }
                var cache = FlowFieldCache.Of(s, d);
                var line = "COST seed " + seed + " " + map + " " + level + " ticks " + s.Tick + " fills " + cache.Fills + " repairs " + cache.Repairs + " settled " + cache.Work.Settled + " ms " + (int)watch.Elapsed.TotalMilliseconds + " slow " + slow + " worst " + worst.ToString("0.0") + " checksum " + m.Checksum() + "\n";
                TestContext.Progress.WriteLine(line);
                var path = Environment.GetEnvironmentVariable("BAL_OUT");
                if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, line);
            }
        }

        static string One(string[] a)
        {
            int seed = int.Parse(a[0]), owner = int.Parse(a[1]), from = int.Parse(a[3]), to = int.Parse(a[4]), step = int.Parse(a[5]);
            string id = a[2];
            var o = new StringBuilder("\n##### " + string.Join(".", a) + "\n");
            int i = seed - 1;
            var map = Maps[i % 5];
            string level = (i + i / 6) % 2 == 0 ? "normal" : "hard";
            var d = SoakHarness.Defs();
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(map, seed), Seed = seed, TeamSize = 5, Races = new[] { Races[i % 6], Races[(i / 6 + i) % 6] }, HouseRules = "stream", Weather = MapCatalog.Weather(d, map), BotLevel = level }, d);
            var s = m.State;
            var bots = new[] { new BotController(1, seed) { Level = level }, new BotController(0, seed + 7919) { Level = level } };
            var buffer = new List<Command>();
            var h = s.Heroes.First(x => x.Owner == owner && d.heroes[x.Def].id == id);
            while (s.Winner == Winner.None && s.Tick < to)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0) foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
                if (s.Tick < from || (s.Tick - from) % step != 0) continue;
                var u = HeroSystem.HeroUnit(s, h); var t = TeamSystem.Of(s, h); var g = WellSystem.Hero(s, h);
                if (u == null) { o.Append(s.Tick).Append(" down ").Append(h.RespawnTicks).Append('\n'); continue; }
                Defence.EnemyInZone(s, d, owner, out var foe);
                bool foes = Defence.EnemyInZone(s, d, owner, out foe);
                o.Append(s.Tick).Append(' ').Append(h.Mode).Append(" at ").Append(P(u.Pos)).Append(" hp ").Append(u.Hp * 100L / u.MaxHp).Append(" walk ").Append(t.HasWalk ? P(t.WalkTo) : "-").Append(" target ").Append(u.TargetEntityId)
                    .Append(" follow ").Append(t.FollowId).Append(" tower ").Append(t.BlockedBy).Append(" lane ").Append(h.Lane).Append(" seek ").Append(g == null ? -1 : g.SeekTicks).Append(" foe ").Append(foes ? P(foe) : "-").Append(" goal ").Append(h.Goal);
                var enemy = foes ? s.Units.FirstOrDefault(e => e.Pos.X == foe.X && e.Pos.Y == foe.Y && e.Owner != owner) : null;
                if (enemy != null) o.Append(" foeUnit ").Append(enemy.IsHero ? "hero" : enemy.Def >= 0 ? d.units[enemy.Def].id : "?").Append(" hp ").Append(enemy.Hp);
                o.Append('\n');
                if ((s.Tick - from) % (step * 10) == 0) Draw(o, s, d, u, t, owner);
            }
            return o.ToString();
        }

        static string P(Vec2i p) { return (p.X / 100 / 10.0) + "," + (p.Y / 100 / 10.0); }

        // The land round the hero: # own building, X enemy building, W wall, G gate, ~ ground nobody walks, H hall, * the hero, @ where it wants to go, s own soldier, e enemy.
        static void Draw(StringBuilder o, MatchState s, GameDefs d, Unit u, TeamHero t, int owner)
        {
            int cx = u.Pos.X / 1000, cy = u.Pos.Y / 1000, r = 13;
            for (int y = cy + r; y >= cy - r; y--)
            {
                o.Append(y.ToString().PadLeft(4)).Append(' ');
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (!s.Map.InBounds(x, y)) { o.Append(' '); continue; }
                    char c = '.';
                    int id = s.Occupancy.BuildingAt(new TilePos(x, y));
                    if (TerrainRules.Blocks(s, new TilePos(x, y))) c = '~';
                    if (id != 0)
                    {
                        var b = s.Buildings.First(z => z.Id == id);
                        c = b.Owner != owner ? 'X' : Walls.IsGateAt(s, x, y) ? 'G' : Walls.IsPieceDef(s, b.Def) ? 'W' : d.buildings[b.Def].id == "townhall" ? 'H' : b.Complete ? '#' : '+';
                    }
                    if (t.HasWalk && t.WalkTo.X / 1000 == x && t.WalkTo.Y / 1000 == y) c = '@';
                    foreach (var q in s.Units) if (q.Hp > 0 && q.Pos.X / 1000 == x && q.Pos.Y / 1000 == y) c = q.Owner == owner ? (q.IsHero ? 'h' : 's') : 'e';
                    if (x == cx && y == cy) c = '*';
                    o.Append(c);
                }
                o.Append('\n');
            }
            o.Append("     from x ").Append(cx - r).Append("; wells:");
            foreach (var b in s.Buildings) if (b.Owner == owner && WellSystem.Of(s, d, b.Def) != null) o.Append(' ').Append(d.buildings[b.Def].id).Append('@').Append(b.Origin.X).Append(',').Append(b.Origin.Y).Append(WellSystem.Ready(d, b) ? "ready" : "");
            o.Append('\n');
        }
    }
}
