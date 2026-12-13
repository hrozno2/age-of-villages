using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A match's event log on disk (JSON lines) under <see cref="SaveSlots.Root"/>/logs, one file per match named by
    /// date-time and seed. Lines are kept in memory and appended on <see cref="Flush"/>; a file without a path yet
    /// (a save being replayed) holds them until <see cref="Open"/> gives it one.
    /// </summary>
    public sealed class MatchLogFile
    {
        readonly List<string> pending = new List<string>();

        public string Path { get; private set; }

        public static string Folder { get { return System.IO.Path.Combine(SaveSlots.Root, "logs"); } }

        public static string NewPath(int seed)
        {
            string name = "match-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-seed" + seed + ".jsonl";
            string path = System.IO.Path.Combine(Folder, name);
            for (int i = 2; File.Exists(path); i++) path = System.IO.Path.Combine(Folder, name.Replace(".jsonl", "-" + i + ".jsonl"));
            return path;
        }

        public void Add(string line) { pending.Add(line); }

        public void Open(string path) { Path = path; Flush(); }

        public void Flush()
        {
            if (Path == null || pending.Count == 0) return;
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
                var sb = new StringBuilder();
                foreach (var l in pending) sb.Append(l).Append('\n');
                File.AppendAllText(Path, sb.ToString());
                pending.Clear();
            }
            catch (IOException) { } // try again on the next flush
        }
    }
}
