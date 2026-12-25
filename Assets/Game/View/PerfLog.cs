using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using AgeOfVillages.Sim;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Timing sections the view code marks so <see cref="PerfLog"/> can say where frame time goes. Off (one bool test)
    /// unless the player was started with <c>-perfLog</c>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class PerfProbe
    {
        public enum Section { Sim, Hud, HudParts, Minimap, Count }

        public static bool On;
        static readonly long[] ticks = new long[(int)Section.Count];

        static long gc0;

        public static long Begin()
        {
            if (!On) return 0;
            if (AllocGauge != null) gc0 = AllocGauge();
            return Stopwatch.GetTimestamp();
        }

        public static void End(Section s, long t0)
        {
            if (On) ticks[(int)s] += Stopwatch.GetTimestamp() - t0;
        }

        // Named sub-sections (the HUD's parts, keyed by their type), summed the same way.
        public static readonly Dictionary<string, long> Named = new Dictionary<string, long>();

        /// <summary>The same since <see cref="PerfLog"/> last cleared it, which it does once a frame: what a slow frame was spent on.</summary>
        public static Dictionary<string, long> Frame = new Dictionary<string, long>();

        // Bytes the main thread allocated in each named sub-section (since its Begin), when a test sets the gauge.
        public static Func<long> AllocGauge;
        public static readonly Dictionary<string, long> NamedGc = new Dictionary<string, long>();
        static readonly Dictionary<Type, string> typeNames = new Dictionary<Type, string>();

        public static void EndNamed(object key, long t0)
        {
            if (!On) return;
            var type = key.GetType();
            if (!typeNames.TryGetValue(type, out var name)) typeNames[type] = name = type.Name;
            EndNamed(name, t0);
        }

        public static void EndNamed(string name, long t0)
        {
            if (!On) return;
            long now = Stopwatch.GetTimestamp(), gc = AllocGauge != null ? AllocGauge() - gc0 : 0;
            Frame.TryGetValue(name, out var f);
            Frame[name] = f + now - t0;
            Named.TryGetValue(name, out var t);
            Named[name] = t + now - t0;
            NamedGc.TryGetValue(name, out var g);
            NamedGc[name] = g + gc;
        }

        /// <summary>Milliseconds in a section since the last call, then resets it.</summary>
        public static double Take(Section s)
        {
            double ms = ticks[(int)s] * 1000.0 / Stopwatch.Frequency;
            ticks[(int)s] = 0;
            return ms;
        }
    }

    /// <summary>
    /// DEBUG: a player started with <c>-perfLog &lt;file&gt;</c> measures itself and quits. It runs the phases in
    /// <c>-perfPhases</c> (default <c>title,early,late,paused</c>): the title screen, a Badlands bot-vs-bot core game at
    /// minute 2, the same match fast-forwarded to <c>-perfLateMinute</c> (default 18: it ends in minute 20; <c>-perfMap</c> names another map), and that match paused with the
    /// pause menu up. <c>load</c> saves the match on screen, plays on for a minute and loads the save, which has to be the saved match again.
    /// <c>-perfQuality n</c> forces a Unity quality level, <c>-perfGraphics Low|Medium|High</c> a graphics level (not stored), <c>-perfRender scale=0.7,cascades=2,...</c> single render settings. Each phase warms up for 4 s and then logs one line a second for <c>-perfSeconds</c> (default 20):
    /// fps, the frame's CPU and GPU time (when frame timing stats are on), draw calls, batches, set-pass calls,
    /// triangles, GC bytes a frame, this process's CPU use, the sim tick and the HUD, and the player loop's costliest
    /// steps. A summary line per phase ends the file. Saves and logs go to a folder beside the file, so the player's own
    /// are not touched. Tools/perf-run.sh launches a build with it and adds the GPU's own busy figure.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class PerfLog : MonoBehaviour
    {
        string path;
        string[] phases = { "title", "early", "late", "paused" };
        float seconds = 20f, warmup = 4f;
        int lateMinute = 18;
        int quality = -1;
        float volume = -1f; // -perfVolume 0: a run in the background is not heard
        string render = "";
        int graphics = -1;
        StreamWriter writer;

        ProfilerRecorder drawCalls, batches, setPass, triangles, gcBytes, mainThread, renderThread, gpuFrame;
        readonly FrameTiming[] timing = new FrameTiming[1];

        // Player-loop step timing: a marker runs before every step; the time to the next marker is that step's.
        static readonly List<string> stepNames = new List<string>();
        static long[] stepTicks = new long[0];
        static int lastStep = -1;
        static long lastStamp;
        // The steps' times and the named sections as the last whole frame left them, and the steps' a frame earlier.
        static long[] stepEnd = new long[0], stepSnap = new long[0];
        static Dictionary<string, long> ended = new Dictionary<string, long>();

        static void FrameEnds()
        {
            Array.Copy(stepEnd, stepSnap, stepEnd.Length);
            Array.Copy(stepTicks, stepEnd, stepTicks.Length);
            var was = ended;
            ended = PerfProbe.Frame;
            was.Clear();
            PerfProbe.Frame = was;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            var args = Environment.GetCommandLineArgs();
            string file = null;
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-perfLog") file = args[i + 1];
            if (file == null) return;
            var go = new GameObject("Perf log");
            DontDestroyOnLoad(go);
            var log = go.AddComponent<PerfLog>();
            log.path = file;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-perfPhases") log.phases = args[i + 1].Split(',');
                if (args[i] == "-perfSeconds") log.seconds = float.Parse(args[i + 1], CultureInfo.InvariantCulture);
                if (args[i] == "-perfLateMinute") log.lateMinute = int.Parse(args[i + 1], CultureInfo.InvariantCulture);
                if (args[i] == "-perfMap" && System.Enum.TryParse(args[i + 1], out MapLayout map)) log.layout = map;
                if (args[i] == "-perfRender") log.render = args[i + 1];
                if (args[i] == "-perfGraphics") log.graphics = System.Array.IndexOf(GraphicsQuality.Names, args[i + 1]);
                if (args[i] == "-perfVsync") FramePacing.Unseen = args[i + 1] == "0"; // for a window behind others
                if (args[i] == "-perfVolume") log.volume = float.Parse(args[i + 1], CultureInfo.InvariantCulture);
                if (args[i] == "-perfQuality") log.quality = int.Parse(args[i + 1], CultureInfo.InvariantCulture);
            }
            string dir = Path.GetDirectoryName(Path.GetFullPath(file));
            SaveSlots.RootOverride = Path.Combine(dir, "perf-saves");
            MenuShot.ForcedSeed = 1000;
            PerfProbe.On = true;
            HookPlayerLoop();
        }

        static void HookPlayerLoop()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var tops = loop.subSystemList;
            for (int t = 0; t < tops.Length; t++)
            {
                var subs = tops[t].subSystemList;
                if (subs == null) continue;
                var list = new List<PlayerLoopSystem>();
                foreach (var sub in subs)
                {
                    list.Add(Marker(tops[t].type.Name + "." + (sub.type != null ? sub.type.Name : "?")));
                    list.Add(sub);
                }
                if (t == tops.Length - 1) list.Add(Marker("(between frames)", true));
                tops[t].subSystemList = list.ToArray();
            }
            loop.subSystemList = tops;
            PlayerLoop.SetPlayerLoop(loop);
            stepTicks = new long[stepNames.Count]; stepEnd = new long[stepNames.Count]; stepSnap = new long[stepNames.Count];
        }

        struct PerfMarker { }

        static PlayerLoopSystem Marker(string name, bool ends = false)
        {
            int index = stepNames.Count;
            stepNames.Add(name);
            return new PlayerLoopSystem
            {
                type = typeof(PerfMarker),
                updateDelegate = () =>
                {
                    long now = Stopwatch.GetTimestamp();
                    if (lastStep >= 0) stepTicks[lastStep] += now - lastStamp;
                    lastStep = index;
                    lastStamp = now;
                    if (ends) FrameEnds();
                },
            };
        }

        void OnEnable()
        {
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            gcBytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            renderThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread", 1);
            gpuFrame = ProfilerRecorder.StartNew(ProfilerCategory.Render, "GPU Frame Time", 1);
        }

        void OnDisable()
        {
            drawCalls.Dispose(); batches.Dispose(); setPass.Dispose(); triangles.Dispose(); gcBytes.Dispose();
            mainThread.Dispose(); renderThread.Dispose(); gpuFrame.Dispose();
        }

        // Per-second sums, filled every frame by Update.
        int frames;
        double cpuMain, cpuRender, gpu, recMain, recRender, recGpu;
        int timedFrames, recFrames, recGpuFrames;
        long sumDraw, sumBatch, sumSetPass, sumTris, sumGc;
        bool measuring;
        long lastHeap;
        int lastGcCount, collections;

        readonly List<float> frameMs = new List<float>();
        readonly List<float> phaseFrameMs = new List<float>();
        long lastFrameStamp;
        string worstNote = "";
        float worstMs;

        void Update()
        {
            FrameTimingManager.CaptureFrameTimings();
            if (volume >= 0f) AudioListener.volume = volume;
            long now = Stopwatch.GetTimestamp();
            float dt = lastFrameStamp == 0 ? 0f : (float)((now - lastFrameStamp) * 1000.0 / Stopwatch.Frequency);
            lastFrameStamp = now;
            if (!measuring) { lastFrameStepsValid = false; return; }
            if (lastFrameStepsValid)
            {
                NoteSlow(dt);
                frameMs.Add(dt); phaseFrameMs.Add(dt);
                if (dt > worstMs) { worstMs = dt; worstNote = SlowestSteps(); }
            }
            lastFrameStepsValid = true;
            frames++;
            if (FrameTimingManager.GetLatestTimings(1, timing) == 1)
            {
                cpuMain += timing[0].cpuMainThreadFrameTime;
                cpuRender += timing[0].cpuRenderThreadFrameTime;
                gpu += timing[0].gpuFrameTime;
                timedFrames++;
            }
            if (mainThread.Valid && mainThread.Count > 0) { recMain += mainThread.LastValue / 1e6; recRender += renderThread.Valid ? renderThread.LastValue / 1e6 : 0; recFrames++; }
            if (gpuFrame.Valid && gpuFrame.Count > 0) { recGpu += gpuFrame.LastValue / 1e6; recGpuFrames++; }
            sumDraw += drawCalls.Valid ? drawCalls.LastValue : -1;
            sumBatch += batches.Valid ? batches.LastValue : -1;
            sumSetPass += setPass.Valid ? setPass.LastValue : -1;
            sumTris += triangles.Valid ? triangles.LastValue : -1;
            // Release players have no GC recorder: the managed heap's growth between frames stands in (a frame with
            // a collection is skipped).
            long heap = GC.GetTotalMemory(false);
            int gcs = GC.CollectionCount(0);
            if (gcBytes.Valid) sumGc += gcBytes.LastValue;
            else if (gcs == lastGcCount && heap >= lastHeap) sumGc += heap - lastHeap;
            if (gcs != lastGcCount) collections++;
            lastHeap = heap; lastGcCount = gcs;
        }

        // The frames the scripts took longest in, with what they spent it on. Ranked by script time rather than by the
        // frame's own length, so that a run in a background window (held back by the display) still names them.
        const int SlowKept = 16;
        const float SlowScriptMs = 4f;
        struct Slow
        {
            public double Script, Update, Late;
            public float Frame;
            public KeyValuePair<string, long>[] Parts;
            public override string ToString()
            {
                var sb = new StringBuilder("  ").Append(F(Script)).Append(" (Update ").Append(F(Update)).Append(", LateUpdate ").Append(F(Late)).Append(", frame ").Append(F(Frame)).Append(')');
                foreach (var p in Parts) if (p.Key != null) sb.Append(' ').Append(p.Key).Append('=').Append(F(Ms(p.Value)));
                return sb.ToString();
            }
        }
        readonly List<Slow> slow = new List<Slow>();
        readonly Dictionary<string, long> slowest = new Dictionary<string, long>();
        int updateStep = -1, lateStep = -1, over4, over8, over12;

        void NoteSlow(float dt)
        {
            foreach (var kv in ended)
                if (!slowest.TryGetValue(kv.Key, out var most) || kv.Value > most) slowest[kv.Key] = kv.Value;
            if (updateStep < 0) { updateStep = stepNames.IndexOf("Update.ScriptRunBehaviourUpdate"); lateStep = stepNames.IndexOf("PreLateUpdate.ScriptRunBehaviourLateUpdate"); }
            if (updateStep < 0 || lateStep < 0) return;
            double u = Ms(stepEnd[updateStep] - stepSnap[updateStep]), l = Ms(stepEnd[lateStep] - stepSnap[lateStep]);
            if (u + l > 4) over4++;
            if (u + l > 8) over8++;
            if (u + l > 12) over12++;
            if (u + l < SlowScriptMs || (slow.Count == SlowKept && u + l <= slow[SlowKept - 1].Script)) return;
            // The eight largest, picked without sorting or text: the log must not make the next frame a slow one.
            var parts = new KeyValuePair<string, long>[8];
            foreach (var kv in ended)
            {
                int k = parts.Length;
                while (k > 0 && kv.Value > parts[k - 1].Value) { if (k < parts.Length) parts[k] = parts[k - 1]; k--; }
                if (k < parts.Length) parts[k] = kv;
            }
            if (slow.Count == SlowKept) slow.RemoveAt(SlowKept - 1);
            int at = 0;
            while (at < slow.Count && slow[at].Script >= u + l) at++;
            slow.Insert(at, new Slow { Script = u + l, Update = u, Late = l, Frame = dt, Parts = parts });
        }

        static double Ms(long ticks) { return ticks * 1000.0 / Stopwatch.Frequency; }

        static void Top(Dictionary<string, long> from, int count, int per, StringBuilder sb)
        {
            var list = new List<KeyValuePair<string, long>>(from);
            list.Sort((x, y) => y.Value.CompareTo(x.Value));
            for (int k = 0; k < Mathf.Min(count, list.Count); k++) sb.Append(' ').Append(list[k].Key).Append('=').Append(F(Ms(list[k].Value) / per));
        }

        readonly Dictionary<string, long> phaseNamed = new Dictionary<string, long>();

        IEnumerator Start()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            writer = new StreamWriter(path, false) { AutoFlush = true };
            if (quality >= 0) QualitySettings.SetQualityLevel(quality, true);
            writer.WriteLine("# perfLog " + DateTime.Now.ToString("s", CultureInfo.InvariantCulture)
                + " screen " + Screen.width + "x" + Screen.height + (Screen.fullScreen ? " fullscreen" : " windowed")
                + " quality " + QualitySettings.names[QualitySettings.GetQualityLevel()]
                + " vsync " + QualitySettings.vSyncCount + " targetFrameRate " + Application.targetFrameRate
                + " refresh " + Screen.currentResolution.refreshRateRatio.value.ToString("0.#", CultureInfo.InvariantCulture)
                + " frameTimingStats " + FrameTimingManager.IsFeatureEnabled()
                + " dev " + UnityEngine.Debug.isDebugBuild
                + " recorders main/render/gpu/draw " + mainThread.Valid + "/" + renderThread.Valid + "/" + gpuFrame.Valid + "/" + drawCalls.Valid);
            var summaries = new List<string>();

            foreach (var phase in phases)
            {
                yield return Enter(phase);
                if (quality >= 0 && QualitySettings.GetQualityLevel() != quality) QualitySettings.SetQualityLevel(quality, true);
                if (graphics >= 0) GraphicsQuality.Apply((GraphicsQuality.Level)graphics);
                ApplyRender();
                if (abort != null) { writer.WriteLine("# " + phase + ": " + abort); abort = null; continue; }
                var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                writer.WriteLine("# phase " + phase + " screen " + Screen.width + "x" + Screen.height + " vsync " + QualitySettings.vSyncCount
                    + (rp != null ? " renderScale " + F(rp.renderScale) + " cascades " + rp.shadowCascadeCount + " shadowRes " + rp.mainLightShadowmapResolution + " hdr " + rp.supportsHDR : "") + " graphics " + (graphics >= 0 ? GraphicsQuality.Names[graphics] : GraphicsQuality.Current.ToString()) + " render '" + render + "'"
                    + " targetFrameRate " + Application.targetFrameRate + " quality " + QualitySettings.names[QualitySettings.GetQualityLevel()]
                    + (runner != null && runner.Match != null ? " tick " + runner.Match.State.Tick + " units " + runner.Match.State.Units.Count + " buildings " + runner.Match.State.Buildings.Count + " rules " + (AgeOfVillages.Sim.Stream.On(runner.Match.State) ? "core" : "old") : ""));
                float until = Time.realtimeSinceStartup + warmup;
                while (Time.realtimeSinceStartup < until)
                {
                    // Only the paused phase may hold the match (a stray key or focus change must not stop it).
                    if (phase != "paused" && phase != "title" && runner != null && runner.Paused)
                    {
                        writer.WriteLine("# " + phase + ": the match was paused; resuming it");
                        var end = FindAnyObjectByType<EndScreen>();
                        if (end != null && end.MenuOpen) end.Resume(); else runner.Paused = false;
                    }
                    yield return null;
                }
                // Without a screen (-batchmode) a frame has no end to wait for, and no picture.
                if (!Application.isBatchMode)
                {
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.ChangeExtension(path, null) + "-" + phase + ".png");
                }

                var acc = new Acc();
                ResetSecond();
                phaseNamed.Clear(); phaseFrameMs.Clear(); worstMs = 0; worstNote = "";
                slow.Clear(); slowest.Clear(); over4 = over8 = over12 = 0;
                int phaseFrames = 0;
                measuring = true;
                for (int sec = 0; sec < Mathf.RoundToInt(seconds); sec++)
                {
                    float start = Time.realtimeSinceStartup;
                    var cpu0 = Process.GetCurrentProcess().TotalProcessorTime;
                    while (Time.realtimeSinceStartup < start + 1f) yield return null;
                    float wall = Time.realtimeSinceStartup - start;
                    if (runner != null && runner.Match != null) ticksSeen = runner.Match.State.Tick;
                    double cpuPct = (Process.GetCurrentProcess().TotalProcessorTime - cpu0).TotalMilliseconds / (wall * 10.0);
                    phaseFrames += frames;
                    writer.WriteLine(Line(phase, sec, wall, cpuPct, acc) + " | frames " + Percentiles(frameMs, out _, out _, out _));
                    ResetSecond();
                    // Closing a second is this log's own work, not a frame of the game: it is left out.
                    lastFrameStepsValid = false;
                }
                measuring = false;
                writer.WriteLine("# memory " + phase + ": resident " + (Process.GetCurrentProcess().WorkingSet64 >> 20) + " MB, Unity allocated "
                    + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20) + " MB, reserved " + (UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() >> 20)
                    + " MB, mono heap " + (UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() >> 20) + " MB, graphics driver " + (UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() >> 20) + " MB");
                var ps = new StringBuilder();
                Top(phaseNamed, 24, Mathf.Max(1, phaseFrames), ps);
                ps.Append("\n  longest in one frame (ms)");
                Top(slowest, 24, 1, ps);
                ps.Append("\n  frames whose scripts took over 4/8/12 ms: ").Append(over4).Append('/').Append(over8).Append('/').Append(over12).Append(" of ").Append(phaseFrameMs.Count).Append("; the slowest:");
                foreach (var one in slow) ps.Append('\n').Append(one.ToString());
                summaries.Add(acc.Summary(phase, seconds) + "\n  frames " + Percentiles(phaseFrameMs, out _, out _, out _)
                    + "\n  worst frame" + worstNote + "\n  parts (ms/frame)" + ps);
            }
            writer.WriteLine("# summary: phase fps cpuMain cpuRender gpu draw batches setpass tris gcB/frame proc% sim hud hudParts minimap");
            foreach (var s in summaries) writer.WriteLine(s);
            writer.Close();
            Application.Quit();
        }

        // -perfRender scale=0.7,cascades=2,shadowRes=1024,hdr=0,hard=1,shadowDist=40: tries render settings on the
        // running pipeline (players only: in the editor this would change the asset on disk).
        void ApplyRender()
        {
            if (string.IsNullOrEmpty(render) || Application.isEditor) return;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            foreach (var kv in render.Split(','))
            {
                var p = kv.Split('=');
                if (p.Length != 2) continue;
                float v = float.Parse(p[1], CultureInfo.InvariantCulture);
                switch (p[0])
                {
                    case "scale": if (urp != null) urp.renderScale = v; break;
                    case "cascades": if (urp != null) urp.shadowCascadeCount = (int)v; break;
                    case "shadowRes": if (urp != null) urp.mainLightShadowmapResolution = (int)v; break;
                    case "hdr": if (urp != null) urp.supportsHDR = v != 0; break;
                    case "shadowDist": if (urp != null) urp.shadowDistance = v; break;
                    case "hard":
                        foreach (var l in FindObjectsByType<Light>())
                            if (l.type == LightType.Directional && l.shadows != LightShadows.None) l.shadows = v != 0 ? LightShadows.Hard : LightShadows.Soft;
                        break;
                    case "shadows":
                        foreach (var l in FindObjectsByType<Light>())
                            if (l.type == LightType.Directional && v == 0) l.shadows = LightShadows.None;
                        break;
                }
            }
        }

        MatchRunner runner;
        string abort;
        int ticksSeen;
        MapLayout layout = MapLayout.Badlands; // -perfMap: BlackSpire is the final battle, five towns

        // The game the app ships: the core game, with its fog and the map's own weather.
        void StartMatch()
        {
            SkirmishSetup.Last = new SkirmishSetup { Layout = layout, Seed = 7, Weather = MapCatalog.Weather(DefsLoader.Load(), layout) };
            MatchLaunch.StartNew(layout, 7);
        }

        IEnumerator Enter(string phase)
        {
            switch (phase)
            {
                case "title":
                    if (SceneManager.GetActiveScene().name != MatchLaunch.MenuScene) { MenuShot.ForcedSeed = 1000; SceneManager.LoadScene(MatchLaunch.MenuScene); }
                    for (int f = 0; f < 10; f++) yield return null;
                    break;
                case "early":
                case "human":
                    StartMatch();
                    for (int f = 0; f < 5; f++) yield return null;
                    runner = FindAnyObjectByType<MatchRunner>();
                    if (runner == null) { abort = "no match runner"; yield break; }
                    runner.DebugBotPlaysHuman = phase == "early";
                    runner.DebugFastForward(1200);
                    break;
                case "late":
                    if (runner == null) { StartMatch(); for (int f = 0; f < 5; f++) yield return null; runner = FindAnyObjectByType<MatchRunner>(); }
                    if (runner == null) { abort = "no match runner"; yield break; }
                    runner.DebugBotPlaysHuman = true;
                    int target = lateMinute * 600;
                    while (runner.Match.State.Tick < target && runner.Match.State.Winner == Winner.None)
                    {
                        runner.DebugFastForward(Mathf.Min(300, target - runner.Match.State.Tick));
                        yield return null;
                    }
                    if (runner.Match.State.Winner != Winner.None) abort = "the match ended at tick " + runner.Match.State.Tick + ", before minute " + lateMinute; // its end screen is not a late match
                    break;
                case "paused":
                    var end = FindAnyObjectByType<EndScreen>();
                    if (end == null) { abort = "no match to pause"; yield break; }
                    end.OpenMenu();
                    break;
                case "load":
                    if (runner == null) { abort = "no match to save"; yield break; }
                    var was = runner.Match;
                    int at = was.State.Tick;
                    ulong sum = was.Checksum();
                    runner.Save(SaveSlots.Quick);
                    runner.DebugFastForward(600);
                    runner.Load(SaveSlots.Quick);
                    while (runner.IsLoading) yield return null;
                    writer.WriteLine("# load: " + (runner.Match != was && runner.Match.State.Tick == at && runner.Match.Checksum() == sum ? "the saved match came back" : "FAILED") + ", tick " + at);
                    break;
                case "unfocused":
                    // Measured with the window in the background: perf-run.sh brings another app forward.
                    break;
                default: abort = "unknown phase"; yield break;
            }
        }

        bool lastFrameStepsValid;

        // The steps that took longest in the last whole frame (for the worst frame).
        string SlowestSteps()
        {
            int a = -1, b = -1, c = -1; long va = 0, vb = 0, vc = 0;
            for (int i = 0; i < stepTicks.Length; i++)
            {
                long d = stepEnd[i] - stepSnap[i];
                if (d > va) { c = b; vc = vb; b = a; vb = va; a = i; va = d; }
                else if (d > vb) { c = b; vc = vb; b = i; vb = d; }
                else if (d > vc) { c = i; vc = d; }
            }
            string Part(int i, long v) { return i < 0 ? "" : " " + stepNames[i] + "=" + F(v * 1000.0 / Stopwatch.Frequency); }
            return Part(a, va) + Part(b, vb) + Part(c, vc);
        }

        static string Percentiles(List<float> ms, out float p99, out float worst, out int over)
        {
            p99 = worst = 0; over = 0;
            if (ms.Count == 0) return "no frames";
            var sorted = new List<float>(ms);
            sorted.Sort();
            p99 = sorted[Mathf.Clamp(Mathf.CeilToInt(sorted.Count * 0.99f) - 1, 0, sorted.Count - 1)];
            worst = sorted[sorted.Count - 1];
            foreach (var v in ms) if (v > 1000f / 60f + 0.5f) over++;
            return "p50 " + F(sorted[sorted.Count / 2]) + " p99 " + F(p99) + " worst " + F(worst) + " over16.7 " + over + "/" + ms.Count;
        }

        void ResetSecond()
        {
            foreach (var k in new List<string>(PerfProbe.Named.Keys)) if (!phaseNamed.ContainsKey(k)) phaseNamed[k] = 0;
            foreach (var kv in PerfProbe.Named) phaseNamed[kv.Key] += kv.Value;
            PerfProbe.Named.Clear();
            frameMs.Clear();
            frames = 0; cpuMain = cpuRender = gpu = recMain = recRender = recGpu = 0; timedFrames = recFrames = recGpuFrames = 0;
            sumDraw = sumBatch = sumSetPass = sumTris = sumGc = 0; collections = 0;
            for (int i = 0; i < (int)PerfProbe.Section.Count; i++) PerfProbe.Take((PerfProbe.Section)i);
            for (int i = 0; i < stepTicks.Length; i++) stepTicks[i] = 0;
        }

        static string F(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }

        string Line(string phase, int sec, float wall, double cpuPct, Acc acc)
        {
            int n = Mathf.Max(1, frames);
            double fps = frames / wall;
            double main = timedFrames > 0 ? cpuMain / timedFrames : recFrames > 0 ? recMain / recFrames : -1;
            double render = timedFrames > 0 ? cpuRender / timedFrames : recFrames > 0 ? recRender / recFrames : -1;
            double g = timedFrames > 0 ? gpu / timedFrames : recGpuFrames > 0 ? recGpu / recGpuFrames : -1;
            double sim = PerfProbe.Take(PerfProbe.Section.Sim) / n, hud = PerfProbe.Take(PerfProbe.Section.Hud) / n;
            double parts = PerfProbe.Take(PerfProbe.Section.HudParts) / n, mini = PerfProbe.Take(PerfProbe.Section.Minimap) / n;
            acc.Add(fps, main, render, g, sumDraw / (double)n, sumBatch / (double)n, sumSetPass / (double)n, sumTris / (double)n, sumGc / (double)n, cpuPct, sim, hud, parts, mini);

            var sb = new StringBuilder();
            sb.Append(phase).Append(' ').Append(sec).Append(" tick ").Append(ticksSeen)
              .Append(" fps ").Append(F(fps))
              .Append(" cpuMain ").Append(F(main)).Append(" cpuRender ").Append(F(render)).Append(" gpu ").Append(F(g))
              .Append(" draw ").Append(sumDraw / n).Append(" batches ").Append(sumBatch / n).Append(" setpass ").Append(sumSetPass / n)
              .Append(" tris ").Append(sumTris / n).Append(" gcB ").Append(sumGc / n).Append(" gcRuns ").Append(collections)
              .Append(" proc% ").Append(F(cpuPct))
              .Append(" sim ").Append(F(sim)).Append(" hud ").Append(F(hud)).Append(" hudParts ").Append(F(parts)).Append(" minimap ").Append(F(mini))
              .Append(" | steps");
            // The player loop's five costliest steps this second, in ms a frame.
            var order = new List<int>();
            for (int i = 0; i < stepTicks.Length; i++) order.Add(i);
            order.Sort((a, b) => stepTicks[b].CompareTo(stepTicks[a]));
            for (int k = 0; k < Mathf.Min(8, order.Count); k++)
            {
                int i = order[k];
                double ms = stepTicks[i] * 1000.0 / Stopwatch.Frequency / n;
                acc.Step(stepNames[i], ms);
                sb.Append(' ').Append(stepNames[i]).Append('=').Append(F(ms));
            }
            return sb.ToString();
        }

        sealed class Acc
        {
            readonly double[] sum = new double[14];
            int count;
            readonly Dictionary<string, double> steps = new Dictionary<string, double>();

            public void Add(params double[] v) { for (int i = 0; i < v.Length; i++) sum[i] += v[i]; count++; }
            public void Step(string name, double ms) { steps.TryGetValue(name, out var s); steps[name] = s + ms; }

            public string Summary(string phase, float seconds)
            {
                var sb = new StringBuilder("= ").Append(phase);
                foreach (var s in sum) sb.Append(' ').Append(F(s / Math.Max(1, count)));
                var top = new List<KeyValuePair<string, double>>(steps);
                top.Sort((a, b) => b.Value.CompareTo(a.Value));
                sb.Append(" | steps");
                for (int k = 0; k < Math.Min(10, top.Count); k++) sb.Append(' ').Append(top[k].Key).Append('=').Append(F(top[k].Value / Math.Max(1, count)));
                return sb.ToString();
            }
        }
    }
}
