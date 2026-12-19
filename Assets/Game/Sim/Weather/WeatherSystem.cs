using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // Plain serializable data read from defs.json with JsonUtility: public fields only, no properties, no dictionaries.
    [Serializable]
    public class WeatherDef
    {
        public string id, name, blurb;
        /// <summary>Ticks from match start when this weather's first cycle begins.</summary>
        public int startTick;
        /// <summary>How many ticks each "on" cycle lasts.</summary>
        public int onTicks;
        /// <summary>How many ticks each "off" cycle lasts (gap between on-cycles).</summary>
        public int offTicks;
        /// <summary>Percent health applied to fighters while the weather is on.</summary>
        public int fighterHpPercent;
        /// <summary>Percent hero xp applied while the weather is on.</summary>
        public int heroXpPercent;
        /// <summary>Percent building hp applied while the weather is on.</summary>
        public int buildingHpPercent;
    }

    [Serializable]
    public class WeatherRules
    {
        public List<WeatherDef> weather;
    }

    /// <summary>
    /// Time-based global weather that applies to both players while its cycle is "on" at the current tick.
    /// The match setup carries a weather id; on each step, Active(state) checks whether the current tick
    /// falls inside an on-cycle for the current weather. The same three percent methods RaceSystem has,
    /// but applied globally (not per-player).
    /// </summary>
    public static class WeatherSystem
    {
        /// <summary>Initialises the match state with the selected weather definition, or clears it for "clear" / null.</summary>
        public static void Init(MatchState s, GameDefs defs, MatchSetup setup)
        {
            string id = setup.Weather;
            if (defs.weather == null || defs.weather.weather == null || defs.weather.weather.Count == 0) return;
            if (id == null || id == "clear" || id == "*")
            {
                s.Weather = null; return;
            }
            var list = defs.weather.weather;
            for (int i = 0; i < list.Count; i++)
                if (list[i].id == id)
                {
                    s.Weather = list[i]; return;
                }
        }

        /// <summary>Whether the current weather is "on" at the current tick (returns false for "clear", null, or no weather).</summary>
        public static bool Active(MatchState s)
        {
            if (s.Weather == null) return false;
            var w = s.Weather;
            // "clear" has startTick=0, onTicks=0 → always off.
            if (w.onTicks == 0) return false;
            int cycle = w.onTicks + w.offTicks;
            int t = s.Tick - w.startTick;
            if (t < 0) return false;
            return (t % cycle) < w.onTicks;
        }

        /// <summary>Percent health for fighters while the weather is on (0 when off).</summary>
        public static int FighterHpPercent(MatchState s)
        {
            return Active(s) ? s.Weather.fighterHpPercent : 0;
        }

        /// <summary>Percent hero xp while the weather is on (0 when off).</summary>
        public static int HeroXpPercent(MatchState s)
        {
            return Active(s) ? s.Weather.heroXpPercent : 0;
        }

        /// <summary>Percent building hp while the weather is on (0 when off).</summary>
        public static int BuildingHpPercent(MatchState s)
        {
            return Active(s) ? s.Weather.buildingHpPercent : 0;
        }

        /// <summary>Updates h with the weather id (like RaceSystem.Checksum does with race ids).</summary>
        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            if (s.Weather == null) return;
            h.Add(Hash(s.Weather.id));
        }

        static int Hash(string s)
        {
            uint h = 2166136261U;
            for (int i = 0; i < s.Length; i++)
            {
                h ^= s[i];
                h *= 16777619U;
            }
            return (int)h;
        }

        /// <summary>Applies fighterHpPercent in-place to a spawned unit's Hp/MaxHp while the weather is on.</summary>
        public static void Spawned(MatchState s, Unit u)
        {
            if (!Active(s)) return;
            int p = FighterHpPercent(s);
            if (p == 0) return;
            u.Hp = Scale(u.Hp, p);
            u.MaxHp = Scale(u.MaxHp, p);
        }

        static int Scale(int value, int percent)
        {
            long v = (long)value * (100 + percent) / 100;
            return v < 0 ? 0 : (int)v;
        }
    }
}
