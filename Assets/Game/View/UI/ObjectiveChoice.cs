using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Objectives lane: loads Resources/objectives.json into <see cref="ObjectiveDefs.Shipped"/> and says which objective
    /// a new match names. The setting is off unless the player (or a menu) picks one: an objective id, "random" (rolled
    /// from the match seed) or "events" (random events only). The tutorial never has one.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ObjectiveChoice
    {
        public const string ResourceName = "objectives", PrefKey = "objective", Off = "off";

        /// <summary>Tests: wins over the saved setting while set.</summary>
        public static string Override;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Override = null; }

        // Loaded before any scene, so a save restored before the HUD exists still finds its objective's defs.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void LoadEarly() { Ensure(); }

        /// <summary>The saved choice: "off", "random", "events" or an objective id.</summary>
        public static string Setting
        {
            get { return PlayerPrefs.GetString(PrefKey, Off); }
            set { PlayerPrefs.SetString(PrefKey, string.IsNullOrEmpty(value) ? Off : value); }
        }

        /// <summary>Loads the defs once (a broken file leaves objectives off and says why in the log).</summary>
        public static ObjectiveDefs Ensure()
        {
            if (ObjectiveDefs.Shipped != null) return ObjectiveDefs.Shipped;
            var asset = Resources.Load<TextAsset>(ResourceName);
            if (asset == null) return null;
            var defs = JsonUtility.FromJson<ObjectiveDefs>(asset.text);
            var errors = defs.Validate();
            if (errors.Count > 0) { Debug.LogWarning("objectives.json: " + string.Join("; ", errors)); return null; }
            ObjectiveDefs.Shipped = defs;
            return defs;
        }

        /// <summary>What a new match's setup names (null: none).</summary>
        public static string ForNewMatch()
        {
            Ensure();
            if (MatchLaunch.Tutorial) return null;
            string v = Override ?? Setting;
            return string.IsNullOrEmpty(v) || v == Off ? null : v;
        }
    }
}
