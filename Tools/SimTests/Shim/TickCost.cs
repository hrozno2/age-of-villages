// THROW-AWAY (lane/tick-cost): what a tick of the rules costs, system by system, and the checksums that prove play is
// the same before and after. Not part of the game or of the suite; taken out again before the lane is done.
//   BAL_TICK=cost   part PART's match, played once plainly and BAL_RUNS times with a clock round every system
//   BAL_TICK=sums   part PART's share of the matches of Same(): a checksum every 100 ticks, a whole save every 600
//   BAL_TICK=trace  part PART's match of Cost(), sampled a thousand times a second from tick BAL_FROM on (.NET's own event pipe)
//   BAL_TICK=compare  the match BAL_GAMES[PART] of Cost() on this one machine with the rules of each commit in BAL_COMMITS (a,b,c);
//                   a game written w2 instead of 2: only the last commit, in a copy with a clock round each function of Inside too;
//                   f0/3 instead of a game: the first third of the deliberate faults in faults.py, and whether a test notices each
//                   abc123~inline~edge instead of abc123: with those variants of patches.json put in
//   BAL_TICK=mixed  the first BAL_SUMS parts as sums, the others as compare
//   BAL_TICK=fields the matches BAL_GAMES of Cost() with the variant "tell" put in: what was done to each path field, and why, in the ticks
//                   that worked through BAL_TILES tiles or more, and over the whole match
//   BAL_TICK=inside plays on from the save BAL_SAVE for BAL_TICKS ticks, BAL_RUNS times, in a copy with clocks; BAL_BYTES=1: bytes instead of time
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Clocks round chosen functions: tickwrap.py puts the calls in, in a copy of the project only.</summary>
    public static partial class TickClock
    {
        public static readonly string[] Names;
        public static readonly long[] Ticks = new long[200];
        public static readonly int[] Calls = new int[200];
        static readonly bool bytes = Environment.GetEnvironmentVariable("BAL_BYTES") == "1";
        public static long In() { return bytes ? GC.GetAllocatedBytesForCurrentThread() : Stopwatch.GetTimestamp(); }
        public static void Out(int k, long from) { Ticks[k] += In() - from; Calls[k]++; }
    }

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
            ("Faction", FactionSystem.Step), ("Peoples", PeoplesSystem.Step), ("GrovesGalleries", GrovesAndGalleries.Step), ("Lattice", Lattice.Step),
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
            public List<int[]> Inside = new List<int[]>(), Calls = new List<int[]>(); // the functions of tickwrap.py
            public List<string> Fields = new List<string>(); // path fields filled, repaired, copied, and the tiles worked through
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
                var ff = s.FlowFields; int f0 = ff == null ? 0 : ff.Fills, f1 = ff == null ? 0 : ff.Repairs; long f3 = ff == null ? 0 : ff.Work.Settled;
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
                if (TickClock.Names != null)
                {
                    r.Inside.Add(TickClock.Ticks.Take(TickClock.Names.Length).Select(x => (int)(x * toNs)).ToArray()); r.Calls.Add(TickClock.Calls.Take(TickClock.Names.Length).ToArray());
                    Array.Clear(TickClock.Ticks, 0, 200); Array.Clear(TickClock.Calls, 0, 200);
                }
                r.Fields.Add(s.FlowFields == null ? "" : (s.FlowFields.Fills - f0) + " filled " + (s.FlowFields.Repairs - f1) + " repaired " + (s.FlowFields.Work.Settled - f3) + " tiles");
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
            if (mode == "profile") { Profile(); return; }
            if (mode == "trace") { TraceOf(Cost()[int.Parse(Env("BAL_GAMES", "2,3,11,12").Split(',')[EnvInt("PART", 0)])]); return; }
            if (mode == "inside") { InsideOf(); return; }
            if (mode == "fields") { foreach (string g in Env("BAL_GAMES", "2").Split(',')) FieldsOf(Cost()[int.Parse(g)]); return; }
            if (mode == "compare") { Compare(Env("BAL_GAMES", "0,2,3,4,10,11,12,13").Split(',')[EnvInt("PART", 0)]); return; }
            int part = EnvInt("BAL_PART", EnvInt("PART", 0)), parts = EnvInt("PARTS", 1);
            if (mode == "mixed")
            {
                parts = EnvInt("BAL_SUMS", 6);
                if (part >= parts) { Compare(Env("BAL_GAMES", "").Split(',')[part - parts]); return; }
            }
            var games = mode == "cost" ? Cost() : Same();
            var log = new StringBuilder("machine: " + Machine() + "\n");
            for (int i = 0; i < games.Count; i++)
            {
                if (i % parts != part) continue;
                games[i].MaxTicks = Math.Min(games[i].MaxTicks, EnvInt("BAL_TICKS", games[i].MaxTicks));
                if (mode == "cost") CostOf(games[i], log); else SumsOf(games[i], log);
            }
            File.WriteAllText(OutFile("tick-" + (mode == "cost" ? "cost" : "sums") + "-" + part + ".txt"), log.ToString());
            Console.WriteLine(log);
        }

        // BAL_TICK=profile: plays on from the save BAL_SAVE, over and over for BAL_SECONDS, for a look with a sampler.
        static void Profile()
        {
            string text = File.ReadAllText(Env("BAL_SAVE", ""));
            int ticks = EnvInt("BAL_TICKS", 300), n = 0;
            var defs = TestWorld.LoadDefs();
            File.WriteAllText(Env("BAL_PID", "profile-pid.txt"), Environment.ProcessId.ToString());
            var w = Stopwatch.StartNew();
            while (w.Elapsed.TotalSeconds < EnvInt("BAL_SECONDS", 30))
            {
                var a = SaveFile.Load(SaveFile.Parse(text), defs, out _); a.BotPlaysHuman = true;
                for (int i = 0; i < ticks && a.Match.State.Winner == Winner.None; i++, n++) a.Step();
            }
            Console.WriteLine(n + " ticks in " + w.Elapsed.TotalSeconds.ToString("0.0") + " s");
        }

        // ---------------- a look inside with .NET's own sampler ----------------

        [EventSource(Name = "TickCost")]
        sealed class Marks : EventSource
        {
            public static readonly Marks Log = new Marks();
            [Event(1, Level = EventLevel.Informational)] public void Tick(int tick) { WriteEvent(1, tick); }
        }

        // Asks this process for a trace over its diagnostics socket, as dotnet-trace does; the stream that comes back is the file.
        sealed class Trace
        {
            System.Net.Sockets.Socket socket; System.Threading.Thread reader; ulong session;

            static System.Net.Sockets.Socket Open()
            {
                string dir = Environment.GetEnvironmentVariable("TMPDIR") ?? "/tmp";
                string path = Directory.GetFiles(dir, "dotnet-diagnostic-" + Environment.ProcessId + "-*-socket").First();
                var x = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.Unix, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Unspecified);
                x.Connect(new System.Net.Sockets.UnixDomainSocketEndPoint(path));
                return x;
            }

            static void Send(System.Net.Sockets.Socket to, byte command, byte[] payload)
            {
                var m = new MemoryStream(); var w = new BinaryWriter(m);
                w.Write(Encoding.ASCII.GetBytes("DOTNET_IPC_V1")); w.Write((byte)0); w.Write((ushort)(20 + payload.Length)); w.Write((byte)2); w.Write(command); w.Write((ushort)0); w.Write(payload);
                to.Send(m.ToArray());
            }

            static byte[] Read(System.Net.Sockets.Socket from, int n) { var b = new byte[n]; for (int at = 0; at < n;) { int k = from.Receive(b, at, n - at, System.Net.Sockets.SocketFlags.None); if (k == 0) throw new Exception("closed"); at += k; } return b; }

            static ulong Answer(System.Net.Sockets.Socket from)
            {
                var head = Read(from, 20); int size = BitConverter.ToUInt16(head, 14);
                var rest = Read(from, size - 20);
                if (head[16] != 255 || head[17] != 0) throw new Exception("refused: " + BitConverter.ToString(rest));
                return BitConverter.ToUInt64(rest, 0);
            }

            public void Start(string file)
            {
                var m = new MemoryStream(); var w = new BinaryWriter(m);
                void Text(string t) { if (t.Length == 0) { w.Write(0u); return; } w.Write((uint)t.Length + 1); w.Write(Encoding.Unicode.GetBytes(t)); w.Write((ushort)0); }
                w.Write(256u); w.Write(1u); w.Write(3u);
                foreach (var (name, keywords, level) in new[] { ("Microsoft-DotNETCore-SampleProfiler", 0UL, 4u), ("Microsoft-Windows-DotNETRuntime", 0x19UL, 5u), ("TickCost", ulong.MaxValue, 5u) }) { w.Write(keywords); w.Write(level); Text(name); Text(""); }
                socket = Open(); Send(socket, 2, m.ToArray()); session = Answer(socket);
                reader = new System.Threading.Thread(() => { using (var f = File.Create(file)) { var b = new byte[1 << 16]; for (int k; (k = socket.Receive(b)) > 0;) f.Write(b, 0, k); } });
                reader.Start();
            }

            public void Stop() { var x = Open(); Send(x, 1, BitConverter.GetBytes(session)); Answer(x); reader.Join(); x.Dispose(); socket.Dispose(); }
        }

        static void TraceOf(Game g)
        {
            var log = new StringBuilder("machine: " + Machine() + "\n## " + g.Name + "\n");
            int from = EnvInt("BAL_FROM", 0);
            string save = Env("BAL_SAVE", "");
            MatchSession a;
            if (save == "") a = g.New();
            else { a = SaveFile.Load(SaveFile.Parse(File.ReadAllText(save)), TestWorld.LoadDefs(), out _); a.BotPlaysHuman = true; }
            var s = a.Match.State;
            Trace trace = null;
            double toMs = 1e3 / Stopwatch.Frequency;
            while (s.Winner == Winner.None && s.Tick < Math.Min(g.MaxTicks, EnvInt("BAL_TICKS", g.MaxTicks)))
            {
                if (s.Tick == 20) foreach (int p in g.Out) a.Match.Enqueue(new Resign { Player = p });
                if (trace == null && s.Tick >= from) { trace = new Trace(); trace.Start(OutFile("trace-" + Safe(g.Name) + ".nettrace")); }
                int t = s.Tick; long t0 = Now();
                Marks.Log.Tick(t);
                a.Step();
                double ms = (Now() - t0) * toMs;
                if (ms > 3) log.Append("t" + t + " " + s.Units.Count + " units " + ms.ToString("0.0") + " ms\n");
            }
            Marks.Log.Tick(-1);
            if (trace != null) trace.Stop();
            log.Append("end " + s.Tick + " " + a.Match.Checksum().ToString("x16") + "\n");
            File.WriteAllText(OutFile("tick-trace-" + EnvInt("PART", 0) + ".txt"), log.ToString());
            Console.WriteLine(log);
        }

        // ---------------- what is done to the path fields, and why ----------------

        static void FieldsOf(Game g)
        {
            var told = typeof(FlowField).GetField("Told");
            var a = g.New(); var s = a.Match.State; var log = new StringBuilder("## " + g.Name + "\n");
            var kinds = new SortedDictionary<string, long[]>();
            while (s.Winner == Winner.None && s.Tick < g.MaxTicks)
            {
                if (s.Tick == 20) foreach (int p in g.Out) a.Match.Enqueue(new Resign { Player = p });
                long was = s.FlowFields == null ? 0 : s.FlowFields.Work.Settled; int t = s.Tick;
                told.SetValue(null, "");
                a.Step();
                long tiles = (s.FlowFields == null ? 0 : s.FlowFields.Work.Settled) - was;
                var lines = ((string)told.GetValue(null)).Split('\n').Skip(1).ToArray();
                if (tiles >= EnvInt("BAL_TILES", 30000)) log.Append("t" + t + " " + s.Units.Count + " units, " + tiles + " tiles\n" + string.Join("\n", lines) + "\n");
                foreach (string line in lines)
                {
                    string done = line.Substring(line.IndexOf(": ") + 2).Split(';')[0].Split('(')[0]; if (done.StartsWith("on from")) done = done.StartsWith("on from 0 ") ? "worked out from the goal" : "worked out further";
                    string kind = (line.Contains(" lane ") ? "lane" : line.Contains("guard") ? "guard" : line.Contains(" haul ") ? "haul" : line.Contains(" point ") ? "point" : "target") + ", " + done;
                    if (!kinds.TryGetValue(kind, out var sum)) kinds[kind] = sum = new long[2];
                    sum[0]++; sum[1] += long.Parse(line.Substring(line.IndexOf("worked ") + 7).Split(',')[0]);
                }
            }
            log.Append("end " + s.Tick + " " + a.Match.Checksum().ToString("x16") + "\n");
            foreach (var k in kinds.OrderByDescending(x => x.Value[1])) log.Append(k.Key.PadRight(50) + k.Value[0].ToString().PadLeft(8) + " times " + k.Value[1].ToString().PadLeft(10) + " tiles, " + (k.Value[1] / k.Value[0]) + " each\n");
            if (typeof(FlowField).GetField("Askers")?.GetValue(null) is Dictionary<string, int> askers) foreach (var k in askers.OrderByDescending(x => x.Value).Take(60)) log.Append(k.Value.ToString().PadLeft(8) + " " + k.Key + "\n");
            File.WriteAllText(OutFile("fields-" + Safe(g.Name) + ".txt"), log.ToString());
        }

        // ---------------- several commits on one machine ----------------

        const string Inside = "CombatSystem.Scratch,CombatSystem.UnitTurn,CombatSystem.TowerTurn,CombatSystem.PickUnit,CombatSystem.BuildingsNear,CombatSystem.TowerTarget,CombatSystem.PickBuilding,CombatSystem.HeroTargets,CombatSystem.Splash,CombatSystem.MonsterTurn,CombatSystem.StructureTakes,"
            + "CombatSystem.RemoveDeadUnits,Gathering.RaidTarget,Lattice.SpireTarget,StreamElves.GroveTarget,UnitStats.Of,StreamStats.Hit,BuildBoard.HuntsHeroes,TerrainRules.Burn,HeroAi.UnderTower,HeroAi.Guarded,MovementSystem.ClearApproach,"
            + "TeamComps.Step,TeamSystem.TrackHits,LanePressure.Measure,HeroAi.Decide,HeroSystem.HeroUnit,HeroAi.Evaluate,HeroAi.UpdateBlocked,HeroAi.UpdateWait,HeroAi.Defend,HeroAi.Finish,TeamCalls.Steer,HeroAi.WagonNear,StreamPlaces.Steer,WellSystem.Steer,"
            + "Abilities.Fire,Abilities.Prepare,HeroAi.UnderSiege,HeroAi.Behind,HeroAi.SiegeLane,HeroAi.RotateLane,Lanes.NextEnemyStructure,Lanes.FindNext,Lanes.Front,LaneRoutes.Field,TeamSystem.PlazaHeal,Defence.EnemyInZone,Camps.JungleCamp,HeroAi.WaitsForWave,HeroAi.EscortFor,HeroRoute.LanePoint,"
            + "MovementSystem.Move,MovementSystem.Separate,MovementSystem.Detour,MovementSystem.StepOffSite,Formations.Prepare,FlowField.Build,FlowField.Fill,FlowField.Reach,FlowField.Closed,FlowField.Repair,FlowGround.Refresh,FlowField.Get,FlowField.GetPoint,FlowField.GetHaulPoint,FlowField.GetHaul,FlowField.GetGuard,FlowField.GetLane,"
            + "GatherSystem.Raids,GatherSystem.SyncHaulers,GatherSystem.Act,GatherSystem.WalkTo,StreamNeighbours.Refresh,StreamNeighbours.Links,StreamKinds.Step,StreamUpgrades.Step,StreamSpoils.Step,StreamLate.Step,StreamHeroes.Step,StreamPlaces.Step,StreamSquadPath.Step,StreamItems.Step,StreamRaces.Step,StreamDeep.Step,"
            + "BuildBoard.Step,Camps.Step,Walls.InsideMask,Defence.GuardSpots,Placement.Validate,BotController.Think";

        // Games joined by + one after the other; s1/4 instead of a game: the second quarter of Same(), checksums instead of clocks.
        static void Compare(string which)
        {
            if (which.Contains('+')) { foreach (string one in which.Split('+')) Compare(one); return; }
            string sums = which[0] == 's' ? which.Substring(1) : null;
            if (which[0] == 'f') { using (var p = Process.Start("python3", "Tools/SimTests/faults.py " + which.Substring(1).Replace('/', ' '))) p.WaitForExit(); Console.WriteLine(File.ReadAllText(OutFile("faults-" + which.Substring(1).Split('/')[0] + ".txt"))); return; }
            bool inside = which[0] == 'w';
            var asked = which.TrimStart('w').Split(':'); // 2:1 is game 2 with the second set of commits; sets are parted by a slash
            int game = sums != null ? int.Parse(sums.Split('/')[0]) : int.Parse(asked[0]);
            string here = Directory.GetCurrentDirectory();
            int n = 0;
            var commits = Env("BAL_COMMITS", "").Split('/')[asked.Length > 1 ? int.Parse(asked[1]) : 0].Split(',');
            which = which.Replace(':', '-').Replace('/', '-');
            foreach (string entry in inside ? new[] { commits[commits.Length - 1] } : commits)
            {
                string sha = entry.Split('~')[0], patches = entry.Substring(sha.Length).Replace('~', ' '), at = "/tmp/compare-" + n; // sha~name~name: with those variants of patches.json
                string script = "set -e; cd '" + here + "'; git fetch -q --depth 1 origin " + sha + "; rm -rf " + at + "; git worktree add -f -q --detach " + at + " " + sha
                    + "; cp Tools/SimTests/Shim/TickCost.cs " + at + "/Tools/SimTests/Shim/; cp Tools/SimTests/SimTests.csproj " + at + "/Tools/SimTests/; cd " + at
                    + (patches == "" ? "" : "; python3 '" + here + "/Tools/SimTests/patches.py' '" + here + "/Tools/SimTests/patches.json' ." + patches)
                    + (inside ? "; python3 '" + here + "/Tools/SimTests/tickwrap.py' . " + Inside : "")
                    + "; dotnet test Tools/SimTests -v q --nologo --filter FullyQualifiedName~TickCost.Measure; cp out/tick-" + (sums != null ? "sums-" : "cost-") + game + ".txt '" + here + "/out/compare-" + which + "-" + n + "-" + sha + patches.Replace(' ', '+') + ".txt'";
                n++;
                var start = new ProcessStartInfo("env") { RedirectStandardOutput = true, RedirectStandardError = true };
                foreach (var x in new[] { "-i", "HOME=" + Environment.GetEnvironmentVariable("HOME"), "PATH=" + Environment.GetEnvironmentVariable("PATH"), "DOTNET_ROOT=" + Environment.GetEnvironmentVariable("DOTNET_ROOT"),
                    "DOTNET_CLI_TELEMETRY_OPTOUT=1", "BAL_TICK=" + (sums != null ? "sums" : "cost"), "BAL_PART=" + game, "PARTS=" + (sums != null ? sums.Split('/')[1] : "99"), "BAL_RUNS=" + Env("BAL_RUNS", "3"), "bash", "-c", script }) start.ArgumentList.Add(x);
                Directory.CreateDirectory("out");
                using (var p = Process.Start(start))
                {
                    string text = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                    p.WaitForExit();
                    Console.WriteLine(sha + " exit " + p.ExitCode + (p.ExitCode == 0 ? "" : "\n" + text));
                    if (p.ExitCode != 0) File.WriteAllText(OutFile("compare-" + which + "-" + sha + patches.Replace(' ', '+') + "-failed.txt"), text);
                }
            }
        }

        static void InsideOf()
        {
            var save = SaveFile.Parse(File.ReadAllText(Env("BAL_SAVE", "")));
            int ticks = EnvInt("BAL_TICKS", 600), runs = EnvInt("BAL_RUNS", 5), n = TickClock.Names.Length;
            bool bytes = Env("BAL_BYTES", "") == "1";
            var least = new long[ticks, n + 1]; var calls = new long[n + 1];
            for (int run = 0; run < runs; run++)
            {
                var a = SaveFile.Load(save, TestWorld.LoadDefs(), out _); a.BotPlaysHuman = true;
                for (int t = 0; t < ticks; t++)
                {
                    Array.Clear(TickClock.Ticks, 0, 200); Array.Clear(TickClock.Calls, 0, 200);
                    long from = TickClock.In();
                    a.Step();
                    long all = TickClock.In() - from;
                    for (int k = 0; k <= n; k++) { long x = k == n ? all : TickClock.Ticks[k]; if (run == 0 || x < least[t, k]) least[t, k] = x; if (run == 0 && k < n) calls[k] += TickClock.Calls[k]; }
                }
            }
            var log = new StringBuilder((bytes ? "bytes" : "microseconds") + ", " + ticks + " ticks from " + Env("BAL_SAVE", "") + ", least of " + runs + " runs\n" + "function".PadRight(38) + "    a tick     worst   calls a tick   ticks with any\n");
            double unit = bytes ? 1 : 1000.0 * Stopwatch.Frequency / 1e9;
            foreach (int k in Enumerable.Range(0, n + 1).OrderByDescending(i => Enumerable.Range(0, ticks).Sum(t => least[t, i])))
            {
                var row = Enumerable.Range(0, ticks).Select(t => least[t, k]).ToArray();
                if (row.Sum() > 0) log.Append((k == n ? "TICK" : TickClock.Names[k]).PadRight(38) + (row.Average() / unit).ToString("0.0").PadLeft(10) + (row.Max() / unit).ToString("0").PadLeft(10) + (calls[k] / (double)ticks).ToString("0.0").PadLeft(15) + (100.0 * row.Count(x => x > 0) / ticks).ToString("0.0").PadLeft(15) + "%\n");
            }
            Console.WriteLine(log);
            File.WriteAllText(OutFile("inside.txt"), log.ToString());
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
            ulong plain = Plain(g, log);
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
                {
                    for (int i = 0; i < Rows; i++) { r.Ns[t][i] = Math.Min(r.Ns[t][i], all[k].Ns[t][i]); r.Bytes[t][i] = Math.Min(r.Bytes[t][i], all[k].Bytes[t][i]); }
                    if (TickClock.Names != null) for (int i = 0; i < TickClock.Names.Length; i++) r.Inside[t][i] = Math.Min(r.Inside[t][i], all[k].Inside[t][i]);
                }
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
            if (TickClock.Names != null)
            {
                log.Append("   " + "inside".PadRight(34) + " average   1% over     worst   calls a tick\n");
                foreach (int k in Enumerable.Range(0, TickClock.Names.Length).OrderByDescending(i => ticks.Sum(t => (long)r.Inside[t][i])))
                {
                    var sorted = ticks.Select(t => (long)r.Inside[t][k]).OrderBy(x => x).ToArray();
                    log.Append("   " + TickClock.Names[k].PadRight(34) + Ms(sorted.Average()) + "  " + Ms(sorted[(int)(sorted.Length * 0.99)]) + "  " + Ms(sorted[sorted.Length - 1]) + "  " + ticks.Average(t => (double)r.Calls[t][k]).ToString("0.0").PadLeft(12) + "\n");
                }
            }
            log.Append("   the worst ticks:\n");
            foreach (int t in ticks.OrderByDescending(t => Total(r, t)).Take(12))
                log.Append("     t" + t + " " + r.Units[t] + " units" + Ms(Total(r, t)) + " ms: " + string.Join(", ", Enumerable.Range(0, Rows).Where(i => i != OwnBot).OrderByDescending(i => r.Ns[t][i]).Take(5).Select(i => NameOf(i) + " " + Ms(r.Ns[t][i]).Trim())) + "; fields " + r.Fields[t]
                    + (TickClock.Names == null ? "" : "; inside " + string.Join(", ", Enumerable.Range(0, TickClock.Names.Length).OrderByDescending(i => r.Inside[t][i]).Take(14).Select(i => TickClock.Names[i] + " " + Ms(r.Inside[t][i]).Trim() + " (" + r.Calls[t][i] + ")"))) + "\n");
        }
    }
}
