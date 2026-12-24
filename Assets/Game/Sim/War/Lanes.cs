namespace AgeOfVillages.Sim
{
    /// <summary>Helpers over lane ids: their names, which lane a board slot feeds, what the next enemy structure in a lane is, and points along a lane.</summary>
    public static class Lanes
    {
        /// <summary>The trails as every text names them, by lane index.</summary>
        public static readonly string[] Names = { "North trail", "Middle trail", "South trail" };

        /// <summary>Number of lanes on the map; 1 when it has no lane list.</summary>
        public static int Count(MapDef map)
        {
            return map.Lanes.Length == 0 ? 1 : map.Lanes.Length;
        }

        /// <summary>
        /// The lane a board slot's unit belongs to: its column split evenly across the lanes (with 6 columns and 3
        /// lanes, columns 0-1 are lane 0, 2-3 lane 1, 4-5 lane 2). 0 on a map without lanes.
        /// </summary>
        public static int OfSlot(GameDefs d, MapDef map, int slot)
        {
            if (map.Lanes.Length == 0) return 0;
            int column = slot % d.rules.boardCols;
            return column * map.Lanes.Length / d.rules.boardCols;
        }

        /// <summary>
        /// As above for a seat: on a map with more than two seats the columns are split over the lanes that end at its
        /// town and whose other end still stands, so a town with one lane sends everybody down it.
        /// </summary>
        public static int OfSlot(MatchState s, GameDefs d, int owner, int slot)
        {
            var lanes = s.Map.Lanes;
            if (!SeatSystem.Active(s) || lanes.Length == 0) return OfSlot(d, s.Map, slot);
            int mine = 0;
            for (int l = 0; l < lanes.Length; l++) if (Open(s, l, owner)) mine++;
            if (mine == 0) return First(s, owner);
            int cols = d.rules.boardCols, column = slot % cols;
            // Columns that do not share out evenly (six over the city's four roads) are dealt out row by row instead,
            // or two roads, the first ally's always one of them, would carry twice the others' fighters.
            int nth = cols % mine == 0 ? column * mine / cols : (column + slot / cols * (cols % mine)) % mine;
            for (int l = 0; l < lanes.Length; l++) if (Open(s, l, owner) && nth-- == 0) return l;
            return 0;
        }

        /// <summary>The nth lane that ends at the seat's town (wrapping round); n itself, wrapped, with two seats.</summary>
        public static int Nth(MatchState s, int owner, int n)
        {
            var lanes = s.Map.Lanes;
            int count = Count(s.Map);
            if (!SeatSystem.Active(s)) return n % count;
            int mine = 0;
            for (int l = 0; l < lanes.Length; l++) if (Ends(s, l, owner)) mine++;
            if (mine == 0) return n % count;
            // A town with several roads counts from the far one: the hero left over when every road has one goes there,
            // not always down the first road, which is the player's.
            n = mine > 1 ? (n + mine / 2) % mine : 0;
            for (int l = 0; l < lanes.Length; l++) if (Ends(s, l, owner) && n-- == 0) return l;
            return 0;
        }

        static int First(MatchState s, int owner) { return Nth(s, owner, 0); }

        /// <summary>Whether the lane ends at the seat's town (every lane does with two seats).</summary>
        public static bool Ends(MatchState s, int lane, int owner)
        {
            if (!SeatSystem.Active(s)) return true;
            var l = s.Map.Lanes[lane];
            return l.A == owner || l.B == owner;
        }

        // A lane of the seat with its other end still standing.
        internal static bool Open(MatchState s, int lane, int owner)
        {
            if (!Ends(s, lane, owner)) return false;
            var l = s.Map.Lanes[lane];
            return !SeatSystem.IsOut(s, l.A == owner ? l.B : l.A);
        }

        /// <summary>How many lanes end at the seat's town.</summary>
        internal static int OfSeat(MatchState s, int owner)
        {
            int n = 0;
            for (int i = 0; i < s.Map.Lanes.Length; i++) if (Ends(s, i, owner)) n++;
            return n;
        }

        /// <summary>Whether the owner walks the lane's waypoints backwards: its town, or its team's, is at the far end.</summary>
        public static bool Backwards(MatchState s, int lane, int owner)
        {
            if (!SeatSystem.Active(s)) return owner == 1;
            return !Sides.Hostile(s, owner, s.Map.Lanes[lane].B);
        }

        // The seat at the lane's end that is hostile to the owner, or the owner's focus when that town has fallen.
        static int Foe(MatchState s, int owner, int lane)
        {
            if (lane >= 0 && lane < s.Map.Lanes.Length)
            {
                var l = s.Map.Lanes[lane];
                int foe = Sides.Hostile(s, owner, l.A) ? l.A : l.B;
                if (Sides.Hostile(s, owner, foe) && !SeatSystem.IsOut(s, foe)) return foe;
            }
            return Sides.Rival(s, owner);
        }

        /// <summary>
        /// The owner's own side of the lane: what the enemy attacks there next. With two seats, the enemy's
        /// <see cref="NextEnemyStructure"/>; with more, the first standing tower of the owner's team in the lane, else
        /// the hall of its team at that lane's end; null when that town has fallen.
        /// </summary>
        public static Building Front(MatchState s, GameDefs d, int owner, int lane)
        {
            if (!SeatSystem.Active(s)) return NextEnemyStructure(s, d, Sides.Rival(s, owner), lane);
            if (lane < 0 || lane >= s.Map.Lanes.Length) return null;
            int end = Sides.Hostile(s, owner, s.Map.Lanes[lane].A) ? s.Map.Lanes[lane].B : s.Map.Lanes[lane].A;
            int hallDef = DefIndex.Building(d, Placement.TownHallId);
            Building tower = null, hall = null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0 || Sides.Hostile(s, b.Owner, owner)) continue;
                if (b.Def == hallDef) { if (b.Owner == end) hall = b; continue; }
                int tier = d.buildings[b.Def].laneTier;
                if (tier <= 0 || b.Lane != lane) continue;
                if (tower == null || tier < d.buildings[tower.Def].laneTier) tower = b;
            }
            return tower ?? hall;
        }

        /// <summary>
        /// What a unit of <paramref name="owner"/> in <paramref name="lane"/> attacks next: the other player's standing
        /// lane tower in that lane with the lowest laneTier; when none stands, the other player's town hall. Null only
        /// when that hall is gone.
        /// </summary>
        public static Building NextEnemyStructure(MatchState s, GameDefs d, int owner, int lane)
        {
            int hallDef = DefIndex.Building(d, Placement.TownHallId);
            int foe = SeatSystem.Active(s) ? Foe(s, owner, lane) : -1;
            Building tower = null, hall = null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!Sides.Hostile(s, b.Owner, owner) || b.Hp <= 0) continue;
                if (b.Def == hallDef) { if (hall == null || b.Owner == foe) hall = b; continue; }
                int tier = d.buildings[b.Def].laneTier;
                if (tier <= 0 || b.Lane != lane) continue;
                if (tower == null || tier < d.buildings[tower.Def].laneTier) tower = b;
            }
            return tower != null ? tower : hall;
        }

        // Whether the owner's end of the lane is its last waypoint (so a run starts there and takes the waypoints backwards).
        static bool Reversed(MatchState s, int owner, int lane)
        {
            var wp = s.Map.Lanes[lane].Waypoints;
            var hall = Geo.TileCenter(s.Map.TownHalls[owner]);
            return Geo.DistSq(Geo.TileCenter(wp[wp.Length - 1]), hall) < Geo.DistSq(Geo.TileCenter(wp[0]), hall);
        }

        static Vec2i Waypoint(MatchState s, int owner, int lane, int i)
        {
            var wp = s.Map.Lanes[lane].Waypoints;
            return Geo.TileCenter(wp[Reversed(s, owner, lane) ? wp.Length - 1 - i : i]);
        }

        /// <summary>The lane's length in milli-tiles, waypoint to waypoint.</summary>
        public static long Length(MatchState s, int lane)
        {
            var wp = s.Map.Lanes[lane].Waypoints;
            long total = 0;
            for (int i = 0; i + 1 < wp.Length; i++) total += Geo.ISqrt(Geo.DistSq(Geo.TileCenter(wp[i]), Geo.TileCenter(wp[i + 1])));
            return total;
        }

        /// <summary>The point this many milli-tiles along the lane from the owner's end (clamped to the lane), and the way the lane runs there.</summary>
        public static Vec2i PointAlong(MatchState s, int owner, int lane, long along, out Vec2i dir)
        {
            int n = s.Map.Lanes[lane].Waypoints.Length;
            var a = Waypoint(s, owner, lane, 0);
            dir = new Vec2i(0, 0);
            if (along < 0) along = 0;
            for (int i = 0; i + 1 < n; i++)
            {
                var b = Waypoint(s, owner, lane, i + 1);
                long len = Geo.ISqrt(Geo.DistSq(a, b));
                dir = new Vec2i(b.X - a.X, b.Y - a.Y);
                if (along <= len || i + 2 == n)
                {
                    if (len == 0) return a;
                    if (along > len) along = len;
                    return new Vec2i((int)(a.X + (b.X - a.X) * along / len), (int)(a.Y + (b.Y - a.Y) * along / len));
                }
                along -= len;
                a = b;
            }
            return a;
        }

        // How far along the lane (from the owner's end) the point's nearest spot on it lies, and whether the point is within halfWidth of the lane.
        internal static bool OnLane(MatchState s, int owner, int lane, Vec2i p, long halfWidth, out long along)
        {
            int n = s.Map.Lanes[lane].Waypoints.Length;
            long bestSq = long.MaxValue, run = 0;
            along = 0;
            var a = Waypoint(s, owner, lane, 0);
            for (int i = 0; i + 1 < n; i++)
            {
                var b = Waypoint(s, owner, lane, i + 1);
                long dx = b.X - a.X, dy = b.Y - a.Y, lenSq = dx * dx + dy * dy, len = Geo.ISqrt(lenSq);
                long t = lenSq == 0 ? 0 : ((p.X - a.X) * dx + (long)(p.Y - a.Y) * dy);
                if (t < 0) t = 0; else if (t > lenSq) t = lenSq;
                long nx = lenSq == 0 ? a.X : a.X + dx * t / lenSq, ny = lenSq == 0 ? a.Y : a.Y + dy * t / lenSq;
                long ex = p.X - nx, ey = p.Y - ny, distSq = ex * ex + ey * ey;
                if (distSq < bestSq) { bestSq = distSq; along = run + (lenSq == 0 ? 0 : len * t / lenSq); }
                run += len;
                a = b;
            }
            return bestSq <= halfWidth * halfWidth;
        }
    }
}
