using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Objectives lane: loads Resources/objectives.json into <see cref="ObjectiveDefs.Shipped"/> and says which objective
    /// a new match names. A skirmish has big fights ("fights") unless its setup screen says Off; a match started any other
    /// way (a campaign battle, the tutorial, a scene opened by itself) has none.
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

        /// <summary>The skirmish setup's saved choice: "fights" (the start) or "off".</summary>
        public static string Setting
        {
            get { return PlayerPrefs.GetString(PrefKey, ObjectiveSystem.Fights); }
            set { PlayerPrefs.SetString(PrefKey, value == Off ? Off : ObjectiveSystem.Fights); }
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
            string v = Override ?? (SkirmishSetup.Last != null ? SkirmishSetup.Last.BigFights ? ObjectiveSystem.Fights : Off : Off);
            return string.IsNullOrEmpty(v) || v == Off ? null : v;
        }

        /// <summary>Whether a new match has team calls from the first minute: every skirmish, with or without big fights.</summary>
        public static bool OpenCalls() { return !MatchLaunch.Tutorial && SkirmishSetup.Last != null; }
    }
}
