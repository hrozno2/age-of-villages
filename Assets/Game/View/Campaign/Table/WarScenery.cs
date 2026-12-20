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
            MakeRoads(links);
            for (int i = 0; i < land.Count; i++) Keep(land.Sites[i].x, land.Sites[i].y, land.Room[i] * WarLand.PerUnit + 1f);
            MakeGround();
            HillShadows();
            Rivers();
            Landmarks(spire);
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

        Vector3 On(float x, float y, float lift = 0f) { var p = Land.World(x, y); p.y = Land.HeightAt(x, y) + lift; return p; }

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

        const int Step = 3;

        void MakeGround()
        {
            int gw = (Land.W - 1) / Step + 1, gh = (Land.H - 1) / Step + 1;
            var h = new float[gw * gh]; var id = new int[gw * gh];
            for (int j = 0; j < gh; j++) for (int i = 0; i < gw; i++) { h[j * gw + i] = Land.HeightAt(i * Step, j * Step); id[j * gw + i] = -1; }
            for (int j = 0; j < gh - 1; j++)
                for (int i = 0; i < gw - 1; i++)
                {
                    int a = j * gw + i;
                    if (Mathf.Max(Mathf.Max(h[a], h[a + 1]), Mathf.Max(h[a + gw], h[a + gw + 1])) < -0.75f) continue;
                    int p = GroundVert(h, id, gw, gh, i, j), q = GroundVert(h, id, gw, gh, i, j + 1), r = GroundVert(h, id, gw, gh, i + 1, j + 1), s = GroundVert(h, id, gw, gh, i + 1, j);
                    Ground.Link(p, q, r); Ground.Link(p, r, s);
                }
        }

        int GroundVert(float[] h, int[] id, int gw, int gh, int i, int j)
        {
            int a = j * gw + i;
            if (id[a] >= 0) return id[a];
            float l = h[j * gw + Mathf.Max(0, i - 1)], r = h[j * gw + Mathf.Min(gw - 1, i + 1)], d = h[Mathf.Max(0, j - 1) * gw + i], u = h[Mathf.Min(gh - 1, j + 1) * gw + i];
            float run = Step * 2f / WarLand.PerUnit;
            var normal = new Vector3((l - r) / run, 1f, (d - u) / run).normalized;
            float x = i * Step, y = j * Step;
            var p = Land.World(x, y); p.y = h[a];
            Ground.Region = RegionNear(x, y);
            return id[a] = Ground.Point(p, normal, GroundColour(x, y, normal));
        }

        Color32 GroundColour(float x, float y, Vector3 normal)
        {
            // Countries run into each other over a few points.
            Color sum = Color.clear;
            for (int k = 0; k < 5; k++)
            {
                float ox = k == 1 ? 4f : k == 2 ? -4f : 0f, oy = k == 3 ? 4f : k == 4 ? -4f : 0f;
                int c = (int)Land.CountryAt(x + ox, y + oy);
                float n = Mathf.Clamp01(WarLand.Fbm(x * 0.06f, y * 0.06f, 3, 40 + c) * 1.6f - 0.3f);
                sum += Color.Lerp(TableMesh.Rgb(Dark[c]), TableMesh.Rgb(Light[c]), n);
            }
            sum /= 5f;
            var land = Land.CountryAt(x, y);
            float coast = Land.CoastAt(x, y);
            // Beaches, and bare rock on the steeps.
            if (land != Country.Ice && coast < 4f) sum = Color.Lerp(sum, TableMesh.Rgb(land == Country.Snow || land == Country.IceMountains ? 0xD5E0E6 : land == Country.Volcano ? 0x3A3331 : 0xD8C49A), Mathf.Clamp01((4f - coast) / 4f) * 0.75f);
            float steep = Mathf.Clamp01((0.9f - normal.y) * 5f);
            sum = Color.Lerp(sum, TableMesh.Rgb(land == Country.IceMountains || land == Country.Ice ? 0x8FA6B8 : land == Country.RedDesert || land == Country.Badlands || land == Country.RedPeaks ? 0x74382A : 0x6E6253), steep * 0.6f);
            sum.a = 1f;
            return sum;
        }

        // ---------------- Shadows ----------------

        void HillShadows()
        {
            // Half the size each way is plenty: step towards the sun and see whether the land rises above the ray.
            int w = Land.W / 2, hh = Land.H / 2;
            var h = new float[w * hh];
            for (int j = 0; j < hh; j++) for (int i = 0; i < w; i++) h[j * w + i] = Land.Coast[j * 2 * Land.W + i * 2] > 0 ? Land.HeightAt(i * 2, j * 2) : 0f;
            var dir = new Vector2(Sun.x, Sun.z).normalized; float climb = Sun.y / new Vector2(Sun.x, Sun.z).magnitude * 2f / WarLand.PerUnit;
            for (int j = 0; j < hh; j++)
                for (int i = 0; i < w; i++)
                {
                    float from = h[j * w + i], dark = 0f;
                    for (int s = 1; s < 12; s++)
                    {
                        int x = (int)(i + dir.x * s), y = (int)(j + dir.y * s);
                        if (x < 0 || y < 0 || x >= w || y >= hh) break;
                        dark = Mathf.Max(dark, h[y * w + x] - from - climb * s);
                    }
                    if (dark <= 0f) continue;
                    byte k = (byte)(255f * (1f - Mathf.Clamp01(dark * 5f) * 0.5f));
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
                        w.y = Mathf.Max(0f, Land.HeightAt(p.x, p.y)) + 0.05f;
                        road.Line.Add(w);
                        if (c > 0f) Keep(p.x, p.y, 2.6f);
                    }
                    road.ByWater = wet * 4 > n;
                    Roads.Add(road);
                    // Wagon ruts on land, pale lanes over water.
                    var run = new List<Vector3>();
                    bool water = false;
                    for (int i = 0; i <= n; i++)
                    {
                        var p = Land.Point(road.Line[i]);
                        bool w = Land.CoastAt(p.x, p.y) <= 0f;
                        if (run.Count > 0 && w != water) { run.Add(road.Line[i]); Lay(run, water); run.Clear(); }
                        water = w; run.Add(road.Line[i]);
                    }
                    Lay(run, water);
                }
        }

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

        void Peak(float x, float y, float r, float h, int rock, int snow, int seed, float snowLine = 0.45f)
        {
            Props.Region = RegionNear(x, y); Props.Kind = TableMesh.Solid; Props.Glow = 0f; Props.Grounding = 0f;
            Props.At(On(x, y, -0.12f), Hash(seed, 1, 3) * 360f);
            // A lumpy pyramid: two rings of uneven points and a tip.
            const int sides = 7;
            var low = new Vector3[sides]; var mid = new Vector3[sides];
            var tip = new Vector3((Hash(seed, 2, 3) - 0.5f) * r * 0.3f, h, (Hash(seed, 3, 3) - 0.5f) * r * 0.3f);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, k = 0.8f + 0.4f * Hash(seed, i, 4), m = 0.52f + 0.2f * Hash(seed, i, 6);
                low[i] = new Vector3(Mathf.Cos(a) * r * k, 0, Mathf.Sin(a) * r * k);
                mid[i] = Vector3.Lerp(tip, low[i], m); mid[i].y = h * (1f - snowLine) * (0.85f + 0.3f * Hash(seed, i, 7));
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                float k = 0.86f + 0.28f * Hash(seed, i, 8);
                Props.Quad(low[i], mid[i], mid[j], low[j], TableMesh.Rgb(rock, k));
                Props.Face(mid[i], tip, mid[j], TableMesh.Rgb(snow, 0.94f + 0.1f * Hash(seed, i, 9)));
            }
            Props.Grounding = 0.5f;
            Cast(x, y, r * 0.75f, h * 0.9f, 0.55f);
            Keep(x, y, r * WarLand.PerUnit * 0.8f);
        }

        void Mesa(float x, float y, float r, float h, int seed, bool red)
        {
            Props.Region = RegionNear(x, y); Props.Kind = TableMesh.Solid; Props.At(On(x, y, -0.06f), Hash(seed, 1, 3) * 360f);
            int a = red ? 0xA8472B : 0xB5713F, b = red ? 0xC9683C : 0xD29558, top = red ? 0xD98A55 : 0xE0B57C;
            Props.Cone(Vector3.zero, r * 1.25f, r * 1.02f, h * 0.3f, 8, TableMesh.Rgb(a, 0.9f), true, 0f, false);
            Props.Cone(new Vector3(0, h * 0.3f, 0), r * 0.9f, r * 0.84f, h * 0.4f, 8, TableMesh.Rgb(b), true, 0.03f, false);
            Props.Cone(new Vector3(0, h * 0.7f, 0), r * 0.8f, r * 0.72f, h * 0.3f, 8, TableMesh.Rgb(top), true, 0.05f, false);
            Cast(x, y, r, h, 0.5f);
            Keep(x, y, r * WarLand.PerUnit + 1f);
        }

        void Crater(float x, float y, float r, int seed)
        {
            Props.Region = RegionNear(x, y); Props.Kind = TableMesh.Solid; Props.At(On(x, y, -0.02f), Hash(seed, 1, 3) * 360f);
            Props.Cone(Vector3.zero, r * 1.35f, r, r * 0.42f, 12, TableMesh.Rgb(0x8A7D6D));
            Props.Cone(new Vector3(0, r * 0.1f, 0), r * 0.55f, r, r * 0.32f, 12, TableMesh.Rgb(0x5B5046));
            Props.Cone(new Vector3(0, r * 0.1f, 0), r * 0.55f, 0f, 0.02f, 12, TableMesh.Rgb(0x3A322B));
            Cast(x, y, r, r * 0.5f, 0.4f);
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
                    if (land == Country.IceMountains && roll < 0.82f) Peak(x, y, 0.75f + 0.55f * big, 1.0f + 1.5f * big * (0.6f + 0.6f * r4), 0x7C8FA3, 0xF3F8FB, seed, 0.62f);
                    else if (land == Country.RedPeaks && roll < 0.75f) Peak(x, y, 0.7f + 0.3f * big, 0.9f + 0.7f * r4, 0x8A4634, 0xC98B6B, seed, 0.34f);
                    else if (land == Country.Snow && roll < 0.07f) Peak(x, y, 0.6f, 0.8f, 0x8595A3, 0xF4F8FA, seed, 0.6f);
                    else if (land == Country.GreyRock && roll < 0.5f) Peak(x, y, 0.7f, 0.9f, 0x5F5350, 0x85756E, seed, 0.3f);
                    else if (land == Country.Volcano && roll < 0.4f) Peak(x, y, 0.5f, 0.8f, 0x2E2928, 0x4B4341, seed, 0.3f);
                    else if (land == Country.Badlands && roll < 0.22f) Mesa(x, y, 0.42f + 0.3f * r4, 0.55f + 0.5f * Hash(i, j, 6), seed, false);
                    else if (land == Country.RedDesert && roll < 0.22f) Mesa(x, y, 0.45f + 0.35f * r4, 0.6f + 0.7f * Hash(i, j, 6), seed, true);
                    else if (land == Country.Craters && roll < 0.34f) Crater(x, y, 0.5f + 0.35f * r4, seed);
                    else if (land == Country.Ice && roll < 0.35f) Peak(x, y, 0.8f, 0.7f + 0.7f * r4, 0x9CC5DC, 0xEAF6FB, seed, 0.5f);
                }
        }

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
                    Volcano = On(x, y);
                    var foot = Volcano - Vector3.up * 0.1f;
                    Props.Region = spire; Props.Kind = TableMesh.Solid; Props.At(foot);
                    Props.Cone(Vector3.zero, 1.35f, 0.42f, 1.7f, 11, TableMesh.Rgb(0x3A302E), false, 0f, false);
                    Props.Glow = 1.6f;
                    Props.Cone(new Vector3(0, 1.62f, 0), 0.42f, 0f, 0.02f, 11, TableMesh.Rgb(0xFF7A2A));
                    for (int s = 0; s < 4; s++)
                    {
                        Props.At(foot, 40f + s * 95f);
                        Props.Quad(new Vector3(0.43f, 1.69f, -0.07f), new Vector3(0.43f, 1.69f, 0.07f), new Vector3(1.22f, 0.28f, 0.05f), new Vector3(1.22f, 0.28f, -0.04f), TableMesh.Rgb(0xF2551C));
                    }
                    Props.Glow = 0f;
                    Cast(x, y, 1.1f, 1.5f, 0.55f);
                    Keep(x, y, 14f);
                    return;
                }
        }

        void Plants()
        {
            float step = rich ? 4.2f : 6f;
            int seed = 5000;
            for (float b = 2f; b < Land.H; b += step)
                for (float a = 2f; a < Land.W; a += step)
                {
                    int i = (int)a, j = (int)b; seed++;
                    float x = a + (Hash(i, j, 11) - 0.5f) * step * 0.9f, y = b + (Hash(i, j, 12) - 0.5f) * step * 0.9f;
                    if (Land.CoastAt(x, y) < 3.2f || Busy(x, y)) continue;
                    int region = RegionNear(x, y);
                    if (region == TableMesh.NoRegion || Land.BorderAt(x, y) < 3.4f) continue;
                    float roll = Hash(i, j, 13), clump = WarLand.Fbm(x * 0.05f, y * 0.05f, 2, 60), s = 0.75f + 0.5f * Hash(i, j, 14);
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
            Props.Cone(new Vector3(0, 0.1f, 0), 0.22f, 0.03f, 0.34f, 6, TableMesh.Rgb(low, tint));
            Props.Cone(new Vector3(0, 0.3f, 0), 0.16f, 0f, 0.36f, 6, TableMesh.Rgb(snowy ? high : low, snowy ? 1f : tint * 1.12f));
            Cast(x, y, 0.15f * s, 0.6f * s, 0.42f);
        }

        void Round(float x, float y, float s, int leaf, int bark, float tint, int seed)
        {
            Trunk(bark, 0.03f, 0.24f);
            Props.Kind = TableMesh.Leaf;
            Props.Blob(new Vector3(0, 0.38f, 0), new Vector3(0.21f, 0.22f, 0.21f), TableMesh.Rgb(leaf, tint), 0.16f, seed);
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
                    Clouds.Region = Mist.Region = r; Clouds.Kind = Mist.Kind = TableMesh.Puff;
                    Clouds.At(On(x, y, up), Hash(i, j, 25) * 360f, k);
                    Clouds.Blob(Vector3.zero, new Vector3(1.15f, 0.42f, 0.95f), new Color32(236, 232, 222, 255), 0.14f, seed, true, 0.08f);
                    if (Hash(i, j, 26) < 0.55f)
                    {
                        Clouds.At(On(x + 4f, y + 2f, up + 0.28f), 0f, k * 0.6f);
                        Clouds.Blob(Vector3.zero, new Vector3(1f, 0.5f, 0.9f), new Color32(246, 243, 236, 255), 0.14f, seed + 3, true, 0.08f);
                    }
                    if (Hash(i, j, 28) < 0.65f)
                    {
                        Mist.At(On(x, y, 0.16f), Hash(i, j, 27) * 360f, k * 0.85f);
                        Mist.Blob(Vector3.zero, new Vector3(1.1f, 0.24f, 0.8f), new Color32(122, 168, 74, 255), 0.16f, seed + 7, true, 0.1f);
                    }
                }
        }

        // ---------------- The table ----------------

        /// <summary>The sea's edge: how far it runs past the map on every side.</summary>
        public const float Margin = 2.2f;

        void MakeTable()
        {
            float w = Land.Width * 0.5f + Margin, d = Land.Depth * 0.5f + Margin;
            var t = Table;
            // Boards of the table top under everything.
            for (int i = -9; i <= 9; i++) t.Box(new Vector3(0, -2.1f, i * 7.2f), new Vector3(240f, 0.5f, 7.1f), TableMesh.Rgb(0x4A3020, 0.82f + 0.3f * Hash(i + 20, 1, 50)));
            // The tray's frame: a dark outer rail and a lit inner lip.
            int wood = 0x7A4C2A;
            for (int s = -1; s <= 1; s += 2)
            {
                t.Box(new Vector3(0, -1.7f, s * (d + 1.1f)), new Vector3(w * 2f + 4.4f, 2.5f, 2.2f), TableMesh.Rgb(wood), 0.985f);
                t.Box(new Vector3(0, -1.2f, s * (d + 0.15f)), new Vector3(w * 2f + 0.3f, 1.5f, 0.5f), TableMesh.Rgb(0xA87A45));
                t.Box(new Vector3(s * (w + 1.1f), -1.7f, 0), new Vector3(2.2f, 2.5f, d * 2f), TableMesh.Rgb(wood, 0.92f), 0.985f);
                t.Box(new Vector3(s * (w + 0.15f), -1.2f, 0), new Vector3(0.5f, 1.5f, d * 2f), TableMesh.Rgb(0xA87A45, 0.95f));
            }
            // Brass corners and studs.
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var at = new Vector3(sx * (w + 1.1f), -1.6f, sz * (d + 1.1f));
                    t.Box(at, new Vector3(3f, 2.62f, 3f), TableMesh.Rgb(0xB98B3E), 0.97f);
                    t.Cone(at + Vector3.up * 2.6f, 0.5f, 0.2f, 0.3f, 10, TableMesh.Rgb(0xE0B868), true);
                }
            for (int i = -6; i <= 6; i++)
                for (int s = -1; s <= 1; s += 2) t.Cone(new Vector3(i * w / 7f, 0.78f, s * (d + 1.2f)), 0.22f, 0.1f, 0.12f, 8, TableMesh.Rgb(0xD3A654), true);
        }
    }
}
