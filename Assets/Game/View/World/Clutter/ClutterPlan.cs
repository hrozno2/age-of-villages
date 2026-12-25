using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View
{
    /// <summary>A building as the clutter round it sees it.</summary>
    public struct ClutterSite
    {
        public int Id, Owner;
        public string Def;
        /// <summary>Footprint on the map, in tiles.</summary>
        public RectInt Plot;
        /// <summary>The door along the front (map x), or NaN without one. The front is the low-y side.</summary>
        public float Door;
        public bool Complete;
    }

    /// <summary>
    /// Says what lies where in the towns, drawing only. Every free tile decides for itself, from its own place and the
    /// oldest building beside it, whether a group stands on it and which; so the same town always looks the same, a new
    /// building clears its own plot and changes nothing further off, and nothing has to be remembered. Trodden paths run
    /// from every door round the buildings to the nearest street; paths, doors, streets, the Town Wall's line and the
    /// spots people work at stay clear.
    /// </summary>
    public sealed class ClutterPlan
    {
        /// <summary>The clear half-width of a street, from its middle line.</summary>
        public const float Street = 2.35f;
        const int Reach = 6, None = int.MaxValue;

        readonly DesertZones zones;
        readonly MapDef map;
        readonly HashSet<long> wallLine;
        readonly int w, h, seed;
        readonly bool[] open, street, claimed;
        readonly byte[] near, use;
        readonly int[] who, cost, next, doorAt;
        readonly List<int> queue = new List<int>();
        readonly int[] built; // the building on each tile when the plan was begun
        List<ClutterSite> sites;

        public readonly List<ClutterPiece> Pieces = new List<ClutterPiece>();
        /// <summary>Trodden paths as pieces from (x, y) to (z, w), and how many doors use each.</summary>
        public readonly List<Vector4> Trails = new List<Vector4>();
        public readonly List<int> TrailUse = new List<int>();

        public ClutterPlan(DesertZones zones, HashSet<long> wallLine, int seed)
        {
            this.zones = zones;
            this.wallLine = wallLine;
            this.seed = seed;
            map = zones.Map;
            w = map.Width; h = map.Height;
            int n = w * h;
            open = new bool[n]; street = new bool[n]; claimed = new bool[n];
            near = new byte[n]; use = new byte[n];
            built = new int[n]; who = new int[n]; cost = new int[n]; next = new int[n]; doorAt = new int[n];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var t = map.At(x, y);
                    bool ground = t == Terrain.Dirt || t == Terrain.Grass;
                    open[y * w + x] = ground && (wallLine == null || !wallLine.Contains(((long)x << 32) | (uint)y));
                    street[y * w + x] = ground && zones.RoadDistance(new Vector2(x + 0.5f, y + 0.5f)) < 2f;
                }
        }

        float Roll(int x, int y, int salt) { return Noise.Hash(x, y, seed * 11 + salt); }

        /// <summary>Plans both towns. share and smallShare thin it out for lower graphics (1 = all): what is left is a part
        /// of the same picture, never another one.</summary>
        public void Make(List<ClutterSite> buildings, Occupancy occupancy, float share, float smallShare, List<TilePos> gates = null)
        {
            Look(occupancy);
            Work(buildings, share, smallShare, gates);
        }

        /// <summary>Notes what is built where, for the <see cref="Work"/> to go by: the match may go on meanwhile.</summary>
        public void Look(Occupancy occupancy)
        {
            for (int y = 0, i = 0; y < h; y++)
                for (int x = 0; x < w; x++, i++) built[i] = occupancy.BuildingAt(new TilePos(x, y));
        }

        /// <summary>The planning itself. Reads nothing but its arguments, the zones and what <see cref="Look"/> noted, so
        /// it may run on another thread.</summary>
        public void Work(List<ClutterSite> buildings, float share, float smallShare, List<TilePos> gates)
        {
            sites = buildings;
            Pieces.Clear(); Trails.Clear(); TrailUse.Clear();
            System.Array.Clear(claimed, 0, claimed.Length);
            System.Array.Clear(use, 0, use.Length);
            for (int i = 0; i < near.Length; i++) { near[i] = 255; who[i] = -1; doorAt[i] = -1; next[i] = -1; cost[i] = None; }
            for (int i = 0; i < sites.Count; i++) Stamp(i);
            // A gate draws tracks from further off, but nobody leaves things in it.
            if (gates != null)
                foreach (var g in gates)
                    for (int y = Mathf.Max(0, g.Y - 10); y <= Mathf.Min(h - 1, g.Y + 10); y++)
                        for (int x = Mathf.Max(0, g.X - 10); x <= Mathf.Min(w - 1, g.X + 10); x++)
                            if (near[y * w + x] > Reach) near[y * w + x] = Reach;
            Tread(gates);
            Long();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (near[y * w + x] <= 4 && Free(x, y)) Tile(x, y);
            if (share >= 1f && smallShare >= 1f) return;
            int kept = 0;
            for (int i = 0; i < Pieces.Count; i++)
                if (Noise.Hash(Pieces[i].Seed, 5, 8831) < (Pieces[i].Small ? smallShare : share)) Pieces[kept++] = Pieces[i];
            Pieces.RemoveRange(kept, Pieces.Count - kept);
        }

        // Marks how near each tile is to a building, and the oldest building within two tiles, whose trade the tile shows.
        void Stamp(int site)
        {
            var p = sites[site].Plot;
            for (int y = Mathf.Max(0, p.yMin - Reach); y < Mathf.Min(h, p.yMax + Reach); y++)
                for (int x = Mathf.Max(0, p.xMin - Reach); x < Mathf.Min(w, p.xMax + Reach); x++)
                {
                    int d = Mathf.Max(Mathf.Max(p.xMin - x, x - p.xMax + 1), Mathf.Max(p.yMin - y, y - p.yMax + 1));
                    int i = y * w + x;
                    if (d < near[i]) near[i] = (byte)Mathf.Max(0, d);
                    if (d <= 2 && (who[i] < 0 || sites[site].Id < sites[who[i]].Id)) who[i] = site;
                }
        }

        bool Free(int x, int y)
        {
            return x >= 0 && y >= 0 && x < w && y < h && open[y * w + x] && built[y * w + x] == 0;
        }

        bool Built(int x, int y) { return x >= 0 && y >= 0 && x < w && y < h && built[y * w + x] != 0 && near[y * w + x] == 0; }

        // ---- trodden paths ----

        // Nobody walks tile middles: each tile has its own spot that every path over it goes through.
        Vector2 Spot(int i)
        {
            int x = i % w, y = i / w;
            return new Vector2(x + 0.5f + (Roll(x, y, 8801) - 0.5f) * 0.36f, y + 0.5f + (Roll(x, y, 8802) - 0.5f) * 0.36f);
        }

        /// <summary>The doorstep of a building (map x, z).</summary>
        public static Vector2 Doorstep(in ClutterSite s) { return new Vector2(s.Door, s.Plot.yMin - 0.15f); }

        void Tread(List<TilePos> gates)
        {
            // The way to the nearest street from every tile near a building, round whatever is built there.
            queue.Clear();
            for (int i = 0; i < near.Length; i++)
                if (near[i] <= Reach && street[i] && Free(i % w, i / w)) { cost[i] = Turning(i % w, i / w) ? 0 : 45; queue.Add(i); }
            for (int q = 0; q < queue.Count; q++)
            {
                int i = queue[q], x = i % w, y = i / w;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if ((dx == 0 && dy == 0) || !Free(x + dx, y + dy)) continue;
                        int to = (y + dy) * w + x + dx;
                        if (near[to] > Reach || street[to]) continue;
                        if (dx != 0 && dy != 0 && (!Free(x + dx, y) || !Free(x, y + dy))) continue;
                        int c = cost[i] + (dx != 0 && dy != 0 ? 14 : 10) + (near[to] <= 1 ? 3 : 0) + (int)(Roll(x + dx, y + dy, 8803) * 4f);
                        if (c >= cost[to]) continue;
                        cost[to] = c;
                        next[to] = i;
                        queue.Add(to);
                    }
            }
            for (int s = 0; s < sites.Count; s++)
            {
                var site = sites[s];
                if (float.IsNaN(site.Door)) continue;
                int x = Mathf.FloorToInt(site.Door), y = site.Plot.yMin - 1;
                if (!Free(x, y)) continue;
                int i = y * w + x;
                doorAt[i] = s;
                Walk(i);
            }
            if (gates != null)
                foreach (var g in gates)
                    for (int k = 0; k < 4; k++)
                    {
                        // In and out through the gate, on each side that has a way to the street.
                        int x = g.X + SideX[k], y = g.Y + SideY[k];
                        if (!Free(x, y) || cost[y * w + x] == None) continue;
                        Walk(y * w + x);
                        var p = Spot(y * w + x);
                        Trails.Add(new Vector4(g.X + 0.5f, g.Y + 0.5f, p.x, p.y));
                        TrailUse.Add(2);
                    }
            for (int i = 0; i < use.Length; i++)
            {
                if (doorAt[i] >= 0) { var d = Doorstep(sites[doorAt[i]]); var p = Spot(i); Trails.Add(new Vector4(d.x, d.y, p.x, p.y)); TrailUse.Add(1); }
                if (use[i] == 0) continue;
                Vector2 a = Spot(i), b = next[i] < 0 ? OnStreet(a) : Spot(next[i]);
                Trails.Add(new Vector4(a.x, a.y, b.x, b.y));
                TrailUse.Add(use[i]);
            }
        }

        // People leave a street at the same few places, so the paths of neighbours run together before they reach it.
        bool Turning(int x, int y)
        {
            int cx = x / 6, cy = y / 6;
            return x - cx * 6 - 1 == (int)(Roll(cx, cy, 8804) * 4f) || y - cy * 6 - 1 == (int)(Roll(cx, cy, 8805) * 4f);
        }

        void Walk(int i)
        {
            if (cost[i] == None) return;
            for (int guard = 0; guard < 64 && i >= 0; guard++) { if (use[i] < 255) use[i]++; i = next[i]; }
        }

        // Where a path that has come to the street joins its tracks: down the slope of the distance to its middle line.
        Vector2 OnStreet(Vector2 p)
        {
            const float e = 0.1f;
            float d = zones.RoadDistance(p);
            var g = new Vector2(zones.RoadDistance(p + new Vector2(e, 0f)) - zones.RoadDistance(p - new Vector2(e, 0f)), zones.RoadDistance(p + new Vector2(0f, e)) - zones.RoadDistance(p - new Vector2(0f, e)));
            return g.sqrMagnitude < 1e-6f ? p : p - g.normalized * Mathf.Max(0f, d - 0.4f);
        }

        static float ToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            return (a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude)) - p).magnitude;
        }

        /// <summary>True when something of this radius here would lie on a doorstep or a trodden path.</summary>
        public bool OnPath(Vector2 p, float r)
        {
            int px = Mathf.FloorToInt(p.x), py = Mathf.FloorToInt(p.y);
            for (int y = Mathf.Max(0, py - 1); y <= Mathf.Min(h - 1, py + 1); y++)
                for (int x = Mathf.Max(0, px - 1); x <= Mathf.Min(w - 1, px + 1); x++)
                {
                    int i = y * w + x;
                    if (doorAt[i] >= 0)
                    {
                        var d = Doorstep(sites[doorAt[i]]);
                        if ((d - p).magnitude < 0.42f + r || ToSegment(p, d, Spot(i)) < 0.3f + r) return true;
                    }
                    if (use[i] > 0 && next[i] >= 0 && ToSegment(p, Spot(i), Spot(next[i])) < 0.24f + 0.04f * Mathf.Min(3, (int)use[i]) + r) return true;
                }
            return false;
        }

        /// <summary>True when nothing of this radius may lie here: a building, street, path, door, wall line, or work spot.</summary>
        public bool Blocked(Vector2 p, float r)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
            if (!Free(x, y)) return true;
            float e = r * 0.75f;
            if (!Free(Mathf.FloorToInt(p.x - e), y) || !Free(Mathf.FloorToInt(p.x + e), y) || !Free(x, Mathf.FloorToInt(p.y - e)) || !Free(x, Mathf.FloorToInt(p.y + e))) return true;
            if (zones.RoadDistance(p) < Street + r || zones.ClearDistance(p) < r - 0.4f || zones.ArroyoDistance(p) < 3.2f + r) return true;
            return OnPath(p, r);
        }

        // ---- what stands where ----

        // Busy corners and quiet ones, a few tiles across.
        float Busy(int x, int y) { return Mathf.Clamp01((Noise.Value(x * 0.29f + 3.7f, y * 0.29f, seed * 3 + 8810) - 0.3f) / 0.36f); }

        bool Put(Clutter kind, Vector2 at, float yaw, int id, float lean = 4f)
        {
            float scale = 1f + (Noise.Hash(id, 1, 8820) - 0.5f) * 0.28f, r = ClutterPiece.RadiusOf(kind) * scale;
            if (Blocked(at, r)) return false;
            Pieces.Add(new ClutterPiece
            {
                Kind = kind, At = at, Yaw = yaw, Scale = scale, Seed = id,
                Pitch = (Noise.Hash(id, 2, 8820) - 0.5f) * 2f * lean, Roll = (Noise.Hash(id, 3, 8820) - 0.5f) * 2f * lean,
            });
            return true;
        }

        // One long thing to a square of four tiles at most, over two of them: stacked lumber, a cart, a fence, washing.
        void Long()
        {
            for (int by = 0; by + 1 < h; by += 2)
                for (int bx = 0; bx + 1 < w; bx += 2)
                {
                    if (near[by * w + bx] > 4) continue;
                    float roll = Roll(bx, by, 8811);
                    if (roll > 0.2f + 0.34f * Busy(bx, by)) continue;
                    bool flat = Roll(bx, by, 8812) < 0.5f, second = Roll(bx, by, 8813) < 0.5f;
                    int x0 = bx + (!flat && second ? 1 : 0), y0 = by + (flat && second ? 1 : 0), x1 = x0 + (flat ? 1 : 0), y1 = y0 + (flat ? 0 : 1);
                    if (!Free(x0, y0) || !Free(x1, y1)) continue;
                    int a = y0 * w + x0, b = y1 * w + x1;
                    if (near[a] > 3 && near[b] > 3) continue;
                    int site = Older(who[a], who[b]);
                    // Walls along its side: it stands close against them.
                    int sx = flat ? 0 : 1, sy = flat ? 1 : 0;
                    bool low = Built(x0 - sx, y0 - sy) || Built(x1 - sx, y1 - sy), high = Built(x0 + sx, y0 + sy) || Built(x1 + sx, y1 + sy);
                    var trade = site < 0 ? Yard : Trade.Of(sites[site]);
                    var list = low || high ? trade.Long : trade.LongOpen;
                    var kind = list[(int)(Roll(bx, by, 8814) * list.Length)];
                    float shift = low == high ? (Roll(bx, by, 8815) - 0.5f) * 0.3f : low ? -0.16f : 0.16f;
                    var at = new Vector2((x0 + x1 + 1) * 0.5f + sx * shift, (y0 + y1 + 1) * 0.5f + sy * shift);
                    var along = new Vector2(1 - sx, 1 - sy) * 0.62f;
                    if (Blocked(at - along, 0.2f) || Blocked(at, 0.24f) || Blocked(at + along, 0.2f)) continue;
                    float turn = kind == Clutter.Cart ? 34f : kind == Clutter.Fence || kind == Clutter.WashLine ? 8f : 14f;
                    int id = bx * 7919 + by * 104729 + seed * 31;
                    float yaw = (flat ? 0f : 90f) + (low && !high ? 180f : 0f) + (Roll(bx, by, 8816) - 0.5f) * turn;
                    if (!Put(kind, at, yaw, id, 1.5f)) continue;
                    claimed[a] = claimed[b] = true;
                    // Something smaller leans at its end.
                    var end = at + (Roll(bx, by, 8817) < 0.5f ? -along : along) * 1.35f + new Vector2(sx, sy) * (low ? 0.3f : -0.3f);
                    if (Roll(bx, by, 8818) < 0.6f && !Near(end, 0.2f, Pieces.Count - 1)) Put(trade.Pick(Roll(bx, by, 8819)), end, Roll(bx, by, 8820) * 360f, id + 3);
                }
        }

        int Older(int a, int b) { return a < 0 ? b : b < 0 || sites[a].Id <= sites[b].Id ? a : b; }

        // Whether a thing here would stand in the last long thing placed.
        bool Near(Vector2 p, float r, int piece) { return (Pieces[piece].At - p).magnitude < 0.55f + r; }

        static readonly int[] SideX = { 0, 0, -1, 1 }, SideY = { 1, -1, 0, 0 };

        void Tile(int x, int y)
        {
            int i = y * w + x, id = x * 7919 + y * 104729 + seed * 31 + 17;
            int wall = -1, oldest = -1;
            for (int k = 0; k < 4; k++)
            {
                if (x + SideX[k] < 0 || y + SideY[k] < 0 || x + SideX[k] >= w || y + SideY[k] >= h || !Built(x + SideX[k], y + SideY[k])) continue;
                int beside = built[(y + SideY[k]) * w + x + SideX[k]];
                if (wall < 0 || beside < oldest) { wall = k; oldest = beside; }
            }
            float busy = Busy(x, y);
            var mid = new Vector2(x + 0.5f, y + 0.5f);
            if (!claimed[i])
            {
                if (wall >= 0 && Roll(x, y, 8841) < 0.16f + 0.66f * busy) Group(x, y, wall, who[i], id, mid);
                else if (wall < 0 && near[i] <= 3 && Roll(x, y, 8841) < 0.02f + 0.12f * busy) Group(x, y, -1, who[i], id, mid);
                else if (use[i] > 0 && Roll(x, y, 8841) < 0.22f)
                {
                    // Beside a path that people use: a place to tie a horse or sit down.
                    var off = mid + new Vector2(Roll(x, y, 8842) < 0.5f ? -0.3f : 0.3f, Roll(x, y, 8843) < 0.5f ? -0.3f : 0.3f);
                    Put(ByTheWay[(int)(Roll(x, y, 8844) * ByTheWay.Length)], off, Roll(x, y, 8845) * 360f, id);
                }
            }
            // Weeds at the wall's foot, pebbles where feet have kicked them, both thicker away from the paths.
            int growth = wall >= 0 ? (Roll(x, y, 8850) < 0.8f ? 3 : 0) : Roll(x, y, 8850) < 0.34f ? 1 : 0;
            for (int g = 0; g < growth; g++)
            {
                var p = new Vector2(Roll(x, y, 8851 + g) - 0.5f, Roll(x, y, 8854 + g) - 0.5f) * 0.86f;
                if (wall >= 0) { if (SideX[wall] != 0) p.x = SideX[wall] * (0.46f - 0.1f * Roll(x, y, 8857 + g)); else p.y = SideY[wall] * (0.46f - 0.1f * Roll(x, y, 8857 + g)); }
                Put(Clutter.Weeds, mid + p, Roll(x, y, 8860 + g) * 360f, id + 40 + g, 0f);
            }
            if (Roll(x, y, 8863) < (use[i] > 0 ? 0.5f : 0.2f))
                Put(Clutter.Pebbles, mid + new Vector2(Roll(x, y, 8864) - 0.5f, Roll(x, y, 8865) - 0.5f) * 0.8f, Roll(x, y, 8866) * 360f, id + 50, 0f);
        }

        static readonly Clutter[] ByTheWay = { Clutter.HitchPost, Clutter.Bench, Clutter.Bucket, Clutter.Trough, Clutter.Stump, Clutter.Barrel };

        // Two to five things together: the first against the wall, the rest round it.
        void Group(int x, int y, int wall, int site, int id, Vector2 mid)
        {
            var trade = site < 0 ? Yard : Trade.Of(sites[site]);
            int count = 2 + (int)(Roll(x, y, 8846) * Roll(x, y, 8847) * 4f), first = Pieces.Count;
            Vector2 to = wall < 0 ? Vector2.zero : new Vector2(SideX[wall], SideY[wall]), along = wall < 0 ? Vector2.right : new Vector2(-to.y, to.x);
            float back = wall < 0 ? Roll(x, y, 8848) * 360f : Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg;
            for (int n = 0; n < count; n++)
            {
                var kind = trade.Pick(Roll(x + n * 13, y, 8849 + n));
                float r = ClutterPiece.RadiusOf(kind);
                for (int go = 0; go < 5; go++)
                {
                    float u = Roll(x, y + n * 17, 8870 + go) - 0.5f, v = Roll(x + n * 19, y, 8880 + go);
                    var p = wall < 0 ? mid + new Vector2(u, v - 0.5f) * 0.7f
                        : mid + along * (u * (1f - r)) + to * Mathf.Lerp(0.44f - r, n == 0 ? 0.36f - r : -0.15f, v);
                    bool clash = false;
                    for (int j = first; j < Pieces.Count && !clash; j++) clash = (Pieces[j].At - p).magnitude < (Pieces[j].Radius + r) * 0.94f;
                    if (clash) continue;
                    float turn = n == 0 && wall >= 0 ? 24f : 150f;
                    if (Put(kind, p, back + (Roll(x + n, y - n, 8890) - 0.5f) * turn, id + n)) break;
                }
            }
        }

        static readonly Trade Yard = new Trade(new[] { Clutter.Stump, Clutter.Planks, Clutter.Wheel, Clutter.Barrow, Clutter.Crate, Clutter.Barrel, Clutter.Bucket, Clutter.BarrelDown },
            new[] { Clutter.Logs, Clutter.Firewood }, new[] { Clutter.Fence, Clutter.Fence, Clutter.Cart, Clutter.Logs });

        // What each trade leaves round its house: singles, long things against a wall, long things in the open.
        sealed class Trade
        {
            public readonly Clutter[] Near, Long, LongOpen;
            public Trade(Clutter[] near, Clutter[] along, Clutter[] open) { Near = near; Long = along; LongOpen = open; }

            static readonly Clutter[] Common = { Clutter.Barrel, Clutter.Crate, Clutter.Bucket, Clutter.Sacks, Clutter.Barrel, Clutter.Planks };

            /// <summary>The trade's own things two times in three, else what stands by any wall.</summary>
            public Clutter Pick(float roll)
            {
                return roll < 0.66f ? Near[(int)(roll / 0.66f * Near.Length)] : Common[Mathf.Min(Common.Length - 1, (int)((roll - 0.66f) / 0.34f * Common.Length))];
            }

            static Clutter[] C(params Clutter[] c) { return c; }
            static readonly Trade
                Site = new Trade(C(Clutter.Planks, Clutter.Sawhorse, Clutter.Planks, Clutter.Crate, Clutter.Bucket), C(Clutter.Lumber), C(Clutter.Lumber)),
                Home = new Trade(C(Clutter.ChopBlock, Clutter.Bucket, Clutter.Barrel, Clutter.Bench, Clutter.Basket, Clutter.Barrow, Clutter.MilkCans), C(Clutter.Firewood, Clutter.Firewood, Clutter.WashLine), C(Clutter.WashLine, Clutter.WashLine, Clutter.Fence)),
                Farm = new Trade(C(Clutter.Hay, Clutter.Sacks, Clutter.Basket, Clutter.Barrow, Clutter.MilkCans, Clutter.Basket, Clutter.Trough), C(Clutter.Firewood, Clutter.Cart), C(Clutter.Fence, Clutter.Fence, Clutter.Cart)),
                Wood = new Trade(C(Clutter.Planks, Clutter.Sawhorse, Clutter.ChopBlock, Clutter.Planks, Clutter.Stump, Clutter.Barrow), C(Clutter.Lumber, Clutter.Logs, Clutter.Lumber), C(Clutter.Logs, Clutter.Lumber, Clutter.Logs, Clutter.Cart)),
                Mine = new Trade(C(Clutter.Ore, Clutter.Barrow, Clutter.Ore, Clutter.Crate, Clutter.Bucket, Clutter.Scrap, Clutter.Planks), C(Clutter.Lumber, Clutter.Logs), C(Clutter.Cart, Clutter.Lumber)),
                Saloon = new Trade(C(Clutter.Barrels, Clutter.Bottles, Clutter.BarrelDown, Clutter.Bottles, Clutter.Barrels, Clutter.HitchPost, Clutter.Bench), C(Clutter.TiedHorse, Clutter.Firewood, Clutter.Cart), C(Clutter.Cart)),
                Stable = new Trade(C(Clutter.Hay, Clutter.Trough, Clutter.HitchPost, Clutter.Wheel, Clutter.Hay, Clutter.Sacks, Clutter.Bucket), C(Clutter.Cart, Clutter.Firewood), C(Clutter.Fence, Clutter.Cart, Clutter.Fence)),
                Smith = new Trade(C(Clutter.Coal, Clutter.Anvil, Clutter.Scrap, Clutter.Wheel, Clutter.Coal, Clutter.Barrel), C(Clutter.Firewood, Clutter.Cart), C(Clutter.Cart)),
                Works = new Trade(C(Clutter.Spool, Clutter.Scrap, Clutter.Crates, Clutter.Coal, Clutter.Spool), C(Clutter.Logs, Clutter.Lumber), C(Clutter.Logs, Clutter.Cart)),
                Store = new Trade(C(Clutter.Crates, Clutter.Sacks, Clutter.Basket, Clutter.Crates, Clutter.Barrels, Clutter.HitchPost), C(Clutter.Cart, Clutter.Lumber), C(Clutter.Cart)),
                Guard = new Trade(C(Clutter.Crates, Clutter.HitchPost, Clutter.Sacks, Clutter.Target, Clutter.Barrel, Clutter.Notice), C(Clutter.Firewood, Clutter.TiedHorse), C(Clutter.Fence, Clutter.Cart)),
                Chapel = new Trade(C(Clutter.Coffin, Clutter.Graves, Clutter.Bench, Clutter.Bucket, Clutter.Graves), C(Clutter.Firewood, Clutter.Lumber), C(Clutter.Fence)),
                Hall = new Trade(C(Clutter.Notice, Clutter.HitchPost, Clutter.Barrels, Clutter.Bench, Clutter.Crates), C(Clutter.TiedHorse, Clutter.Cart), C(Clutter.Cart));

            public static Trade Of(in ClutterSite s)
            {
                if (!s.Complete) return Site;
                switch (s.Def)
                {
                    case "house": case "homestead": case "meetinghouse": return Home;
                    case "farm": case "windmill": return Farm;
                    case "sawmill": case "lumbercamp": case "timbermill": return Wood;
                    case "goldmine": case "mine": case "quarry": case "oremill": case "stonecutter": return Mine;
                    case "saloon": return Saloon;
                    case "stable": case "stagecoach": return Stable;
                    case "smithy": return Smith;
                    case "generator": case "teslaworkshop": case "telegraph": case "boilerhouse": return Works;
                    case "market": case "depot": case "bank": return Store;
                    case "chapel": case "docsoffice": case "reliquary": return Chapel;
                    case "townhall": case "courthouse": return Hall;
                    default: return Guard;
                }
            }
        }
    }
}
