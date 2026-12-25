using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Holds the game to the display's refresh rate (never less than 60). With neither vsync nor a frame cap set, the player draws as many
    /// frames as the GPU can make, which on a laptop means full GPU load and fans for a game that needs 60.
    /// The title screen, menus and a paused match hold 60 on a faster display (nothing moves fast there).
    /// Test runs are left uncapped so frame-counting tests stay fast.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class FramePacing
    {
        public const int Cap = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            if (Application.isBatchMode || UnderTest()) return;
            Set(false);
            var go = new GameObject("Frame pacing") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Pacer>();
        }

        static int shownVsync = -1, shownTarget = -1;

        /// <summary>A measuring run in the background (<see cref="PerfLog"/>): never wait for the display, which shows a
        /// covered window no frames, so that the game would stand still. The same while another program is in front, or
        /// friends would wait for this machine.</summary>
        internal static bool Unseen;

        /// <summary>
        /// Relaxed (the title screen and menus, a paused match) holds 60 on a faster display; otherwise the display's
        /// own rate. Never under 60.
        /// </summary>
        static void Set(bool relaxed)
        {
            int hz = Mathf.Max(1, (int)System.Math.Round(Screen.currentResolution.refreshRateRatio.value));
            // The editor's Game view ignores vsync unless its own VSync box is ticked, and a frame cap is ignored
            // while vsync is on: so in the editor the cap alone is used.
            // Relaxed on a faster display: vsync off and a plain 60 cap. Waiting for every second refresh (vSyncCount 2)
            // fell to 20 to 30 fps on a 120 Hz Mac when a paused frame ran a little long (20 Dec 2026, perf runs).
            int vsync = Application.isEditor || Unseen || GameWindow.Away ? 0 : relaxed && hz >= 2 * Cap ? 0 : 1;
            // Never capped below the display while playing: 60 is the floor the game must hold, not its ceiling.
            int target = relaxed ? Cap : Mathf.Max(Cap, hz);
            if (vsync == shownVsync && target == shownTarget && QualitySettings.vSyncCount == vsync && Application.targetFrameRate == target) return;
            QualitySettings.vSyncCount = vsync;
            Application.targetFrameRate = target;
            shownVsync = vsync; shownTarget = target;
        }

        // Watches whether a match is running (and puts the pacing back if a quality change reset vsync).
        sealed class Pacer : MonoBehaviour
        {
            MatchRunner runner;
            bool look = true;

            void OnEnable() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += Loaded; }
            void OnDisable() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Loaded; }
            void Loaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) { look = true; }

            void Update()
            {
                if (look || (runner == null && Time.frameCount % 30 == 0)) { look = false; runner = FindAnyObjectByType<MatchRunner>(); }
                bool playing = runner != null && runner.Match != null && (!runner.Paused || runner.IsLoading || (Cine.CineDirector.Current != null && Cine.CineDirector.Current.Playing));
                Set(!playing);
            }
        }

        static bool UnderTest()
        {
            foreach (var a in System.Environment.GetCommandLineArgs())
                if (a == "-runTests" || a == "-menuShots") return true;
            return !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("AOV_HUD_SHOTS"));
        }
    }
}
