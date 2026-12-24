using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AgeOfVillages.Sim;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The owner's rule: 60 fps is the floor, also at 2560x1440 in the lowest frames. Late in a match the game made about
    /// 10 KB of garbage a frame, which set off a garbage collection every few seconds and pushed frames over 16.7 ms. A
    /// bot-vs-bot Badlands match is run late and what five seconds of play allocate is counted per second of play: an
    /// average per frame flatters, since at 250 fps most frames run no rules tick. The test also writes who allocates
    /// (the HUD's parts, and every call stack that ends in an allocation) to the log. In the core game every panel is
    /// then opened twice, which must not stutter.
    /// </summary>
    public class LateMatchGarbageTest
    {
        [TearDown]
        public void ForgetSetup()
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            FogOfWar.Force = false; Time.captureFramerate = 0; PerfProbe.On = false; PerfProbe.AllocGauge = null;
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator ALateMatchSecondAllocatesUnder120Kilobytes() { return Measure(21 * 600, 120); }

        /// <summary>The same in the core game, the one the app opens on, with its fog; then its panels. At minute 14, as
        /// this match is won at minute 16 and a match that is over runs no rules.</summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator ALateCoreGameIsQuietAndItsPanelsOpenWithoutAStutter()
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, new SkirmishSetup { HouseRules = "stream" });
            FogOfWar.Force = true;
            return Measure(14 * 600, 150, true);
        }

        static IEnumerator Measure(int target, int limit, bool panels = false)
        {
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>();
            Assert.IsNotNull(runner);
            runner.DebugBotPlaysHuman = true;
            while (runner.Match.State.Tick < target && runner.Match.State.Winner == Winner.None)
            {
                runner.DebugFastForward(Mathf.Min(300, target - runner.Match.State.Tick));
                yield return null;
            }
            Debug.Log("[garbage] late match at tick " + runner.Match.State.Tick + " units " + runner.Match.State.Units.Count
                + " buildings " + runner.Match.State.Buildings.Count + " winner " + runner.Match.State.Winner);
            Assert.AreEqual(Winner.None, runner.Match.State.Winner, "the match still runs");
            Time.captureFramerate = 60; // 60 frames to a second of play, however fast this machine is
            for (int f = 0; f < 120; f++) yield return null;

            // The measured frames: "GC Allocated In Frame", the counter the perf log's gcB column reads.
            using var gcFrame = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            for (int f = 0; f < 3; f++) yield return null;
            // Is the counter live inside a frame? Then it can time sections; else the mono heap gauge does.
            long c0 = gcFrame.CurrentValue; var probe = new byte[5000]; long c1 = gcFrame.CurrentValue;
            long m0 = Profiler.GetMonoUsedSizeLong(); var probe2 = new byte[5000]; long m1 = Profiler.GetMonoUsedSizeLong();
            bool live = c1 - c0 >= 5000;
            Debug.Log("[garbage] counter live " + live + " (" + (c1 - c0) + "), mono gauge sees " + (m1 - m0) + " " + probe.Length + probe2.Length);
            // Who allocates: the HUD's steps and parts through the perf probe, over the same frames.
            PerfProbe.AllocGauge = live ? (Func<long>)(() => gcFrame.CurrentValue) : Profiler.GetMonoUsedSizeLong;
            PerfProbe.NamedGc.Clear();
            PerfProbe.On = true;
            const int Frames = 300;
            long total = 0, worst = 0;
            var spikes = new List<long>(Frames);
            for (int f = 0; f < Frames; f++)
            {
                yield return null;
                long d = gcFrame.LastValue;
                total += d; worst = Math.Max(worst, d);
                if (d > 8192) spikes.Add(d);
            }
            PerfProbe.On = false; PerfProbe.AllocGauge = null;
            double perSecond = total / 1024.0 / (Frames / 60);
            Debug.Log("[garbage] a late second of play allocates " + perSecond.ToString("0") + " KB on average over " + Frames + " frames, worst " + worst
                + "; frames over 8 KB: " + spikes.Count + " (" + string.Join(" ", spikes) + ")");
            var sb = new StringBuilder();
            sb.Append("[garbage] hud bytes/frame:");
            foreach (var kv in PerfProbe.NamedGc.OrderByDescending(k => k.Value).Take(30)) sb.Append(' ').Append(kv.Key).Append('=').Append(kv.Value / Frames);
            Debug.Log(sb.ToString());
            var stutters = new StringBuilder();
            if (panels) yield return OpenEveryPanel(stutters);
#if UNITY_EDITOR
            yield return ProfileFromLog(180);
#endif
            Assert.AreEqual("", stutters.ToString(), "panels that stutter");
            Assert.Less(perSecond, limit, "kilobytes a second of a late match allocates");
        }

        /// <summary>The goal: no first opening over two frames (33 ms), no later one over one (16 ms), and while the panel is
        /// open none of its refreshes over 2 ms or 10 KB (measured 24 Dec: at most 9.9 KB in 0.4 ms). Other work on the machine slows single frames: so the openings get
        /// half as much again (50 and 24 ms; before the panels were kept they took up to 145 and 54), and a panel is slow to
        /// open again only when both later openings were. What misses goes into the list.</summary>
        static IEnumerator OpenEveryPanel(StringBuilder misses)
        {
            var runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>();
            var hud = UnityEngine.Object.FindAnyObjectByType<HudController>().State;
            var placement = UnityEngine.Object.FindAnyObjectByType<PlacementController>();
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            int shop = ShopSystem.BuildingOf(s, me).Id, soldiers = StreamOrders.SoldierBuildings(s, me)[0];
            int hall = s.Buildings.Find(b => b.Owner == me && d.buildings[b.Def].id == Placement.TownHallId).Id;
            var panels = new (string Name, string Part, Action<bool> Open)[]
            {
                ("hero", "HeroPanel", hud.SetHero),
                ("shop", "ShopPanel", on => placement.Select(on ? shop : 0)),
                ("build board", "BuildBoardHud", BuildBoardHud.SetOpen),
                ("town board", "StreamBoard", StreamBoard.SetOpen),
                ("scoreboard", "Scoreboard", on => hud.ForceScoreboard = on),
                ("soldier building", "BuyPanel", on => placement.Select(on ? soldiers : 0)),
                ("hall", "BuyPanel", on => placement.Select(on ? hall : 0)),
                ("statistics", "AdvancedStats", AdvancedStats.Current.SetOpen),
            };
            using var gcFrame = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            PerfProbe.AllocGauge = () => gcFrame.CurrentValue;
            var watch = new System.Diagnostics.Stopwatch();
            string slowBefore = "";
            GC.Collect();
            for (int opening = 1; opening <= 3; opening++)
                foreach (var p in panels)
                {
                    // Opened just after a rules tick: the tick's own 5 ms are not the panel's.
                    int tick = s.Tick;
                    for (int f = 0; f < 60 && s.Tick == tick; f++) yield return null;
                    p.Open(true);
                    watch.Restart();
                    yield return null;
                    double ms = watch.Elapsed.TotalMilliseconds;
                    long made = gcFrame.LastValue, most = 0; double longest = 0;
                    PerfProbe.On = true;
                    for (int f = 0; f < 60; f++)
                    {
                        PerfProbe.Frame.Clear(); PerfProbe.NamedGc.Clear();
                        yield return null;
                        if (PerfProbe.NamedGc.TryGetValue(p.Part, out long b)) most = Math.Max(most, b);
                        if (PerfProbe.Frame.TryGetValue(p.Part, out long t)) longest = Math.Max(longest, t * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
                    }
                    PerfProbe.On = false;
                    p.Open(false);
                    string line = p.Name + ", opening " + opening + ": " + ms.ToString("0.0") + " ms, " + made / 1024 + " KB; a refresh at most " + longest.ToString("0.00") + " ms, " + most + " bytes";
                    Debug.Log("[garbage] " + line);
                    bool slow = opening == 1 ? ms > 50 : ms > 24 || longest > 2;
                    if (most > 10240 || (slow && (opening == 1 || slowBefore.Contains(p.Name)))) misses.Append('\n').Append(line);
                    if (slow && opening == 2) slowBefore += p.Name + ";";
                }
        }

#if UNITY_EDITOR
        static IEnumerator ProfileFromLog(int frames)
        {
            // Batch mode keeps no frames for the profiler window; a binary log, loaded back, has them.
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aov-garbage-profile");
            bool started = false;
            try
            {
                Profiler.logFile = path; Profiler.enableBinaryLog = true; Profiler.enableAllocationCallstacks = true; Profiler.enabled = true;
                started = true;
            }
            catch (Exception e) { Debug.Log("[garbage] profiler log failed to start: " + e.Message); }
            if (!started) yield break;
            for (int f = 0; f < frames + 2; f++) yield return null;
            Profiler.enabled = false; Profiler.enableAllocationCallstacks = false; Profiler.enableBinaryLog = false; Profiler.logFile = "";
            yield return null;
            try { ReadProfile(path + ".raw", frames); }
            catch (Exception e) { Debug.Log("[garbage] profiler log failed to read: " + e); }
            UnityEditorInternal.ProfilerDriver.ClearAllFrames();
            try { System.IO.File.Delete(path + ".raw"); } catch (Exception) { }
        }

        static void ReadProfile(string raw, int frames)
        {
            Debug.Log("[garbage] profile " + raw + " exists " + System.IO.File.Exists(raw) + " size " + (System.IO.File.Exists(raw) ? new System.IO.FileInfo(raw).Length : 0));
            UnityEditorInternal.ProfilerDriver.ClearAllFrames();
            bool ok = UnityEditorInternal.ProfilerDriver.LoadProfile(raw, false);
            int first = UnityEditorInternal.ProfilerDriver.firstFrameIndex, lastF = UnityEditorInternal.ProfilerDriver.lastFrameIndex;
            Debug.Log("[garbage] profile loaded " + ok + " frames " + first + ".." + lastF);
            // Every allocation by the game's own functions it came through, innermost first.
            var by = new Dictionary<string, long>();
            var stack = new List<ulong>();
            int seen = 0;
            for (int fi = Math.Max(first, 0); fi <= lastF; fi++)
                using (var view = UnityEditorInternal.ProfilerDriver.GetRawFrameDataView(fi, 0))
                {
                    if (view == null || !view.valid) continue;
                    seen++;
                    for (int i = 0; i < view.sampleCount; i++)
                    {
                        if (view.GetSampleName(i) != "GC.Alloc") continue;
                        view.GetSampleCallstack(i, stack);
                        string way = "";
                        int named = 0;
                        for (int k = 0; k < stack.Count && named < 5; k++)
                        {
                            string name = view.ResolveMethodInfo(stack[k]).methodName ?? "";
                            if (!name.Contains("AgeOfVillages")) continue;
                            way += (named++ == 0 ? "" : " < ") + name.Substring(name.LastIndexOf("AgeOfVillages") + 14);
                        }
                        if (named == 0) way = "(not the game's)";
                        by.TryGetValue(way, out long sum);
                        by[way] = sum + view.GetSampleMetadataAsLong(i, 0);
                    }
                }
            if (seen == 0) { Debug.Log("[garbage] the profiler recorded no frames"); return; }
            var sb = new StringBuilder();
            sb.Append("[garbage] profiler frames ").Append(seen).Append(" | bytes/frame:");
            foreach (var kv in by.OrderByDescending(k => k.Value).Take(60)) sb.Append("\n  ").Append(kv.Value / seen).Append("  ").Append(kv.Key);
            Debug.Log(sb.ToString());
        }
#endif
    }
}
