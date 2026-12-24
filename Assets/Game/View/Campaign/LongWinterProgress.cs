using System.Collections.Generic;
using System.Globalization;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The Long Winter as this player has it: which battles are won, on which difficulty it is played, and whether a
    /// match or a save is one of its battles. A battle opens when the one before it is won, so the won battles also say
    /// which gifts were earned. Kept with the lessons' progress; tests set <see cref="TrainingProgress.Prefix"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class LongWinterProgress
    {
        static LongWinter story;
        static CampaignDefs main;
        static bool read;

        /// <summary>The battle just fought or left, until the campaign screen shows it; null for none.</summary>
        public static string Last;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Last = null; }

        /// <summary>The five battles and their words, read once; null when the data cannot be read.</summary>
        public static LongWinter Story
        {
            get
            {
                if (read) return story;
                read = true;
                try
                {
                    main = CampaignDefs.Parse(Resources.Load<TextAsset>("campaign").text); // its difficulties are this campaign's too
                    story = LongWinter.Parse(Resources.Load<TextAsset>("long-winter").text);
                }
                catch (System.Exception e) { Debug.LogWarning("The Long Winter: " + e.Message); }
                return story;
            }
        }

        static string DifficultyKey { get { return TrainingProgress.Prefix + "longwinter.difficulty"; } }

        /// <summary>A difficulty id of campaign.json; kept, so that Easy is still Easy after a battle.</summary>
        public static string Difficulty
        {
            get { return PlayerPrefs.GetString(DifficultyKey, "normal"); }
            set { PlayerPrefs.SetString(DifficultyKey, value); PlayerPrefs.Save(); }
        }

        /// <summary>How many battles are won; the next one is the one with this number.</summary>
        public static int Won
        {
            get
            {
                int k = 0;
                if (Story != null) while (k < story.Battles.Count && TrainingProgress.Done(Key(story.Battles[k].Battle.Territory))) k++;
                return k;
            }
        }

        public static bool AllDone { get { return Story != null && Won == story.Battles.Count; } }

        static string Key(string id) { return "longwinter." + id; }

        /// <summary>Battle k as it is fought now.</summary>
        public static BattleSetup Setup(int k) { return Story.Setup(k, main.Difficulties[Mathf.Max(0, main.DifficultyIndex(Difficulty))]); }

        public static bool Is(BattleSetup b) { return b != null && Story != null && story.IndexOf(b.TerritoryId) >= 0; }

        /// <summary>A battle has ended: a win is kept at once, a loss costs nothing.</summary>
        public static void Record(BattleSetup b, bool won)
        {
            if (!won) return;
            TrainingProgress.SetDone(Key(b.TerritoryId));
            PlayerPrefs.Save();
        }

        /// <summary>The battle this save is of, with the goal and the clock it was started with; null for any other save.</summary>
        public static BattleSetup Of(SaveFile save)
        {
            if (Story == null || save == null || save.Mission == null || save.Extra(CampaignBattle.SaveKey) != save.Seed.ToString(CultureInfo.InvariantCulture)) return null;
            int k = story.Battles.FindIndex(b => b.Seed == save.Seed && b.Layout == save.Layout.ToString());
            if (k < 0) return null;
            var setup = Setup(k);
            setup.Mission = BattleMission.Parse(save.Mission);
            return setup;
        }

        /// <summary>The newest save of this battle that can be gone on with, or null.</summary>
        public static string SaveOf(string id)
        {
            string best = null;
            foreach (var slot in SaveSlots.Existing())
            {
                var save = SaveSlots.Read(slot, out _);
                var b = Of(save);
                if (b == null || b.TerritoryId != id || save.Winner != Winner.None) continue;
                if (best == null || System.IO.File.GetLastWriteTimeUtc(SaveSlots.PathOf(slot)) > System.IO.File.GetLastWriteTimeUtc(SaveSlots.PathOf(best))) best = slot;
            }
            return best;
        }

        /// <summary>The goals and twists beside the main campaign's, so that a battle is told in words the same way.</summary>
        public static void AddWords(Dictionary<string, CampaignBattleText> battles)
        {
            if (Story == null) return;
            foreach (var b in story.Battles) battles[b.Battle.Territory] = new CampaignBattleText { Goal = b.Goal, Twist = b.Twist };
        }
    }
}
