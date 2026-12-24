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
    /// The saves on disk: &lt;the player's folder&gt;/saves/&lt;slot&gt;.sav (outside the project, so saves survive git and
    /// worktrees). Every save of the player's gets a slot of its own (<see cref="New"/>) and stays until the player deletes
    /// it; the autosave has three, one for each of the last matches (<see cref="NextAuto"/>). Tests point
    /// <see cref="RootOverride"/> at a temporary folder; logs live beside saves under the same root.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SaveSlots
    {
        public const string Quick = "quicksave", Auto = "autosave";
        /// <summary>The only two slots there were up to 0.4.0; nothing writes over the first any more.</summary>
        public static readonly string[] All = { Quick, Auto };
        static readonly string[] Autos = { Auto, Auto + "-2", Auto + "-3" };

        /// <summary>When set, saves and logs go under this folder instead of the player's own (tests).</summary>
        public static string RootOverride;

        public static string Root { get { return string.IsNullOrEmpty(RootOverride) ? Updates.OldNames.Folder(Application.persistentDataPath) : RootOverride; } }
        public static string Folder { get { return Path.Combine(Root, "saves"); } }

        /// <summary>The slot's file, once a save still on its way there (<see cref="WriteSoon"/>) has arrived.</summary>
        public static string PathOf(string slot) { Settle(); return Path.Combine(Folder, slot + ".sav"); }

        /// <summary>A slot nothing was saved in yet.</summary>
        public static string New()
        {
            string now = "save-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture), slot = now;
            for (int i = 2; File.Exists(PathOf(slot)); i++) slot = now + "-" + i;
            return slot;
        }

        public static bool IsAuto(string slot) { return Array.IndexOf(Autos, slot) >= 0; }

        /// <summary>The autosave for one more match: a free one, else the one written longest ago.</summary>
        public static string NextAuto()
        {
            foreach (var a in Autos) if (!File.Exists(PathOf(a))) return a;
            return Newest().FindLast(IsAuto);
        }

        /// <summary>Every slot with a save in it, the newest first.</summary>
        public static List<string> Newest()
        {
            Settle();
            var slots = new List<string>();
            if (!Directory.Exists(Folder)) return slots;
            var files = new DirectoryInfo(Folder).GetFiles("*.sav");
            Array.Sort(files, (a, b) => a.LastWriteTimeUtc != b.LastWriteTimeUtc ? b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc) : string.CompareOrdinal(b.Name, a.Name));
            foreach (var f in files) slots.Add(Path.GetFileNameWithoutExtension(f.Name));
            return slots;
        }

        public static void Delete(string slot)
        {
            try { File.Delete(PathOf(slot)); }
            catch (Exception e) { UnityEngine.Debug.LogWarning("The save could not be deleted: " + e.Message); }
        }

        static Task writing;

        /// <summary>Whether the last save could not be written, for the title: the match it was made in may be gone.</summary>
        public static bool Failed { get; private set; }
        public const string FailedNote = "Your match could not be saved. Is the disk full?";

        /// <summary>True once when a save sent off with <see cref="WriteSoon"/> did not arrive.</summary>
        public static bool LostOne()
        {
            bool lost = writing != null && writing.IsFaulted;
            if (lost) Settle();
            return lost;
        }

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

        public static void Write(string slot, SaveFile save) { WriteTo(PathOf(slot), save); }

        static void WriteTo(string path, SaveFile save)
        {
            string temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temp, save.Write());
                // Replace swaps the files in one step, so a crash never leaves the slot without a save.
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                Failed = false;
            }
            catch (Exception)
            {
                Failed = true;
                try { File.Delete(temp); } catch (Exception) { } // half a save helps nobody, least of all a full disk
                throw;
            }
        }

        /// <summary>The save in this slot, or null with a plain message.</summary>
        public static SaveFile Read(string slot, out string error)
        {
            error = null;
            var path = PathOf(slot);
            if (!File.Exists(path)) { error = "There is no save to load yet."; return null; }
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

        /// <summary>Strict, for the one place that deletes unasked: a whole, sealed file this game wrote, of an old-rules match that is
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
    }
}
