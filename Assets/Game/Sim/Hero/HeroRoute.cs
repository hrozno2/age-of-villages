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
            bool back = Lanes.Backwards(s, lane, owner);
            long fromAlong = Along(wp, back, from);
            long targetAlong = hasTarget ? Along(wp, back, aim) : long.MaxValue;
            long cum = 0;
            for (int i = 0; i < n; i++)
            {
                if (i > 0) cum += Isqrt(Geo.DistSq(Point(wp, back, i - 1), Point(wp, back, i)));
                if (cum <= fromAlong + Geo.Tile) continue;
                return hasTarget && targetAlong <= cum ? aim : Point(wp, back, i);
            }
            return hasTarget ? aim : Point(wp, back, n - 1);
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

        /// <summary>
        /// Where a recalled hero lands: walking the ring 2 tiles outside the hall footprint from position
        /// Slot * ringLength / TeamSize, the centre of the first in-bounds tile with no building and no other living hero
        /// of its team on it (and not <see cref="ShutIn"/>); the builder's start tile when none is free.
        /// </summary>
        public static Vec2i ArrivalPoint(MatchState s, GameDefs d, HeroState h)
        {
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            var o = s.Map.TownHalls[h.Owner];
            int x0 = o.X - 2, y0 = o.Y - 2, x1 = o.X + hall.width + 1, y1 = o.Y + hall.height + 1;
            int w = x1 - x0, ht = y1 - y0, ring = 2 * (w + ht);
            int size = s.TeamSize < 1 ? 1 : s.TeamSize;
            int start = h.Slot * ring / size + (Stream.Turn(s, d, h.Owner) < 0 ? ring / 2 : 0); // the same side of both halls
            int first = Teams.First(s, h.Owner);
            for (int k = 0; k < ring; k++)
            {
                int i = (start + k) % ring;
                TilePos t;
                if (i < w) t = new TilePos(x0 + i, y0);
                else if (i < w + ht) t = new TilePos(x1, y0 + i - w);
                else if (i < 2 * w + ht) t = new TilePos(x1 - (i - w - ht), y1);
                else t = new TilePos(x0, y1 - (i - 2 * w - ht));
                if (!s.Map.InBounds(t.X, t.Y) || s.Occupancy.BuildingAt(t) != 0 || ShutIn(s, d, h.Owner, Geo.TileCenter(t))) continue;
                bool taken = false;
                for (int slot = 0; slot < s.TeamSize && !taken; slot++)
                {
                    var mate = s.Heroes[first + slot];
                    if (mate == h) continue;
                    var mu = HeroSystem.HeroUnit(s, mate);
                    taken = mu != null && mu.Hp > 0 && mu.Pos.X / Geo.Tile == t.X && mu.Pos.Y / Geo.Tile == t.Y;
                }
                if (!taken) return Geo.TileCenter(t);
            }
            return Geo.TileCenter(Match.BuilderStart(s, o, hall));
        }

        /// <summary>The core game: whether the owner's own houses shut this place in, with no way out of the town.</summary>
        public static bool ShutIn(MatchState s, GameDefs d, int owner, Vec2i p)
        {
            if (!Stream.On(s)) return false;
            int x = p.X / Geo.Tile, y = p.Y / Geo.Tile;
            var ground = OpenGround.Of(s);
            ground.Block(s, d, owner, 0, 0, 0, 0);
            return ground.IsOpen(x, y) && !ground.LeadsOut(owner, ground.PieceOf(x, y));
        }

        // The i-th waypoint's centre in the owner's walking order (see Lanes.Backwards).
        static Vec2i Point(TilePos[] wp, bool back, int i)
        {
            return Geo.TileCenter(back ? wp[wp.Length - 1 - i] : wp[i]);
        }

        /// <summary>Where the lane begins at the owner's town.</summary>
        internal static Vec2i TownEnd(MatchState s, int lane, int owner) { return Point(s.Map.Lanes[lane].Waypoints, Lanes.Backwards(s, lane, owner), 0); }

        /// <summary>The place on the lane nearest to p.</summary>
        internal static Vec2i OnTrail(MatchState s, int lane, int owner, Vec2i p)
        {
            Along(s.Map.Lanes[lane].Waypoints, Lanes.Backwards(s, lane, owner), p, out var on);
            return on;
        }

        static long Along(TilePos[] wp, bool back, Vec2i p) { return Along(wp, back, p, out _); }

        // Distance along the polyline of the point's projection on its nearest segment (ties to the lower segment), and that projection.
        static long Along(TilePos[] wp, bool back, Vec2i p, out Vec2i on)
        {
            on = Point(wp, back, 0);
            if (wp.Length < 2) return 0;
            long best = long.MaxValue, bestAlong = 0, cum = 0;
            for (int k = 0; k + 1 < wp.Length; k++)
            {
                var a = Point(wp, back, k);
                var b = Point(wp, back, k + 1);
                long dx = b.X - a.X, dy = b.Y - a.Y, len2 = dx * dx + dy * dy, len = Isqrt(len2);
                long dot = (long)(p.X - a.X) * dx + (long)(p.Y - a.Y) * dy;
                if (dot < 0) dot = 0;
                if (dot > len2) dot = len2;
                var near = len2 == 0 ? a : new Vec2i((int)(a.X + dx * dot / len2), (int)(a.Y + dy * dot / len2));
                long dist = Geo.DistSq(near, p);
                if (dist < best) { best = dist; on = near; bestAlong = cum + (len == 0 ? 0 : dot / len); }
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
