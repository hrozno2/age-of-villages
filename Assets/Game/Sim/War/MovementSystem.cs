namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Owns all unit movement; the player never orders units. A unit with a live target entity (chosen by combat the
    /// tick before) stands while it is in range and closes on it otherwise, straight on, stopping at its range. Every
    /// other unit follows its owner's flow field toward the chosen point or the enemy town, stops in front of an enemy
    /// building in its way and holds once inside the radius of a point its owner already holds. A defending unit
    /// (target home) inside its build zone walks to its own guard spot instead and holds there, and does not chase a
    /// target outside the zone (see <see cref="Defence"/>). A hero heads for its own goal instead of its owner's
    /// target, defends only in Defend mode and, retreating, never stands or closes on a target (see
    /// <see cref="HeroAi"/>). Either way Blocker
    /// names the enemy building on the field's next tile from where the unit stands, so a unit keeps it while it
    /// fights it. Then units of one owner that stand too close push apart. No unit ever moves into a building tile.
    /// </summary>
    public static class MovementSystem
    {
        const int SeparationRange = 400, MaxPush = 40;
        // Push directions for two units on the very same spot, about 1000 long, picked from their ids.
        static readonly int[] PushX = { 1000, 707, 0, -707, -1000, -707, 0, 707 };
        static readonly int[] PushY = { 0, 707, 1000, 707, 0, -707, -1000, -707 };

        public static void Step(MatchState s, GameDefs d)
        {
            Formations.Prepare(s, d); // loop-town: creeps' places round their hero
            MapEventSystem.Sync(s, d); // map events round: a strip an event has shut
            foreach (var u in s.Units) u.Stood = u.Pos;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                WeatherSystem.Blow(s, d, u); // weather mechanics round: the wind pushes first, so the unit can walk back into range
                var was = u.Pos;
                Move(s, d, u);
                if (Stream.On(s) && !StreamGroups.Waits(s, d, u) && Stream.Side(s, d, u, out var aside)) TryMove(s, u, aside.X, aside.Y);
                TrainSystem.Hold(s, d, u, was);
                NightFreight.Hold(s, d, u, was); // content wave: Ironhorse Cut
                MapEventSystem.Hold(s, d, u, was); // map events round
                StreamPace.Hold(s, d, u, was); // the core game's opening
            }
            Separate(s);
        }

        /// <summary>
        /// The tile a target leads to: a capture point's tile, the centre tile of the enemy's town hall, or for home the
        /// centre tile of the player's own (units defending go to guard spots round it, not to this tile).
        /// </summary>
        public static TilePos TargetTile(MatchState s, int player, int targetId)
        {
            if (targetId >= 0 && targetId < s.Points.Length) return s.Points[targetId].Pos;
            int hallOf = targetId == Targets.Home(s) ? player : Sides.Rival(s, player);
            var origin = s.Map.TownHalls[hallOf];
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
            if (u.StunTicks > 0 || StreamStats.Shut(s, d, u)) return;
            if (u.Hp <= 0) return;
            if (StreamLate.Flies(s, d, u)) { var fa = u.Pos; bool has = u.TargetEntityId != 0 && LiveTargetPoint(s, d, u.TargetEntityId, u.Pos, out fa) && !StreamGroups.Leaves(s, d, u, fa); StreamLate.Fly(s, d, u, UnitStats.Of(s, d, u), fa, has); return; } // the core game: airships go over walls
            // Soak fix: a unit caught on an enemy's building site walks off it first, whatever it was doing: one
            // standing in range of its target, or a hero holding, would otherwise stay inside for good.
            int site = s.Occupancy.BuildingAt(TileOf(u.Pos));
            if (site != 0 && Sides.Hostile(s, OwnerOf(s, site), u.Owner)) { StepOffSite(s, u, UnitStats.Of(s, d, u).speed); return; }
            // QA round: the same on its own new site (an own gate is open, so a unit may stand in one).
            if (site != 0 && !Walls.IsOwnGate(s, TileOf(u.Pos), u.Owner)) { StepOffSite(s, u, UnitStats.Of(s, d, u).speed); return; }
            var def = UnitStats.Of(s, d, u);
            if (TerrainRules.Stranded(s, u)) { TerrainRules.WadeOut(s, u, def.speed); return; } // maps round: pulled or pushed onto water or mesa
            if (u.Owner == Camps.Neutral) { MoveMonster(s, d, u, def); return; }
            if (TrainingSystem.Stays(s, u, out var post, out var foe, out bool hasFoe)) { MovePosted(s, d, u, def, post, foe, hasFoe); return; }

            int targetId = s.Players[u.Owner].TargetId;
            bool defending = targetId == Targets.Home(s), chase = true;
            FlowField detour = null;
            if (u.IsHero && MoveHero(s, d, u, def, ref targetId, ref defending, ref chase, ref detour)) return;
            // Stream A: a creep on a map with lanes follows its own lane's field (heroes never take it).
            // Playtest 4: a hero whose straight walk is blocked goes round by a field to that same point.
            var field = detour ?? (u.IsHero ? FlowField.Get(s, d, u.Owner, targetId) : LaneRoutes.Field(s, d, u.Owner, u.Lane, targetId));
            if (chase && u.TargetEntityId != 0 && LiveTargetPoint(s, d, u.TargetEntityId, u.Pos, out var aim)
                && (!defending || Defence.InZone(s, d, u.Owner, aim) || !Defence.InZone(s, d, u.Owner, u.Pos))
                && !StreamGroups.Leaves(s, d, u, aim) // the core game: who waits for its group stays there
                && TerrainRules.Engage(s, u.Pos, aim, def.range)) // maps round: across water, round by the crossing
            {
                long range = def.range;
                if (Geo.DistSq(u.Pos, aim) > range * range) Chase(s, u, aim, def.speed, def.range);
                u.Blocker = BlockerAhead(s, u, field);
                return;
            }
            if (!u.IsHero && FollowHero(s, d, u, def, field)) return; // loop-town: see Formations
            if (StreamGroups.Place(s, u, out var at))
            {
                // It waits for its group: near the place straight to its own spot, else on by the trail, or back when it is past it.
                if (StreamGroups.Near(d, u.Pos, at))
                {
                    var spot = StreamGroups.Spot(u, at);
                    if (Geo.DistSq(u.Pos, spot) <= (long)StreamGroups.Hold * StreamGroups.Hold) return;
                    if (ClearApproach(s, u.Pos, spot, 0, 0)) { Chase(s, u, spot, def.speed, StreamGroups.Hold); return; }
                }
                if (StreamGroups.Past(field, u.Pos, at)) field = FlowField.GetPoint(s, d, u.Owner, TileOf(at));
            }

            if (targetId < s.Points.Length && !Sides.Hostile(s, s.Points[targetId].Owner, u.Owner))
            {
                long radius = (long)d.rules.capturePointRadius * Geo.Tile;
                if (Geo.DistSq(u.Pos, Geo.TileCenter(s.Points[targetId].Pos)) <= radius * radius) return;
            }

            if (defending && Defence.InZone(s, d, u.Owner, u.Pos))
            {
                // Inside the zone a defender walks to its own guard spot; the home field (to the nearest spot) is
                // the fallback when the spot cannot be reached from here.
                var guard = FlowField.GetGuard(s, d, u.Owner, Defence.SpotIndex(d, u));
                if (guard != null && guard.Cost(TileOf(u.Pos)) != FlowField.Unreachable) field = guard;
            }
            if (field == null) return;
            int budget = def.speed;
            // Walks from tile centre to tile centre, carrying what is left of the step past each centre it reaches.
            for (int leg = 0; leg < 4 && budget > 0; leg++)
            {
                var tile = TileOf(u.Pos);
                var next = field.Next(tile);
                if (next.X == tile.X && next.Y == tile.Y)
                {
                    // At the goal, or no route at all. Soak fix: a unit caught on a new building site with no free
                    // tile beside it (the field never routes through a building) walks out through the site instead.
                    if (s.Occupancy.BuildingAt(tile) != 0) StepOffSite(s, u, budget);
                    return;
                }
                int building = s.Occupancy.BuildingAt(next);
                if (building != 0 && !Walls.IsOwnGate(s, next, u.Owner))
                {
                    if (Sides.Hostile(s, OwnerOf(s, building), u.Owner)) u.Blocker = building;
                    return;
                }
                budget = StepToward(s, u, Geo.TileCenter(next), budget);
            }
        }

        static readonly int[] OffX = { 0, 1, 0, -1 }, OffY = { -1, 0, 1, 0 };

        // The unit stands on a building tile: takes the shortest 4-connected way across that building's own tiles to a
        // tile free of buildings (ties: up, right, down, left) and steps along it, up to its budget.
        static void StepOffSite(MatchState s, Unit u, int budget)
        {
            const int R = 4, N = 2 * R + 1;
            var start = TileOf(u.Pos);
            int site = s.Occupancy.BuildingAt(start);
            var parent = new int[N * N];
            for (int i = 0; i < parent.Length; i++) parent[i] = -1;
            var queue = new int[N * N];
            int head = 0, tail = 0, origin = R * N + R, found = -1;
            parent[origin] = origin; queue[tail++] = origin;
            while (head < tail && found < 0)
            {
                int c = queue[head++];
                int cx = c % N, cy = c / N;
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + OffX[k], ny = cy + OffY[k];
                    if (nx < 0 || ny < 0 || nx >= N || ny >= N) continue;
                    int n = ny * N + nx;
                    if (parent[n] >= 0) continue;
                    var t = new TilePos(start.X + nx - R, start.Y + ny - R);
                    if (!s.Map.InBounds(t.X, t.Y)) continue;
                    int at = s.Occupancy.BuildingAt(t);
                    if (at != 0 && at != site) continue;
                    parent[n] = c;
                    if (at == 0) { found = n; break; }
                    queue[tail++] = n;
                }
            }
            if (found < 0) return;
            int step = found;
            while (parent[step] != origin) step = parent[step];
            StepToward(s, u, Geo.TileCenter(new TilePos(start.X + step % N - R, start.Y + step / N - R)), budget);
        }

        // loop-town: a creep with a place round its hero (Formations) walks there straight while the way is clear, and
        // stands once within plan.hold of it; false leaves it to its lane.
        static bool FollowHero(MatchState s, GameDefs d, Unit u, UnitDef def, FlowField field)
        {
            if (!Formations.PlaceOf(s, u, out var place)) return false;
            long hold = d.plan.hold;
            if (Geo.DistSq(u.Pos, place) > hold * hold)
            {
                if (!ClearApproach(s, u.Pos, place, 0, 0)) return false;
                Chase(s, u, place, def.speed, 0);
            }
            u.Blocker = BlockerAhead(s, u, field);
            return true;
        }

        // A neutral monster closes on the unit its camp fights, straight on, and otherwise walks back to its home spot.
        static void MoveMonster(MatchState s, GameDefs d, Unit u, UnitDef def)
        {
            if (u.TargetEntityId != 0 && LiveTargetPoint(s, d, u.TargetEntityId, u.Pos, out var aim))
            {
                if (Geo.DistSq(u.Pos, aim) > (long)def.range * def.range) Chase(s, u, aim, def.speed, def.range);
                return;
            }
            var home = Camps.Home(s, u);
            if (home.X != u.Pos.X || home.Y != u.Pos.Y) Chase(s, u, home, def.speed, 0);
        }

        // Tutorial: a gang at its post closes on whoever comes near it, and otherwise walks back and stands there.
        static void MovePosted(MatchState s, GameDefs d, Unit u, UnitDef def, Vec2i post, Vec2i foe, bool hasFoe)
        {
            if (u.TargetEntityId != 0 && LiveTargetPoint(s, d, u.TargetEntityId, u.Pos, out var aim)) { foe = aim; hasFoe = true; }
            var to = hasFoe ? foe : post;
            int range = hasFoe ? def.range : 0;
            if (Geo.DistSq(u.Pos, to) > (long)range * range) Chase(s, u, to, def.speed, range);
        }

        // Closes on a target straight on by min(speed, dist - range), so it stops at its range rather than on the aim
        // point (which, for a building, is on the building's own edge). The last step rounds away from zero so it
        // always arrives, which may make it up to one milli-tile longer per axis. Slides along one axis when the
        // straight step would enter a building.
        static void Chase(MatchState s, Unit u, Vec2i aim, int speed, int range)
        {
            long dx = aim.X - u.Pos.X, dy = aim.Y - u.Pos.Y;
            long dist = CeilSqrt(dx * dx + dy * dy);
            if (dist == 0) return;
            long step = dist - range;
            bool last = step <= speed;
            if (!last) step = speed;
            if (step < 1) step = 1;
            int stepX = Part(dx, step, dist, last), stepY = Part(dy, step, dist, last);
            if (TryMove(s, u, stepX, stepY)) return;
            int alongX = Clamp((int)dx, (int)step), alongY = Clamp((int)dy, (int)step);
            if (alongX != 0 && TryMove(s, u, alongX, 0)) return;
            if (alongY != 0) TryMove(s, u, 0, alongY);
        }

        // v * num / den, truncated, or rounded away from zero when roundAway is set.
        static int Part(long v, long num, long den, bool roundAway)
        {
            long q = v * num / den;
            if (roundAway && q * den != v * num) q += v > 0 ? 1 : -1;
            return (int)q;
        }

        // The enemy building on the next tile of the unit's flow field from its tile, or 0.
        static int BlockerAhead(MatchState s, Unit u, FlowField field)
        {
            if (field == null) return 0;
            var tile = TileOf(u.Pos);
            var next = field.Next(tile);
            if (next.X == tile.X && next.Y == tile.Y) return 0;
            int building = s.Occupancy.BuildingAt(next);
            return building != 0 && Sides.Hostile(s, OwnerOf(s, building), u.Owner) ? building : 0;
        }

        /// <summary>
        /// Whether a straight chase from `from` toward `aim` can get within `range` of it: every tile the segment
        /// enters before that point is free of buildings other than `targetBuilding` (0 for none), and it cuts no
        /// building's corner. Checked every 100 milli-tiles, finer than any step, so it is no more lenient than a chase.
        /// </summary>
        internal static bool ClearApproach(MatchState s, Vec2i from, Vec2i aim, int range, int targetBuilding)
        {
            const int Sample = 100;
            long dx = aim.X - from.X, dy = aim.Y - from.Y;
            long dist = CeilSqrt(dx * dx + dy * dy);
            long length = dist - range;
            if (length <= 0) return true;
            var prev = TileOf(from);
            for (long t = Sample; ; t += Sample)
            {
                if (t > length) t = length;
                var tile = TileOf(new Vec2i(from.X + (int)(dx * t / dist), from.Y + (int)(dy * t / dist)));
                if (tile.X != prev.X || tile.Y != prev.Y)
                {
                    if (Blocks(s, tile, targetBuilding)) return false;
                    if (tile.X != prev.X && tile.Y != prev.Y
                        && (Blocks(s, new TilePos(tile.X, prev.Y), targetBuilding) || Blocks(s, new TilePos(prev.X, tile.Y), targetBuilding)))
                        return false;
                    prev = tile;
                }
                if (t == length) return true;
            }
        }

        internal static bool Blocks(MatchState s, TilePos t, int except)
        {
            int id = s.Occupancy.BuildingAt(t);
            return (id != 0 && id != except) || TerrainRules.Blocks(s, t); // maps round: water and mesa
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
                    if (Sides.Hostile(s, b.Owner, a.Owner) || b.Hp <= 0) continue;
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
            // A unit caught on a new site may cross that site's own tiles to get out (soak fix).
            if (moved && Walls.BlocksUnit(s, dest, u.Owner)
                && !(s.Occupancy.BuildingAt(from) != 0 && s.Occupancy.BuildingAt(dest) == s.Occupancy.BuildingAt(from))) return false;
            if (dest.X != from.X && dest.Y != from.Y
                && (s.Occupancy.BuildingAt(new TilePos(dest.X, from.Y)) != 0 || s.Occupancy.BuildingAt(new TilePos(from.X, dest.Y)) != 0))
                return false;
            if (moved && TerrainRules.BlocksStep(s, from, dest)) return false; // maps round: water and mesa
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
                aim = Stream.On(s) ? t.Stood : t.Pos; // the core game: nobody gains by moving after its target
                return t.Hp > 0;
            }
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Id != id) continue;
                aim = NearestPoint(d, b, from);
                return b.Hp > 0;
            }
            aim = from;
            return false;
        }

        /// <summary>The point of the building's footprint nearest to `from` (`from` itself when inside it).</summary>
        public static Vec2i NearestPoint(GameDefs d, Building b, Vec2i from)
        {
            var def = d.buildings[b.Def];
            return new Vec2i(
                Between(from.X, b.Origin.X * Geo.Tile, (b.Origin.X + def.width) * Geo.Tile),
                Between(from.Y, b.Origin.Y * Geo.Tile, (b.Origin.Y + def.height) * Geo.Tile));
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
        internal static long CeilSqrt(long v)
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
    
        // Stream B: hero movement. True when it moved (or held) the hero itself; otherwise it sets what the common
        // code below uses. A hero walks to its own goal and defends only in Defend mode; retreating, it passes its
        // target by. On maps with lanes: Recall and Heal on the plaza stand; Retreat and Heal off it walk home without
        // chasing; Lane, Rotate and Group walk straight toward the plan's WalkTo while the way is clear (Group stops
        // followGap short), else take one step of the field for the hero's goal.
        static bool MoveHero(MatchState s, GameDefs d, Unit u, UnitDef def, ref int targetId, ref bool defending, ref bool chase, ref FlowField detour)
        {
            var h = Teams.Of(s, u);
            targetId = h.Goal;
            defending = h.Mode == HeroMode.Defend;
            chase = h.Mode != HeroMode.Retreat;
            if (s.Map.Lanes.Length == 0) return false;
            var t = TeamSystem.Of(s, h);
            if (t != null && t.RecallArrive)
            {
                u.Pos = HeroRoute.ArrivalPoint(s, d, h);
                u.TargetEntityId = 0;
                t.RecallArrive = false;
                t.RecallTicks = 0;
                return true;
            }
            // The core game: a hero in a yard that houses have shut climbs out, to where a ride home ends.
            if (HeroRoute.ShutIn(s, d, h.Owner, u.Pos))
            {
                var open = HeroRoute.ArrivalPoint(s, d, h);
                if (!HeroRoute.ShutIn(s, d, h.Owner, open)) { u.Pos = open; return true; }
            }
            // Badlands railway: off the track before the train comes, whatever the hero was doing.
            if (TrainSystem.Dodge(s, d, u, out var away) || NightFreight.Dodge(s, d, u, out away))
            {
                Chase(s, u, away, def.speed, 0);
                return true;
            }
            // The Sheriff's Hand: out of a Dynamite mark, for a hero that made up its mind to.
            if (SheriffsHand.StepOut(s, d, u, h, out var clearOf))
            {
                Chase(s, u, clearOf, def.speed, 0);
                return true;
            }
            // Map events round: out of an event's way first; then, with nothing to shoot at, over to a prize passing by.
            if (MapEventSystem.Dodge(s, d, u, out var clear))
            {
                Chase(s, u, clear, def.speed, 0);
                return true;
            }
            if (MapEventSystem.Lure(s, d, u, h.Mode, out var prize, out int prizeStop))
            {
                Chase(s, u, prize, def.speed, prizeStop);
                return true;
            }
            switch (h.Mode)
            {
                case HeroMode.Recall:
                    return true;
                case HeroMode.Heal:
                    if (HeroRoute.OnPlaza(s, d, h.Owner, u.Pos)) return true;
                    chase = false;
                    return false;
                case HeroMode.Defend:
                    if (HoldBehindWall(s, d, u, def)) return true;
                    // The core game: with nobody in sight it goes round the houses to the intruder; it stood at the hall before.
                    if (u.TargetEntityId == 0 && Defence.EnemyInZone(s, d, h.Owner, out var foe)) detour = TownDetour(s, d, u, foe);
                    defending = detour == null;
                    return false;
                case HeroMode.Retreat:
                    // QA 2 I1: backing off on a team call, the hero walks to the call's hold point (its front
                    // structure), not all the way home; any other retreat takes the field home.
                    if (t != null && t.HasWalk) return WalkStraight(s, d, u, def, t, ref chase, ref defending, ref detour);
                    // The core game: the field home ends at a guard spot, and houses push some of those out to where nobody heals.
                    detour = TownDetour(s, d, u, HeroRoute.ArrivalPoint(s, d, h));
                    return false;
                case HeroMode.Fight:
                    return false;
            }
            if (t == null || !t.HasWalk) return false;
            // QA 2 I1: holding at the front structure on Back off, the hero fights from there and does not chase out.
            bool holding = h.Mode == HeroMode.Group && TeamCalls.BackingOff(s, h);
            if (!holding && u.TargetEntityId != 0 && !SheriffsHand.Riding(s, d, h, u) && LiveTargetPoint(s, d, u.TargetEntityId, u.Pos, out _)) return false; // a bugle's riders pass what they could shoot
            var to = t.WalkTo;
            long dx = to.X - u.Pos.X, dy = to.Y - u.Pos.Y;
            long dist = CeilSqrt(dx * dx + dy * dy);
            // The core game: only somebody it follows is kept at a distance; a bend of the trail it stopped short of, it never took.
            int gap = h.Mode == HeroMode.Group && d.team != null && (t.FollowId != 0 || !Stream.On(s)) ? d.team.followGap : 0;
            if (dist <= gap) return true;
            if (!WayClear(s, d, u, t, dist))
            {
                chase = false;
                defending = false;
                detour = Detour(s, d, u, to);
                return false;
            }
            int speed = def.speed;
            // Balance3: a hero leading its lane's creeps forward walks at their pace (see Formations).
            if (h.Mode == HeroMode.Lane)
            {
                int lead = Formations.Leader(s, h.Owner, h.Lane);
                int pace = lead >= 0 && lead < s.Units.Count && s.Units[lead] == u ? Formations.Pace(s, h.Owner, h.Lane) : 0;
                if (pace > 0 && pace < speed) speed = pace;
            }
            Chase(s, u, to, speed, gap);
            return true;
        }

        // The field to the walk target, or null (the goal's field then) when it does not reach the hero.
        static FlowField Detour(MatchState s, GameDefs d, Unit u, Vec2i to)
        {
            return TownDetour(s, d, u, to) ?? Reaching(u, FlowField.GetPoint(s, d, u.Owner, TileOf(to)));
        }

        // The core game: the same to a place in the hero's own town, looked for in the town only, for a tenth of the work.
        static FlowField TownDetour(MatchState s, GameDefs d, Unit u, Vec2i to)
        {
            return Stream.On(s) && Defence.InZone(s, d, u.Owner, to) ? Reaching(u, FlowField.GetPoint(s, d, u.Owner, TileOf(to), true)) : null;
        }

        static FlowField Reaching(Unit u, FlowField f) { return f != null && f.Cost(TileOf(u.Pos)) != FlowField.Unreachable ? f : null; }

        /// <summary>Whether the hero gets to the point, straight or round what stands between.</summary>
        public static bool CanWalkTo(MatchState s, GameDefs d, Unit u, Vec2i to) { return Detour(s, d, u, to) != null; }

        // Whether the hero walks straight toward its WalkTo, dist away: the next walkLookAhead of the line are clear. In
        // the core game one that had to go round something keeps to the way round until the whole line is clear: it turned
        // back into the same corner at the first free step before, and stood there.
        static bool WayClear(MatchState s, GameDefs d, Unit u, TeamHero t, long dist)
        {
            var to = t.WalkTo;
            long ahead = t.Round ? dist : d.team != null ? d.team.walkLookAhead : 0;
            var look = dist <= ahead ? to : new Vec2i(u.Pos.X + (int)((to.X - u.Pos.X) * ahead / dist), u.Pos.Y + (int)((to.Y - u.Pos.Y) * ahead / dist));
            bool clear = ClearApproach(s, u.Pos, look, 0, 0) && !TerrainRules.Scorches(s, u.Pos, look); // hazards round: lava ahead, the field decides
            t.Round = !clear && Stream.On(s);
            return clear;
        }

        // Straight toward the hero's WalkTo while the way ahead is clear (true: moved); else false for one step of the field.
        static bool WalkStraight(MatchState s, GameDefs d, Unit u, UnitDef def, TeamHero t, ref bool chase, ref bool defending, ref FlowField detour)
        {
            var to = t.WalkTo;
            long dx = to.X - u.Pos.X, dy = to.Y - u.Pos.Y;
            long dist = CeilSqrt(dx * dx + dy * dy);
            if (dist == 0) return true;
            if (!WayClear(s, d, u, t, dist)) { chase = false; defending = false; detour = Detour(s, d, u, to); return false; }
            Chase(s, u, to, def.speed, 0);
            return true;
        }

        // Walls round: a defending ranged hero inside its town's closed ring holds at the wall. True when it stood or
        // stepped toward the firing step itself; false leaves it to the common code (an open town, a melee hero, a hero
        // outside, an enemy already inside the ring, or no free way to the post). With a target in range it stands
        // and shoots over the wall; otherwise it walks straight to the post (the inside tile beside its own wall)
        // nearest the threat: its target, else the enemy in the zone nearest the hall.
        static bool HoldBehindWall(MatchState s, GameDefs d, Unit u, UnitDef def)
        {
            if (!Walls.Active(s) || d.walls == null || !d.walls.holdBehindWalls || def.range < d.walls.coverMinRange) return false;
            if (!Walls.Behind(s, d, u.Owner, u.Pos)) return false;
            Vec2i threat;
            if (u.TargetEntityId != 0 && LiveTargetPoint(s, d, u.TargetEntityId, u.Pos, out threat))
            {
                if (Walls.Behind(s, d, u.Owner, threat)) return false;
                if (Geo.DistSq(u.Pos, threat) <= (long)def.range * def.range) return true;
            }
            else if (!Defence.EnemyInZone(s, d, u.Owner, out threat)) return false;
            if (Walls.Behind(s, d, u.Owner, threat)) return false;
            var posts = Walls.Posts(s, d, u.Owner);
            int best = -1;
            long bestDist = long.MaxValue;
            for (int i = 0; i < posts.Count; i++)
            {
                long dist = Geo.DistSq(Geo.TileCenter(posts[i]), threat);
                if (dist < bestDist) { bestDist = dist; best = i; }
            }
            if (best < 0) return false;
            var post = Geo.TileCenter(posts[best]);
            if (u.Pos.X == post.X && u.Pos.Y == post.Y) return true;
            var before = u.Pos;
            Chase(s, u, post, def.speed, 0);
            return u.Pos.X != before.X || u.Pos.Y != before.Y;
        }
    }
}
