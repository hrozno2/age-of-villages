using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Maps round: the generator's scratch board for a 128x128 Badlands-family map. Every write goes to a tile and to
    /// its point mirror (x, y) -> (127 - x, 127 - y), so whatever is painted is fair to both sides by construction. The
    /// seed's choices come from <see cref="Pick"/> and <see cref="Jitter"/> (midpoints and zero on the plain fallback)
    /// and per-tile chances from a hash of the tile's mirror pair, so they are symmetric too. Ints only.
    /// </summary>
    internal sealed class MapCanvas
    {
        public const int N = MapGenerator.BadlandsSize, B = N - 1;
        public readonly Terrain[] T = new Terrain[N * N];
        public readonly bool Plain;
        public readonly int Seed;
        readonly SimRandom rng;

        /// <summary>The lanes as the map will have them (set before anything reads lane distances).</summary>
        public MapDef Lanes = new MapDef { Width = N, Height = N, Lanes = new LaneDef[0] };
        /// <summary>Spots taken (camps, resource points, towers, crossings): centre and keep-off radius, player 0's side and mirrors.</summary>
        public readonly List<KeyValuePair<TilePos, int>> Taken = new List<KeyValuePair<TilePos, int>>();
        public readonly List<MapPoint> Points = new List<MapPoint>();

        public MapCanvas(int seed, MapLayout layout, int attempt)
        {
            Seed = seed;
            Plain = attempt < 0;
            uint mix = (uint)seed * 2654435761u ^ ((uint)layout * 40503u + 0x5bd1e995u) ^ (uint)(attempt + 2) * 0x27d4eb2du;
            rng = new SimRandom(mix == 0 ? 1u : mix);
            for (int i = 0; i < T.Length; i++) T[i] = Terrain.Grass;
        }

        public static bool In(int x, int y) { return x >= 0 && y >= 0 && x < N && y < N; }

        public Terrain Get(int x, int y) { return T[y * N + x]; }

        /// <summary>Sets the tile and its mirror (off the map: nothing).</summary>
        public void Set(int x, int y, Terrain t)
        {
            if (!In(x, y)) return;
            T[y * N + x] = t;
            T[(B - y) * N + (B - x)] = t;
        }

        /// <summary>A number in [lo, hi] from the seed; the middle on the plain map.</summary>
        public int Pick(int lo, int hi)
        {
            if (hi <= lo) return lo;
            return Plain ? (lo + hi) / 2 : lo + rng.Next(hi - lo + 1);
        }

        /// <summary>An odd number in [lo, hi] (lo, hi odd); the odd one nearest the middle on the plain map.</summary>
        public int PickOdd(int lo, int hi)
        {
            int k = Pick(0, (hi - lo) / 2);
            return lo + 2 * k;
        }

        /// <summary>A shift in [-r, r]; 0 on the plain map.</summary>
        public int Jitter(int r) { return Plain || r <= 0 ? 0 : rng.Next(2 * r + 1) - r; }

        /// <summary>True with pct percent, from a hash of the tile's mirror pair and the salt: the same for a tile and its mirror.</summary>
        public bool Chance(int x, int y, int salt, int pct)
        {
            int i = y * N + x, j = N * N - 1 - i;
            uint h = (uint)Math.Min(i, j) * 0x9E3779B1u ^ (uint)Seed * 0x85EBCA6Bu ^ (uint)salt * 0xC2B2AE35u;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return h % 100u < (uint)pct;
        }

        public static TilePos Mirror(TilePos p) { return new TilePos(B - p.X, B - p.Y); }

        /// <summary>Within halfWidth tiles of any lane's centre line.</summary>
        public bool OnLane(int x, int y, int halfWidth)
        {
            for (int l = 0; l < Lanes.Lanes.Length; l++) if (LaneCorridor.Contains(Lanes, l, x, y, halfWidth)) return true;
            return false;
        }

        /// <summary>Within halfWidth tiles of lane l's centre line.</summary>
        public bool OnLane(int l, int x, int y, int halfWidth) { return LaneCorridor.Contains(Lanes, l, x, y, halfWidth); }

        /// <summary>Squared distance in tiles from either hall's centre tile, the nearer.</summary>
        public static int HallDistSq(int x, int y)
        {
            int a = (x - 13) * (x - 13) + (y - 13) * (y - 13);
            int b = (x - 114) * (x - 114) + (y - 114) * (y - 114);
            return Math.Min(a, b);
        }

        /// <summary>In either town's zone (the generator's zone radius).</summary>
        public static bool InZone(int x, int y) { return MapGenerator.InZone(x, y) || MapGenerator.InZone(B - x, B - y); }

        /// <summary>No taken spot within its keep-off radius plus extra (straight-line distance) of (x, y), mirrors included.</summary>
        public bool Clear(int x, int y, int extra)
        {
            for (int i = 0; i < Taken.Count; i++)
            {
                var p = Taken[i].Key;
                int r = Taken[i].Value + extra;
                if (r < 0) continue;
                int dx = p.X - x, dy = p.Y - y;
                if (dx * dx + dy * dy <= r * r) return false;
                var m = Mirror(p);
                dx = m.X - x; dy = m.Y - y;
                if (dx * dx + dy * dy <= r * r) return false;
            }
            return true;
        }

        public void Take(TilePos p, int radius) { Taken.Add(new KeyValuePair<TilePos, int>(p, radius)); }

        /// <summary>Every tile within Chebyshev r of (x, y) is on the map (with margin), none is water, mesa, a crossing, ice or lava.</summary>
        public bool Open(int x, int y, int r, int margin)
        {
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int tx = x + dx, ty = y + dy;
                    if (tx < margin || ty < margin || tx > B - margin || ty > B - margin) return false;
                    var t = Get(tx, ty);
                    if (t == Terrain.Water || t == Terrain.Mesa || t == Terrain.Ford || t == Terrain.Bridge || t >= Terrain.Ice) return false;
                }
            return true;
        }

        /// <summary>Fills a rough ellipse (radii rx, ry) round (cx, cy) with t on tiles where keep allows, each with pct percent.</summary>
        public void Blob(int cx, int cy, int rx, int ry, Terrain t, int pct, int salt, Func<int, int, bool> keep)
        {
            rx = Math.Max(1, rx); ry = Math.Max(1, ry);
            for (int y = cy - ry; y <= cy + ry; y++)
                for (int x = cx - rx; x <= cx + rx; x++)
                {
                    if (!In(x, y)) continue;
                    long dx = x - cx, dy = y - cy;
                    // Inside (dx/rx)^2 + (dy/ry)^2 <= 1, with a ragged edge from the tile hash.
                    long lhs = dx * dx * ry * ry + dy * dy * rx * rx, rhs = (long)rx * rx * ry * ry;
                    bool edge = lhs * 4 > rhs * 3;
                    if (lhs > rhs || (edge && !Chance(x, y, salt + 1, 60))) continue;
                    if (pct < 100 && !Chance(x, y, salt, pct)) continue;
                    if (keep != null && !keep(x, y)) continue;
                    Set(x, y, t);
                }
        }

        public void Point(string id, TilePos p) { Points.Add(new MapPoint { Id = id, Pos = p }); }

        /// <summary>A roll in [0, mod) shared by every tile of a cell x cell block and by the mirror block (cell divides 128).</summary>
        public int CellRoll(int x, int y, int cell, int salt, int mod)
        {
            int per = N / cell, ci = (y / cell) * per + x / cell, cj = per * per - 1 - ci;
            uint h = (uint)Math.Min(ci, cj) * 0x9E3779B1u ^ (uint)Seed * 0x85EBCA6Bu ^ (uint)salt * 0xC2B2AE35u;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return mod <= 1 ? 0 : (int)(h % (uint)mod);
        }

        /// <summary>The boss's u = x - y when the layout fixed it while painting (Splitwater's sandbar); else int.MinValue.</summary>
        public int BossU = int.MinValue;
    }
}
