using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What finishing the campaign opens, kept on this machine like <see cref="RaceUnlocks"/>. "The Long Winter" is
    /// the bonus campaign played as the Elder Pact; winning "The Race for Kade" with any of its three endings unlocks
    /// it. The bonus campaign itself is a later lane: until then the flag is only shown.
    /// </summary>
    public static class CampaignUnlocks
    {
        public const string LongWinterKey = "unlock.campaign.longwinter";
        /// <summary>The race id the thawing of the ancient elves unlocks (RaceUnlocks.Key gives its PlayerPrefs key).</summary>
        public const string AncientElfRace = "ancient_elf";

        public static bool LongWinter { get { return PlayerPrefs.GetInt(LongWinterKey, 0) != 0; } }

        /// <summary>Unlocks the bonus campaign; true when it was locked until now.</summary>
        public static bool UnlockLongWinter()
        {
            if (LongWinter) return false;
            PlayerPrefs.SetInt(LongWinterKey, 1);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>Tests: locks it again.</summary>
        public static void ForgetLongWinter() { PlayerPrefs.DeleteKey(LongWinterKey); }
    }
}
