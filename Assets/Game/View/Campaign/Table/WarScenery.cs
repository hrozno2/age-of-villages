using System;
using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Everything on the war table that stands still: the land and its countries (woods, peaks, mesas, craters, the
    /// volcano), trails and sea lanes, rivers, the clouds over unknown land, the hags' mist, and the table itself, with
    /// the shadows all of it throws baked into one small picture. Put together on another thread.
    /// </summary>
    public sealed class WarScenery
    {
        /// <summary>Where the light comes from: low in the north-west, as in a lamp-lit afternoon.</summary>
        public static readonly Vector3 Sun = new Vector3(-0.62f, 0.62f, 0.42f).normalized;

        public readonly WarLand Land;
        public readonly TableMesh Ground = new TableMesh { Grounding = 0f }, Props = new TableMesh(), Trails = new TableMesh { Grounding = 0f };
        public readonly TableMesh Table = new TableMesh { Grounding = 0f }, Clouds = new TableMesh { Grounding = 0f }, Mist = new TableMesh { Grounding = 0f };
        public readonly byte[] Shade, SeaDepth;
        /// <summary>Four bytes a map point. Skin: the country's colour, and how open to the sky it lies. Slope: the lie of the land (its normal's x and z), how bare the rock is, and fire.</summary>
        public readonly byte[] Skin, Slope;
        /// <summary>Each pair of joined regions once, and the line its trail takes (over land and, dashed, over water).</summary>
        public readonly List<Trail> Roads = new List<Trail>();

        public sealed class Trail { public int A, B; public List<Vector3> Line; public bool ByWater; }

        readonly bool[] busy;
        readonly bool rich;

        // Ground colours of the countries: a light and a dark for each, mixed by noise.
        static readonly int[] Light = { 0xA9A853, 0x66793F, 0xBC7A45, 0x8C7291, 0x948A7C, 0xB9C2B5, 0xE4EBF0, 0xB99A4C, 0xB24E2D, 0x84716A, 0xD9BC7C, 0xB98444, 0xEDF1F2, 0x8B5A41, 0x4A403D, 0xCFE6F0, 0xA5583F };
        static readonly int[] Dark = { 0x7F8D3D, 0x47592F, 0x8F5331, 0x5F4C6B, 0x6A6158, 0x7F8F7C, 0xB4C5D2, 0x8F743A, 0x86341F, 0x5C4D49, 0xB59055, 0x8A5C30, 0xC6D5DE, 0x633E30, 0x2B2625, 0xA3CBE0, 0x713628 };

        public WarScenery(WarLand land, int[][] links, int spire, bool rich)
        {
            Land = land;
            this.rich = rich;
            busy = new bool[land.W * land.H];
            Shade = new byte[land.W * land.H];
            SeaDepth = new byte[land.W * land.H];
            for (int i = 0; i < Shade.Length; i++) { Shade[i] = 255; SeaDepth[i] = (byte)Mathf.Clamp(128 - land.Coast[i] * 2, 0, 255); }
            Skin = new byte[land.W * land.H * 4]; Slope = new byte[land.W * land.H * 4];
            relief = new float[land.W * land.H]; mass = new float[land.W * land.H];
            for (int j = 0, p = 0; j < land.H; j++) for (int i = 0; i < land.W; i++, p++) relief[p] = land.Coast[p] < -18 ? -1.4f : land.HeightAt(i, j);
            MakeRoads(links);
            for (int i = 0; i < land.Count; i++) Keep(land.Sites[i].x, land.Sites[i].y, land.Room[i] * WarLand.PerUnit + 1f);
            Landmarks(spire);
            RaiseMountains();
            LayRoads();
            Rivers();
            MakeGround();
            Paint();
            HillShadows();
            Plants();
            Soften();
            MakeClouds();
            MakeTable();
        }

        static float Hash(int a, int b, int s) { return WarLand.Hash(a, b, s); }

        void Keep(float x, float y, float r)
        {
            int x0 = Mathf.Max(0, (int)(x - r)), x1 = Mathf.Min(Land.W - 1, (int)(x + r)), y0 = Mathf.Max(0, (int)(y - r)), y1 = Mathf.Min(Land.H - 1, (int)(y + r));
            for (int j = y0; j <= y1; j++) for (int i = x0; i <= x1; i++) if ((i - x) * (i - x) + (j - y) * (j - y) <= r * r) busy[j * Land.W + i] = true;
        }

        bool Busy(float x, float y) { int i = (int)x, j = (int)y; return i < 0 || j < 0 || i >= Land.W || j >= Land.H || busy[j * Land.W + i]; }

        // Every point's height, and how much mountain stands on it before its ridges are cut.
        readonly float[] relief, mass;

        float Height(float x, float y)
        {
            x = Mathf.Clamp(x, 0f, Land.W - 1.001f); y = Mathf.Clamp(y, 0f, Land.H - 1.001f);
            int i = (int)x, j = (int)y, p = j * Land.W + i; float fx = x - i, fy = y - j;
            return Mathf.Lerp(Mathf.Lerp(relief[p], relief[p + 1], fx), Mathf.Lerp(relief[p + Land.W], relief[p + Land.W + 1], fx), fy);
        }

        Vector3 On(float x, float y, float lift = 0f) { var p = Land.World(x, y); p.y = Height(x, y) + lift; return p; }

        int RegionNear(float x, float y)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt(x), 0, Land.W - 1), j = Mathf.Clamp(Mathf.RoundToInt(y), 0, Land.H - 1), r = Land.Region[j * Land.W + i];
            if (r < Land.Count) return r;
            if (r == WarLand.Wild) return TableMesh.NoRegion;
            // In the sea: whoever holds the nearest shore, so the skirts of the land rise with it.
            for (int d = 2; d <= 14; d += 2)
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6f;
                    int u = Mathf.Clamp(i + (int)(Mathf.Cos(a) * d), 0, Land.W - 1), w = Mathf.Clamp(j + (int)(Mathf.Sin(a) * d), 0, Land.H - 1);
                    r = Land.Region[w * Land.W + u];
                    if (r < Land.Count) return r;
                }
            return TableMesh.NoRegion;
        }

        // ---------------- The ground ----------------

        void MakeGround()
        {
            int step = rich ? 2 : 3, gw = (Land.W - 1) / step + 1, gh = (Land.H - 1) / step + 1;
            var id = new int[gw * gh];
            for (int i = 0; i < id.Length; i++) id[i] = -1;
            for (int j = 0; j < gh - 1; j++)
                for (int i = 0; i < gw - 1; i++)
                {
                    int a = j * step * Land.W + i * step, up = step * Land.W;
                    if (Mathf.Max(Mathf.Max(relief[a], relief[a + step]), Mathf.Max(relief[a + up], relief[a + up + step])) < -0.75f) continue;
                    int p = GroundVert(id, gw, step, i, j), q = GroundVert(id, gw, step, i, j + 1), r = GroundVert(id, gw, step, i + 1, j + 1), s = GroundVert(id, gw, step, i + 1, j);
                    Ground.Link(p, q, r); Ground.Link(p, r, s);
                }
        }

        int GroundVert(int[] id, int gw, int step, int i, int j)
        {
            int a = j * gw + i;
            if (id[a] >= 0) return id[a];
            int x = i * step, y = j * step;
            var p = Land.World(x, y); p.y = relief[y * Land.W + x];
            Ground.Region = RegionNear(x, y);
            return id[a] = Ground.Point(p, Vector3.up, new Color32(255, 255, 255, 255)); // its colour and its lie come from Skin and Slope
        }

        // Colour, openness, slope, rock and fire of every point: the detail the mesh is too coarse for.
        void Paint()
        {
            int w = Land.W, h = Land.H;
            var wide = Blurred(6);
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int p = y * w + x;
                    Slope[p * 4] = Slope[p * 4 + 1] = 128;
                    if (Land.Coast[p] < -6) continue;
                    float l = relief[p - 1], r = relief[p + 1], d = relief[p - w], u = relief[p + w], run = 2f / WarLand.PerUnit;
                    var n = new Vector3((l - r) / run, 1f, (d - u) / run).normalized;
                    float bare;
                    Color c = GroundColour(x, y, p, n, out bare);
                    float open = 1f - Mathf.Clamp((wide[p] - relief[p]) * 1.5f, -0.12f, 0.6f);
                    Skin[p * 4] = B(c.r); Skin[p * 4 + 1] = B(c.g); Skin[p * 4 + 2] = B(c.b); Skin[p * 4 + 3] = B(open * 0.85f);
                    Slope[p * 4] = B(n.x * 0.5f + 0.5f); Slope[p * 4 + 1] = B(n.z * 0.5f + 0.5f); Slope[p * 4 + 2] = B(bare); Slope[p * 4 + 3] = fire != null ? fire[p] : (byte)0;
                }
        }

        static byte B(float v) { return (byte)(Mathf.Clamp01(v) * 255f + 0.5f); }

        // The land's height averaged over a square, sea counted as level.
        float[] Blurred(int r)
        {
            int w = Land.W, h = Land.H; var a = new float[w * h]; var b = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                float sum = 0f;
                for (int x = -r; x < w; x++)
                {
                    if (x + r < w) sum += Mathf.Max(0f, relief[y * w + x + r]);
                    if (x - r - 1 >= 0) sum -= Mathf.Max(0f, relief[y * w + x - r - 1]);
                    if (x >= 0) a[y * w + x] = sum / (2 * r + 1);
                }
            }
            for (int x = 0; x < w; x++)
            {
                float sum = 0f;
                for (int y = -r; y < h; y++)
                {
                    if (y + r < h) sum += a[(y + r) * w + x];
                    if (y - r - 1 >= 0) sum -= a[(y - r - 1) * w + x];
                    if (y >= 0) b[y * w + x] = sum / (2 * r + 1);
                }
            }
            return b;
        }

        Color GroundColour(float x, float y, int p, Vector3 normal, out float bare)
        {
            // Countries run into each other over a few points, along a ragged line.
            float n = Mathf.Clamp01(WarLand.Fbm(x * 0.06f, y * 0.06f, 3, 40) * 1.6f - 0.3f), fine = WarLand.Fbm(x * 0.34f, y * 0.34f, 2, 47);
            float sx = (WarLand.Noise(x * 0.13f, y * 0.13f, 71) - 0.5f) * 9f, sy = (WarLand.Noise(x * 0.13f, y * 0.13f, 73) - 0.5f) * 9f;
            Color sum = Color.clear;
            for (int k = 0; k < 5; k++)
            {
                float ox = k == 1 ? 4f : k == 2 ? -4f : 0f, oy = k == 3 ? 4f : k == 4 ? -4f : 0f;
                int c = (int)Land.CountryAt(x + ox + sx, y + oy + sy);
                sum += Color.Lerp(TableMesh.Rgb(Dark[c]), TableMesh.Rgb(Light[c]), n);
            }
            sum /= 5f;
            sum *= 0.80f + 0.40f * fine;
            var land = Land.CountryAt(x, y);
            float coast = Land.CoastAt(x, y), high = relief[p];
            bool cold = land == Country.IceMountains || land == Country.Ice || land == Country.Snow || land == Country.SnowForest;
            bool red = land == Country.RedDesert || land == Country.Badlands || land == Country.RedPeaks;
            if (land != Country.Ice && coast < 4f) sum = Color.Lerp(sum, TableMesh.Rgb(cold ? 0xC9D3D6 : land == Country.Volcano ? 0x3A3331 : 0xCDB583), Mathf.Clamp01((4f - coast) / 4f) * 0.75f);
            // Bare rock on the steeps: banded clay in the red lands, blue-grey stone under the snow.
            bare = Mathf.Clamp01((0.86f - normal.y) * 4f + (fine - 0.5f) * 0.6f);
            Color rock = TableMesh.Rgb(cold ? 0x5E6A78 : land == Country.RedPeaks ? 0x7A3F2E : land == Country.RedDesert ? 0x96422A : land == Country.Badlands ? 0xA0643A : land == Country.Volcano || land == Country.GreyRock ? 0x453E3D : 0x6B5F52);
            rock *= 0.72f + 0.56f * fine;
            if (red) { float band = Mathf.Sin(high * 24f + fine * 3f + n * 2f); rock = Color.Lerp(rock, rock * (band > 0f ? 1.28f : 0.74f), Mathf.Abs(band) * 0.7f); }
            sum = Color.Lerp(sum, rock, bare * 0.9f);
            // Snow lies where it can hold.
            if (cold && mass[p] > 0.05f) sum = Color.Lerp(sum, new Color(0.94f, 0.97f, 1f), Mathf.Clamp01((normal.y - 0.42f) * 3.2f + (fine - 0.5f) * 0.9f) * Mathf.Clamp01(mass[p] * 2.2f));
            if (fire != null && land == Country.Volcano) sum *= 0.85f;
            float grey = sum.r * 0.3f + sum.g * 0.59f + sum.b * 0.11f;
            sum = Color.Lerp(new Color(grey, grey, grey), sum, 0.88f);
            sum.a = 1f;
            return sum;
        }

        // ---------------- Shadows ----------------

        void HillShadows()
        {
            // Half the size each way is plenty: step towards the sun and see how far the land rises above the ray; the
            // further off it stands, the softer its shadow's edge.
            int w = Land.W / 2, hh = Land.H / 2;
            var h = new float[w * hh];
            for (int j = 0; j < hh; j++) for (int i = 0; i < w; i++) h[j * w + i] = Mathf.Max(0f, relief[j * 2 * Land.W + i * 2]);
            var dir = new Vector2(Sun.x, Sun.z).normalized; float climb = Sun.y / new Vector2(Sun.x, Sun.z).magnitude * 2f / WarLand.PerUnit;
            for (int j = 0; j < hh; j++)
                for (int i = 0; i < w; i++)
                {
                    if (Land.Coast[j * 2 * Land.W + i * 2] < -40) continue;
                    float from = h[j * w + i], dark = 0f;
                    for (int s = 1; s < 22; s++)
                    {
                        int x = (int)(i + dir.x * s + 0.5f), y = (int)(j + dir.y * s + 0.5f);
                        if (x < 0 || y < 0 || x >= w || y >= hh) break;
                        dark = Mathf.Max(dark, (h[y * w + x] - from - climb * s) / (0.10f + 0.035f * s));
                    }
                    if (dark <= 0f) continue;
                    byte k = (byte)(255f * (1f - Mathf.Clamp01(dark) * 0.62f));
                    for (int q = 0; q < 4; q++) { int at = (j * 2 + (q >> 1)) * Land.W + i * 2 + (q & 1); if (k < Shade[at]) Shade[at] = k; }
                }
        }

        // A thing's long shadow on the ground, falling away from the sun.
        void Cast(float x, float y, float wide, float tall, float strength = 0.5f)
        {
            float len = tall * 1.15f * WarLand.PerUnit, r = wide * WarLand.PerUnit;
            var dir = -new Vector2(Sun.x, Sun.z).normalized;
            int reach = (int)(len + r + 2f);
            for (int j = Mathf.Max(0, (int)y - reach); j <= Mathf.Min(Land.H - 1, (int)y + reach); j++)
                for (int i = Mathf.Max(0, (int)x - reach); i <= Mathf.Min(Land.W - 1, (int)x + reach); i++)
                {
                    var d = new Vector2(i - x, j - y);
                    float along = Mathf.Clamp(Vector2.Dot(d, dir), 0f, len);
                    float off = (d - dir * along).magnitude, rr = r * Mathf.Lerp(1f, 0.35f, along / Mathf.Max(1f, len));
                    float k = Mathf.Clamp01((rr + 0.8f - off) / 1.6f) * strength * Mathf.Lerp(1f, 0.6f, along / Mathf.Max(1f, len));
                    if (k <= 0f) continue;
                    int at = j * Land.W + i; byte b = (byte)(255f * (1f - k));
                    if (b < Shade[at]) Shade[at] = b;
                }
        }

        void Soften()
        {
            var s = (byte[])Shade.Clone();
            for (int j = 1; j < Land.H - 1; j++)
                for (int i = 1; i < Land.W - 1; i++)
                {
                    int a = j * Land.W + i;
                    if (Land.Coast[a] < -8) continue;
                    Shade[a] = (byte)((s[a] * 4 + (s[a - 1] + s[a + 1] + s[a - Land.W] + s[a + Land.W]) * 2 + s[a - Land.W - 1] + s[a - Land.W + 1] + s[a + Land.W - 1] + s[a + Land.W + 1]) / 16);
                }
        }

        // ---------------- Trails, lanes and rivers ----------------

        void MakeRoads(int[][] links)
        {
            for (int a = 0; a < links.Length; a++)
                foreach (int b in links[a])
                {
                    if (b <= a) continue;
                    var from = Land.Sites[a]; var to = Land.Sites[b];
                    float len = Vector2.Distance(from, to), bow = (Hash(a, b, 5) - 0.5f) * 0.28f * len;
                    var side = new Vector2(-(to - from).y, (to - from).x) / Mathf.Max(1f, len);
                    int n = Mathf.Max(6, (int)(len / 3f));
                    var road = new Trail { A = a, B = b, Line = new List<Vector3>(n + 1) };
                    int wet = 0;
                    for (int i = 0; i <= n; i++)
                    {
                        float t = i / (float)n;
                        var p = Vector2.Lerp(from, to, t) + side * (Mathf.Sin(t * Mathf.PI) * bow + Mathf.Sin(t * Mathf.PI * 3f) * bow * 0.18f);
                        float c = Land.CoastAt(p.x, p.y);
                        if (c <= 0f) wet++;
                        var w = Land.World(p.x, p.y);
                        road.Line.Add(w);
                        if (c > 0f) Keep(p.x, p.y, 2.6f);
                    }
                    road.ByWater = wet * 4 > n;
                    Roads.Add(road);
                }
        }

        // The trails drawn on the finished land: wagon ruts ashore, dotted lanes over water.
        void LayRoads()
        {
            foreach (var road in Roads)
            {
                var fine = new List<Vector3>();
                for (int i = 0; i + 1 < road.Line.Count; i++) for (int k = 0; k < 3; k++) fine.Add(Vector3.Lerp(road.Line[i], road.Line[i + 1], k / 3f));
                fine.Add(road.Line[road.Line.Count - 1]);
                for (int i = 0; i < road.Line.Count; i++) road.Line[i] = OnLand(road.Line[i]);
                var run = new List<Vector3>();
                bool water = false;
                for (int i = 0; i < fine.Count; i++)
                {
                    var at = OnLand(fine[i]); var p = Land.Point(at);
                    bool w = Land.CoastAt(p.x, p.y) <= 0f;
                    if (run.Count > 0 && w != water) { run.Add(at); Lay(run, water); run.Clear(); }
                    water = w; run.Add(at);
                }
                Lay(run, water);
            }
        }

        Vector3 OnLand(Vector3 w) { var p = Land.Point(w); w.y = Mathf.Max(0f, Height(p.x, p.y)) + 0.07f; return w; }

        void Lay(List<Vector3> run, bool water)
        {
            if (run.Count < 2) return;
            Trails.Kind = water ? 1f : 0f;
            Trails.Ribbon(run, water ? 0.16f : 0.2f, water ? new Color32(233, 240, 235, 150) : new Color32(74, 50, 30, 190));
        }

        static readonly float[][] Courses =
        {
            new[] { 128f, 178, 152, 190, 160, 208, 150, 226, 158, 246, 150, 262 },
            new[] { 190f, 178, 214, 190, 206, 206, 226, 222 },
            new[] { 820f, 225, 842, 246, 872, 262, 890, 292, 884, 324, 900, 352 },
            new[] { 720f, 262, 742, 296, 730, 322, 712, 340, 704, 366 },
            new[] { 322f, 250, 312, 268, 290, 280, 286, 306 },
            new[] { 196f, 340, 178, 358, 170, 384, 156, 404 },
            new[] { 300f, 452, 322, 470, 318, 490 },
        };

        void Rivers()
        {
            foreach (var c in Courses)
            {
                var pts = new List<Vector2>();
                for (int i = 0; i < c.Length; i += 2) pts.Add(new Vector2(c[i], Land.H - 1 - c[i + 1]));
                var line = new List<Vector3>();
                for (int i = 0; i + 1 < pts.Count; i++)
                    for (int k = 0; k < 8; k++)
                    {
                        Vector2 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Count - 1, i + 2)];
                        float t = k / 8f;
                        var p = 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (3f * p1 - p0 - 3f * p2 + p3) * t * t * t);
                        if (Land.CoastAt(p.x, p.y) < -1f) continue;
                        line.Add(On(p.x, p.y, 0.045f));
                        Keep(p.x, p.y, 3f);
                    }
                if (line.Count < 3) continue;
                Trails.Kind = 2f;
                line.Reverse();
                Trails.Ribbon(line, 0.42f, new Color32(84, 132, 146, 235), 0.35f);
            }
        }

        // ---------------- Peaks, mesas, craters, woods ----------------

        delegate void Point(int p, float x, float y, float away);

        // Visits every land point within a reach of a spot; away is 0 at the spot and 1 at the reach, on a ragged ring.
        void Stamp(float x, float y, float reach, float ragged, Point each)
        {
            int x0 = Mathf.Max(1, (int)(x - reach)), x1 = Mathf.Min(Land.W - 2, (int)(x + reach + 1f)), y0 = Mathf.Max(1, (int)(y - reach)), y1 = Mathf.Min(Land.H - 2, (int)(y + reach + 1f));
            for (int j = y0; j <= y1; j++)
                for (int i = x0; i <= x1; i++)
                {
                    int p = j * Land.W + i;
                    if (Land.Coast[p] <= 0) continue;
                    float d = Mathf.Sqrt((i - x) * (i - x) + (j - y) * (j - y)) / reach + (WarLand.Noise(i * 0.21f, j * 0.21f, 81) - 0.5f) * ragged;
                    if (d < 1f) each(p, i, j, Mathf.Max(0f, d));
                }
        }

        // A mountain's mass; neighbours grow together into a range, and RaiseMountains cuts the ridges.
        void Peak(float x, float y, float r, float h)
        {
            Stamp(x, y, r * 19f, 0.12f, (p, i, j, d) => { float m = 1f - d; mass[p] = Mathf.Max(mass[p], h * (m * 0.6f + m * m * (3f - 2f * m) * 0.4f)); });
            Keep(x, y, r * 10f);
        }

        static readonly float[] Hills = { 0.16f, 0.16f, 0.5f, 0.03f, 0.16f, 0.2f, 0.45f, 0.2f, 0.42f, 0.4f, 0.10f, 0.22f, 0.16f, 0.24f, 0.4f, 0.25f, 0.5f };

        void RaiseMountains()
        {
            for (int j = 1, p; j < Land.H - 1; j++)
                for (int i = 1; i < Land.W - 1; i++)
                {
                    p = j * Land.W + i;
                    if (Land.Coast[p] <= 0) continue;
                    // Towns keep their level ground, but its rim runs ragged, not round.
                    float wx = (WarLand.Noise(i * 0.09f, j * 0.09f, 91) - 0.5f) * 20f + (WarLand.Noise(i * 0.25f, j * 0.25f, 93) - 0.5f) * 6f;
                    float wy = (WarLand.Noise(i * 0.09f, j * 0.09f, 92) - 0.5f) * 20f + (WarLand.Noise(i * 0.25f, j * 0.25f, 94) - 0.5f) * 6f;
                    float calm = (1f - Land.Level(i + wx, j + wy)) * (1f - Mathf.Clamp01(Land.Level(i, j) * 1.6f - 0.5f)), bend = WarLand.Noise(i * 0.05f, j * 0.05f, 83) * 1.6f;
                    if (mass[p] > 0f)
                    {
                        mass[p] *= calm * Mathf.Clamp01(Land.Coast[p] / 9f);
                        relief[p] += mass[p] * (0.42f + WarLand.Ridged(i * 0.040f + bend * 0.7f, j * 0.040f - bend * 0.7f, 4, 85) + 0.10f * (WarLand.Fbm(i * 0.2f, j * 0.2f, 2, 86) - 0.5f));
                    }
                    // Hills and gullies everywhere else, each country after its kind.
                    float hill = 0f;
                    for (int k = 0; k < 5; k++) hill += Hills[(int)Land.CountryAt(i + (k == 1 ? 7f : k == 2 ? -7f : 0f), j + (k == 3 ? 7f : k == 4 ? -7f : 0f))];
                    relief[p] += hill * 0.2f * calm * Mathf.Clamp01(Land.Coast[p] / 12f) * (WarLand.Ridged(i * 0.085f - bend * 0.6f, j * 0.085f + bend * 0.6f, 4, 95) * 1.2f - 0.15f);
                }
        }

        // Table rock: a flat top, a cliff, a ledge, and scree round its foot.
        void Mesa(float x, float y, float r, float h)
        {
            Stamp(x, y, r * 15f, 0.22f, (p, i, j, d) =>
            {
                float up = d < 0.46f ? 1f : d < 0.58f ? Mathf.Lerp(1f, 0.55f, (d - 0.46f) / 0.12f) : d < 0.70f ? 0.55f - (d - 0.58f) * 0.4f : d < 0.80f ? Mathf.Lerp(0.50f, 0.16f, (d - 0.70f) / 0.10f) : 0.16f * (1f - d) / 0.20f;
                relief[p] = Mathf.Max(relief[p], 0.28f + h * up * (1f - Land.Level(i, j)));
            });
            Keep(x, y, r * 12f);
        }

        void Crater(float x, float y, float r)
        {
            Stamp(x, y, r * 16f, 0.10f, (p, i, j, d) =>
            {
                float up = d < 0.52f ? Mathf.Lerp(-0.42f, 0.62f, (d / 0.52f) * (d / 0.52f) * (d / 0.52f)) : d < 0.62f ? 0.62f : 0.62f * Mathf.Pow((1f - d) / 0.38f, 1.6f);
                relief[p] = Mathf.Max(0.06f, relief[p] + r * up * (1f - Land.Level(i, j)));
            });
            Keep(x, y, r * 13f);
        }

        void Landmarks(int spire)
        {
            int seed = 100;
            if (spire >= 0 && spire < Land.Count) SmokingMountain(spire);
            // Ridges of peaks where the ice mountains run, strongest along the middle of the land.
            for (int j = 4; j < Land.H; j += 11)
                for (int i = 4; i < Land.W; i += 11)
                {
                    seed++;
                    float x = i + (Hash(i, j, 1) - 0.5f) * 10f, y = j + (Hash(i, j, 2) - 0.5f) * 10f, coast = Land.CoastAt(x, y);
                    if (coast < 8f || Busy(x, y)) continue;
                    bool clear = !Busy(x + 4f, y) && !Busy(x - 4f, y) && !Busy(x, y + 5f) && !Busy(x, y - 4f) && Land.BorderAt(x, y) > 5f;
                    if (!clear) continue;
                    var land = Land.CountryAt(x, y);
                    float roll = Hash(i, j, 3), big = Mathf.Clamp01((coast - 8f) / 22f), r4 = Hash(i, j, 4);
                    if (land == Country.IceMountains && roll < 0.82f) Peak(x, y, 0.8f + 0.5f * big, 1.1f + 1.9f * big * (0.6f + 0.6f * r4));
                    else if (land == Country.RedPeaks && roll < 0.75f) Peak(x, y, 0.8f + 0.3f * big, 1.0f + 1.0f * r4);
                    else if (land == Country.Snow && roll < 0.07f) Peak(x, y, 0.7f, 0.8f);
                    else if (land == Country.GreyRock && roll < 0.5f) Peak(x, y, 0.8f, 1.1f);
                    else if (land == Country.Volcano && roll < 0.4f) Peak(x, y, 0.7f, 1.0f);
                    else if (land == Country.Badlands && roll < 0.22f) Mesa(x, y, 0.5f + 0.35f * r4, 0.55f + 0.5f * Hash(i, j, 6));
                    else if (land == Country.RedDesert && roll < 0.22f) Mesa(x, y, 0.55f + 0.4f * r4, 0.6f + 0.7f * Hash(i, j, 6));
                    else if (land == Country.Craters && roll < 0.34f) Crater(x, y, 0.5f + 0.35f * r4);
                    else if (land == Country.Ice && roll < 0.35f) Peak(x, y, 0.8f, 0.6f + 0.6f * r4);
                }
        }

        byte[] fire;

        /// <summary>Where the smoking mountain stands (its foot), or zero without one.</summary>
        public Vector3 Volcano { get; private set; }

        // The mountain behind The Black Spire, with fire in its crater.
        void SmokingMountain(int spire)
        {
            for (float r = 14f; r < 40f; r += 4f)
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6f + 1.2f;
                    float x = Land.Sites[spire].x + Mathf.Cos(a) * r, y = Land.Sites[spire].y + Mathf.Sin(a) * r;
                    if (Land.CoastAt(x, y) < 6f) continue;
                    const float tall = 2.3f;
                    if (fire == null) fire = new byte[Land.W * Land.H];
                    Stamp(x, y, 21f, 0.05f, (p, i, j, d) =>
                    {
                        float turnRound = Mathf.Atan2(j - y, i - x), ridge = WarLand.Noise(turnRound * 4f + 20f, d * 3f, 87);
                        float up = Mathf.Pow(1f - d, 1.75f) * (0.86f + 0.28f * ridge);
                        if (d < 0.13f) up = Mathf.Lerp(0.60f, 0.80f, (d / 0.13f) * (d / 0.13f));
                        relief[p] = Mathf.Max(relief[p], 0.2f + tall * up * (1f - Land.Level(i, j)));
                        // Fire in the crater, and three streams of it down the side.
                        float hot = d < 0.10f ? 1f : 0f;
                        for (int s = 0; s < 3; s++)
                        {
                            float off = Mathf.Abs(Mathf.DeltaAngle(turnRound * Mathf.Rad2Deg, 205f + s * 62f + Mathf.Sin(d * 9f + s) * 13f)) * Mathf.Deg2Rad * d * 21f;
                            hot = Mathf.Max(hot, Mathf.Clamp01(1.5f - off) * Mathf.Clamp01((0.78f - s * 0.12f - d) * 5f));
                        }
                        fire[p] = B(hot);
                    });
                    Volcano = Land.World(x, y) + Vector3.up * 0.1f;
                    Keep(x, y, 15f);
                    return;
                }
        }

        void Plants()
        {
            float step = rich ? 6f : 8.4f;
            int seed = 5000;
            for (float b = 2f; b < Land.H; b += step)
                for (float a = 2f; a < Land.W; a += step)
                {
                    int i = (int)a, j = (int)b; seed++;
                    float x = a + (Hash(i, j, 11) - 0.5f) * step * 0.9f, y = b + (Hash(i, j, 12) - 0.5f) * step * 0.9f;
                    if (Land.CoastAt(x, y) < 3.2f || Busy(x, y)) continue;
                    int region = RegionNear(x, y);
                    if (region == TableMesh.NoRegion || Land.BorderAt(x, y) < 3.4f) continue;
                    float roll = Hash(i, j, 13), clump = WarLand.Fbm(x * 0.05f, y * 0.05f, 2, 60), s = 0.55f + 0.35f * Hash(i, j, 14);
                    Props.Region = region; Props.Glow = 0f;
                    Props.At(On(x, y, -0.03f), Hash(i, j, 15) * 360f, s);
                    float tint = 0.88f + 0.26f * Hash(i, j, 16);
                    switch (Land.CountryAt(x, y))
                    {
                        case Country.Birch: if (clump > 0.42f && roll < 0.75f) Round(x, y, s, 0x9FA63E, 0xE0D9C4, tint, seed); else if (roll < 0.1f) Round(x, y, s, 0xC6B44A, 0xE0D9C4, tint, seed); break;
                        case Country.DarkForest: if (clump > 0.3f && roll < 0.92f) Pine(x, y, s, 0x3F5A34, 0x35502F, false, tint); break;
                        case Country.SnowForest: if (clump > 0.36f && roll < 0.85f) Pine(x, y, s, 0x3D5A4A, 0xE6EEF0, true, tint); break;
                        case Country.Redwood: if (clump > 0.3f && roll < 0.8f) Tall(x, y, s, tint, seed); break;
                        case Country.Autumn: if (clump > 0.36f && roll < 0.8f) Round(x, y, s, roll < 0.3f ? 0xD98E2B : roll < 0.55f ? 0xC96A26 : 0xB9822F, 0x6B4A30, tint, seed); break;
                        case Country.Tundra: if (clump > 0.44f && roll < 0.55f) Pine(x, y, s, 0xB08A36, 0x9A7430, false, tint); else if (roll < 0.1f) Rock(x, y, s, 0x8B7D66, seed); break;
                        case Country.Swamp: if (roll < 0.35f) Round(x, y, s, 0x6D5578, 0x3E3240, tint, seed); else if (roll < 0.5f) Pool(); break;
                        case Country.Badlands: if (roll < 0.1f) Rock(x, y, s, 0xA5643C, seed); else if (roll < 0.28f) Bush(0x8C7F45, tint, seed); else if (roll < 0.34f) Cactus(x, y, s, tint); break;
                        case Country.RedDesert: if (roll < 0.08f) Rock(x, y, s, 0x9A4128, seed); else if (roll < 0.17f) Bush(0x94803F, tint, seed); else if (roll < 0.24f) Cactus(x, y, s, tint); break;
                        case Country.Ruins: if (roll < 0.12f) Column(x, y, s); else if (roll < 0.2f) Bush(0xA6954F, tint, seed); break;
                        case Country.Craters: if (roll < 0.14f) Rock(x, y, s, 0x7B7064, seed); break;
                        case Country.IceMountains: if (roll < 0.1f) Pine(x, y, s, 0x4A6658, 0xF0F5F7, true, tint); break;
                        case Country.Snow: if (clump > 0.52f && roll < 0.4f) Pine(x, y, s, 0x4A6658, 0xF0F5F7, true, tint); else if (roll < 0.04f) Rock(x, y, s, 0x93A2AE, seed); break;
                        case Country.Volcano: if (roll < 0.1f) Bare(0x2B2423); else if (roll < 0.22f) Rock(x, y, s, 0x3B3331, seed); break;
                        case Country.GreyRock: if (roll < 0.2f) Rock(x, y, s, 0x6E615C, seed); break;
                        case Country.RedPeaks: if (roll < 0.2f) Pine(x, y, s, 0x8C7440, 0x7C6236, false, tint); break;
                    }
                }
        }

        void Trunk(int col, float r, float h) { Props.Kind = TableMesh.Solid; Props.Cone(Vector3.zero, r, r * 0.7f, h, 4, TableMesh.Rgb(col)); }

        void Pine(float x, float y, float s, int low, int high, bool snowy, float tint)
        {
            Trunk(0x4B3626, 0.035f, 0.14f);
            Props.Kind = TableMesh.Leaf;
            int sides = rich ? 8 : 5;
            Props.Cone(new Vector3(0, 0.08f, 0), 0.21f, 0.06f, 0.24f, sides, TableMesh.Rgb(low, tint * 0.9f));
            Props.Cone(new Vector3(0, 0.23f, 0), 0.17f, 0.04f, 0.24f, sides, TableMesh.Rgb(low, tint), false, 0.2f);
            Props.Cone(new Vector3(0, 0.39f, 0), 0.12f, 0f, 0.29f, sides, TableMesh.Rgb(snowy ? high : low, snowy ? 1f : tint * 1.12f), false, 0.1f);
            Cast(x, y, 0.15f * s, 0.6f * s, 0.42f);
        }

        void Round(float x, float y, float s, int leaf, int bark, float tint, int seed)
        {
            Trunk(bark, 0.03f, 0.24f);
            Props.Kind = TableMesh.Leaf;
            Props.Blob(new Vector3(0, 0.38f, 0), new Vector3(0.20f, 0.21f, 0.20f), TableMesh.Rgb(leaf, tint), 0.16f, seed, rich);
            if (rich) Props.Blob(new Vector3(0.11f, 0.29f, 0.07f), new Vector3(0.13f, 0.12f, 0.13f), TableMesh.Rgb(leaf, tint * 0.88f), 0.2f, seed + 1);
            Cast(x, y, 0.18f * s, 0.5f * s, 0.42f);
        }

        void Tall(float x, float y, float s, float tint, int seed)
        {
            Trunk(0x7A4230, 0.055f, 0.6f);
            Props.Kind = TableMesh.Leaf;
            Props.Blob(new Vector3(0, 0.75f, 0), new Vector3(0.2f, 0.26f, 0.2f), TableMesh.Rgb(0xA33A26, tint), 0.2f, seed);
            Props.Blob(new Vector3(0.08f, 0.52f, 0.05f), new Vector3(0.16f, 0.1f, 0.16f), TableMesh.Rgb(0x8C3222, tint), 0.2f, seed + 1);
            Cast(x, y, 0.17f * s, 0.9f * s, 0.45f);
        }

        void Bush(int col, float tint, int seed) { Props.Kind = TableMesh.Leaf; Props.Blob(new Vector3(0, 0.07f, 0), new Vector3(0.12f, 0.09f, 0.12f), TableMesh.Rgb(col, tint), 0.25f, seed); }

        void Rock(float x, float y, float s, int col, int seed)
        {
            Props.Kind = TableMesh.Solid;
            Props.Blob(new Vector3(0, 0.07f, 0), new Vector3(0.17f, 0.14f, 0.15f), TableMesh.Rgb(col), 0.3f, seed);
            Cast(x, y, 0.14f * s, 0.16f * s, 0.35f);
        }

        void Cactus(float x, float y, float s, float tint)
        {
            Props.Kind = TableMesh.Leaf;
            var g = TableMesh.Rgb(0x5F7B46, tint);
            Props.Box(Vector3.zero, new Vector3(0.07f, 0.42f, 0.07f), g);
            Props.Box(new Vector3(0.1f, 0.18f, 0), new Vector3(0.14f, 0.05f, 0.05f), g); Props.Box(new Vector3(0.15f, 0.18f, 0), new Vector3(0.05f, 0.17f, 0.05f), g);
            Cast(x, y, 0.05f * s, 0.4f * s, 0.4f);
        }

        void Column(float x, float y, float s)
        {
            Props.Kind = TableMesh.Solid;
            Props.Cone(Vector3.zero, 0.07f, 0.065f, 0.28f + 0.3f * Hash((int)x, (int)y, 31), 6, TableMesh.Rgb(0xE5D2A4), true);
            Props.Box(new Vector3(0.2f, 0, 0.06f), new Vector3(0.26f, 0.09f, 0.1f), TableMesh.Rgb(0xC9AE78));
            Cast(x, y, 0.07f * s, 0.4f * s, 0.4f);
        }

        void Bare(int col)
        {
            Props.Kind = TableMesh.Solid;
            Props.Cone(Vector3.zero, 0.04f, 0.01f, 0.45f, 4, TableMesh.Rgb(col));
            Props.Box(new Vector3(0.05f, 0.24f, 0), new Vector3(0.14f, 0.025f, 0.025f), TableMesh.Rgb(col));
        }

        void Pool() { Props.Kind = TableMesh.Solid; Props.Cone(new Vector3(0, 0.03f, 0), 0.26f, 0f, 0.015f, 9, TableMesh.Rgb(0x4B5F52)); }

        // ---------------- Clouds and mist ----------------

        void MakeClouds()
        {
            int seed = 9000;
            // Puffs over the whole of every region, closer together than they are wide.
            for (int j = 0; j < Land.H; j += 13)
                for (int i = (j / 13 & 1) * 7; i < Land.W; i += 14)
                {
                    seed++;
                    float x = i + (Hash(i, j, 21) - 0.5f) * 8f, y = j + (Hash(i, j, 22) - 0.5f) * 8f;
                    int a = Mathf.Clamp((int)x, 0, Land.W - 1), b = Mathf.Clamp((int)y, 0, Land.H - 1), r = Land.Region[b * Land.W + a];
                    if (r >= Land.Count) continue;
                    float k = 0.8f + 0.5f * Hash(i, j, 23), up = 1.0f + 0.5f * Hash(i, j, 24);
                    Clouds.Region = Mist.Region = r; Clouds.Kind = Mist.Kind = TableMesh.Puff; Clouds.Glow = 0f;
                    Clouds.Sprite(On(x, y, up), 2.3f * k, 1.6f * k, new Color32(238, 236, 230, 255), Hash(i, j, 25) * 40f);
                    if (Hash(i, j, 28) < 0.65f) Mist.Sprite(On(x, y, 0.35f), 1.9f * k, 1.0f * k, new Color32(122, 168, 74, 255), Hash(i, j, 27) * 40f);
                }
            // Clouds that belong to no land: they drift over the chart's rim.
            Clouds.Region = TableMesh.NoRegion; Clouds.Glow = 1f;
            for (int c = 0; c < (rich ? 11 : 6); c++)
            {
                float a = c * 2.4f + Hash(c, 1, 33), rx = Land.Width * (0.55f + 0.04f * Hash(c, 2, 33)), rz = Land.Depth * (0.57f + 0.05f * Hash(c, 3, 33));
                var mid = new Vector3(Mathf.Cos(a) * rx, 3.2f, Mathf.Sin(a) * rz);
                for (int k = 0; k < 6; k++)
                    Clouds.Sprite(mid + new Vector3((Hash(c, k, 34) - 0.5f) * 11f, Hash(c, k, 35), (Hash(c, k, 36) - 0.5f) * 4f), 2.2f + 1.8f * Hash(c, k, 37), 1.3f + 0.9f * Hash(c, k, 38), new Color32(240, 238, 232, 255), Hash(c, k, 39) * 40f);
            }
            Clouds.Glow = 0f;
        }

        // ---------------- The table ----------------

        /// <summary>The chart's paper: how far it runs past the map on every side.</summary>
        public const float Margin = 5f;

        /// <summary>Wood and brass: the shader gives them their grain and their shine.</summary>
        const float Wood = 4f, Brass = 5f;

        void MakeTable()
        {
            float w = Land.Width * 0.5f + Margin + 1.2f, d = Land.Depth * 0.5f + Margin + 1.2f;
            var t = Table;
            // Boards of the table top under everything.
            t.Kind = Wood;
            for (int i = -12; i <= 12; i++) t.Box(new Vector3(0, -0.85f, i * 7.2f), new Vector3(280f, 0.5f, 7.12f), TableMesh.Rgb(0x4E3322, 0.80f + 0.32f * Hash(i + 20, 1, 50)));
            // The frame the chart lies in: a rail with a lit inner lip.
            const float rail = 2.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                t.Box(new Vector3(0, -0.6f, s * (d + rail * 0.5f)), new Vector3(w * 2f + rail * 2f, 1.35f, rail), TableMesh.Rgb(0x7C4E2C), 0.988f);
                t.Box(new Vector3(0, -0.6f, s * (d + 0.02f)), new Vector3(w * 2f, 1.0f, 0.42f), TableMesh.Rgb(0x9C6B3C));
                t.Box(new Vector3(s * (w + rail * 0.5f), -0.6f, 0), new Vector3(rail, 1.34f, d * 2f), TableMesh.Rgb(0x744728), 0.988f);
                t.Box(new Vector3(s * (w + 0.02f), -0.6f, 0), new Vector3(0.42f, 1.0f, d * 2f), TableMesh.Rgb(0x946438));
            }
            // A brass plate round each corner, held by three studs.
            t.Kind = Brass;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    float cx = sx * (w + rail * 0.5f), cz = sz * (d + rail * 0.5f);
                    var plate = TableMesh.Rgb(0xB58A45);
                    t.Box(new Vector3(cx - sx * 2.4f, 0.70f, cz), new Vector3(rail + 5.1f, 0.16f, rail + 0.3f), plate, 0.985f);
                    t.Box(new Vector3(cx, 0.69f, cz - sz * 2.4f), new Vector3(rail + 0.3f, 0.16f, rail + 5.1f), plate, 0.985f);
                    for (int k = 0; k < 3; k++)
                        t.Cone(new Vector3(cx - (k == 1 ? sx * 4.2f : 0f), 0.85f, cz - (k == 2 ? sz * 4.2f : 0f)), 0.42f, 0.18f, 0.2f, 12, TableMesh.Rgb(0xE2BE72), true);
                }
        }
    }
}
