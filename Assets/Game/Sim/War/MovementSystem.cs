namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Owns all unit movement; the player never orders units. A unit with a live target entity (chosen by combat the
    /// tick before) stands while it is in range and closes on it otherwise. Every other unit follows its owner's flow
    /// field toward the chosen point or the enemy town, stops in front of an enemy building in its way (naming it as
    /// Blocker) and holds once inside the radius of a point its owner already holds. Then units of one owner that
    /// stand too close push apart. No unit ever moves into a building tile.
    /// </summary>
    public static class MovementSystem
    {
        const int SeparationRange = 400, MaxPush = 40;
        // Push directions for two units on the very same spot, about 1000 long, picked from their ids.
        static readonly int[] PushX = { 1000, 707, 0, -707, -1000, -707, 0, 707 };
        static readonly int[] PushY = { 0, 707, 1000, 707, 0, -707, -1000, -707 };

        public static void Step(MatchState s, GameDefs d)
        {
            for (int i = 0; i < s.Units.Count; i++) Move(s, d, s.Units[i]);
            Separate(s);
        }

        /// <summary>The tile a target leads to: a capture point's tile, or the centre tile of the enemy's town hall.</summary>
        public static TilePos TargetTile(MatchState s, int player, int targetId)
        {
            if (targetId >= 0 && targetId < s.Points.Length) return s.Points[targetId].Pos;
            int enemy = (player + 1) % s.Players.Length;
            var origin = s.Map.TownHalls[enemy];
            int hall = s.Occupancy.BuildingAt(origin);
            if (hall == 0) return origin;
            // The hall's extent, read off the occupancy grid from its origin corner.
            int w = 1, h = 1;
            while (s.Occupancy.BuildingAt(new TilePos(origin.X + w, origin.Y)) == hall) w++;
            while (s.Occupancy.BuildingAt(new TilePos(origin.X, origin.Y + h)) == hall) h++;
            return new TilePos(origin.X + w / 2, origin.Y + h / 2);
        }

        static void Move(MatchState s, GameDefs d, Unit u)
        {
            u.Blocker = 0;
            if (u.Hp <= 0) return;
            var def = d.units[u.Def];

            if (u.TargetEntityId != 0 && LiveTargetPoint(s, d, u.TargetEntityId, u.Pos, out var aim))
            {
                long range = def.range;
                if (Geo.DistSq(u.Pos, aim) > range * range) Chase(s, u, aim, def.speed);
                return;
            }

            int targetId = s.Players[u.Owner].TargetId;
            if (targetId < s.Points.Length && s.Points[targetId].Owner == u.Owner)
            {
                long radius = (long)d.rules.capturePointRadius * Geo.Tile;
                if (Geo.DistSq(u.Pos, Geo.TileCenter(s.Points[targetId].Pos)) <= radius * radius) return;
            }

            var field = FlowField.Get(s, d, u.Owner, targetId);
            if (field == null) return;
            int budget = def.speed;
            // Walks from tile centre to tile centre, carrying what is left of the step past each centre it reaches.
            for (int leg = 0; leg < 4 && budget > 0; leg++)
            {
                var tile = TileOf(u.Pos);
                var next = field.Next(tile);
                if (next.X == tile.X && next.Y == tile.Y) return; // at the goal, or no route at all
                int building = s.Occupancy.BuildingAt(next);
                if (building != 0)
                {
                    if (OwnerOf(s, building) != u.Owner) u.Blocker = building;
                    return;
                }
                budget = StepToward(s, u, Geo.TileCenter(next), budget);
            }
        }

        // Closes on a target straight on, sliding along one axis when the straight step would enter a building.
        static void Chase(MatchState s, Unit u, Vec2i aim, int speed)
        {
            long dx = aim.X - u.Pos.X, dy = aim.Y - u.Pos.Y;
            long dist = CeilSqrt(dx * dx + dy * dy);
            if (dist == 0) return;
            int stepX = dist <= speed ? (int)dx : (int)(dx * speed / dist);
            int stepY = dist <= speed ? (int)dy : (int)(dy * speed / dist);
            if (TryMove(s, u, stepX, stepY)) return;
            int alongX = Clamp((int)dx, speed), alongY = Clamp((int)dy, speed);
            if (alongX != 0 && TryMove(s, u, alongX, 0)) return;
            if (alongY != 0) TryMove(s, u, 0, alongY);
        }

        // Moves up to budget toward the point without passing it. Returns the budget left: some only on arrival.
        static int StepToward(MatchState s, Unit u, Vec2i to, int budget)
        {
            long dx = to.X - u.Pos.X, dy = to.Y - u.Pos.Y;
            long dist = CeilSqrt(dx * dx + dy * dy);
            if (dist <= budget)
                return TryMove(s, u, (int)dx, (int)dy) ? budget - (int)dist : 0;
            TryMove(s, u, (int)(dx * budget / dist), (int)(dy * budget / dist));
            return 0;
        }

        // Each pair of one owner's units nearer than SeparationRange, in list order, moves apart by up to MaxPush.
        static void Separate(MatchState s)
        {
            var units = s.Units;
            long rangeSq = (long)SeparationRange * SeparationRange;
            for (int i = 0; i < units.Count; i++)
            {
                var a = units[i];
                if (a.Hp <= 0) continue;
                for (int j = i + 1; j < units.Count; j++)
                {
                    var b = units[j];
                    if (b.Owner != a.Owner || b.Hp <= 0) continue;
                    long dx = b.Pos.X - a.Pos.X, dy = b.Pos.Y - a.Pos.Y;
                    long distSq = dx * dx + dy * dy;
                    if (distSq >= rangeSq) continue;
                    long dist = CeilSqrt(distSq);
                    long push = (SeparationRange - dist + 1) / 2;
                    if (push > MaxPush) push = MaxPush;
                    if (distSq == 0)
                    {
                        int k = (int)(((uint)a.Id * 3u + (uint)b.Id) % 8u);
                        dx = PushX[k]; dy = PushY[k]; dist = 1000;
                    }
                    int px = (int)(dx * push / dist), py = (int)(dy * push / dist);
                    TryMove(s, a, -px, -py);
                    TryMove(s, b, px, py);
                }
            }
        }

        // Applies the offset unless it ends on a building tile or off the map, or cuts a building's corner.
        // A unit already on a building tile (a site placed over it) may still move within it or off it.
        static bool TryMove(MatchState s, Unit u, int dx, int dy)
        {
            if (dx == 0 && dy == 0) return true;
            var to = new Vec2i(u.Pos.X + dx, u.Pos.Y + dy);
            if (to.X < 0 || to.Y < 0 || to.X >= s.Map.Width * Geo.Tile || to.Y >= s.Map.Height * Geo.Tile) return false;
            var from = TileOf(u.Pos);
            var dest = TileOf(to);
            bool moved = dest.X != from.X || dest.Y != from.Y;
            if (moved && s.Occupancy.BuildingAt(dest) != 0) return false;
            if (dest.X != from.X && dest.Y != from.Y
                && (s.Occupancy.BuildingAt(new TilePos(dest.X, from.Y)) != 0 || s.Occupancy.BuildingAt(new TilePos(from.X, dest.Y)) != 0))
                return false;
            u.Pos = to;
            return true;
        }

        // The live unit's position, or the nearest point of the live building's footprint; false when neither exists.
        static bool LiveTargetPoint(MatchState s, GameDefs d, int id, Vec2i from, out Vec2i aim)
        {
            for (int i = 0; i < s.Units.Count; i++)
            {
                var t = s.Units[i];
                if (t.Id != id) continue;
                aim = t.Pos;
                return t.Hp > 0;
            }
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Id != id) continue;
                var def = d.buildings[b.Def];
                aim = new Vec2i(
                    Between(from.X, b.Origin.X * Geo.Tile, (b.Origin.X + def.width) * Geo.Tile),
                    Between(from.Y, b.Origin.Y * Geo.Tile, (b.Origin.Y + def.height) * Geo.Tile));
                return b.Hp > 0;
            }
            aim = from;
            return false;
        }

        static int OwnerOf(MatchState s, int buildingId)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Id == buildingId) return s.Buildings[i].Owner;
            return -1;
        }

        static TilePos TileOf(Vec2i p) { return new TilePos(p.X / Geo.Tile, p.Y / Geo.Tile); }

        static int Between(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }

        static int Clamp(int v, int limit) { return v > limit ? limit : v < -limit ? -limit : v; }

        // Smallest r with r * r >= v, for v >= 0.
        static long CeilSqrt(long v)
        {
            if (v <= 0) return 0;
            long r = 0, bit = 1L << 62;
            while (bit > v) bit >>= 2;
            long x = v;
            while (bit != 0)
            {
                if (x >= r + bit) { x -= r + bit; r = (r >> 1) + bit; }
                else r >>= 1;
                bit >>= 2;
            }
            return r * r < v ? r + 1 : r;
        }
    }
}
