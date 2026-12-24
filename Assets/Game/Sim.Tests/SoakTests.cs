using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The overnight soak and fuzz runs (explicit: minutes to hours). Run with Tools/soak.sh, which sets the env vars:
    // SOAK_SEEDS (matches per test, default 8), SOAK_FROM (first seed, default 1), SOAK_OUT (a file each result line is
    // appended to). Each test plays its matches in parallel and fails listing every match that threw, broke an
    // invariant, was not deterministic or did not replay. Stalls are written out but do not fail the test.
    [Explicit("long: run with Tools/soak.sh")]
    public class SoakTests
    {
        static int Env(string name, int fallback) { return int.TryParse(Environment.GetEnvironmentVariable(name), out var n) ? n : fallback; }
        static readonly int Seeds = Env("SOAK_SEEDS", 8), From = Env("SOAK_FROM", 1), Threads = Env("SOAK_THREADS", 4);
        static readonly ParallelOptions Parallelism = new ParallelOptions { MaxDegreeOfParallelism = Threads };
        static readonly string[] Comps = { null, TeamComps.Classic, "hardriders", "powdergang", "revival" };
        static readonly object outLock = new object();

        static void Write(string line)
        {
            var path = Environment.GetEnvironmentVariable("SOAK_OUT");
            lock (outLock)
            {
                TestContext.Progress.WriteLine(line);
                if (!string.IsNullOrEmpty(path)) System.IO.File.AppendAllText(path, line + "\n");
            }
        }

        // Plays each spec checked, then bare (no observers) to compare, then (every replayEvery-th) through a save.
        static void Soak(string name, List<SoakHarness.Spec> specs, bool bare = true, int replayEvery = 4)
        {
            var failures = new List<string>();
            int ticks = 0, stalls = 0;
            Parallel.For(0, specs.Count, Parallelism, i =>
            {
                var spec = specs[i];
                var r = SoakHarness.Play(spec);
                string extra = "";
                bool failed = r.Failed;
                if (!failed && bare)
                {
                    var b = SoakHarness.PlayBare(spec);
                    if (b.Error != null) { failed = true; extra += "\n  BARE RUN THREW: " + b.Error; }
                    else if (b.Checksum != r.Checksum || b.Tick != r.Tick)
                    { failed = true; extra += "\n  NOT DETERMINISTIC: checked run " + r.Tick + "/" + r.Checksum.ToString("x16") + ", bare run " + b.Tick + "/" + b.Checksum.ToString("x16"); }
                }
                if (!failed && replayEvery > 0 && i % replayEvery == 0)
                {
                    string why = ReplayCheck(spec, new SimRandom((uint)(spec.Seed + 99)));
                    if (why != null) { failed = true; extra += "\n  REPLAY: " + why; }
                }
                string line = (failed ? "FAIL " : "ok   ") + r.Line() + extra;
                Write("[" + name + "] " + line);
                lock (failures)
                {
                    ticks += r.Tick;
                    stalls += r.Stalls.Count;
                    if (failed) failures.Add(line);
                }
            });
            Write("[" + name + "] " + specs.Count + " matches, " + ticks + " ticks, " + failures.Count + " failed, " + stalls + " stall lines");
            if (failures.Count > 0) Assert.Fail(failures.Count + " of " + specs.Count + " failed:\n" + string.Join("\n", failures));
        }

        /// <summary>
        /// Plays the spec to a random tick, saves, and replays the save in random slices: the replay must reach the saved
        /// tick with the saved checksum, and then play on to the same end as the original. Null when it does.
        /// </summary>
        public static string ReplayCheck(SoakHarness.Spec spec, SimRandom rng)
        {
            var a = SoakHarness.NewSession(spec);
            int stop = 300 + rng.Next(Math.Max(1, Math.Min(spec.MaxTicks, 20000) - 300));
            var fuzzRng = new SimRandom((uint)(spec.Seed * 7 + 12345));
            var fuzz = new List<Command>();
            while (a.Match.State.Tick < stop && a.Match.State.Winner == Winner.None)
            {
                if (spec.Fuzzer != SoakHarness.Fuzz.None && fuzzRng.Next(100) < spec.FuzzPercent)
                {
                    fuzz.Clear();
                    if (spec.Fuzzer == SoakHarness.Fuzz.Wild) SoakHarness.WildCommands(fuzzRng, a.Match, spec, fuzz);
                    else SoakHarness.PlausibleCommands(fuzzRng, a.Match, spec.Human, fuzz);
                    foreach (var c in fuzz) a.Enqueue(c);
                }
                a.Step();
            }
            var text = SaveFile.From(a).Write();
            var save = SaveFile.Parse(text);
            var replay = new Replay(save, SoakHarness.Defs());
            replay.Session.BotPlaysHuman = spec.HumanBot;
            int guard = 0;
            while (!replay.Advance(1 + rng.Next(700))) if (++guard > 100000) return "replay never finished";
            if (!replay.Matches)
                return "save at tick " + save.Tick + " (" + save.Commands.Count + " commands) replayed to tick " + replay.Session.Match.State.Tick
                    + " checksum " + replay.Session.Match.Checksum().ToString("x16") + ", saved " + save.Checksum.ToString("x16");
            // Play both on for a while, the human side idle: the replayed session must stay in step (the enemy bot
            // resumed where it was; the debug bot on the human's side is not part of a save).
            a.BotPlaysHuman = false;
            replay.Session.BotPlaysHuman = false;
            for (int t = 0; t < 1200 && a.Match.State.Winner == Winner.None; t++)
            {
                a.Step();
                replay.Session.Step();
            }
            if (a.Match.Checksum() != replay.Session.Match.Checksum())
                return "after replaying to " + save.Tick + " and playing on to " + a.Match.State.Tick + " the two differ";
            return null;
        }

        // Every comp pairing (drawn, classic and the three comps, each side), both seats, many seeds; teams of five.
        [Test]
        public void BadlandsBotMatches()
        {
            var specs = new List<SoakHarness.Spec>();
            for (int i = 0; i < Seeds; i++)
            {
                int seed = From + i;
                int pair = (seed * 7) % (Comps.Length * Comps.Length);
                specs.Add(new SoakHarness.Spec
                {
                    Layout = MapLayout.Badlands, Seed = seed, TeamSize = 5, Human = seed % 2,
                    Comps = new[] { Comps[pair / Comps.Length], Comps[pair % Comps.Length] },
                });
            }
            Soak("badlands", specs);
        }

        // Overnight: every layout but the two old ones, the peoples, factions and weathers rotated over the seeds, with
        // some player-like orders mixed in on every third match. New layouts, races and weathers join by themselves.
        // SOAK_LAYOUT names one layout; SOAK_SEEDS is matches per layout.
        [Test]
        public void EveryMapMatrix()
        {
            var d = SoakHarness.Defs();
            var only = Environment.GetEnvironmentVariable("SOAK_LAYOUT");
            var races = d.races.races.ConvertAll(r => r.id);
            var weathers = new List<string> { null };
            foreach (var w in d.weather.weather) if (w.onTicks > 0) weathers.Add(w.id);
            var factions = new List<string> { null };
            if (d.factions != null && d.factions.factions != null) foreach (var f in d.factions.factions) factions.Add(f.id);
            var specs = new List<SoakHarness.Spec>();
            int n = 0;
            foreach (MapLayout layout in Enum.GetValues(typeof(MapLayout)))
            {
                if (layout == MapLayout.OneLane || layout == MapLayout.ThreeLanes) continue;
                if (!string.IsNullOrEmpty(only) && layout.ToString() != only) continue;
                n++;
                for (int i = 0; i < Seeds; i++)
                {
                    int seed = From + i, k = seed + n * 5;
                    specs.Add(new SoakHarness.Spec
                    {
                        Layout = layout, Seed = seed, TeamSize = 5, Human = seed % 2,
                        Races = new[] { races[k % races.Count], races[(k / races.Count + k + 1) % races.Count] },
                        Factions = new[] { factions[k % factions.Count], factions[(k * 3 + 1) % factions.Count] },
                        Weather = weathers[k % weathers.Count],
                        Fuzzer = seed % 3 == 0 ? SoakHarness.Fuzz.Plausible : SoakHarness.Fuzz.None,
                    });
                }
            }
            Soak("matrix", specs);
        }

        // The two old maps with the menu's team of one, played to 30000 ticks (they have no sundown).
        [Test]
        public void OldMapBotMatches()
        {
            var specs = new List<SoakHarness.Spec>();
            for (int i = 0; i < Seeds; i++)
                foreach (var layout in new[] { MapLayout.OneLane, MapLayout.ThreeLanes })
                    specs.Add(new SoakHarness.Spec { Layout = layout, Seed = From + i, TeamSize = 1, Human = i % 2, MaxTicks = 30000 });
            Soak("oldmaps", specs);
        }

        // Badlands with teams of one to four (not offered by the menu, but the sim takes any size).
        [Test]
        public void BadlandsOtherTeamSizes()
        {
            var specs = new List<SoakHarness.Spec>();
            for (int i = 0; i < Seeds; i++)
                specs.Add(new SoakHarness.Spec { Layout = MapLayout.Badlands, Seed = From + i, TeamSize = 1 + i % 4, Human = i % 2 });
            Soak("teamsizes", specs);
        }

        // A human who never touches anything (a tester who walked away), against the bot: the match must still end.
        [Test]
        public void IdleHumanMatches()
        {
            var specs = new List<SoakHarness.Spec>();
            for (int i = 0; i < Seeds; i++)
            {
                var layout = i % 4 == 3 ? MapLayout.OneLane : MapLayout.Badlands;
                specs.Add(new SoakHarness.Spec
                {
                    Layout = layout, Seed = From + i, TeamSize = layout == MapLayout.Badlands ? 5 : 1, Human = i % 2, HumanBot = false,
                    Comps = new[] { Comps[i % Comps.Length], Comps[(i + 2) % Comps.Length] }, MaxTicks = layout == MapLayout.Badlands ? 24100 : 30000,
                });
            }
            Soak("idle", specs);
        }

        // A random human sending every command type with junk fields (both sides and players that do not exist),
        // while the bots play both towns.
        [Test]
        public void WildFuzz()
        {
            var specs = new List<SoakHarness.Spec>();
            var layouts = new[] { MapLayout.Badlands, MapLayout.Badlands, MapLayout.ThreeLanes, MapLayout.OneLane };
            for (int i = 0; i < Seeds; i++)
            {
                var layout = layouts[i % layouts.Length];
                specs.Add(new SoakHarness.Spec
                {
                    Layout = layout, Seed = From + i, TeamSize = layout == MapLayout.Badlands ? 5 : 1, Human = i % 2,
                    Fuzzer = SoakHarness.Fuzz.Wild, FuzzPercent = 30, CheckEvery = 1, MaxTicks = layout == MapLayout.Badlands ? 24100 : 20000,
                    HumanBot = i % 3 != 0,
                });
            }
            Soak("wild", specs, replayEvery: 2);
        }

        // A random but legal human (build, staff, trade, buy, upgrade, calls, helps, wall, plan, focus), with and
        // without its side's bot, against the bot.
        [Test]
        public void PlausibleFuzz()
        {
            var specs = new List<SoakHarness.Spec>();
            for (int i = 0; i < Seeds; i++)
                specs.Add(new SoakHarness.Spec
                {
                    Layout = i % 4 == 3 ? MapLayout.ThreeLanes : MapLayout.Badlands, Seed = From + i, TeamSize = i % 4 == 3 ? 1 : 5, Human = i % 2,
                    Fuzzer = SoakHarness.Fuzz.Plausible, FuzzPercent = 10 + (i % 3) * 20, CheckEvery = 5, HumanBot = i % 2 == 0,
                    Comps = new[] { Comps[i % Comps.Length], Comps[(i / Comps.Length) % Comps.Length] },
                });
            Soak("plausible", specs, replayEvery: 2);
        }

        // Commands that can only be invalid (from a player that does not exist, or naming a building that is not the
        // player's) must leave no trace: two copies of a match run in lockstep, one also gets those commands, and their
        // checksums must agree after every tick.
        [Test]
        public void InvalidCommandsLeaveNoTrace()
        {
            var failures = new List<string>();
            int ticks = 0, sent = 0;
            Parallel.For(0, Seeds, Parallelism, i =>
            {
                var layout = i % 3 == 2 ? MapLayout.ThreeLanes : MapLayout.Badlands;
                var spec = new SoakHarness.Spec { Layout = layout, Seed = From + i, TeamSize = layout == MapLayout.Badlands ? 5 : 1, Human = i % 2, Fuzzer = SoakHarness.Fuzz.Wild };
                string why = Lockstep(spec, 24100, out int t, out int n);
                lock (failures) { ticks += t; sent += n; if (why != null) failures.Add(spec + ": " + why); }
                Write("[lockstep] " + (why == null ? "ok   " : "FAIL ") + spec + " ticks " + t + " invalid commands " + n + (why == null ? "" : "\n  " + why));
            });
            Write("[lockstep] " + Seeds + " matches, " + ticks + " ticks, " + sent + " invalid commands, " + failures.Count + " failed");
            if (failures.Count > 0) Assert.Fail(string.Join("\n", failures));
        }

        // ---------------- Extreme states (soak round two) ----------------

        static readonly string[] Extremes = { "no population", "only the halls stand", "no stock", "every hero dead", "boss and hall fall together", "both halls fall together" };

        /// <summary>
        /// Puts a bot-vs-bot match into one extreme state by direct writes (no population; every building but the halls
        /// gone; no food, wood or gold; every hero dead at once; the Thunderbird and player 1's hall killed on the same
        /// tick; both halls killed on the same tick), then plays on with the bots, checking the invariants every tick
        /// from the one after the write. Returns null or what broke.
        /// </summary>
        public static string Extreme(MapLayout layout, int seed, int teamSize, int kind, int at, int ticks, out int played)
        {
            played = 0;
            var defs = TestWorld.LoadDefs();
            var session = new MatchSession(layout, seed, teamSize, seed % 2, defs, oldGame: true) { BotPlaysHuman = true };
            var s = session.Match.State; var d = session.Match.Defs;
            try
            {
                while (s.Tick < at && s.Winner == Winner.None) session.Step();
                if (s.Winner != Winner.None) return null;
                var halls = new List<Building>();
                foreach (var b in s.Buildings) if (d.buildings[b.Def].id == Placement.TownHallId) halls.Add(b);
                switch (kind)
                {
                    case 0:
                        foreach (var p in s.Players) { p.Population = 0; p.Enlisted = 0; p.Food = 0; }
                        break;
                    case 1:
                        foreach (var b in s.Buildings) if (d.buildings[b.Def].id != Placement.TownHallId) b.Hp = 0;
                        break;
                    case 2:
                        foreach (var p in s.Players) { p.Food = 0; p.Wood = 0; p.Gold = 0; }
                        break;
                    case 3:
                        foreach (var h in s.Heroes) { var u = HeroSystem.HeroUnit(s, h); if (u != null) u.Hp = 0; }
                        break;
                    case 4:
                    {
                        bool boss = false;
                        foreach (var u in s.Units)
                            if (u.Owner == Camps.Neutral && u.Hp > 0 && u.Slot >= 0 && u.Slot < s.Lane.Camps.Length && Camps.IsBoss(s, d, u.Slot)) { u.Hp = 0; boss = true; }
                        if (!boss) return null; // no Thunderbird up (or not Badlands)
                        foreach (var b in halls) if (b.Owner == 1) b.Hp = 0;
                        break;
                    }
                    case 5:
                        foreach (var b in halls) b.Hp = 0;
                        break;
                }
                session.Step();
                played++;
                if (kind == 5 && s.Winner != Winner.Draw) return "both halls fell on one tick but the winner is " + s.Winner;
                if (kind == 4 && s.Winner != Winner.Player0) return "player 1's hall fell but the winner is " + s.Winner;
                for (int i = 0; i < ticks; i++)
                {
                    var bad = Invariants.Check(s, d);
                    if (bad.Count > 0) return "t" + s.Tick + ": " + string.Join("; ", bad.GetRange(0, Math.Min(5, bad.Count)));
                    if (s.Winner != Winner.None) break;
                    session.Step();
                    played++;
                }
                var save = SaveFile.Parse(SaveFile.From(session).Write());
                var loaded = SaveFile.Load(save, TestWorld.LoadDefs(), null, out var error);
                if (loaded == null) return "the save after the extreme state does not load: " + error;
                if (loaded.Match.Checksum() != session.Match.Checksum()) return "the save after the extreme state loads with another checksum";
                return null;
            }
            catch (Exception e) { return "t" + s.Tick + " threw " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace; }
        }

        [Test]
        public void ExtremeStates()
        {
            var failures = new List<string>();
            int ticks = 0, n = Seeds * Extremes.Length;
            Parallel.For(0, n, Parallelism, i =>
            {
                int seed = From + i / Extremes.Length, kind = i % Extremes.Length;
                var layout = seed % 4 == 3 ? MapLayout.ThreeLanes : seed % 4 == 2 ? MapLayout.OneLane : MapLayout.Badlands;
                int team = layout == MapLayout.Badlands ? 1 + seed % Teams.MaxSize : 1;
                int at = 2000 + (seed * 997) % 9000;
                string why = Extreme(layout, seed, team, kind, at, 1500, out int played);
                string tag = layout + " seed " + seed + " team " + team + " at t" + at + ": " + Extremes[kind];
                lock (failures) { ticks += played; if (why != null) failures.Add(tag + ": " + why); }
                Write("[extreme] " + (why == null ? "ok   " : "FAIL ") + tag + " played " + played + (why == null ? "" : "\n  " + why));
            });
            Write("[extreme] " + n + " cases, " + ticks + " ticks, " + failures.Count + " failed");
            if (failures.Count > 0) Assert.Fail(string.Join("\n", failures));
        }

        // ---------------- Hostile saves ----------------

        /// <summary>What loading a (possibly broken) save text came to.</summary>
        public sealed class LoadOutcome
        {
            public bool Loaded, Refused;
            /// <summary>Set when the loader broke a rule: threw past its error path, hung, allocated absurdly, or loaded a
            /// match that breaks the invariants or throws when played on.</summary>
            public string Problem;
            public long Bytes, Millis;
        }

        public const long AbsurdBytes = 1L << 30;
        public const int HangMillis = 60000;

        /// <summary>
        /// Parses and loads the text the way the game does (SaveSlots.Read, then SaveFile.Load) on its own thread with a
        /// time limit; a loaded match must pass the invariants and play on playTicks ticks without throwing.
        /// </summary>
        public static LoadOutcome TryLoad(string text, int playTicks = 200, bool changedDefs = false)
        {
            var o = new LoadOutcome();
            var task = Task.Run(() =>
            {
                long start = GC.GetAllocatedBytesForCurrentThread();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                SaveFile save;
                try { save = SaveFile.Parse(text); }
                catch (Exception) { o.Refused = true; return; } // SaveSlots.Read catches anything from Parse
                MatchSession session;
                string error;
                try { session = SaveFile.Load(save, changedDefs ? ChangedDefs() : SoakHarness.Defs(), null, out error, new List<string>()); }
                catch (Exception e) { o.Problem = "Load threw " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace; return; }
                o.Bytes = GC.GetAllocatedBytesForCurrentThread() - start;
                o.Millis = clock.ElapsedMilliseconds;
                if (session == null) { o.Refused = true; if (string.IsNullOrEmpty(error)) o.Problem = "refused without a message"; return; }
                o.Loaded = true;
                var bad = Invariants.Check(session.Match.State, session.Match.Defs);
                if (bad.Count > 0) { o.Problem = "loaded a match that breaks invariants: " + string.Join("; ", bad.GetRange(0, Math.Min(5, bad.Count))); return; }
                int t = 0;
                try { for (; t < playTicks; t++) session.Step(); }
                catch (Exception e) { o.Problem = "loaded match threw " + (t + 1) + " ticks on: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace; }
            });
            if (!task.Wait(HangMillis)) { o.Problem = "hung (over " + HangMillis + " ms)"; return o; }
            if (o.Problem == null && o.Bytes > AbsurdBytes) o.Problem = "allocated " + (o.Bytes >> 20) + " MB";
            return o;
        }

        /// <summary>Today's defs with one cost changed: a save then loads by the lenient path (as after an update).</summary>
        public static GameDefs ChangedDefs()
        {
            var d = SoakHarness.Defs();
            d.buildings[DefIndex.Building(d, "house")].costWood += 7;
            return d;
        }

        static readonly string[] HugeNumbers = { "2147483647", "-2147483648", "99999999999999999999", "4294967296", "1000000000", "-1", "-1000000", "0" };

        /// <summary>Broken copies of a save text: truncations, deleted, duplicated and swapped lines, wild numbers, bad
        /// enum names, ids pointing at nothing, repeat counts, an empty snapshot and bad header values. Each with a label.</summary>
        public static IEnumerable<KeyValuePair<string, string>> Mutations(string text, SimRandom rng, int perKind)
        {
            var lines = text.Split('\n');
            string Join(List<string> l) { return string.Join("\n", l); }
            for (int k = 0; k < 50; k++) yield return new KeyValuePair<string, string>("truncated at " + k + "/50", text.Substring(0, (int)((long)text.Length * k / 50)));
            for (int i = 0; i < perKind; i++)
            {
                var l = new List<string>(lines);
                int n = i % 3 == 0 ? 1 : i % 3 == 1 ? 5 : 50;
                var what = new List<int>();
                for (int k = 0; k < n && l.Count > 1; k++) { int at = rng.Next(l.Count); what.Add(at); l.RemoveAt(at); }
                yield return new KeyValuePair<string, string>("deleted lines " + string.Join(",", what), Join(l));
            }
            for (int i = 0; i < perKind; i++)
            {
                var l = new List<string>(lines);
                int at = rng.Next(l.Count);
                int times = i % 4 == 3 ? 100 : 1;
                for (int k = 0; k < times; k++) l.Insert(at, lines[at]);
                yield return new KeyValuePair<string, string>("duplicated line " + at + " x" + times + ": " + Short(lines[at]), Join(l));
            }
            for (int i = 0; i < perKind; i++)
            {
                var l = new List<string>(lines);
                int a = rng.Next(l.Count), b = i % 2 == 0 ? Math.Min(l.Count - 1, a + 1) : rng.Next(l.Count);
                var x = l[a]; l[a] = l[b]; l[b] = x;
                yield return new KeyValuePair<string, string>("swapped lines " + a + " and " + b, Join(l));
            }
            // Numbers: one numeric token on a random line replaced.
            for (int i = 0; i < perKind * 3; i++)
            {
                var l = new List<string>(lines);
                int at = rng.Next(l.Count);
                var swapped = ReplaceToken(l[at], rng, tok => IsNumber(tok), _ => HugeNumbers[rng.Next(HugeNumbers.Length)]);
                if (swapped == null) continue;
                l[at] = swapped;
                yield return new KeyValuePair<string, string>("number on line " + at + ": " + Short(swapped), Join(l));
            }
            // Repeat counts (a*n) made huge or negative.
            var repeats = new List<int>();
            for (int i = 0; i < lines.Length; i++) if (lines[i].IndexOf('*') > 0 && lines[i].IndexOf('[') >= 0) repeats.Add(i);
            for (int i = 0; i < perKind && repeats.Count > 0; i++)
            {
                var l = new List<string>(lines);
                int at = repeats[rng.Next(repeats.Count)];
                string[] counts = { "2000000000", "-5", "0", "99999999999", "100000000" };
                var swapped = ReplaceToken(l[at], rng, tok => tok.IndexOf('*') > 0, tok => tok.Substring(0, tok.LastIndexOf('*') + 1) + counts[rng.Next(counts.Length)]);
                if (swapped == null) continue;
                l[at] = swapped;
                yield return new KeyValuePair<string, string>("repeat count on line " + at + ": " + Short(swapped), Join(l));
            }
            // Enum names (a value of letters) made unknown.
            for (int i = 0; i < perKind; i++)
            {
                var l = new List<string>(lines);
                int at = rng.Next(l.Count);
                var swapped = ReplaceToken(l[at], rng, tok => tok.Length > 0 && char.IsLetter(tok[0]) && tok.IndexOf(':') < 0, _ => "Bogus");
                if (swapped == null) continue;
                l[at] = swapped;
                yield return new KeyValuePair<string, string>("enum on line " + at + ": " + Short(swapped), Join(l));
            }
            // A value made empty (~).
            for (int i = 0; i < perKind; i++)
            {
                var l = new List<string>(lines);
                int at = rng.Next(l.Count);
                int eq = l[at].IndexOf('=');
                if (eq < 0) continue;
                l[at] = l[at].Substring(0, eq + 1) + "~";
                yield return new KeyValuePair<string, string>("emptied line " + at + ": " + Short(l[at]), Join(l));
            }
            // Ids pointing at nothing.
            var idLines = new List<int>();
            for (int i = 0; i < lines.Length; i++) if (lines[i].IndexOf("Id=", StringComparison.Ordinal) >= 0 || lines[i].IndexOf("Ids=", StringComparison.Ordinal) >= 0) idLines.Add(i);
            for (int i = 0; i < perKind && idLines.Count > 0; i++)
            {
                var l = new List<string>(lines);
                int at = idLines[rng.Next(idLines.Count)];
                var swapped = ReplaceToken(l[at], rng, IsNumber, _ => (900000 + rng.Next(1000)).ToString());
                if (swapped == null) continue;
                l[at] = swapped;
                yield return new KeyValuePair<string, string>("id on line " + at + ": " + Short(swapped), Join(l));
            }
            // Rows of tables (buildings, units...) with an id cell pointing at nothing: whole-row edits.
            for (int i = 0; i < perKind; i++)
            {
                var l = new List<string>(lines);
                int at = rng.Next(l.Count);
                var cells = l[at].Trim().Split(' ');
                if (cells.Length < 4) continue;
                int c = rng.Next(cells.Length);
                if (!IsNumber(cells[c])) continue;
                cells[c] = HugeNumbers[rng.Next(HugeNumbers.Length)];
                l[at] = " " + string.Join(" ", cells);
                yield return new KeyValuePair<string, string>("table cell on line " + at + ": " + Short(l[at]), Join(l));
            }
            int snap = text.IndexOf("\nsnapshot=", StringComparison.Ordinal);
            if (snap >= 0)
            {
                int eol = text.IndexOf('\n', snap + 1);
                yield return new KeyValuePair<string, string>("empty snapshot section", text.Substring(0, eol + 1));
                yield return new KeyValuePair<string, string>("snapshot without state", text.Substring(0, eol + 1) + "defs=0\nbot {\n}\n");
                yield return new KeyValuePair<string, string>("empty state", text.Substring(0, eol + 1) + "state {\n}\n");
                yield return new KeyValuePair<string, string>("no snapshot, the commands replayed", text.Substring(0, snap + 1));
            }
            string[] headers = { "tick=2147483647", "tick=-5", "teamSize=1000000000", "teamSize=-3", "teamSize=0", "human=7", "human=-1", "layout=Bogus", "layout=200", "seed=-2147483648", "version=999", "version=-1", "winner=Bogus", "winner=99", "comps=bogus,bogus", "comps=", "checksum=-1" };
            foreach (var hd in headers)
            {
                string key = hd.Substring(0, hd.IndexOf('=') + 1);
                var l = new List<string>(lines);
                for (int i = 0; i < l.Count; i++) if (l[i].StartsWith(key, StringComparison.Ordinal)) { l[i] = hd; break; }
                yield return new KeyValuePair<string, string>("header " + hd, Join(l));
                // The same with no snapshot: the loader replays.
                if (snap >= 0)
                {
                    var j = Join(l);
                    int s2 = j.IndexOf("\nsnapshot=", StringComparison.Ordinal);
                    if (s2 >= 0) yield return new KeyValuePair<string, string>("header " + hd + ", no snapshot", j.Substring(0, s2 + 1));
                }
            }
        }

        /// <summary>Hostile files that are not edits of a real save.</summary>
        public static IEnumerable<KeyValuePair<string, string>> Junk(SimRandom rng)
        {
            var sb = new System.Text.StringBuilder(10 << 20);
            while (sb.Length < 10 << 20) sb.Append((char)(rng.Next(2) == 0 ? 32 + rng.Next(95) : rng.Next(256)));
            yield return new KeyValuePair<string, string>("10 MB of junk", sb.ToString());
            sb.Clear();
            while (sb.Length < 10 << 20) sb.Append("version=2\n");
            yield return new KeyValuePair<string, string>("10 MB of version lines", sb.ToString());
            sb.Clear();
            sb.Append("version=2\nlayout=Badlands\nseed=1\nteamSize=5\nhuman=0\ntick=10\nsnapshot=1\n");
            while (sb.Length < 10 << 20) sb.Append("state {\n");
            yield return new KeyValuePair<string, string>("10 MB of nested objects", sb.ToString());
            sb.Clear();
            sb.Append("version=2\nlayout=Badlands\nseed=1\nteamSize=5\nhuman=0\ntick=10\nsnapshot=1\nstate {\n Units [\n");
            while (sb.Length < 10 << 20) sb.Append("  {\n");
            yield return new KeyValuePair<string, string>("10 MB of list items opened", sb.ToString());
            sb.Clear();
            sb.Append("version=2\nlayout=Badlands\nseed=1\nteamSize=5\nhuman=0\ntick=10\n");
            while (sb.Length < 10 << 20) sb.Append("cmd=5 b SetTarget Player=0 TargetId=1\n");
            yield return new KeyValuePair<string, string>("10 MB of commands, no snapshot", sb.ToString());
            yield return new KeyValuePair<string, string>("empty file", "");
            yield return new KeyValuePair<string, string>("only a version", "version=2\n");
            yield return new KeyValuePair<string, string>("only a snapshot line", "version=2\nsnapshot=1\n");
        }

        static string Short(string line) { line = line.Trim(); return line.Length > 120 ? line.Substring(0, 120) + "..." : line; }

        static bool IsNumber(string tok)
        {
            if (tok.Length == 0) return false;
            int i = tok[0] == '-' ? 1 : 0;
            if (i >= tok.Length) return false;
            for (; i < tok.Length; i++) if (!char.IsDigit(tok[i])) return false;
            return true;
        }

        // Replaces one token (split by spaces, '=', '[', ']', '{', '}', ',') that passes the test; null when none does.
        static string ReplaceToken(string line, SimRandom rng, Func<string, bool> test, Func<string, string> with)
        {
            var starts = new List<int>(); var lens = new List<int>();
            int i = 0;
            while (i < line.Length)
            {
                while (i < line.Length && " =[]{},".IndexOf(line[i]) >= 0) i++;
                int st = i;
                while (i < line.Length && " =[]{},".IndexOf(line[i]) < 0) i++;
                if (i > st && test(line.Substring(st, i - st))) { starts.Add(st); lens.Add(i - st); }
            }
            if (starts.Count == 0) return null;
            int pick = rng.Next(starts.Count);
            return line.Substring(0, starts[pick]) + with(line.Substring(starts[pick], lens[pick])) + line.Substring(starts[pick] + lens[pick]);
        }

        /// <summary>A save text from a match played to the tick (bots both sides).</summary>
        public static string SaveAt(MapLayout layout, int seed, int teamSize, int tick)
        {
            var s = SoakHarness.NewSession(new SoakHarness.Spec { Layout = layout, Seed = seed, TeamSize = teamSize, Human = seed % 2 });
            while (s.Match.State.Tick < tick && s.Match.State.Winner == Winner.None) s.Step();
            return SaveFile.From(s).Write();
        }

        // Broken and hostile save files: the loader must refuse them cleanly or load a match that passes the invariants
        // and plays on; never throw past its error path, hang or allocate absurdly.
        [Test]
        public void HostileSaves()
        {
            var bases = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < Math.Max(1, Seeds / 4); i++)
            {
                int seed = From + i;
                bases.Add(new KeyValuePair<string, string>("badlands5 s" + seed, SaveAt(MapLayout.Badlands, seed, 5, 2000 + 4000 * (i % 4))));
                bases.Add(new KeyValuePair<string, string>("badlands2 s" + seed, SaveAt(MapLayout.Badlands, seed, 2, 6000)));
                bases.Add(new KeyValuePair<string, string>("onelane s" + seed, SaveAt(MapLayout.OneLane, seed, 1, 3000)));
                bases.Add(new KeyValuePair<string, string>("threelanes s" + seed, SaveAt(MapLayout.ThreeLanes, seed, 1, 5000)));
            }
            var cases = new List<KeyValuePair<string, string>>();
            var rng = new SimRandom((uint)(From * 17 + 3));
            foreach (var b in bases)
                foreach (var m in Mutations(b.Value, rng, Env("SOAK_PERKIND", 12))) cases.Add(new KeyValuePair<string, string>(b.Key + ": " + m.Key, m.Value));
            foreach (var j in Junk(rng)) cases.Add(j);
            var failures = new List<string>();
            int loaded = 0, refused = 0;
            long maxBytes = 0, maxMillis = 0;
            Parallel.For(0, cases.Count * 2, Parallelism, k =>
            {
                int i = k / 2;
                bool changed = k % 2 == 1;
                var o = TryLoad(cases[i].Value, 200, changed);
                string label = (changed ? "[changed defs] " : "") + cases[i].Key;
                lock (failures)
                {
                    if (o.Loaded) loaded++;
                    if (o.Refused) refused++;
                    maxBytes = Math.Max(maxBytes, o.Bytes);
                    maxMillis = Math.Max(maxMillis, o.Millis);
                    if (o.Problem != null) { failures.Add(label + ": " + o.Problem); Write("[hostile] FAIL " + label + ": " + o.Problem); }
                }
            });
            Write("[hostile] " + cases.Count + " files (each under the same and changed defs), " + loaded + " loaded, " + refused + " refused, " + failures.Count + " failed; most allocated " + (maxBytes >> 20) + " MB, slowest load " + maxMillis + " ms");
            if (failures.Count > 0) Assert.Fail(failures.Count + " of " + cases.Count + " failed:\n" + string.Join("\n", failures.GetRange(0, Math.Min(60, failures.Count))));
        }

        /// <summary>Lockstep twins; returns null when the invalid commands left no trace, else the first command that did.</summary>
        public static string Lockstep(SoakHarness.Spec spec, int maxTicks, out int ticks, out int sent)
        {
            var a = SoakHarness.NewSession(spec);
            var b = SoakHarness.NewSession(spec);
            var rng = new SimRandom((uint)(spec.Seed * 31 + 7));
            var wild = new List<Command>();
            sent = 0;
            while (a.Match.State.Winner == Winner.None && a.Match.State.Tick < maxTicks)
            {
                wild.Clear();
                SoakHarness.WildCommands(rng, a.Match, spec, wild);
                var bad = new List<Command>();
                foreach (var c in wild) if (SurelyInvalid(a.Match, c)) bad.Add(c);
                foreach (var c in bad) a.Match.Enqueue(c);
                sent += bad.Count;
                a.Step();
                b.Step();
                if (a.Match.Checksum() != b.Match.Checksum())
                {
                    ticks = a.Match.State.Tick;
                    var texts = new List<string>();
                    foreach (var c in bad) texts.Add(CommandText.Write(c));
                    return "tick " + (ticks - 1) + ": the copy given [" + string.Join(" | ", texts) + "] differs";
                }
            }
            ticks = a.Match.State.Tick;
            return null;
        }

        /// <summary>
        /// Whether the command cannot be valid: its player does not exist, or a BuildingId/MarketId names no building of
        /// that player. Resign is never surely invalid for a real player.
        /// </summary>
        public static bool SurelyInvalid(Match m, Command c)
        {
            var s = m.State;
            if (c.Player < 0 || c.Player >= s.Players.Length) return true;
            foreach (var f in c.GetType().GetFields())
            {
                if (f.Name != "BuildingId" && f.Name != "MarketId") continue;
                int id = (int)f.GetValue(c);
                bool own = false;
                foreach (var b in s.Buildings) if (b.Id == id && b.Owner == c.Player) own = true;
                if (!own) return true;
            }
            return false;
        }
    }
}
