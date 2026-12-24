// THROW-AWAY (lane/tick-cost): what a tick of the rules costs, system by system, and the checksums that prove play is
// the same before and after. Not part of the game or of the suite; taken out again before the lane is done.
//   BAL_TICK=cost   part PART's match, played once plainly and BAL_RUNS times with a clock round every system
//   BAL_TICK=sums   part PART's share of the matches of Same(): a checksum every 100 ticks, a whole save every 600
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class TickCost
    {
        static string Env(string name, string fallback) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? fallback : v; }
        static int EnvInt(string name, int fallback) { return int.Parse(Env(name, fallback.ToString())); }

        // ---------------- the matches ----------------

        sealed class Game
        {
            public string Name;
            public Func<MatchSession> New;
            /// <summary>Seats that resign at tick 20.</summary>
            public int[] Out = new int[0];
            public int MaxTicks = 36000;
        }

        static Game Two(MapLayout layout, int seed, string race0, string race1, string level = null)
        {
            return new Game
            {
                Name = layout + " " + (race0 ?? "human") + "/" + (race1 ?? "human") + " " + (level ?? "normal") + " seed " + seed,
                New = () =>
                {
                    var d = TestWorld.LoadDefs();
                    return new MatchSession(layout, seed, 5, 0, d, races: race0 == null && race1 == null ? null : new[] { race0 ?? "human", race1 ?? "human" },
                        weather: MapCatalog.Weather(d, layout), houseRules: Stream.Id, botLevel: level) { BotPlaysHuman = true };
                },
            };
        }

        static readonly string[] Rivals = { "saints", "compact", "kin" };

        static Game Siege(string kind, int seed, params int[] gone)
        {
            return new Game
            {
                Name = (gone.Length > 0 ? "four towns (" + kind + ", town " + string.Join(",", gone) + " gone)" : "final battle (" + kind + ")") + " seed " + seed, Out = gone,
                New = () =>
                {
                    var d = TestWorld.LoadDefs();
                    var sworn = kind == "sworn" ? new[] { true, true, true } : kind == "mixed" ? new[] { true, false, false } : new[] { false, false, false };
                    var plan = SiegeTowns.Plan(d, "dominion", new MatchBonus { StartGold = 700, FirstWavePercent = 15 }, kind == "alone" ? null : Rivals, sworn, "elder",
                        new MatchBonus { StartGold = 500, FirstWavePercent = 30 });
                    return new MatchSession(MapLayout.BlackSpire, seed, d.siege.teamSize, 0, d, bonuses: plan.Bonuses, factions: plan.Factions,
                        botLevel: string.IsNullOrEmpty(d.siege.cityBotLevel) ? null : d.siege.cityBotLevel, races: plan.Races, weather: string.IsNullOrEmpty(d.siege.weather) ? null : d.siege.weather, houseRules: Stream.Id) { BotPlaysHuman = true };
                },
            };
        }

        static Game Battle(string territory, int seed)
        {
            return new Game
            {
                Name = "campaign battle " + territory + " seed " + seed,
                New = () =>
                {
                    var c = CampaignDefs.Parse(File.ReadAllText("Assets/Game/Data/Resources/campaign.json"));
                    var g = CampaignGame.New(c, 3, "compact", "normal");
                    var b = g.MakeBattle(g.Player, c.Territory(territory), seed, -1, -1);
                    var a = b.ToSession(TestWorld.LoadDefs());
                    a.BotPlaysHuman = true;
                    return a;
                },
            };
        }

        static Game Old(MapLayout layout, int seed)
        {
            return new Game { Name = "old game " + layout + " seed " + seed, MaxTicks = 12000, New = () => new MatchSession(layout, seed, MatchSession.DefaultTeamSize(layout), 0, TestWorld.LoadDefs()) { BotPlaysHuman = true } };
        }

        static List<Game> Cost()
        {
            return new List<Game>
            {
                Two(MapLayout.Badlands, 1, null, null),
                Two(MapLayout.Badlands, 2, "orc", "elf"),
                Two(MapLayout.Splitwater, 3, "elf", "human"),
                Two(MapLayout.LongwinterHollow, 4, "glacian", "ancient_elf"),
                Two(MapLayout.BitterFlats, 5, "hag", "orc"),
                Two(MapLayout.AshfallCaldera, 6, null, "glacian"),
                Two(MapLayout.Badlands, 7, "ancient_elf", "hag"),
                Two(MapLayout.Badlands, 8, null, null, "hard"),
                Siege("sworn", 1, 4),
                Siege("taken", 2, 3),
                Siege("sworn", 1),
                Siege("taken", 2),
                Siege("mixed", 3),
                Siege("alone", 4),
            };
        }

        static List<Game> Same()
        {
            return new List<Game>
            {
                Two(MapLayout.Badlands, 11, null, null),
                Two(MapLayout.Splitwater, 12, "orc", "elf", "hard"),
                Two(MapLayout.LongwinterHollow, 13, "glacian", "ancient_elf"),
                Two(MapLayout.BitterFlats, 14, "hag", null, "easy"),
                Two(MapLayout.AshfallCaldera, 15, "elf", "orc", "newplayer"),
                Two(MapLayout.Badlands, 16, "ancient_elf", "hag", "hard"),
                Two(MapLayout.ThunderheadStrand, 17, null, "glacian"),
                Two(MapLayout.IronhorseCut, 18, "orc", null),
                Two(MapLayout.Wheelhouse, 19, null, "elf"),
                Battle("t08", 7),
                Battle("t21", 9),
                Siege("sworn", 5, 4),
                Siege("mixed", 6),
                Siege("taken", 7),
                Old(MapLayout.Badlands, 20),
                Old(MapLayout.Splitwater, 21),
            };
        }

        // ---------------- one tick, with a clock round every system (the order of Match.Tick) ----------------

        static readonly (string Name, Action<MatchState, GameDefs> Step)[] Systems =
        {
            ("HouseRules", HouseRules.Step), ("Builder", BuilderSystem.Step), ("Power", PowerSystem.Step), ("Economy", EconomySystem.Step), ("Market", MarketSystem.Step),
            ("Population", PopulationSystem.Step), ("Tech", TechSystem.Step), ("Fort", FortSystem.Step), ("Wave(Stream)", WaveSystem.Step), ("Hero", HeroSystem.Step),
            ("Support", SupportSystem.Step), ("Shop", ShopSystem.Step), ("Econ", EconSystem.Step), ("TownPlan", TownPlan.Step), ("Team", TeamSystem.Step),
            ("Movement", MovementSystem.Step), ("Land", Land.Step), ("Gather", GatherSystem.Step), ("Combat", CombatSystem.Step), ("Capture", CaptureSystem.Step),
            ("Lane", LaneSystem.Step), ("Morale", MoraleSystem.Step), ("Seat", SeatSystem.Step), ("Victory", VictorySystem.Step), ("MatchStats", MatchStats.Step),
            ("Objective", ObjectiveSystem.Step), ("Faction", FactionSystem.Step), ("Peoples", PeoplesSystem.Step), ("GrovesGalleries", GrovesAndGalleries.Step), ("Lattice", Lattice.Step),
            ("Frontier", FrontierSystem.Step), ("SheriffsHand", SheriffsHand.Step), ("Bargains", Bargains.Step), ("Weather", WeatherSystem.AdvanceTick), ("Missions", BattleMissions.Step),
            ("Training", TrainingSystem.Step), ("Demolition", Demolition.Step), ("HouseRules.End", HouseRules.EndStep),
        };
        static readonly int Commands = Systems.Length, Bots = Commands + 1, OwnBot = Commands + 2, Rows = Commands + 3;
        static string NameOf(int row) { return row < Systems.Length ? Systems[row].Name : row == Commands ? "commands" : row == Bots ? "bots (other seats)" : "bot of the player's seat"; }

        sealed class Record
        {
            public int Ticks;
            public List<int[]> Ns = new List<int[]>(), Bytes = new List<int[]>();
            public List<int> Units = new List<int>(), Buildings = new List<int>();
            public ulong Sum;
            public Winner Winner;
        }

        static long Now() { return Stopwatch.GetTimestamp(); }

        static Record Clocked(Game g)
        {
            var a = g.New(); var m = a.Match; var s = m.State; var d = m.Defs;
            var apply = (Action<Command>)Delegate.CreateDelegate(typeof(Action<Command>), m, typeof(Match).GetMethod("Apply", BindingFlags.NonPublic | BindingFlags.Instance));
            var buffer = new List<Command>();
            var r = new Record();
            double toNs = 1e9 / Stopwatch.Frequency;
            while (s.Winner == Winner.None && s.Tick < g.MaxTicks)
            {
                var ns = new int[Rows]; var by = new int[Rows];
                r.Ns.Add(ns); r.Bytes.Add(by); r.Units.Add(s.Units.Count); r.Buildings.Add(s.Buildings.Count);
                if (s.Tick == 20) foreach (int p in g.Out) m.Enqueue(new Resign { Player = p });
                long b0 = GC.GetAllocatedBytesForCurrentThread(), t0 = Now();
                void Mark(int row) { long t1 = Now(), b1 = GC.GetAllocatedBytesForCurrentThread(); ns[row] += (int)((t1 - t0) * toNs); by[row] += (int)(b1 - b0); b0 = GC.GetAllocatedBytesForCurrentThread(); t0 = Now(); }
                // As MatchSession.Think.
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                {
                    buffer.Clear(); if (!a.EnemyBotOff) a.EnemyBot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c);
                    Mark(Bots);
                    if (a.BotPlaysHuman) { buffer.Clear(); a.HumanSideBot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                    Mark(OwnBot);
                }
                for (int n = 0; n < a.OtherBots.Length; n++)
                {
                    if ((s.Tick + 2 * (n + 1)) % MatchSession.BotThinkInterval != 0) continue;
                    buffer.Clear(); a.OtherBots[n].Think(m, buffer); foreach (var c in buffer) m.Enqueue(c);
                }
                Mark(Bots);
                for (int i = 0; i < m.Pending.Count; i++) apply(m.Pending[i]);
                m.Pending.Clear();
                Mark(Commands);
                for (int i = 0; i < Systems.Length; i++) { Systems[i].Step(s, d); Mark(i); }
                s.Tick++;
            }
            r.Ticks = s.Tick; r.Sum = m.Checksum(); r.Winner = s.Winner;
            return r;
        }

        // The match as the game steps it; saves at the given ticks, for a look with a profiler elsewhere.
        static ulong Plain(Game g, StringBuilder log, params int[] saveAt)
        {
            var a = g.New(); var s = a.Match.State;
            var w = Stopwatch.StartNew();
            while (s.Winner == Winner.None && s.Tick < g.MaxTicks)
            {
                if (s.Tick == 20) foreach (int p in g.Out) a.Match.Enqueue(new Resign { Player = p });
                if (Array.IndexOf(saveAt, s.Tick) >= 0) File.WriteAllText(OutFile("save-" + Safe(g.Name) + "-" + s.Tick + ".sav"), SaveFile.From(a).Write());
                a.Step();
            }
            log.Append("plain run: " + s.Tick + " ticks, " + s.Winner + ", " + (w.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s\n");
            return a.Match.Checksum();
        }

        static string Safe(string name) { return new string(name.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray()); }
        static string OutFile(string name) { Directory.CreateDirectory("out"); return Path.Combine("out", name); }

        static string Machine()
        {
            string cpu = "?";
            try { cpu = File.ReadAllLines("/proc/cpuinfo").First(l => l.StartsWith("model name")).Split(':')[1].Trim(); } catch (Exception) { }
            // The same small work on every machine, so that two machines can be compared: hashing and jumping about in 4 MB.
            var jump = new int[1 << 20]; uint x = 1;
            for (int i = 0; i < jump.Length; i++) { x = x * 1664525u + 1013904223u; jump[i] = (int)(x >> 12); }
            double best = double.MaxValue;
            for (int k = 0; k < 15; k++)
            {
                var w = Stopwatch.StartNew(); int at = 0; uint h = 0;
                for (int i = 0; i < 2000000; i++) { at = jump[at]; h = (h ^ (uint)at) * 16777619u; }
                best = Math.Min(best, w.Elapsed.TotalMilliseconds); if (h == 12345) best += 0.001;
            }
            return cpu + ", " + Environment.ProcessorCount + " processors, .NET " + Environment.Version + ", yardstick " + best.ToString("0.00") + " ms";
        }

        [Test, Explicit]
        public void Measure()
        {
            string mode = Env("BAL_TICK", "cost");
            int part = EnvInt("BAL_PART", EnvInt("PART", 0)), parts = EnvInt("PARTS", 1);
            var games = mode == "cost" ? Cost() : Same();
            var log = new StringBuilder("machine: " + Machine() + "\n");
            for (int i = 0; i < games.Count; i++)
            {
                if (i % parts != part) continue;
                games[i].MaxTicks = Math.Min(games[i].MaxTicks, EnvInt("BAL_TICKS", games[i].MaxTicks));
                if (mode == "cost") CostOf(games[i], log); else SumsOf(games[i], log);
            }
            File.WriteAllText(OutFile("tick-" + mode + "-" + part + ".txt"), log.ToString());
            Console.WriteLine(log);
        }

        // ---------------- the checksums ----------------

        static ulong Hash(ulong h, string text) { foreach (char ch in text) { h ^= ch; h *= 1099511628211UL; } return h; }

        static void SumsOf(Game g, StringBuilder log)
        {
            var a = g.New(); var s = a.Match.State;
            ulong orders = 14695981039346656037UL; int count = 0;
            a.CommandQueued += (t, c) => { orders = Hash(orders, t + " " + CommandText.Write(c)); count++; };
            log.Append("## " + g.Name + "\n");
            int most = 0;
            while (s.Winner == Winner.None && s.Tick < g.MaxTicks)
            {
                if (s.Tick == 20) foreach (int p in g.Out) a.Match.Enqueue(new Resign { Player = p });
                a.Step();
                most = Math.Max(most, s.Units.Count);
                if (s.Tick % 100 == 0) log.Append(s.Tick + " " + a.Match.Checksum().ToString("x16") + " orders " + count + " " + orders.ToString("x16")
                    + (s.Tick % 600 == 0 ? " save " + Hash(14695981039346656037UL, Snapshot.Write(a)).ToString("x16") : "") + "\n");
            }
            log.Append("end " + s.Tick + " " + s.Winner + " " + a.Match.Checksum().ToString("x16") + " save " + Hash(14695981039346656037UL, Snapshot.Write(a)).ToString("x16") + " most units " + most + "\n");
        }

        // ---------------- the tables ----------------

        static void CostOf(Game g, StringBuilder log)
        {
            log.Append("\n## " + g.Name + "\n");
            ulong plain = Plain(g, log, 10800, 14400, 18000);
            int runs = EnvInt("BAL_RUNS", 3);
            var all = new List<Record>();
            for (int k = 0; k < runs; k++)
            {
                // Each run starts with some other garbage, so that the collector does not strike at the same ticks.
                for (int i = 0; i < 37 * k; i++) GC.KeepAlive(new byte[10000]);
                all.Add(Clocked(g));
                if (all[k].Sum != plain) log.Append("!! the clocked run went elsewhere than the plain one\n");
            }
            // A match plays the same way every time, so the smallest time of the runs is the work itself, without what
            // the machine did in between.
            var r = all[0];
            for (int t = 0; t < r.Ns.Count; t++)
                for (int k = 1; k < runs; k++)
                    for (int i = 0; i < Rows; i++) { r.Ns[t][i] = Math.Min(r.Ns[t][i], all[k].Ns[t][i]); r.Bytes[t][i] = Math.Min(r.Bytes[t][i], all[k].Bytes[t][i]); }
            log.Append("minute: units, buildings, average and worst tick in ms (bots of other seats in), KB a tick\n");
            for (int from = 0; from < r.Ns.Count; from += 1200)
            {
                int to = Math.Min(from + 1200, r.Ns.Count);
                var totals = Enumerable.Range(from, to - from).Select(t => Total(r, t)).ToArray();
                log.Append("  " + (from / 600).ToString().PadLeft(3) + ": " + r.Units.Skip(from).Take(to - from).Max().ToString().PadLeft(4) + " units " + r.Buildings[to - 1].ToString().PadLeft(4) + " buildings  "
                    + Ms(totals.Average()) + " " + Ms(totals.Max()) + "  " + (Enumerable.Range(from, to - from).Average(t => (double)Bytes(r, t)) / 1024).ToString("0.0") + "\n");
            }
            Table(r, "ticks from minute 18", Enumerable.Range(0, r.Ns.Count).Where(t => t >= 10800).ToList(), log);
            Table(r, "ticks with 250 units or more", Enumerable.Range(0, r.Ns.Count).Where(t => r.Units[t] >= 250).ToList(), log);
            Table(r, "every tick but the first ten", Enumerable.Range(10, Math.Max(0, r.Ns.Count - 10)).ToList(), log);
        }

        static string Ms(double ns) { return (ns / 1e6).ToString("0.000").PadLeft(8); }
        static long Total(Record r, int t) { long n = 0; for (int i = 0; i < Rows; i++) if (i != OwnBot) n += r.Ns[t][i]; return n; }
        static long Bytes(Record r, int t) { long n = 0; for (int i = 0; i < Rows; i++) if (i != OwnBot) n += r.Bytes[t][i]; return n; }

        static void Table(Record r, string what, List<int> ticks, StringBuilder log)
        {
            log.Append("-- " + what + ": " + ticks.Count + " ticks\n");
            if (ticks.Count == 0) return;
            log.Append("   units " + ticks.Min(t => r.Units[t]) + " to " + ticks.Max(t => r.Units[t]) + ", average " + ticks.Average(t => r.Units[t]).ToString("0") + "; buildings to " + ticks.Max(t => r.Buildings[t]) + "\n");
            log.Append("   " + "system".PadRight(26) + " average   1% over     worst   bytes a tick   ticks that allocate\n");
            void Line(string name, Func<int, long> ns, Func<int, long> bytes)
            {
                var sorted = ticks.Select(ns).OrderBy(x => x).ToArray();
                log.Append("   " + name.PadRight(26) + Ms(sorted.Average()) + "  " + Ms(sorted[(int)(sorted.Length * 0.99)]) + "  " + Ms(sorted[sorted.Length - 1]) + "  "
                    + ticks.Average(t => (double)bytes(t)).ToString("0").PadLeft(12) + "   " + (100.0 * ticks.Count(t => bytes(t) > 0) / ticks.Count).ToString("0.0").PadLeft(6) + "%\n");
            }
            Line("TICK (with others' bots)", t => Total(r, t), t => Bytes(r, t));
            Line("TICK (rules alone)", t => Total(r, t) - r.Ns[t][Bots], t => Bytes(r, t) - r.Bytes[t][Bots]);
            foreach (int row in Enumerable.Range(0, Rows).OrderByDescending(i => ticks.Sum(t => (long)r.Ns[t][i])))
            {
                if (ticks.Average(t => (double)r.Ns[t][row]) < 200 && ticks.Max(t => r.Ns[t][row]) < 50000 && ticks.Sum(t => (long)r.Bytes[t][row]) == 0) continue;
                Line(NameOf(row), t => r.Ns[t][row], t => r.Bytes[t][row]);
            }
            log.Append("   the worst ticks:\n");
            foreach (int t in ticks.OrderByDescending(t => Total(r, t)).Take(12))
                log.Append("     t" + t + " " + r.Units[t] + " units" + Ms(Total(r, t)) + " ms: " + string.Join(", ", Enumerable.Range(0, Rows).Where(i => i != OwnBot).OrderByDescending(i => r.Ns[t][i]).Take(5).Select(i => NameOf(i) + " " + Ms(r.Ns[t][i]).Trim())) + "\n");
        }
    }
}
