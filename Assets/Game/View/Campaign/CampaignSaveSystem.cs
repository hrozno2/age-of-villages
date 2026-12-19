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

        public static bool Save(CampaignGame game)
        {
            if (game == null) return false;
            try
            {
                string path = PathOf;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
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
                return CampaignGame.Load(defs, File.ReadAllText(PathOf));
            }
            catch (Exception e)
            {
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
