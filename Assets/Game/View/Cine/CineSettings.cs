using System;
using UnityEngine;

namespace AgeOfVillages.View.Cine
{
    /// <summary>
    /// The Cinematics setting: Full, Short (long shots dropped, the rest quicker) or Off (the opening scene does not
    /// play by itself). Only the opening scene ever starts by itself: every other scene is offered as a Watch card
    /// the player may click or ignore, and Offer replays (On / Off) says whether those cards come up at all (the end
    /// screen's Watch the showdown button is always there). Kept in PlayerPrefs.
    /// The opening scene also never starts by itself in batch runs (tests, measurements) or with -noCine on the
    /// command line, unless a test turns it on with <see cref="ForceAuto"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CineSettings
    {
        public enum Mode { Full = 0, Short = 1, Off = 2 }

        public const string Key = "cine.mode";
        public const string OffersKey = "cine.offers";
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

        /// <summary>Whether Watch cards come up for the match's big moments (on unless the player turned it off).</summary>
        public static bool OfferReplays
        {
            get { return PlayerPrefs.GetInt(OffersKey, 1) != 0; }
        }

        public static void SetOfferReplays(bool on) { PlayerPrefs.SetInt(OffersKey, on ? 1 : 0); }

        /// <summary>Whether the opening scene starts by itself now.</summary>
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
    }
}
