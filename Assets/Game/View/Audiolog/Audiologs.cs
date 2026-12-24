using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The recordings the player hears while choosing in the menus and can go on hearing in a match: one person
    /// talking into a machine. Words in Resources/audiologs.json; voices in Resources/Audiologs/&lt;id&gt; with their
    /// sentence times in Resources/audiolog-times.json, both made beforehand by Tools/audiologs.py (the game never
    /// calls a voice service). A log with no voice yet can still be read, timed by its words.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class Audiologs
    {
        [Serializable] public sealed class Speaker { public string id = "", name = "", role = "", voice = ""; }
        [Serializable] public sealed class Log { public string id = "", who = "", title = "", place = "", text = ""; public bool open; }
        [Serializable] public sealed class Times { public string id = ""; public float length; public float[] starts = new float[0]; }
        [Serializable] sealed class File { public List<Speaker> cast = new List<Speaker>(); public List<Log> logs = new List<Log>(); }
        [Serializable] sealed class TimesFile { public List<Times> logs = new List<Times>(); }

        const string FoundKey = "audiolog.found", HeardKey = "audiolog.heard", OnKey = "audiolog.on";
        const float CharactersPerSecond = 14.5f;

        public readonly List<Log> All = new List<Log>();
        readonly Dictionary<string, Log> byId = new Dictionary<string, Log>();
        readonly Dictionary<string, Speaker> cast = new Dictionary<string, Speaker>();
        readonly Dictionary<string, Times> times = new Dictionary<string, Times>();

        static Audiologs cached;
        public static Audiologs Load()
        {
            if (cached != null) return cached;
            var a = new Audiologs();
            var words = Resources.Load<TextAsset>("audiologs");
            var f = words != null ? JsonUtility.FromJson<File>(words.text) : new File();
            foreach (var s in f.cast) a.cast[s.id] = s;
            foreach (var l in f.logs) { a.All.Add(l); a.byId[l.id] = l; }
            var t = Resources.Load<TextAsset>("audiolog-times");
            if (t != null) foreach (var x in JsonUtility.FromJson<TimesFile>(t.text).logs) a.times[x.id] = x;
            return cached = a;
        }

        public Log Get(string id) { return id != null && byId.TryGetValue(id, out var l) ? l : null; }
        public Speaker Who(Log l) { return l != null && cast.TryGetValue(l.who, out var s) ? s : null; }
        public static AudioClip Voice(Log l) { return l != null ? Resources.Load<AudioClip>("Audiologs/" + l.id) : null; }
        /// <summary>Whether a voice was recorded for this log, without loading it: only those have sentence times.</summary>
        public bool HasVoice(Log l) { return l != null && times.ContainsKey(l.id); }

        // ---------------- Captions ----------------

        /// <summary>A log's captions, a sentence or two each. Tools/audiologs.py splits the same way.</summary>
        public static List<string> Captions(string text)
        {
            var list = new List<string>();
            var line = new StringBuilder();
            foreach (var word in text.Split(' '))
            {
                if (line.Length > 0) line.Append(' ');
                line.Append(word);
                char last = word.Length > 0 ? word[word.Length - 1] : ' ';
                if ((last == '.' || last == '?' || last == '!') && line.Length >= 45) { list.Add(line.ToString()); line.Length = 0; }
            }
            if (line.Length > 0) list.Add(line.ToString());
            return list;
        }

        /// <summary>When each caption starts and how long the log runs: measured from the voice, or worked out from the words.</summary>
        public Times TimesOf(Log l, AudioClip voice)
        {
            var captions = Captions(l.text);
            if (voice != null && times.TryGetValue(l.id, out var known) && known.starts.Length == captions.Count)
                return new Times { id = l.id, length = voice.length, starts = known.starts };
            var t = new Times { id = l.id, starts = new float[captions.Count] };
            float perCharacter = voice != null ? voice.length / Mathf.Max(1, l.text.Length) : 1f / CharactersPerSecond;
            for (int i = 0; i < captions.Count; i++) { t.starts[i] = t.length; t.length += (captions[i].Length + 1) * perCharacter; }
            return t;
        }

        // ---------------- What the player has found and heard ----------------

        public bool Found(Log l) { return l != null && (l.open || Has(FoundKey, l.id)); }
        public static bool Heard(Log l) { return l != null && Has(HeardKey, l.id); }
        public static void MarkFound(Log l) { Mark(FoundKey, l.id); }
        public static void MarkHeard(Log l) { Mark(HeardKey, l.id); }

        /// <summary>The next log with a voice after this one that the player has found: one not heard yet if there is any.</summary>
        public Log Next(Log after)
        {
            int at = after != null ? All.IndexOf(after) : -1;
            Log any = null;
            for (int i = 1; i <= All.Count; i++)
            {
                var l = All[(at + i + All.Count) % All.Count];
                if (l == after || !HasVoice(l) || !Found(l)) continue;
                if (!Heard(l)) return l;
                any = any ?? l;
            }
            return any ?? after;
        }

        static bool Has(string key, string id) { return ("," + PlayerPrefs.GetString(key, "") + ",").Contains("," + id + ","); }
        static void Mark(string key, string id)
        {
            if (Has(key, id)) return;
            string s = PlayerPrefs.GetString(key, "");
            PlayerPrefs.SetString(key, s.Length == 0 ? id : s + "," + id);
        }

        /// <summary>Tests: what was found and heard, put back with <see cref="Restore"/>.</summary>
        public static string[] Keep() { return new[] { PlayerPrefs.GetString(FoundKey, ""), PlayerPrefs.GetString(HeardKey, "") }; }
        public static void Restore(string[] kept) { PlayerPrefs.SetString(FoundKey, kept[0]); PlayerPrefs.SetString(HeardKey, kept[1]); }

        /// <summary>The Audiologs setting: whether recordings start by themselves.</summary>
        public static bool On { get { return PlayerPrefs.GetInt(OnKey, 1) != 0; } }
        public static void SetOn(bool on) { PlayerPrefs.SetInt(OnKey, on ? 1 : 0); }
    }
}
