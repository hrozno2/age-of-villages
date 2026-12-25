using System;
namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Cheapest route from every tile to one player's goal tiles, by Dijkstra from the goals over 8-connected tiles.
    /// Entering a tile costs 1 on open ground, 2 in forest and enemyBuildingPathCost on an enemy building (building
    /// sites included); the player's own buildings are impassable; a goal is always enterable. A straight step
    /// weighs 10 and a diagonal 14, so Cost is in tenths of a step. A diagonal needs both tiles beside it free of
    /// buildings, so no route cuts a building's corner. A target field leads to a capture point, the enemy hall's
    /// centre, or (home) any of the player's guard spots; a guard field leads to one guard spot and covers only the
    /// player's build zone; a lane field leads to the lane's next enemy structure and multiplies the terrain cost
    /// outside the lane's corridor by lane.offLanePathFactor.
    /// </summary>
    public sealed class FlowField
    {
        public const int Unreachable = int.MaxValue;
        internal const int Impassable = -1;
        const int Straight = 10, Diagonal = 14;
        // Past one in this many of its tiles lost, a field is cheaper filled again than repaired.
        const int FillShare = 2;

        readonly int player, targetId, guardSpot, lane, width, height;
        // QA 2 I2: a hauler field leads to this building's footprint; 0 for the other kinds.
        readonly int haulTo;
        // Playtest 4: a field to one tile (a hero's walk target); -1 for the other kinds.
        int pointTile = -1;
        // Such a field that covers the player's own town only.
        bool townOnly;
        // The field covers the window from (windowX0, windowY0), windowW by windowH tiles: the whole map, or for a guard field
        // the build zone. Its arrays hold the window row by row with a rim one tile wide round it, stride tiles to a row, so
        // that no step in the loops below has to ask whether it leaves the window: the rim's cost is lower than any, and
        // nothing betters it. cost and next (an index into the same arrays, -1 for none) are the field; ground is what it
        // was built on (see GroundAt), and goals the tiles it leads to.
        int[] cost, next, ground;
        int[] goals = new int[1];
        int goalCount;
        bool built;
        int builtVersion, landSeen, goalBuildingId;
        int windowX0, windowY0, windowW, windowH, stride;
        // The eight steps as offsets in the arrays: the four straight ones, then the diagonals.
        readonly int[] step = new int[8];
        // The field is worked out only as far as somebody asks. reach: every tile that costs no more than this has its cost
        // and next, every other one counts as Unreachable until Reach gets there (top: the dearest one that is done). asked:
        // the dearest tile asked for since the last build. far: how far to go when going, a little beyond what was asked for.
        int reach, top, asked, far;
        FlowFieldWork work;
        int span; // more than the longest step costs
        TilePos goal;

        FlowField(int player, int targetId, int guardSpot, int lane, int width, int height, int haulTo = 0)
        {
            this.haulTo = haulTo;
            this.player = player;
            this.targetId = targetId;
            this.guardSpot = guardSpot;
            this.lane = lane;
            this.width = width;
            this.height = height;
        }

        /// <summary>The tile the field leads to (the first goal, for a field with several).</summary>
        public TilePos Goal { get { return goal; } }

        // Allies have the same enemies, so they march on the same places over the same ground: the first of them keeps the
        // field for all.
        static int Keeper(MatchState s, int player)
        {
            int p = 0;
            while (Sides.Hostile(s, p, player)) p++;
            return p;
        }

        /// <summary>
        /// The player's field to the target (see <see cref="Targets"/>), built on first use and rebuilt when
        /// Occupancy.Version has changed since. Null for an unknown player or target.
        /// </summary>
        public static FlowField Get(MatchState s, GameDefs d, int player, int targetId)
        {
            if (player < 0 || player >= s.Players.Length || targetId < 0 || targetId >= Targets.Count(s)) return null;
            if (targetId != Targets.Home(s)) player = Keeper(s, player);
            var cache = FlowFieldCache.Of(s, d);
            int slot = player * cache.TargetsPerPlayer + targetId;
            var f = cache.Fields[slot];
            if (f == null)
            {
                f = new FlowField(player, targetId, -1, -1, s.Map.Width, s.Map.Height);
                cache.Fields[slot] = f;
                f.Build(s, d, cache);
            }
            else if (f.builtVersion != s.Occupancy.Version) f.Build(s, d, cache);
            return f;
        }

        /// <summary>The player's field to one guard spot, over the player's build zone only; null for an unknown one.</summary>
        internal static FlowField GetGuard(MatchState s, GameDefs d, int player, int spot)
        {
            var cache = FlowFieldCache.Of(s, d);
            if (player < 0 || player >= s.Players.Length || spot < 0 || spot >= cache.GuardsPerPlayer) return null;
            int slot = player * cache.GuardsPerPlayer + spot;
            var f = cache.GuardFields[slot];
            if (f == null)
            {
                f = new FlowField(player, -1, spot, -1, s.Map.Width, s.Map.Height);
                cache.GuardFields[slot] = f;
                f.Build(s, d, cache);
            }
            else if (f.builtVersion != s.Occupancy.Version) f.Build(s, d, cache);
            return f;
        }

        /// <summary>
        /// The player's field to <see cref="Lanes.NextEnemyStructure"/> in the lane, whose centre tile is its goal.
        /// Built on first use and rebuilt when Occupancy.Version has changed or that structure is another one than the
        /// field was built for. Null for an unknown player, a lane outside the map's lane list, or no structure left.
        /// </summary>
        public static FlowField GetLane(MatchState s, GameDefs d, int player, int lane)
        {
            if (player < 0 || player >= s.Players.Length || lane < 0 || lane >= s.Map.Lanes.Length) return null;
            player = Keeper(s, player);
            var cache = FlowFieldCache.Of(s, d);
            var goalBuilding = cache.LaneGoal(s, d, player, lane);
            if (goalBuilding == null) return null;
            int slot = player * cache.LanesPerPlayer + lane;
            var f = cache.LaneFields[slot];
            if (f == null)
            {
                f = new FlowField(player, -1, -1, lane, s.Map.Width, s.Map.Height);
                cache.LaneFields[slot] = f;
                f.Build(s, d, cache);
            }
            else if (f.builtVersion != s.Occupancy.Version || f.goalBuildingId != goalBuilding.Id) f.Build(s, d, cache);
            return f;
        }

        /// <summary>
        /// QA 2 I2: the hauler field of the player to the building's footprint. Haulers do not fight their way through:
        /// every building is impassable to them but the player's own gates (and the goal itself). Built on first use and
        /// rebuilt when Occupancy.Version has changed.
        /// </summary>
        public static FlowField GetHaul(MatchState s, GameDefs d, int player, Building to)
        {
            if (player < 0 || player >= s.Players.Length || to == null) return null;
            var cache = FlowFieldCache.Of(s, d);
            int key = to.Id * 8 + player;
            if (!cache.HaulFields.TryGetValue(key, out var f))
            {
                if (cache.HaulFields.Count >= 64) cache.HaulFields.Clear(); // fields of fallen camps go
                f = new FlowField(player, -1, -1, -1, s.Map.Width, s.Map.Height, to.Id);
                cache.HaulFields.Add(key, f);
                f.Build(s, d, cache);
            }
            else if (f.builtVersion != s.Occupancy.Version) f.Build(s, d, cache);
            return f;
        }

        /// <summary>House rules: the hauler field to a tile (a gold sack), kept with the fields to buildings under a key of its own.</summary>
        public static FlowField GetHaulPoint(MatchState s, GameDefs d, int player, TilePos to)
        {
            if (player < 0 || player >= s.Players.Length || !s.Map.InBounds(to.X, to.Y)) return null;
            var cache = FlowFieldCache.Of(s, d);
            int tile = to.Y * s.Map.Width + to.X, key = -1 - (tile * 4 + player);
            if (!cache.HaulFields.TryGetValue(key, out var f))
            {
                if (cache.HaulFields.Count >= 64) cache.HaulFields.Clear();
                f = new FlowField(player, -1, -1, -1, s.Map.Width, s.Map.Height, -1) { pointTile = tile };
                cache.HaulFields.Add(key, f);
                f.Build(s, d, cache);
            }
            else if (f.builtVersion != s.Occupancy.Version) f.Build(s, d, cache);
            return f;
        }

        /// <summary>
        /// Playtest 4: the player's field to any tile, for a hero whose straight walk to a point is blocked (the field
        /// to its goal may lead somewhere else, and stepping along that one walked it back into the same corner). The
        /// tile is rounded to even coordinates so a target that drifts reuses its field. Rebuilt when
        /// Occupancy.Version has changed. With townOnly it covers the player's own town and costs a tenth.
        /// </summary>
        internal static FlowField GetPoint(MatchState s, GameDefs d, int player, TilePos to, bool townOnly = false)
        {
            if (player < 0 || player >= s.Players.Length) return null;
            int x = Math.Max(0, Math.Min(s.Map.Width - 1, to.X)), y = Math.Max(0, Math.Min(s.Map.Height - 1, to.Y));
            var even = new TilePos(x & ~1, y & ~1);
            // The core game: free ground right behind a house or a rock is its own goal; a hero stopped on the near side.
            if (!Stream.On(s) || !MovementSystem.Blocks(s, even, 0) || MovementSystem.Blocks(s, new TilePos(x, y), 0)) { x = even.X; y = even.Y; }
            var cache = FlowFieldCache.Of(s, d);
            int tile = y * s.Map.Width + x, key = tile * 8 + player;
            if (townOnly) key = -1 - key; // kept apart from the whole map's field to the same tile
            if (!cache.PointFields.TryGetValue(key, out var f))
            {
                if (cache.PointFields.Count >= 32) cache.PointFields.Clear();
                f = new FlowField(player, -1, -1, -1, s.Map.Width, s.Map.Height) { pointTile = tile, townOnly = townOnly };
                cache.PointFields.Add(key, f);
                f.Build(s, d, cache);
            }
            else if (f.builtVersion != s.Occupancy.Version) f.Build(s, d, cache);
            return f;
        }

        /// <summary>The neighbour to step to; the tile itself at the goal, off the map, or where the goal is unreachable.</summary>
        public TilePos Next(TilePos t)
        {
            int i = Ask(t);
            if (i < 0) return t;
            int n = next[i];
            return n < 0 ? t : new TilePos(windowX0 + n % stride - 1, windowY0 + n / stride - 1);
        }

        /// <summary>Route cost from the tile to the goal in tenths of a step; Unreachable off the map or with no route.</summary>
        public int Cost(TilePos t)
        {
            int i = Ask(t);
            return i < 0 ? Unreachable : cost[i];
        }

        // Where the arrays hold the tile, worked out by now, or -1 outside the window.
        int Ask(TilePos t)
        {
            int i = IndexOf(t.X, t.Y);
            if (i < 0) return i;
            if (cost[i] > reach && !Closed(i)) Reach(i);
            if (cost[i] > asked && cost[i] != Unreachable) asked = cost[i];
            return i;
        }

        // Whether tile i lies in a small pocket (fewer than 100 tiles) with no way out: in the middle of a building, or shut
        // in between some. Then it is Unreachable, and there is no need to work out the whole map in search of it.
        bool Closed(int i)
        {
            work.Begin();
            work.AddEdge(i);
            for (int head = 0; head < work.EdgeCount; head++)
                for (int k = 0; k < step.Length; k++)
                {
                    int u = work.Edge[head], v = u + step[k];
                    if (cost[v] < 0 || StepCost(u, v, k) < 0) continue;
                    if (cost[v] <= reach || work.EdgeCount == 100) return false;
                    work.AddEdge(v);
                }
            return true;
        }

        // Where the arrays hold the tile, or -1 outside the window.
        int IndexOf(int x, int y)
        {
            x -= windowX0; y -= windowY0;
            return x < 0 || y < 0 || x >= windowW || y >= windowH ? -1 : (y + 1) * stride + x + 1;
        }

        // Brings the field up to the state as it stands now. The field is one certain function of the state: a tile's cost
        // is its cheapest route, and its next tile is, of the neighbours on such a route, the one with the lowest cost
        // and then the lowest index. So it does not matter how it is reached: when only some tiles changed since the
        // last build, only the routes over them are worked out again (Repair); otherwise all of it is (Fill).
        void Build(MatchState s, GameDefs d, FlowFieldCache cache)
        {
            builtVersion = s.Occupancy.Version;
            int x0 = 0, y0 = 0, x1 = width - 1, y1 = height - 1;
            if (guardSpot >= 0 || townOnly) Defence.ZoneWindow(s, d, player, townOnly ? TownGrowth.MaxRadius(s, d) : TownGrowth.Radius(s, d, player), out x0, out y0, out x1, out y1);
            if (cost == null || x0 != windowX0 || y0 != windowY0 || x1 - x0 + 1 != windowW || y1 - y0 + 1 != windowH) SetWindow(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            work = cache.Work;
            var land = cache.GroundFor(s, d, player, haulTo != 0);
            var corridor = lane >= 0 ? LaneCorridor.Mask(s, d, lane) : null;
            int factor = lane >= 0 ? d.lane.offLanePathFactor : 1;
            span = land.Dearest * factor * Diagonal + 1;
            far = Math.Max(Beyond(asked), far / 2);
            asked = 0;
            work.Begin();
            FindGoals(s, d);
            if (built && Repair(land, corridor, factor)) cache.Repairs++;
            else { cache.Fills++; Fill(land, corridor, factor); }
            built = true;
            landSeen = land.Changes;
        }

        void SetWindow(int x0, int y0, int w, int h)
        {
            windowX0 = x0; windowY0 = y0; windowW = w; windowH = h; stride = w + 2;
            int n = stride * (h + 2);
            cost = new int[n]; next = new int[n]; ground = new int[n];
            for (int x = 0; x < stride; x++) SetRim(x, n - 1 - x);
            for (int i = 0; i < n; i += stride) SetRim(i, i + stride - 1);
            step[0] = 1; step[1] = -1; step[2] = stride; step[3] = -stride;
            step[4] = stride + 1; step[5] = stride - 1; step[6] = 1 - stride; step[7] = -stride - 1;
            built = false;
        }

        void SetRim(int a, int b) { cost[a] = cost[b] = -1; next[a] = next[b] = -1; }

        // What a tile is to this field (at i in its arrays, at tile on the map), in one number like those of FlowGround.Tiles:
        // the side's ground, a lane field's terrain times offLanePathFactor outside its corridor, and a goal enterable
        // whatever stands there.
        int GroundAt(int i, int tile, FlowGround land, bool[] corridor, int factor)
        {
            int g = land.Tiles[tile];
            if (work.IsGoal(i)) return 4 + (g & 3);
            return corridor != null && g >= 4 && (g & 1) == 0 && !corridor[tile] ? (g >> 2) * factor * 4 + (g & 3) : g;
        }

        void FindGoals(MatchState s, GameDefs d)
        {
            if (pointTile >= 0) goal = new TilePos(pointTile % width, pointTile / width);
            else if (haulTo != 0)
            {
                goal = default(TilePos);
                bool first = true;
                for (int b = 0; b < s.Buildings.Count; b++)
                {
                    var building = s.Buildings[b];
                    if (building.Id != haulTo) continue;
                    var def = d.buildings[building.Def];
                    for (int y = building.Origin.Y; y < building.Origin.Y + def.height; y++)
                        for (int x = building.Origin.X; x < building.Origin.X + def.width; x++)
                        {
                            if (!s.Map.InBounds(x, y)) continue;
                            if (first) { goal = new TilePos(x, y); first = false; }
                            else AddGoal(new TilePos(x, y));
                        }
                }
            }
            else if (guardSpot >= 0) goal = Defence.GuardSpots(s, d, player)[guardSpot];
            else if (lane >= 0)
            {
                // GetLane builds only with a structure standing.
                var b = FlowFieldCache.Of(s, d).LaneGoal(s, d, player, lane);
                var def = d.buildings[b.Def];
                goalBuildingId = b.Id;
                goal = Stream.Middle(s, d, b.Owner, b.Origin, def.width, def.height);
            }
            else if (targetId == Targets.Home(s))
            {
                var spots = Defence.GuardSpots(s, d, player);
                for (int i = 1; i < spots.Length; i++) AddGoal(spots[i]);
                goal = spots[0];
            }
            else goal = MovementSystem.TargetTile(s, player, targetId);
            AddGoal(goal);
        }

        // A goal tile on the map and in the window. Goals already added are skipped.
        void AddGoal(TilePos t)
        {
            int g = IndexOf(t.X, t.Y);
            if (g >= 0 && !work.IsGoal(g)) work.AddGoal(g);
        }

        // The whole window again: the ground, and so far only the goals.
        void Fill(FlowGround land, bool[] corridor, int factor)
        {
            KeepGoals();
            for (int y = 0; y < windowH; y++)
            {
                int row = (y + 1) * stride + 1, tile = (windowY0 + y) * width + windowX0;
                if (corridor == null) Array.Copy(land.Tiles, tile, ground, row, windowW);
                else for (int x = 0; x < windowW; x++) ground[row + x] = GroundAt(row + x, tile + x, land, corridor, factor);
                Array.Fill(cost, Unreachable, row, windowW);
                Array.Fill(next, -1, row, windowW);
            }
            for (int i = 0; i < goalCount; i++)
            {
                int g = goals[i];
                ground[g] = GroundAt(g, TileOf(g), land, corridor, factor);
                cost[g] = 0; next[g] = g;
            }
            reach = top = 0;
        }

        static int Beyond(int cost) { return cost + 5 * Straight; }

        // Somebody asks for tile i, which is not worked out yet: on from the edge of what is.
        void Reach(int i)
        {
            work.Begin();
            if (reach == 0) for (int g = 0; g < goalCount; g++) work.AddSeed(0, goals[g]);
            else for (int u = 0; u < cost.Length; u++) if (cost[u] > reach) Seed(u);
            TakeSeeds();
            reach = Spread(i, far);
        }

        // Dijkstra from the seeds: tiles whose cost and next are set, in work.Seeds. Expands from each tile the units step
        // into, so a tile's cost is the cost from it, entering each tile after it. Costs are small whole numbers, so the
        // open tiles wait in a ring of buckets, one per cost, rather than in a heap; tiles of one cost come out in any
        // order, and the tie rule is kept by comparing (cost, index) of the two ways on an equal cost.
        // It ends when every tile that costs no more than end is done, and tile to with a little beyond it (-1 for none);
        // what was only seen from there is Unreachable still. Returns how far all is done: Unreachable when nothing is left.
        int Spread(int to, int end)
        {
            work.OpenBuckets(span);
            int[] cost = this.cost, next = this.next, ground = this.ground, step = this.step;
            int settled = 0;
            bool all = true;
            while (work.Take(out int dist, out int v))
            {
                if (dist != cost[v]) continue; // a stale entry
                if (to >= 0 && cost[to] <= dist) { end = Math.Max(end, Beyond(dist)); to = -1; }
                if (to < 0 && dist > end) { cost[v] = Unreachable; next[v] = -1; all = false; continue; }
                int enter = ground[v] >> 2;
                if (enter == Impassable) continue; // can be left (a unit caught on a new site) but never entered
                settled++;
                if (dist > top) top = dist;
                int total = dist + enter * Straight;
                for (int k = 0; k < step.Length; k++)
                {
                    if (k == 4) total = dist + enter * Diagonal;
                    int u = v + step[k], old = cost[u];
                    if (total > old) continue;
                    if (k >= 4 && (ground[v + step[k & 1]] & ground[v + step[k < 6 ? 2 : 3]] & 2) == 0) continue;
                    if (total < old) { cost[u] = total; next[u] = v; work.Put(total, u); continue; }
                    int by = next[u];
                    // (A seed has no next while the neighbour its cost came from is itself a seed that got a better one.)
                    if (by < 0 || dist < cost[by] || (dist == cost[by] && v < by)) next[u] = v;
                }
            }
            work.Settled += settled;
            return all ? Unreachable : end;
        }

        void KeepGoals()
        {
            goalCount = work.GoalCount;
            if (goals == null || goals.Length < goalCount) goals = new int[goalCount];
            for (int i = 0; i < goalCount; i++) goals[i] = work.Goals[i];
        }

        // Works out again only what the changed tiles touch, as far as the field was worked out; false when Fill is cheaper:
        // the one goal moved, much more of it is worked out than anybody asks for, or so much changed (Fill then starts over, so
        // what this left half done does not matter).
        bool Repair(FlowGround land, bool[] corridor, int factor)
        {
            bool goalsMoved = goalCount != work.GoalCount;
            for (int i = 0; i < goalCount && !goalsMoved; i++) goalsMoved = !work.IsGoal(goals[i]);
            if ((goalsMoved && goalCount == 1) || land.Changes - landSeen > land.Changed.Length || reach == 0 || top / 2 > far) return false;

            int limit = windowW * windowH / FillShare;
            for (int k = landSeen; k < land.Changes; k++)
            {
                int tile = land.Changed[k % land.Changed.Length], i = IndexOf(tile % width, tile / width);
                if (i >= 0) Update(i, tile, land, corridor, factor);
            }
            for (int k = 0; k < goalCount && goalsMoved; k++) Update(goals[k], TileOf(goals[k]), land, corridor, factor);
            for (int k = 0; k < work.GoalCount && goalsMoved; k++) Update(work.Goals[k], TileOf(work.Goals[k]), land, corridor, factor);
            if (work.EdgeCount == 0 && !goalsMoved) return true;
            if (work.EdgeCount > limit) return false;
            int[] cost = this.cost, next = this.next, ground = this.ground, step = this.step, edge = work.Edge, lost = work.Lost;

            // The tiles whose route is gone: their step costs more now or cannot be made, or they were goals and are not any
            // more; then every tile whose route runs over one of those. (All are found on the old costs first.)
            int count = 0;
            for (int i = 0; i < work.EdgeCount; i++)
            {
                int u = edge[i], v = next[u];
                if (v < 0 || v == u) continue;
                int w = StepCost(u, v);
                if (w < 0 || cost[v] + w > cost[u]) lost[count++] = u;
            }
            for (int i = 0; i < goalCount && goalsMoved; i++) if (!work.IsGoal(goals[i])) lost[count++] = goals[i];
            for (int i = 0; i < count; i++) { cost[lost[i]] = Unreachable; next[lost[i]] = -1; }
            for (int head = 0; head < count; head++)
            {
                if (count > limit) return false;
                int v = lost[head];
                for (int k = 0; k < step.Length; k++)
                {
                    int u = v + step[k];
                    if (next[u] != v) continue;
                    cost[u] = Unreachable; next[u] = -1;
                    lost[count++] = u;
                }
            }

            // Where the new routes start from: new goals, lost tiles beside one that kept its route, and tiles with a
            // changed step that is a better way now. All are looked for before any is set.
            KeepGoals();
            for (int i = 0; i < goalCount && goalsMoved; i++) if (cost[goals[i]] != 0) work.AddSeed(0, goals[i]);
            for (int i = 0; i < count; i++) Seed(lost[i]);
            for (int i = 0; i < work.EdgeCount; i++) Seed(edge[i]); // one that was lost too comes in twice, which does no harm
            for (int i = 0; i < goalCount; i++) next[goals[i]] = goals[i];
            TakeSeeds();
            Spread(-1, reach);
            // A changed step may tie with the way a tile had, without bettering it.
            for (int i = 0; i < work.EdgeCount; i++) ChooseNext(edge[i]);
            return true;
        }

        int TileOf(int i) { return (windowY0 + i / stride - 1) * width + windowX0 + i % stride - 1; }

        // Takes over what a tile is now; when that is something else, the steps to it and round it may have changed.
        void Update(int i, int tile, FlowGround land, bool[] corridor, int factor)
        {
            int now = GroundAt(i, tile, land, corridor, factor);
            if (now == ground[i]) return;
            ground[i] = now;
            work.AddEdge(i);
            for (int k = 0; k < step.Length; k++) if (cost[i + step[k]] >= 0) work.AddEdge(i + step[k]); // not the rim
        }

        // What stepping from u to its neighbour v costs, or -1 where that step cannot be made.
        int StepCost(int u, int v)
        {
            int k = 0;
            while (u + step[k] != v) k++;
            return StepCost(u, v, k);
        }

        int StepCost(int u, int v, int k)
        {
            int enter = ground[v] >> 2;
            if (enter == Impassable) return -1;
            if (k < 4) return enter * Straight;
            return (ground[u + step[k & 1]] & ground[u + step[k < 6 ? 2 : 3]] & 2) == 0 ? -1 : enter * Diagonal;
        }

        // The cheapest way on from u over its neighbours as they stand, noted when it betters what u has.
        void Seed(int u)
        {
            int best = cost[u];
            if (best == 0 || work.IsGoal(u)) return;
            int was = best;
            for (int k = 0; k < step.Length; k++)
            {
                int v = u + step[k], from = cost[v];
                if (from < 0 || from >= best) continue;
                int w = StepCost(u, v, k);
                if (w >= 0 && from + w < best) best = from + w;
            }
            if (best < was) work.AddSeed(best, u);
        }

        // The seeds take their costs, and then each its next tile.
        void TakeSeeds()
        {
            for (int i = 0; i < work.SeedCount; i++)
            {
                long seed = work.Seeds[i];
                int u = (int)(seed & 0xFFFFFFFFL), to = (int)(seed >> 32);
                if (to < cost[u]) cost[u] = to;
            }
            for (int i = 0; i < work.SeedCount; i++) ChooseNext((int)(work.Seeds[i] & 0xFFFFFFFFL));
        }

        // The next tile by the rule, from the costs as they stand.
        void ChooseNext(int u)
        {
            if (next[u] == u) return;
            int best = -1;
            for (int k = 0; k < step.Length && cost[u] != Unreachable; k++)
            {
                int v = u + step[k], from = cost[v];
                if (from < 0 || from >= cost[u]) continue;
                int w = StepCost(u, v, k);
                if (w < 0 || from + w != cost[u]) continue;
                if (best < 0 || from < cost[best] || (from == cost[best] && v < best)) best = v;
            }
            next[u] = best;
        }

        /// <summary>For tests and measuring: how many tiles this match's fields have worked through so far, over all builds.</summary>
        public static long Worked(MatchState s) { return s.FlowFields == null ? 0 : s.FlowFields.Work.Settled; }

        /// <summary>For tests: whether the field is tile for tile the one the plainest Dijkstra over the same ground gives, as far as it is worked out or, once every tile was asked for, everywhere.</summary>
        public bool MatchesPlain(bool everywhere = false)
        {
            var plainCost = new int[cost.Length];
            var plainNext = new int[cost.Length];
            var open = new System.Collections.Generic.SortedSet<long>(); // by cost, then by tile
            for (int i = 0; i < cost.Length; i++) { plainCost[i] = cost[i] == -1 ? -1 : Unreachable; plainNext[i] = -1; }
            for (int i = 0; i < goalCount; i++) { plainCost[goals[i]] = 0; plainNext[goals[i]] = goals[i]; open.Add(goals[i]); }
            while (open.Count > 0)
            {
                long least = open.Min;
                open.Remove(least);
                int v = (int)(least & 0xFFFFFFFFL);
                for (int k = 0; k < step.Length; k++)
                {
                    int u = v + step[k], w = plainCost[u] < 0 ? -1 : StepCost(u, v, StepBack(k));
                    if (w < 0 || plainCost[v] + w >= plainCost[u]) continue;
                    open.Remove(((long)plainCost[u] << 32) | (uint)u);
                    plainCost[u] = plainCost[v] + w;
                    plainNext[u] = v;
                    open.Add(((long)plainCost[u] << 32) | (uint)u);
                }
            }
            for (int i = 0; i < cost.Length; i++)
            {
                bool done = everywhere || plainCost[i] <= reach;
                if (cost[i] != (done ? plainCost[i] : Unreachable) || next[i] != (done ? plainNext[i] : -1)) return false;
            }
            return true;
        }

        // The step that undoes step k.
        static int StepBack(int k) { return k < 4 ? k ^ 1 : 11 - k; }
    }

    /// <summary>
    /// The ground of the whole map as one side's fighters or haulers see it, shared by all of their fields: terrain, then
    /// every building's footprint over it: own impassable, enemy at the rule's cost.
    /// </summary>
    internal sealed class FlowGround
    {
        /// <summary>Per tile four times the cost of entering it (or Impassable), plus 2 when a diagonal may pass its corner
        /// (no building, water or mesa on it), plus 1 when the cost is a building's.</summary>
        public int[] Tiles;
        /// <summary>How many times a tile came out different so far, and the last of those tiles, in a list that goes round.</summary>
        public int Changes;
        public int[] Changed;
        /// <summary>The highest cost of entering a tile.</summary>
        public int Dearest;
        int[] before, bare; // bare: the ground with no buildings on it
        int version, tick, tileChanges, bareDearest;
        bool[] shut;

        /// <summary>Works it out again unless nothing it is made of can have changed since the last time.</summary>
        public void Refresh(MatchState s, GameDefs d, int player, bool hauler, int[] terrainCosts)
        {
            var map = s.Map;
            var shutNow = map.Features != null ? map.Features.Shut : null;
            bool sameLand = Tiles != null && tileChanges == map.TileChanges && ReferenceEquals(shut, shutNow);
            if (sameLand && version == s.Occupancy.Version && tick == s.Tick) return;
            version = s.Occupancy.Version; tick = s.Tick; tileChanges = map.TileChanges; shut = shutNow;
            int n = map.Width * map.Height, width = map.Width;
            if (Tiles == null) { Tiles = new int[n]; before = new int[n]; bare = new int[n]; Changed = new int[n]; }
            if (!sameLand)
            {
                bool blocked = map.Features != null && map.Features.AnyBlockedNow; // maps round: no corner of water or mesa
                bareDearest = 1;
                for (int i = 0; i < n; i++)
                {
                    int enter = terrainCosts[(int)map.Tiles[i]];
                    bare[i] = enter * 4 + (blocked && map.Features.BlockedAt(i % width, i / width) ? 0 : 2);
                    if (enter > bareDearest) bareDearest = enter;
                }
            }
            var old = Tiles; Tiles = before; before = old;
            Array.Copy(bare, Tiles, n);
            Dearest = bareDearest;

            var ids = s.Occupancy.Ids;
            int enemyCost = d.rules.enemyBuildingPathCost;
            for (int b = 0; b < s.Buildings.Count; b++)
            {
                var building = s.Buildings[b];
                var def = d.buildings[building.Def];
                // Walls round: the player's own gate keeps its terrain cost; a wall piece costs an enemy its own rate.
                bool ours = !Sides.Hostile(s, building.Owner, player), gate = ours && Walls.IsGateDef(s, building.Def);
                int value = ours || hauler ? FlowField.Impassable : Walls.EnemyPathCost(s, d, building, enemyCost);
                if (value > Dearest) Dearest = value;
                for (int y = Math.Max(building.Origin.Y, 0); y < building.Origin.Y + def.height && y < map.Height; y++)
                    for (int x = Math.Max(building.Origin.X, 0); x < building.Origin.X + def.width && x < width; x++)
                    {
                        int i = y * width + x;
                        if (ids[i] == building.Id) Tiles[i] = gate ? Tiles[i] & ~2 : value * 4 + 1;
                    }
            }

            for (int row = 0; row < n; row += width)
            {
                if (Tiles.AsSpan(row, width).SequenceEqual(before.AsSpan(row, width))) continue;
                for (int i = row; i < row + width; i++) if (Tiles[i] != before[i]) Changed[Changes++ % n] = i;
            }
        }
    }

    /// <summary>
    /// What building a flow field needs on the side, shared by all of a match's fields. Tiles are indexes into the arrays
    /// of the field being built; a mark counts while it holds the current stamp, so nothing is cleared between builds.
    /// </summary>
    internal sealed class FlowFieldWork
    {
        readonly int[] goalMark, edgeMark;
        int stamp;
        public int[] Goals = new int[32];
        public int GoalCount;
        /// <summary>Tiles with a step that may have changed, each once.</summary>
        public readonly int[] Edge;
        public int EdgeCount;
        /// <summary>Tiles that lost their route.</summary>
        public readonly int[] Lost;
        /// <summary>Where Spread starts: cost in the high half, tile in the low.</summary>
        public long[] Seeds = new long[256];
        public int SeedCount;
        /// <summary>Tiles worked through so far, over all builds: the measure of the work done.</summary>
        public long Settled;

        // The buckets: one list of entries per cost, in a ring wider than the longest step. A seed goes in when its cost
        // is reached, as the seeds may lie further apart than the ring is wide.
        int[] first = new int[1024];
        int[] entryTile, entryNext;
        int entries, waiting, at, ring, seedsIn;

        readonly int[] terrainCosts;

        public FlowFieldWork(int tiles)
        {
            goalMark = new int[tiles]; edgeMark = new int[tiles];
            Edge = new int[tiles]; Lost = new int[tiles];
            entryTile = new int[tiles * 2]; entryNext = new int[tiles * 2];
            int kinds = 0;
            foreach (Terrain t in Enum.GetValues(typeof(Terrain))) kinds = Math.Max(kinds, (int)t + 1);
            terrainCosts = new int[kinds];
        }

        public void Begin() { stamp++; GoalCount = 0; EdgeCount = 0; SeedCount = 0; }

        public bool IsGoal(int i) { return goalMark[i] == stamp; }

        public void AddGoal(int i)
        {
            goalMark[i] = stamp;
            if (GoalCount == Goals.Length) Array.Resize(ref Goals, GoalCount * 2);
            Goals[GoalCount++] = i;
        }

        public void AddEdge(int i)
        {
            if (edgeMark[i] == stamp) return;
            edgeMark[i] = stamp;
            Edge[EdgeCount++] = i;
        }

        public void AddSeed(int cost, int i)
        {
            if (SeedCount == Seeds.Length) Array.Resize(ref Seeds, SeedCount * 2);
            Seeds[SeedCount++] = ((long)cost << 32) | (uint)i;
        }

        /// <summary>What entering each kind of terrain costs, by its number.</summary>
        public int[] TerrainCosts(GameDefs d, bool hauler)
        {
            for (int i = 0; i < terrainCosts.Length; i++) terrainCosts[i] = TerrainRules.EnterCost(d, (Terrain)i, hauler);
            return terrainCosts;
        }

        /// <summary>Empties the buckets, for steps that cost less than span, and lines up the seeds.</summary>
        public void OpenBuckets(int span)
        {
            ring = 1024;
            while (ring < span) ring *= 2;
            if (first.Length < ring) first = new int[ring];
            for (int i = 0; i < ring; i++) first[i] = -1;
            entries = waiting = at = seedsIn = 0;
            if (SeedCount > 1) Array.Sort(Seeds, 0, SeedCount);
        }

        public void Put(int cost, int tile)
        {
            if (entries == entryTile.Length)
            {
                Array.Resize(ref entryTile, entries * 2);
                Array.Resize(ref entryNext, entries * 2);
            }
            int b = cost & (ring - 1);
            entryTile[entries] = tile;
            entryNext[entries] = first[b];
            first[b] = entries++;
            waiting++;
        }

        /// <summary>The next tile by cost, with the cost it was put in at; false when none is left.</summary>
        public bool Take(out int cost, out int tile)
        {
            while (true)
            {
                if (waiting == 0)
                {
                    if (seedsIn == SeedCount) { cost = tile = 0; return false; }
                    at = (int)(Seeds[seedsIn] >> 32);
                }
                while (seedsIn < SeedCount && Seeds[seedsIn] >> 32 == at) Put(at, (int)(Seeds[seedsIn++] & 0xFFFFFFFFL));
                int e = first[at & (ring - 1)];
                if (e < 0) { at++; continue; }
                first[at & (ring - 1)] = entryNext[e];
                waiting--;
                cost = at; tile = entryTile[e];
                return true;
            }
        }
    }

    /// <summary>
    /// The flow fields of one match, one per player and target, one per player and guard spot and one per player and
    /// lane, the guard spots themselves by occupancy version, each lane's corridor mask and next enemy structure, and
    /// the scratch that builds them. All of it is derived from the state, so none of it is in the checksum.
    /// </summary>
    internal sealed class FlowFieldCache
    {
        public readonly int TargetsPerPlayer, GuardsPerPlayer, LanesPerPlayer;
        public readonly FlowField[] Fields, GuardFields, LaneFields;
        public readonly TilePos[][] Spots;
        public readonly int[] SpotsVersion;
        public readonly bool[][] Corridors;
        public readonly FlowFieldWork Work;
        /// <summary>How many builds worked a whole field out, or only the part that changed (for tests and measuring).</summary>
        public int Fills, Repairs;
        /// <summary>QA 2 I2: hauler fields by building id * 8 + player.</summary>
        public readonly System.Collections.Generic.Dictionary<int, FlowField> HaulFields = new System.Collections.Generic.Dictionary<int, FlowField>();
        public readonly System.Collections.Generic.Dictionary<int, FlowField> PointFields = new System.Collections.Generic.Dictionary<int, FlowField>();
        // Lanes.NextEnemyStructure per player and lane, with the occupancy version it was found at.
        readonly Building[] laneGoals;
        readonly int[] laneGoalsVersion;

        FlowFieldCache(int players, int targetsPerPlayer, int guardsPerPlayer, int lanes, int rimmed)
        {
            TargetsPerPlayer = targetsPerPlayer;
            GuardsPerPlayer = guardsPerPlayer;
            LanesPerPlayer = lanes;
            Fields = new FlowField[players * targetsPerPlayer];
            GuardFields = new FlowField[players * guardsPerPlayer];
            LaneFields = new FlowField[players * lanes];
            Corridors = new bool[lanes][];
            laneGoals = new Building[players * lanes];
            laneGoalsVersion = new int[players * lanes];
            for (int i = 0; i < laneGoalsVersion.Length; i++) laneGoalsVersion[i] = -1;
            Spots = new TilePos[players][];
            SpotsVersion = new int[players];
            for (int i = 0; i < players; i++) SpotsVersion[i] = -1;
            Work = new FlowFieldWork(rimmed);
            grounds = new FlowGround[Math.Max(players, Sides.MaxSeats) * 2];
        }

        // Per team, for its fighters and for its haulers: friend and foe are the same for all of a team's players.
        readonly FlowGround[] grounds;

        /// <summary>The ground as the player's fighters or haulers see it now.</summary>
        public FlowGround GroundFor(MatchState s, GameDefs d, int player, bool hauler)
        {
            int k = Sides.TeamOf(s, player) * 2 + (hauler ? 1 : 0);
            var g = grounds[k] ?? (grounds[k] = new FlowGround());
            g.Refresh(s, d, player, hauler, Work.TerrainCosts(d, hauler)); // haulers walk forest at full speed; maps round: water and mesa Impassable
            return g;
        }

        /// <summary>The match's cache, made on first use.</summary>
        public static FlowFieldCache Of(MatchState s, GameDefs d)
        {
            if (s.FlowFields == null)
                s.FlowFields = new FlowFieldCache(s.Players.Length, Targets.Count(s), Defence.SlotCount(d), Lanes.Count(s.Map),
                    (s.Map.Width + 2) * (s.Map.Height + 2));
            return s.FlowFields;
        }

        /// <summary>
        /// <see cref="Lanes.NextEnemyStructure"/> for the player and lane, found again only when Occupancy.Version has
        /// changed or the one found last has fallen: a structure leaves the answer only by falling, and any other
        /// change to the buildings moves the version.
        /// </summary>
        public Building LaneGoal(MatchState s, GameDefs d, int player, int lane)
        {
            int slot = player * LanesPerPlayer + lane;
            var b = laneGoals[slot];
            if (laneGoalsVersion[slot] != s.Occupancy.Version || b == null || b.Hp <= 0)
            {
                b = Lanes.FindNext(s, d, player, lane);
                laneGoals[slot] = b;
                laneGoalsVersion[slot] = s.Occupancy.Version;
            }
            return b;
        }
    }
}
