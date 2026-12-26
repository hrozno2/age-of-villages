using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Every people has its own name for the special buildings its factions open (a hag coven has no church, it has a Hex Hut).
    /// The names are in the data (houseRules.stream.kinds, peoples); a match's own defs carry the names of the player's people.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class PeopleNames
    {
        /// <summary>The people of the player in the match being played.</summary>
        public static string Mine { get; private set; } = StreamRaces.Human;

        static StreamKind Kind(GameDefs d, string building)
        {
            return d.houseRules == null || d.houseRules.stream == null ? null : d.houseRules.stream.kinds.Find(k => k.building != null && k.building.id == building);
        }

        static PeopleName Entry(StreamKind k, string race) { return k == null || k.peoples == null ? null : k.peoples.Find(p => p.race == race); }

        /// <summary>What this people calls the building; null when it is not one of the special ones.</summary>
        public static string Of(GameDefs d, string building, string race)
        {
            var k = Kind(d, building);
            if (k == null) return null;
            var mine = Entry(k, race);
            return mine != null ? mine.name : Plain(k);
        }

        /// <summary>The picture of the building for this people (the match's own when none is said).</summary>
        public static string Icon(GameDefs d, string building, string race = null)
        {
            var mine = Entry(Kind(d, building), race ?? Mine);
            return mine != null && !string.IsNullOrEmpty(mine.icon) ? mine.icon : building;
        }

        // The name before any people's: kept with the kind the first time it is dressed.
        static string Plain(StreamKind k) { return string.IsNullOrEmpty(k.plainName) ? k.building.name : k.plainName; }

        /// <summary>Gives these defs' buildings the names of this people.</summary>
        public static void Dress(GameDefs d, string race)
        {
            if (d.houseRules == null || d.houseRules.stream == null) return;
            foreach (var k in d.houseRules.stream.kinds)
            {
                if (k.building == null || string.IsNullOrEmpty(k.building.id)) continue;
                k.plainName = Plain(k);
                int def = DefIndex.Building(d, k.building.id);
                (def >= 0 ? d.buildings[def] : k.building).name = Of(d, k.building.id, race);
            }
        }

        /// <summary>At match start: the player's people names its buildings.</summary>
        public static void Begin(Match m, int me)
        {
            Mine = StreamRaces.Of(m.State, m.Defs, me) ?? StreamRaces.Human;
            Dress(m.Defs, Mine);
        }
    }
}
