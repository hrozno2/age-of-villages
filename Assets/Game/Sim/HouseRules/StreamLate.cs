using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The core game's late game: from High noon the soldiers march faster with every step, and airships fly straight
    /// along their trail over walls and buildings.
    /// </summary>
    public static class StreamLate
    {
        static StreamRules Rules(GameDefs d) { return d.houseRules.stream; }

        // ---- The quicker march ----

        /// <summary>Percent faster a core-game soldier marches now: noonSpeedPercent for each High noon step, at most noonSpeedMost.</summary>
        public static int NoonSpeedPercent(MatchState s, GameDefs d)
        {
            if (!Stream.On(s)) return 0;
            return Math.Min(Rules(d).noonSpeedMost, Rules(d).noonSpeedPercent * LaneSystem.HighNoonSteps(s, d));
        }

        /// <summary>The soldier's def with its High noon pace (a cached copy); heroes, monsters and the normal game keep theirs.</summary>
        internal static UnitDef Hasty(MatchState s, GameDefs d, Unit u, UnitDef def)
        {
            if (def == null || u.IsHero || u.Owner == Camps.Neutral || !Stream.On(s)) return def;
            int pct = NoonSpeedPercent(s, d);
            if (pct <= 0) return def;
            var st = s.HouseRules;
            if (st.Haste == null || st.HastePercent != pct || st.Haste.Count > 256) { st.Haste = new Dictionary<UnitDef, UnitDef>(); st.HastePercent = pct; }
            if (st.Haste.TryGetValue(def, out var copy)) return copy;
            copy = new UnitDef
            {
                id = def.id, name = def.name, hp = def.hp, damage = def.damage, range = def.range, cooldownTicks = def.cooldownTicks,
                speed = (int)((long)def.speed * (100 + pct) / 100), splashRadius = def.splashRadius, costFood = def.costFood,
                costGold = def.costGold, targeting = def.targeting, preferredRow = def.preferredRow, traits = def.traits,
            };
            st.Haste.Add(def, copy);
            return copy;
        }

        // The trail with a waypoint nearest this point.
        internal static int NearestTrail(MatchState s, Vec2i at)
        {
            int best = 0;
            long bestDist = long.MaxValue;
            for (int lane = 0; lane < s.Map.Lanes.Length; lane++)
                foreach (var w in s.Map.Lanes[lane].Waypoints)
                {
                    long dist = Geo.DistSq(Geo.TileCenter(w), at);
                    if (dist < bestDist) { bestDist = dist; best = lane; }
                }
            return best;
        }

        // ---- Airships ----

        /// <summary>Whether this unit flies (an airship): it goes over walls and buildings, straight along its trail.</summary>
        public static bool Flies(MatchState s, GameDefs d, Unit u)
        {
            if (u.IsHero || u.Owner == Camps.Neutral || !Stream.On(s)) return false;
            var k = StreamKinds.Of(d, u.Def);
            return k != null && k.flies;
        }

        /// <summary>A flying soldier's step: straight on to its target until in range, else on along its trail; nothing on the ground stops it.</summary>
        internal static void Fly(MatchState s, GameDefs d, Unit u, UnitDef def, Vec2i aim, bool hasTarget)
        {
            bool waits = StreamGroups.Place(s, u, out var at);
            int range = hasTarget ? def.range : waits ? StreamGroups.Hold : 0;
            var to = hasTarget ? aim : waits ? StreamGroups.Spot(u, at) : HeroRoute.LanePoint(s, d, u.Owner, u.Lane, u.Pos, null);
            long dx = to.X - u.Pos.X, dy = to.Y - u.Pos.Y;
            long dist = MovementSystem.CeilSqrt(dx * dx + dy * dy);
            long step = Math.Min(def.speed, dist - range);
            if (dist == 0 || step <= 0) return;
            int x = u.Pos.X + (int)(dx * step / dist), y = u.Pos.Y + (int)(dy * step / dist);
            x = Math.Max(0, Math.Min(s.Map.Width * Geo.Tile - 1, x));
            y = Math.Max(0, Math.Min(s.Map.Height * Geo.Tile - 1, y));
            u.Pos = new Vec2i(x, y);
        }
    }
}
