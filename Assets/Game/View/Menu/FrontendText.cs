using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    [Serializable]
    public sealed class MapBrief
    {
        public string layout, description, objective;
    }

    [Serializable]
    public sealed class NamedLine
    {
        public string id, name, line;
    }

    /// <summary>Setup round: how a people plays and who they are, a line each (the trait and mechanics themselves come from defs.json).</summary>
    [Serializable]
    public sealed class PeopleLine
    {
        public string id, plays, story;
    }

    /// <summary>
    /// The front end's words as data (Menu/Resources/frontend.json): the default factions, the loading screen's tips,
    /// town names for the title's caption, each map's description and objective, the difficulty levels and what each
    /// graphics level does. A layout with no entry (one added later) gets a plain description and the standard objective.
    /// </summary>
    [Serializable]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class FrontendText
    {
        public List<FactionInfo> factions = new List<FactionInfo>();
        public List<string> tips = new List<string>();
        /// <summary>A line about the world of Kade for the loading screen, from the owner's own world.</summary>
        public List<string> lore = new List<string>();
        public List<string> towns = new List<string>();
        public List<MapBrief> maps = new List<MapBrief>();
        public List<NamedLine> difficulty = new List<NamedLine>();
        public List<NamedLine> graphics = new List<NamedLine>();
        public List<NamedLine> keys = new List<NamedLine>();
        public List<PeopleLine> peoples = new List<PeopleLine>();
        /// <summary>What the faction level pips mean, by level - 1.</summary>
        public List<string> levels = new List<string>();
        public string objective = "Burn the rival Town Hall to the ground before they burn yours.";

        static FrontendText loaded;

        public static FrontendText Load()
        {
            if (loaded != null) return loaded;
            var asset = Resources.Load<TextAsset>("frontend");
            try { loaded = asset != null ? JsonUtility.FromJson<FrontendText>(asset.text) : new FrontendText(); }
            catch (Exception e) { Debug.LogWarning("frontend.json: " + e.Message); loaded = new FrontendText(); }
            if (loaded.tips.Count == 0) loaded.tips.Add("Build the town that arms the heroes; they fight on their own.");
            if (loaded.towns.Count == 0) loaded.towns.Add("Dry Creek");
            return loaded;
        }

        public MapBrief Map(MapLayout layout, MenuText text)
        {
            foreach (var m in maps) if (m.layout == layout.ToString()) return m;
            var blurb = text != null ? text.Map(layout) : null;
            return new MapBrief
            {
                layout = layout.ToString(),
                description = blurb != null && !string.IsNullOrEmpty(blurb.line) ? blurb.line : "A stretch of the Long Dry between two towns.",
                objective = objective,
            };
        }

        /// <summary>A layout's display name, from menu.json or its enum name spaced out ("DuneSea" is "Dune Sea").</summary>
        public static string Title(MapLayout layout, MenuText text)
        {
            var b = text != null ? text.Map(layout) : null;
            if (b != null && !string.IsNullOrEmpty(b.title) && b.title != layout.ToString()) return b.title;
            var s = layout.ToString();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && char.IsUpper(s[i]) && !char.IsUpper(s[i - 1])) sb.Append(' ');
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        public string Tip(int index) { return tips[((index % tips.Count) + tips.Count) % tips.Count]; }

        public string Lore(int index) { return lore.Count == 0 ? "" : lore[((index % lore.Count) + lore.Count) % lore.Count]; }

        public string Town(int index) { return towns[((index % towns.Count) + towns.Count) % towns.Count]; }

        public NamedLine Difficulty(Difficulty d)
        {
            string id = d.ToString().ToLowerInvariant();
            foreach (var n in difficulty) if (n.id == id) return n;
            return new NamedLine { id = id, name = d.ToString(), line = "" };
        }

        /// <summary>How this people plays, or "" when the text file has no line for it.</summary>
        public string Plays(string raceId)
        {
            foreach (var p in peoples) if (p != null && p.id == raceId) return p.plays ?? "";
            return "";
        }

        /// <summary>Who this people are, or "".</summary>
        public string Story(string raceId)
        {
            foreach (var p in peoples) if (p != null && p.id == raceId) return p.story ?? "";
            return "";
        }

        public string Level(int level)
        {
            return level >= 1 && level <= levels.Count ? levels[level - 1] : "";
        }

        public string Graphics(GraphicsQuality.Level level)
        {
            string id = level.ToString().ToLowerInvariant();
            foreach (var n in graphics) if (n.id == id) return n.line;
            return "";
        }
    }
}
