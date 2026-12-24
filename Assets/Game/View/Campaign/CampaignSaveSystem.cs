using System;
using System.IO;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The campaign's one save slot under Application.persistentDataPath (SaveSlots.Root lets tests point it at a temp
    /// folder). Writing replaces the file in one step so a crash never leaves a half-written campaign.
    /// </summary>
    public static class CampaignSaveSystem
    {
        public const string FileName = "campaign.sav";

        public static string PathOf { get { return Path.Combine(SaveSlots.Root, FileName); } }

        public static bool HasSave { get { return File.Exists(PathOf); } }

        /// <summary>The name an unreadable campaign is kept under when a new one takes its place.</summary>
        public const string AsideName = "campaign-unreadable.sav";

        static bool unreadable; // the file in the slot is no campaign this game can read

        // Never written over: it moves to a free name beside it.
        static void SetAside()
        {
            string to = Path.Combine(SaveSlots.Root, AsideName);
            for (int n = 2; File.Exists(to); n++) to = Path.Combine(SaveSlots.Root, Path.GetFileNameWithoutExtension(AsideName) + "-" + n + ".sav");
            File.Move(PathOf, to);
        }

        public static bool Save(CampaignGame game)
        {
            if (game == null) return false;
            try
            {
                string path = PathOf;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                if (unreadable && File.Exists(path)) SetAside();
                unreadable = false;
                string temp = path + ".tmp";
                File.WriteAllText(temp, game.Save());
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Campaign save failed: " + e.Message);
                return false;
            }
        }

        public static CampaignGame Load(CampaignDefs defs, out string error)
        {
            error = null;
            if (defs == null) { error = "Campaign data is missing."; return null; }
            if (!HasSave) { error = "There is no saved campaign yet."; return null; }
            try
            {
                var game = CampaignGame.Load(defs, File.ReadAllText(PathOf));
                unreadable = false;
                return game;
            }
            catch (Exception e)
            {
                unreadable = true;
                error = "The saved campaign could not be read: " + e.Message;
                return null;
            }
        }

        public static void Delete()
        {
            try { if (File.Exists(PathOf)) File.Delete(PathOf); }
            catch (Exception e) { Debug.LogWarning("Campaign save could not be removed: " + e.Message); }
        }
    }
}
