using System;
using System.Globalization;

namespace AgeOfVillages.View.Updates
{
    public enum GameSystem { Mac, Windows, Linux }

    /// <summary>A release number, X.Y.Z and nothing else: "dev", "0.3" and "0.3.0-rc1" are not releases and never update.</summary>
    public readonly struct GameVersion : IComparable<GameVersion>
    {
        public readonly int Major, Minor, Patch;

        GameVersion(int major, int minor, int patch) { Major = major; Minor = minor; Patch = patch; }

        public static bool TryParse(string text, out GameVersion version)
        {
            version = default;
            var parts = (text ?? "").Split('.');
            if (parts.Length != 3) return false;
            var n = new int[3];
            for (int i = 0; i < 3; i++)
            {
                if (parts[i].Length == 0 || parts[i].Length > 6) return false;
                foreach (char c in parts[i]) if (c < '0' || c > '9') return false;
                n[i] = int.Parse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture);
            }
            version = new GameVersion(n[0], n[1], n[2]);
            return true;
        }

        /// <summary>A release's tag: "v0.3.0".</summary>
        public static bool TryParseTag(string tag, out GameVersion version)
        {
            version = default;
            return !string.IsNullOrEmpty(tag) && tag[0] == 'v' && TryParse(tag.Substring(1), out version);
        }

        public int CompareTo(GameVersion o)
        {
            return Major != o.Major ? Major.CompareTo(o.Major) : Minor != o.Minor ? Minor.CompareTo(o.Minor) : Patch.CompareTo(o.Patch);
        }

        public override string ToString() { return string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}", Major, Minor, Patch); }
    }
}
