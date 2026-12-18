using System;
using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View.Cine
{
    /// <summary>
    /// Words for the scenes that are not in cine.json: faction names and leaders for the campaign scenes, read from
    /// Resources/campaign-text.json when the campaign lanes have written it (the roadmap's layout), with built-in
    /// fallbacks for every faction and territory so a scene never shows an empty card. Read once, on first use.
    /// The factions lane can name the two sides of a match through <see cref="SideName"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CineText
    {
        public const string ResourceName = "campaign-text";

        /// <summary>Set by whoever knows the match's factions (the factions lane): a player's side name, or null for
        /// the fallback (the comp's name, then cine.json's ownFallback / enemyFallback).</summary>
        public static Func<int, string> SideName;

        public sealed class Faction
        {
            public string Id, Name, Leader, Title, Blurb;
            public Color Ink, Paper;
            public readonly Dictionary<string, List<string>> Quotes = new Dictionary<string, List<string>>();
        }

        static readonly Dictionary<string, Faction> factions = new Dictionary<string, Faction>();
        static readonly Dictionary<string, string[]> territories = new Dictionary<string, string[]>();
        static bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { loaded = false; factions.Clear(); territories.Clear(); SideName = null; }

        /// <summary>Forget what was read, so the next scene reads the file again (tests, a campaign that rewrote it).</summary>
        public static void Reload() { loaded = false; factions.Clear(); territories.Clear(); }

        public static Faction FactionOf(string id)
        {
            Load();
            if (id != null && factions.TryGetValue(id, out var f)) return f;
            return factions["compact"];
        }

        /// <summary>A quote of this kind (greet, trade, pact, betray, war, win, lose, taunt), picked by seed.</summary>
        public static string Quote(string factionId, string kind, int seed)
        {
            var f = FactionOf(factionId);
            if (kind == null || !f.Quotes.TryGetValue(kind, out var list) || list.Count == 0)
                if (!f.Quotes.TryGetValue("greet", out list) || list.Count == 0) return "";
            return list[(int)((uint)seed % (uint)list.Count)];
        }

        public static string TerritoryName(string id) { return Territory(id)[0]; }
        public static string TerritoryBlurb(string id) { return Territory(id)[1]; }

        static string[] Territory(string id)
        {
            Load();
            if (id != null && territories.TryGetValue(id, out var t)) return t;
            int n = 0;
            if (id != null && id.Length > 1) int.TryParse(id.Substring(1), out n);
            string name = n >= 1 && n <= FallbackTerritories.Length ? FallbackTerritories[n - 1] : "Unmapped Country";
            return new[] { name, "A hard country, and now it answers to a new flag." };
        }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            AddFallbacks();
            var asset = Resources.Load<TextAsset>(ResourceName);
            if (asset == null) return;
            var root = CineJson.Parse(asset.text);
            if (root == null) { Debug.LogWarning(ResourceName + ".json could not be read; using built-in lines."); return; }
            var fs = CineJson.Obj(root, "factions");
            if (fs != null)
                foreach (var kv in fs)
                {
                    if (!factions.TryGetValue(kv.Key, out var f)) { f = new Faction { Id = kv.Key, Ink = new Color(0.55f, 0.35f, 0.2f), Paper = new Color(0.93f, 0.86f, 0.7f) }; factions[kv.Key] = f; }
                    f.Name = CineJson.Str(kv.Value, "name") ?? f.Name;
                    f.Leader = CineJson.Str(kv.Value, "leader") ?? f.Leader;
                    f.Title = CineJson.Str(kv.Value, "title") ?? f.Title;
                    f.Blurb = CineJson.Str(kv.Value, "blurb") ?? f.Blurb;
                    var qs = CineJson.Obj(kv.Value, "quotes");
                    if (qs == null) continue;
                    foreach (var q in qs)
                    {
                        var list = q.Value as List<object>;
                        if (list == null || list.Count == 0) continue;
                        var lines = new List<string>();
                        foreach (var o in list) if (o is string s && s.Length > 0) lines.Add(s);
                        if (lines.Count > 0) f.Quotes[q.Key] = lines;
                    }
                }
            var ts = CineJson.Obj(root, "territories");
            if (ts != null)
                foreach (var kv in ts)
                {
                    var old = Territory(kv.Key);
                    territories[kv.Key] = new[] { CineJson.Str(kv.Value, "name") ?? old[0], CineJson.Str(kv.Value, "blurb") ?? old[1] };
                }
        }

        static void Add(string id, string name, string leader, string title, string blurb, Color ink, Color paper, params string[] quotes)
        {
            var f = new Faction { Id = id, Name = name, Leader = leader, Title = title, Blurb = blurb, Ink = ink, Paper = paper };
            // quotes come in kind|line pairs
            for (int i = 0; i + 1 < quotes.Length; i += 2)
            {
                if (!f.Quotes.TryGetValue(quotes[i], out var list)) { list = new List<string>(); f.Quotes[quotes[i]] = list; }
                list.Add(quotes[i + 1]);
            }
            factions[id] = f;
        }

        // Built-in lines, original to this game, for when campaign-text.json is missing or leaves a faction out.
        static void AddFallbacks()
        {
            Add("compact", "The Frontier Compact", "Abigail Thorne", "Marshal of the Compact",
                "Lawmen and homesteaders who build first and argue later.",
                new Color(0.62f, 0.36f, 0.18f), new Color(0.95f, 0.88f, 0.72f),
                "greet", "Wipe your boots. We built this porch with our own hands.",
                "trade", "Fair weight, fair price, and a handshake you can see.",
                "pact", "Ride with us and the law rides with you.",
                "betray", "We wrote your name in the ledger. In ink.",
                "war", "Then we settle it the old way: at high noon, in the open.",
                "win", "Another town under the Compact's roof.",
                "lose", "We'll rebuild. We always rebuild.",
                "taunt", "Your fences lean the way your promises do.");
            Add("saints", "The Rust Saints", "Mother Cog", "Keeper of the First Engines",
                "Salvagers who pray to the machines the first settlers left behind.",
                new Color(0.66f, 0.27f, 0.14f), new Color(0.86f, 0.9f, 0.86f),
                "greet", "Speak softly. The old engines are listening.",
                "trade", "Bring us scrap and we will give it back with a soul.",
                "pact", "Your gears and ours will turn together, for a season.",
                "betray", "Every bolt you stole will be counted at the reckoning.",
                "war", "The machines hunger. You will do.",
                "win", "Another ruin returned to the faithful.",
                "lose", "Rust is patient. So are we.",
                "taunt", "Your walls are only future scrap.");
            Add("kin", "The Dune Kin", "Ysolde Farwind", "First Rider of the Deep Sand",
                "Nomad riders and herders who carry their towns on their backs.",
                new Color(0.25f, 0.3f, 0.52f), new Color(0.95f, 0.86f, 0.66f),
                "greet", "Water first. Then we talk.",
                "trade", "The sand sells nothing twice. Choose well.",
                "pact", "Our herds will drink at your wells, and our riders guard your road.",
                "betray", "The dunes remember tracks long after the wind takes them.",
                "war", "You will not see us come. You will hear the hooves.",
                "win", "We were here before your walls and we will graze on them after.",
                "lose", "We move on. The desert is wide.",
                "taunt", "You stand still. The desert eats what stands still.");
            Add("dominion", "The Brass Dominion", "Director Cassius Vane", "Chairman of the Line",
                "A steam-and-rail company state with a contract for everything.",
                new Color(0.55f, 0.16f, 0.16f), new Color(0.92f, 0.85f, 0.62f),
                "greet", "Your appointment was at noon. You are early. Good.",
                "trade", "Everything has a rate. Today yours is generous.",
                "pact", "Sign here, and here, and the rails will run to your door.",
                "betray", "Our lawyers ride armoured trains.",
                "war", "The board has voted. You are to be acquired.",
                "win", "Another station on the Line.",
                "lose", "A setback, entered in red ink. Nothing more.",
                "taunt", "Your whole town would not cover our coal bill.");
        }

        static readonly string[] FallbackTerritories =
        {
            "Saltpan Reach", "Cinder Mesa", "Long Wash", "Glassfield", "Old Landing", "Hollow Wells", "Redrock Gap", "Bitter Ford",
            "Dune Sea West", "Ironrail Junction", "Coyote Steps", "Ember Flats", "Widow's Crossing", "Brasswater", "Dust Abbey", "Thornback Ridge",
            "Sunken Yard", "Kettle Canyon", "Last Spring", "Ghost Mile", "Scrapwood", "High Sink", "Bone Arroyo", "The Anvil",
        };
    }
}
