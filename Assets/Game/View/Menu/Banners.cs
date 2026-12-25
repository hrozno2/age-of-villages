using System.Text;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The owner's decisions (23 Dec): a faction is look only. The player types their outfit's name and picks one of a
    /// few logos (drawn in code, <see cref="FactionArt"/>); the rival gets a name and logo drawn from the seed. None of
    /// it reaches the rules: the match plays no faction. The match's two banners are kept here for the HUD, the
    /// scoreboard and the loading screen, and the logo picks the town look its buildings are drawn in.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Banners
    {
        /// <summary>The logos, in the picker's order; the first four are the old factions' marks.</summary>
        public static readonly string[] Logos = { FactionArt.Compact, FactionArt.Saints, FactionArt.Kin, FactionArt.Dominion, FactionArt.Horseshoe, FactionArt.Cactus };
        static readonly string[] LogoNames = { "Star", "Gear", "Sun", "Wheel", "Horseshoe", "Cactus" };
        // The town look each logo's buildings are drawn in (the four skins there are).
        static readonly string[] Skins = { FactionLook.Compact, FactionLook.Saints, FactionLook.Kin, FactionLook.Dominion, FactionLook.Kin, FactionLook.Saints };

        public const int MaxName = 20;
        public const string DefaultName = "The Homesteaders";
        static readonly string[] RivalNames = { "The Dry Creek Boys", "Coyote Gang", "Red Mesa Company", "The Iron Riders", "Dust Devils", "The Long Shadows", "Rattlesnake Ridge", "The Gravel Saints" };

        public const string NameKey = "skirmish.banner", LogoKey = "skirmish.logo";

        /// <summary>The match playing now, by player: names and logos; empty when the match has none (tests, a save).</summary>
        static readonly string[] names = { "", "" }, logos = { "", "" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Clear(); }

        public static void Clear() { names[0] = names[1] = logos[0] = logos[1] = ""; }

        /// <summary>A typed name as the game keeps it: letters and single spaces only, at most <see cref="MaxName"/>; "" when nothing is left.</summary>
        public static string Clean(string typed)
        {
            var sb = new StringBuilder();
            if (typed != null)
                foreach (char c in typed)
                {
                    if (sb.Length >= MaxName) break;
                    if (char.IsLetter(c)) sb.Append(c);
                    else if (c == ' ' && sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
                }
            return sb.ToString().Trim();
        }

        /// <summary>The name shown: the cleaned one, or the default when it is empty.</summary>
        public static string NameOr(string typed) { string n = Clean(typed); return n.Length > 0 ? n : DefaultName; }

        /// <summary>A known logo id, else the first.</summary>
        public static string Logo(string id) { return System.Array.IndexOf(Logos, id) >= 0 ? id : Logos[0]; }

        public static string LogoName(string id) { int i = System.Array.IndexOf(Logos, id); return i >= 0 ? LogoNames[i] : LogoNames[0]; }

        public static string Skin(string logo) { int i = System.Array.IndexOf(Logos, logo); return i >= 0 ? Skins[i] : null; }

        /// <summary>The rival's name and logo for a seed: the same seed, the same rival; never the player's logo.</summary>
        public static void Rival(int seed, string mine, out string name, out string logo)
        {
            uint u = (uint)seed;
            name = RivalNames[(int)(u % (uint)RivalNames.Length)];
            int at = (int)((u / 7u) % (uint)Logos.Length);
            if (Logos[at] == Logo(mine)) at = (at + 1) % Logos.Length;
            logo = Logos[at];
        }

        /// <summary>Sets the match's banners: the human side's and the other's.</summary>
        public static void Set(int humanPlayer, string myName, string myLogo, string rivalName, string rivalLogo)
        {
            int me = humanPlayer == 1 ? 1 : 0;
            names[me] = myName ?? ""; logos[me] = myLogo ?? "";
            names[1 - me] = rivalName ?? ""; logos[1 - me] = rivalLogo ?? "";
        }

        /// <summary>At match start: the skirmish setup's banners, or none.</summary>
        public static void ForMatch(SkirmishSetup setup, int humanPlayer)
        {
            Clear();
            if (setup == null || string.IsNullOrEmpty(setup.PlayerLogo)) return;
            Set(humanPlayer, setup.PlayerBanner, setup.PlayerLogo, setup.RivalBanner, setup.RivalLogo);
        }

        /// <summary>A side's name, or null when the match has none.</summary>
        public static string NameOf(int player) { return player >= 0 && player < 2 && names[player].Length > 0 ? names[player] : null; }

        /// <summary>A side's logo, or null when the match has none.</summary>
        public static string LogoOf(int player) { return player >= 0 && player < 2 && logos[player].Length > 0 ? logos[player] : null; }

        /// <summary>Written in a LAN line: "logo:name" ("" for none).</summary>
        public static string Write(int player) { return LogoOf(player) == null ? "" : LogoOf(player) + ":" + (NameOf(player) ?? ""); }

        /// <summary>Reads "logo:name" as another machine or a save wrote it; false when the game has no such logo.</summary>
        public static bool Parse(string text, out string logo, out string name)
        {
            text = text ?? "";
            int colon = text.IndexOf(':');
            logo = colon < 0 ? text : text.Substring(0, colon);
            name = NameOr(colon < 0 ? "" : text.Substring(colon + 1));
            return System.Array.IndexOf(Logos, logo) >= 0;
        }

        /// <summary>Reads a side's "logo:name" (a LAN line) into the match's banners.</summary>
        public static void Read(int player, string text)
        {
            if (player < 0 || player > 1 || !Parse(text, out string logo, out string name)) return;
            logos[player] = logo;
            names[player] = name;
        }
    }
}
