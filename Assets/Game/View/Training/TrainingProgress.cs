using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Which lessons are done, kept in its own preferences: nothing here reads or writes a save, a campaign or a setting.
    /// Tests set <see cref="Prefix"/> to a name of their own, so the player's progress is never touched.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class TrainingProgress
    {
        public const string DefaultPrefix = "training.";
        public static string Prefix = DefaultPrefix;

        public static bool Done(string lesson) { return PlayerPrefs.GetInt(Prefix + "done." + lesson, 0) == 1; }

        public static void SetDone(string lesson) { PlayerPrefs.SetInt(Prefix + "done." + lesson, 1); }
    }
}
