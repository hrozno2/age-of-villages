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
        const int Straight = 10, Diagonal = 14, Impassable = -1;

        // Neighbour order is fixed: the four straight steps, then the four diagonals.
        static readonly int[] StepX = { 1, -1, 0, 0, 1, -1, 1, -1 };
        static readonly int[] StepY = { 0, 0, 1, -1, 1, 1, -1, -1 };

        readonly int player, targetId, guardSpot, lane, width, height;
        // QA 2 I2: a hauler field leads to this building's footprint; 0 for the other kinds.
        readonly int haulTo;
        // Playtest 4: a field to one tile (a hero's walk target); -1 for the other kinds.
        int pointTile = -1;
        readonly int[] cost, next, enter;
        int builtVersion, goalBuildingId;
        int windowX0, windowY0, windowX1, windowY1;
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
            cost = new int[width * height];
            next = new int[width * height];
            enter = new int[width * height];
            // Tiles outside a guard field's window are never reached, so they stay like this for good.
            for (int i = 0; i < cost.Length; i++) { cost[i] = Unreachable; next[i] = -1; }
        }

        /// <summary>The tile the field leads to (the first goal, for a field with several).</summary>
        public TilePos Goal { get { return goal; } }

        /// <summary>
        /// The player's field to the target (see <see cref="Targets"/>), built on first use and rebuilt when
        /// Occupancy.Version has changed since. Null for an unknown player or target.
        /// </summary>
        public static FlowField Get(MatchState s, GameDefs d, int player, int targetId)
        {
            if (player < 0 || player >= s.Players.Length || targetId < 0 || targetId >= Targets.Count(s)) return null;
            var cache = FlowFieldCache.Of(s, d);
            int slot = player * cache.TargetsPerPlayer + targetId;
            var f = cache.Fields[slot];
            if (f == null)
            {
                f = new FlowField(player, targetId, -1, -1, s.Map.Width, s.Map.Height);
                cache.Fields[slot] = f;
                f.Build(s, d, cache.Heap);
            }
            else if (f.builtVersion != s.Occupancy.Version) f.Build(s, d, cache.Heap);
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
                f.Build(s, d, cache.Heap);
            }
            else if (f.builtVersion != s.Occupancy.Version) f.Build(s, d, cache.Heap);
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
            var cache = FlowFieldCache.Of(s, d);
            var goalBuilding = cache.LaneGoal(s, d, player, lane);
            if (goalBuilding == null) return null;
            int slot = player * cache.LanesPerPlayer + lane;
            var f = cache.LaneFields[slot];
            if (f == null)
            {
                f = new FlowField(player, -1, -1, lane, s.Map.Width, s.Map.Height);
                cache.LaneFields[slot] = f;
                f.Build(s, d, cache.Heap);
            }
            else if (f.builtVersion != s.Occupancy.Version || f.goalBuildingId != goalBuilding.Id) f.Build(s, d, cache.Heap);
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
                f.Build(s, d, cache.Heap);
            }
            else if (f.builtVersion != s.Occupancy.Version) f.Build(s, d, cache.Heap);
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
                f.Build(s, d, cache.Heap);
            }
            else if (f.builtVersion != s.Occupancy.Version) f.Build(s, d, cache.Heap);
            return f;
        }

        /// <summary>
        /// Playtest 4: the player's field to any tile, for a hero whose straight walk to a point is blocked (the field
        /// to its goal may lead somewhere else, and stepping along that one walked it back into the same corner). The
        /// tile is rounded to even coordinates so a target that drifts reuses its field. Rebuilt when
        /// Occupancy.Version has changed.
        /// </summary>
        internal static FlowField GetPoint(MatchState s, GameDefs d, int player, TilePos to)
        {
            if (player < 0 || player >= s.Players.Length) return null;
            int x = Math.Max(0, Math.Min(s.Map.Width - 1, to.X)) & ~1, y = Math.Max(0, Math.Min(s.Map.Height - 1, to.Y)) & ~1;
            var cache = FlowFieldCache.Of(s, d);
            int tile = y * s.Map.Width + x, key = tile * 8 + player;
            if (!cache.PointFields.TryGetValue(key, out var f))
            {
                if (cache.PointFields.Count >= 32) cache.PointFields.Clear();
                f = new FlowField(player, -1, -1, -1, s.Map.Width, s.Map.Height) { pointTile = tile };
                cache.PointFields.Add(key, f);
                f.Build(s, d, cache.Heap);
            }
            else if (f.builtVersion != s.Occupancy.Version) f.Build(s, d, cache.Heap);
            return f;
        }

        /// <summary>The neighbour to step to; the tile itself at the goal, off the map, or where the goal is unreachable.</summary>
        public TilePos Next(TilePos t)
        {
            if (t.X < 0 || t.Y < 0 || t.X >= width || t.Y >= height) return t;
            int n = next[t.Y * width + t.X];
            return n < 0 ? t : new TilePos(n % width, n / width);
        }

        /// <summary>Route cost from the tile to the goal in tenths of a step; Unreachable off the map or with no route.</summary>
        public int Cost(TilePos t)
        {
            if (t.X < 0 || t.Y < 0 || t.X >= width || t.Y >= height) return Unreachable;
            return cost[t.Y * width + t.X];
        }

        void Build(MatchState s, GameDefs d, MinHeap heap)
        {
            builtVersion = s.Occupancy.Version;
            windowX0 = 0; windowY0 = 0; windowX1 = width - 1; windowY1 = height - 1;
            if (guardSpot >= 0) Defence.ZoneWindow(s, d, player, out windowX0, out windowY0, out windowX1, out windowY1);
            FillEnterCosts(s, d);
            for (int y = windowY0; y <= windowY1; y++)
                for (int x = windowX0, i = y * width + windowX0; x <= windowX1; x++, i++) { cost[i] = Unreachable; next[i] = -1; }
            heap.Clear();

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
                            else AddGoal(new TilePos(x, y), heap);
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
                goal = new TilePos(b.Origin.X + def.width / 2, b.Origin.Y + def.height / 2);
            }
            else if (targetId == Targets.Home(s))
            {
                var spots = Defence.GuardSpots(s, d, player);
                for (int i = 1; i < spots.Length; i++) AddGoal(spots[i], heap);
                goal = spots[0];
            }
            else goal = MovementSystem.TargetTile(s, player, targetId);
            AddGoal(goal, heap);

            // Expands from each tile the units step into, so cost[i] is the cost from i, entering each tile after it.
            while (heap.Count > 0)
            {
                heap.Pop(out int dist, out int v);
                if (dist != cost[v]) continue; // a stale entry
                int step = enter[v];
                if (step == Impassable) continue; // can be left (a unit caught on a new site) but never entered
                int vx = v % width, vy = v / width;
                for (int k = 0; k < 8; k++)
                {
                    int ux = vx + StepX[k], uy = vy + StepY[k];
                    if (ux < windowX0 || uy < windowY0 || ux > windowX1 || uy > windowY1) continue;
                    bool diagonal = k >= 4;
                    if (diagonal && (!Free(s, ux, vy) || !Free(s, vx, uy))) continue;
                    int u = uy * width + ux;
                    int nd = dist + step * (diagonal ? Diagonal : Straight);
                    if (nd >= cost[u]) continue;
                    cost[u] = nd;
                    next[u] = v;
                    heap.Push(nd, u);
                }
            }
        }

        // A goal tile on the map and in the window, made enterable, at cost 0. Goals already added are skipped.
        void AddGoal(TilePos t, MinHeap heap)
        {
            if (t.X < windowX0 || t.Y < windowY0 || t.X > windowX1 || t.Y > windowY1) return;
            int g = t.Y * width + t.X;
            if (cost[g] == 0) return;
            enter[g] = 1;
            cost[g] = 0;
            next[g] = g;
            heap.Push(0, g);
        }

        // Over the window only (the whole map for a target or lane field): terrain first (a lane field's times
        // offLanePathFactor outside its corridor), then every building's footprint over it: own impassable, enemy at
        // the rule's cost.
        void FillEnterCosts(MatchState s, GameDefs d)
        {
            var map = s.Map;
            for (int y = windowY0; y <= windowY1; y++)
                for (int x = windowX0, i = y * width + windowX0; x <= windowX1; x++, i++)
                    enter[i] = TerrainRules.EnterCost(d, map, i, haulTo != 0); // haulers walk forest at full speed; maps round: water and mesa Impassable
            if (lane >= 0)
            {
                var corridor = LaneCorridor.Mask(s, d, lane);
                int factor = d.lane.offLanePathFactor;
                for (int i = 0; i < enter.Length; i++)
                    if (!corridor[i] && enter[i] > 0) enter[i] *= factor;
            }
            int enemyCost = d.rules.enemyBuildingPathCost;
            for (int b = 0; b < s.Buildings.Count; b++)
            {
                var building = s.Buildings[b];
                var def = d.buildings[building.Def];
                // Walls round: the player's own gate keeps its terrain cost; a wall piece costs an enemy its own rate.
                bool ours = !Sides.Hostile(s, building.Owner, player);
                if (ours && Walls.IsGateDef(s, building.Def)) continue;
                int value = ours || haulTo != 0 ? Impassable : Walls.EnemyPathCost(s, d, building, enemyCost);
                for (int y = building.Origin.Y; y < building.Origin.Y + def.height; y++)
                    for (int x = building.Origin.X; x < building.Origin.X + def.width; x++)
                    {
                        if (x < windowX0 || y < windowY0 || x > windowX1 || y > windowY1) continue;
                        if (s.Occupancy.BuildingAt(new TilePos(x, y)) != building.Id) continue;
                        enter[y * width + x] = value;
                    }
            }
        }

        static bool Free(MatchState s, int x, int y)
        {
            return s.Occupancy.BuildingAt(new TilePos(x, y)) == 0 && !TerrainRules.Blocks(s, new TilePos(x, y)); // maps round: no corner of water or mesa
        }
    }

    /// <summary>
    /// The flow fields of one match, one per player and target, one per player and guard spot and one per player and
    /// lane, the guard spots themselves by occupancy version, each lane's corridor mask and next enemy structure, and
    /// the scratch heap that builds them. All of it is derived from the state, so none of it is in the checksum.
    /// </summary>
    internal sealed class FlowFieldCache
    {
        public readonly int TargetsPerPlayer, GuardsPerPlayer, LanesPerPlayer;
        public readonly FlowField[] Fields, GuardFields, LaneFields;
        public readonly TilePos[][] Spots;
        public readonly int[] SpotsVersion;
        public readonly bool[][] Corridors;
        public readonly MinHeap Heap;
        /// <summary>QA 2 I2: hauler fields by building id * 8 + player.</summary>
        public readonly System.Collections.Generic.Dictionary<int, FlowField> HaulFields = new System.Collections.Generic.Dictionary<int, FlowField>();
        public readonly System.Collections.Generic.Dictionary<int, FlowField> PointFields = new System.Collections.Generic.Dictionary<int, FlowField>();
        // Lanes.NextEnemyStructure per player and lane, with the occupancy version it was found at.
        readonly Building[] laneGoals;
        readonly int[] laneGoalsVersion;

        FlowFieldCache(int players, int targetsPerPlayer, int guardsPerPlayer, int lanes, int tiles)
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
            // Every push is a strict improvement through one of a tile's 8 neighbours, plus the goals.
            Heap = new MinHeap(tiles * 9 + 1);
        }

        /// <summary>The match's cache, made on first use.</summary>
        public static FlowFieldCache Of(MatchState s, GameDefs d)
        {
            if (s.FlowFields == null)
                s.FlowFields = new FlowFieldCache(s.Players.Length, Targets.Count(s), Defence.SlotCount(d), Lanes.Count(s.Map),
                    s.Map.Width * s.Map.Height);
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
                b = Lanes.NextEnemyStructure(s, d, player, lane);
                laneGoals[slot] = b;
                laneGoalsVersion[slot] = s.Occupancy.Version;
            }
            return b;
        }
    }

    /// <summary>Binary min-heap of (cost, tile) pairs ordered by cost, then by lower tile index.</summary>
    internal sealed class MinHeap
    {
        readonly long[] items;
        int count;

        public MinHeap(int capacity) { items = new long[capacity]; }

        public int Count { get { return count; } }

        public void Clear() { count = 0; }

        public void Push(int cost, int tile)
        {
            long key = ((long)cost << 32) | (uint)tile;
            int i = count++;
            items[i] = key;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (items[parent] <= key) break;
                items[i] = items[parent];
                i = parent;
            }
            items[i] = key;
        }

        public void Pop(out int cost, out int tile)
        {
            long top = items[0];
            cost = (int)(top >> 32);
            tile = (int)(top & 0xFFFFFFFFL);
            long last = items[--count];
            int i = 0;
            while (true)
            {
                int child = i * 2 + 1;
                if (child >= count) break;
                if (child + 1 < count && items[child + 1] < items[child]) child++;
                if (items[child] >= last) break;
                items[i] = items[child];
                i = child;
            }
            if (count > 0) items[i] = last;
        }
    }
}
