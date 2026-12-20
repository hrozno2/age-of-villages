using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace AgeOfVillages.View.Updates
{
    /// <summary>
    /// Unpacks a downloaded release into a new, empty folder. Every entry is checked before anything is written: no
    /// absolute paths, no "..", no names Windows reads as something else, nothing twice, and links (Mac only) that
    /// stay inside the folder.
    /// </summary>
    public static class UpdateUnpack
    {
        public const long MaxUnpacked = 4L * 1024 * 1024 * 1024;
        const int MaxEntries = 50000;

        public static void Unpack(string zip, string folder, GameSystem system)
        {
            if (Directory.Exists(folder) || File.Exists(folder)) throw new IOException("the folder to unpack into is already there");
            using (var archive = ZipFile.OpenRead(zip))
            {
                var links = Check(archive, system);
                Directory.CreateDirectory(folder);
                if (system != GameSystem.Mac) { Extract(archive, folder); return; }
                // ditto keeps the app's executable bits and links.
                Ditto(zip, folder);
                CheckLinks(folder, "", links);
            }
        }

        /// <summary>The links in the archive, by path. Throws when any entry is not safe to unpack.</summary>
        public static HashSet<string> Check(ZipArchive archive, GameSystem system)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var links = new HashSet<string>(StringComparer.Ordinal);
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            if (archive.Entries.Count == 0 || archive.Entries.Count > MaxEntries) throw new IOException("unusable archive: " + archive.Entries.Count + " entries");
            foreach (var e in archive.Entries)
            {
                string why = BadName(e.FullName);
                if (why != null) throw new IOException("unsafe path in the archive (" + why + "): " + e.FullName);
                string path = e.FullName.TrimEnd('/');
                if (!seen.Add(path)) throw new IOException("twice in the archive: " + path);
                if (e.Length < 0 || (total += e.Length) > MaxUnpacked) throw new IOException("the archive unpacks to too much");
                int kind = (e.ExternalAttributes >> 16) & 0xF000; // the Unix file type, 0 when not recorded
                if (kind == 0xA000)
                {
                    if (system != GameSystem.Mac) throw new IOException("a link in the archive: " + path);
                    string target = Target(e);
                    if (!LinkStaysInside(path, target)) throw new IOException("a link out of the folder: " + path + " -> " + target);
                    links.Add(path);
                }
                else if (kind != 0 && kind != 0x8000 && kind != 0x4000) throw new IOException("not a file or folder: " + path);
                if (!e.FullName.EndsWith("/", StringComparison.Ordinal)) files.Add(path);
            }
            // Nothing may be written through a link (or "inside" a file).
            foreach (var path in seen)
                for (int at = path.IndexOf('/'); at > 0; at = path.IndexOf('/', at + 1))
                    if (files.Contains(path.Substring(0, at))) throw new IOException("a path through a file or link: " + path);
            return links;
        }

        static string Target(ZipArchiveEntry e)
        {
            if (e.Length > 1024) throw new IOException("a link with too long a target: " + e.FullName);
            using (var s = e.Open())
            using (var r = new StreamReader(s, new UTF8Encoding(false, true))) return r.ReadToEnd();
        }

        /// <summary>Why an entry's path may not be unpacked, or null when it is fine.</summary>
        public static string BadName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 1024) return "length";
            if (name[0] == '/') return "absolute";
            foreach (char c in name)
                if (c < ' ' || c == 127 || c == '\\' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|') return "character";
            var parts = (name[name.Length - 1] == '/' ? name.Substring(0, name.Length - 1) : name).Split('/');
            foreach (var p in parts)
            {
                if (p.Length == 0) return "empty part";
                if (p == "." || p == "..") return "dots";
                if (p[p.Length - 1] == '.' || p[p.Length - 1] == ' ') return "ending";
                string stem = p.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
                if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL"
                    || stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) && char.IsDigit(stem[3])) return "reserved name";
            }
            return null;
        }

        /// <summary>
        /// Whether a link at <paramref name="path"/> can only lead inside: ".." only at the start of its target, and no
        /// more of them than the folders the link is in. (A ".." after a name could climb out through another link.)
        /// </summary>
        public static bool LinkStaysInside(string path, string target)
        {
            if (string.IsNullOrEmpty(target) || target[0] == '/' || target.IndexOf('\\') >= 0 || target.IndexOf('\0') >= 0) return false;
            int depth = path.Split('/').Length - 1;
            bool named = false;
            foreach (var p in target.Split('/'))
            {
                if (p.Length == 0 || p == ".") continue;
                if (p != "..") { named = true; continue; }
                if (named || --depth < 0) return false;
            }
            return true;
        }

        static void Extract(ZipArchive archive, string folder)
        {
            string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
            var buffer = new byte[81920];
            foreach (var e in archive.Entries)
            {
                string to = Path.GetFullPath(Path.Combine(root, e.FullName.Replace('/', Path.DirectorySeparatorChar)));
                if (!to.StartsWith(root, StringComparison.Ordinal)) throw new IOException("unsafe path in the archive: " + e.FullName);
                if (e.FullName.EndsWith("/", StringComparison.Ordinal)) { Directory.CreateDirectory(to); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                using (var from = e.Open())
                using (var file = new FileStream(to, FileMode.CreateNew, FileAccess.Write))
                {
                    long got = 0;
                    for (int n; (n = from.Read(buffer, 0, buffer.Length)) > 0;)
                    {
                        if ((got += n) > e.Length) throw new IOException("larger than the archive says: " + e.FullName);
                        file.Write(buffer, 0, n);
                    }
                    if (got != e.Length) throw new IOException("shorter than the archive says: " + e.FullName);
                }
            }
        }

        static void Ditto(string zip, string folder)
        {
            // Names relative to their own folder, so no path needs quoting. "./" keeps a name from reading as an option.
            string at = Path.GetDirectoryName(Path.GetFullPath(zip));
            if (Path.GetDirectoryName(Path.GetFullPath(folder)) != at) throw new IOException("the archive and the new folder must be side by side");
            string from = Path.GetFileName(zip), to = Path.GetFileName(folder);
            foreach (char c in from + to) if (!(char.IsLetterOrDigit(c) && c < 128) && c != '-' && c != '.' && c != '_') throw new IOException("unexpected file name");
            using (var p = Process.Start(new ProcessStartInfo("/usr/bin/ditto", "-x -k ./" + from + " ./" + to) { WorkingDirectory = at, UseShellExecute = false, CreateNoWindow = true }))
            {
                if (!p.WaitForExit(180000)) { try { p.Kill(); } catch (Exception) { } throw new IOException("unpacking took too long"); }
                if (p.ExitCode != 0) throw new IOException("ditto could not unpack the archive (" + p.ExitCode + ")");
            }
        }

        // What is on disk may only have the links the check approved.
        static void CheckLinks(string folder, string inside, HashSet<string> allowed)
        {
            foreach (var one in Directory.GetFileSystemEntries(folder))
            {
                string path = inside + Path.GetFileName(one);
                var a = File.GetAttributes(one);
                if ((a & FileAttributes.ReparsePoint) != 0) { if (!allowed.Contains(path)) throw new IOException("an unexpected link: " + path); }
                else if ((a & FileAttributes.Directory) != 0) CheckLinks(one, path + "/", allowed);
            }
        }
    }
}
