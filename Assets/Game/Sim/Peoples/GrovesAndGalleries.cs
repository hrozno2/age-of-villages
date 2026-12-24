using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Peoples round, Elves and Glacians: the one door the shared code uses for the Standing Groves (<see cref="Groves"/>)
    /// and the Ice Galleries (<see cref="Galleries"/>). Every call is a no-op, and adds nothing to the checksum, in a
    /// match where nobody plays either race.
    /// </summary>
    public static class GrovesAndGalleries
    {
        /// <summary>Called at the end of CreateState, after the races are known.</summary>
        internal static void Init(MatchState s, GameDefs d)
        {
            s.Groves = new GrovesState();
            s.Galleries = new GalleryState();
            Groves.Init(s, d);
            Galleries.Init(s, d);
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            Groves.Step(s, d);
            Galleries.Step(s, d);
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            return Groves.Apply(s, d, c) || Galleries.Apply(s, d, c);
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            Groves.Checksum(s, ref h);
            Galleries.Checksum(s, ref h);
        }

        public static void Validate(GameDefs d, List<string> errors)
        {
            Groves.Validate(d, errors);
            Galleries.Validate(d, errors);
        }

        /// <summary>
        /// The unit's def with its speed cut for an enemy's thicket or crater under it and an enemy's Deep Winter over
        /// it (one shared copy per def and speed); the def itself when none applies.
        /// </summary>
        public static UnitDef Slowed(MatchState s, GameDefs d, Unit u, UnitDef def)
        {
            var groves = s.Groves;
            var galleries = s.Galleries;
            if (def == null || (groves.Regrown.Count == 0 && galleries.Plays.Length == 0 && s.Bargains.Pools.Count == 0)) return def;
            int tx = u.Pos.X / Geo.Tile, ty = u.Pos.Y / Geo.Tile;
            if (!s.Map.InBounds(tx, ty)) return def;
            int tile = ty * s.Map.Width + tx;
            int pct = 100;
            if (groves.Regrown.Count > 0) pct = Groves.SpeedPercent(s, d, u, tile);
            if (galleries.Plays.Length > 0) pct = pct * Galleries.SpeedPercent(s, d, u, tile) / 100;
            pct = pct * Bargains.SpeedPercent(s, d, u, tile) / 100; // peoples round, Hag Covens: black water
            return pct >= 100 ? def : AtSpeed(s, def, pct);
        }

        /// <summary>The def at this percent of its speed: one shared copy per def and speed.</summary>
        internal static UnitDef AtSpeed(MatchState s, UnitDef def, int pct)
        {
            int speed = (int)((long)def.speed * pct / 100);
            if (speed < 1) speed = 1;
            if (speed == def.speed) return def;
            var cache = s.Groves.SlowDefs ?? (s.Groves.SlowDefs = new List<KeyValuePair<UnitDef, UnitDef>>());
            for (int i = 0; i < cache.Count; i++) if (ReferenceEquals(cache[i].Key, def) && cache[i].Value.speed == speed) return cache[i].Value;
            var copy = new UnitDef
            {
                id = def.id, name = def.name, hp = def.hp, damage = def.damage, range = def.range, cooldownTicks = def.cooldownTicks,
                speed = speed, splashRadius = def.splashRadius, costFood = def.costFood, costGold = def.costGold,
                targeting = def.targeting, preferredRow = def.preferredRow, traits = def.traits,
            };
            if (cache.Count > 512) cache.Clear();
            cache.Add(new KeyValuePair<UnitDef, UnitDef>(def, copy));
            return copy;
        }

        /// <summary>A hauler's speed with an enemy's Deep Winter in it.</summary>
        public static int HaulerSpeed(MatchState s, GameDefs d, int owner, int speed)
        {
            return s.Galleries.Plays.Length == 0 ? speed : Galleries.WorkSpeed(s, d, owner, speed);
        }

        /// <summary>Whether a living unit or a hauler stands on the footprint.</summary>
        public static bool AnyoneOn(MatchState s, TilePos origin, int w, int h)
        {
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0) continue;
                int x = u.Pos.X / Geo.Tile, y = u.Pos.Y / Geo.Tile;
                if (x >= origin.X && y >= origin.Y && x < origin.X + w && y < origin.Y + h) return true;
            }
            var haulers = s.Gather.Haulers;
            for (int i = 0; i < haulers.Count; i++)
            {
                int x = haulers[i].Pos.X / Geo.Tile, y = haulers[i].Pos.Y / Geo.Tile;
                if (x >= origin.X && y >= origin.Y && x < origin.X + w && y < origin.Y + h) return true;
            }
            return false;
        }
    }
}
