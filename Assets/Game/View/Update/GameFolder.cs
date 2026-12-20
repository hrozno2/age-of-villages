using System;
using System.Collections.Generic;
using System.IO;

namespace AgeOfVillages.View.Updates
{
    /// <summary>
    /// The folder (Mac: the app) a copy of the game lives in, and whether it is safe to swap as a whole. A copy counts
    /// as ours only with the "release.txt" that Tools/build-release.sh puts in it for a numbered release, and on
    /// Windows and Linux only when the folder holds nothing but the game: someone may have unzipped it straight into
    /// Downloads, and their other files must never move.
    /// </summary>
    public static class GameFolder
    {
        public const string Product = "AgeOfVillages", StampName = "release.txt", FilesName = "files.txt", StampHead = "Age of Villages ";

        public enum Problem { None, NotARelease, Mixed, Moved, ReadOnly }

        /// <summary>The game's own folder from Unity's dataPath (X.app/Contents on a Mac, X/AgeOfVillages_Data elsewhere).</summary>
        public static string Of(string dataPath, GameSystem system)
        {
            return string.IsNullOrEmpty(dataPath) ? null : Path.GetDirectoryName(Path.GetFullPath(dataPath).TrimEnd('/', '\\'));
        }

        public static string Streaming(string root, GameSystem system)
        {
            return system == GameSystem.Mac ? Path.Combine(root, "Contents", "Resources", "Data", "StreamingAssets") : Path.Combine(root, Product + "_Data", "StreamingAssets");
        }

        /// <summary>The program in the folder (not used on a Mac, where the app is opened).</summary>
        public static string Program(GameSystem system)
        {
            return system == GameSystem.Windows ? Product + ".exe" : system == GameSystem.Linux ? Product + ".x86_64" : "";
        }

        /// <summary>Why this is not a whole copy of release <paramref name="version"/> and nothing else, or null when it is.</summary>
        public static string NotTheGame(string root, GameSystem system, GameVersion version, out Problem problem)
        {
            problem = Problem.NotARelease;
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return "no such folder";
            if (Directory.GetParent(root) == null) return "the top of a disk";
            if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0) return "a link";
            string stamp = Path.Combine(Streaming(root, system), StampName);
            if (!File.Exists(stamp) || new FileInfo(stamp).Length > 200 || File.ReadAllText(stamp).Trim() != StampHead + version) return "no release stamp for " + version;
            if (system == GameSystem.Mac)
            {
                if (!root.EndsWith(".app", StringComparison.OrdinalIgnoreCase)) return "not an app";
                if (!File.Exists(Path.Combine(root, "Contents", "Info.plist"))) return "no Info.plist";
                string programs = Path.Combine(root, "Contents", "MacOS");
                if (!Directory.Exists(programs) || Directory.GetFiles(programs).Length == 0) return "no program";
                if (!File.Exists(Path.Combine(root, "Contents", "Resources", "Data", "globalgamemanagers"))) return "no game data";
                foreach (var one in Directory.GetFileSystemEntries(root))
                    if (Path.GetFileName(one) != "Contents" && Path.GetFileName(one) != ".DS_Store") { problem = Problem.Mixed; return "something else in the app: " + Path.GetFileName(one); }
            }
            else
            {
                if (!File.Exists(Path.Combine(root, Program(system)))) return "no program";
                if (!File.Exists(Path.Combine(root, Product + "_Data", "globalgamemanagers"))) return "no game data";
                var ours = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    Program(system), Product + "_Data", "UnityPlayer.dll", "UnityPlayer.so", "UnityCrashHandler64.exe", "MonoBleedingEdge", "D3D12",
                    ".DS_Store", "desktop.ini", "Thumbs.db", ".directory",
                };
                // The build's own list of what it put beside the program.
                string list = Path.Combine(Streaming(root, system), FilesName);
                if (File.Exists(list)) foreach (var line in File.ReadAllLines(list)) if (line.Trim().Length > 0) ours.Add(line.Trim());
                foreach (var one in Directory.GetFileSystemEntries(root))
                    if (!ours.Contains(Path.GetFileName(one))) { problem = Problem.Mixed; return "something else in the folder: " + Path.GetFileName(one); }
            }
            problem = Problem.None;
            return null;
        }

        /// <summary>Whether the running copy may be swapped, and if not, why.</summary>
        public static Problem Check(string root, GameSystem system, GameVersion version, out string why)
        {
            why = null;
            try
            {
                // macOS runs an app opened straight from a download from a random read-only place.
                if (system == GameSystem.Mac && root != null && root.Contains("/AppTranslocation/")) { why = "translocated"; return Problem.Moved; }
                why = NotTheGame(root, system, version, out var problem);
                if (why != null) return problem;
                // Swapping renames the folder, which needs its parent to be writable.
                string probe = Path.Combine(Path.GetDirectoryName(root), "." + Product + "-update-test-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(probe);
                Directory.Delete(probe);
                return Problem.None;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                why = e.Message;
                return Problem.ReadOnly;
            }
        }

        /// <summary>The unpacked game: the one app on a Mac, the folder itself elsewhere. Throws when it is not release <paramref name="version"/>.</summary>
        public static string Unpacked(string folder, GameSystem system, GameVersion version)
        {
            string root = folder;
            if (system == GameSystem.Mac)
            {
                var apps = Directory.GetDirectories(folder, "*.app");
                if (apps.Length != 1) throw new IOException("the archive holds " + apps.Length + " apps");
                root = apps[0];
            }
            string why = NotTheGame(root, system, version, out _);
            if (why != null) throw new IOException("the unpacked game is not right: " + why);
            return root;
        }
    }
}
