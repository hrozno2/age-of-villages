using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The player's settings, kept in PlayerPrefs: master volume and mute (the same keys <see cref="MatchAudio"/> reads),
    /// window mode and resolution, quality level, graphics level (<see cref="GraphicsQuality"/>), and camera edge-scroll. Used by the main menu and the pause menu.
    /// </summary>
    public static class GameSettings
    {
        public const string FullscreenKey = "video.fullscreen", WidthKey = "video.width", HeightKey = "video.height";
        public const string QualityKey = "video.quality", EdgePanKey = "camera.edgePan", WasdKey = "camera.wasd";
        public const string TutorialOfferedKey = "tutorial.offered";
        public const string ForemanMergeKey = "foreman.merge", ForemanHelpersKey = "foreman.helpers";
        const float DefaultMaster = 0.8f;

        public static float Master
        {
            get { return Mathf.Clamp01(PlayerPrefs.GetFloat(MatchAudio.MasterKey, DefaultMaster)); }
        }

        public static bool Muted { get { return PlayerPrefs.GetInt(MatchAudio.MutedKey, 0) != 0; } }

        public static bool EdgePan { get { return PlayerPrefs.GetInt(EdgePanKey, 1) != 0; } }
        /// <summary>W, A, S and D move the view in every match; the dynamite, W otherwise, is on X then.</summary>
        public static bool Wasd { get { return PlayerPrefs.GetInt(WasdKey, 0) != 0; } }
        public static void SetWasd(bool on) { PlayerPrefs.SetInt(WasdKey, on ? 1 : 0); }

        /// <summary>Tips in the message log: the next step, hints, hero requests and chat (EventFeed.Advice). Off leaves
        /// warnings, what happened in the match and the guided first match's tips. On unless switched off.</summary>
        public const string TipsKey = "hud.tips";
        public static bool Tips { get { return PlayerPrefs.GetInt(TipsKey, 1) != 0; } }
        public static void SetTips(bool on) { PlayerPrefs.SetInt(TipsKey, on ? 1 : 0); }

        /// <summary>The town foreman's two jobs (<see cref="Foreman"/>), each on unless switched off.</summary>
        public static bool ForemanMerges { get { return PlayerPrefs.GetInt(ForemanMergeKey, 1) != 0; } }
        public static bool ForemanHelpers { get { return PlayerPrefs.GetInt(ForemanHelpersKey, 1) != 0; } }
        public static void SetForemanMerges(bool on) { PlayerPrefs.SetInt(ForemanMergeKey, on ? 1 : 0); }
        public static void SetForemanHelpers(bool on) { PlayerPrefs.SetInt(ForemanHelpersKey, on ? 1 : 0); }

        public static bool Fullscreen { get { return PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0; } }

        public static int Quality
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel()), 0, Mathf.Max(0, QualitySettings.names.Length - 1)); }
        }

        public static void SetMaster(float v)
        {
            v = Mathf.Clamp01(Mathf.Round(v * 10f) / 10f);
            var audio = Object.FindAnyObjectByType<MatchAudio>();
            if (audio != null) audio.SetMaster(v); else PlayerPrefs.SetFloat(MatchAudio.MasterKey, v);
            ApplyVolume();
        }

        public static void SetMuted(bool m)
        {
            var audio = Object.FindAnyObjectByType<MatchAudio>();
            if (audio != null) audio.SetMuted(m); else PlayerPrefs.SetInt(MatchAudio.MutedKey, m ? 1 : 0);
            ApplyVolume();
        }

        public static void SetEdgePan(bool on)
        {
            PlayerPrefs.SetInt(EdgePanKey, on ? 1 : 0);
            var cam = Object.FindAnyObjectByType<RtsCamera>();
            if (cam != null) cam.EdgePan = on;
        }

        public static void SetQuality(int level)
        {
            level = Mathf.Clamp(level, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            PlayerPrefs.SetInt(QualityKey, level);
            QualitySettings.SetQualityLevel(level, true);
        }

        public static void SetFullscreen(bool on)
        {
            PlayerPrefs.SetInt(FullscreenKey, on ? 1 : 0);
            ApplyWindow();
        }

        public static void SetResolution(int width, int height)
        {
            PlayerPrefs.SetInt(WidthKey, width);
            PlayerPrefs.SetInt(HeightKey, height);
            ApplyWindow();
        }

        /// <summary>The stored resolution, or the current one.</summary>
        public static Vector2Int Resolution
        {
            get { return new Vector2Int(PlayerPrefs.GetInt(WidthKey, Screen.width), PlayerPrefs.GetInt(HeightKey, Screen.height)); }
        }

        /// <summary>Puts every stored setting into effect (at launch; the window is left alone in the editor and batch mode).</summary>
        public static void ApplyAll()
        {
            ApplyVolume();
            if (PlayerPrefs.HasKey(QualityKey)) QualitySettings.SetQualityLevel(Quality, true);
            if (PlayerPrefs.HasKey(FullscreenKey) || PlayerPrefs.HasKey(WidthKey)) ApplyWindow();
            if (!Application.isBatchMode) GraphicsQuality.Apply(GraphicsQuality.Current);
        }

        public static void ApplyVolume() { AudioListener.volume = Muted ? 0f : Master; }

        static void ApplyWindow()
        {
            if (Application.isEditor || Application.isBatchMode) return;
            var r = Resolution;
            Screen.SetResolution(Mathf.Max(640, r.x), Mathf.Max(480, r.y), Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
    }
}
