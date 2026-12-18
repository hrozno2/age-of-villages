using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The save slots on disk: persistentDataPath/saves/&lt;slot&gt;.sav (outside the project, so saves survive git and
    /// worktrees). Tests point <see cref="RootOverride"/> at a temporary folder; logs live beside saves under the same root.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SaveSlots
    {
        public const string Quick = "quicksave", Auto = "autosave";
        public static readonly string[] All = { Quick, Auto };

        /// <summary>When set, saves and logs go under this folder instead of persistentDataPath (tests).</summary>
        public static string RootOverride;

        public static string Root { get { return string.IsNullOrEmpty(RootOverride) ? Application.persistentDataPath : RootOverride; } }
        public static string Folder { get { return Path.Combine(Root, "saves"); } }

        public static string PathOf(string slot) { return Path.Combine(Folder, slot + ".sav"); }

        public static string Title(string slot) { return slot == Quick ? "Quick save" : slot == Auto ? "Autosave" : slot; }

        public static void Write(string slot, SaveFile save)
        {
            Directory.CreateDirectory(Folder);
            string path = PathOf(slot), temp = path + ".tmp";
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
