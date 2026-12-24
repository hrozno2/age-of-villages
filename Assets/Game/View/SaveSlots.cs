using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The save slots on disk: &lt;the player's folder&gt;/saves/&lt;slot&gt;.sav (outside the project, so saves survive git and
    /// worktrees). Tests point <see cref="RootOverride"/> at a temporary folder; logs live beside saves under the same root.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SaveSlots
    {
        public const string Quick = "quicksave", Auto = "autosave";
        public static readonly string[] All = { Quick, Auto };

        /// <summary>When set, saves and logs go under this folder instead of the player's own (tests).</summary>
        public static string RootOverride;

        public static string Root { get { return string.IsNullOrEmpty(RootOverride) ? Updates.OldNames.Folder(Application.persistentDataPath) : RootOverride; } }
        public static string Folder { get { return Path.Combine(Root, "saves"); } }

        /// <summary>The slot's file, once a save still on its way there (<see cref="WriteSoon"/>) has arrived.</summary>
        public static string PathOf(string slot) { Settle(); return Path.Combine(Folder, slot + ".sav"); }

        static Task writing;

        /// <summary>Writes the save on another thread: the text and the disk of a long match take too long for one frame of a
        /// running game. Whoever asks for a slot's file waits for it. The save must not be changed any more.</summary>
        public static void WriteSoon(string slot, SaveFile save)
        {
            string path = PathOf(slot);
            writing = Task.Run(() => WriteTo(path, save));
        }

        static void Settle()
        {
            var last = writing;
            if (last == null) return;
            writing = null;
            try { last.Wait(); }
            catch (AggregateException e) { UnityEngine.Debug.LogWarning("Save failed: " + e.InnerException.Message); }
        }

        public static string Title(string slot) { return slot == Quick ? "Quick save" : slot == Auto ? "Autosave" : slot; }

        public static void Write(string slot, SaveFile save) { WriteTo(PathOf(slot), save); }

        static void WriteTo(string path, SaveFile save)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, save.Write());
            // Replace swaps the files in one step, so a crash never leaves the slot without a save.
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        /// <summary>The save in this slot, or null with a plain message.</summary>
        public static SaveFile Read(string slot, out string error)
        {
            error = null;
            var path = PathOf(slot);
            if (!File.Exists(path)) { error = "There is no " + Title(slot).ToLowerInvariant() + " yet."; return null; }
            try { return SaveFile.Parse(File.ReadAllText(path)); }
            catch (Exception) { error = SaveFile.UnreadableMessage; return null; }
        }

        // ---------------- Saves from before the core game ----------------

        /// <summary>The last save version a match of the old game could be written in. A save that stops naming its house
        /// rules must have a higher one, or it would be taken for an old one.</summary>
        const int LastOldVersion = 2;

        public const string OldRulesMessage = "This match was saved under the old rules, which the game no longer has.";
        public const string RemovedNote = "Your saved skirmish was removed: it was played by the old rules, which the game no longer has.";

        /// <summary>Whether <see cref="RemoveOldSkirmishes"/> removed anything since the game started (the menu says so).</summary>
        public static bool Removed;

        /// <summary>Whether this match was played by the old rules: it can no longer go on.</summary>
        public static bool OldRules(SaveFile f)
        {
            return !MatchWiring.OldGame && f.Version <= LastOldVersion && (f.HouseRules == null || Array.IndexOf(f.HouseRules.Split(HouseRules.Separator), Sim.Stream.Id) < 0);
        }

        /// <summary>Strict, for the one place that deletes: a whole, sealed file this game wrote, of an old-rules match that is
        /// neither a campaign battle nor a lesson. Whatever is in doubt is not one.</summary>
        public static bool IsOldSkirmish(SaveFile f)
        {
            return f != null && f.Version == LastOldVersion && f.Integrity == SaveFile.Seal.Whole && f.HasSnapshot && f.Extra("savedAt") != null && OldRules(f)
                && f.Extra(CampaignBattle.SaveKey) == null && f.Mission == null && f.Bonuses == null && f.Training == null;
        }

        /// <summary>At the start of the game: deletes the old-rules skirmishes in the game's own two slots, nothing else
        /// (owner, 23 Dec). Never from the editor on the player's own folder.</summary>
        public static void RemoveOldSkirmishes()
        {
            if (Application.isEditor && string.IsNullOrEmpty(RootOverride)) return;
            foreach (var slot in All)
            {
                if (!IsOldSkirmish(Read(slot, out _))) continue;
                try { File.Delete(PathOf(slot)); Removed = true; }
                catch (Exception e) { UnityEngine.Debug.LogWarning("The old save could not be removed: " + e.Message); }
            }
        }

        /// <summary>One line for the load list: "Quick save  ·  Badlands, 12:34  ·  13 Dec 14:05", or "... empty".</summary>
        public static string Describe(string slot, out bool exists)
        {
            var save = Read(slot, out _);
            exists = save != null;
            if (save == null) return Title(slot) + "  -  empty";
            int seconds = (int)(save.Tick * MatchRunner.TickSeconds);
            string when = save.Extra("savedAt");
            if (DateTime.TryParse(when, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at))
                when = at.ToLocalTime().ToString("d MMM HH:mm", CultureInfo.InvariantCulture);
            return Title(slot) + "  -  " + save.Layout + ", " + (seconds / 60) + ":" + (seconds % 60).ToString("00") +
                (save.Winner != Winner.None ? " (ended)" : "") + (save.HasSnapshot ? "" : " (old format)") +
                (save.Integrity == SaveFile.Seal.Damaged ? " (damaged)" : "") + "  -  " + when;
        }

        public static List<string> Existing()
        {
            var list = new List<string>();
            foreach (var s in All) if (File.Exists(PathOf(s))) list.Add(s);
            return list;
        }
    }
}
