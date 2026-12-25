using System;
using System.IO;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AgeOfVillages.View
{
    /// <summary>What a save slot holds, for the menu's lists: whether it exists, whether it can be read, and one line.</summary>
    public struct SlotInfo
    {
        public string Slot;
        public bool Exists, Loads;
        public string Text;
        public DateTime WrittenUtc;
    }

    /// <summary>
    /// Moves the player between the main menu and the match: the menu sets what the match scene should start (a new
    /// match on a map and seed, a save to load, the tutorial) and loads the Match scene; the match's pause menu goes back.
    /// A Match scene opened directly (tests, the editor) plays its default match as before.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class MatchLaunch
    {
        public const string MenuScene = "MainMenu", MatchSceneName = "Match";

        /// <summary>Set by the menu, read once by the match scene's runner.</summary>
        public static string PendingLoad;

        // Set when the menu asks for a load, until the match's loading card has seen it.
        static bool loadAsked;

        /// <summary>True once after the menu asked the match scene to load a save (the loading card watches that load).</summary>
        public static bool TakeLoadRequest() { bool b = loadAsked; loadAsked = false; return b; }

        /// <summary>True from the moment the menu starts a tutorial mission until the next match or the menu.</summary>
        public static bool Tutorial { get; private set; }

        /// <summary>True from the menu's Tutorial until the next match or the menu: an ordinary core-game match with the
        /// deputy's tips (see <see cref="GuideHud"/>). Play again keeps it.</summary>
        public static bool Guided { get; private set; }

        /// <summary>The main menu opens on the list of missions (a lesson left or done), once.</summary>
        public static bool OpenLessons;
        /// <summary>It opens on the LAN lobby, or on the join page when there is none any more (Play again after a LAN match), once.</summary>
        public static bool OpenLan;

        // Domain reload is off on entering play mode in the editor: what the last play left here (a tutorial that was
        // running when play stopped, a load the menu asked for) must not reach the next one.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            PendingLoad = null;
            loadAsked = false;
            Tutorial = false;
            Guided = false;
            MatchRunner.StartLayout = null;
            MatchRunner.StartSeed = null;
            MatchRunner.StartMission = null;
            OpenLessons = false;
            OpenLan = false;
            MatchRunner.PinComps = null;
            MenuShot.ForcedSeed = null;
        }

        /// <summary>LAN round: the match every machine of a LAN game loads (see <see cref="LanGame"/>).</summary>
        public static void StartLan(LanSetup setup)
        {
            CampaignBattle.Clear();
            SkirmishSetup.Last = null;
            MatchRunner.PinComps = null;
            MatchRunner.StartLayout = setup.Layout;
            MatchRunner.StartSeed = setup.Seed;
            PendingLoad = null;
            loadAsked = false;
            Tutorial = false;
            Guided = false;
            SceneManager.LoadScene(MatchSceneName);
        }

        /// <summary>Play again after a LAN match: to the lobby, where the same people are.</summary>
        public static void ToLan()
        {
            OpenLan = true;
            SceneManager.LoadScene(MenuScene);
        }

        public static void StartNew(MapLayout layout, int seed)
        {
            CampaignBattle.Clear(); // CampaignBattle.Start sets it again after this call
            LanGame.Clear(); // an ordinary match: any LAN game is over
            MatchRunner.StartLayout = layout;
            MatchRunner.StartSeed = seed;
            PendingLoad = null;
            loadAsked = false;
            Tutorial = false;
            Guided = false;
            MatchRunner.StartMission = null;
            SceneManager.LoadScene(MatchSceneName);
        }

        /// <summary>Plays one tutorial mission (an id in training.json).</summary>
        public static void StartMission(string id)
        {
            CampaignBattle.Clear();
            LanGame.Clear();
            SkirmishSetup.Last = null;
            MatchRunner.PinComps = null;
            MatchRunner.StartLayout = null;
            MatchRunner.StartSeed = null;
            MatchRunner.StartMission = id;
            PendingLoad = null;
            loadAsked = false;
            Tutorial = true;
            Guided = false;
            SceneManager.LoadScene(MatchSceneName);
        }

        /// <summary>Leaves a lesson for the list of missions.</summary>
        public static void ToLessons()
        {
            OpenLessons = true;
            ToMenu();
        }

        /// <summary>
        /// A match from the skirmish screen: its map and seed, and the posse's comp pinned when one was picked (the
        /// rival's is drawn). The whole setup, factions and difficulty included, is left in <see cref="SkirmishSetup.Last"/>.
        /// </summary>
        public static void StartSkirmish(SkirmishSetup setup)
        {
            SkirmishSetup.Last = setup.Copy();
            MatchRunner.PinComps = setup.Comp != null ? new[] { setup.Comp, null } : null;
            StartNew(setup.Layout, setup.Seed);
        }

        /// <summary>The menu's Tutorial: one ordinary core-game match on Badlands against the easiest town, with the deputy's tips.</summary>
        public static void StartGuided(int seed)
        {
            StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = seed, Difficulty = Difficulty.Tenderfoot });
            Guided = true; // after StartNew, which clears it; the scene loads on the next frame
        }

        public static void StartLoad(string slot)
        {
            CampaignBattle.Clear();
            LanGame.Clear();
            SkirmishSetup.Last = null;
            MatchRunner.StartLayout = null;
            MatchRunner.StartSeed = null;
            PendingLoad = slot;
            loadAsked = true;
            Tutorial = false;
            Guided = false;
            SceneManager.LoadScene(MatchSceneName);
        }

        /// <summary>Autosaves a running match, then opens the main menu.</summary>
        public static void ToMenu()
        {
            var runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>();
            if (runner != null && !runner.Lan && runner.Match != null && !runner.IsLoading && runner.Match.State.Tick > 0 && runner.Match.State.Winner == Winner.None)
                runner.Save(SaveSlots.Auto, false);
            LanGame.Clear();
            Tutorial = false;
            Guided = false;
            SceneManager.LoadScene(MenuScene);
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public static SlotInfo Describe(string slot)
        {
            var info = new SlotInfo { Slot = slot };
            var path = SaveSlots.PathOf(slot);
            info.Exists = File.Exists(path);
            if (!info.Exists) { info.Text = SaveSlots.Title(slot) + "  -  empty"; return info; }
            info.WrittenUtc = File.GetLastWriteTimeUtc(path);
            var save = SaveSlots.Read(slot, out var error);
            if (save != null && (save.Version < 1 || save.Version > SaveFile.CurrentVersion)) save = null;
            if (save == null)
            {
                info.Text = SaveSlots.Title(slot) + "  -  this file can't be read, it no longer loads";
                return info;
            }
            if (SaveSlots.OldRules(save) && (save.Extra(CampaignBattle.SaveKey) == null || save.Winner != Winner.None)) // an unfinished campaign battle starts over
            {
                info.Text = SaveSlots.Title(slot) + "  -  saved under the old rules, it no longer loads";
                return info;
            }
            info.Loads = true;
            info.Text = SaveSlots.Describe(slot, out _);
            return info;
        }

        /// <summary>The newest save that still loads, or null with why there is none.</summary>
        public static string Newest(out string reason)
        {
            string best = null;
            DateTime bestAt = DateTime.MinValue;
            bool anyFile = false;
            foreach (var slot in SaveSlots.All)
            {
                var info = Describe(slot);
                if (!info.Exists) continue;
                anyFile = true;
                if (info.Loads && info.WrittenUtc > bestAt) { best = slot; bestAt = info.WrittenUtc; }
            }
            reason = best != null ? null : anyFile ? "Your saves can't be read" : "No saved match yet";
            return best;
        }
    }
}
