using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The Graphics setting: Low, Medium or High, kept in PlayerPrefs and applied live. High is the look as authored
    /// (the project's render pipeline asset untouched). Medium renders the 3D world at no more than 1440 lines (the UI
    /// stays sharp at the screen's own resolution) with one shadow map over the whole view and edges smoothed twice. Low draws the world at three quarters of
    /// 1080 lines at most, with hard shadows that end at the far edge of the play view, one cascade and no HDR, for integrated graphics.
    /// Medium and Low change a runtime copy of the asset, never the asset on disk. The first launch picks the level
    /// from the machine (<see cref="Recommended"/>). Test runs keep High so screenshots stay comparable.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GraphicsQuality
    {
        public enum Level { Low = 0, Medium = 1, High = 2 }

        public const string Key = "video.graphics";
        public static readonly string[] Names = { "Low", "Medium", "High" };

        // The tunables of each level: the highest 3D render scale, the most 3D lines, cascades, shadow map, shadow
        // distance (m), soft shadows, HDR, edge samples. The play camera sees ground 16 to 45 m away, so one cascade fitted to
        // that beats two of which the nearer one covers nothing.
        struct Preset { public float Scale, MaxLines, ShadowDistance; public int Cascades, ShadowRes, Msaa; public bool Soft, Hdr; }

        static readonly Preset LowPreset = new Preset { Scale = 0.75f, MaxLines = 810f, Cascades = 1, ShadowRes = 2048, ShadowDistance = 44f, Msaa = 1, Soft = false, Hdr = false };
        static readonly Preset MediumPreset = new Preset { Scale = 1f, MaxLines = 1440f, Cascades = 1, ShadowRes = 2048, ShadowDistance = 50f, Msaa = 2, Soft = true, Hdr = true };

        static UniversalRenderPipelineAsset authored, copy;
        static Level applied = Level.High;
        /// <summary>The level in effect now (test runs: High, whatever this machine's own setting is).</summary>
        public static Level Applied { get { return applied; } }
        /// <summary>Whether the light models and terrain are drawn: the player's Graphics setting is Low.</summary>
        public static bool Low { get { return applied == Level.Low; } }
        static int appliedLines = -1;
        static bool hooked;
        static GameObject watcher;

        /// <summary>The name of the hidden object that re-applies the level on a window change (for tests).</summary>
        public const string WatcherName = "Graphics quality";
        static readonly System.Collections.Generic.List<Light> hardened = new System.Collections.Generic.List<Light>();

        public static Level Current
        {
            get
            {
                if (!PlayerPrefs.HasKey(Key)) return Recommended();
                return (Level)Mathf.Clamp(PlayerPrefs.GetInt(Key, (int)Level.High), 0, 2);
            }
        }

        /// <summary>
        /// The level for this machine at first launch: integrated or small-memory graphics, or few cores, get Low;
        /// mid-range Medium; a strong machine High. Never High on a weak one.
        /// </summary>
        public static Level Recommended()
        {
            int vram = SystemInfo.graphicsMemorySize, cores = SystemInfo.processorCount;
            string gpu = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();
            bool apple = gpu.Contains("apple");
            bool integrated = !apple && (gpu.Contains("intel") || gpu.Contains("uhd") || gpu.Contains("iris")
                || gpu.Contains("radeon(tm) graphics") || gpu.Contains("radeon graphics") || gpu.Contains("vega") || gpu.Contains("llvmpipe"));
            if (integrated || cores <= 4 || SystemInfo.systemMemorySize < 6000 || (!apple && vram > 0 && vram < 2000)) return Level.Low;
            if (cores < 8 || (!apple && vram < 4000)) return Level.Medium;
            return Level.High;
        }

        public static void Set(Level level)
        {
            PlayerPrefs.SetInt(Key, (int)level);
            Apply(level);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            if (UnderTest()) return;
            Apply(Current);
        }

        /// <summary>Puts a level into effect now (and again whenever the screen's height changes).</summary>
        public static void Apply(Level level)
        {
            if (authored == null)
            {
                authored = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
                if (authored == null) authored = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            }
            if (authored == null) return;
            if (!hooked)
            {
                hooked = true;
                SceneManager.sceneLoaded += OnSceneLoaded;
                // The editor keeps a pipeline set in Play mode: put the authored one back when Play stops.
                Application.quitting += EndPlay;
                // A watcher left by an earlier play (hidden objects outlive Play mode in the editor) is not doubled.
                foreach (var old in Resources.FindObjectsOfTypeAll<Watcher>()) if (old != null) Object.DestroyImmediate(old.gameObject);
                watcher = new GameObject(WatcherName) { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(watcher);
                watcher.AddComponent<Watcher>();
            }
            applied = level;
            appliedLines = Screen.height;
            SetCheapWear(level == Level.Low);
            if (level == Level.High && reach <= 0f && far <= 0f)
            {
                if (QualitySettings.renderPipeline != authored) QualitySettings.renderPipeline = authored;
                ApplyLights();
                return;
            }
            var p = level == Level.Low ? LowPreset : level == Level.Medium ? MediumPreset : new Preset
            {
                Scale = authored.renderScale, MaxLines = 1e9f, Cascades = authored.shadowCascadeCount, ShadowRes = authored.mainLightShadowmapResolution,
                ShadowDistance = authored.shadowDistance, Msaa = authored.msaaSampleCount, Hdr = authored.supportsHDR,
            };
            if (copy == null) { copy = Object.Instantiate(authored); copy.name = authored.name + " (runtime)"; copy.hideFlags = HideFlags.DontSave; }
            copy.renderScale = Mathf.Clamp(Mathf.Min(p.Scale, p.MaxLines / Mathf.Max(1, Screen.height)), 0.25f, 1f);
            copy.upscalingFilter = UpscalingFilterSelection.Auto;
            copy.shadowCascadeCount = Mathf.Min(p.Cascades, authored.shadowCascadeCount);
            copy.mainLightShadowmapResolution = Mathf.Min(p.ShadowRes, authored.mainLightShadowmapResolution);
            usual = Mathf.Min(p.ShadowDistance, authored.shadowDistance);
            copy.shadowDistance = reach > 0f ? reach : Mathf.Max(usual, far);
            copy.msaaSampleCount = Mathf.Min(p.Msaa, authored.msaaSampleCount);
            copy.supportsHDR = p.Hdr && authored.supportsHDR;
            if (QualitySettings.renderPipeline != copy) QualitySettings.renderPipeline = copy;
            ApplyLights();
        }

        static float reach, far, usual;

        /// <summary>The match camera's height: from high up the ground is further away than the usual shadows reach, so
        /// they reach as much further. From the home view down it is each level's own distance.</summary>
        public static void ShadowsFrom(float height)
        {
            float want = height <= 26f ? 0f : Mathf.Ceil(height * 50f / 24f / 4f) * 4f; // in steps, so they do not crawl
            if (want == far || (want <= 0f && copy == null)) return;
            far = want;
            // Once the runtime copy is in use it stays: to change the pipeline costs a hitch.
            if (copy != null && QualitySettings.renderPipeline == copy) { if (reach <= 0f) copy.shadowDistance = Mathf.Max(usual, far); }
            else if (hooked) Apply(applied);
        }

        /// <summary>For the title's staged scene, which looks further than a match: how far the shadows reach there (m); 0
        /// gives the level's own distance back. High then runs on the runtime copy, the asset stays as authored.</summary>
        public static void ReachShadows(float metres)
        {
            if (reach == metres) return;
            reach = metres;
            if (metres > 0f || hooked) Apply(applied);
        }

        // Weathered.shader's variant for Low: one noise sample a pixel, no worn edges, no uneven normals.
        static void SetCheapWear(bool on)
        {
            if (on == Shader.IsKeywordEnabled("_WEATHER_CHEAP")) return;
            if (on) Shader.EnableKeyword("_WEATHER_CHEAP"); else Shader.DisableKeyword("_WEATHER_CHEAP");
            if (ViewArt.Current != null) SurfaceLayers.Bind(); // the surface layers in this level's size
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { hardened.Clear(); ApplyLights(); }

        /// <summary>
        /// When Play stops (and for tests): the authored pipeline asset goes back in, Low's hardened lights go soft
        /// again, and the runtime copy and the watcher are destroyed, so nothing of this play is left in the editor.
        /// </summary>
        public static void EndPlay()
        {
            if (authored != null && QualitySettings.renderPipeline != authored) QualitySettings.renderPipeline = authored;
            foreach (var l in hardened) if (l != null) l.shadows = LightShadows.Soft;
            hardened.Clear();
            reach = far = 0f;
            applied = Level.High;
            SetCheapWear(false);
            if (copy != null) { Object.DestroyImmediate(copy); copy = null; }
            if (watcher != null) { Object.DestroyImmediate(watcher); watcher = null; }
            if (hooked)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                Application.quitting -= EndPlay;
                hooked = false;
            }
        }

        /// <summary>The render scale in effect (1 on High).</summary>
        public static float RenderScale
        {
            get { var a = QualitySettings.renderPipeline as UniversalRenderPipelineAsset; return a != null ? a.renderScale : 1f; }
        }

        // Low hardens the sun's soft shadows (a per-light setting, so it is done again in every scene); the other
        // levels give back what Low hardened and leave the scene's lights as authored.
        static void ApplyLights()
        {
            if (applied != Level.Low)
            {
                foreach (var l in hardened) if (l != null) l.shadows = LightShadows.Soft;
                hardened.Clear();
                return;
            }
            foreach (var l in Object.FindObjectsByType<Light>())
            {
                if (l.type != LightType.Directional || l.shadows != LightShadows.Soft) continue;
                l.shadows = LightShadows.Hard;
                hardened.Add(l);
            }
        }

        static bool UnderTest()
        {
            if (Application.isBatchMode) return true;
            foreach (var a in System.Environment.GetCommandLineArgs())
                if (a == "-runTests" || a == "-menuShots") return true;
            return !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("AOV_HUD_SHOTS"));
        }

        // Re-applies the render scale when the window changes size (a resolution or fullscreen change).
        sealed class Watcher : MonoBehaviour
        {
            void Update()
            {
                if (applied != Level.High && Screen.height != appliedLines) Apply(applied);
            }
        }
    }
}
