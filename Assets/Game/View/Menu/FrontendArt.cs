using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The front end's materials, made in code once per run: tooled leather, stained planks and worn paper (tiling or
    /// stretched textures), a screen vignette and a side shade. <see cref="Skin"/> puts them on every element of a
    /// subtree that carries fe-leather, fe-wood, fe-paper, fe-vignette or fe-shade; <see cref="Trim"/> adds stitching
    /// and brass rivets to a panel. Nothing here runs per frame.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class FrontendArt
    {
        static Texture2D leather, wood, paper, vignette, shade;

        public static Texture2D Leather { get { if (leather == null) leather = MakeLeather(256); return leather; } }
        public static Texture2D Wood { get { if (wood == null) wood = MakeWood(256); return wood; } }
        public static Texture2D Paper { get { if (paper == null) paper = MakePaper(512); return paper; } }
        public static Texture2D Vignette { get { if (vignette == null) vignette = MakeVignette(256); return vignette; } }
        public static Texture2D Shade { get { if (shade == null) shade = MakeShade(256); return shade; } }

        /// <summary>Gives every skinned element under <paramref name="root"/> its texture.</summary>
        public static void Skin(VisualElement root)
        {
            if (root == null) return;
            Put(root, "fe-leather", Leather);
            Put(root, "fe-wood", Wood);
            Put(root, "fe-paper", Paper);
            Put(root, "fe-vignette", Vignette);
            Put(root, "fe-shade", Shade);
        }

        static void Put(VisualElement root, string cls, Texture2D t)
        {
            var bg = new StyleBackground(t);
            if (root.ClassListContains(cls)) root.style.backgroundImage = bg;
            root.Query(className: cls).ForEach(e => e.style.backgroundImage = bg);
        }

        /// <summary>Adds the stitched edge and corner rivets to a panel (drawn behind its content).</summary>
        public static VisualElement Trim(VisualElement panel, bool rivets = true)
        {
            var t = new TrimLayer(rivets);
            panel.Insert(0, t);
            return t;
        }

        sealed class TrimLayer : VisualElement
        {
            readonly bool rivets;

            public TrimLayer(bool rivets)
            {
                this.rivets = rivets;
                name = "fe-trim";
                pickingMode = PickingMode.Ignore;
                AddToClassList("fe-trim");
                style.position = Position.Absolute;
                style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
                generateVisualContent += Paint;
            }

            void Paint(MeshGenerationContext ctx)
            {
                var r = contentRect;
                if (float.IsNaN(r.width) || r.width < 30f || r.height < 30f) return;
                var p = ctx.painter2D;
                float inset = 8f;
                p.strokeColor = new Color(0.92f, 0.78f, 0.52f, 0.42f);
                p.lineWidth = 1.5f;
                p.lineCap = LineCap.Butt;
                Dashes(p, new Vector2(r.xMin + inset, r.yMin + inset), new Vector2(r.xMax - inset, r.yMin + inset));
                Dashes(p, new Vector2(r.xMax - inset, r.yMin + inset), new Vector2(r.xMax - inset, r.yMax - inset));
                Dashes(p, new Vector2(r.xMax - inset, r.yMax - inset), new Vector2(r.xMin + inset, r.yMax - inset));
                Dashes(p, new Vector2(r.xMin + inset, r.yMax - inset), new Vector2(r.xMin + inset, r.yMin + inset));
                if (!rivets) return;
                float c = 15f;
                Rivet(p, new Vector2(r.xMin + c, r.yMin + c));
                Rivet(p, new Vector2(r.xMax - c, r.yMin + c));
                Rivet(p, new Vector2(r.xMax - c, r.yMax - c));
                Rivet(p, new Vector2(r.xMin + c, r.yMax - c));
            }

            static void Dashes(Painter2D p, Vector2 a, Vector2 b)
            {
                float len = Vector2.Distance(a, b);
                var d = (b - a) / Mathf.Max(1f, len);
                const float dash = 7f, gap = 5f;
                for (float t = 14f; t + dash < len - 14f; t += dash + gap)
                {
                    p.BeginPath(); p.MoveTo(a + d * t); p.LineTo(a + d * (t + dash)); p.Stroke();
                }
            }

            static void Rivet(Painter2D p, Vector2 c)
            {
                p.fillColor = new Color(0.08f, 0.05f, 0.02f, 0.7f);
                p.BeginPath(); p.Arc(c + new Vector2(0.8f, 1.2f), 5.2f, 0f, 360f); p.Fill();
                p.fillColor = new Color(0.66f, 0.5f, 0.22f);
                p.BeginPath(); p.Arc(c, 4.6f, 0f, 360f); p.Fill();
                p.fillColor = new Color(0.86f, 0.7f, 0.36f);
                p.BeginPath(); p.Arc(c + new Vector2(-0.6f, -0.6f), 3.2f, 0f, 360f); p.Fill();
                p.fillColor = new Color(1f, 0.94f, 0.75f, 0.9f);
                p.BeginPath(); p.Arc(c + new Vector2(-1.3f, -1.4f), 1.2f, 0f, 360f); p.Fill();
            }
        }

        // ---------------- Textures ----------------

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
            }
        }

        // Value noise on a lattice that wraps every period cells, so the texture tiles.
        static float Noise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int ax = ((x0 % period) + period) % period, ay = ((y0 % period) + period) % period;
            int bx = (ax + 1) % period, by = (ay + 1) % period;
            float a = Mathf.Lerp(Hash(ax, ay, seed), Hash(bx, ay, seed), fx);
            float b = Mathf.Lerp(Hash(ax, by, seed), Hash(bx, by, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += Noise(u * period, v * period, period, seed + o * 31) * amp;
                norm += amp; amp *= 0.5f; period *= 2;
            }
            return sum / norm;
        }

        static Texture2D New(int w, int h, string name, bool tile)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
        }

        static Texture2D MakeLeather(int n)
        {
            var t = New(n, n, "Front end leather", true);
            var px = new Color32[n * n];
            var baseCol = new Color(0.25f, 0.15f, 0.09f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float mottle = Fbm(u, v, 3, 3, 11);
                    float pebble = Mathf.Abs(Fbm(u, v, 24, 2, 23) - 0.5f) * 2f; // ridges between pebbles
                    float crease = Mathf.Abs(Fbm(u, v, 5, 3, 41) - 0.5f);
                    float k = 0.78f + mottle * 0.38f - (1f - pebble) * 0.16f - (crease < 0.03f ? 0.12f : 0f);
                    px[y * n + x] = (Color32)new Color(baseCol.r * k, baseCol.g * k, baseCol.b * k, 1f);
                }
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }

        static Texture2D MakeWood(int n)
        {
            var t = New(n, n, "Front end planks", true);
            var px = new Color32[n * n];
            const int planks = 4;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    int plank = y * planks / n;
                    float inPlank = (y * planks % n) / (float)n;
                    float tone = 0.85f + Hash(plank, 0, 7) * 0.3f;
                    float warp = Fbm(u, v, 2, 3, 5 + plank) * 6f;
                    float grain = Mathf.Sin((v * planks * 18f + warp) * 6.283f) * 0.5f + 0.5f;
                    float fine = Fbm(u, v, 32, 2, 9);
                    float k = tone * (0.82f + grain * 0.12f + fine * 0.1f);
                    if (inPlank < 0.03f || inPlank > 0.97f) k *= 0.45f;
                    px[y * n + x] = (Color32)new Color(0.29f * k, 0.18f * k, 0.105f * k, 1f);
                }
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }

        static Texture2D MakePaper(int n)
        {
            var t = New(n, n, "Front end paper", false);
            var px = new Color32[n * n];
            var cream = new Color(0.9f, 0.84f, 0.7f);
            var burnt = new Color(0.6f, 0.46f, 0.3f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float blot = Fbm(u, v, 5, 4, 61);
                    float fibre = Fbm(u * 0.3f, v, 64, 1, 77);
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    float burn = Mathf.Clamp01(1f - (edge - blot * 0.035f) / 0.07f);
                    var c = cream * (0.93f + blot * 0.12f + fibre * 0.04f);
                    c = Color.Lerp(c, burnt, burn * burn * 0.85f);
                    c.a = 1f;
                    px[y * n + x] = (Color32)c;
                }
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }

        static Texture2D MakeVignette(int n)
        {
            var t = New(n, n, "Front end vignette", false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)(n - 1) * 2f - 1f, v = y / (float)(n - 1) * 2f - 1f;
                    float d = Mathf.Sqrt(u * u * 0.8f + v * v);
                    float a = Mathf.Clamp01((d - 0.55f) / 0.9f);
                    px[y * n + x] = new Color32(10, 5, 2, (byte)(a * a * 235f));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }

        // Dark at the left edge fading to clear: the shade behind the title column.
        static Texture2D MakeShade(int n)
        {
            var t = New(n, 4, "Front end side shade", false);
            var px = new Color32[n * 4];
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)(n - 1);
                float a = Mathf.Clamp01(1f - u);
                a = a * a * (3f - 2f * a);
                for (int y = 0; y < 4; y++) px[y * n + x] = new Color32(14, 8, 4, (byte)(a * 215f));
            }
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }
    }
}
