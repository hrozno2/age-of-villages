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

    /// <summary>One story beat: the act it belongs to, its title and text, and the race it unlocks for skirmishes (or empty).</summary>
    public sealed class CampaignStoryText
    {
        public string Act = "", Title = "", Text = "", UnlocksRace = "", UnlocksRaceName = "";
    }

    /// <summary>A relic's name and its line in the journal.</summary>
    public sealed class CampaignTreasureText
    {
        public string Name = "", Text = "";
    }

    /// <summary>One territory's battle in words: why it is fought, what wins it, and what is different there.</summary>
    public sealed class CampaignBattleText
    {
        public string Reason = "", Goal = "", Twist = "";
        /// <summary>The twist as the defender sees it, where that differs.</summary>
        public string DefendTwist = "";
    }

    /// <summary>
    /// A leader's character in a sentence, and what it says before a battle, by the battle's goal: Own when it is the
    /// player's own leader, Foe when it is the one across the field. Turned is its line once it has changed its mind.
    /// </summary>
    public sealed class CampaignLeaderText
    {
        public string Name = "", Title = "", Character = "", Turned = "";
        public readonly Dictionary<string, string> Own = new Dictionary<string, string>(), Foe = new Dictionary<string, string>();
    }

    /// <summary>A difficulty's name and line on the new campaign screen.</summary>
    public sealed class CampaignDifficultyText
    {
        public string Name = "", Text = "";
    }

    /// <summary>One stop of the tour: its words, the part of the screen it lights, the card it opens, the region it picks
    /// ("target" for one the player can attack, "home" for the player's capital, else an id).</summary>
    public sealed class CampaignTourText
    {
        public string Id = "", Title = "", Text = "", Point = "", Card = "", Region = "";
    }

    /// <summary>An ending's title and text.</summary>
    public sealed class CampaignEndingText
    {
        public string Title = "", Text = "";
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
        /// <summary>Story beats by key ("race", "elves", "hags", "glacians", "pact", "truth", "banner").</summary>
        public readonly Dictionary<string, CampaignStoryText> Story = new Dictionary<string, CampaignStoryText>();
        /// <summary>Endings by key ("openHand", "ironRoad", "longTable", "dread", "fallen").</summary>
        public readonly Dictionary<string, CampaignEndingText> Endings = new Dictionary<string, CampaignEndingText>();
        /// <summary>Relics by treasure id.</summary>
        public readonly Dictionary<string, CampaignTreasureText> Treasures = new Dictionary<string, CampaignTreasureText>();
        /// <summary>By faction id: the leader's demand before swearing to the Banner, in a sentence.</summary>
        public readonly Dictionary<string, string> Demands = new Dictionary<string, string>();

        /// <summary>Battles by territory id, leaders by faction id (and "hags", "glacians", "elves"), difficulties by id.</summary>
        public readonly Dictionary<string, CampaignBattleText> Battles = new Dictionary<string, CampaignBattleText>();
        public readonly Dictionary<string, CampaignLeaderText> Leaders = new Dictionary<string, CampaignLeaderText>();
        public readonly Dictionary<string, CampaignDifficultyText> Difficulties = new Dictionary<string, CampaignDifficultyText>();
        /// <summary>The short name of each goal, by its id ("hall", "towers", ...), and the words for defending.</summary>
        public readonly Dictionary<string, string> Goals = new Dictionary<string, string>();
        public string DefendTitle = "", DefendGoal = "";
        /// <summary>What a battle does differently, by the twist's name.</summary>
        public readonly Dictionary<string, string> Twists = new Dictionary<string, string>();

        /// <summary>By race: who holds an unclaimed land, before the story has named them and after.</summary>
        readonly Dictionary<string, string> strangers = new Dictionary<string, string>(), peoples = new Dictionary<string, string>();

        /// <summary>The people of an unclaimed land, in the middle of a sentence.</summary>
        public string People(string race, bool named)
        {
            return race != null && (named ? peoples : strangers).TryGetValue(race, out var s) ? s : "the land's own people";
        }

        /// <summary>By territory id: the lines of the deal its people offer. And the lines about fighting for a friend.</summary>
        readonly Dictionary<string, Dictionary<string, string>> deals = new Dictionary<string, Dictionary<string, string>>();
        readonly Dictionary<string, string> rescue = new Dictionary<string, string>();

        public string Deal(string territoryId, string key) { return deals.TryGetValue(territoryId, out var d) && d.TryGetValue(key, out var s) ? s : ""; }
        public string Rescue(string key) { return rescue.TryGetValue(key, out var s) ? s : ""; }

        /// <summary>The tour of the campaign's map, in order: what each stop says and what it shows.</summary>
        public readonly List<CampaignTourText> Tour = new List<CampaignTourText>();

        /// <summary>What a player is told the first time something new changes a battle: title and text by id.</summary>
        public readonly Dictionary<string, CampaignTourText> News = new Dictionary<string, CampaignTourText>();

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

            var ss = CineJson.Obj(root, "story");
            if (ss != null)
                foreach (var kv in ss)
                    t.Story[kv.Key] = new CampaignStoryText
                    {
                        Act = CineJson.Str(kv.Value, "act") ?? "",
                        Title = CineJson.Str(kv.Value, "title") ?? "",
                        Text = CineJson.Str(kv.Value, "text") ?? "",
                        UnlocksRace = CineJson.Str(kv.Value, "unlocksRace") ?? "",
                        UnlocksRaceName = CineJson.Str(kv.Value, "unlocksRaceName") ?? "",
                    };

            var es = CineJson.Obj(root, "endings");
            if (es != null)
                foreach (var kv in es)
                    t.Endings[kv.Key] = new CampaignEndingText { Title = CineJson.Str(kv.Value, "title") ?? "", Text = CineJson.Str(kv.Value, "text") ?? "" };

            var rs = CineJson.Obj(root, "treasures");
            if (rs != null)
                foreach (var kv in rs)
                    t.Treasures[kv.Key] = new CampaignTreasureText { Name = CineJson.Str(kv.Value, "name") ?? "", Text = CineJson.Str(kv.Value, "text") ?? "" };

            var dm = CineJson.Obj(root, "demands");
            if (dm != null)
                foreach (var kv in dm) if (kv.Value is string line) t.Demands[kv.Key] = line;

            var bs = CineJson.Obj(root, "battles");
            if (bs != null)
                foreach (var kv in bs)
                    t.Battles[kv.Key] = new CampaignBattleText { Reason = CineJson.Str(kv.Value, "reason") ?? "", Goal = CineJson.Str(kv.Value, "goal") ?? "", Twist = CineJson.Str(kv.Value, "twist") ?? "", DefendTwist = CineJson.Str(kv.Value, "defendTwist") ?? "" };
            Words(CineJson.Obj(root, "battleGoals"), t.Goals);
            Words(CineJson.Obj(root, "twists"), t.Twists);
            var df = new Dictionary<string, string>();
            Words(CineJson.Obj(root, "battleDefend"), df);
            df.TryGetValue("title", out t.DefendTitle); df.TryGetValue("goal", out t.DefendGoal);
            t.DefendTitle = t.DefendTitle ?? ""; t.DefendGoal = t.DefendGoal ?? "";
            var ls = CineJson.Obj(root, "leaders");
            if (ls != null)
                foreach (var kv in ls)
                {
                    var l = new CampaignLeaderText
                    {
                        Name = CineJson.Str(kv.Value, "name") ?? "", Title = CineJson.Str(kv.Value, "title") ?? "",
                        Character = CineJson.Str(kv.Value, "character") ?? "", Turned = CineJson.Str(kv.Value, "turned") ?? "",
                    };
                    Words(CineJson.Obj(kv.Value, "own"), l.Own);
                    Words(CineJson.Obj(kv.Value, "foe"), l.Foe);
                    if (l.Name.Length == 0 && t.Factions.TryGetValue(kv.Key, out var of)) { l.Name = of.Leader; l.Title = of.Title; }
                    t.Leaders[kv.Key] = l;
                }
            var ps = CineJson.Obj(root, "peoples");
            if (ps != null)
                foreach (var kv in ps)
                {
                    t.peoples[kv.Key] = CineJson.Str(kv.Value, "known") ?? "";
                    t.strangers[kv.Key] = CineJson.Str(kv.Value, "stranger") ?? "";
                }
            var dl = CineJson.Obj(root, "deals");
            if (dl != null) foreach (var kv in dl) Words(CineJson.Obj(dl, kv.Key), t.deals[kv.Key] = new Dictionary<string, string>());
            Words(CineJson.Obj(root, "rescue"), t.rescue);
            var news = CineJson.Obj(root, "news");
            if (news != null)
                foreach (var kv in news)
                {
                    string words = CineJson.Str(kv.Value, "text");
                    if (string.IsNullOrEmpty(words)) t.Twists.TryGetValue(kv.Key, out words); // a twist says the same here as on its card
                    t.News[kv.Key] = new CampaignTourText { Id = kv.Key, Title = CineJson.Str(kv.Value, "title") ?? "", Text = words ?? "" };
                }
            var tour = CineJson.Obj(root, "tour");
            if (tour != null)
                foreach (var kv in tour)
                    t.Tour.Add(new CampaignTourText
                    {
                        Id = kv.Key, Title = CineJson.Str(kv.Value, "title") ?? "", Text = CineJson.Str(kv.Value, "text") ?? "",
                        Point = CineJson.Str(kv.Value, "point") ?? "", Card = CineJson.Str(kv.Value, "card") ?? "", Region = CineJson.Str(kv.Value, "region") ?? "",
                    });
            var dd = CineJson.Obj(root, "difficulties");
            if (dd != null)
                foreach (var kv in dd)
                    t.Difficulties[kv.Key] = new CampaignDifficultyText { Name = CineJson.Str(kv.Value, "name") ?? "", Text = CineJson.Str(kv.Value, "text") ?? "" };

            return t;
        }

        static void Words(Dictionary<string, object> from, Dictionary<string, string> into)
        {
            if (from == null) return;
            foreach (var kv in from) if (kv.Value is string line) into[kv.Key] = line;
        }

        public CampaignBattleText Battle(string territoryId) { return territoryId != null && Battles.TryGetValue(territoryId, out var b) ? b : new CampaignBattleText(); }
        public CampaignLeaderText Leader(string id) { return id != null && Leaders.TryGetValue(id, out var l) ? l : new CampaignLeaderText(); }
        public CampaignDifficultyText Difficulty(string id) { return id != null && Difficulties.TryGetValue(id, out var d) ? d : new CampaignDifficultyText { Name = Pretty(id) }; }
        public string GoalName(string goal) { return goal != null && Goals.TryGetValue(goal, out var g) ? g : ""; }

        public CampaignStoryText StoryBeat(string key)
        {
            if (key != null && Story.TryGetValue(key, out var b)) return b;
            return new CampaignStoryText { Title = Pretty(key) };
        }

        public CampaignEndingText Ending(string key)
        {
            if (key != null && Endings.TryGetValue(key, out var e)) return e;
            return new CampaignEndingText { Title = Pretty(key).ToUpperInvariant() };
        }

        public CampaignTreasureText Treasure(string id)
        {
            if (id != null && Treasures.TryGetValue(id, out var r) && r.Name.Length > 0) return r;
            return new CampaignTreasureText { Name = Pretty(id) };
        }

        public string Demand(string factionId) { return factionId != null && Demands.TryGetValue(factionId, out var d) ? d : ""; }

        public static void Reload() { cached = null; }

        public CampaignFactionText Faction(string id)
        {
            if (id != null && Factions.TryGetValue(id, out var f)) return f;
            return new CampaignFactionText { Id = id ?? "", Name = Pretty(id) };
        }

        /// <summary>The nation whose place the player's own faction has on the map, and that faction's name; null when they lead a nation.</summary>
        public string OwnPlace, OwnName;

        public string FactionName(string id) { return id != null && id == OwnPlace ? OwnName : Faction(id).Name; }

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
