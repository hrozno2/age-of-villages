using System;
using System.Threading.Tasks;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The ground's five materials (view only): packed earth, loose sand, dry grass, gravel and mud, each a tiling square
    /// of <see cref="Metres"/> with colour, height, bumps, roughness and shade in its hollows, held in two texture arrays
    /// that DesertGround.shader blends by height. The shader finds a material by the painted ground's colour, so the map
    /// painter and every map's own colours stay as they are: a material only brings the detail, the paint the colour.
    ///
    /// Made in code. A photo set replaces one material when its files lie in a Resources folder as
    /// Ground/earth_color (sand_, grass_, gravel_, mud_), and beside it, each optional, _height, _normal (OpenGL: green
    /// up; imported as a plain linear texture, not as a normal map) and _rough. Any size; they need not be readable.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static class GroundMaterials
    {
        public const int Earth = 0, Sand = 1, Grass = 2, Gravel = 3, Mud = 4, Count = 5;
        /// <summary>One square of a material covers this much ground.</summary>
        public const float Metres = 6f;
        /// <summary>The colour array holds a material's colour over its own mean, times this.</summary>
        const float MeanCode = 0.4f;

        static readonly string[] Names = { "earth", "sand", "grass", "gravel", "mud" };
        static Texture2DArray colour, bumps;
        static int size;

        struct Grain { public float H, R, G, B, Rough; }

        /// <summary>Colour over mean (rgb) and height (a), one slice a material.</summary>
        public static Texture2DArray Colour { get { Require(); return colour; } }
        /// <summary>Slope (rg, 0.5 level), roughness (b) and shade in the hollows (a).</summary>
        public static Texture2DArray Bumps { get { Require(); return bumps; } }

        /// <summary>Gives a ground material the five materials and what each looks like on this map.</summary>
        public static void Dress(Material ground, MapLook look)
        {
            if (ground == null || !ground.HasProperty("_MatColour")) return;
            ground.SetTexture("_MatColour", Colour);
            ground.SetTexture("_MatBumps", Bumps);
            ground.SetFloat("_MatScale", 1f / Metres);
            ground.SetVector("_KeyEarth", Key(look.Town.a > 0f ? look.Town : Color.Lerp(look.Earth, Palette.TownGround, 0.18f), look.Biome == MapBiome.Snow ? Sand : Earth));
            ground.SetVector("_KeySand", Key(look.Trail, Sand));
            // Snow lies smooth, and nothing grows on cinders.
            ground.SetVector("_KeyGrass", Key(Color.Lerp(look.Grass, look.GrassDark, 0.5f),
                look.Biome == MapBiome.Snow ? Sand : look.Biome == MapBiome.Ash ? Gravel : Grass));
            ground.SetVector("_KeyGravel", Key(look.VergeStone, Gravel));
            ground.SetVector("_KeyMud", Key(look.TrailRut, Mud));
            ground.SetColor("_BareColor", look.Town.a > 0f ? look.Town : look.Earth);
        }

        // The shader compares square roots of linear colours, close to how the eye sees them.
        static Vector4 Key(Color c, int slice)
        {
            c = c.linear;
            return new Vector4(Mathf.Sqrt(c.r), Mathf.Sqrt(c.g), Mathf.Sqrt(c.b), slice);
        }

        static void Require()
        {
            int want = GameSettings.Quality <= 0 ? 256 : 512;
            if (colour != null && size == want) return;
            if (colour != null) UnityEngine.Object.Destroy(colour);
            if (bumps != null) UnityEngine.Object.Destroy(bumps);
            size = want;
            int n = want;
            colour = new Texture2DArray(n, n, Count, TextureFormat.RGBA32, true, false) { name = "Ground materials: colour" };
            bumps = new Texture2DArray(n, n, Count, TextureFormat.RGBA32, true, true) { name = "Ground materials: bumps" };
            foreach (var t in new[] { colour, bumps }) { t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 4; }
            for (int i = 0; i < Count; i++)
            {
                var px = new Grain[n * n];
                Color32[] normals = null;
                if (!Photo(i, n, px, out normals)) Make(i, n, px);
                Store(i, n, px, normals);
            }
            colour.Apply(true, true);
            bumps.Apply(true, true);
        }

        // ---- Photo sets ----
        static bool Photo(int slice, int n, Grain[] px, out Color32[] normals)
        {
            normals = null;
            var c = Resources.Load<Texture2D>("Ground/" + Names[slice] + "_color");
            if (c == null) return false;
            var cs = Read(c, n, false);
            var h = Resources.Load<Texture2D>("Ground/" + Names[slice] + "_height");
            var r = Resources.Load<Texture2D>("Ground/" + Names[slice] + "_rough");
            var nm = Resources.Load<Texture2D>("Ground/" + Names[slice] + "_normal");
            var hs = h != null ? Read(h, n, true) : null;
            var rs = r != null ? Read(r, n, true) : null;
            if (nm != null) normals = Read(nm, n, true);
            for (int i = 0; i < px.Length; i++)
            {
                var l = ((Color)cs[i]).linear;
                // Without a height picture the bright parts stand up.
                float high = hs != null ? hs[i].r / 255f : Mathf.Sqrt(l.grayscale);
                px[i] = new Grain { R = l.r, G = l.g, B = l.b, H = high, Rough = rs != null ? rs[i].r / 255f : 0.85f };
            }
            return true;
        }

        static Color32[] Read(Texture2D from, int n, bool linear)
        {
            var rt = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            Graphics.Blit(from, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(n, n, TextureFormat.RGBA32, false, linear);
            copy.ReadPixels(new Rect(0, 0, n, n), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            var px = copy.GetPixels32();
            UnityEngine.Object.Destroy(copy);
            return px;
        }

        // ---- Into the arrays ----
        static void Store(int slice, int n, Grain[] px, Color32[] normals)
        {
            double r = 0, g = 0, b = 0;
            for (int i = 0; i < px.Length; i++) { r += px[i].R; g += px[i].G; b += px[i].B; }
            float mr = MeanCode * px.Length / (float)Math.Max(1e-3, r), mg = MeanCode * px.Length / (float)Math.Max(1e-3, g), mb = MeanCode * px.Length / (float)Math.Max(1e-3, b);
            var soft = Blurred(px, n);
            var cs = new Color32[n * n];
            var bs = new Color32[n * n];
            // Slopes are per texel: the same stone is steeper in a smaller picture.
            float steep = 4.5f * n / 512f * 0.5f;
            Parallel.For(0, n, y =>
            {
                int up = (y + 1) % n * n, down = (y + n - 1) % n * n;
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    var p = px[i];
                    var c = new Color(Mathf.Clamp01(p.R * mr), Mathf.Clamp01(p.G * mg), Mathf.Clamp01(p.B * mb)).gamma;
                    cs[i] = new Color32(B(c.r), B(c.g), B(c.b), B(p.H));
                    byte sx, sy;
                    if (normals != null) { sx = normals[i].r; sy = normals[i].g; }
                    else
                    {
                        sx = B((px[y * n + (x + n - 1) % n].H - px[y * n + (x + 1) % n].H) * steep + 0.5f);
                        sy = B((px[down + x].H - px[up + x].H) * steep + 0.5f);
                    }
                    bs[i] = new Color32(sx, sy, B(p.Rough), B(1f - Mathf.Max(0f, soft[i] - p.H) * 2.4f));
                }
            });
            colour.SetPixels32(cs, slice);
            bumps.SetPixels32(bs, slice);
        }

        static byte B(float v) { return (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255); }

        // The heights, blurred over about a hand's breadth: what lies below it is a hollow.
        static float[] Blurred(Grain[] px, int n)
        {
            int r = n / 64;
            var a = new float[n * n];
            for (int i = 0; i < a.Length; i++) a[i] = px[i].H;
            for (int pass = 0; pass < 4; pass++)
            {
                var from = a;
                var to = new float[n * n];
                bool across = (pass & 1) == 0;
                Parallel.For(0, n, line =>
                {
                    int At(int k) { k = (k % n + n) % n; return across ? line * n + k : k * n + line; }
                    float sum = 0f;
                    for (int k = -r; k <= r; k++) sum += from[At(k)];
                    for (int k = 0; k < n; k++)
                    {
                        to[At(k)] = sum / (2 * r + 1);
                        sum += from[At(k + r + 1)] - from[At(k - r)];
                    }
                });
                a = to;
            }
            return a;
        }

        // ---- Made in code ----
        static void Make(int slice, int n, Grain[] px)
        {
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    px[y * n + x] = slice == Earth ? EarthAt(u, v) : slice == Sand ? SandAt(u, v) : slice == Gravel ? GravelAt(u, v) : slice == Mud ? MudAt(u, v) : SoilAt(u, v);
                }
            });
            if (slice == Grass) Blades(px, n);
        }

        static float Step(float a, float b, float x) { return DesertZones.Step(a, b, x); }

        static Grain Grey(float h, float c, float rough) { return new Grain { H = h, R = c, G = c, B = c, Rough = rough }; }

        static Grain Mix(Grain a, float r, float g, float b, float k)
        {
            a.R += (r - a.R) * k; a.G += (g - a.G) * k; a.B += (b - a.B) * k;
            return a;
        }

        // Trodden earth: soft lumps, crumbs and small stones pressed in, a hairline crack here and there.
        static Grain EarthAt(float u, float v)
        {
            float big = Fbm(u, v, 4, 4, 11), mid = Fbm(u, v, 16, 4, 31), fine = Fbm(u, v, 96, 2, 51);
            float st = Stones(u, v, 46, 0.42f, 0.1f, 0.34f, 70, out float t), gr = Stones(u, v, 110, 0.4f, 0.15f, 0.42f, 90, out float gt);
            float ck = (1f - Step(0f, 0.045f, Crack(u, v, 11, 110, 0.5f))) * Step(0.54f, 0.7f, Fbm(u, v, 7, 3, 130)) * 0.55f;
            float tone = 0.9f + 0.28f * (big - 0.5f) + 0.3f * (mid - 0.5f) + 0.22f * (fine - 0.5f);
            var g = Grey(0.36f + 0.3f * (big - 0.5f) + 0.22f * (mid - 0.5f) + 0.09f * (fine - 0.5f) + 0.07f * Step(0.5f, 0.72f, mid) + st * 0.42f + gr * 0.1f - ck * 0.16f,
                tone, 0.84f - 0.16f * Step(0.02f, 0.07f, st));
            t = 0.72f + 0.5f * t;
            g = Mix(g, 1.12f * t, 1.08f * t, 1.02f * t, Step(0.02f, 0.07f, st) * 0.85f);
            gt = 0.6f + 0.75f * gt;
            g = Mix(g, 1.1f * gt, 1.08f * gt, 1.05f * gt, Step(0.03f, 0.12f, gr) * 0.45f);
            float dark = 1f - 0.45f * ck;
            g.R *= dark; g.G *= dark; g.B *= dark;
            return g;
        }

        // Loose sand: the wind's low ripples, fading in and out.
        static Grain SandAt(float u, float v)
        {
            float wave = Mathf.Sin((v * 15f + u * 2f + (Fbm(u, v, 4, 3, 211) - 0.5f) * 2.6f) * 2f * Mathf.PI) * 0.5f + 0.5f;
            wave *= Mathf.Sqrt(wave);
            float on = Step(0.35f, 0.6f, Fbm(u, v, 3, 3, 231)), fine = Fbm(u, v, 128, 2, 251), big = Fbm(u, v, 6, 4, 261);
            float st = Stones(u, v, 60, 0.07f, 0.12f, 0.34f, 270, out float t);
            var g = Grey(0.3f + 0.17f * wave * on + 0.25f * (big - 0.5f) + 0.06f * (fine - 0.5f) + st * 0.35f,
                0.94f + 0.09f * (wave - 0.5f) * on + 0.2f * (big - 0.5f) + 0.2f * (fine - 0.5f), 0.9f);
            t = 0.6f + 0.5f * t;
            return Mix(g, t, t, t, Step(0.02f, 0.07f, st) * 0.8f);
        }

        // Gravel: rounded stones of three sizes, every one of its own tone, in dark grit.
        static Grain GravelAt(float u, float v)
        {
            float a = Stones(u, v, 17, 0.8f, 0.22f, 0.52f, 310, out float ta) * 1.05f, b = Stones(u, v, 34, 0.85f, 0.2f, 0.52f, 330, out float tb) * 0.55f,
                c = Stones(u, v, 74, 0.9f, 0.2f, 0.5f, 350, out float tc) * 0.28f, fine = Fbm(u, v, 64, 3, 370);
            float h = Mathf.Max(a, Mathf.Max(b, c)), t = a >= h ? ta : b >= h ? tb : tc;
            float grit = 0.5f * (0.8f + 0.4f * fine), hue = t * 7f % 1f - 0.5f, tone = 0.72f + 0.55f * t + 0.35f * (fine - 0.5f);
            var g = new Grain { H = 0.12f + h * 1.15f + 0.1f * (fine - 0.5f), R = grit, G = grit * 0.94f, B = grit * 0.88f, Rough = 0.72f - 0.1f * t };
            return Mix(g, (1f + 0.12f * hue) * tone, tone, (0.97f - 0.2f * hue) * tone, Step(0.03f, 0.1f, h));
        }

        // Mud: churned and lumpy, dried into plates in places.
        static Grain MudAt(float u, float v)
        {
            float big = Fbm(u, v, 4, 4, 411), mid = Fbm(u, v, 14, 3, 431), fine = Fbm(u, v, 80, 3, 470);
            float plates = Step(0.4f, 0.62f, Fbm(u, v, 5, 3, 490)), c = Crack(u, v, 13, 450, 0.35f);
            float e = 1f - (1f - Step(0f, 0.13f, c)) * plates * 0.4f, curl = Step(0.04f, 0.2f, c) * (1f - Step(0.2f, 0.5f, c)) * plates;
            return Grey(0.2f + 0.3f * e + 0.05f * curl + 0.4f * (big - 0.5f) + 0.34f * (mid - 0.5f) + 0.07f * (fine - 0.5f),
                0.62f + 0.34f * e + 0.06f * curl + 0.3f * (big - 0.5f) + 0.2f * (mid - 0.5f) + 0.12f * (fine - 0.5f), 0.5f + 0.25f * e);
        }

        // The bare soil the grass stands on.
        static Grain SoilAt(float u, float v)
        {
            float fine = Fbm(u, v, 64, 3, 531), tone = 0.75f + 0.5f * fine;
            return new Grain { H = 0.1f + 0.22f * (Fbm(u, v, 5, 4, 511) - 0.5f) + 0.08f * (fine - 0.5f), R = 0.78f * tone, G = 0.74f * tone, B = 0.66f * tone, Rough = 0.88f };
        }

        // Dry grass: nine blades to a tuft, lying over each other, straw and dull green.
        static void Blades(Grain[] px, int n)
        {
            float s = n / 512f;
            for (int q = 0; q < 25200; q++)
            {
                int tuft = q / 9;
                float tx = Noise.Hash(tuft, 0, 640), ty = Noise.Hash(tuft, 0, 641);
                float dense = Noise.Value(tx * 6f, ty * 6f, 620, 6) * 0.6f + Noise.Value(tx * 17f, ty * 17f, 621, 17) * 0.4f;
                float tone = Noise.Hash(q, 0, 606);
                if (dense < 0.34f + 0.16f * Noise.Hash(q, 0, 608)) continue;
                float x = tx * n + (Noise.Hash(q, 0, 600) - 0.5f) * 8f * s, y = ty * n + (Noise.Hash(q, 0, 601) - 0.5f) * 9f * s;
                float angle = Noise.Hash(q, 0, 602) * 2f * Mathf.PI, length = (5f + 9f * Noise.Hash(q, 0, 603) * (0.5f + dense)) * s;
                float bend = (Noise.Hash(q, 0, 604) - 0.5f) * 1.8f, wide = (0.7f + 0.6f * Noise.Hash(q, 0, 605)) * s, green = Noise.Hash(tuft, 0, 642) * 0.55f;
                float r = 1.12f + (0.62f - 1.12f) * green, g = 1.02f + (0.82f - 1.02f) * green, b = 0.72f + (0.42f - 0.72f) * green;
                int steps = Mathf.Max(3, Mathf.CeilToInt(length * 1.6f));
                for (int i = 0; i < steps; i++)
                {
                    float t = i / (float)steps;
                    x += Mathf.Cos(angle + bend * t) * length / steps;
                    y += Mathf.Sin(angle + bend * t) * length / steps;
                    float high = 0.18f + 0.24f * Mathf.Sin(Mathf.Min(1f, t * 1.25f + 0.12f) * 2.2f) * (0.6f + 0.4f * tone), w = wide * (1f - t * t) + 0.35f;
                    float shade = (0.72f + 0.42f * tone) * (0.7f + 0.4f * t);
                    int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
                    for (int dy = -1; dy <= 2; dy++)
                        for (int dx = -1; dx <= 2; dx++)
                        {
                            float ox = xi + dx + 0.5f - x, oy = yi + dy + 0.5f - y, d = Mathf.Sqrt(ox * ox + oy * oy), cover = Mathf.Clamp01(w * 0.5f + 0.5f - d);
                            if (cover <= 0f) continue;
                            int at = ((yi + dy) % n + n) % n * n + ((xi + dx) % n + n) % n;
                            float top = high - 0.12f * (d / w) * (d / w);
                            if (top <= px[at].H) continue;
                            px[at].H += (top - px[at].H) * cover;
                            px[at] = Mix(px[at], r * shade, g * shade, b * shade, cover);
                        }
                }
            }
        }

        // ---- Tiling patterns ----
        static float Fbm(float u, float v, int period, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++, period *= 2, amp *= 0.5f) { sum += Noise.Value(u * period, v * period, seed + o, period) * amp; norm += amp; }
            return sum / norm;
        }

        // Rounded stones strewn over a grid: the height at a point (0 between them) and the stone's own tone.
        static float Stones(float u, float v, int p, float share, float small, float large, int seed, out float tone)
        {
            float x = u * p + (Noise.Value(u * p * 3f, v * p * 3f, seed + 20, p * 3) - 0.5f) * 0.25f, y = v * p + (Noise.Value(u * p * 3f, v * p * 3f, seed + 21, p * 3) - 0.5f) * 0.25f;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float best = 0f;
            tone = 0f;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int a = ((cx + i) % p + p) % p, b = ((cy + j) % p + p) % p;
                    if (Noise.Hash(a, b, seed) >= share) continue;
                    float z = Noise.Hash(a, b, seed + 1), r = small + (large - small) * z * z;
                    float dx = x - cx - i - 0.2f - 0.6f * Noise.Hash(a, b, seed + 2), dy = y - cy - j - 0.2f - 0.6f * Noise.Hash(a, b, seed + 3);
                    if (dx * dx + dy * dy > r * r) continue;
                    float turn = Noise.Hash(a, b, seed + 4) * Mathf.PI, cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
                    float lx = dx * cos + dy * sin, ly = (dy * cos - dx * sin) / (0.65f + 0.35f * Noise.Hash(a, b, seed + 5));
                    float d = (lx * lx + ly * ly) / (r * r);
                    if (d >= 1f) continue;
                    float h = Mathf.Sqrt(1f - d * d) * r;
                    if (h > best) { best = h; tone = Noise.Hash(a, b, seed + 6); }
                }
            return best;
        }

        // Cells of cracked ground: 0 on a crack.
        static float Crack(float u, float v, int p, int seed, float warp)
        {
            float x = u * p + (Noise.Value(u * p * 2f, v * p * 2f, seed + 9, p * 2) - 0.5f) * warp, y = v * p + (Noise.Value(u * p * 2f, v * p * 2f, seed + 8, p * 2) - 0.5f) * warp;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float near = 9f, next = 9f;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int a = ((cx + i) % p + p) % p, b = ((cy + j) % p + p) % p;
                    float dx = cx + i + 0.15f + 0.7f * Noise.Hash(a, b, seed) - x, dy = cy + j + 0.15f + 0.7f * Noise.Hash(a, b, seed + 1) - y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < near) { next = near; near = d; }
                    else if (d < next) next = d;
                }
            return next - near;
        }
    }
}
