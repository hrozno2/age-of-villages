namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Cheapest route from every tile to one player's target, by Dijkstra from the goal over 8-connected tiles.
    /// Entering a tile costs 1 on open ground, 2 in forest and enemyBuildingPathCost on an enemy building (building
    /// sites included); the player's own buildings are impassable; the goal is always enterable. A straight step
    /// weighs 10 and a diagonal 14, so Cost is in tenths of a step. A diagonal needs both tiles beside it free of
    /// buildings, so no route cuts a building's corner.
    /// </summary>
    public sealed class FlowField
    {
        public const int Unreachable = int.MaxValue;
        const int Straight = 10, Diagonal = 14, Impassable = -1;

        // Neighbour order is fixed: the four straight steps, then the four diagonals.
        static readonly int[] StepX = { 1, -1, 0, 0, 1, -1, 1, -1 };
        static readonly int[] StepY = { 0, 0, 1, -1, 1, 1, -1, -1 };

        readonly int player, targetId, width, height;
        readonly int[] cost, next, enter;
        int builtVersion;
        TilePos goal;

        FlowField(int player, int targetId, int width, int height)
        {
            this.player = player;
            this.targetId = targetId;
            this.width = width;
            this.height = height;
            cost = new int[width * height];
            next = new int[width * height];
            enter = new int[width * height];
        }

        /// <summary>The tile the field leads to.</summary>
        public TilePos Goal { get { return goal; } }

        /// <summary>
        /// The player's field to the target (0..Points.Length-1 a point, Points.Length the enemy town), built on first
        /// use and rebuilt when Occupancy.Version has changed since. Null for an unknown player or target.
        /// </summary>
        public static FlowField Get(MatchState s, GameDefs d, int player, int targetId)
        {
            if (player < 0 || player >= s.Players.Length || targetId < 0 || targetId > s.Points.Length) return null;
            if (s.FlowFields == null) s.FlowFields = new FlowFieldCache(s.Players.Length, s.Points.Length + 1, s.Map.Width * s.Map.Height);
            var cache = s.FlowFields;
            int slot = player * cache.TargetsPerPlayer + targetId;
            var f = cache.Fields[slot];
            if (f == null)
            {
                f = new FlowField(player, targetId, s.Map.Width, s.Map.Height);
                cache.Fields[slot] = f;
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
            goal = MovementSystem.TargetTile(s, player, targetId);
            int g = goal.Y * width + goal.X;
            FillEnterCosts(s, d);
            enter[g] = 1;

            for (int i = 0; i < cost.Length; i++) { cost[i] = Unreachable; next[i] = -1; }
            heap.Clear();
            cost[g] = 0;
            next[g] = g;
            heap.Push(0, g);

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
                    if (ux < 0 || uy < 0 || ux >= width || uy >= height) continue;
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

        // Terrain first, then every building's footprint over it: own impassable, enemy at the rule's cost.
        void FillEnterCosts(MatchState s, GameDefs d)
        {
            var map = s.Map;
            for (int i = 0; i < enter.Length; i++) enter[i] = map.Tiles[i] == Terrain.Forest ? 2 : 1;
            int enemyCost = d.rules.enemyBuildingPathCost;
            for (int b = 0; b < s.Buildings.Count; b++)
            {
                var building = s.Buildings[b];
                var def = d.buildings[building.Def];
                int value = building.Owner == player ? Impassable : enemyCost;
                for (int y = building.Origin.Y; y < building.Origin.Y + def.height; y++)
                    for (int x = building.Origin.X; x < building.Origin.X + def.width; x++)
                    {
                        if (x < 0 || y < 0 || x >= width || y >= height) continue;
                        if (s.Occupancy.BuildingAt(new TilePos(x, y)) != building.Id) continue;
                        enter[y * width + x] = value;
                    }
            }
        }

        static bool Free(MatchState s, int x, int y)
        {
            return s.Occupancy.BuildingAt(new TilePos(x, y)) == 0;
        }
    }

    /// <summary>The flow fields of one match, one per player and target, and the scratch heap that builds them.</summary>
    internal sealed class FlowFieldCache
    {
        public readonly int TargetsPerPlayer;
        public readonly FlowField[] Fields;
        public readonly MinHeap Heap;

        public FlowFieldCache(int players, int targetsPerPlayer, int tiles)
        {
            TargetsPerPlayer = targetsPerPlayer;
            Fields = new FlowField[players * targetsPerPlayer];
            // Every push is a strict improvement through one of a tile's 8 neighbours, plus the goal.
            Heap = new MinHeap(tiles * 8 + 1);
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
