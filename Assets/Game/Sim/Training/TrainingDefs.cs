using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // The tutorial missions, read from Resources/training.json (its own file; see TrainingLoader in the view). A mission
    // is the normal match on a small stage: the map, the town, the gangs and the steps are data, the rules are the game's.

    [Serializable]
    public class TrainingRules
    {
        public List<MissionDef> missions;
    }

    /// <summary>One tutorial mission: one concept in three parts (the idea, its details, a small task alone).</summary>
    [Serializable]
    public class MissionDef
    {
        public string id, name;
        /// <summary>The one thing it teaches, for the mission list.</summary>
        public string concept;
        /// <summary>The closing line, once every step is done.</summary>
        public string done;
        public int number, seed;
        /// <summary>The build path a mission on builds plays (a path id of the first hero), for the names in its lines.</summary>
        public string build;
        /// <summary>A slot kept for a mission that cannot be made yet: no steps, and never shown in the menu.</summary>
        public bool slot;
        /// <summary>A battle of the campaign's training: played from its map, never in the tutorial's list.</summary>
        public bool hidden;
        /// <summary>A lesson not ready yet: in the list as "coming soon", and never started from it or picked as the next one.</summary>
        public bool soon;
        /// <summary>The lane towers standing at the start, as "owner tier x y"; no others are built.</summary>
        public List<string> towers;
        /// <summary>Actions run once when the match is made (see <see cref="TrainingSystem"/>).</summary>
        public List<string> setup;
        /// <summary>What is on screen from the start (see <see cref="StepDef.unlock"/>).</summary>
        public List<string> unlock;
        /// <summary>Actions run again every few seconds while a step waits for the player, so nobody runs out of food or
        /// of what the step needs; a step with its own list uses that one.</summary>
        public List<string> keep;
        public List<StepDef> steps;
    }

    /// <summary>One step: a line, what to point at, what it unlocks, and the result in the game that ends it.</summary>
    [Serializable]
    public class StepDef
    {
        public string id;
        /// <summary>"idea", "details" or "alone".</summary>
        public string part;
        /// <summary>What the deputy says; the clearer line after a while of nothing; and the line shown over the result.</summary>
        public string line, hint, after;
        /// <summary>The panel or button to point at ("ui:hero-focuses"), and the spot on the ground ("ground 34 34",
        /// "ghost sheriff 18 10", "arrow 20 20 34 34").</summary>
        public string point, world;
        /// <summary>Panels ("ui:hero-panel"), orders ("order:focus") and buildings ("build:sheriff") this step adds to the
        /// screen; they stay for the rest of the mission. Anything never unlocked is hidden, and its order is refused.</summary>
        public List<string> unlock;
        /// <summary>What this step takes off the screen again, so a stray order cannot spoil its scene.</summary>
        public List<string> close;
        /// <summary>Actions run when the step begins; on a repeat they run again.</summary>
        public List<string> start;
        /// <summary>This step's own <see cref="MissionDef.keep"/>.</summary>
        public List<string> keep;
        /// <summary>The result that ends the step: terms joined by " &amp; ", every one of them true at once.</summary>
        public string until;
        /// <summary>The result that repeats the scene, and the step it goes back to (this one when left out).</summary>
        public string fail, back;
        /// <summary>Another way the step may end well: a fight meant to be lost that somebody wins all the same.</summary>
        public string or;
        /// <summary>Ticks the result stays on screen before the next step.</summary>
        public int linger;
        /// <summary>The clock waits until the player gives an order.</summary>
        public bool hold;
        /// <summary>Quick time while nothing is asked of the player (a match speed, 0 for the normal one).</summary>
        public int fast;

        [NonSerialized] internal TrainingTerm[] untilTerms, orTerms, failTerms;
    }

    /// <summary>One parsed term of a result, or one action: a word and its arguments.</summary>
    public sealed class TrainingTerm
    {
        public string Word;
        public string[] Args;

        public int Int(int i, int fallback = 0)
        {
            return i < Args.Length && int.TryParse(Args[i], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int v) ? v : fallback;
        }

        public string Text(int i) { return i < Args.Length ? Args[i] : ""; }

        public static TrainingTerm Parse(string text)
        {
            var parts = (text ?? "").Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var t = new TrainingTerm { Word = parts.Length > 0 ? parts[0] : "", Args = new string[Math.Max(0, parts.Length - 1)] };
            for (int i = 1; i < parts.Length; i++) t.Args[i - 1] = parts[i];
            return t;
        }

        public static TrainingTerm[] ParseAll(string text)
        {
            if (string.IsNullOrEmpty(text)) return new TrainingTerm[0];
            var parts = text.Split('&');
            var all = new TrainingTerm[parts.Length];
            for (int i = 0; i < parts.Length; i++) all[i] = Parse(parts[i]);
            return all;
        }
    }

    public static class TrainingDefs
    {
        public const int MaxWords = 12;

        public static MissionDef Find(GameDefs d, string id)
        {
            if (d.training == null || d.training.missions == null || string.IsNullOrEmpty(id)) return null;
            foreach (var m in d.training.missions) if (m.id == id && !m.slot) return m;
            return null;
        }

        /// <summary>One message per fault: an unknown word, a step without a result, a line over twelve words.</summary>
        public static List<string> Validate(TrainingRules r, GameDefs d)
        {
            var errors = new List<string>();
            if (r == null || r.missions == null) { errors.Add("training: no missions"); return errors; }
            var ids = new HashSet<string>();
            foreach (var m in r.missions)
            {
                string at = "training." + m.id;
                if (string.IsNullOrEmpty(m.id) || !ids.Add(m.id)) errors.Add(at + ": missing or repeated id");
                if (m.slot) { if (m.steps != null && m.steps.Count > 0) errors.Add(at + ": a slot has no steps"); continue; }
                if (m.steps == null || m.steps.Count == 0) { errors.Add(at + ": no steps"); continue; }
                Words(m.done, at + ".done", errors);
                foreach (var a in m.setup ?? new List<string>()) Action(a, d, at + ".setup", errors);
                foreach (var a in m.keep ?? new List<string>()) Action(a, d, at + ".keep", errors);
                var steps = new HashSet<string>();
                foreach (var s in m.steps)
                {
                    string where = at + "." + s.id;
                    if (!steps.Add(s.id)) errors.Add(where + ": repeated step");
                    if (s.part != "idea" && s.part != "details" && s.part != "alone") errors.Add(where + ": part '" + s.part + "'");
                    Words(s.line, where + ".line", errors);
                    Words(s.hint, where + ".hint", errors);
                    Words(s.after, where + ".after", errors);
                    if (string.IsNullOrEmpty(s.line)) errors.Add(where + ": no line");
                    if (string.IsNullOrEmpty(s.until)) errors.Add(where + ": no result ends it");
                    foreach (var t in TrainingTerm.ParseAll(s.until)) if (Array.IndexOf(TrainingSystem.Results, t.Word) < 0) errors.Add(where + ": result '" + t.Word + "'");
                    foreach (var t in TrainingTerm.ParseAll(s.fail)) if (Array.IndexOf(TrainingSystem.Results, t.Word) < 0) errors.Add(where + ": fail '" + t.Word + "'");
                    foreach (var a in s.keep ?? new List<string>()) Action(a, d, where + ".keep", errors);
                    foreach (var a in s.start ?? new List<string>()) Action(a, d, where + ".start", errors);
                }
                foreach (var s in m.steps)
                    if (!string.IsNullOrEmpty(s.back) && !steps.Contains(s.back)) errors.Add(at + "." + s.id + ": goes back to '" + s.back + "'");
            }
            return errors;
        }

        static void Action(string a, GameDefs d, string where, List<string> errors)
        {
            var t = TrainingTerm.Parse(a);
            if (Array.IndexOf(TrainingSystem.Actions, t.Word) < 0) errors.Add(where + ": action '" + a + "'");
            if ((t.Word == "shelf" || (t.Word == "hero" && t.Text(1) == "item")) && ShopSystem.ItemIndex(d, t.Text(t.Word == "shelf" ? 0 : 2)) < 0) errors.Add(where + ": no item in '" + a + "'");
            if (t.Word == "gang" && DefIndex.Unit(d, t.Text(1)) < 0) errors.Add(where + ": no unit '" + t.Text(1) + "'");
            if ((t.Word == "build" || t.Word == "raze" || t.Word == "workers") && DefIndex.Building(d, t.Text(0)) < 0 && t.Text(0) != ShopSystem.ShopId) errors.Add(where + ": no building '" + t.Text(0) + "'");
        }

        static void Words(string line, string where, List<string> errors)
        {
            if (string.IsNullOrEmpty(line)) return;
            int n = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            if (n > MaxWords) errors.Add(where + ": " + n + " words, " + MaxWords + " at most");
        }
    }
}
