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
