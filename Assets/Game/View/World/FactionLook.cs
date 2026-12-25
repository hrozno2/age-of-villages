using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Which nation's town look (skin) a side's buildings are drawn in; it changes nothing but the picture. In order: a
    /// skin forced here (tests, the shot tool), the look of the outfit's own logo (<see cref="Banners"/>), the
    /// campaign's nation, and otherwise <see cref="Default"/>, the Frontier Compact's.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class FactionLook
    {
        public const string Compact = "compact", Saints = "saints", Kin = "kin", Dominion = "dominion";
        public const string Default = Compact;

        /// <summary>The four skins in the roadmap's order.</summary>
        public static readonly string[] All = { Compact, Saints, Kin, Dominion };

        /// <summary>The nations of the match on screen, by town (<see cref="MatchSession.Factions"/>); null without any.</summary>
        public static string[] Nations;

        static readonly string[] forced = new string[2];
        /// <summary>Draws this side in this skin whatever the sim says (null to stop).</summary>
        public static void Force(int owner, string skin)
        {
            if (owner >= 0 && owner < forced.Length) forced[owner] = Known(skin) ? skin : null;
        }

        public static void ClearForced() { forced[0] = forced[1] = null; }

        public static bool Known(string id)
        {
            for (int i = 0; i < All.Length; i++) if (All[i] == id) return true;
            return false;
        }

        /// <summary>The skin this side's buildings are drawn in.</summary>
        public static string Of(MatchState s, int owner)
        {
            if (owner >= 0 && owner < forced.Length && forced[owner] != null) return forced[owner];
            if (s == null || owner < 0 || s.Players == null || owner >= s.Players.Length) return Default;
            string id = Banners.LogoOf(owner) != null ? Banners.Skin(Banners.LogoOf(owner)) : Nation(owner);
            return Known(id) ? id : Default;
        }

        /// <summary>The nation whose town this is, or null.</summary>
        public static string Nation(int owner) { return Nations != null && owner >= 0 && owner < Nations.Length ? Nations[owner] : null; }
    }
}
