using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace AgeOfVillages.View.Updates
{
    /// <summary>
    /// The game's side of updating itself (see <see cref="UpdateFlow"/>): whether this copy does so at all, when it
    /// looks, the player's switch, and installing on "Restart to update" or when the game closes. Only a numbered release
    /// made by Tools/build-release.sh looks: never the editor, batch mode, a development build or a measuring run.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Updater
    {
        public const string AutoKey = "update.auto";
        const float LookAgainSeconds = 3600f;

        static UpdateFlow flow;
        static CancellationTokenSource stop;
        static Task<bool> restarting;
        static Task last = Task.CompletedTask;
        static bool started, quitting;
        static float lookedAt;

        /// <summary>Tests and screenshots: a status to show instead of the real one.</summary>
        public static UpdateStatus Shown;

        /// <summary>"Update by itself" in Settings, on by default. Off: the menu only tells that a newer version exists.</summary>
        public static bool Auto { get { return PlayerPrefs.GetInt(AutoKey, 1) != 0; } }

        public static void SetAuto(bool on)
        {
            PlayerPrefs.SetInt(AutoKey, on ? 1 : 0);
            if (flow != null && restarting == null) Look();
        }

        public static UpdateStatus Status
        {
            get { return Shown ?? (flow != null ? flow.Status : new UpdateStatus { Version = Application.version }); }
        }

        /// <summary>The main menu is on screen: looks for an update the first time, and again after an hour of play.</summary>
        public static void MenuOpened()
        {
            if (!started)
            {
                started = true;
                flow = Make();
                if (flow == null) return;
                Application.quitting += OnQuit;
                Look();
            }
            else if (flow != null && restarting == null && last.IsCompleted && flow.Status.Step == UpdateStep.Quiet
                && Time.realtimeSinceStartup - lookedAt > LookAgainSeconds) Look();
        }

        static UpdateFlow Make()
        {
            if (Application.isEditor || Application.isBatchMode || Debug.isDebugBuild) return null;
            GameSystem system;
            switch (Application.platform)
            {
                case RuntimePlatform.OSXPlayer: system = GameSystem.Mac; break;
                case RuntimePlatform.WindowsPlayer: system = GameSystem.Windows; break;
                case RuntimePlatform.LinuxPlayer: system = GameSystem.Linux; break;
                default: return null;
            }
            if (!GameVersion.TryParse(Application.version, out var version)) return null;
            foreach (var a in Environment.GetCommandLineArgs()) if (a == "-noUpdate" || a == "-perfLog" || a == "-menuShots") return null;
            try
            {
                string game = GameFolder.Of(Application.dataPath, system);
                // Not from Tools/build-release.sh with a number: somebody's own build, which is left alone.
                string stamp = System.IO.Path.Combine(GameFolder.Streaming(game, system), GameFolder.StampName);
                if (!System.IO.File.Exists(stamp)) return null;
                // In the player's own folder, not the shared temporary one, where another user could put files first.
                string work = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.persistentDataPath, "updates"));
                return new UpdateFlow(version, system, game, work) { Read = JsonUtility.FromJson<ReleaseInfo>, Log = t => Debug.Log("Updater: " + t) };
            }
            catch (Exception e) { Debug.LogWarning("Updater: " + e.Message); return null; }
        }

        static void Look()
        {
            stop?.Cancel();
            stop = new CancellationTokenSource();
            lookedAt = Time.realtimeSinceStartup;
            var token = stop.Token;
            bool take = Auto;
            var f = flow;
            // After the round before it has let go of its files.
            last = last.ContinueWith(_ => f.Run(take, token), TaskScheduler.Default).Unwrap();
        }

        /// <summary>The line's button: restarts into the update, or opens the release page in the browser.</summary>
        public static void Press()
        {
            var s = Status;
            if (s.Step == UpdateStep.Ready) { if (flow != null && restarting == null && LanGame.State == LanGame.Phase.None) restarting = Task.Run(flow.PrepareRestart); }
            else if (s.Action != null) Application.OpenURL(ReleaseFeed.Page);
        }

        /// <summary>From the menu, every moment: closes the game once the helper waits for that.</summary>
        public static void Tick()
        {
            if (restarting == null || !restarting.IsCompleted || quitting) return;
            if (restarting.Status == TaskStatus.RanToCompletion && restarting.Result) { quitting = true; MatchLaunch.Quit(); }
            else restarting = null;
        }

        static void OnQuit()
        {
            stop?.Cancel();
            if (restarting != null || !Auto) return; // the helper is already waiting, or the player said no
            try { flow.Install(false, out _); }
            catch (Exception e) { Debug.LogWarning("Updater: " + e.Message); }
        }
    }
}
