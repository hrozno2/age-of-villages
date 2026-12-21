using System.Collections.Generic;
using AgeOfVillages.Sim;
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

        /// <summary>The missions that exist (a slot kept for a later one is left out), in order.</summary>
        public static List<MissionDef> Missions(GameDefs d)
        {
            var list = new List<MissionDef>();
            if (d != null && d.training != null && d.training.missions != null)
                foreach (var m in d.training.missions) if (!m.slot && !m.hidden) list.Add(m);
            return list;
        }

        /// <summary>The mission after this one, or null after the last.</summary>
        public static MissionDef Next(GameDefs d, string mission)
        {
            var list = Missions(d);
            for (int i = 0; i < list.Count - 1; i++)
                if (list[i].id == mission)
                {
                    for (int j = i + 1; j < list.Count; j++) if (!list[j].soon) return list[j];
                    return null;
                }
            return null;
        }

        /// <summary>The first mission not done yet, or null when all are.</summary>
        public static MissionDef FirstOpen(GameDefs d)
        {
            foreach (var m in Missions(d)) if (!m.soon && !Done(m.id)) return m;
            return null;
        }
    }
}
