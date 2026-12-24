using System;

namespace AgeOfVillages.Sim
{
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
}
