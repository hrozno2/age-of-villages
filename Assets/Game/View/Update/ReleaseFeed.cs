using System;

namespace AgeOfVillages.View.Updates
{
    // The few fields read from GitHub's "latest release" answer; the names are GitHub's.
    [Serializable]
    public sealed class ReleaseInfo
    {
        public string tag_name = "";
        public bool draft, prerelease;
        public ReleaseAsset[] assets = new ReleaseAsset[0];
    }

    [Serializable]
    public sealed class ReleaseAsset
    {
        public string name = "", browser_download_url = "", digest = "", state = "";
        public long size;
    }

    /// <summary>A newer release of the game for this system, with everything needed to check the download.</summary>
    public sealed class UpdateOffer
    {
        public GameVersion Version;
        public string FileName;
        public Uri Url;
        public long Size;
        /// <summary>64 lower-case hex digits.</summary>
        public string Sha256;
    }

    /// <summary>Where updates come from, and which file of a release (if any) this copy of the game should take.</summary>
    public static class ReleaseFeed
    {
        public const string Repository = "hrozno2/age-of-villages";
        /// <summary>Where versions up to 0.3.1 look. Tools/publish-playtest.sh puts every release there too, so that they find their way.</summary>
        public const string OldRepository = "hrozno2/age-of-villages-playtest";
        public const string Latest = "https://api.github.com/repos/" + Repository + "/releases/latest";
        /// <summary>The page a player is sent to; fixed here, never taken from an answer.</summary>
        public const string Page = "https://github.com/" + Repository + "/releases/latest";
        public const long MaxSize = 600L * 1024 * 1024;

        public static bool FeedHost(Uri u) { return Secure(u) && u.Host == "api.github.com"; }

        public static bool DownloadHost(Uri u)
        {
            return Secure(u) && (u.Host == "github.com" || u.Host == "objects.githubusercontent.com" || u.Host == "release-assets.githubusercontent.com");
        }

        static bool Secure(Uri u) { return u != null && u.IsAbsoluteUri && u.Scheme == "https" && u.IsDefaultPort && u.UserInfo.Length == 0; }

        public static string FileName(GameVersion version, GameSystem system)
        {
            return "AgeOfVillages-" + version + (system == GameSystem.Mac ? "-mac.zip" : system == GameSystem.Windows ? "-windows.zip" : "-linux.zip");
        }

        /// <summary>
        /// The update to take, or null with the reason. <paramref name="newer"/> is set when a newer release exists at
        /// all, even one whose file cannot be used (no digest, wrong address, too large). Only a test names another repository.
        /// </summary>
        public static UpdateOffer Choose(ReleaseInfo release, GameVersion current, GameSystem system, out GameVersion? newer, out string why, string repository = Repository)
        {
            newer = null;
            if (release == null) { why = "no release"; return null; }
            if (release.draft || release.prerelease) { why = "a draft or pre-release"; return null; }
            if (!GameVersion.TryParseTag(release.tag_name, out var version)) { why = "the tag is not vX.Y.Z"; return null; }
            if (version.CompareTo(current) <= 0) { why = "nothing newer"; return null; }
            newer = version;
            string name = FileName(version, system);
            ReleaseAsset asset = null;
            foreach (var a in release.assets ?? new ReleaseAsset[0])
            {
                if (a == null || a.name != name) continue;
                if (asset != null) { why = "two files named " + name; return null; }
                asset = a;
            }
            if (asset == null) { why = "no file named " + name; return null; }
            if (asset.state != "uploaded") { why = name + " is not fully uploaded"; return null; }
            if (asset.size <= 0 || asset.size > MaxSize) { why = name + " has an unusable size"; return null; }
            string sha = Sha256(asset.digest);
            if (sha == null) { why = name + " has no sha256 digest"; return null; }
            if (!Uri.TryCreate(asset.browser_download_url, UriKind.Absolute, out var url) || !DownloadHost(url)
                || url.AbsolutePath != "/" + repository + "/releases/download/v" + version + "/" + name)
            { why = name + " is at an unexpected address"; return null; }
            why = null;
            return new UpdateOffer { Version = version, FileName = name, Url = url, Size = asset.size, Sha256 = sha };
        }

        /// <summary>The hex digits of "sha256:...", or null for anything else.</summary>
        public static string Sha256(string digest)
        {
            const string head = "sha256:";
            if (digest == null || digest.Length != head.Length + 64 || !digest.StartsWith(head, StringComparison.Ordinal)) return null;
            string hex = digest.Substring(head.Length).ToLowerInvariant();
            foreach (char c in hex) if (!(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f')) return null;
            return hex;
        }
    }
}
