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
    /// bot-vs-bot Badlands match is run to minute 21 and its frames must allocate under 1 KB on average over 300 frames.
    /// The test also writes who allocates (the HUD's parts, and every call stack that ends in an allocation) to the log.
    /// </summary>
    public class LateMatchGarbageTest
    {
        [TearDown]
        public void ForgetSetup() { typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null); FogOfWar.Force = false; }

        [UnityTest, Timeout(1200000)]
        public IEnumerator ALateMatchFrameAllocatesUnderOneKilobyte() { return Measure(1024); }

        /// <summary>The same in the core game, the one the app opens on, with its fog. Its rules make several hundred bytes
        /// a frame themselves (a search per soldier building every tick), so it may make two.</summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator ALateCoreGameFrameAllocatesUnderTwoKilobytes()
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, new SkirmishSetup { HouseRules = "stream", BigFights = false });
            FogOfWar.Force = true;
            return Measure(2048);
        }

        static IEnumerator Measure(int limit)
        {
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>();
            Assert.IsNotNull(runner);
            runner.DebugBotPlaysHuman = true;
            int target = 21 * 600;
            while (runner.Match.State.Tick < target && runner.Match.State.Winner == Winner.None)
            {
                runner.DebugFastForward(Mathf.Min(300, target - runner.Match.State.Tick));
                yield return null;
            }
            Debug.Log("[garbage] late match at tick " + runner.Match.State.Tick + " units " + runner.Match.State.Units.Count
                + " buildings " + runner.Match.State.Buildings.Count + " winner " + runner.Match.State.Winner);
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
            double avg = total / (double)Frames;
            Debug.Log("[garbage] late frame allocates " + avg.ToString("0") + " bytes on average over " + Frames + " frames, worst " + worst
                + "; frames over 8 KB: " + spikes.Count + " (" + string.Join(" ", spikes) + ")");
            var sb = new StringBuilder();
            sb.Append("[garbage] hud bytes/frame:");
            foreach (var kv in PerfProbe.NamedGc.OrderByDescending(k => k.Value).Take(30)) sb.Append(' ').Append(kv.Key).Append('=').Append(kv.Value / Frames);
            Debug.Log(sb.ToString());
#if UNITY_EDITOR
            yield return ProfileFromLog(180);
#endif
            Assert.Less(avg, limit, "bytes a late-match frame allocates on average");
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
