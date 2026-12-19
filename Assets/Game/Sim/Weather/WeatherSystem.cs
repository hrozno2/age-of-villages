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
            s.Weather = null;
            if (setup == null || defs.weather == null || defs.weather.weather == null || defs.weather.weather.Count == 0) return;
            string id = setup.Weather;
            if (id == null || id == "clear" || id == "*") return;
            var list = defs.weather.weather;
            for (int i = 0; i < list.Count; i++)
            {
                var w = list[i];
                if (w == null || w.id != id) continue;
                if (HasEffect(w)) s.Weather = w;
                return;
            }
        }

        // A weather whose three percents are all 0 changes nothing, so it plays exactly like "clear".
        static bool HasEffect(WeatherDef w)
        {
            return w != null && (w.fighterHpPercent != 0 || w.heroXpPercent != 0 || w.buildingHpPercent != 0);
        }

        /// <summary>Whether the current weather is "on" at the current tick (returns false for "clear", null, or no weather).</summary>
        public static bool Active(MatchState s)
        {
            return ActiveAt(s.Weather, s.Tick);
        }

        static bool ActiveAt(WeatherDef w, int tick)
        {
            if (w == null || w.onTicks <= 0) return false;
            long cycle = (long)w.onTicks + w.offTicks;
            if (cycle <= 0) return false;
            long t = (long)tick - w.startTick;
            if (t < 0) return false;
            return t % cycle < w.onTicks;
        }

        /// <summary>Ticks until the weather next switches on or off, for a readout; -1 with no weather.</summary>
        public static int TicksToChange(MatchState s)
        {
            var w = s.Weather;
            if (w == null || w.onTicks <= 0) return -1;
            long t = (long)s.Tick - w.startTick;
            if (t < 0) return (int)-t;
            long cycle = (long)w.onTicks + w.offTicks;
            long at = t % cycle;
            if (at < w.onTicks) return w.offTicks <= 0 ? -1 : (int)(w.onTicks - at);
            return (int)(cycle - at);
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

        /// <summary>The experience a hero earns with the weather's change in it.</summary>
        public static int Xp(MatchState s, int xp)
        {
            if (xp <= 0) return xp;
            int p = HeroXpPercent(s);
            return p == 0 ? xp : Scale(xp, p);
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

        /// <summary>Applies fighterHpPercent to a newly fielded unit's health while the weather is on.</summary>
        public static void Spawned(MatchState s, Unit u)
        {
            int p = FighterHpPercent(s);
            if (p == 0) return;
            u.PlainMaxHp = Math.Max(1, Scale(u.PlainMaxHp, p));
            u.MaxHp = Math.Max(1, Scale(u.MaxHp, p));
            u.Hp = u.MaxHp;
        }

        /// <summary>
        /// Called at the end of every tick, before s.Tick moves on: when the weather switches on or off,
        /// rescales every standing building's health so the weather's building percent never leaves a
        /// building above its max health (the save check refuses that).
        /// </summary>
        internal static void AdvanceTick(MatchState s, GameDefs d)
        {
            var w = s.Weather;
            if (w == null) return;
            bool was = ActiveAt(w, s.Tick), now = ActiveAt(w, s.Tick + 1);
            if (was == now) return;
            int oldPct = was ? w.buildingHpPercent : 0;
            int newPct = now ? w.buildingHpPercent : 0;
            if (oldPct == newPct) return;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || Walls.IsPieceDef(s, b.Def)) continue;
                int oldMax = TownTech.MaxHpWith(s, d, b, oldPct);
                int newMax = TownTech.MaxHpWith(s, d, b, newPct);
                if (oldMax <= 0 || newMax <= 0) continue;
                if (!b.Complete)
                {
                    if (b.Hp > newMax) b.Hp = newMax;
                    continue;
                }
                if (b.Hp <= 0) continue;
                long hp = (long)b.Hp * newMax / oldMax;
                if (hp < 1) hp = 1;
                if (hp > newMax) hp = newMax;
                b.Hp = (int)hp;
            }
        }

        static int Scale(int value, int percent)
        {
            long v = (long)value * (100 + percent) / 100;
            return v < 0 ? 0 : (int)v;
        }
    }
}
