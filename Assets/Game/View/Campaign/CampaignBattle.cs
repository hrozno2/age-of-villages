using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The hand-off between the campaign map and a battle fought as a real match ("Fight it"). The campaign screen
    /// sets <see cref="Fighting"/> and loads the match; the match is made with the battle's map, seed, weather,
    /// factions and bonuses; its end screen reports the winner here and goes back, and the campaign screen applies it.
    /// The campaign itself waits in its save file meanwhile, with the battle pending.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CampaignBattle
    {
        /// <summary>The battle the running match is, or null for any other match.</summary>
        public static BattleSetup Fighting { get; private set; }
        /// <summary>The result of the last fought battle, until the campaign screen takes it.</summary>
        public static BattleResult Result { get; private set; }
        /// <summary>Its battle seed, so a result is never applied to another battle.</summary>
        public static int ResultSeed { get; private set; }
        /// <summary>True when the main menu should open on the campaign (coming back from a battle).</summary>
        public static bool ReturnToCampaign;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Fighting = null; Result = null; ResultSeed = 0; ReturnToCampaign = false; }

        /// <summary>Any match that is not a campaign battle clears the hand-off.</summary>
        public static void Clear() { Fighting = null; }

        /// <summary>Loads the match scene for this battle.</summary>
        public static void Start(BattleSetup b)
        {
            if (b == null) return;
            b.TryLayout(out var layout);
            Result = null;
            MatchLaunch.StartNew(layout, b.Seed);
            SkirmishSetup.Last = null;
            Fighting = b;
        }

        /// <summary>The match's end screen calls this: records who won and opens the campaign again.</summary>
        public static void Finish(Winner winner, int humanPlayer, int matchSeed)
        {
            // A save loaded over the battle is another match: its winner is not the battle's.
            if (Fighting != null && Fighting.Seed == matchSeed && winner != Winner.None)
            {
                Result = BattleResult.From(winner, humanPlayer);
                ResultSeed = Fighting.Seed;
            }
            Fighting = null;
            ReturnToCampaign = true;
            MatchLaunch.ToMenu();
        }

        /// <summary>Leaving a battle unfinished: it stays pending in the campaign.</summary>
        public static void Abandon()
        {
            Fighting = null;
            ReturnToCampaign = true;
            MatchLaunch.ToMenu();
        }

        /// <summary>Takes the stored result if it belongs to this battle; null otherwise.</summary>
        public static BattleResult Take(BattleSetup pending)
        {
            var r = Result;
            int seed = ResultSeed;
            Result = null;
            if (r == null || pending == null || pending.Seed != seed) return null;
            return r;
        }

        /// <summary>The factions of the battle's match by player (the human is humanPlayer); null without a battle.</summary>
        public static string[] Factions(GameDefs defs, int humanPlayer)
        {
            var b = Fighting;
            if (b == null) return null;
            var r = new string[2];
            int me = humanPlayer == 1 ? 1 : 0;
            r[me] = Known(defs, b.PlayerFaction);
            r[1 - me] = Known(defs, b.EnemyFaction);
            return r[0] == null && r[1] == null ? null : r;
        }

        static string Known(GameDefs defs, string id)
        {
            if (string.IsNullOrEmpty(id) || defs == null || defs.factions == null || defs.factions.factions == null) return null;
            foreach (var f in defs.factions.factions) if (f.id == id) return id;
            return null;
        }
    }
}
