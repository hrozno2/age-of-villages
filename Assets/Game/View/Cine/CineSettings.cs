using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Cine
{
    /// <summary>
    /// The Cinematics setting: Full, Short (long shots dropped, the rest quicker) or Off (no scene plays by itself;
    /// a clicked alert still plays its short scene, since the player asked for it). Kept in PlayerPrefs.
    /// Scenes also never start by themselves in batch runs (tests, measurements) or with -noCine on the command line,
    /// unless a test turns them on with <see cref="ForceAuto"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CineSettings
    {
        public enum Mode { Full = 0, Short = 1, Off = 2 }

        public const string Key = "cine.mode";
        public static readonly string[] Names = { "Full", "Short", "Off" };

        /// <summary>Tests: true or false overrides whether scenes start by themselves; null decides as above.</summary>
        public static bool? ForceAuto;

        static int quietArg = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { ForceAuto = null; quietArg = -1; }

        public static Mode Current
        {
            get { return (Mode)Mathf.Clamp(PlayerPrefs.GetInt(Key, (int)Mode.Full), 0, 2); }
        }

        public static void Set(Mode m) { PlayerPrefs.SetInt(Key, (int)m); }

        /// <summary>Whether the intro, the duel and the end scenes start by themselves now.</summary>
        public static bool Auto
        {
            get
            {
                if (ForceAuto.HasValue) return ForceAuto.Value;
                if (Current == Mode.Off) return false;
                return !Quiet;
            }
        }

        static bool Quiet
        {
            get
            {
                if (quietArg < 0)
                {
                    quietArg = Application.isBatchMode ? 1 : 0;
                    foreach (var a in Environment.GetCommandLineArgs())
                        if (a == "-noCine" || a == "-perfLog") quietArg = 1;
                }
                return quietArg == 1;
            }
        }

        /// <summary>The settings row (Cinematics: Full / Short / Off), in the look of the other rows; added by the
        /// settings panel. The refresh list gets a re-read of the stored value, as the panel's own rows do.</summary>
        public static void AddRow(VisualElement rows, List<Action> refresh)
        {
            var row = new VisualElement { name = "settings-cine" };
            row.AddToClassList("settings__row");
            var key = new Label("Cinematics");
            key.AddToClassList("settings__key");
            row.Add(key);
            var gap = new VisualElement { pickingMode = PickingMode.Ignore };
            gap.AddToClassList("settings__gap");
            row.Add(gap);
            Button b = null;
            b = new Button(() => { Set((Mode)(((int)Current + 1) % 3)); b.text = Names[(int)Current]; }) { name = "settings-cine-toggle", text = Names[(int)Current], focusable = false };
            b.ClearClassList();
            b.AddToClassList("menu-button");
            b.AddToClassList("settings__switch");
            row.Add(b);
            // Before the Back row when there is one.
            int at = rows.childCount;
            for (int i = 0; i < rows.childCount; i++) if (rows[i].ClassListContains("menu-row--end")) { at = i; break; }
            rows.Insert(at, row);
            if (refresh != null) refresh.Add(() => { string v = Names[(int)Current]; if (b.text != v) b.text = v; });
        }
    }
}
