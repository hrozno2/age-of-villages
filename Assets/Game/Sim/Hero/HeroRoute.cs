namespace AgeOfVillages.Sim
{
    /// <summary>Lane walking for heroes on maps with lanes (stream B): where along its lane a hero heads next.</summary>
    public static class HeroRoute
    {
        /// <summary>
        /// The next point on the lane for a hero of `owner` at `from`: the first waypoint (in the owner's walking order)
        /// more than 1 tile further along than `from`, unless `target`'s nearest point comes first; with no waypoint
        /// ahead, `target`'s nearest point (the last waypoint when target is null).
        /// </summary>
        public static Vec2i LanePoint(MatchState s, GameDefs d, int owner, int lane, Vec2i from, Building target)
        {
            var lanes = s.Map.Lanes;
            bool hasTarget = target != null;
            var aim = hasTarget ? MovementSystem.NearestPoint(d, target, from) : from;
            if (lane < 0 || lane >= lanes.Length || lanes[lane].Waypoints.Length == 0) return aim;
            var wp = lanes[lane].Waypoints;
            int n = wp.Length;
            long fromAlong = Along(wp, owner, from);
            long targetAlong = hasTarget ? Along(wp, owner, aim) : long.MaxValue;
            long cum = 0;
            for (int i = 0; i < n; i++)
            {
                if (i > 0) cum += Isqrt(Geo.DistSq(Point(wp, owner, i - 1), Point(wp, owner, i)));
                if (cum <= fromAlong + Geo.Tile) continue;
                return hasTarget && targetAlong <= cum ? aim : Point(wp, owner, i);
            }
            return hasTarget ? aim : Point(wp, owner, n - 1);
        }

        /// <summary>Targets.Home when `to` is in the owner's build zone, else Targets.EnemyTown.</summary>
        public static int FallbackGoal(MatchState s, GameDefs d, int owner, Vec2i to)
        {
            return Defence.InZone(s, d, owner, to) ? Targets.Home(s) : Targets.EnemyTown(s);
        }

        /// <summary>Within team.plazaRadius tiles of the owner's hall centre.</summary>
        public static bool OnPlaza(MatchState s, GameDefs d, int owner, Vec2i p)
        {
            if (d.team == null || owner < 0 || owner >= s.Map.TownHalls.Length) return false;
            long r = (long)d.team.plazaRadius * Geo.Tile;
            return Geo.DistSq(p, Defence.HallCentre(s, d, owner)) <= r * r;
        }

        // The i-th waypoint's centre in the owner's walking order (player 1 walks the list backwards).
        static Vec2i Point(TilePos[] wp, int owner, int i)
        {
            return Geo.TileCenter(owner == 1 ? wp[wp.Length - 1 - i] : wp[i]);
        }

        // Distance along the polyline of the point's projection on its nearest segment (ties to the lower segment).
        static long Along(TilePos[] wp, int owner, Vec2i p)
        {
            if (wp.Length < 2) return 0;
            long best = long.MaxValue, bestAlong = 0, cum = 0;
            for (int k = 0; k + 1 < wp.Length; k++)
            {
                var a = Point(wp, owner, k);
                var b = Point(wp, owner, k + 1);
                long dx = b.X - a.X, dy = b.Y - a.Y, len2 = dx * dx + dy * dy, len = Isqrt(len2);
                long dot = (long)(p.X - a.X) * dx + (long)(p.Y - a.Y) * dy;
                if (dot < 0) dot = 0;
                if (dot > len2) dot = len2;
                var near = len2 == 0 ? a : new Vec2i((int)(a.X + dx * dot / len2), (int)(a.Y + dy * dot / len2));
                long dist = Geo.DistSq(near, p);
                if (dist < best) { best = dist; bestAlong = cum + (len == 0 ? 0 : dot / len); }
                cum += len;
            }
            return bestAlong;
        }

        /// <summary>Largest r with r * r &lt;= v, for v &gt;= 0.</summary>
        internal static long Isqrt(long v)
        {
            if (v <= 0) return 0;
            long r = 0, bit = 1L << 62;
            while (bit > v) bit >>= 2;
            while (bit != 0)
            {
                if (v >= r + bit) { v -= r + bit; r = (r >> 1) + bit; }
                else r >>= 1;
                bit >>= 2;
            }
            return r;
        }
    }
}
