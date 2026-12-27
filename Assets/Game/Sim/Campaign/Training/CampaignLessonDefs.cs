using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>
    /// The campaign's training section, read from campaign-training.json: a small map of its own (nations, regions) laid
    /// over the campaign's own rules, terrains, specials and temperaments, and the chapters played on it.
    /// </summary>
    public sealed class CampaignLessonDefs
    {
        public const int MaxWords = 12;

        public CampaignDefs Map;
        public string Player = "";
        public readonly List<ChapterDef> Chapters = new List<ChapterDef>();
        public readonly Dictionary<string, string> Names = new Dictionary<string, string>(), Blurbs = new Dictionary<string, string>();
        /// <summary>What the map's finds are, by region id: a title and a text.</summary>
        public readonly Dictionary<string, string> Finds = new Dictionary<string, string>(), FindTexts = new Dictionary<string, string>();

        public ChapterDef Find(string id) { foreach (var c in Chapters) if (c.Id == id) return c; return null; }

        /// <summary>Both files' texts: the campaign's own numbers, and the training's map and chapters.</summary>
        public static CampaignLessonDefs Parse(string campaign, string training)
        {
            var root = JsonNode.Parse(campaign);
            var mine = JsonNode.Parse(training);
            var d = new CampaignLessonDefs { Player = mine.StringOr("player", "") };
            // The training's map stands in for the campaign's; everything it does not name is the campaign's.
            var joined = new JsonNode { Type = JsonNode.Kind.Object };
            for (int i = 0; i < root.Keys.Count; i++)
            {
                string key = root.Keys[i];
                if (key == "story" || key == "treasures" || key == "battles" || key == "deals" || key == "heroes") continue; // these name the campaign's own regions
                joined.Keys.Add(key);
                joined.Items.Add(mine[key] ?? root.Items[i]);
            }
            d.Map = CampaignDefs.From(joined);
            foreach (var t in List(mine, "territories"))
            {
                string id = t.StringOr("id", "");
                d.Names[id] = t.StringOr("name", id);
                d.Blurbs[id] = t.StringOr("blurb", "");
                if (t.StringOr("find", "").Length > 0) { d.Finds[id] = t.StringOr("find", ""); d.FindTexts[id] = t.StringOr("findText", ""); }
            }
            foreach (var n in List(mine, "chapters"))
            {
                var c = new ChapterDef
                {
                    Id = n.StringOr("id", ""), Number = n.IntOr("number", 0), Name = n.StringOr("name", ""), Concept = n.StringOr("concept", ""),
                    Done = n.StringOr("done", ""), Setup = n.Strings("setup"), Unlock = n.Strings("unlock"),
                };
                foreach (var s in List(n, "steps"))
                    c.Steps.Add(new LessonStep
                    {
                        Id = s.StringOr("id", ""), Part = s.StringOr("part", ""), Line = s.StringOr("line", ""), Hint = s.StringOr("hint", ""),
                        After = s.StringOr("after", ""), Wrong = s.StringOr("wrong", ""), Point = s.StringOr("point", ""), Region = s.StringOr("region", ""),
                        Unlock = s.Strings("unlock"), Close = s.Strings("close"), Start = s.Strings("start"), Raids = s.Strings("raids"), EachTurn = s.BoolOr("eachTurn", false),
                        Until = TrainingTerm.ParseAll(s.StringOr("until", "")), Fail = TrainingTerm.ParseAll(s.StringOr("fail", "")),
                    });
                d.Chapters.Add(c);
            }
            return d;
        }

        static IEnumerable<JsonNode> List(JsonNode n, string key)
        {
            var a = n[key];
            return a == null ? (IEnumerable<JsonNode>)new JsonNode[0] : a.Items;
        }

        /// <summary>One message per fault in the chapters.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            var ids = new HashSet<string>();
            foreach (var c in Chapters)
            {
                if (c.Id.Length == 0 || !ids.Add(c.Id)) errors.Add(c.Id + ": missing or repeated id");
                if (c.Steps.Count == 0) errors.Add(c.Id + ": no steps");
                Words(c.Done, c.Id + ".done", errors);
                foreach (var a in c.Setup) Known(a, CampaignLesson.Actions, c.Id + ".setup", errors);
                var steps = new HashSet<string>();
                foreach (var s in c.Steps)
                {
                    string at = c.Id + "." + s.Id;
                    if (!steps.Add(s.Id)) errors.Add(at + ": repeated step");
                    if (s.Part != "idea" && s.Part != "details" && s.Part != "alone") errors.Add(at + ": part '" + s.Part + "'");
                    if (s.Line.Length == 0) errors.Add(at + ": no line");
                    if (s.Until.Length == 0) errors.Add(at + ": no result ends it");
                    Words(s.Line, at + ".line", errors); Words(s.Hint, at + ".hint", errors); Words(s.After, at + ".after", errors); Words(s.Wrong, at + ".wrong", errors);
                    foreach (var t in s.Until) Term(t, CampaignLesson.Results, at + ".until", errors);
                    foreach (var t in s.Fail) Term(t, CampaignLesson.Results, at + ".fail", errors);
                    foreach (var a in s.Start) Known(a, CampaignLesson.Actions, at + ".start", errors);
                    foreach (var r in s.Raids)
                    {
                        var t = TrainingTerm.Parse(r);
                        if (Map.Faction(t.Word) < 0 || Map.Territory(t.Text(0)) < 0 || t.Int(1) <= 0) errors.Add(at + ".raids: '" + r + "'");
                    }
                    if (s.Region.Length > 0 && Map.Territory(s.Region) < 0) errors.Add(at + ": region '" + s.Region + "'");
                }
            }
            return errors;
        }

        void Known(string text, string[] words, string where, List<string> errors) { Term(TrainingTerm.Parse(text), words, where, errors); }

        // The word is one the runner knows, and what it names is on the map.
        void Term(TrainingTerm t, string[] words, string where, List<string> errors)
        {
            if (Array.IndexOf(words, t.Word) < 0) { errors.Add(where + ": '" + t.Word + "'"); return; }
            foreach (var a in t.Args)
                if (!int.TryParse(a, out _) && a != "none" && a != "all" && Map.Faction(a) < 0 && Map.Territory(a) < 0) errors.Add(where + ": " + t.Word + " names '" + a + "'");
        }

        static void Words(string line, string where, List<string> errors)
        {
            int n = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            if (n > MaxWords) errors.Add(where + ": " + n + " words, " + MaxWords + " at most");
        }
    }

    /// <summary>One chapter: one concept in three parts (the idea, its details, a small task alone).</summary>
    public sealed class ChapterDef
    {
        public string Id = "", Name = "", Concept = "", Done = "";
        public int Number;
        public string[] Setup = new string[0], Unlock = new string[0];
        public readonly List<LessonStep> Steps = new List<LessonStep>();
    }

    public sealed class LessonStep
    {
        /// <summary>The line; the clearer one after a while of nothing; the one over the result; the one when the scene is played again.</summary>
        public string Id = "", Part = "", Line = "", Hint = "", After = "", Wrong = "";
        /// <summary>The panel or button to point at (names joined by "|", the first on screen), and the region to light up.</summary>
        public string Point = "", Region = "";
        public string[] Unlock = new string[0], Close = new string[0], Start = new string[0];
        /// <summary>Marches that come when the player ends the turn, as "nation region seed".</summary>
        public string[] Raids = new string[0];
        /// <summary>A long step: "the same turn again" is the latest turn, not the step's first.</summary>
        public bool EachTurn;
        public TrainingTerm[] Until = new TrainingTerm[0], Fail = new TrainingTerm[0];
    }
}
