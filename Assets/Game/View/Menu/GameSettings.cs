using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The player's settings, kept in PlayerPrefs: master volume and mute (M, - and = in a match, see <see cref="MatchAudio"/>),
    /// window mode and resolution, graphics level (<see cref="GraphicsQuality"/>), and camera edge-scroll. Used by the main menu and the pause menu.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GameSettings
    {
        public const string FullscreenKey = "video.fullscreen", WidthKey = "video.width", HeightKey = "video.height";
        public const string EdgePanKey = "camera.edgePan", WasdKey = "camera.wasd";
        public const string TutorialOfferedKey = "tutorial.offered";
        /// <summary>Set when the tutorial's match was played to its end once.</summary>
        public const string TutorialDoneKey = "tutorial.done";
        public const string ForemanMergeKey = "foreman.merge", ForemanHelpersKey = "foreman.helpers";
        /// <summary>Comfortable; all the way up is loud.</summary>
        const float DefaultMaster = 0.5f;

        public static float Master
        {
            get { return Mathf.Clamp01(PlayerPrefs.GetFloat(MatchAudio.MasterKey, DefaultMaster)); }
        }

        public static bool Muted { get { return PlayerPrefs.GetInt(MatchAudio.MutedKey, 0) != 0; } }

        /// <summary>The sound goes on while another program is in front. Off unless switched on.</summary>
        public const string SoundAwayKey = "audio.away";
        public static bool SoundAway { get { return PlayerPrefs.GetInt(SoundAwayKey, 0) != 0; } }
        public static void SetSoundAway(bool on) { PlayerPrefs.SetInt(SoundAwayKey, on ? 1 : 0); }

        public static bool EdgePan { get { return PlayerPrefs.GetInt(EdgePanKey, 1) != 0; } }
        /// <summary>W, A, S and D move the view in every match; the dynamite, W otherwise, is on X then.</summary>
        public static bool Wasd { get { return PlayerPrefs.GetInt(WasdKey, 0) != 0; } }
        public static void SetWasd(bool on) { PlayerPrefs.SetInt(WasdKey, on ? 1 : 0); }

        /// <summary>Tips in the message log: the next step, hints, hero requests and chat (EventFeed.Advice). Off leaves
        /// warnings, what happened in the match and the guided first match's tips. On unless switched off.</summary>
        public const string TipsKey = "hud.tips";
        public static bool Tips { get { return PlayerPrefs.GetInt(TipsKey, 1) != 0; } }
        public static void SetTips(bool on) { PlayerPrefs.SetInt(TipsKey, on ? 1 : 0); }

        /// <summary>How large the match and the menus are drawn, texts and all (<see cref="GameFont.Apply"/> scales every
        /// panel by it). A test run starts at Normal, whatever this machine's player chose.</summary>
        public const string TextSizeKey = "hud.textSize";
        public static readonly string[] TextSizes = { "Normal", "Large", "Very large" };
        static readonly float[] TextScales = { 1f, 1.12f, 1.25f };
        static int textSize = -1; // not read yet
        public static int TextSize
        {
            get
            {
                if (textSize < 0) textSize = Application.isBatchMode ? 0 : Mathf.Clamp(PlayerPrefs.GetInt(TextSizeKey, 0), 0, TextScales.Length - 1);
                return textSize;
            }
        }
        public static float TextScale { get { return TextScales[TextSize]; } }
        public static void SetTextSize(int size)
        {
            textSize = Mathf.Clamp(size, 0, TextScales.Length - 1);
            PlayerPrefs.SetInt(TextSizeKey, textSize);
            GameFont.ApplyToAll();
        }

        /// <summary>The town foreman's two jobs (<see cref="Foreman"/>), each on unless switched off.</summary>
        public static bool ForemanMerges { get { return PlayerPrefs.GetInt(ForemanMergeKey, 1) != 0; } }
        public static bool ForemanHelpers { get { return PlayerPrefs.GetInt(ForemanHelpersKey, 1) != 0; } }
        public static void SetForemanMerges(bool on) { PlayerPrefs.SetInt(ForemanMergeKey, on ? 1 : 0); }
        public static void SetForemanHelpers(bool on) { PlayerPrefs.SetInt(ForemanHelpersKey, on ? 1 : 0); }

        /// <summary>As the window is now: the system's own keys and the mouse change it too. The editor has no window of the
        /// game's, so there the last choice is shown.</summary>
        public static bool Fullscreen { get { return Application.isEditor ? PlayerPrefs.GetInt(FullscreenKey, 1) != 0 : Screen.fullScreen; } }

        public static void SetMaster(float v)
        {
            PlayerPrefs.SetFloat(MatchAudio.MasterKey, Mathf.Clamp01(Mathf.Round(v * 10f) / 10f));
            ApplyVolume();
        }

        public static void SetMuted(bool m)
        {
            PlayerPrefs.SetInt(MatchAudio.MutedKey, m ? 1 : 0);
            ApplyVolume();
        }

        public static void SetEdgePan(bool on)
        {
            PlayerPrefs.SetInt(EdgePanKey, on ? 1 : 0);
            var cam = Object.FindAnyObjectByType<RtsCamera>();
            if (cam != null) cam.EdgePan = on;
        }

        /// <summary>The full screen at the display's own size, or a window that leaves room around it.</summary>
        public static void SetFullscreen(bool on) { SetWindow(GameWindow.Largest(on), on); }

        /// <summary>The next smaller (-1) or larger (1) size.</summary>
        public static void StepResolution(int step) { SetWindow(GameWindow.Next(Resolution, step, GameWindow.Largest(Fullscreen)), Fullscreen); }

        /// <summary>The size of the game's picture now; in the editor the last choice, as with <see cref="Fullscreen"/>.</summary>
        public static Vector2Int Resolution
        {
            get
            {
                if (!Application.isEditor) return new Vector2Int(Screen.width, Screen.height);
                return new Vector2Int(PlayerPrefs.GetInt(WidthKey, Screen.width), PlayerPrefs.GetInt(HeightKey, Screen.height));
            }
        }

        /// <summary>Puts every stored setting into effect (at launch). The window opens as it was closed, by itself.</summary>
        public static void ApplyAll()
        {
            ApplyVolume();
            if (!Application.isBatchMode) GraphicsQuality.Apply(GraphicsQuality.Current);
        }

        public static void ApplyVolume() { AudioListener.volume = Muted || (GameWindow.Away && !SoundAway) ? 0f : Master; }

        static void SetWindow(Vector2Int size, bool fullscreen)
        {
            PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(WidthKey, size.x);
            PlayerPrefs.SetInt(HeightKey, size.y);
            if (Application.isEditor || Application.isBatchMode) return;
            Screen.SetResolution(size.x, size.y, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
    }
}
