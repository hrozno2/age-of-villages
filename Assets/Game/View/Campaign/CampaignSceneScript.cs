using System;
using System.Collections.Generic;
using AgeOfVillages.View.Cine;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>One person who speaks in the campaign's scenes.</summary>
    public sealed class SceneCast
    {
        public string Id = "", Name = "", Role = "", Look = "";
    }

    /// <summary>One spoken line, after the player's nation has been filled in.</summary>
    public struct SceneLine
    {
        public SceneCast Who;
        public string Words;
    }

    /// <summary>One scene: where it is set, its title, and its raw lines.</summary>
    public sealed class SceneDef
    {
        public string Id = "", Place = "", Title = "";
        public readonly List<string> Raw = new List<string>();
    }

    /// <summary>
    /// The campaign's script, read once from Resources/campaign-scenes.json. A line is "speaker|words"; "me" is the
    /// leader of the player's nation; "speaker@nation|words" is said only when the player leads that nation and
    /// "speaker!nation|words" only when not.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class CampaignSceneScript
    {
        public const string ResourceName = "campaign-scenes";

        public readonly Dictionary<string, SceneCast> Cast = new Dictionary<string, SceneCast>();
        public readonly Dictionary<string, SceneDef> Scenes = new Dictionary<string, SceneDef>();

        static CampaignSceneScript cached;

        public static CampaignSceneScript Load()
        {
            if (cached != null) return cached;
            TextAsset asset = Resources.Load<TextAsset>(ResourceName);
            return cached = Parse(asset != null ? asset.text : null);
        }

        public static CampaignSceneScript Parse(string json)
        {
            var s = new CampaignSceneScript();
            var root = string.IsNullOrEmpty(json) ? null : CineJson.Parse(json);
            if (root == null) { Debug.LogWarning(ResourceName + ".json is missing or could not be read"); return s; }
            var cast = CineJson.Obj(root, "cast");
            if (cast != null)
                foreach (var kv in cast)
                    s.Cast[kv.Key] = new SceneCast { Id = kv.Key, Name = CineJson.Str(kv.Value, "name") ?? "", Role = CineJson.Str(kv.Value, "role") ?? "", Look = CineJson.Str(kv.Value, "look") ?? "" };
            var scenes = CineJson.Obj(root, "scenes");
            if (scenes != null)
                foreach (var kv in scenes)
                {
                    var d = new SceneDef { Id = kv.Key, Place = CineJson.Str(kv.Value, "place") ?? "", Title = CineJson.Str(kv.Value, "title") ?? "" };
                    var lines = CineJson.List(kv.Value, "lines");
                    if (lines != null) foreach (var o in lines) if (o is string line && line.IndexOf('|') > 0) d.Raw.Add(line);
                    if (d.Raw.Count > 0) s.Scenes[kv.Key] = d;
                }
            return s;
        }

        public bool Has(string id) { return id != null && Scenes.ContainsKey(id); }

        /// <summary>The scene's lines as the leader of this nation hears them.</summary>
        public List<SceneLine> Lines(string id, string nation)
        {
            var list = new List<SceneLine>();
            if (!Has(id)) return list;
            foreach (var raw in Scenes[id].Raw)
            {
                int bar = raw.IndexOf('|');
                string who = raw.Substring(0, bar), words = raw.Substring(bar + 1);
                int only = who.IndexOf('@'), except = who.IndexOf('!');
                if (only > 0) { if (who.Substring(only + 1) != nation) continue; who = who.Substring(0, only); }
                else if (except > 0) { if (who.Substring(except + 1) == nation) continue; who = who.Substring(0, except); }
                if (who == "me") who = nation;
                if (who == null || !Cast.TryGetValue(who, out var c)) continue;
                list.Add(new SceneLine { Who = c, Words = words });
            }
            return list;
        }
    }
}
