using System;
using System.Collections.Generic;
using AgeOfVillages.View.Cine;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>One faction's words from campaign-text.json.</summary>
    public sealed class CampaignFactionText
    {
        public string Id = "", Name = "", Leader = "", Title = "", Blurb = "";
        public readonly Dictionary<string, List<string>> Quotes = new Dictionary<string, List<string>>();
    }

    /// <summary>One territory's name and description from campaign-text.json.</summary>
    public sealed class CampaignTerritoryText
    {
        public string Name = "", Blurb = "";
    }

    /// <summary>One terrain kind's name and description from campaign-text.json.</summary>
    public sealed class CampaignTerrainText
    {
        public string Name = "", Blurb = "";
    }

    /// <summary>One discovery's title and text from campaign-text.json.</summary>
    public sealed class CampaignDiscoveryText
    {
        public string Title = "", Text = "";
        /// <summary>The race id this discovery unlocks for skirmishes, or empty.</summary>
        public string UnlocksRace = "";
    }

    /// <summary>
    /// Reads Resources/campaign-text.json once. Its sections are objects keyed by id (factions, territories,
    /// terrains, discoveries), which JsonUtility cannot read, so this uses the keyed-object reader in CineJson.
    /// No Sim definition is asked for a name: every faction, territory, terrain and discovery string comes from here.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class CampaignText
    {
        public const string ResourceName = "campaign-text";

        public readonly Dictionary<string, CampaignFactionText> Factions = new Dictionary<string, CampaignFactionText>();
        public readonly Dictionary<string, CampaignTerritoryText> Territories = new Dictionary<string, CampaignTerritoryText>();
        public readonly Dictionary<string, CampaignTerrainText> Terrains = new Dictionary<string, CampaignTerrainText>();
        public readonly Dictionary<string, CampaignDiscoveryText> Discoveries = new Dictionary<string, CampaignDiscoveryText>();

        static CampaignText cached;

        /// <summary>Reads the text asset once; a missing or unreadable file gives safe fallbacks.</summary>
        public static CampaignText Load()
        {
            if (cached != null) return cached;
            TextAsset asset = null;
            try { asset = Resources.Load<TextAsset>(ResourceName); }
            catch (Exception e) { Debug.LogWarning(ResourceName + ".json: " + e.Message); }
            cached = Parse(asset != null ? asset.text : null);
            return cached;
        }

        /// <summary>For tests or a rebuilt file: replaces the cached copy with this text.</summary>
        public static CampaignText Parse(string json)
        {
            var t = new CampaignText();
            if (string.IsNullOrEmpty(json)) return t;
            var root = CineJson.Parse(json);
            if (root == null) { Debug.LogWarning(ResourceName + ".json could not be read"); return t; }

            var fs = CineJson.Obj(root, "factions");
            if (fs != null)
                foreach (var kv in fs)
                {
                    var f = new CampaignFactionText
                    {
                        Id = kv.Key,
                        Name = CineJson.Str(kv.Value, "name") ?? "",
                        Leader = CineJson.Str(kv.Value, "leader") ?? "",
                        Title = CineJson.Str(kv.Value, "title") ?? "",
                        Blurb = CineJson.Str(kv.Value, "blurb") ?? "",
                    };
                    var qs = CineJson.Obj(kv.Value, "quotes");
                    if (qs != null)
                        foreach (var q in qs)
                        {
                            if (!(q.Value is List<object> list) || list.Count == 0) continue;
                            var lines = new List<string>();
                            foreach (var o in list) if (o is string s && s.Length > 0) lines.Add(s);
                            if (lines.Count > 0) f.Quotes[q.Key] = lines;
                        }
                    t.Factions[kv.Key] = f;
                }

            var ts = CineJson.Obj(root, "territories");
            if (ts != null)
                foreach (var kv in ts)
                    t.Territories[kv.Key] = new CampaignTerritoryText
                    {
                        Name = CineJson.Str(kv.Value, "name") ?? "",
                        Blurb = CineJson.Str(kv.Value, "blurb") ?? "",
                    };

            var tr = CineJson.Obj(root, "terrains");
            if (tr != null)
                foreach (var kv in tr)
                    t.Terrains[kv.Key] = new CampaignTerrainText
                    {
                        Name = CineJson.Str(kv.Value, "name") ?? "",
                        Blurb = CineJson.Str(kv.Value, "blurb") ?? "",
                    };

            var ds = CineJson.Obj(root, "discoveries");
            if (ds != null)
                foreach (var kv in ds)
                    t.Discoveries[kv.Key] = new CampaignDiscoveryText
                    {
                        Title = CineJson.Str(kv.Value, "title") ?? "",
                        Text = CineJson.Str(kv.Value, "text") ?? "",
                        UnlocksRace = CineJson.Str(kv.Value, "unlocksRace") ?? "",
                    };

            return t;
        }

        public static void Reload() { cached = null; }

        public CampaignFactionText Faction(string id)
        {
            if (id != null && Factions.TryGetValue(id, out var f)) return f;
            return new CampaignFactionText { Id = id ?? "", Name = Pretty(id) };
        }

        public string FactionName(string id) { return Faction(id).Name; }

        public CampaignTerritoryText Territory(string id)
        {
            if (id != null && Territories.TryGetValue(id, out var t)) return t;
            return new CampaignTerritoryText { Name = Pretty(id), Blurb = "" };
        }

        public string TerritoryName(string id) { return Territory(id).Name; }

        public CampaignTerrainText Terrain(string id)
        {
            if (id != null && Terrains.TryGetValue(id, out var t)) return t;
            return new CampaignTerrainText { Name = Pretty(id), Blurb = "" };
        }

        public string TerrainName(string id) { return Terrain(id).Name; }

        public CampaignDiscoveryText Discovery(string territoryId)
        {
            if (territoryId != null && Discoveries.TryGetValue(territoryId, out var d) && !string.IsNullOrEmpty(d.Title)) return d;
            return new CampaignDiscoveryText { Title = TerritoryName(territoryId), Text = "" };
        }

        /// <summary>A line for a leader quote key, chosen deterministically; empty when none is written.</summary>
        public string Quote(string factionId, string kind, int pick)
        {
            var f = Faction(factionId);
            if (string.IsNullOrEmpty(kind) || !f.Quotes.TryGetValue(kind, out var list) || list.Count == 0) return "";
            uint u = unchecked((uint)pick);
            return list[(int)(u % (uint)list.Count)];
        }

        static string Pretty(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            var parts = id.Replace('_', ' ').Split(' ');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0) continue;
                parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            }
            return string.Join(" ", parts);
        }
    }
}
