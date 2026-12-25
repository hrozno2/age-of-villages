using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Sim audit: seat fairness on Badlands, measured. Same comp, same town and same bot seed in both seats, so any
    // split is the seat's. SEAT_SEEDS seeds (default 40) x the three comps = 120 matches; SEAT_VARIANT picks what
    // changes (base, think1 = player 1's bot thinks first, transposed = base terrain, resource points and shop site
    // turned over the main diagonal, so each town's layout sits beside the other trail). SEAT_OUT writes the text.
    // Run: SEAT_VARIANT=base Tools/sim-test.sh -c Release --filter SeatMeasureTests
    [Explicit("measuring harness: seat fairness")]
    public class SeatMeasureTests
    {
        static readonly string[] Comps = { "hardriders", "powdergang", "revival" };

        public sealed class Res { public int Seed, Tick; public string Comp; public int[] Delivered10 = new int[6], Delivered20 = new int[6], Drops = new int[2]; public Winner Winner; public bool Sundown; public string Mirror; }

        static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out var v) ? v : fallback;

        /// <summary>The Badlands map with terrain and resource points turned over the main diagonal (x, y) -> (y, x).</summary>
        public static MapDef Transposed(MapDef map)
        {
            int n = map.Width;
            var t = new Terrain[map.Tiles.Length];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t[y * n + x] = map.Tiles[x * n + y];
            // Lane tower footprints stay where they are: keep their ground clear of forest as the generator does.
            foreach (var site in map.LaneTowers)
                for (int y = site.Origin.Y - 1; y <= site.Origin.Y + 2; y++)
                    for (int x = site.Origin.X - 1; x <= site.Origin.X + 2; x++)
                        if (t[y * n + x] == Terrain.Forest) t[y * n + x] = Terrain.Grass;
            map.Tiles = t;
            if (map.ResourcePoints != null)
                for (int i = 0; i < map.ResourcePoints.Length; i++)
                {
                    var p = map.ResourcePoints[i];
                    p.Pos = new TilePos(p.Pos.Y, p.Pos.X);
                    map.ResourcePoints[i] = p;
                }
            return map;
        }

        /// <summary>Main street's towers stand on opposite sides of the lane for the two towns: puts player 1's at the
        /// anti-diagonal flip of player 0's (the other lanes' already are).</summary>
        public static void FlipTowers(MapDef map)
        {
            int B = map.Width - 1;
            for (int i = 0; i < map.LaneTowers.Length; i++)
            {
                var t = map.LaneTowers[i];
                if (t.Owner != 1) continue;
                var mate = map.LaneTowers.First(o => o.Owner == 0 && o.Lane == t.Lane && o.Tier == t.Tier);
                t.Origin = new TilePos(B - 1 - mate.Origin.Y, B - 1 - mate.Origin.X);
                map.LaneTowers[i] = t;
                for (int y = t.Origin.Y - 1; y <= t.Origin.Y + 2; y++)
                    for (int x = t.Origin.X - 1; x <= t.Origin.X + 2; x++)
                        if (map.Tiles[y * map.Width + x] == Terrain.Forest) map.Tiles[y * map.Width + x] = Terrain.Grass;
            }
        }

        public static Res Full(int seed, string comp, string variant, bool mirrorCheck = false)
        {
            var defs = TestWorld.LoadDefs();
            var map = MapGenerator.Create(MapLayout.Badlands, seed);
            if (variant.Contains("transposed"))
            {
                Transposed(map);
                int sx = defs.shop.siteOffsetX; defs.shop.siteOffsetX = defs.shop.siteOffsetY; defs.shop.siteOffsetY = sx;
            }
            if (variant.Contains("noforest"))
                for (int i = 0; i < map.Tiles.Length; i++) if (map.Tiles[i] == Terrain.Forest) map.Tiles[i] = Terrain.Grass;
            if (variant.Contains("flipmain")) FlipTowers(map);
            if (variant.Contains("nogather")) defs.gather = null;
            var m = new Match(new MatchSetup { OldGame = true, Map = map, Seed = seed, TeamSize = 5, Comps = new[] { comp, comp } }, defs);
            var s = m.State;
            var bots = new[] { new BotController(0, seed), new BotController(1, seed) };
            var order = variant == "think1" ? new[] { 1, 0 } : new[] { 0, 1 };
            var buffer = new List<Command>();
            var r = new Res { Seed = seed, Comp = comp };
            int end = defs.lane.sundownTicks + 10;
            while (s.Winner == Winner.None && s.Tick <= end)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    foreach (int b in order)
                    {
                        buffer.Clear();
                        bots[b].Think(m, buffer);
                        foreach (var c in buffer) m.Enqueue(c);
                    }
                m.Tick();
                if (s.Tick == 6000) Array.Copy(s.Gather.Delivered, r.Delivered10, 6);
                if (s.Tick == 12000) Array.Copy(s.Gather.Delivered, r.Delivered20, 6);
                if (mirrorCheck && r.Mirror == null)
                {
                    var diff = SeatMirror.Diff(m, SeatMirror.Point, townOnly: true);
                    if (diff != null) r.Mirror = "tick " + s.Tick + ": " + diff;
                }
            }
            r.Tick = s.Tick; r.Winner = s.Winner; r.Sundown = s.Lane.Sundown;
            Array.Copy(s.Gather.Drops, r.Drops, 2);
            return r;
        }

        [Test]
        public void SeatSplitIsMeasured()
        {
            string variant = Environment.GetEnvironmentVariable("SEAT_VARIANT") ?? "base";
            int seeds = Env("SEAT_SEEDS", 40), par = Env("SEAT_PAR", 9);
            var cfg = new List<(int seed, string comp)>();
            for (int i = 0; i < seeds; i++) foreach (var c in Comps) cfg.Add((1 + i, c));
            var res = new Res[cfg.Count];
            Parallel.For(0, cfg.Count, new ParallelOptions { MaxDegreeOfParallelism = par }, i => res[i] = Full(cfg[i].seed, cfg[i].comp, variant));
            var sb = new StringBuilder("== seat split, variant " + variant + ", " + res.Length + " matches\n");
            foreach (var c in Comps)
            {
                var rs = res.Where(r => r.Comp == c).ToArray();
                sb.Append("  " + c.PadRight(11) + " p0 " + rs.Count(r => r.Winner == Winner.Player0) + " p1 " + rs.Count(r => r.Winner == Winner.Player1)
                    + " other " + rs.Count(r => r.Winner != Winner.Player0 && r.Winner != Winner.Player1) + "\n");
            }
            int w0 = res.Count(r => r.Winner == Winner.Player0), w1 = res.Count(r => r.Winner == Winner.Player1);
            sb.Append("  all: p0 " + w0 + " p1 " + w1 + " draws " + (res.Length - w0 - w1)
                + "; ended by hall " + res.Count(r => !r.Sundown && (r.Winner == Winner.Player0 || r.Winner == Winner.Player1)) + "/" + res.Length
                + "; mean length " + res.Average(r => r.Tick / 600.0).ToString("0.0") + "m\n");
            for (int k = 0; k < 3; k++)
                sb.Append("  delivered " + "FWG"[k] + " by 10m p0 " + res.Sum(r => (long)r.Delivered10[k]) / 1000 / res.Length + " p1 " + res.Sum(r => (long)r.Delivered10[3 + k]) / 1000 / res.Length
                    + "; by 20m p0 " + res.Sum(r => (long)r.Delivered20[k]) / 1000 / res.Length + " p1 " + res.Sum(r => (long)r.Delivered20[3 + k]) / 1000 / res.Length + "\n");
            sb.Append("  hauler drops p0 " + res.Sum(r => r.Drops[0]) / res.Length + " p1 " + res.Sum(r => r.Drops[1]) / res.Length + " per match\n");
            sb.Append("  results:");
            foreach (var r in res) sb.Append(" " + r.Seed + r.Comp[0] + (r.Winner == Winner.Player0 ? "0" : r.Winner == Winner.Player1 ? "1" : "d"));
            sb.Append('\n');
            Write(sb.ToString());
        }

        // The ladder, rung (a) and up: equal creep groups (no heroes, no bots) meet on main street, which the point
        // mirror maps onto itself. Each configuration plays once (the sim is deterministic) and is checked against
        // its own point mirror every tick.
        [Test]
        public void CreepLadderIsMeasured()
        {
            var sb = new StringBuilder();
            foreach (bool towers in new[] { false, true })
            {
                int w0 = 0, w1 = 0, even = 0, firstSplit = 0, games = 0;
                var notes = new StringBuilder();
                foreach (var unit in new[] { "deputy", "gunslinger", "rider", "sparker" })
                    for (int count = 1; count <= 8; count++)
                        for (int shape = 0; shape < 4; shape++)
                        {
                            var r = Creeps(unit, count, shape, towers);
                            games++;
                            if (r.alive0 > r.alive1 || (r.alive0 == r.alive1 && r.hp0 > r.hp1)) w0++;
                            else if (r.alive1 > r.alive0 || r.hp1 > r.hp0) w1++;
                            else even++;
                            if (r.mirror != null) { firstSplit++; if (notes.Length < 3000) notes.Append("    " + unit + " x" + count + " shape " + shape + ": " + r.mirror + "\n"); }
                        }
                sb.Append("== creeps on main street, towers " + towers + ": " + games + " fights; p0 ahead " + w0 + ", p1 ahead " + w1 + ", even " + even
                    + "; not mirror-exact " + firstSplit + "\n" + notes);
            }
            Write(sb.ToString());
        }

        static (int alive0, int alive1, long hp0, long hp1, string mirror) Creeps(string unit, int count, int shape, bool towers)
        {
            var defs = TestWorld.LoadDefs();
            var map = MapGenerator.Create(MapLayout.Badlands, 1);
            map.LaneTowers = towers ? map.LaneTowers.Where(t => t.Lane == 1).ToArray() : new LaneTowerSite[0];
            map.Camps = new CampSite[0];
            var m = new Match(new MatchSetup { OldGame = true, Map = map, Seed = 1, TeamSize = 5, Comps = new[] { "hardriders", "hardriders" } }, defs);
            TestWorld.NoHeroes(m);
            var s = m.State;
            string mirror = null;
            for (int wave = 0; wave < 6; wave++)
            {
                for (int i = 0; i < count; i++)
                {
                    int dx = shape == 0 ? i % 3 : shape == 1 ? i : shape == 2 ? 0 : i / 2;
                    int dy = shape == 0 ? i / 3 : shape == 1 ? 0 : shape == 2 ? i : i % 2 + i / 2;
                    var t0 = new TilePos(18 + dx, 18 + dy);
                    var a = TestWorld.SpawnUnit(m, 0, unit, t0);
                    var b = TestWorld.SpawnUnit(m, 1, unit, new TilePos(map.Width - 1 - t0.X, map.Height - 1 - t0.Y));
                    a.Lane = b.Lane = 1;
                }
                for (int k = 0; k < 450 && s.Winner == Winner.None; k++)
                {
                    m.Tick();
                    if (mirror == null) { var d = SeatMirror.Diff(m, SeatMirror.Point); if (d != null) mirror = "tick " + s.Tick + ": " + d; }
                }
            }
            for (int k = 0; k < 3000 && s.Winner == Winner.None; k++) m.Tick();
            int a0 = 0, a1 = 0; long h0 = 0, h1 = 0;
            foreach (var u in s.Units) { if (u.Owner == 0) { a0++; h0 += u.Hp; } else if (u.Owner == 1) { a1++; h1 += u.Hp; } }
            foreach (var b in s.Buildings) { if (b.Owner == 0) h0 += b.Hp; else if (b.Owner == 1) h1 += b.Hp; }
            return (a0, a1, h0, h1, mirror);
        }

        // Rung (c): heroes (one per side on main street, or all five), creeps on their lanes, every lane tower, no
        // towns and no bots, on a forest-free Badlands (so the ground is symmetric both ways). Lanes are physical (the
        // same heroes meet in each), so the fair mirror is the reflection over the anti-diagonal (SeatMirror.Flip).
        [Test]
        public void HeroLadderIsMeasured()
        {
            var sb = new StringBuilder();
            foreach (int heroes in new[] { 1, 5 })
            {
                int w0 = 0, w1 = 0, other = 0, split = 0, games = 0; long ticks = 0;
                var notes = new StringBuilder();
                foreach (var comp in Comps)
                    foreach (var unit in new[] { "deputy", "gunslinger", "rider", "sparker" })
                        for (int count = 1; count <= 3; count++)
                        {
                            var r = Heroes(comp, heroes, unit, count);
                            games++; ticks += r.tick;
                            if (r.w == Winner.Player0) w0++; else if (r.w == Winner.Player1) w1++; else other++;
                            if (r.mirror != null) { split++; if (notes.Length < 2500) notes.Append("    " + comp + " " + unit + " x" + count + ": " + r.mirror + "\n"); }
                        }
                sb.Append("== heroes " + heroes + " a side, creeps, towers, no towns: " + games + " matches; p0 " + w0 + " p1 " + w1 + " other " + other
                    + "; mean " + (ticks / games / 600) + "m; not mirror-exact " + split + "\n" + notes);
            }
            Write(sb.ToString());
        }

        static (Winner w, int tick, string mirror) Heroes(string comp, int heroes, string unit, int count)
        {
            var defs = TestWorld.LoadDefs();
            defs.gather = null;
            defs.shop.siteOffsetX = defs.shop.siteOffsetY = -4; // a shop site the anti-diagonal maps onto the other town's
            var map = MapGenerator.Create(MapLayout.Badlands, 1);
            for (int i = 0; i < map.Tiles.Length; i++) if (map.Tiles[i] == Terrain.Forest) map.Tiles[i] = Terrain.Grass;
            int B = map.Width - 1;
            FlipTowers(map);
            if (heroes == 1) map.Camps = new CampSite[0];
            var m = new Match(new MatchSetup { OldGame = true, Map = map, Seed = 1, TeamSize = 5, Comps = new[] { comp, comp } }, defs);
            var s = m.State;
            if (heroes == 1)
            {
                // Keep the first non-roaming main street hero of each side.
                int keep = -1;
                for (int slot = 0; slot < 5 && keep < 0; slot++) { var h = Teams.At(s, 0, slot); if (h.Lane == 1 && defs.heroes[h.Def].id != "outlaw") keep = slot; }
                foreach (var h in s.Heroes)
                {
                    if (h.Slot == keep) continue;
                    s.Units.RemoveAll(u => u.IsHero && u.HeroIndex == h.Index);
                    h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000000000;
                }
            }
            var starts = new[] { new TilePos(12, 18), new TilePos(18, 18), new TilePos(18, 12) };
            string mirror = null;
            while (s.Winner == Winner.None && s.Tick < 30000)
            {
                if (s.Tick % 450 == 0)
                    for (int lane = 0; lane < 3; lane++)
                    {
                        if (heroes == 1 && lane != 1) continue;
                        for (int i = 0; i < count; i++)
                        {
                            var t0 = new TilePos(starts[lane].X + (lane == 0 ? 0 : i), starts[lane].Y + (lane == 0 ? i : 0));
                            var a = TestWorld.SpawnUnit(m, 0, unit, t0);
                            var b = TestWorld.SpawnUnit(m, 1, unit, new TilePos(B - t0.Y, B - t0.X));
                            a.Lane = b.Lane = lane;
                        }
                    }
                m.Tick();
                if (mirror == null) { var d = SeatMirror.Diff(m, SeatMirror.Flip); if (d != null) mirror = "tick " + s.Tick + ": " + d; }
            }
            return (s.Winner, s.Tick, mirror);
        }

        // Rung (d): one full match per comp checked against its point mirror every tick (the town layout is a point
        // mirror while lanes are physical, so this names the first place the two seats stop being mirror images).
        [Test]
        public void FullMatchMirrorIsChecked()
        {
            var sb = new StringBuilder();
            foreach (var c in Comps)
            {
                var r = Full(1, c, Environment.GetEnvironmentVariable("SEAT_VARIANT") ?? "base", mirrorCheck: true);
                sb.Append(c + ": " + r.Winner + " at " + r.Tick + "; first split " + (r.Mirror ?? "none") + "\n");
            }
            Write(sb.ToString());
        }

        static void Write(string text)
        {
            var path = Environment.GetEnvironmentVariable("SEAT_OUT");
            if (!string.IsNullOrEmpty(path)) System.IO.File.AppendAllText(path, text);
            TestContext.Out.WriteLine(text);
        }
    }

    /// <summary>Test-only: compares a match's state with its own mirror image (owners swapped).</summary>
    public static class SeatMirror
    {
        /// <summary>A mirror: positions in milli-tiles, a footprint origin with its size, and a lane.</summary>
        public sealed class Map
        {
            public Func<MapDef, Vec2i, Vec2i> Pos;
            public Func<MapDef, TilePos, int, int, TilePos> Origin;
            public Func<MapDef, int, int> Lane;
        }

        /// <summary>The half turn about the map centre; lane ids turn with it (north trail and south trail swap).</summary>
        public static readonly Map Point = new Map
        {
            Pos = (m, p) => new Vec2i(m.Width * Geo.Tile - p.X, m.Height * Geo.Tile - p.Y),
            Origin = (m, o, w, h) => new TilePos(m.Width - o.X - w, m.Height - o.Y - h),
            Lane = (m, l) => m.Lanes.Length == 0 ? l : m.Lanes.Length - 1 - l,
        };

        /// <summary>The reflection over the anti-diagonal, (x, y) -> (B - y, B - x): it swaps the halls and keeps each lane.</summary>
        public static readonly Map Flip = new Map
        {
            Pos = (m, p) => new Vec2i(m.Width * Geo.Tile - p.Y, m.Height * Geo.Tile - p.X),
            Origin = (m, o, w, h) => new TilePos(m.Width - o.Y - h, m.Height - o.X - w),
            Lane = (m, l) => l,
        };

        /// <summary>Null when the state is its own mirror image; else the first few differences.</summary>
        public static string Diff(Match match, Map mir, bool townOnly = false)
        {
            var s = match.State; var d = match.Defs; var map = s.Map;
            var sb = new StringBuilder();
            var a = s.Players[0]; var b = s.Players[1];
            if (a.Food != b.Food || a.Wood != b.Wood || a.Gold != b.Gold || a.Population != b.Population || a.PopulationCap != b.PopulationCap)
                sb.Append("stock p0 " + a.Food + "/" + a.Wood + "/" + a.Gold + " pop " + a.Population + " vs p1 " + b.Food + "/" + b.Wood + "/" + b.Gold + " pop " + b.Population + "; ");
            if (!townOnly) Compare(sb, "unit", s.Units.Where(u => u.Owner == 0).Select(u => UnitKey(s, u, mir, true)), s.Units.Where(u => u.Owner == 1).Select(u => UnitKey(s, u, mir, false)));
            if (!townOnly) Compare(sb, "neutral", s.Units.Where(u => u.Owner != 0 && u.Owner != 1).Select(u => UnitKey(s, u, mir, true)), s.Units.Where(u => u.Owner != 0 && u.Owner != 1).Select(u => UnitKey(s, u, mir, false)));
            Compare(sb, "building", s.Buildings.Where(x => x.Owner == 0).Select(x => BuildingKey(s, d, x, mir, true)), s.Buildings.Where(x => x.Owner == 1).Select(x => BuildingKey(s, d, x, mir, false)));
            Compare(sb, "hauler", s.Gather.Haulers.Where(x => x.Owner == 0).Select(x => HaulerKey(s, x, mir, true)), s.Gather.Haulers.Where(x => x.Owner == 1).Select(x => HaulerKey(s, x, mir, false)));
            return sb.Length == 0 ? null : sb.ToString();
        }

        static string UnitKey(MatchState s, Unit u, Map mir, bool flip)
        {
            var p = flip ? mir.Pos(s.Map, u.Pos) : u.Pos;
            int lane = flip ? mir.Lane(s.Map, u.Lane) : u.Lane;
            string who = u.IsHero ? "hero" + s.Heroes[u.HeroIndex].Slot + " " + s.Heroes[u.HeroIndex].Mode : "def" + u.Def;
            return who + " L" + lane + " @" + p.X + "," + p.Y + " hp" + u.Hp + "/" + u.MaxHp + " cd" + u.Cooldown;
        }

        static string BuildingKey(MatchState s, GameDefs d, Building b, Map mir, bool flip)
        {
            var def = d.buildings[b.Def];
            var o = flip ? mir.Origin(s.Map, b.Origin, def.width, def.height) : b.Origin;
            int lane = def.laneTier > 0 && def.laneTier < 3 ? (flip ? mir.Lane(s.Map, b.Lane) : b.Lane) : 0;
            return def.id + " L" + lane + " @" + o.X + "," + o.Y + " hp" + b.Hp + " prog" + b.BuildProgress + " w" + b.Workers;
        }

        static string HaulerKey(MatchState s, Hauler h, Map mir, bool flip)
        {
            var p = flip ? mir.Pos(s.Map, h.Pos) : h.Pos;
            return h.Kind + " " + h.State + " @" + p.X + "," + p.Y + " c" + h.Carry;
        }

        static void Compare(StringBuilder sb, string what, IEnumerable<string> mirrored, IEnumerable<string> other)
        {
            var x = mirrored.OrderBy(k => k, StringComparer.Ordinal).ToList();
            var y = other.OrderBy(k => k, StringComparer.Ordinal).ToList();
            var onlyX = x.Except(y).Take(3).ToList();
            var onlyY = y.Except(x).Take(3).ToList();
            if (x.Count == y.Count && onlyX.Count == 0 && onlyY.Count == 0) return;
            sb.Append(what + "s " + x.Count + " vs " + y.Count + ": p0 mirrored [" + string.Join("; ", onlyX) + "] p1 [" + string.Join("; ", onlyY) + "]; ");
        }
    }
}
