using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Races round: which peoples the campaign's story has woken. It wakes one
    /// when the player reads the discovery that names it; the unlock is kept on this machine for good and across
    /// campaigns. Every people can be played in a skirmish from the start (owner, 24 Dec); this is the story's own record.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class RaceUnlocks
    {
        public static string Key(string raceId) { return "unlock.race." + raceId; }

        public static bool Unlocked(string raceId) { return !string.IsNullOrEmpty(raceId) && (PlayerPrefs.GetInt(Key(raceId), 0) != 0 || (raceId == CampaignRaces.Hags && CampaignUnlocks.LongWinter)); } // the covens open with the bonus campaign

        /// <summary>Unlocks the race; true when it was locked until now.</summary>
        public static bool Unlock(string raceId)
        {
            if (string.IsNullOrEmpty(raceId) || Unlocked(raceId)) return false;
            PlayerPrefs.SetInt(Key(raceId), 1);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>Tests: locks the race again.</summary>
        public static void Forget(string raceId) { PlayerPrefs.DeleteKey(Key(raceId)); }

        public static RaceDef Find(GameDefs defs, string raceId)
        {
            if (defs == null || defs.races == null || defs.races.races == null) return null;
            foreach (var r in defs.races.races) if (r != null && r.id == raceId) return r;
            return null;
        }

        static GameDefs named; // read once: a list of saves asks for ten names

        /// <summary>The race's name for a line of text; the id when the data cannot be read.</summary>
        public static string Name(string raceId)
        {
            try { var r = Find(named ?? (named = DefsLoader.Load()), raceId); if (r != null) return r.name; } catch (System.Exception) { }
            return raceId;
        }
    }
}
