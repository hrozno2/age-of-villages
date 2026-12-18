using System.Reflection;
using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Buildings lane: which faction's town look (skin) a side's buildings are drawn in. The faction itself is the sim's
    /// (the factions lane adds it); the view reads it through this one accessor, so it never depends on how the sim
    /// stores it. In order: a skin forced here (tests, the shot tool), a <see cref="Source"/> wired by whoever owns the
    /// faction, a public string or int "Faction" member on the player's state or the match state if the sim has one,
    /// and otherwise <see cref="Default"/>. A match with no faction draws the Frontier Compact, today's look.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class FactionLook
    {
        public const string Compact = "compact", Saints = "saints", Kin = "kin", Dominion = "dominion";
        public const string Default = Compact;

        /// <summary>The four skins in the roadmap's order (an int faction is read as an index into this).</summary>
        public static readonly string[] All = { Compact, Saints, Kin, Dominion };

        /// <summary>Optional: the faction id of a side, wired by the faction's owner. Null or unknown ids fall through.</summary>
        public static System.Func<MatchState, int, string> Source;

        static readonly string[] forced = new string[2];
        static bool looked;
        static FieldInfo playerField, stateField;
        static PropertyInfo playerProp, stateProp;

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
            if (Source != null)
            {
                var id = Source(s, owner);
                if (Known(id)) return id;
            }
            var found = Reflected(s, owner);
            return Known(found) ? found : Default;
        }

        // A "Faction" on the player's state (a string id, or an index), or a per-side array of them on the match state.
        static string Reflected(MatchState s, int owner)
        {
            if (!looked)
            {
                looked = true;
                const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
                playerField = typeof(PlayerState).GetField("Faction", flags);
                if (playerField == null) playerProp = typeof(PlayerState).GetProperty("Faction", flags);
                stateField = typeof(MatchState).GetField("Factions", flags);
                if (stateField == null) stateProp = typeof(MatchState).GetProperty("Factions", flags);
            }
            object v = null;
            if (playerField != null) v = playerField.GetValue(s.Players[owner]);
            else if (playerProp != null) v = playerProp.GetValue(s.Players[owner]);
            else
            {
                object list = stateField != null ? stateField.GetValue(s) : stateProp != null ? stateProp.GetValue(s) : null;
                if (list is string[] ids && owner < ids.Length) v = ids[owner];
                else if (list is int[] nums && owner < nums.Length) v = nums[owner];
            }
            if (v is string str) return str;
            if (v is int n && n >= 0 && n < All.Length) return All[n];
            return null;
        }
    }
}
