using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>How far one unit, hero or building type sees, when it is not what its kind sees.</summary>
    [System.Serializable]
    public class SightOf
    {
        public string id;
        /// <summary>Milli-tiles (9000 is nine tiles).</summary>
        public int sight;
    }

    /// <summary>What a weather does to sight while it blows, in percent of the clear day's reach.</summary>
    [System.Serializable]
    public class SightWeather
    {
        public string id;
        public int percent;
    }

    /// <summary>
    /// The fog of war's numbers (Data/Resources/sight.json), apart from defs.json because the rules do not read them
    /// yet. Reaches are in milli-tiles: a unit's is measured from where it stands, a building's from the nearest edge
    /// of its footprint.
    /// </summary>
    [System.Serializable]
    public class SightDefs
    {
        /// <summary>What soldiers, heroes, ordinary finished buildings, and towers of any sort see.</summary>
        public int unit, hero, building, tower;
        /// <summary>A building still going up, the master builder, and a supply wagon on the road.</summary>
        public int site, builder, wagon;
        public List<SightOf> units, heroes, buildings;
        public List<SightWeather> weather;

        /// <summary>What is wrong with the numbers against these defs; empty when they can be used.</summary>
        public static List<string> Validate(SightDefs sight, GameDefs d)
        {
            var errors = new List<string>();
            if (sight == null) { errors.Add("no sight numbers"); return errors; }
            if (sight.unit <= 0 || sight.hero <= 0 || sight.building <= 0 || sight.tower <= 0) errors.Add("unit, hero, building and tower must be above 0");
            if (sight.site < 0 || sight.builder < 0 || sight.wagon < 0) errors.Add("site, builder and wagon cannot be negative");
            if (sight.units != null) foreach (var u in sight.units) if (DefIndex.Unit(d, u.id) < 0 || u.sight <= 0) errors.Add("units: " + u.id);
            if (sight.heroes != null) foreach (var h in sight.heroes) if (HeroIndex(d, h.id) < 0 || h.sight <= 0) errors.Add("heroes: " + h.id);
            if (sight.buildings != null) foreach (var b in sight.buildings) if (DefIndex.Building(d, b.id) < 0 || b.sight <= 0) errors.Add("buildings: " + b.id);
            if (sight.weather != null)
                foreach (var w in sight.weather)
                {
                    bool known = false;
                    if (d.weather != null && d.weather.weather != null) foreach (var o in d.weather.weather) known |= o != null && o.id == w.id;
                    if (!known || w.percent < 10 || w.percent > 200) errors.Add("weather: " + w.id);
                }
            return errors;
        }

        internal static int HeroIndex(GameDefs d, string id)
        {
            if (d.heroes != null) for (int i = 0; i < d.heroes.Count; i++) if (d.heroes[i].id == id) return i;
            return -1;
        }
    }
}
