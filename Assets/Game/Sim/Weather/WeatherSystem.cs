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

        // Weather mechanics round: every field below is optional; 0 means the weather does not do that.

        /// <summary>Percent added to the move speed of fighters and heroes while the weather is on (snow, mud: negative).</summary>
        public int moveSpeedPercent;
        /// <summary>Percent added to the attack range of ranged fighters, ranged heroes and towers (dust, rain, fog: negative).</summary>
        public int rangedRangePercent;
        /// <summary>Percent added to the damage of ranged fighters, ranged heroes and towers (wind: negative).</summary>
        public int rangedDamagePercent;
        /// <summary>Percent added to how fast the master builder and the haulers walk and work (heat, snow: negative).</summary>
        public int workSpeedPercent;
        /// <summary>Lightning: a strike every this many ticks while the weather is on (0: none).</summary>
        public int lightningEveryTicks;
        /// <summary>Lightning: damage to every fighter and hero of either town within lightningRadius of the strike (a hero is left at 1 health at least).</summary>
        public int lightningDamage;
        /// <summary>Lightning: damage to every complete building within lightningRadius, never below the rules' lightningBuildingFloorPercent of its health.</summary>
        public int lightningBuildingDamage;
        /// <summary>Lightning: the strike's radius in milli-tiles.</summary>
        public int lightningRadius;
        /// <summary>Wind: milli-tiles a tick every fighter and hero outside both towns is pushed along the gust (each gust blows its own way).</summary>
        public int windPush;

        // Content wave.

        /// <summary>Damage a second to every fighter and hero standing in a ford while the weather is on (a hero is left at 1 health at least).</summary>
        public int fordDamagePerSecond;
        /// <summary>The slowing is the cold's, so a Brazier's warmth undoes it (see <see cref="StormAnswers"/>).</summary>
        public bool cold;
        /// <summary>The core game: percent added to how far everybody sees and picks a target (fog, ash: negative).</summary>
        public int sightPercent;
        /// <summary>The core game: its one effect in one short sentence, shown instead of the numbers.</summary>
        public string says;
        /// <summary>Embers fall with it and singe wooden buildings (see <see cref="StormAnswers"/>).</summary>
        public bool embers;
    }

    /// <summary>One lightning strike, for the log and the view. In the checksum by count only.</summary>
    public struct StrikeEvent
    {
        public int Tick;
        /// <summary>Where it struck, in milli-tiles, and its radius.</summary>
        public int X, Y, Radius;
        /// <summary>Fighters and heroes hit, how many of them died, and buildings hit.</summary>
        public int Units, Killed, Buildings;
    }

    /// <summary>Weather mechanics round: what a storm keeps between ticks. Untouched (and out of the checksum) unless the weather has lightning or wind.</summary>
    public sealed class StormState
    {
        /// <summary>The current gust's direction, 0..7 clockwise from east (see <see cref="WeatherSystem.WindX"/>); -1 before the first gust.</summary>
        public int WindDir = -1;
        /// <summary>Gusts begun so far.</summary>
        public int Gusts;
        /// <summary>
        /// Recent strikes, in order, bounded like TrainState.Events: strike number n (counted from the match start) is
        /// Events[n - Dropped] while n >= Dropped.
        /// </summary>
        public List<StrikeEvent> Events = new List<StrikeEvent>();
        public int Dropped;
        public const int Keep = 64;
        public int Total => Dropped + Events.Count;

        public void Add(StrikeEvent e)
        {
            Events.Add(e);
            if (Events.Count < 2 * Keep) return;
            Events.RemoveRange(0, Events.Count - Keep);
            Dropped += Keep;
        }
    }

    [Serializable]
    public class WeatherRules
    {
        public List<WeatherDef> weather;
        /// <summary>A fighter or hero whose range is at least this many milli-tiles is ranged (0: 2000).</summary>
        public int rangedMinRange;
        /// <summary>Lightning never takes a building below this percent of its max health (0: 50).</summary>
        public int lightningBuildingFloorPercent;
        /// <summary>Lightning strikes within this many tiles of a fighter or hero picked at random (0: 3).</summary>
        public int lightningScatterTiles;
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
            if (setup == null) return;
            string id = setup.Weather;
            if (id == null || id == "clear" || id == "*") return;
            var list = List(defs, setup.HouseRules);
            for (int i = 0; i < list.Count; i++)
            {
                var w = list[i];
                if (w == null || w.id != id) continue;
                if (HasEffect(w)) s.Weather = w;
                if (s.Weather != null && w.windPush > 0 && ActiveAt(w, 0)) Gust(s); // a weather that is on from the first tick
                return;
            }
        }

        /// <summary>The weathers a match with these house rules can have: the core game has its own. Never null.</summary>
        public static List<WeatherDef> List(GameDefs d, string houseRules)
        {
            var list = (HouseRules.Read(d, houseRules) & HouseRule.Stream) != 0 ? d.houseRules.stream.weather : d.weather != null ? d.weather.weather : null;
            return list ?? new List<WeatherDef>();
        }

        // A weather whose numbers are all 0 changes nothing, so it plays exactly like "clear".
        static bool HasEffect(WeatherDef w)
        {
            return w != null && (w.fighterHpPercent != 0 || w.heroXpPercent != 0 || w.buildingHpPercent != 0
                || w.moveSpeedPercent != 0 || w.rangedRangePercent != 0 || w.rangedDamagePercent != 0 || w.workSpeedPercent != 0
                || w.sightPercent != 0 || HasLightning(w) || w.windPush > 0);
        }

        internal static bool HasLightning(WeatherDef w) { return w.lightningEveryTicks > 0 && w.lightningRadius > 0 && (w.lightningDamage > 0 || w.lightningBuildingDamage > 0); }

        static bool HasStorm(WeatherDef w) { return w != null && (HasLightning(w) || w.windPush > 0); }

        /// <summary>Whether the current weather is "on" at the current tick (returns false for "clear", null, or no weather).</summary>
        public static bool Active(MatchState s)
        {
            return ActiveAt(s, s.Weather, s.Tick);
        }

        // Content wave: the Wheel's Dead Calm holds any weather off.
        static bool ActiveAt(MatchState s, WeatherDef w, int tick) { return ActiveAt(w, tick) && !WheelSystem.CalmAt(s, tick); }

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
            if (!HasStorm(s.Weather)) return;
            var st = s.Storm;
            h.Add(st.WindDir); h.Add(st.Gusts); h.Add(st.Total);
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
            bool was = ActiveAt(s, w, s.Tick), now = ActiveAt(s, w, s.Tick + 1);
            if (was && HasLightning(w) && (SinceOn(w, s.Tick) + 1) % w.lightningEveryTicks == 0) Strike(s, d, w);
            if (now && !was && w.windPush > 0) Gust(s);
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

        // ---------------- Weather mechanics round ----------------

        // Ticks since the on-cycle the tick lies in began (the tick must be on).
        static int SinceOn(WeatherDef w, int tick)
        {
            long cycle = (long)w.onTicks + w.offTicks;
            return (int)(((long)tick - w.startTick) % cycle);
        }

        /// <summary>A fighter or hero with at least this range (milli-tiles) is ranged.</summary>
        public static int RangedMinRange(GameDefs d)
        {
            return d.weather != null && d.weather.rangedMinRange > 0 ? d.weather.rangedMinRange : 2000;
        }

        /// <summary>Lightning never takes a building below this percent of its max health.</summary>
        public static int BuildingFloorPercent(GameDefs d)
        {
            int p = d.weather != null ? d.weather.lightningBuildingFloorPercent : 0;
            return p <= 0 ? 50 : Math.Min(100, p);
        }

        static int ScatterTiles(GameDefs d)
        {
            return d.weather != null && d.weather.lightningScatterTiles > 0 ? d.weather.lightningScatterTiles : 3;
        }

        /// <summary>Percent on the move speed of fighters and heroes now (0 when off).</summary>
        public static int MoveSpeedPercent(MatchState s) { return Active(s) ? s.Weather.moveSpeedPercent : 0; }
        /// <summary>Percent on the range of ranged fighters, ranged heroes and towers now (0 when off).</summary>
        public static int RangedRangePercent(MatchState s) { return Active(s) ? s.Weather.rangedRangePercent : 0; }
        /// <summary>Percent on the damage of ranged fighters, ranged heroes and towers now (0 when off).</summary>
        public static int RangedDamagePercent(MatchState s) { return Active(s) ? s.Weather.rangedDamagePercent : 0; }
        /// <summary>Percent on the builder's and the haulers' pace now (0 when off).</summary>
        public static int WorkSpeedPercent(MatchState s) { return Active(s) ? s.Weather.workSpeedPercent : 0; }
        /// <summary>Percent on how far everybody sees now (0 when off).</summary>
        public static int SightPercent(MatchState s) { return Active(s) ? s.Weather.sightPercent : 0; }
        /// <summary>Milli-tiles a tick the wind pushes now (0 when off).</summary>
        public static int WindPush(MatchState s) { return Active(s) ? s.Weather.windPush : 0; }

        /// <summary>
        /// Move speed and range: the def a fighter or hero fights and walks by, with the weather in it. One shared copy
        /// per def and pair of numbers (see <see cref="UnitStats.Of"/>, the one place that calls this); the def itself
        /// when the weather is off or changes neither. A ranged unit stays ranged: its range never drops below the
        /// ranged line.
        /// </summary>
        public static UnitDef Stats(MatchState s, GameDefs d, Unit u, UnitDef def) { return Stats(s, d, def, u.Pos); }

        /// <summary>The same for a unit of this def standing at this point: a Brazier melts the snow there, the Eclipse darkens it.</summary>
        public static UnitDef Stats(MatchState s, GameDefs d, UnitDef def, Vec2i at)
        {
            if (def == null) return def;
            var w = s.Weather;
            int speedPercent = 0, rangePercent = Eclipse.RangePercent(s, d, at); // house rules: the dark
            if (w != null && (w.moveSpeedPercent != 0 || w.rangedRangePercent != 0) && Active(s)) { speedPercent = w.moveSpeedPercent; rangePercent += w.rangedRangePercent; }
            if (speedPercent == 0 && rangePercent == 0) return def;
            int speed = speedPercent == 0 || Melted(s, d, w, speedPercent, at) ? def.speed : Math.Max(1, Scale(def.speed, speedPercent));
            int range = def.range;
            int line = RangedMinRange(d);
            if (rangePercent != 0 && def.range >= line) range = Math.Max(line, Scale(def.range, Math.Max(-90, rangePercent)));
            if (speed == def.speed && range == def.range) return def;
            var cache = s.WeatherDefs;
            if (cache == null) cache = s.WeatherDefs = new List<KeyValuePair<UnitDef, UnitDef>>();
            for (int i = 0; i < cache.Count; i++)
                if (ReferenceEquals(cache[i].Key, def) && cache[i].Value.speed == speed && cache[i].Value.range == range) return cache[i].Value;
            var copy = new UnitDef
            {
                id = def.id, name = def.name, hp = def.hp, damage = def.damage, range = range, cooldownTicks = def.cooldownTicks,
                speed = speed, splashRadius = def.splashRadius, costFood = def.costFood, costGold = def.costGold,
                targeting = def.targeting, preferredRow = def.preferredRow, traits = def.traits,
            };
            if (cache.Count > 512) cache.Clear();
            cache.Add(new KeyValuePair<UnitDef, UnitDef>(def, copy));
            return copy;
        }

        /// <summary>How far a target is picked now that is picked from this far on a clear day: less in fog and ash.</summary>
        public static long Sees(MatchState s, long reach) { return reach * (100 + SightPercent(s)) / 100; }

        /// <summary>
        /// How far a gun, a tower or an ability of this range can aim now: its range, or how far its owner sees if that is
        /// less. On a clear day everybody looks rules.aggroExtraRange past its range.
        /// </summary>
        public static long Aims(MatchState s, GameDefs d, long range) { return Math.Min(range, Sees(s, range + d.rules.aggroExtraRange)); }

        /// <summary>A tower's range with the weather in it (CombatSystem.TowerTarget, the one place that calls this).</summary>
        public static long TowerRange(MatchState s, long range)
        {
            int p = RangedRangePercent(s);
            return p == 0 ? range : Math.Max(1, range * (100 + p) / 100);
        }

        /// <summary>A ranged fighter's or hero's damage with the weather in it; a melee unit's is left alone.</summary>
        public static int RangedDamage(MatchState s, GameDefs d, UnitDef def, int damage)
        {
            int p = RangedDamagePercent(s);
            if (p == 0 || damage <= 0 || def == null || def.range < RangedMinRange(d)) return damage;
            return Math.Max(1, Scale(damage, p));
        }

        /// <summary>A tower's shot with the weather in it.</summary>
        public static int TowerDamage(MatchState s, int damage)
        {
            int p = RangedDamagePercent(s);
            return p == 0 || damage <= 0 ? damage : Math.Max(1, Scale(damage, p));
        }

        /// <summary>The builder's or a hauler's walking speed with the weather in it.</summary>
        public static int WorkSpeed(MatchState s, int speed)
        {
            int p = WorkSpeedPercent(s);
            return p == 0 ? speed : Math.Max(1, Scale(speed, p));
        }

        /// <summary>
        /// How many ticks of work (building, loading) this tick counts for: 1 without weather; at -20% four ticks in
        /// five count 1 and the fifth 0; at +20% every fifth counts 2. Read off the tick, so nothing is stored.
        /// </summary>
        public static int WorkSteps(MatchState s)
        {
            int p = WorkSpeedPercent(s);
            if (p == 0) return 1;
            long rate = Math.Max(0, 100 + p), t = s.Tick;
            return (int)((t + 1) * rate / 100 - t * rate / 100);
        }

        /// <summary>Content wave: <see cref="WorkSpeed(MatchState, int)"/> and <see cref="WorkSteps(MatchState)"/> for a worker at this point, whom a Brazier may keep warm.</summary>
        public static int WorkSpeed(MatchState s, GameDefs d, Vec2i at, int speed) { return Melted(s, d, s.Weather, WorkSpeedPercent(s), at) ? speed : WorkSpeed(s, speed); }
        public static int WorkSteps(MatchState s, GameDefs d, Vec2i at) { return Melted(s, d, s.Weather, WorkSpeedPercent(s), at) ? 1 : WorkSteps(s); }

        // Content wave: a Brazier's warmth undoes the cold's slowing at this point.
        static bool Melted(MatchState s, GameDefs d, WeatherDef w, int percent, Vec2i at) { return percent < 0 && w.cold && StormAnswers.Warm(s, d, at); }

        // Wind directions, about 1000 long, clockwise from east (y grows down the map).
        static readonly int[] DirX = { 1000, 707, 0, -707, -1000, -707, 0, 707 };
        static readonly int[] DirY = { 0, 707, 1000, 707, 0, -707, -1000, -707 };

        /// <summary>The gust's direction in thousandths, (0,0) with no gust blowing.</summary>
        public static int WindX(MatchState s) { var st = s.Storm; return WindPush(s) > 0 && st.WindDir >= 0 ? DirX[st.WindDir & 7] : 0; }
        public static int WindY(MatchState s) { var st = s.Storm; return WindPush(s) > 0 && st.WindDir >= 0 ? DirY[st.WindDir & 7] : 0; }

        // A gust begins: its direction comes off the match's own generator, so both towns get every direction alike.
        static void Gust(MatchState s)
        {
            s.Storm.WindDir = s.Rng.Next(8);
            s.Storm.Gusts++;
        }

        /// <summary>
        /// Wind: pushes a living fighter or hero that stands outside both towns' build zones along the gust, before it
        /// moves this tick (MovementSystem.Step, the one place that calls this), so a unit pushed out of its range
        /// walks back into it the same tick. One axis at a time, and only onto open ground: never off the map, onto
        /// a building's tile, or onto water or mesa. Camp monsters stay put.
        /// </summary>
        public static void Blow(MatchState s, GameDefs d, Unit u)
        {
            int push = WindPush(s);
            if (push <= 0 || u.Hp <= 0 || u.Owner == Camps.Neutral) return;
            var st = s.Storm;
            if (st.WindDir < 0) return;
            for (int p = 0; p < s.Map.TownHalls.Length; p++) if (Defence.InZone(s, d, p, u.Pos)) return;
            int dx = push * DirX[st.WindDir & 7] / 1000, dy = push * DirY[st.WindDir & 7] / 1000;
            if (dx != 0 && Open(s, u.Pos, new Vec2i(u.Pos.X + dx, u.Pos.Y))) u.Pos = new Vec2i(u.Pos.X + dx, u.Pos.Y);
            if (dy != 0 && Open(s, u.Pos, new Vec2i(u.Pos.X, u.Pos.Y + dy))) u.Pos = new Vec2i(u.Pos.X, u.Pos.Y + dy);
        }

        // Whether the wind may carry a unit from one point to the next: inside the map, and either the same tile or a
        // tile with no building and no blocking terrain on it.
        static bool Open(MatchState s, Vec2i from, Vec2i to)
        {
            if (to.X < 0 || to.Y < 0) return false;
            int tx = to.X / Geo.Tile, ty = to.Y / Geo.Tile;
            if (!s.Map.InBounds(tx, ty)) return false;
            if (tx == from.X / Geo.Tile && ty == from.Y / Geo.Tile) return true;
            var t = new TilePos(tx, ty);
            return s.Occupancy.BuildingAt(t) == 0 && !TerrainRules.Blocks(s, t);
        }

        // Lightning: picks a living fighter or hero at random (camp monsters aside), then a tile within the rules'
        // scatter of it, all off the match's own generator; with nobody on the field, any tile of the map. Every
        // fighter and hero of either town within the radius takes lightningDamage (a hero keeps 1 health; the dead
        // leave the field with no reward for anyone, as with the train), and every complete building within it
        // takes lightningBuildingDamage but never drops below the floor, so a strike cannot destroy anything.
        static void Strike(MatchState s, GameDefs d, WeatherDef w)
        {
            int count = 0;
            for (int i = 0; i < s.Units.Count; i++) if (Struck(s.Units[i])) count++;
            int tx, ty;
            if (count == 0)
            {
                tx = s.Rng.Next(s.Map.Width);
                ty = s.Rng.Next(s.Map.Height);
            }
            else
            {
                int pick = s.Rng.Next(count), scatter = ScatterTiles(d);
                Unit near = null;
                for (int i = 0; i < s.Units.Count && near == null; i++)
                    if (Struck(s.Units[i]) && pick-- == 0) near = s.Units[i];
                tx = near.Pos.X / Geo.Tile + s.Rng.Next(2 * scatter + 1) - scatter;
                ty = near.Pos.Y / Geo.Tile + s.Rng.Next(2 * scatter + 1) - scatter;
                tx = Math.Max(0, Math.Min(s.Map.Width - 1, tx));
                ty = Math.Max(0, Math.Min(s.Map.Height - 1, ty));
            }
            var at = Geo.TileCenter(new TilePos(tx, ty));
            if (StormAnswers.Catch(s, d, ref at)) // content wave: a Lightning Rod takes it and nobody is hurt
            {
                s.Storm.Add(new StrikeEvent { Tick = s.Tick, X = at.X, Y = at.Y, Radius = w.lightningRadius });
                return;
            }
            long radiusSq = (long)w.lightningRadius * w.lightningRadius;
            var e = new StrikeEvent { Tick = s.Tick, X = at.X, Y = at.Y, Radius = w.lightningRadius };
            if (w.lightningDamage > 0)
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var u = s.Units[i];
                    if (!Struck(u) || Geo.DistSq(u.Pos, at) > radiusSq) continue;
                    int damage = w.lightningDamage;
                    if (u.IsHero && damage >= u.Hp) damage = Math.Max(0, u.Hp - 1);
                    u.Hp -= StreamStats.Hit(s, d, null, u, damage, HitFrom.World);
                    e.Units++;
                    if (u.Hp <= 0) e.Killed++;
                }
            if (w.lightningBuildingDamage > 0)
            {
                int floorPercent = BuildingFloorPercent(d);
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b == null || !b.Complete || b.Hp <= 0 || Walls.IsPieceDef(s, b.Def)) continue;
                    if (Geo.DistSq(MovementSystem.NearestPoint(d, b, at), at) > radiusSq) continue;
                    int floor = Math.Max(1, (int)((long)TownTech.MaxHp(s, d, b) * floorPercent / 100));
                    if (b.Hp <= floor) continue;
                    b.Hp = Math.Max(floor, b.Hp - w.lightningBuildingDamage);
                    e.Buildings++;
                }
            }
            s.Storm.Add(e);
            if (e.Killed > 0) TrainSystem.RemoveDead(s, d);
        }

        static bool Struck(Unit u) { return u.Hp > 0 && u.Owner != Camps.Neutral; }

        /// <summary>Ticks in a second of match time, for the words below.</summary>
        public const int TicksPerSecond = 10;

        /// <summary>
        /// What a weather does while it is on, in plain words with its numbers, for both towns alike. Built from the
        /// def's own fields, so the menu, the HUD and the rules cannot disagree; "no effect" when it does nothing.
        /// </summary>
        public static string Effects(WeatherDef w, GameDefs d)
        {
            if (w == null) return "no effect";
            if (!string.IsNullOrEmpty(w.says)) return w.says;
            var sb = new System.Text.StringBuilder();
            Part(sb, w.fighterHpPercent, "new fighters ", " health");
            Part(sb, w.buildingHpPercent, "buildings ", " health");
            Part(sb, w.heroXpPercent, "heroes ", " experience");
            Part(sb, w.moveSpeedPercent, "fighters and heroes ", " speed");
            Part(sb, w.rangedRangePercent, "guns and towers ", " range");
            Part(sb, w.rangedDamagePercent, "guns and towers ", " damage");
            Part(sb, w.workSpeedPercent, "builder and haulers ", " pace");
            if (HasLightning(w))
            {
                Sep(sb).Append("lightning every ").Append(Tenths(w.lightningEveryTicks * 10 / TicksPerSecond)).Append("s near the fighting");
                if (w.lightningDamage > 0) sb.Append(", ").Append(w.lightningDamage).Append(" damage to fighters and heroes");
                if (w.lightningBuildingDamage > 0)
                    sb.Append(", ").Append(w.lightningBuildingDamage).Append(" to buildings (never below ").Append(d != null ? BuildingFloorPercent(d) : 50).Append("% health)");
            }
            if (w.windPush > 0)
                Sep(sb).Append("gusts push fighters and heroes in the open ").Append(Tenths(w.windPush * TicksPerSecond / 100)).Append(" tiles a second");
            if (w.fordDamagePerSecond > 0) Sep(sb).Append("fords are live: ").Append(w.fordDamagePerSecond).Append(" damage a second to anyone wading");
            var answers = d != null && d.frontier != null ? d.frontier.storm : null;
            if (w.embers && answers != null && answers.emberDamage > 0)
                Sep(sb).Append("embers take ").Append(answers.emberDamage).Append(" health off wooden buildings every ").Append(Tenths(answers.emberEveryTicks * 10 / TicksPerSecond)).Append("s (never below ").Append(answers.emberFloorPercent).Append("%)");
            return sb.Length > 0 ? sb.ToString() : "no effect";
        }

        static System.Text.StringBuilder Sep(System.Text.StringBuilder sb) { if (sb.Length > 0) sb.Append("; "); return sb; }

        static void Part(System.Text.StringBuilder sb, int percent, string what, string of)
        {
            if (percent == 0) return;
            Sep(sb).Append(what).Append(percent > 0 ? "+" : "").Append(percent).Append('%').Append(of);
        }

        // A number of tenths as text: 50 -> "5", 2 -> "0.2".
        static string Tenths(int tenths)
        {
            return tenths % 10 == 0 ? (tenths / 10).ToString() : (tenths / 10) + "." + (tenths % 10);
        }

        /// <summary>Checks the weather block's numbers; a missing block is fine.</summary>
        public static void Validate(GameDefs defs, List<string> errors)
        {
            var r = defs.weather;
            if (r == null || r.weather == null) return;
            var core = defs.houseRules != null && defs.houseRules.stream != null ? defs.houseRules.stream.weather : null;
            if (core != null)
            {
                Validate(core, errors);
                foreach (var w in core) if (w != null && (string.IsNullOrEmpty(w.says) || Things(w) != 1)) errors.Add("weather " + w.id + ": in the core game it does exactly one thing and says it");
                foreach (var w in r.weather) if (w != null && w.onTicks > 0 && !core.Exists(x => x != null && x.id == w.id)) errors.Add("weather " + w.id + ": the core game has none of that id");
            }
            if (r.rangedMinRange < 0 || r.lightningScatterTiles < 0 || r.lightningBuildingFloorPercent < 0 || r.lightningBuildingFloorPercent > 100)
                errors.Add("weather: rangedMinRange, lightningScatterTiles and lightningBuildingFloorPercent (at most 100) must not be negative");
            Validate(r.weather, errors);
        }

        // How many different things a weather does.
        static int Things(WeatherDef w)
        {
            int n = HasLightning(w) ? 1 : 0;
            foreach (int x in new[] { w.fighterHpPercent, w.heroXpPercent, w.buildingHpPercent, w.moveSpeedPercent, w.rangedRangePercent, w.rangedDamagePercent,
                w.workSpeedPercent, w.sightPercent, w.windPush, w.fordDamagePerSecond, w.embers ? 1 : 0 }) if (x != 0) n++;
            return n;
        }

        static void Validate(List<WeatherDef> list, List<string> errors)
        {
            var seen = new HashSet<string>();
            foreach (var w in list)
            {
                if (w == null || string.IsNullOrEmpty(w.id)) { errors.Add("weather: an entry has no id"); continue; }
                if (!seen.Add(w.id)) errors.Add("weather " + w.id + ": the id is used twice");
                if (string.IsNullOrEmpty(w.name)) errors.Add("weather " + w.id + ": no name");
                if (w.startTick < 0 || w.onTicks < 0 || w.offTicks < 0) errors.Add("weather " + w.id + ": startTick, onTicks and offTicks must not be negative");
                if (w.moveSpeedPercent <= -90 || w.rangedRangePercent <= -90 || w.rangedDamagePercent <= -90 || w.workSpeedPercent <= -90
                    || w.fighterHpPercent <= -90 || w.buildingHpPercent <= -90 || w.heroXpPercent <= -100 || w.sightPercent <= -90)
                    errors.Add("weather " + w.id + ": a percent takes away 90% or more");
                if (w.lightningEveryTicks < 0 || w.lightningDamage < 0 || w.lightningBuildingDamage < 0 || w.lightningRadius < 0 || w.windPush < 0 || w.fordDamagePerSecond < 0)
                    errors.Add("weather " + w.id + ": lightning and wind numbers must not be negative");
                if (w.lightningEveryTicks > 0 && !HasLightning(w)) errors.Add("weather " + w.id + ": lightning needs a radius and a damage");
                if (w.windPush > 60) errors.Add("weather " + w.id + ": windPush above 60 outruns the slowest fighters");
            }
        }
    }
}
