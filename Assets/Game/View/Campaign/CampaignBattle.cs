using System.Globalization;
using System.IO;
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
        /// <summary>The training chapter whose battle it is, until the campaign screen opens on it again; null in a campaign.
        /// A chapter is never written down, so neither is its battle.</summary>
        public static CampaignLesson Lesson { get; private set; }
        /// <summary>The result of the last fought battle, until the campaign screen takes it.</summary>
        public static BattleResult Result { get; private set; }
        /// <summary>Its battle seed, so a result is never applied to another battle.</summary>
        public static int ResultSeed { get; private set; }
        /// <summary>True when the main menu should open on the campaign (coming back from a battle).</summary>
        public static bool ReturnToCampaign;

        /// <summary>
        /// The final battle's hook. Set by <see cref="FinalBattle"/>. When null, the final battle (a <see cref="BattleSetup"/> with Final set) is fought
        /// like any other, on the Spire's own layout with the hags' city bonus on the defender's side and every nation
        /// under the Banner's bonus on the player's. The lane that builds the five-seat map (four allied towns against
        /// the hags' city) sets this to launch that match instead; it gets the setup (Joined and JoinedSworn name the
        /// nations that march and how they came) and must end by calling <see cref="Finish"/> like any battle. Set it at
        /// BeforeSceneLoad; it is not cleared when play mode restarts.
        /// </summary>
        public static System.Action<BattleSetup> FinalBattleLauncher;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Fighting = null; Lesson = null; Result = null; ResultSeed = 0; ReturnToCampaign = false; StartedOver = false; }

        /// <summary>Any match that is not a campaign battle clears the hand-off.</summary>
        public static void Clear() { Fighting = null; Lesson = null; StartedOver = false; }

        /// <summary>Loads the match scene for this battle, of the saved campaign or of a training chapter.</summary>
        public static void Start(BattleSetup b, CampaignLesson lesson = null)
        {
            if (b == null) return;
            if (b.Final && FinalBattleLauncher != null)
            {
                Forget();
                SkirmishSetup.Last = null;
                Fighting = b;
                FinalBattleLauncher(b);
                Fighting = b; // a launcher starts the match by MatchLaunch.StartNew, which clears it
                return;
            }
            b.TryLayout(out var layout);
            if (lesson == null) Forget(); else Result = null; // the campaign's own result stays on disk for it
            MatchLaunch.StartNew(layout, b.Seed, lesson != null);
            SkirmishSetup.Last = null;
            Fighting = b;
            Lesson = lesson;
        }

        /// <summary>The chapter to go on with after its battle, once; null after a campaign's.</summary>
        public static CampaignLesson TakeLesson() { var l = Lesson; Lesson = null; return l; }

        /// <summary>The save extra that marks a match as a campaign battle: the battle's seed.</summary>
        public const string SaveKey = "campaignBattle";
        const string ResultFile = "campaign-result.sav";
        static string ResultPath { get { return Path.Combine(SaveSlots.Root, ResultFile); } }

        /// <summary>
        /// The match calls this the moment it ends, so the result is on disk before any button is pressed: quitting
        /// from the end screen no longer loses it. The campaign screen takes it when the campaign is next opened.
        /// </summary>
        public static void Record(Winner winner, int humanPlayer, int matchSeed)
        {
            // A save loaded over the battle is another match: its winner is not the battle's.
            if (Fighting == null || Fighting.Seed != matchSeed || winner == Winner.None) return;
            Result = BattleResult.From(winner, humanPlayer, Fighting.PlayerAttacks);
            ResultSeed = Fighting.Seed;
            if (Lesson != null) return;
            try { File.WriteAllText(ResultPath, ResultSeed.ToString(CultureInfo.InvariantCulture) + (Result.PlayerWon ? " won" : " lost")); }
            catch (System.Exception e) { Debug.LogWarning("The battle's result could not be written: " + e.Message); }
        }

        static void Forget()
        {
            Result = null;
            try { if (File.Exists(ResultPath)) File.Delete(ResultPath); }
            catch (System.Exception e) { Debug.LogWarning("The battle's old result could not be removed: " + e.Message); }
        }

        /// <summary>
        /// A save has been loaded: when it is the battle the saved campaign still waits for, the match is that battle
        /// again (its end screen goes back to the campaign); any other save is an ordinary match.
        /// </summary>
        public static void Resume(SaveFile save)
        {
            Fighting = Pending(save);
            if (Fighting == null) return;
            if (save.Winner == Winner.None) Forget(); // it is being fought again from here
            else Record(save.Winner, save.HumanPlayer, save.Seed);
        }

        /// <summary>Whether the battle on screen was started over from a save of the old rules (its first line says so).</summary>
        public static bool StartedOver { get; private set; }

        /// <summary>An unfinished battle saved under the old rules: the campaign's waiting battle starts from the beginning.
        /// False when the campaign does not wait for it.</summary>
        public static bool StartOver(SaveFile save)
        {
            var b = save.Winner == Winner.None ? Pending(save) : null;
            if (b == null) return false;
            Start(b);
            StartedOver = true;
            return true;
        }

        // The battle the saved campaign waits for, when this save is of it; else null.
        static BattleSetup Pending(SaveFile save)
        {
            string mark = save != null ? save.Extra(SaveKey) : null;
            if (!int.TryParse(mark, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed) || seed != save.Seed) return null;
            var asset = Resources.Load<TextAsset>("campaign");
            CampaignGame game = null;
            try { game = asset != null ? CampaignSaveSystem.Load(CampaignDefs.Parse(asset.text), out _) : null; }
            catch (System.Exception e) { Debug.LogWarning("Campaign data: " + e.Message); }
            var pending = game != null ? game.State.Pending : null;
            return pending != null && pending.Seed == seed ? pending : null; // settled since, or another campaign
        }

        /// <summary>The match's end screen calls this: records who won and opens the campaign again.</summary>
        public static void Finish(Winner winner, int humanPlayer, int matchSeed)
        {
            Record(winner, humanPlayer, matchSeed);
            Fighting = null;
            ReturnToCampaign = true;
            MatchLaunch.ToMenu();
        }

        /// <summary>Leaving a battle unfinished: it stays pending in the campaign.</summary>
        public static void Abandon()
        {
            ReturnToCampaign = true;
            MatchLaunch.ToMenu(); // its autosave is marked as this battle, so this comes before letting go of it
            Fighting = null;
        }

        /// <summary>Takes the stored result if it belongs to this battle; null otherwise.</summary>
        public static BattleResult Take(BattleSetup pending)
        {
            var r = Result;
            int seed = ResultSeed;
            Result = null;
            if (pending == null) return null;
            if (r == null) r = Recorded(out seed);
            if (r == null || pending.Seed != seed) return null;
            return r;
        }

        // The result left on disk by a game that was closed on the end screen; null without one.
        static BattleResult Recorded(out int seed)
        {
            seed = 0;
            try
            {
                if (!File.Exists(ResultPath)) return null;
                var parts = File.ReadAllText(ResultPath).Trim().Split(' ');
                if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out seed)) return null;
                return new BattleResult { PlayerWon = parts[1] == "won" };
            }
            catch (System.Exception e) { Debug.LogWarning("The battle's result could not be read: " + e.Message); return null; }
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
