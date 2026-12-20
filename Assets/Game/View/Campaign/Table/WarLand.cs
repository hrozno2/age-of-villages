using System;
using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>The countries of the owner's map, in the order Tools/campaign-map/bake.py writes them.</summary>
    public enum Country : byte
    {
        Birch, DarkForest, Badlands, Swamp, Craters, SnowForest, IceMountains, Tundra, RedDesert, GreyRock, Ruins, Autumn, Snow,
        Redwood, Volcano, Ice, RedPeaks,
    }

    /// <summary>
    /// The geography under the war table, worked out from the baked outlines (Resources/campaign-land.bytes): which
    /// region and which country every point is, how far it lies from the coast and from its region's border, how high
    /// the land stands, where the towns sit and how the trails run. Rows run south to north. Plain arrays with no Unity
    /// objects, so it is worked out on another thread; one is kept for as long as the game runs (about 3 MB).
    /// </summary>
    public sealed class WarLand
    {
        public const int Sea = 255, Wild = 254;
        /// <summary>Map points to a unit of the table.</summary>
        public const float PerUnit = 10f;
        /// <summary>How far, in points, the distance to a border is followed.</summary>
        public const int BorderReach = 25;

        public readonly int W, H, Count;
        public readonly byte[] Region;
        /// <summary>Four bytes a point: distance to the nearest border (255 is BorderReach), who is across it, the same for the second neighbour.</summary>
        public readonly byte[] Border;
        /// <summary>Distance to the coast in points, above zero inland and below it at sea, to 60.</summary>
        public readonly sbyte[] Coast;
        public readonly Vector2[] Sites;
        /// <summary>How much room there is round each town, in table units.</summary>
        public readonly float[] Room;
        public readonly float Width, Depth;

        readonly byte[] country;
        readonly int cw, ch;

        public WarLand(byte[] data)
        {
            if (data == null || data.Length < 12 || data[0] != 'A' || data[1] != 'V' || data[2] != 'L') throw new FormatException("campaign-land: not a land file");
            int at = 4;
            W = data[at] | data[at + 1] << 8; H = data[at + 2] | data[at + 3] << 8; Count = data[at + 4];
            at += 5;
            Width = W / PerUnit; Depth = H / PerUnit;
            Sites = new Vector2[Count];
            for (int i = 0; i < Count; i++, at += 4) Sites[i] = new Vector2(data[at] | data[at + 1] << 8, H - 1 - (data[at + 2] | data[at + 3] << 8));
            Region = Runs(data, ref at, W, H);
            cw = (W + 1) / 4; ch = (H + 1) / 4;
            country = Runs(data, ref at, cw, ch);
            Coast = new sbyte[W * H];
            Border = new byte[W * H * 4];
            MeasureCoast();
            MeasureBorders();
            Room = new float[Count];
            for (int i = 0; i < Count; i++)
            {
                int p = (int)Sites[i].y * W + (int)Sites[i].x;
                Room[i] = Mathf.Clamp(Mathf.Min(Coast[p], Border[p * 4] * BorderReach / 255f) / PerUnit, 0.9f, 2.1f);
            }
        }

        static byte[] Runs(byte[] data, ref int at, int w, int h)
        {
            var r = new byte[w * h];
            for (int i = 0; i < r.Length;)
            {
                byte v = data[at++]; int n = data[at++];
                for (; n > 0; n--, i++) r[(h - 1 - i / w) * w + i % w] = v;
            }
            return r;
        }

        // ---------------- Places ----------------

        public Vector3 World(float x, float y) { return new Vector3((x - W * 0.5f) / PerUnit, 0f, (y - H * 0.5f) / PerUnit); }
        public Vector2 Point(Vector3 world) { return new Vector2(world.x * PerUnit + W * 0.5f, world.z * PerUnit + H * 0.5f); }

        public int RegionAt(Vector3 world)
        {
            var p = Point(world);
            int x = Mathf.RoundToInt(p.x), y = Mathf.RoundToInt(p.y);
            return x < 0 || y < 0 || x >= W || y >= H ? Sea : Region[y * W + x];
        }

        public Country CountryAt(float x, float y)
        {
            int i = Mathf.Clamp((int)(x / 4f), 0, cw - 1), j = Mathf.Clamp((int)(y / 4f), 0, ch - 1);
            return (Country)country[j * cw + i];
        }

        public float CoastAt(float x, float y)
        {
            x = Mathf.Clamp(x, 0f, W - 1.001f); y = Mathf.Clamp(y, 0f, H - 1.001f);
            int i = (int)x, j = (int)y, p = j * W + i;
            float fx = x - i, fy = y - j;
            return Mathf.Lerp(Mathf.Lerp(Coast[p], Coast[p + 1], fx), Mathf.Lerp(Coast[p + W], Coast[p + W + 1], fx), fy);
        }

        public float BorderAt(float x, float y)
        {
            int i = Mathf.Clamp((int)x, 0, W - 1), j = Mathf.Clamp((int)y, 0, H - 1);
            return Region[j * W + i] == Sea ? 0f : Border[(j * W + i) * 4] * BorderReach / 255f;
        }

        /// <summary>The site of a region's town, standing on the land.</summary>
        public Vector3 Site(int i) { var v = World(Sites[i].x, Sites[i].y); v.y = HeightAt(Sites[i].x, Sites[i].y); return v; }

        // ---------------- Distances ----------------

        void MeasureCoast()
        {
            var land = new short[W * H]; var sea = new short[W * H];
            const short far = 9999;
            for (int i = 0; i < land.Length; i++) { bool s = Region[i] == Sea; land[i] = s ? (short)0 : far; sea[i] = s ? far : (short)0; }
            Sweep(land); Sweep(sea);
            for (int i = 0; i < land.Length; i++)
                Coast[i] = (sbyte)(Region[i] == Sea ? -Math.Min(60, (sea[i] + 1) / 3) : Math.Min(60, (land[i] + 1) / 3));
        }

        // Distance to the nearest zero in thirds of a point (3 across, 4 diagonally).
        void Sweep(short[] d)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x, v = d[i];
                    if (v == 0) continue;
                    if (x > 0) v = Math.Min(v, d[i - 1] + 3);
                    if (y > 0) { v = Math.Min(v, d[i - W] + 3); if (x > 0) v = Math.Min(v, d[i - W - 1] + 4); if (x < W - 1) v = Math.Min(v, d[i - W + 1] + 4); }
                    d[i] = (short)v;
                }
            for (int y = H - 1; y >= 0; y--)
                for (int x = W - 1; x >= 0; x--)
                {
                    int i = y * W + x, v = d[i];
                    if (v == 0) continue;
                    if (x < W - 1) v = Math.Min(v, d[i + 1] + 3);
                    if (y < H - 1) { v = Math.Min(v, d[i + W] + 3); if (x < W - 1) v = Math.Min(v, d[i + W + 1] + 4); if (x > 0) v = Math.Min(v, d[i + W - 1] + 4); }
                    d[i] = (short)v;
                }
        }

        // For every land point: the nearest point across its border, and the nearest one of a second neighbour, so a
        // corner where three regions meet is measured to both lines. Seeds spread inside their own region only.
        void MeasureBorders()
        {
            var a = new int[W * H]; var b = new int[W * H];
            for (int i = 0; i < a.Length; i++) a[i] = b[i] = -1;
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    int i = y * W + x;
                    if (Region[i] == Sea) continue;
                    Offer(a, b, i, x, y, i - 1); Offer(a, b, i, x, y, i + 1); Offer(a, b, i, x, y, i - W); Offer(a, b, i, x, y, i + W);
                }
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 1; y < H - 1; y++)
                    for (int x = 1; x < W - 1; x++) { int i = y * W + x; if (Region[i] != Sea) { Take(a, b, i, x, y, i - 1); Take(a, b, i, x, y, i - W); Take(a, b, i, x, y, i - W - 1); Take(a, b, i, x, y, i - W + 1); } }
                for (int y = H - 2; y > 0; y--)
                    for (int x = W - 2; x > 0; x--) { int i = y * W + x; if (Region[i] != Sea) { Take(a, b, i, x, y, i + 1); Take(a, b, i, x, y, i + W); Take(a, b, i, x, y, i + W + 1); Take(a, b, i, x, y, i + W - 1); } }
            }
            for (int i = 0; i < a.Length; i++)
            {
                int x = i % W, y = i / W;
                Border[i * 4] = Reach(a[i], x, y); Border[i * 4 + 1] = a[i] < 0 ? Region[i] : Region[a[i]];
                Border[i * 4 + 2] = Reach(b[i], x, y); Border[i * 4 + 3] = b[i] < 0 ? Region[i] : Region[b[i]];
            }
        }

        byte Reach(int seed, int x, int y)
        {
            if (seed < 0) return 255;
            float d = Mathf.Sqrt(Far(seed, x, y)) - 0.5f;
            return (byte)Mathf.Clamp(d * 255f / BorderReach, 0f, 255f);
        }

        int Far(int seed, int x, int y) { int dx = seed % W - x, dy = seed / W - y; return dx * dx + dy * dy; }

        void Take(int[] a, int[] b, int i, int x, int y, int from)
        {
            if (Region[from] != Region[i]) return;
            if (a[from] >= 0) Offer(a, b, i, x, y, a[from]);
            if (b[from] >= 0) Offer(a, b, i, x, y, b[from]);
        }

        void Offer(int[] a, int[] b, int i, int x, int y, int seed)
        {
            byte who = Region[seed];
            if (who == Region[i]) return;
            int d = Far(seed, x, y);
            if (a[i] < 0) { a[i] = seed; return; }
            int da = Far(a[i], x, y);
            if (Region[a[i]] == who) { if (d < da) a[i] = seed; return; }
            if (d < da) { b[i] = a[i]; a[i] = seed; return; }
            if (b[i] < 0 || d < Far(b[i], x, y)) b[i] = seed;
        }

        /// <summary>
        /// How far every point of a region lies from where it is entered, 0 to 254 over the whole of it (255 elsewhere):
        /// from its border with <paramref name="from"/>, or from the shore nearest that region's town across water.
        /// </summary>
        public byte[] Flow(int region, int from)
        {
            var d = new float[W * H];
            var queue = new Queue<int>();
            for (int i = 0; i < d.Length; i++) d[i] = -1f;
            int near = -1; float best = float.MaxValue;
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    int i = y * W + x;
                    if (Region[i] != region) continue;
                    if (from >= 0 && (Region[i - 1] == from || Region[i + 1] == from || Region[i - W] == from || Region[i + W] == from)) { d[i] = 0f; queue.Enqueue(i); }
                    if (from < 0) continue;
                    float r = (new Vector2(x, y) - Sites[from]).sqrMagnitude;
                    if (r < best) { best = r; near = i; }
                }
            if (queue.Count == 0)
            {
                if (near < 0) near = (int)Sites[region].y * W + (int)Sites[region].x;
                d[near] = 0f; queue.Enqueue(near);
            }
            float most = 1f;
            // Breadth first with a little unevenness, so the front runs ragged. Islands off the coast are reached last.
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int j = k == 0 ? i - 1 : k == 1 ? i + 1 : k == 2 ? i - W : i + W;
                    if (j < 0 || j >= d.Length || Region[j] != region || d[j] >= 0f) continue;
                    d[j] = d[i] + 0.75f + 0.5f * Hash(j % W / 5, j / W / 5, 9);
                    if (d[j] > most) most = d[j];
                    queue.Enqueue(j);
                }
            }
            var r8 = new byte[W * H];
            for (int i = 0; i < r8.Length; i++)
                r8[i] = Region[i] != region ? (byte)255 : d[i] < 0f ? (byte)240 : (byte)Mathf.Clamp(d[i] / most * 250f, 0f, 250f);
            return r8;
        }

        // ---------------- Heights ----------------

        static readonly float[] Rise = { 0.30f, 0.42f, 0.55f, 0.07f, 0.42f, 0.45f, 1.15f, 0.30f, 0.38f, 0.8f, 0.16f, 0.34f, 0.28f, 0.42f, 0.75f, 0.45f, 0.85f };

        /// <summary>How high the land stands here, in table units above the sea (below zero: the sea floor by the coast).</summary>
        public float HeightAt(float x, float y)
        {
            float c = CoastAt(x, y);
            if (c <= 0f) return Mathf.Max(-1.4f, -0.05f + c * 0.09f);
            // The land sinks into the sea at the chart's edge too.
            float edge = Mathf.Clamp01(Mathf.Min(c / 10f, (Mathf.Min(Mathf.Min(x, W - 1 - x), Mathf.Min(y, H - 1 - y)) - 1f) / 7f));
            edge = 1f - (1f - edge) * (1f - edge);
            var land = CountryAt(x, y);
            float rise = 0f, sum = 0f;
            for (int k = 0; k < 5; k++)
            {
                float ox = k == 1 ? 7f : k == 2 ? -7f : 0f, oy = k == 3 ? 7f : k == 4 ? -7f : 0f;
                rise += Rise[(int)CountryAt(x + ox, y + oy)]; sum++;
            }
            rise /= sum;
            float n = Fbm(x * 0.045f, y * 0.045f, 3, 21);
            if (land == Country.Badlands || land == Country.RedDesert || land == Country.RedPeaks)
                n = Mathf.Lerp(n, Mathf.Round(n * 5f) / 5f, 0.7f); // stepped clay
            float h = 0.26f + rise * n * 1.25f;
            // Towns stand on level ground.
            h = Mathf.Lerp(h, 0.34f, Level(x, y));
            return h * edge - (1f - Mathf.Clamp01(edge * 6f)) * 0.06f;
        }

        /// <summary>How close to a town's level ground a point lies: 1 on it, 0 in open country.</summary>
        public float Level(float x, float y)
        {
            float flat = 0f;
            for (int i = 0; i < Count; i++)
            {
                float dx = Sites[i].x - x, dy = Sites[i].y - y, d = dx * dx + dy * dy, r = Room[i] * PerUnit + 5f;
                if (d < r * r) flat = Mathf.Max(flat, Mathf.SmoothStep(0f, 1f, (1f - Mathf.Sqrt(d) / r) * 2.2f));
            }
            return flat;
        }

        // ---------------- Noise ----------------

        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
            }
        }

        public static float Noise(float x, float y, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x0 + 1, y0, seed), fx), Mathf.Lerp(Hash(x0, y0 + 1, seed), Hash(x0 + 1, y0 + 1, seed), fx), fy);
        }

        /// <summary>Noise folded into sharp crests, 0 to 1: the ridges of mountains.</summary>
        public static float Ridged(float x, float y, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f, over = 1f;
            for (int o = 0; o < octaves; o++)
            {
                float n = 1f - Mathf.Abs(Noise(x, y, seed + o * 31) * 2f - 1f); n *= n;
                sum += n * amp * over; norm += amp; over = Mathf.Clamp01(n * 1.6f); amp *= 0.5f; x *= 2.07f; y *= 2.07f;
            }
            return sum / norm;
        }

        public static float Fbm(float x, float y, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++) { sum += Noise(x, y, seed + o * 31) * amp; norm += amp; amp *= 0.5f; x *= 2.03f; y *= 2.03f; }
            return sum / norm;
        }
    }
}
