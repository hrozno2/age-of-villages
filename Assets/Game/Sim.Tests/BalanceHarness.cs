using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// QA round: the balance batch. Plays N seeded bot-against-bot matches on a layout (each side's bot at a level, see
    /// <see cref="BotLevels"/>) and prints one table: win split, match length, per hero and per path pick / win / mark /
    /// full rates, items by minute, hero deaths, gold left unspent, comebacks, lead changes, the first tower and a
    /// snowball score. Run it with Tools/balance.sh (no Unity); the numbers are explained in that script's header.
    /// Public members of the sim only.
    /// </summary>
    public static class BalanceHarness
    {
        public sealed class Spec
        {
            public MapLayout Layout = MapLayout.Badlands;
            public int Seeds = 24, From = 1, TeamSize = 5, Threads = 4;
            /// <summary>Bot levels per seat (null: today's bot). With Swap, odd seeds play the two levels on swapped seats.</summary>
            public string Level0, Level1;
            public bool Swap;
            /// <summary>defs overrides, "path=value;path=value" (see <see cref="Override"/>).</summary>
            public string Set;
            /// <summary>Peoples round: each seat's race id (BAL_RACES=orc,human); null: no races, as before. BAL_SWAP swaps them on odd seeds, as the levels.</summary>
            public string[] Races;
            /// <summary>The Sheriff's Hand (BAL_HAND=1): the four powers on both seats; off: as before.</summary>
            public bool Hand;
            /// <summary>House rules (BAL_RULES=stream), as in <see cref="MatchSetup.HouseRules"/>.</summary>
            public string Rules;
            /// <summary>BAL_TRACE=1: one line a minute for each match, and what each town did in it.</summary>
            public bool Trace;
            public int MaxTicks = 30000;
        }

        public sealed class Hero
        {
            public int Side;
            public string Id, Path;
            public int PickedBy, MarkAt, FullAt, Deaths, Kills, Items;
        }

        public sealed class Match1
        {
            public int Seed, Tick;
            public Winner Winner;
            public bool Sundown;
            public string[] Levels = new string[2];
            public string[] Comps = new string[2];
            public List<Hero> Heroes = new List<Hero>();
            public int[] Deaths = new int[2];
            public int[,] ItemsAt = new int[2, Minutes.Length];
            public long[] BankSum = new long[2]; // town gold, whole units, summed over minute samples
            public int BankSamples;
            /// <summary>Land round: whole units taken from the ground per side (p * 3 + resource), at home and outside, by minute 12 and by the end.</summary>
            public int[] Home12 = new int[6], Away12 = new int[6], HomeEnd = new int[6], AwayEnd = new int[6];
            public int Felled;
            public int[] PurseEnd = new int[2], GoldEnd = new int[2];
            public int FirstTower = -1;
            /// <summary>The tick the first hero carried a completed (tier 3) item.</summary>
            public int FirstItem = -1;
            /// <summary>Heroes at the end by their completed (tier 3) items: 0 to 5.</summary>
            public int[] Completed = new int[6];
            public List<int> Lead = new List<int>(); // networth p0 - p1 per minute
            public List<int> Total = new List<int>();
            public int[] Feasts = new int[2];
            // Pace: per side the opening, the ticks acts 2 and 3 began, masterworks, siege trains, the landmark, hero gold spent on them.
            public string[] Openings = { "-", "-" };
            public string[] Landmarks = { "-", "-" };
            public int[,] ActAt = new int[2, 2];
            public int[] Works = new int[2], Trains = new int[2], Late = new int[2];
            // Peoples round: per seat, the Ruckus meter's peak and roars, slings thrown, Depots standing at the end, freights called.
            /// <summary>Per seat: the people, the build picked on the build board, and what the core game's peoples did.</summary>
            public string[] Race = { "human", "human" }, Build = { "none", "none" };
            public int[] Blown = new int[2], GrovesPlanted = new int[2], GrovesFelled = new int[2], GroveHealed = new int[2];
            public int[] RuckusPeak = new int[2], Roars = new int[2], Slings = new int[2], Depots = new int[2], Freights = new int[2];
            /// <summary>Glacians' galleries, Ancient Elves' sparks and jumps, or the Hag Covens' bargains used; mouths razed.</summary>
            public int[] RaceUses = new int[2], Razed = new int[2];
            /// <summary>The Sheriff's Hand: per seat and power, times used; and the heroes hit and finished by dynamite, and the health healed.</summary>
            public int[,] HandUses = new int[2, HandState.Powers];
            public int[] BlastHit = new int[2], BlastKilled = new int[2], Healed = new int[2];
            // The core game's pace: the picks, the first tick enemy soldiers met, trail towers and hall health (percent) left, the longest
            // stretch in which a town chose nothing (see Choice) and when it began, and the trace.
            public string[] Picks = { "", "" };
            public int FirstFight = -1;
            public int[] TowersLeft = new int[2], HallLeft = new int[2], Quiet = new int[2], QuietAt = new int[2], LastChoice = new int[2];
            public StringBuilder Trace = new StringBuilder();
            /// <summary>For the trace, per side since the last line: damage to its towers, walls and hall, their mending, its soldiers lost, its heroes' ticks dead.</summary>
            public int[] Hurt = new int[2], Mended = new int[2], Lost = new int[2], Dead = new int[2], Spots = new int[2];
            public Dictionary<int, int> Hp = new Dictionary<int, int>();
            public HashSet<int> Alive = new HashSet<int>();
            public Exception Error;
            public int WinnerSide => Winner == Winner.Player0 ? 0 : Winner == Winner.Player1 ? 1 : -1;
        }

        /// <summary>Minutes the item counts are taken at.</summary>
        public static readonly int[] Minutes = { 4, 8, 12, 16, 20 };
        /// <summary>The minute the comeback and snowball scores look at the lead, and the one they compare it with.</summary>
        public const int EarlyMinute = 8, LateMinute = 16;

        static int Env(string name, int fallback) { return int.TryParse(Environment.GetEnvironmentVariable(name), out var n) ? n : fallback; }
        static string EnvS(string name) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? null : v; }

        /// <summary>The spec from BAL_* environment variables (see Tools/balance.sh).</summary>
        public static Spec FromEnv()
        {
            var s = new Spec
            {
                Seeds = Env("BAL_SEEDS", 24), From = Env("BAL_FROM", 1), Threads = Env("BAL_THREADS", 4), TeamSize = Env("BAL_TEAM", 5),
                Level0 = EnvS("BAL_P0"), Level1 = EnvS("BAL_P1"), Swap = Env("BAL_SWAP", 0) != 0, Hand = Env("BAL_HAND", 0) != 0, Rules = EnvS("BAL_RULES"), Set = EnvS("BAL_SET"), Trace = Env("BAL_TRACE", 0) != 0, MaxTicks = Env("BAL_TICKS", 30000),
            };
            var layout = EnvS("BAL_LAYOUT");
            if (layout != null) s.Layout = (MapLayout)Enum.Parse(typeof(MapLayout), layout);
            var races = EnvS("BAL_RACES");
            if (races != null) s.Races = races.Split(',');
            return s;
        }

        public static List<Match1> Run(Spec spec)
        {
            var list = new Match1[spec.Seeds];
            Parallel.For(0, spec.Seeds, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, spec.Threads) }, i =>
            {
                int seed = spec.From + i;
                bool swap = spec.Swap && seed % 2 == 1;
                list[i] = Play(spec, seed, swap ? spec.Level1 : spec.Level0, swap ? spec.Level0 : spec.Level1);
            });
            return list.ToList();
        }

        static int Towers(MatchState s, GameDefs d, int player)
        {
            int n = 0;
            foreach (var b in s.Buildings)
            {
                var def = d.buildings[b.Def];
                if (b.Owner == player && b.Hp > 0 && def.laneTier > 0 && def.id != Placement.TownHallId) n++;
            }
            return n;
        }

        /// <summary>A side's worth, in gold: hero items at their price, 100 a hero kill, 300 an enemy lane tower down.</summary>
        static int Worth(MatchState s, GameDefs d, int p, int enemyTowersAtStart)
        {
            int w = 0;
            foreach (var h in s.Heroes)
            {
                if (h.Owner != p) continue;
                foreach (var it in h.Items) w += d.shop.items[it].price;
                w += 100 * KillCredit.Kills(s, h);
            }
            w += 300 * (enemyTowersAtStart - Towers(s, d, 1 - p));
            return w;
        }

        // A choice a player would notice making, as one word; null for the rest (trails, workers, the shop's own buying).
        static string Choice(MatchState s, GameDefs d, Command c)
        {
            if (c is PlaceBuilding b) { string id = d.buildings[b.Def].id; return id == "house" ? null : "+" + id; }
            if (c is BuyLevel l) { var at = s.Buildings.Find(x => x.Id == l.BuildingId); return at == null ? null : "^" + d.buildings[at.Def].id; }
            if (c is PickBuild || c is PickBranch || c is PickPerk) return "PICK";
            if (c is BuyUpgrade u) return "*" + d.houseRules.stream.upgrades[u.Upgrade].id;
            if (c is SendAll a) return "ALL" + a.Lane;
            return c is BuyHallTier ? "HALL" : null;
        }

        static void Note(Match1 r, MatchState s, GameDefs d, Command c, List<string>[] did)
        {
            string what = Choice(s, d, c);
            if (what == null) return;
            did[c.Player].Add(what);
            if (what.StartsWith("ALL")) return;
            int gap = s.Tick - r.LastChoice[c.Player];
            if (gap > r.Quiet[c.Player]) { r.Quiet[c.Player] = gap; r.QuietAt[c.Player] = r.LastChoice[c.Player]; }
            r.LastChoice[c.Player] = s.Tick;
        }

        static string PicksOf(MatchState s, GameDefs d, int p)
        {
            if (!BuildBoard.On(s, d) || BuildBoard.BuildOf(s, p) < 0) return "";
            var b = BuildBoard.Rules(d).builds[BuildBoard.BuildOf(s, p)];
            string t = b.id;
            for (int step = 0; step < 2; step++) { int o = BuildBoard.BranchOf(s, p, step); if (o >= 0) t += "/" + (step == 0 ? b.town : b.boomtown)[o].id; }
            for (int k = 0; k < BuildBoard.Rules(d).perks.Count; k++) if (BuildBoard.HasPerk(s, p, k)) t += "+" + BuildBoard.Rules(d).perks[k].id;
            return t;
        }

        static int HallPercent(MatchState s, GameDefs d, int p)
        {
            foreach (var b in s.Buildings) if (b.Owner == p && d.buildings[b.Def].id == Placement.TownHallId) return b.Hp <= 0 ? 0 : Math.Max(1, (int)(100L * b.Hp / TownTech.MaxHp(s, d, b)));
            return 0;
        }

        // Whether soldiers of the two towns stand within five tiles of each other.
        static bool Met(MatchState s)
        {
            foreach (var u in s.Units)
                if (u.Owner == 0 && !u.IsHero && u.Hp > 0)
                    foreach (var v in s.Units) if (v.Owner == 1 && !v.IsHero && v.Hp > 0 && Geo.DistSq(u.Pos, v.Pos) < 25L * Geo.Tile * Geo.Tile) return true;
            return false;
        }

        // Every tick of a traced match: what each side's defences took and mended, soldiers lost, heroes' dead time, spots won.
        static void Count(Match1 r, MatchState s, GameDefs d)
        {
            foreach (var b in s.Buildings)
            {
                var def = d.buildings[b.Def];
                if (b.Owner < 0 || b.Owner > 1 || (def.laneTier == 0 && def.towerDamage == 0 && !Walls.IsPieceDef(s, b.Def))) continue;
                if (r.Hp.TryGetValue(b.Id, out int was)) { if (b.Hp < was) r.Hurt[b.Owner] += was - b.Hp; else r.Mended[b.Owner] += b.Hp - was; }
                r.Hp[b.Id] = b.Hp;
            }
            var now = new HashSet<int>();
            foreach (var u in s.Units) if (!u.IsHero && (u.Owner == 0 || u.Owner == 1)) now.Add(u.Id * 2 + u.Owner);
            foreach (int id in r.Alive) if (!now.Contains(id)) r.Lost[id % 2]++;
            r.Alive = now;
            foreach (var h in s.Heroes) if (h.Mode == HeroMode.Dead) r.Dead[h.Owner]++;
            for (int p = 0; p < 2; p++) for (int l = 0; l < Lanes.Count(s.Map); l++) if (Stream.WonSpot(s, d, p, l, out _)) r.Spots[p]++;
        }

        // One trace line: per town its stock and soldiers; per trail its towers standing and how many soldiers (and heroes, h) stand in each tenth of the way to the enemy hall.
        static void TraceLine(Match1 r, MatchState s, GameDefs d, List<string>[] did)
        {
            r.Trace.Append("  t").Append(s.Tick / 600).Append(" noon").Append(LaneSystem.HighNoonSteps(s, d)).Append('\n');
            int lanes = Lanes.Count(s.Map);
            for (int p = 0; p < 2; p++)
            {
                r.Trace.Append("    p").Append(p).Append(" hall ").Append(TownTech.HallTier(s, p)).Append(" (").Append(HallPercent(s, d, p)).Append("%) gold ").Append(s.Players[p].Gold / 1000).Append(" wood ").Append(s.Players[p].Wood / 1000)
                    .Append(" people ").Append(s.Players[p].Population).Append(" hero levels ").Append(s.Heroes.Where(h => h.Owner == p).Sum(h => h.Level)).Append(" soldiers ").Append(s.Units.Count(u => u.Owner == p && !u.IsHero && u.Hp > 0))
                    .Append(" lost ").Append(r.Lost[p]).Append(" hurt ").Append(r.Hurt[p]).Append(" mended ").Append(r.Mended[p]).Append(" dead ").Append(r.Dead[p] / 10).Append(" spots ").Append((r.Spots[p] + 300) / 600);
                r.Lost[p] = r.Hurt[p] = r.Mended[p] = r.Dead[p] = r.Spots[p] = 0;
                Vec2i home = Geo.TileCenter(s.Map.TownHalls[p]), away = Geo.TileCenter(s.Map.TownHalls[1 - p]);
                for (int l = 0; l < lanes; l++)
                {
                    int up = s.Buildings.Count(b => b.Owner == p && b.Hp > 0 && b.Lane == l && (d.buildings[b.Def].laneTier == 1 || d.buildings[b.Def].laneTier == 2));
                    var n = new int[10]; var h = new int[10];
                    foreach (var u in s.Units)
                    {
                        if (u.Owner != p || u.Hp <= 0 || u.Lane != l) continue;
                        double a = Math.Sqrt(Geo.DistSq(u.Pos, home)), b = Math.Sqrt(Geo.DistSq(u.Pos, away));
                        (u.IsHero ? h : n)[Math.Min(9, (int)(10 * a / Math.Max(1, a + b)))]++;
                    }
                    r.Trace.Append(" | T").Append(up).Append(' ').Append(string.Join(" ", Enumerable.Range(0, 10).Select(i => n[i] + (h[i] > 0 ? "h" + h[i] : ""))));
                }
                r.Trace.Append(" {").Append(string.Join(" ", did[p])).Append("}\n");
                did[p].Clear();
            }
        }

        /// <summary>One match: bots on both seats as a MatchSession would play them (seat 1 the "enemy" bot, seed; seat 0
        /// the human side's bot, seed + 7919; the enemy thinks first).</summary>
        public static Match1 Play(Spec spec, int seed, string level0, string level1)
        {
            var r = new Match1 { Seed = seed };
            r.Levels[0] = level0 ?? "normal"; r.Levels[1] = level1 ?? "normal";
            var races = spec.Races != null && spec.Swap && seed % 2 == 1 ? new[] { spec.Races[1], spec.Races[0] } : spec.Races;
            if (races != null) r.Race = races;
            try
            {
                var defs = SoakHarness.Defs();
                if (spec.Set != null) Override(defs, spec.Set);
                int sw = defs.houseRules.stream.trySwap; // experiment: 1 map side, 2 bot seeds, 4 thinking order, 8 unit list, 16 building list, 32 squads
                var map = MapGenerator.Create(spec.Layout, seed);
                if ((sw & 1) != 0)
                {
                    Array.Reverse(map.TownHalls);
                    foreach (var l in map.Lanes) { l.Waypoints = l.Waypoints.Reverse().ToArray(); }
                    map.LaneTowers = map.LaneTowers.Select(x => { x.Owner = 1 - x.Owner; return x; }).OrderBy(x => x.Owner).ToArray();
                }
                if ((sw & 64) != 0) // the whole world turned round: a match without a favoured direction is the same match
                {
                    TilePos Turn(TilePos q) => new TilePos(map.Width - 1 - q.X, map.Height - 1 - q.Y);
                    Array.Reverse(map.TownHalls);
                    foreach (var l in map.Lanes) l.Waypoints = l.Waypoints.Select(Turn).ToArray();
                    map.LaneTowers = map.LaneTowers.Select(x => { x.Origin = new TilePos(map.Width - 2 - x.Origin.X, map.Height - 2 - x.Origin.Y); return x; }).ToArray();
                    map.Camps = map.Camps.Select(c => { c.Pos = Turn(c.Pos); return c; }).ToArray();
                    map.ResourcePoints = map.ResourcePoints.Select(c => { c.Pos = Turn(c.Pos); return c; }).ToArray();
                    map.Arroyo = map.Arroyo.Select(Turn).ToArray();
                }
                string[] squads = null;
                if ((sw & 32) != 0)
                {
                    var drawn = new Match(new MatchSetup { Map = MapGenerator.Create(spec.Layout, seed), Seed = seed, TeamSize = spec.TeamSize, HouseRules = spec.Rules }, defs).State.Team.Comp.Sides;
                    squads = new[] { defs.houseRules.stream.squads[drawn[1].Squad].id, defs.houseRules.stream.squads[drawn[0].Squad].id };
                }
                var m = new Match(new MatchSetup { Map = map, Seed = seed, TeamSize = spec.TeamSize, Races = races, Hand = spec.Hand, HouseRules = spec.Rules, Comps = squads }, defs);
                var s = m.State;
                var bots = new[] { new BotController(1, (sw & 2) != 0 ? seed + 7919 : seed) { Level = level1 }, new BotController(0, (sw & 2) != 0 ? seed : seed + 7919) { Level = level0 } };
                if ((sw & 4) != 0) Array.Reverse(bots);
                for (int p = 0; p < 2; p++) r.Comps[p] = TeamComps.CompOf(s, m.Defs, p)?.id ?? "-";
                int[] towersAtStart = { Towers(s, m.Defs, 0), Towers(s, m.Defs, 1) };
                var wasDead = new bool[s.Heroes.Length];
                int handSeen = 0;
                var did = new[] { new List<string>(), new List<string>() };
                var buffer = new List<Command>();
                while (s.Winner == Winner.None && s.Tick < spec.MaxTicks)
                {
                    if (s.Tick % MatchSession.BotThinkInterval == 0)
                        foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) { m.Enqueue(c); if (Stream.On(s)) Note(r, s, m.Defs, c, did); } }
                    if ((sw & 8) != 0) s.Units.Sort((a, b) => a.Owner != b.Owner ? b.Owner.CompareTo(a.Owner) : a.Id.CompareTo(b.Id));
                    if ((sw & 16) != 0) s.Buildings.Sort((a, b) => a.Owner != b.Owner ? b.Owner.CompareTo(a.Owner) : a.Id.CompareTo(b.Id));
                    m.Tick();
                    if (r.FirstFight < 0 && s.Tick % 10 == 0 && Met(s)) r.FirstFight = s.Tick;
                    if (spec.Trace) Count(r, s, m.Defs);
                    if (spec.Trace && s.Tick % 600 == 0) TraceLine(r, s, m.Defs, did);
                    for (; handSeen < s.Hand.Total; handSeen++)
                    {
                        var e = s.Hand.Events[handSeen - s.Hand.Dropped];
                        if (e.Kind == HandEventKind.Blast) { r.BlastHit[e.Player] += e.Heroes; r.BlastKilled[e.Player] += e.Killed; continue; }
                        r.HandUses[e.Player, (int)e.Power]++;
                        if (e.Power == HandPower.PatchUp) r.Healed[e.Player] += e.Amount;
                    }
                    for (int p = 0; p < 2; p++) for (int a = 0; a < 2; a++) if (r.ActAt[p, a] == 0 && TownTech.HallTier(s, p) >= a + 2) r.ActAt[p, a] = s.Tick;
                    if (RuckusSystem.Active(s)) for (int p = 0; p < 2; p++) r.RuckusPeak[p] = Math.Max(r.RuckusPeak[p], RuckusSystem.Points(s, p));
                    if (r.FirstTower < 0 && (Towers(s, m.Defs, 0) < towersAtStart[0] || Towers(s, m.Defs, 1) < towersAtStart[1])) r.FirstTower = s.Tick;
                    for (int i = 0; i < s.Heroes.Length; i++)
                    {
                        bool dead = s.Heroes[i].Mode == HeroMode.Dead;
                        if (dead && !wasDead[i]) r.Deaths[s.Heroes[i].Owner]++;
                        wasDead[i] = dead;
                    }
                    if (s.Tick % 600 == 0)
                    {
                        int minute = s.Tick / 600;
                        int w0 = Worth(s, m.Defs, 0, towersAtStart[1]), w1 = Worth(s, m.Defs, 1, towersAtStart[0]);
                        r.Lead.Add(w0 - w1); r.Total.Add(w0 + w1);
                        for (int p = 0; p < 2; p++) r.BankSum[p] += s.Players[p].Gold / 1000;
                        r.BankSamples++;
                        if (Land.On(s))
                            for (int q = 0; q < 6; q++)
                            {
                                if (s.Tick <= 7200) { r.Home12[q] = s.Land.Home[q] / 1000; r.Away12[q] = s.Land.Away[q] / 1000; }
                                r.HomeEnd[q] = s.Land.Home[q] / 1000; r.AwayEnd[q] = s.Land.Away[q] / 1000; r.Felled = s.Land.Felled;
                            }
                        if (r.FirstItem < 0 && s.Heroes.Any(h => h.Items.Any(x => m.Defs.shop.items[x].tier == 3))) r.FirstItem = s.Tick;
                        int k = Array.IndexOf(Minutes, minute);
                        if (k >= 0) foreach (var h in s.Heroes) r.ItemsAt[h.Owner, k] += h.Items.Count;
                    }
                }
                for (int p = 0; p < 2; p++)
                {
                    r.Picks[p] = PicksOf(s, m.Defs, p); r.TowersLeft[p] = Towers(s, m.Defs, p); r.HallLeft[p] = HallPercent(s, m.Defs, p);
                    if (s.Tick - r.LastChoice[p] > r.Quiet[p]) { r.Quiet[p] = s.Tick - r.LastChoice[p]; r.QuietAt[p] = r.LastChoice[p]; }
                }
                if (spec.Trace) TraceLine(r, s, m.Defs, did);
                r.Tick = s.Tick; r.Winner = s.Winner; r.Sundown = s.Lane != null && s.Lane.Sundown;
                // A match that ended before a sampled minute keeps its last item counts there.
                int ended = s.Tick / 600;
                for (int k = 0; k < Minutes.Length; k++)
                    if (Minutes[k] > ended) foreach (var h in s.Heroes) r.ItemsAt[h.Owner, k] += h.Items.Count;
                for (int p = 0; p < 2; p++) r.GoldEnd[p] = s.Players[p].Gold / 1000;
                if (s.Econ != null && s.Econ.Sides != null) for (int p = 0; p < 2 && p < s.Econ.Sides.Length; p++) r.Feasts[p] = s.Econ.Sides[p].Feasts;
                for (int p = 0; p < 2 && BuildBoard.On(s, m.Defs); p++)
                {
                    int build = BuildBoard.BuildOf(s, p);
                    if (build >= 0) r.Build[p] = BuildBoard.Rules(m.Defs).builds[build].id;
                    r.Blown[p] = s.HouseRules.Blown[p]; r.GrovesPlanted[p] = s.HouseRules.GrovesPlanted[p]; r.GrovesFelled[p] = s.HouseRules.GrovesFelled[p]; r.GroveHealed[p] = s.HouseRules.GroveHealed[p];
                }
                for (int p = 0; p < 2; p++)
                {
                    if (RuckusSystem.Has(s, p)) { r.Roars[p] = s.Peoples.Ruckus.Roars[p]; r.Slings[p] = s.Peoples.Ruckus.Slings[p]; }
                    if (s.HouseRules.Deep.Sides.Length > 0) { r.RaceUses[p] = s.HouseRules.Deep.Sides[p].Uses; r.Razed[p] = s.HouseRules.Deep.Sides[p].Razed; }
                    if (SupplyLine.Active(s)) { r.Depots[p] = SupplyLine.HasDepot(s, m.Defs, p) ? 1 : 0; r.Freights[p] = s.Peoples.Supply.FreightsCalled[p]; }
                }
                for (int p = 0; p < 2 && PaceSystem.On(s); p++)
                {
                    r.Openings[p] = Openings.Of(s, m.Defs, p)?.building ?? "none";
                    r.Landmarks[p] = TownLandmarks.Of(s, m.Defs, p)?.building.id ?? "none";
                    r.Trains[p] = s.Pace.Sides[p].Trains; r.Late[p] = s.Pace.Sides[p].PursePaid / 1000;
                    foreach (var h in s.Heroes) if (h.Owner == p && Masterworks.Of(s, m.Defs, h) != null) r.Works[p]++;
                }
                foreach (var h in s.Heroes)
                {
                    r.Completed[Math.Min(5, h.Items.Count(x => m.Defs.shop.items[x].tier == 3))]++;
                    r.PurseEnd[h.Owner] += h.Purse / 1000;
                    var sp = s.Shop != null && s.Shop.Players.Length > h.Owner ? s.Shop.Players[h.Owner] : null;
                    var hr = new Hero { Side = h.Owner, Id = m.Defs.heroes[h.Def].id, Path = "none", MarkAt = -1, FullAt = -1, Deaths = KillCredit.Deaths(s, h), Kills = KillCredit.Kills(s, h), Items = h.Items.Count };
                    if (sp != null && h.Slot < sp.Path.Length)
                    {
                        var path = sp.Path[h.Slot] >= 0 ? BuildPaths.Get(m.Defs, h.Def, sp.Path[h.Slot]) : null;
                        if (path != null) hr.Path = path.id;
                        hr.PickedBy = h.Slot < sp.PickedBy.Length ? sp.PickedBy[h.Slot] : 0;
                        hr.MarkAt = h.Slot < sp.Stage.Length && sp.Stage[h.Slot] >= 1 ? sp.MarkAt[h.Slot] : -1;
                        hr.FullAt = h.Slot < sp.Stage.Length && sp.Stage[h.Slot] >= 2 ? sp.FullAt[h.Slot] : -1;
                    }
                    r.Heroes.Add(hr);
                }
            }
            catch (Exception e) { r.Error = e; }
            return r;
        }

        // ---------------- defs overrides ----------------

        /// <summary>
        /// Sets defs values for an experiment, "a.b[c].d=v;..." : fields by name, a list entry by index or by its id (or
        /// hero+id for build paths, "paths[rawhide]"), ints, bools and strings. Throws on a path that does not exist.
        /// </summary>
        public static void Override(GameDefs d, string set)
        {
            foreach (var part in set.Split(';'))
            {
                var p = part.Trim();
                if (p.Length == 0) continue;
                int eq = p.IndexOf('=');
                if (eq < 0) throw new FormatException("override without '=': " + p);
                string path = p.Substring(0, eq).Trim(), value = p.Substring(eq + 1).Trim();
                object at = d;
                var segs = path.Split('.');
                for (int i = 0; i < segs.Length; i++)
                {
                    string seg = segs[i], key = null;
                    int br = seg.IndexOf('[');
                    if (br >= 0) { key = seg.Substring(br + 1, seg.Length - br - 2); seg = seg.Substring(0, br); }
                    var f = at.GetType().GetField(seg, BindingFlags.Public | BindingFlags.Instance);
                    if (f == null) throw new FormatException("no field " + seg + " in " + path);
                    bool last = i == segs.Length - 1 && key == null;
                    if (last) { f.SetValue(at, Convert(value, f.FieldType)); break; }
                    at = f.GetValue(at);
                    if (key != null)
                    {
                        var listObj = (IList)at;
                        object found = null;
                        if (int.TryParse(key, out int idx)) found = listObj[idx];
                        else
                            foreach (var e in listObj)
                            {
                                var idf = e.GetType().GetField("id");
                                if (idf != null && (string)idf.GetValue(e) == key) { found = e; break; }
                            }
                        if (found == null) throw new FormatException("no entry " + key + " in " + path);
                        if (i == segs.Length - 1) throw new FormatException("a list entry needs a field: " + path);
                        at = found;
                    }
                }
            }
        }

        static object Convert(string v, Type t)
        {
            if (t == typeof(int)) return int.Parse(v);
            if (t == typeof(bool)) return v == "1" || v == "true";
            if (t == typeof(string)) return v;
            if (t.IsEnum) return Enum.Parse(t, v);
            throw new FormatException("cannot set a " + t.Name);
        }

        // ---------------- the table ----------------

        static string Pct(int n, int of) { return of == 0 ? "  -" : (n * 100 / of).ToString().PadLeft(3) + "%"; }

        static int Median(List<int> xs) { if (xs.Count == 0) return 0; var o = xs.OrderBy(x => x).ToList(); return o[o.Count / 2]; }

        /// <summary>Lead changes in one match: times the side ahead (by more than 5% of all worth, at least 150) changes.</summary>
        public static int LeadChanges(Match1 r)
        {
            int changes = 0, side = 0;
            for (int i = 0; i < r.Lead.Count; i++)
            {
                int band = Math.Max(150, r.Total[i] / 20);
                int now = r.Lead[i] > band ? 1 : r.Lead[i] < -band ? -1 : 0;
                if (now == 0) continue;
                if (side != 0 && now != side) changes++;
                side = now;
            }
            return changes;
        }

        /// <summary>The side ahead at the minute (by the same band), or -1.</summary>
        public static int Ahead(Match1 r, int minute)
        {
            int i = minute - 1;
            if (i < 0 || i >= r.Lead.Count) return -1;
            int band = Math.Max(150, r.Total[i] / 20);
            return r.Lead[i] > band ? 0 : r.Lead[i] < -band ? 1 : -1;
        }

        public sealed class Summary
        {
            public int Matches, Errors, Wins0, Wins1, Draws, MedianMinutes, MedianLeadChanges, Comebacks, LeaderAt8, FirstTowerMedian;
            public int SnowballPercent;
            public List<(string path, string hero, int picks, int wins, int marks, int fulls)> Paths = new List<(string, string, int, int, int, int)>();
            public string Text;
        }

        public static Summary Table(Spec spec, List<Match1> results)
        {
            var sum = new Summary();
            var ok = results.Where(r => r.Error == null).ToList();
            sum.Matches = ok.Count; sum.Errors = results.Count - ok.Count;
            var sb = new StringBuilder();
            sb.Append("## Balance batch: ").Append(spec.Layout).Append(", seeds ").Append(spec.From).Append("..").Append(spec.From + spec.Seeds - 1)
                .Append(", levels p0 ").Append(spec.Level0 ?? "normal").Append(" / p1 ").Append(spec.Level1 ?? "normal").Append(spec.Swap ? " (seats swapped on odd seeds)" : "")
                .Append(spec.Set != null ? ", set " + spec.Set : "").Append('\n');
            foreach (var r in results.Where(r => r.Error != null)) sb.Append("ERROR seed ").Append(r.Seed).Append(": ").Append(r.Error.GetType().Name).Append(' ').Append(r.Error.Message).Append('\n');
            if (ok.Count == 0) { sum.Text = sb.ToString(); return sum; }

            sum.Wins0 = ok.Count(r => r.Winner == Winner.Player0); sum.Wins1 = ok.Count(r => r.Winner == Winner.Player1);
            sum.Draws = ok.Count - sum.Wins0 - sum.Wins1;
            // By level (when the seats swap, a level's wins are counted wherever it sat).
            var levelWins = new SortedDictionary<string, (int played, int won)>(StringComparer.Ordinal);
            foreach (var r in ok)
                for (int p = 0; p < 2; p++)
                {
                    levelWins.TryGetValue(r.Levels[p], out var lw);
                    levelWins[r.Levels[p]] = (lw.played + 1, lw.won + (r.WinnerSide == p ? 1 : 0));
                }
            var minutes = ok.Select(r => r.Tick / 600).ToList();
            sum.MedianMinutes = Median(minutes);
            var changes = ok.Select(LeadChanges).ToList();
            sum.MedianLeadChanges = Median(changes);
            int comebacks = 0, led = 0, snowball = 0, snowSamples = 0;
            foreach (var r in ok)
            {
                int a = Ahead(r, EarlyMinute);
                if (a < 0 || r.WinnerSide < 0) continue;
                led++;
                if (r.WinnerSide != a) comebacks++;
                // Snowball: the early leader's share of the lead grew by the late minute (or it had already won by then).
                int e = EarlyMinute - 1, l = LateMinute - 1;
                if (l < r.Lead.Count)
                {
                    snowSamples++;
                    long early = (long)Math.Abs(r.Lead[e]) * 1000 / Math.Max(1, r.Total[e]);
                    long late = (long)(a == 0 ? r.Lead[l] : -r.Lead[l]) * 1000 / Math.Max(1, r.Total[l]);
                    if (late > early) snowball++;
                }
                else if (r.WinnerSide == a) { snowSamples++; snowball++; }
            }
            sum.Comebacks = comebacks; sum.LeaderAt8 = led;
            sum.SnowballPercent = snowSamples == 0 ? 0 : snowball * 100 / snowSamples;
            var towers = ok.Where(r => r.FirstTower >= 0).Select(r => r.FirstTower).ToList();
            sum.FirstTowerMedian = Median(towers);

            sb.Append("\n| measure | value |\n|---|---|\n");
            sb.Append("| matches | ").Append(ok.Count).Append(sum.Errors > 0 ? " (" + sum.Errors + " threw)" : "").Append(" |\n");
            sb.Append("| wins p0 / p1 / draw | ").Append(sum.Wins0).Append(" / ").Append(sum.Wins1).Append(" / ").Append(sum.Draws).Append(" |\n");
            foreach (var kv in levelWins) sb.Append("| level ").Append(kv.Key).Append(" wins | ").Append(kv.Value.won).Append(" of ").Append(kv.Value.played).Append(" (").Append(Pct(kv.Value.won, kv.Value.played).Trim()).Append(") |\n");
            sb.Append("| ended by Sundown | ").Append(ok.Count(r => r.Sundown)).Append(" |\n");
            var mo = minutes.OrderBy(x => x).ToList();
            sb.Append("| length min / p25 / median / p75 / max (minutes) | ").Append(mo[0]).Append(" / ").Append(mo[mo.Count / 4]).Append(" / ").Append(sum.MedianMinutes)
                .Append(" / ").Append(mo[mo.Count * 3 / 4]).Append(" / ").Append(mo[mo.Count - 1]).Append(" |\n");
            sb.Append("| length histogram (minutes: matches) | ");
            foreach (var g in minutes.GroupBy(x => x / 2 * 2).OrderBy(g => g.Key)) sb.Append(g.Key).Append('-').Append(g.Key + 1).Append(": ").Append(g.Count()).Append("  ");
            sb.Append("|\n");
            sb.Append("| lead changes median (mean) | ").Append(sum.MedianLeadChanges).Append(" (").Append((changes.Sum() * 10 / ok.Count) / 10.0).Append(") |\n");
            sb.Append("| comeback (behind at minute ").Append(EarlyMinute).Append(" and won) | ").Append(comebacks).Append(" of ").Append(led).Append(" (").Append(Pct(comebacks, led).Trim()).Append(") |\n");
            sb.Append("| snowball (minute-").Append(EarlyMinute).Append(" leader's share grew by minute ").Append(LateMinute).Append(") | ").Append(sum.SnowballPercent).Append("% |\n");
            sb.Append("| first tower down, median minute | ").Append(towers.Count == 0 ? "never" : (sum.FirstTowerMedian / 600.0).ToString("0.0")).Append(" |\n");
            if (ok.Any(r => r.Picks[0] != ""))
            {
                sb.Append("| first fight, median minute | ").Append((Median(ok.Where(r => r.FirstFight >= 0).Select(r => r.FirstFight).ToList()) / 600.0).ToString("0.0")).Append(" |\n");
                sb.Append("| longest stretch without a choice, median minutes | ").Append((Median(ok.SelectMany(r => r.Quiet).ToList()) / 600.0).ToString("0.0")).Append(", from minute ").Append((Median(ok.SelectMany(r => r.QuietAt).ToList()) / 600.0).ToString("0.0")).Append(" |\n");
                foreach (var g in ok.SelectMany(r => new[] { (r, p: 0), (r, p: 1) }).SelectMany(x => x.r.Picks[x.p].Split('/', '+').Select(k => (x.r, x.p, k))).GroupBy(x => x.k).OrderBy(g => g.Key, StringComparer.Ordinal))
                    sb.Append("| pick ").Append(g.Key).Append(": sides, won, its matches to Sundown, median length | ").Append(g.Count()).Append(", ").Append(Pct(g.Count(x => x.r.WinnerSide == x.p), g.Count()).Trim()).Append(", ")
                        .Append(Pct(g.Count(x => x.r.Sundown), g.Count()).Trim()).Append(", ").Append(Median(g.Select(x => x.r.Tick / 600).ToList())).Append(" |\n");
            }
            sb.Append("| hero deaths per side, mean | ").Append((ok.Sum(r => r.Deaths[0] + r.Deaths[1]) * 5 / ok.Count) / 10.0).Append(" |\n");
            sb.Append("| town gold banked, mean per minute sample | ").Append(ok.Sum(r => (r.BankSum[0] + r.BankSum[1]) / Math.Max(1, r.BankSamples)) / (2 * ok.Count)).Append(" |\n");
            sb.Append("| gold unspent at the end per side: town / hero purses | ").Append(ok.Sum(r => r.GoldEnd[0] + r.GoldEnd[1]) / (2 * ok.Count)).Append(" / ").Append(ok.Sum(r => r.PurseEnd[0] + r.PurseEnd[1]) / (2 * ok.Count)).Append(" |\n");
            for (int a = 0; a < 2; a++)
            {
                var at = ok.SelectMany(r => new[] { r.ActAt[0, a], r.ActAt[1, a] }).Where(t => t > 0).ToList();
                sb.Append("| act ").Append(a + 2).Append(" begins, median minute (sides that got there) | ").Append((Median(at) / 600.0).ToString("0.0")).Append(" (").Append(at.Count).Append(" of ").Append(2 * ok.Count).Append(") |\n");
            }
            sb.Append("| masterworks / siege trains / hero gold on late things, per side | ").Append(ok.Sum(r => r.Works[0] + r.Works[1]) * 5 / ok.Count / 10.0).Append(" / ")
                .Append(ok.Sum(r => r.Trains[0] + r.Trains[1]) * 5 / ok.Count / 10.0).Append(" / ").Append(ok.Sum(r => r.Late[0] + r.Late[1]) / (2 * ok.Count)).Append(" |\n");
            foreach (var pick in new (string what, Func<Match1, string[]> of)[] { ("opening", r => r.Openings), ("landmark", r => r.Landmarks) })
                foreach (var g in ok.SelectMany(r => new[] { (r, side: 0), (r, side: 1) }).GroupBy(x => pick.of(x.r)[x.side]).OrderBy(g => g.Key, StringComparer.Ordinal))
                    if (g.Key != "-") sb.Append("| ").Append(pick.what).Append(' ').Append(g.Key).Append(": sides, won | ").Append(g.Count()).Append(", ").Append(Pct(g.Count(x => x.r.WinnerSide == x.side), g.Count()).Trim()).Append(" |\n");
            sb.Append("| feasts per side, mean | ").Append((ok.Sum(r => r.Feasts[0] + r.Feasts[1]) * 5 / ok.Count) / 10.0).Append(" |\n");
            if (spec.Hand)
                for (int p = 0; p < 2; p++)
                {
                    sb.Append("| the Sheriff's Hand, seat ").Append(p).Append(", uses a match | ");
                    for (int k = 0; k < HandState.Powers; k++) sb.Append((HandPower)k).Append(' ').Append(ok.Sum(r => r.HandUses[p, k]) * 10 / ok.Count / 10.0).Append(", ");
                    sb.Append("blasts hit ").Append(ok.Sum(r => r.BlastHit[p]) * 10 / ok.Count / 10.0).Append(" heroes and finished ").Append(ok.Sum(r => r.BlastKilled[p]) * 10 / ok.Count / 10.0)
                        .Append(", healed ").Append(ok.Sum(r => r.Healed[p]) / ok.Count).Append(" |\n");
                }
            var sides = ok.SelectMany(r => new[] { (r, p: 0), (r, p: 1) }).ToList();
            if (spec.Races != null)
                foreach (var g in sides.GroupBy(x => x.r.Race[x.p]).OrderBy(g => g.Key, StringComparer.Ordinal))
                {
                    int n = g.Count();
                    double Mean(Func<Match1, int[]> of) { return g.Sum(x => (long)of(x.r)[x.p]) * 10 / n / 10.0; }
                    sb.Append("| people ").Append(g.Key).Append(": sides, won; a match | ").Append(n).Append(", ").Append(Pct(g.Count(x => x.r.WinnerSide == x.p), n).Trim())
                        .Append("; Ruckus peak ").Append(Mean(r => r.RuckusPeak)).Append(", roars ").Append(Mean(r => r.Roars)).Append(", machines gone off ").Append(Mean(r => r.Blown))
                        .Append(", slings ").Append(Mean(r => r.Slings)).Append("; Groves planted ").Append(Mean(r => r.GrovesPlanted)).Append(", felled ").Append(Mean(r => r.GrovesFelled))
                        .Append(", health given back ").Append(Mean(r => r.GroveHealed)).Append("; Depots ").Append(Mean(r => r.Depots)).Append(", freights ").Append(Mean(r => r.Freights))
                        .Append("; galleries, sparks or bargains used ").Append(Mean(r => r.RaceUses)).Append(", mouths razed ").Append(Mean(r => r.Razed)).Append(" |\n");
                }
            foreach (var g in sides.Where(x => x.r.Build[x.p] != "none").GroupBy(x => x.r.Race[x.p] + " " + x.r.Build[x.p]).OrderBy(g => g.Key, StringComparer.Ordinal))
                sb.Append("| build ").Append(g.Key).Append(": sides, won | ").Append(g.Count()).Append(", ").Append(Pct(g.Count(x => x.r.WinnerSide == x.p), g.Count()).Trim()).Append(" |\n");
            if (ok.Any(r => r.Felled > 0))
            {
                string[] kinds = { "food", "wood", "gold" };
                for (int k = 0; k < 3; k++)
                {
                    int kk = k;
                    System.Func<Func<Match1, int[]>, long> both = f => ok.Sum(r => (long)f(r)[kk] + f(r)[kk + 3]) / (2 * ok.Count);
                    long h = both(r => r.HomeEnd) - both(r => r.Home12), a = both(r => r.AwayEnd) - both(r => r.Away12);
                    sb.Append("| ").Append(kinds[k]).Append(" from the ground per side: home / outside to minute 12, then home / outside to the end | ")
                        .Append(both(r => r.Home12)).Append(" / ").Append(both(r => r.Away12)).Append(", ").Append(h).Append(" / ").Append(a)
                        .Append(" (").Append(h + a > 0 ? a * 100 / (h + a) : 0).Append("% outside) |\n");
                }
                for (int p = 0; p < 2; p++)
                {
                    int pp = p;
                    sb.Append("| seat ").Append(p).Append(": food / wood / gold from the ground to minute 12 | ")
                        .Append(string.Join(" / ", Enumerable.Range(0, 3).Select(k => ok.Sum(r => r.Home12[pp * 3 + k] + r.Away12[pp * 3 + k]) / ok.Count))).Append(" |\n");
                }
                sb.Append("| trees felled a match | ").Append(ok.Sum(r => r.Felled) / ok.Count).Append(" |\n");
            }
            sb.Append("| items per side at minute ").Append(string.Join("/", Minutes)).Append(" | ");
            for (int k = 0; k < Minutes.Length; k++) sb.Append(k > 0 ? " / " : "").Append((ok.Sum(r => r.ItemsAt[0, k] + r.ItemsAt[1, k]) * 5 / ok.Count) / 10.0);
            sb.Append(" |\n");
            var firsts = ok.Where(r => r.FirstItem >= 0).Select(r => r.FirstItem).ToList();
            sb.Append("| first completed item, median minute | ").Append(firsts.Count == 0 ? "never" : (Median(firsts) / 600.0).ToString("0.0")).Append(" |\n");
            sb.Append("| heroes at the end with 0/1/2/3/4/5 completed items | ").Append(string.Join(" / ", Enumerable.Range(0, 6).Select(k => ok.Sum(r => r.Completed[k])))).Append(" |\n");

            // Per hero and per path.
            var heroes = ok.SelectMany(r => r.Heroes.Select(h => (r, h))).ToList();
            sb.Append("\n| hero | picks | win | deaths/match |\n|---|---|---|---|\n");
            foreach (var g in heroes.GroupBy(x => x.h.Id).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                int n = g.Count(), w = g.Count(x => x.r.WinnerSide == x.h.Side);
                sb.Append("| ").Append(g.Key).Append(" | ").Append(n).Append(" | ").Append(Pct(w, n).Trim()).Append(" | ").Append((g.Sum(x => x.h.Deaths) * 10 / n) / 10.0).Append(" |\n");
            }
            sb.Append("\n| hero | path | picks | win | mark | full | self-picked |\n|---|---|---|---|---|---|---|\n");
            foreach (var g in heroes.GroupBy(x => x.h.Id + "/" + x.h.Path).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var any = g.First().h;
                int n = g.Count(), w = g.Count(x => x.r.WinnerSide == x.h.Side), mk = g.Count(x => x.h.MarkAt >= 0), fu = g.Count(x => x.h.FullAt >= 0);
                int self = g.Count(x => x.h.PickedBy == 2);
                sum.Paths.Add((any.Path, any.Id, n, w, mk, fu));
                sb.Append("| ").Append(any.Id).Append(" | ").Append(any.Path).Append(" | ").Append(n).Append(" | ").Append(Pct(w, n).Trim()).Append(" | ")
                    .Append(Pct(mk, n).Trim()).Append(" | ").Append(Pct(fu, n).Trim()).Append(" | ").Append(self).Append(" |\n");
            }
            int picks = heroes.Count(x => x.h.Path != "none"), fulls = heroes.Count(x => x.h.FullAt >= 0), marks = heroes.Count(x => x.h.MarkAt >= 0);
            sb.Append("\nall paths: ").Append(picks).Append(" picks, first mark ").Append(Pct(marks, picks).Trim()).Append(", full ").Append(Pct(fulls, picks).Trim()).Append('\n');
            // When the full signatures came, in minutes, over the heroes that reached one.
            var fullAt = heroes.Where(x => x.h.FullAt >= 0).Select(x => x.h.FullAt).OrderBy(x => x).ToList();
            if (fullAt.Count > 0)
                sb.Append("full signature minute: p25 ").Append(fullAt[fullAt.Count / 4] / 600).Append(", median ").Append(fullAt[fullAt.Count / 2] / 600)
                    .Append(", p75 ").Append(fullAt[fullAt.Count * 3 / 4] / 600).Append(" (").Append(fullAt.Count).Append(" heroes)\n");
            // Paths of the roster never picked.
            var defs = SoakHarness.Defs();
            if (defs.shopLoop != null && defs.shopLoop.paths != null)
            {
                var seen = new HashSet<string>(heroes.Select(x => x.h.Id + "/" + x.h.Path));
                var rosterHeroes = new HashSet<string>(heroes.Select(x => x.h.Id));
                var never = defs.shopLoop.paths.Where(p => rosterHeroes.Contains(p.hero) && !seen.Contains(p.hero + "/" + p.id)).Select(p => p.hero + "/" + p.id).ToList();
                sb.Append("never picked: ").Append(never.Count == 0 ? "none" : string.Join(", ", never)).Append('\n');
            }
            sb.Append("\nper match: seed levels comps -> winner minute leadchanges ahead@8 first-tower\n");
            foreach (var r in ok)
                sb.Append("  ").Append(r.Seed).Append(' ').Append(r.Levels[0]).Append('/').Append(r.Levels[1]).Append(' ').Append(r.Comps[0]).Append('/').Append(r.Comps[1])
                    .Append(" -> ").Append(r.Winner).Append(r.Sundown ? " (sundown)" : "").Append(' ').Append(r.Tick / 600).Append(" min, ").Append(LeadChanges(r))
                    .Append(" changes, ahead@8 p").Append(Ahead(r, EarlyMinute)).Append(", first tower ").Append(r.FirstTower < 0 ? "-" : (r.FirstTower / 600).ToString())
                    .Append(r.Picks[0] == "" ? "" : ", towers " + r.TowersLeft[0] + ":" + r.TowersLeft[1] + ", hall " + r.HallLeft[0] + ":" + r.HallLeft[1] + ", fight " + r.FirstFight + ", town " + r.ActAt[0, 0] + ":" + r.ActAt[1, 0] + ", boom " + r.ActAt[0, 1] + ":" + r.ActAt[1, 1]
                        + ", quiet " + r.Quiet[0] + "@" + r.QuietAt[0] + ":" + r.Quiet[1] + "@" + r.QuietAt[1] + ", " + r.Picks[0] + " v " + r.Picks[1]).Append('\n').Append(r.Trace);
            sum.Text = sb.ToString();
            return sum;
        }
    }
}
