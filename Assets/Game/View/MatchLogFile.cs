using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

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
        readonly List<string> sending = new List<string>(); // the lines the task under way appends
        Task<bool> writing;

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

        /// <summary>Appends what is pending, now.</summary>
        public void Flush()
        {
            if (writing != null) Settle();
            if (Path != null && pending.Count > 0 && Append(Path, pending)) pending.Clear();
        }

        /// <summary>The same on another thread (a slow disk must not hold up a frame); skipped while the last one is under way.</summary>
        public void FlushSoon()
        {
            if (writing != null) { if (!writing.IsCompleted) return; Settle(); }
            if (Path == null || pending.Count == 0) return;
            sending.AddRange(pending);
            pending.Clear();
            string path = Path;
            writing = Task.Run(() => Append(path, sending));
        }

        // Waits for the task; lines it could not write go out with the next flush.
        void Settle()
        {
            bool done = writing.Result;
            writing = null;
            if (!done) pending.InsertRange(0, sending);
            sending.Clear();
        }

        static bool Append(string path, List<string> lines)
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                var sb = new StringBuilder();
                foreach (var l in lines) sb.Append(l).Append('\n');
                File.AppendAllText(path, sb.ToString());
                return true;
            }
            catch (Exception) { return false; } // the log is never worth the match
        }
    }
}
