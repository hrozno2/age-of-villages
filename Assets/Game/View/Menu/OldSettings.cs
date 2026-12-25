using System;
using System.Collections.Generic;
using AgeOfVillages.View.Updates;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The first start after an update from 0.4.0 copies the player's settings (sound, faction, flag, unlocks) from
    /// where that version kept them on a Mac and on Linux (<see cref="OldNames"/>), before anything asks for them.
    /// </summary>
    public static class OldSettings
    {
        public const string CopiedKey = "settings.copied";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void OnStart()
        {
            bool mac = Application.platform == RuntimePlatform.OSXPlayer;
            if (!mac && Application.platform != RuntimePlatform.LinuxPlayer) return;
            try { if (!PlayerPrefs.HasKey(CopiedKey)) Copy(OldNames.Settings(OldNames.SettingsText(mac ? GameSystem.Mac : GameSystem.Linux, SaveSlots.Root))); }
            catch (Exception e) { Debug.LogWarning("The settings of the version before could not be read (the next start tries again): " + e.Message); }
        }

        /// <summary>Once, and only what is not set here yet: anything that is, the player chose later.</summary>
        public static void Copy(Dictionary<string, object> old)
        {
            foreach (var one in old)
            {
                if (PlayerPrefs.HasKey(one.Key)) continue;
                if (one.Value is int whole) PlayerPrefs.SetInt(one.Key, whole);
                else if (one.Value is float part) PlayerPrefs.SetFloat(one.Key, part);
                else PlayerPrefs.SetString(one.Key, (string)one.Value);
            }
            PlayerPrefs.SetInt(CopiedKey, 1);
            PlayerPrefs.Save();
        }
    }
}
