using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>A painted backdrop for a campaign scene: sky, ridges, one landmark, drifting flakes or sparks. Drawn in code.</summary>
    public sealed class ScenePlace : VisualElement
    {
        static readonly Dictionary<string, Texture2D> skies = new Dictionary<string, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { skies.Clear(); }

        readonly string id;
        readonly VisualElement land;
        float t;
        // Set at the start of each paint.
        Painter2D p;
        float w, h, u;
        Color top, low, far, mid, near, flake;
        int flakes; // 0 none, 1 snow, 2 sparks rising, 3 leaves, 4 dust

        public ScenePlace(string id)
        {
            this.id = string.IsNullOrEmpty(id) ? "camp" : id;
            name = "campaign-scene-place";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0;
            style.overflow = Overflow.Hidden;
            Palette();
            style.backgroundImage = Background.FromTexture2D(Sky(this.id, top, low));
            style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            land = new VisualElement { pickingMode = PickingMode.Ignore };
            land.style.position = Position.Absolute;
            land.style.left = land.style.top = land.style.right = 0;
            land.style.bottom = Length.Percent(22); // the ground stands on the text box
            land.generateVisualContent += Paint;
            Add(land);
        }

        public void Advance(float dt) { t += dt; land.MarkDirtyRepaint(); }

        static Color C(int hex, float a = 1f) { return new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, a); }

        void Palette()
        {
            switch (id)
            {
                case "harbour": Set(0x3B4C6B, 0xF2B56B, 0x8A6A78, 0x4E4457, 0x241C28, 0xFFE8B8, 0); break;
                case "peaks": Set(0x5E7D9E, 0xDCE9F0, 0xA9C0D2, 0x6F8DA6, 0xE6EEF3, 0xFFFFFF, 1); break;
                case "ice": Set(0x061826, 0x2F7C93, 0x1C4A5E, 0x123345, 0x071A26, 0xBFF2FF, 1); break;
                case "tree": Set(0x5B3A4E, 0xFFC864, 0xB5763C, 0x7C4A26, 0x3A2416, 0xFFC03A, 3); break;
                case "wall": Set(0x2A1F33, 0xB5533C, 0x5C3040, 0x3A2230, 0x1A1018, 0xE0482E, 3); break;
                case "spire": Set(0x0E0916, 0x8C2A1E, 0x35151F, 0x1E0D18, 0x0A060C, 0xFF8A3C, 2); break;
                case "table": Set(0x2A170C, 0x6E421E, 0x55331A, 0x3C2312, 0x1E1109, 0xFFCF7A, 2); break;
                case "waste": Set(0x7A4B3A, 0xF0A35C, 0xB8623A, 0x83402A, 0x3A1C14, 0xFFD9A0, 4); break;
                case "beacon": Set(0x14213D, 0x5B7C9C, 0x2E4560, 0x1C2F47, 0x0B1524, 0x8FD8FF, 1); break;
                default: Set(0x0D1230, 0x8C4A3C, 0x3A2A48, 0x241B34, 0x100C18, 0xFFB25A, 2); break; // camp
            }
        }

        void Set(int a, int b, int c, int d, int e, int f, int kind) { top = C(a); low = C(b); far = C(c); mid = C(d); near = C(e); flake = C(f); flakes = kind; }

        static Texture2D Sky(string id, Color top, Color low)
        {
            if (skies.TryGetValue(id, out var have) && have != null) return have;
            var tex = new Texture2D(1, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 128; y++)
            {
                float k = 1f - y / 127f;                  // 0 at the top of the picture
                tex.SetPixel(0, y, Color.Lerp(low, top, Mathf.Pow(1f - k, 1.4f) * 1f));
            }
            tex.Apply();
            return skies[id] = tex;
        }

        // ---------------- paint helpers: x 0..1 across, y 0..1 up from the bottom ----------------

        Vector2 V(float x, float y, float drift = 0f) { return new Vector2(w * 0.5f + (x - 0.5f) * u * 1.6f + Mathf.Sin(t * 0.11f) * drift * u, h - y * h); }

        static float Noise(float x, int seed)
        {
            return Mathf.Sin(x * 3.1f + seed * 1.7f) * 0.5f + Mathf.Sin(x * 7.3f + seed * 4.1f) * 0.28f + Mathf.Sin(x * 17.9f + seed * 2.3f) * 0.12f;
        }

        void Ridge(Color c, float baseY, float rise, int seed, float drift, bool sharp = false)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(-4f, h + 4f));
            const int n = 48;
            for (int i = 0; i <= n; i++)
            {
                float x = i / (float)n;
                float v = Noise(x * 2.4f, seed);
                if (sharp) v = (Mathf.PingPong(x * 9f + seed * 0.37f, 1f) - 0.5f) * 1.3f + v * 0.5f;
                p.LineTo(new Vector2(x * (w + 8f) - 4f, h - (baseY + rise * v + Mathf.Sin(t * 0.11f) * drift * 0.05f) * h));
            }
            p.LineTo(new Vector2(w + 4f, h + 4f));
            p.ClosePath();
            p.Fill();
        }

        void Poly(Color c, params Vector2[] pts)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
            p.ClosePath();
            p.Fill();
        }

        void Box(Color c, float x0, float y0, float x1, float y1, float d) { Poly(c, V(x0, y0, d), V(x1, y0, d), V(x1, y1, d), V(x0, y1, d)); }

        void Disc(Color c, Vector2 at, float r) { p.fillColor = c; p.BeginPath(); p.Arc(at, r, 0f, 360f); p.ClosePath(); p.Fill(); }

        void Glow(Color c, Vector2 at, float r, float strength)
        {
            for (int i = 14; i >= 1; i--) { c.a = strength * 0.062f; Disc(c, at, r * i / 14f); }
        }

        void Line(Color c, Vector2 a, Vector2 b, float width) { p.strokeColor = c; p.lineWidth = width; p.lineCap = LineCap.Round; p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke(); }

        static float Hash(int i) { float s = Mathf.Sin(i * 127.1f + 311.7f) * 43758.547f; return s - Mathf.Floor(s); }

        // ---------------- the places ----------------

        void Paint(MeshGenerationContext ctx)
        {
            var r = land.contentRect;
            if (float.IsNaN(r.width) || r.width < 8f || r.height < 8f) return;
            p = ctx.painter2D; w = r.width; h = r.height; u = Mathf.Max(h, w * 0.62f);
            switch (id)
            {
                case "harbour": Harbour(); break;
                case "peaks": Peaks(); break;
                case "ice": Ice(); break;
                case "tree": Tree(); break;
                case "wall": Wall(); break;
                case "spire": Spire(); break;
                case "table": Table(); break;
                case "waste": Waste(); break;
                case "beacon": Beacon(); break;
                default: Camp(); break;
            }
            Flakes();
            p = null;
        }

        void Stars()
        {
            for (int i = 0; i < 60; i++)
            {
                float tw = 0.35f + 0.45f * Mathf.Abs(Mathf.Sin(t * (0.5f + Hash(i + 90)) + i));
                Disc(new Color(1f, 0.96f, 0.85f, tw), new Vector2(Hash(i) * w, Hash(i + 40) * h * 0.5f), 0.8f + Hash(i + 7) * 1.4f);
            }
        }

        void Harbour()
        {
            var sun = V(0.62f, 0.5f);
            Glow(C(0xFFE0A0), sun, u * 0.28f, 0.9f);
            Disc(C(0xFFF0C8), sun, u * 0.05f);
            Ridge(far, 0.44f, 0.05f, 3, 0.2f);
            // Water, with the sun broken on it.
            Poly(C(0x5F5A72), new Vector2(0, h * 0.58f), new Vector2(w, h * 0.58f), new Vector2(w, h), new Vector2(0, h));
            for (int i = 0; i < 26; i++)
            {
                float y = 0.40f - i * 0.012f, half = 0.012f + i * 0.0035f + 0.008f * Mathf.Sin(t * 1.6f + i * 1.3f);
                var a = V(0.62f - half + 0.01f * Mathf.Sin(t + i), y); var b = V(0.62f + half, y);
                Line(C(0xFFD890, 0.55f - i * 0.015f), a, b, 2.2f);
            }
            // Lighthouse on its point.
            Poly(mid, V(-0.2f, 0.3f), V(0.3f, 0.36f), V(0.36f, 0.42f), V(0.22f, 0.5f), V(-0.2f, 0.52f));
            Poly(C(0xD8C8B4), V(0.205f, 0.48f), V(0.245f, 0.48f), V(0.237f, 0.74f), V(0.213f, 0.74f));
            Box(C(0x8C3A2C), 0.209f, 0.56f, 0.241f, 0.61f, 0f); Box(C(0x8C3A2C), 0.211f, 0.66f, 0.239f, 0.7f, 0f);
            Box(C(0xFFE9A8), 0.214f, 0.74f, 0.236f, 0.775f, 0f);
            Poly(near, V(0.208f, 0.775f), V(0.242f, 0.775f), V(0.225f, 0.81f));
            Glow(C(0xFFE9A8), V(0.225f, 0.757f), u * 0.09f, 0.6f + 0.4f * Mathf.Sin(t * 1.4f));
            Ship(0.47f, 0.335f, 0.9f, 0.4f); Ship(0.79f, 0.29f, 1.25f, 0.8f);
            // The quay and its crates.
            Poly(near, new Vector2(0, h * 0.86f), new Vector2(w, h * 0.83f), new Vector2(w, h), new Vector2(0, h));
            for (int i = 0; i < 12; i++) { float x = -0.1f + i * 0.11f; Box(near, x, 0.1f, x + 0.012f, 0.215f, 1.2f); }
            Box(C(0x3A2A22), 0.5f, 0.15f, 0.57f, 0.24f, 1.2f); Box(C(0x48342A), 0.575f, 0.15f, 0.63f, 0.22f, 1.2f); Box(C(0x48342A), 0.515f, 0.24f, 0.565f, 0.3f, 1.2f);
        }

        void Ship(float x, float y, float k, float d)
        {
            y += 0.004f * Mathf.Sin(t * 0.9f + x * 9f);
            var hull = C(0x2A2030);
            Poly(hull, V(x - 0.075f * k, y + 0.035f * k, d), V(x + 0.08f * k, y + 0.045f * k, d), V(x + 0.055f * k, y - 0.01f, d), V(x - 0.055f * k, y - 0.01f, d));
            for (int m = -1; m <= 1; m++)
            {
                float mx = x + m * 0.035f * k;
                Line(hull, V(mx, y + 0.03f * k, d), V(mx, y + 0.22f * k, d), 2.4f * k);
                Poly(C(0xE3D2B4, 0.92f), V(mx - 0.016f * k, y + 0.2f * k, d), V(mx + 0.016f * k, y + 0.2f * k, d), V(mx + 0.024f * k, y + 0.07f * k, d), V(mx - 0.02f * k, y + 0.07f * k, d));
            }
        }

        void Camp()
        {
            Stars();
            Disc(C(0xF4EBD0, 0.95f), V(0.8f, 0.82f), u * 0.035f);
            Ridge(far, 0.36f, 0.09f, 5, 0.2f); Ridge(mid, 0.27f, 0.06f, 11, 0.5f);
            var fire = V(0.5f, 0.2f, 1f);
            float f = 0.8f + 0.2f * Mathf.Sin(t * 9f) * Mathf.Sin(t * 5.3f);
            Glow(C(0xFF9A3C), fire, u * 0.36f, 0.7f * f);
            Tent(0.2f, 0.17f, 1.1f); Tent(0.76f, 0.18f, 1.25f); Tent(0.36f, 0.22f, 0.7f);
            Wagon(0.62f, 0.215f, 0.8f);
            Ridge(near, 0.13f, 0.02f, 8, 1f);
            for (int i = 0; i < 5; i++)
            {
                float x = 0.5f + (i - 2) * 0.011f, tall = (0.05f + 0.035f * Mathf.Abs(Mathf.Sin(t * (6f + i) + i * 2f))) * (1f - Mathf.Abs(i - 2) * 0.25f);
                Poly(i % 2 == 0 ? C(0xFFB040) : C(0xFF7A28), V(x - 0.01f, 0.155f, 1f), V(x + 0.01f, 0.155f, 1f), V(x + 0.003f * Mathf.Sin(t * 7f + i), 0.155f + tall, 1f));
            }
            Line(C(0x3A2416), V(0.47f, 0.15f, 1f), V(0.53f, 0.165f, 1f), 7f); Line(C(0x3A2416), V(0.47f, 0.165f, 1f), V(0.53f, 0.15f, 1f), 7f);
        }

        void Tent(float x, float y, float k)
        {
            Poly(C(0x8A6A4C), V(x - 0.09f * k, y, 0.8f), V(x + 0.09f * k, y, 0.8f), V(x, y + 0.2f * k, 0.8f));
            Poly(C(0x5E4432), V(x + 0.02f * k, y, 0.8f), V(x + 0.09f * k, y, 0.8f), V(x, y + 0.2f * k, 0.8f));
            Poly(C(0xFFB860, 0.85f), V(x - 0.022f * k, y, 0.8f), V(x + 0.016f * k, y, 0.8f), V(x, y + 0.12f * k, 0.8f));
        }

        void Wagon(float x, float y, float k)
        {
            var dark = C(0x2C1C18);
            p.fillColor = C(0xB79C78); p.BeginPath(); p.MoveTo(V(x - 0.06f * k, y + 0.05f * k, 0.8f));
            p.BezierCurveTo(V(x - 0.07f * k, y + 0.19f * k, 0.8f), V(x + 0.07f * k, y + 0.19f * k, 0.8f), V(x + 0.06f * k, y + 0.05f * k, 0.8f)); p.ClosePath(); p.Fill();
            Box(dark, x - 0.065f * k, y + 0.025f * k, x + 0.065f * k, y + 0.055f * k, 0.8f);
            for (int i = -1; i <= 1; i += 2)
            {
                var c = V(x + i * 0.042f * k, y + 0.012f * k, 0.8f);
                p.strokeColor = dark; p.lineWidth = 3.5f; p.BeginPath(); p.Arc(c, u * 0.028f * k, 0f, 360f); p.Stroke();
                for (int s = 0; s < 4; s++) { var dir = new Vector2(Mathf.Cos(s * 0.785f), Mathf.Sin(s * 0.785f)) * u * 0.027f * k; Line(dark, c - dir, c + dir, 1.8f); }
            }
        }

        void Peak(Color rock, Color snow, float x, float y, float half, float tall, float d)
        {
            var a = V(x - half, y, d); var b = V(x + half, y, d); var top = V(x, y + tall, d);
            Poly(rock, a, b, top);
            Poly(Color.Lerp(rock, Color.black, 0.18f), V(x + half * 0.12f, y, d), b, top);
            Poly(snow, top, Vector2.Lerp(top, a, 0.42f), Vector2.Lerp(top, V(x - half * 0.3f, y, d), 0.3f), Vector2.Lerp(top, V(x, y, d), 0.42f), Vector2.Lerp(top, V(x + half * 0.35f, y, d), 0.28f), Vector2.Lerp(top, b, 0.38f));
        }

        void Peaks()
        {
            Ridge(far, 0.46f, 0.1f, 4, 0.1f, true);
            Peak(C(0x7A95AC), C(0xF4F9FC), 0.2f, 0.28f, 0.3f, 0.5f, 0.3f); Peak(C(0x6A869E), C(0xFFFFFF), 0.82f, 0.26f, 0.34f, 0.58f, 0.3f); Peak(C(0x8AA4B8), C(0xF4F9FC), 0.52f, 0.28f, 0.24f, 0.36f, 0.4f);
            Ridge(C(0xC8D8E2), 0.28f, 0.04f, 9, 0.7f); Wagon(0.5f, 0.22f, 1.1f);
            Ridge(near, 0.2f, 0.035f, 2, 1.2f);
        }

        void Ice()
        {
            var glow = V(0.5f, 0.5f);
            Glow(C(0x8FEBFF), glow, u * 0.5f, 0.55f + 0.1f * Mathf.Sin(t * 0.8f));
            // Rows of sleepers, small at the back.
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 9 - row * 2; i++)
                {
                    float k = 0.55f + row * 0.28f, x = 0.5f + (i - (8 - row * 2) * 0.5f) * 0.095f * k * 1.15f, y = 0.36f - row * 0.075f;
                    Sleeper(x, y, k, 0.3f + row * 0.3f, row);
                }
            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? 0.08f + i * 0.1f : 0.82f + (i - 2) * 0.1f, pulse = 0.55f + 0.45f * Mathf.Sin(t * 1.5f + i);
                Line(C(0x9FF0FF, 0.25f * pulse), V(x, 0.05f, 0.6f), V(x, 0.95f, 0.6f), 16f); Line(C(0xCFFAFF, 0.5f + 0.4f * pulse), V(x, 0.05f, 0.6f), V(x, 0.95f, 0.6f), 4f);
            }
            // The cave's mouth, and icicles.
            p.fillColor = near; p.BeginPath(); p.MoveTo(new Vector2(0, 0)); p.LineTo(new Vector2(w, 0)); p.LineTo(new Vector2(w, h)); p.LineTo(V(0.98f, 0f, 1f));
            p.BezierCurveTo(V(1.08f, 1.05f, 1f), V(-0.08f, 1.05f, 1f), V(0.02f, 0f, 1f)); p.LineTo(new Vector2(0, h)); p.ClosePath(); p.Fill();
            for (int i = 0; i < 15; i++) { float x = 0.14f + i * 0.052f, tall = 0.05f + 0.11f * Hash(i + 3), y = 0.8f - Mathf.Pow(Mathf.Abs(x - 0.5f) * 2f, 2f) * 0.25f; Poly(C(0x2B6478), V(x - 0.012f, y + 0.07f, 1f), V(x + 0.012f, y + 0.07f, 1f), V(x, y - tall, 1f)); }
            Ridge(C(0x0D2B3A), 0.12f, 0.02f, 6, 1f);
        }

        void Sleeper(float x, float y, float k, float d, int row)
        {
            var c = Color.Lerp(C(0x3E8CA4), C(0x15465A), row * 0.45f);
            Poly(C(0xBFF2FF, 0.16f), V(x - 0.032f * k, y - 0.01f, d), V(x + 0.032f * k, y - 0.01f, d), V(x + 0.028f * k, y + 0.25f * k, d), V(x, y + 0.28f * k, d), V(x - 0.028f * k, y + 0.25f * k, d));
            Poly(c, V(x - 0.02f * k, y, d), V(x + 0.02f * k, y, d), V(x + 0.024f * k, y + 0.15f * k, d), V(x - 0.024f * k, y + 0.15f * k, d));
            Disc(c, V(x, y + 0.18f * k, d), u * 0.02f * k);
        }

        void Tree()
        {
            Glow(C(0xFFE6A0), V(0.5f, 0.6f), u * 0.5f, 0.7f);
            Ridge(far, 0.34f, 0.05f, 7, 0.2f);
            var bark = C(0x4A2C1A);
            p.fillColor = bark; p.BeginPath(); p.MoveTo(V(0.3f, 0.16f, 0.5f));
            p.BezierCurveTo(V(0.42f, 0.22f, 0.5f), V(0.445f, 0.4f, 0.5f), V(0.43f, 0.72f, 0.5f)); p.LineTo(V(0.57f, 0.72f, 0.5f));
            p.BezierCurveTo(V(0.555f, 0.4f, 0.5f), V(0.58f, 0.22f, 0.5f), V(0.7f, 0.16f, 0.5f)); p.ClosePath(); p.Fill();
            for (int i = 0; i < 6; i++) { float s = i - 2.5f; Line(bark, V(0.5f + s * 0.02f, 0.6f, 0.5f), V(0.5f + s * 0.13f, 0.78f + 0.03f * (i % 2), 0.5f), 22f - Mathf.Abs(s) * 4f); }
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < 17; i++)
                {
                    float a = i / 17f * 6.283f + ring * 0.4f, rx = 0.46f - ring * 0.13f, ry = 0.17f - ring * 0.045f;
                    var at = V(0.5f + Mathf.Cos(a) * rx, 0.84f + Mathf.Sin(a) * ry + 0.004f * Mathf.Sin(t + i), 0.5f);
                    Disc(Color.Lerp(C(0xC87A24), C(0xFFCE58), ring * 0.4f + 0.2f * Hash(i + ring * 20)), at, u * (0.075f + 0.025f * Hash(i * 3 + ring)));
                }
            // The broken blue seal under the roots.
            Glow(C(0x7FD8FF), V(0.5f, 0.2f, 0.5f), u * 0.12f, 0.8f + 0.2f * Mathf.Sin(t * 1.3f));
            Poly(C(0x0E2A3C), V(0.465f, 0.13f, 0.5f), V(0.535f, 0.13f, 0.5f), V(0.53f, 0.26f, 0.5f), V(0.5f, 0.3f, 0.5f), V(0.47f, 0.26f, 0.5f));
            Ridge(near, 0.15f, 0.025f, 12, 1f);
        }

        void Wall()
        {
            Ridge(far, 0.36f, 0.05f, 2, 0.2f);
            for (int i = 0; i < 9; i++) { float x = -0.05f + i * 0.135f; Line(C(0x2A1620), V(x, 0.2f, 0.3f), V(x, 0.62f, 0.3f), 9f); Disc(C(0x9A2E22), V(x, 0.66f, 0.3f), u * 0.085f); Disc(C(0xB84430), V(x + 0.03f, 0.7f, 0.3f), u * 0.055f); }
            var stone = C(0x57474C); var shade = C(0x43363C);
            Poly(stone, V(-0.3f, 0.16f, 0.6f), V(0.28f, 0.16f, 0.6f), V(0.3f, 0.34f, 0.6f), V(0.24f, 0.4f, 0.6f), V(0.22f, 0.5f, 0.6f), V(0.1f, 0.48f, 0.6f), V(0.06f, 0.54f, 0.6f), V(-0.3f, 0.54f, 0.6f));
            Poly(stone, V(0.72f, 0.16f, 0.6f), V(1.3f, 0.16f, 0.6f), V(1.3f, 0.54f, 0.6f), V(0.86f, 0.54f, 0.6f), V(0.82f, 0.44f, 0.6f), V(0.76f, 0.42f, 0.6f));
            for (int i = 0; i < 26; i++) { float x = i < 13 ? -0.1f + (i % 13) * 0.026f : 0.8f + (i % 13) * 0.026f, y = 0.18f + (i % 5) * 0.05f; Box(shade, x, y, x + 0.02f, y + 0.02f, 0.6f); }
            // The gate, and the covens' knot glowing on it.
            Box(C(0x2E1C16), 0.37f, 0.15f, 0.63f, 0.62f, 0.6f);
            for (int i = 1; i < 6; i++) Line(C(0x1C100C), V(0.37f + i * 0.0433f, 0.15f, 0.6f), V(0.37f + i * 0.0433f, 0.62f, 0.6f), 3f);
            Box(C(0x6A5658), 0.345f, 0.15f, 0.375f, 0.68f, 0.6f); Box(C(0x6A5658), 0.625f, 0.15f, 0.655f, 0.68f, 0.6f); Box(C(0x6A5658), 0.33f, 0.62f, 0.67f, 0.68f, 0.6f);
            Knot(V(0.5f, 0.42f, 0.6f), u * 0.055f, 0.7f + 0.3f * Mathf.Sin(t * 1.7f));
            for (int i = 0; i < 9; i++) Disc(shade, V(0.27f + Hash(i) * 0.1f + (i > 4 ? 0.4f : 0f), 0.16f + Hash(i + 9) * 0.03f, 0.8f), u * (0.012f + 0.014f * Hash(i + 4)));
            Ridge(near, 0.16f, 0.02f, 13, 1f);
        }

        // Three loops tied through one another: the mark of the three covens.
        void Knot(Vector2 c, float r, float glow)
        {
            Glow(C(0xB46CFF), c, r * 2.4f, glow);
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 2.094f - 1.571f;
                    p.strokeColor = pass == 0 ? C(0x1A0E22) : C(0xD9A8FF, 0.6f + 0.4f * glow); p.lineWidth = pass == 0 ? r * 0.3f : r * 0.13f;
                    p.BeginPath(); p.Arc(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.55f, r * 0.62f, 0f, 360f); p.Stroke();
                }
        }

        void Spire()
        {
            Glow(C(0xFF5A28), V(0.72f, 0.26f, 0.2f), u * 0.4f, 0.8f + 0.2f * Mathf.Sin(t * 1.1f));
            for (int i = 0; i < 7; i++) Disc(C(0x1A0D16, 0.55f), V(0.72f + 0.05f * i * Mathf.Sin(i * 1.9f) * 0.4f + 0.01f * Mathf.Sin(t * 0.3f + i), 0.42f + i * 0.085f, 0.2f), u * (0.04f + i * 0.018f));
            Poly(far, V(0.5f, 0.2f, 0.2f), V(0.64f, 0.4f, 0.2f), V(0.8f, 0.4f, 0.2f), V(0.98f, 0.2f, 0.2f));
            Ridge(far, 0.26f, 0.06f, 10, 0.2f, true);
            // The finished city round the tower.
            for (int i = 0; i < 16; i++)
            {
                float x = 0.14f + i * 0.047f, tall = 0.08f + 0.13f * Hash(i + 5);
                Box(mid, x, 0.2f, x + 0.034f, 0.2f + tall, 0.4f); Poly(mid, V(x - 0.005f, 0.2f + tall, 0.4f), V(x + 0.039f, 0.2f + tall, 0.4f), V(x + 0.017f, 0.25f + tall, 0.4f));
                if (Hash(i + 60) > 0.35f) Box(C(0xA8F0C0, 0.55f + 0.35f * Mathf.Sin(t * 0.7f + i)), x + 0.013f, 0.2f + tall * 0.5f, x + 0.021f, 0.22f + tall * 0.5f, 0.4f);
            }
            var iron = C(0x0C0710);
            Poly(iron, V(0.31f, 0.18f, 0.5f), V(0.45f, 0.18f, 0.5f), V(0.41f, 0.78f, 0.5f), V(0.38f, 0.97f, 0.5f), V(0.35f, 0.78f, 0.5f));
            for (int i = 0; i < 4; i++) { float y = 0.4f + i * 0.12f; Poly(iron, V(0.34f + i * 0.006f, y, 0.5f), V(0.27f + i * 0.014f, y + 0.09f, 0.5f), V(0.345f + i * 0.005f, y + 0.04f, 0.5f)); Poly(iron, V(0.42f - i * 0.006f, y, 0.5f), V(0.49f - i * 0.014f, y + 0.09f, 0.5f), V(0.415f - i * 0.005f, y + 0.04f, 0.5f)); }
            for (int i = 0; i < 7; i++) Box(C(0xA8F0C0, 0.6f + 0.4f * Mathf.Sin(t * 1.2f + i * 1.8f)), 0.375f, 0.3f + i * 0.068f, 0.385f, 0.325f + i * 0.068f, 0.5f);
            Glow(C(0xA8F0C0), V(0.38f, 0.8f, 0.5f), u * 0.1f, 0.7f + 0.3f * Mathf.Sin(t * 1.2f));
            Ridge(near, 0.19f, 0.03f, 14, 1f, true);
        }

        void Table()
        {
            // Inside the great tent: canvas falling from the ridge pole, four banners, lamps, the table and its map.
            for (int i = -6; i <= 6; i++) Poly(i % 2 == 0 ? C(0x5A361A) : C(0x4A2B15), V(0.5f + i * 0.02f, 1.05f, 0.2f), V(0.5f + (i + 1) * 0.02f, 1.05f, 0.2f), V(0.5f + (i + 1) * 0.16f, 0.2f, 0.2f), V(0.5f + i * 0.16f, 0.2f, 0.2f));
            string[] f = { "compact", "saints", "kin", "dominion" };
            for (int i = 0; i < 4; i++)
            {
                float x = 0.2f + i * 0.17f + (i > 1 ? 0.06f : 0f), sway = 0.005f * Mathf.Sin(t * 0.8f + i); var c = AgeOfVillages.View.FactionArt.Of(f[i]);
                Poly(c.Primary, V(x, 0.8f, 0.4f), V(x + 0.08f, 0.8f, 0.4f), V(x + 0.08f + sway, 0.42f, 0.4f), V(x + 0.04f + sway, 0.47f, 0.4f), V(x + sway, 0.42f, 0.4f));
                Disc(c.Secondary, V(x + 0.04f, 0.65f, 0.4f), u * 0.022f); Line(C(0x2A180C), V(x - 0.01f, 0.805f, 0.4f), V(x + 0.09f, 0.805f, 0.4f), 5f);
            }
            for (int i = 0; i < 3; i++)
            {
                var at = V(0.26f + i * 0.24f + 0.004f * Mathf.Sin(t * 0.9f + i), 0.74f - (i == 1 ? 0.04f : 0f), 0.6f);
                Line(C(0x1E1109), new Vector2(at.x, 0f), at, 2.5f); Glow(C(0xFFC870), at, u * 0.16f, 0.75f + 0.15f * Mathf.Sin(t * 6f + i * 2f)); Disc(C(0xFFE9B0), at, u * 0.012f);
            }
            Poly(C(0x6B4020), V(0.12f, 0.3f, 1f), V(0.88f, 0.3f, 1f), V(1.02f, 0.14f, 1f), V(-0.02f, 0.14f, 1f));
            Poly(C(0xD9BF8C), V(0.3f, 0.285f, 1f), V(0.7f, 0.285f, 1f), V(0.75f, 0.17f, 1f), V(0.25f, 0.17f, 1f));
            Poly(C(0xA8895A), V(0.38f, 0.26f, 1f), V(0.5f, 0.275f, 1f), V(0.6f, 0.245f, 1f), V(0.56f, 0.2f, 1f), V(0.42f, 0.195f, 1f));
            Line(C(0x7A2418), V(0.42f, 0.21f, 1f), V(0.49f, 0.245f, 1f), 3f); Line(C(0x7A2418), V(0.49f, 0.245f, 1f), V(0.565f, 0.225f, 1f), 3f);
            Poly(near, V(-0.02f, 0.14f, 1f), V(1.02f, 0.14f, 1f), V(1.02f, -0.05f, 1f), V(-0.02f, -0.05f, 1f));
        }

        void Waste()
        {
            Glow(C(0xFFE2B0), V(0.3f, 0.5f), u * 0.3f, 0.8f); Disc(C(0xFFF2D6), V(0.3f, 0.5f), u * 0.045f);
            Ridge(far, 0.36f, 0.03f, 6, 0.2f);
            Butte(0.16f, 0.3f, 0.12f, 0.3f, C(0xA4532F), 0.3f); Butte(0.84f, 0.28f, 0.16f, 0.4f, C(0x96482A), 0.4f); Butte(0.62f, 0.31f, 0.06f, 0.2f, C(0xB0603A), 0.25f);
            Ridge(mid, 0.26f, 0.03f, 15, 0.7f);
            // A flag left standing, torn.
            Line(C(0x2A140E), V(0.5f, 0.16f, 1f), V(0.515f, 0.6f, 1f), 7f);
            float s = 0.012f * Mathf.Sin(t * 2.2f);
            Poly(C(0x6E5A50), V(0.515f, 0.59f, 1f), V(0.6f, 0.575f + s, 1f), V(0.585f, 0.53f + s, 1f), V(0.625f, 0.5f - s, 1f), V(0.58f, 0.47f + s, 1f), V(0.59f, 0.44f, 1f), V(0.51f, 0.43f, 1f));
            Wagon(0.34f, 0.17f, 0.9f); Ridge(near, 0.15f, 0.025f, 1, 1.2f);
        }

        void Butte(float x, float y, float half, float tall, Color c, float d)
        {
            Poly(c, V(x - half, y - 0.05f, d), V(x + half, y - 0.05f, d), V(x + half * 0.72f, y + tall * 0.5f, d), V(x + half * 0.68f, y + tall, d), V(x - half * 0.6f, y + tall, d), V(x - half * 0.7f, y + tall * 0.45f, d));
            Poly(Color.Lerp(c, Color.black, 0.22f), V(x + half * 0.2f, y - 0.05f, d), V(x + half, y - 0.05f, d), V(x + half * 0.72f, y + tall * 0.5f, d), V(x + half * 0.68f, y + tall, d), V(x + half * 0.3f, y + tall, d));
            for (int i = 1; i < 4; i++) Line(Color.Lerp(c, Color.white, 0.14f), V(x - half * 0.64f, y + tall * i * 0.24f, d), V(x + half * 0.25f, y + tall * i * 0.24f, d), 3f);
        }

        void Beacon()
        {
            Stars(); Ridge(far, 0.4f, 0.03f, 9, 0.2f);
            Poly(C(0x24405A), new Vector2(0, h * 0.62f), new Vector2(w, h * 0.62f), new Vector2(w, h), new Vector2(0, h));
            for (int i = 0; i < 18; i++) { float x = Hash(i) * 1.1f, y = 0.36f - Hash(i + 20) * 0.2f; Line(C(0x9FD8F4, 0.18f + 0.14f * Mathf.Sin(t * 1.5f + i)), V(x, y), V(x + 0.05f, y), 2f); }
            var lamp = V(0.5f, 0.56f, 0.5f); float f = 0.8f + 0.2f * Mathf.Sin(t * 3.1f);
            Poly(C(0x8FD8FF, 0.13f * f), lamp, V(1.5f, 0.78f), V(1.5f, 0.4f)); Poly(C(0xBFEBFF, 0.12f * f), lamp, V(1.5f, 0.67f), V(1.5f, 0.5f));
            Poly(near, V(-0.4f, 0.2f, 0.5f), V(0.6f, 0.26f, 0.5f), V(0.62f, 0.12f, 0.5f), V(-0.4f, 0f, 0.5f));
            Poly(C(0x3A5068), V(0.455f, 0.25f, 0.5f), V(0.545f, 0.25f, 0.5f), V(0.525f, 0.5f, 0.5f), V(0.475f, 0.5f, 0.5f));
            Box(C(0x2A3C50), 0.46f, 0.5f, 0.54f, 0.52f, 0.5f); Box(C(0x2A3C50), 0.47f, 0.6f, 0.53f, 0.62f, 0.5f);
            Glow(C(0x9FE2FF), lamp, u * 0.15f, f); Poly(C(0xE6FAFF), V(0.485f, 0.52f, 0.5f), V(0.515f, 0.52f, 0.5f), V(0.5f + 0.003f * Mathf.Sin(t * 6f), 0.59f, 0.5f));
            Ridge(near, 0.12f, 0.03f, 4, 1.1f);
        }

        void Flakes()
        {
            if (flakes == 0) return;
            for (int i = 0; i < 54; i++)
            {
                float sp = 0.5f + Hash(i + 11), x = Hash(i), y = Hash(i + 31), size = 1.2f + 2.6f * Hash(i + 51); var c = flake; c.a = 0.35f + 0.5f * Hash(i + 71);
                switch (flakes)
                {
                    case 1: y = Mathf.Repeat(y + t * 0.045f * sp, 1f); x += 0.02f * Mathf.Sin(t * sp + i); break;
                    case 2: y = 1f - Mathf.Repeat(y + t * 0.05f * sp, 1f); x += 0.015f * Mathf.Sin(t * 1.4f * sp + i); size *= 0.7f; c.a *= y; break;
                    case 3: y = Mathf.Repeat(y + t * 0.03f * sp, 1f); x += 0.04f * Mathf.Sin(t * 0.7f * sp + i); size *= 1.3f; break;
                    default: x = Mathf.Repeat(x + t * 0.06f * sp, 1.1f); y = 0.55f + y * 0.45f; c.a *= 0.5f; break;
                }
                var at = new Vector2(x * w, y * h);
                if (flakes == 3) { float a = t * sp * 2f + i; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * size * 1.6f; var n = new Vector2(-d.y, d.x) * 0.45f; Poly(c, at + d, at + n, at - d, at - n); }
                else Disc(c, at, size);
            }
        }
    }
}
