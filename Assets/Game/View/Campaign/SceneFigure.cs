using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A speaker in a campaign scene, head and shoulders, painted in code: one look per character, and it blinks,
    /// sways, and moves its mouth while its line is typed. Faces right; Flip turns it to face left.
    /// </summary>
    public sealed class SceneFigure : VisualElement
    {
        public bool Flip, Lit, Talking;

        string look = "";
        float t, enter, light, mouth;
        Painter2D p;
        float s; Vector2 o;      // scale, and where (0,0) lies: the middle of the chest's lower edge
        float dim, lean;

        public SceneFigure() { pickingMode = PickingMode.Ignore; generateVisualContent += Paint; }

        /// <summary>A new character steps on.</summary>
        public void Enter(string look) { this.look = look ?? ""; enter = 0f; t = this.look.Length * 1.7f; MarkDirtyRepaint(); }

        public void Advance(float dt)
        {
            if (look.Length == 0) return;
            t += dt;
            enter = Mathf.Min(1f, enter + dt * 2.6f);
            light = Mathf.MoveTowards(light, Lit ? 1f : 0f, dt * 4f);
            float want = Talking ? 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 11f) * Mathf.Sin(t * 4.7f)) : 0f;
            mouth = Mathf.MoveTowards(mouth, want, dt * 9f);
            MarkDirtyRepaint();
        }

        static Color C(int hex) { return new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1f); }

        Color Shade(Color c) { float a = c.a; c = Color.Lerp(new Color(c.r * 0.34f, c.g * 0.32f, c.b * 0.4f), c, dim); c.a = a * Mathf.Clamp01(enter * 1.5f); return c; }

        // Figure space: x to the right (towards the other speaker), y up; the head's centre is near (0, 1.35).
        Vector2 V(float x, float y) { x += lean * y; return new Vector2(o.x + (Flip ? -x : x) * s, o.y - y * s); }

        void Poly(Color c, params float[] xy)
        {
            p.fillColor = Shade(c); p.BeginPath(); p.MoveTo(V(xy[0], xy[1]));
            for (int i = 2; i < xy.Length; i += 2) p.LineTo(V(xy[i], xy[i + 1]));
            p.ClosePath(); p.Fill();
        }

        // A closed smooth shape through the midpoints of the given corners.
        void Blob(Color c, params float[] xy)
        {
            int n = xy.Length / 2;
            p.fillColor = Shade(c); p.BeginPath();
            p.MoveTo(V((xy[0] + xy[(n - 1) * 2]) * 0.5f, (xy[1] + xy[(n - 1) * 2 + 1]) * 0.5f));
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                p.QuadraticCurveTo(V(xy[i * 2], xy[i * 2 + 1]), V((xy[i * 2] + xy[j * 2]) * 0.5f, (xy[i * 2 + 1] + xy[j * 2 + 1]) * 0.5f));
            }
            p.ClosePath(); p.Fill();
        }

        void Oval(Color c, float x, float y, float rx, float ry)
        {
            p.fillColor = Shade(c); p.BeginPath();
            for (int i = 0; i < 28; i++) { float a = i / 28f * 6.2832f; var v = V(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry); if (i == 0) p.MoveTo(v); else p.LineTo(v); }
            p.ClosePath(); p.Fill();
        }

        void Ring(Color c, float x, float y, float r, float width)
        {
            p.strokeColor = Shade(c); p.lineWidth = width * s; p.BeginPath();
            for (int i = 0; i < 24; i++) { float a = i / 24f * 6.2832f; var v = V(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r); if (i == 0) p.MoveTo(v); else p.LineTo(v); }
            p.ClosePath(); p.Stroke();
        }

        void Line(Color c, float width, params float[] xy)
        {
            p.strokeColor = Shade(c); p.lineWidth = width * s; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round; p.BeginPath(); p.MoveTo(V(xy[0], xy[1]));
            for (int i = 2; i < xy.Length; i += 2) p.LineTo(V(xy[i], xy[i + 1]));
            p.Stroke();
        }

        static Color Dark(Color c, float k = 0.25f) { return Color.Lerp(c, new Color(0.06f, 0.03f, 0.05f, c.a), k); }
        static Color Pale(Color c, float k = 0.2f) { return Color.Lerp(c, new Color(1f, 0.95f, 0.85f, c.a), k); }

        void Paint(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (look.Length == 0 || float.IsNaN(r.width) || r.width < 20f || r.height < 20f) return;
            p = ctx.painter2D;
            float ease = 1f - (1f - enter) * (1f - enter);
            s = Mathf.Min(r.width / 2.3f, r.height / 2.35f) * (0.97f + 0.03f * light);
            dim = 0.5f + 0.5f * light;
            lean = 0.012f * Mathf.Sin(t * 0.9f) + (Talking ? 0.014f * Mathf.Sin(t * 3.1f) : 0f);
            o = new Vector2(r.width * 0.5f + (Flip ? 1f : -1f) * (1f - ease) * r.width * 0.35f, r.height + 0.012f * s * Mathf.Sin(t * 1.3f));
            switch (look)
            {
                case "human_spectacles": Quill(); break;
                case "orc": Orc(); break;
                case "elf": Elf(); break;
                case "dustbound": Dustbound(); break;
                case "ancient_elf": AncientElf(); break;
                case "glacian": Glacian(); break;
                case "hag": Hag(0); break;
                case "hag_thin": Hag(1); break;
                case "hag_lantern": Wick(); break;
                case "leader_compact": Hollis(); break;
                case "leader_saints": Spar(); break;
                case "leader_kin": Tallow(); break;
                case "leader_dominion": Felk(); break;
                default: Body(C(0x5A4636), C(0x3A2C22), 0.8f); Head(C(0xD9A57E), 0.33f, 0.42f); Face(C(0x2A1C14)); break;
            }
            p = null;
        }

        // ---------------- shared parts ----------------

        void Body(Color cloth, Color shade, float half)
        {
            Blob(shade, -half * 1.1f, -0.1f, -half * 1.12f, 0.55f, -half * 0.72f, 0.82f, -0.2f, 0.95f, 0.24f, 0.95f, half * 0.8f, 0.8f, half * 1.16f, 0.5f, half * 1.12f, -0.1f);
            Blob(cloth, -half * 0.98f, -0.1f, -half * 0.98f, 0.52f, -half * 0.6f, 0.78f, -0.15f, 0.9f, 0.28f, 0.9f, half * 0.72f, 0.75f, half * 0.96f, 0.45f, half * 0.7f, -0.1f);
        }

        void Neck(Color skin, float half = 0.15f) { Poly(Dark(skin, 0.3f), -half, 0.78f, half * 1.15f, 0.78f, half, 1.12f, -half * 0.9f, 1.12f); }

        // The head turned a little to the right: skull, jaw, and the shadowed far cheek.
        void Head(Color skin, float rx, float ry, float jaw = 1f)
        {
            Blob(Dark(skin, 0.28f), -rx, 1.5f, -rx * 0.94f, 1.35f - ry * 0.5f, -rx * 0.5f * jaw, 1.35f - ry, rx * 0.45f * jaw, 1.35f - ry * 1.08f, rx * 1.02f, 1.35f - ry * 0.5f, rx * 1.06f, 1.5f, rx * 0.7f, 1.35f + ry, -rx * 0.6f, 1.35f + ry);
            Blob(skin, -rx * 0.74f, 1.48f, -rx * 0.68f, 1.35f - ry * 0.46f, -rx * 0.2f * jaw, 1.35f - ry * 0.95f, rx * 0.5f * jaw, 1.35f - ry * 1.02f, rx * 1.0f, 1.35f - ry * 0.45f, rx * 1.03f, 1.5f, rx * 0.66f, 1.35f + ry * 0.95f, -rx * 0.4f, 1.35f + ry * 0.95f);
        }

        bool Blink { get { return Mathf.Repeat(t, 3.7f) < 0.13f; } }

        void Eyes(Color iris, float y, float gap, float size, bool glow = false)
        {
            for (int i = 0; i < 2; i++)
            {
                float x = 0.1f + (i == 0 ? -gap : gap * 0.85f);
                if (Blink && !glow) { Line(C(0x2A1A16), 0.018f, x - size, y, x + size, y); continue; }
                if (glow) { var g = iris; for (int k = 3; k >= 1; k--) { g.a = 0.16f; Oval(g, x, y, size * (1f + k * 0.7f), size * (1f + k * 0.7f)); } Oval(iris, x, y, size, size * 0.85f); Oval(Pale(iris, 0.7f), x + size * 0.1f, y, size * 0.45f, size * 0.4f); continue; }
                Oval(C(0xF2E8DA), x, y, size, size * 0.66f);
                Oval(iris, x + size * 0.22f, y, size * 0.52f, size * 0.6f);
                Oval(C(0x120A0A), x + size * 0.26f, y, size * 0.26f, size * 0.32f);
                Line(C(0x2A1A16), 0.02f, x - size * 1.05f, y + size * 0.35f, x, y + size * 0.78f, x + size * 1.05f, y + size * 0.3f);
            }
        }

        void Brows(Color c, float y, float gap, float tilt, float width = 0.035f)
        {
            tilt = -tilt; // above zero lifts the inner ends (kind, worried), below zero draws them down (stern)
            float lift = Talking ? 0.012f * Mathf.Sin(t * 2.6f) : 0f;
            Line(c, width, 0.1f - gap - 0.085f, y + tilt + lift, 0.1f - gap + 0.075f, y - tilt + lift);
            Line(c, width, 0.1f + gap * 0.85f - 0.07f, y - tilt + lift, 0.1f + gap * 0.85f + 0.085f, y + tilt + lift);
        }

        void Nose(Color skin, float len = 0.15f, float bump = 0.05f) { Blob(Dark(skin, 0.2f), 0.11f, 1.4f, 0.1f, 1.4f - len, 0.2f + bump, 1.39f - len, 0.2f + bump * 0.6f, 1.42f - len * 0.55f, 0.15f, 1.43f); }

        void Mouth(float y, float half, Color lip)
        {
            float open = mouth * 0.055f;
            if (open > 0.008f) { Oval(C(0x3A1214), 0.11f, y - open * 0.4f, half * 0.82f, open); Line(lip, 0.016f, 0.11f - half, y + open * 0.35f, 0.11f, y + open * 0.75f, 0.11f + half, y + open * 0.35f); }
            else Line(lip, 0.02f, 0.11f - half, y + 0.006f, 0.11f, y - 0.006f, 0.11f + half, y + 0.01f);
        }

        void Face(Color iris) { Eyes(iris, 1.42f, 0.14f, 0.05f); Mouth(1.12f, 0.09f, C(0x7A4038)); }

        void Brim(Color c, float y, float half, float thick, float curl = 0.05f)
        {
            Blob(Dark(c, 0.35f), -half, y + curl, -half * 0.5f, y - thick, half * 0.6f, y - thick * 1.2f, half * 1.08f, y + curl * 0.8f, half * 0.6f, y + thick * 0.8f, -half * 0.5f, y + thick);
            Blob(c, -half * 0.97f, y + curl * 1.3f, -half * 0.5f, y - thick * 0.45f, half * 0.6f, y - thick * 0.6f, half * 1.04f, y + curl * 1.1f, half * 0.6f, y + thick, -half * 0.5f, y + thick * 1.2f);
        }

        // ---------------- the cast ----------------

        void Quill()
        {
            var skin = C(0xE2B08C);
            Body(C(0x6B4F3A), C(0x46331F), 0.72f); Neck(skin);
            Poly(C(0xE9DEC6), -0.12f, 0.86f, 0.3f, 0.86f, 0.12f, 0.35f); Poly(C(0x7A2418), 0.02f, 0.84f, 0.2f, 0.84f, 0.15f, 0.74f, 0.2f, 0.42f, 0.11f, 0.34f, 0.04f, 0.42f, 0.08f, 0.74f);
            Line(C(0xC9A24C), 0.014f, 0.3f, 0.4f, 0.42f, 0.3f, 0.56f, 0.42f);
            Blob(C(0x8A5A34), -0.4f, 1.5f, -0.42f, 1.22f, -0.22f, 1.16f, -0.2f, 1.5f);
            Head(skin, 0.31f, 0.4f); Oval(Dark(skin, 0.15f), -0.24f, 1.36f, 0.06f, 0.09f);
            Eyes(C(0x4A6A7A), 1.4f, 0.13f, 0.05f); Nose(skin, 0.17f, 0.07f); Mouth(1.1f, 0.08f, C(0x8A4A3C));
            Blob(C(0x8A5A34), -0.12f, 1.12f, 0.02f, 1.22f, 0.13f, 1.19f, 0.26f, 1.22f, 0.38f, 1.13f, 0.24f, 1.14f, 0.12f, 1.15f, 0f, 1.14f);
            Ring(C(0xD2AC54), -0.03f, 1.4f, 0.095f, 0.018f); Ring(C(0xD2AC54), 0.23f, 1.4f, 0.09f, 0.018f); Line(C(0xD2AC54), 0.016f, 0.065f, 1.41f, 0.14f, 1.41f); Line(C(0xD2AC54), 0.014f, -0.125f, 1.4f, -0.28f, 1.42f);
            Brows(C(0x6E4626), 1.54f, 0.13f, 0.02f);
            Brim(C(0x3C2C24), 1.66f, 0.46f, 0.035f, 0.03f); Blob(C(0x3C2C24), -0.31f, 1.64f, -0.33f, 1.98f, -0.05f, 2.1f, 0.12f, 2.1f, 0.34f, 1.98f, 0.34f, 1.64f); Line(C(0x7A2418), 0.05f, -0.27f, 1.71f, 0.3f, 1.71f);
            // The pencil behind his ear.
            Line(C(0xE2B23C), 0.03f, -0.36f, 1.46f, -0.1f, 1.6f); Line(C(0x2A1C14), 0.03f, -0.1f, 1.6f, -0.075f, 1.613f);
        }

        void Orc()
        {
            var skin = C(0x6E9A52);
            Body(C(0x8A5232), C(0x5A3420), 0.98f); Neck(skin, 0.27f);
            Poly(C(0x4A2C1C), -0.5f, 0.82f, -0.36f, 0.86f, 0.42f, -0.1f, 0.24f, -0.1f); for (int i = 0; i < 5; i++) Oval(C(0xD2AC54), -0.36f + i * 0.14f, 0.71f - i * 0.16f, 0.028f, 0.028f);
            Blob(C(0x2A1A16), -0.36f, 1.7f, -0.62f, 1.6f, -0.74f, 1.2f, -0.56f, 0.95f, -0.46f, 1.2f, -0.3f, 1.4f);
            Blob(Dark(skin), -0.36f, 1.48f, -0.62f, 1.62f, -0.5f, 1.36f, -0.36f, 1.28f);
            Head(skin, 0.42f, 0.42f, 1.5f);
            Eyes(C(0xC8862C), 1.46f, 0.16f, 0.052f); Brows(C(0x2A1A16), 1.57f, 0.16f, -0.03f, 0.06f);
            Blob(Dark(skin, 0.2f), 0.06f, 1.4f, 0.03f, 1.27f, 0.14f, 1.23f, 0.28f, 1.27f, 0.22f, 1.42f);
            Mouth(1.08f, 0.18f, C(0x3E5A30)); Poly(C(0xF2E6C8), -0.1f, 1.06f, -0.03f, 1.06f, -0.085f, 1.22f); Poly(C(0xF2E6C8), 0.24f, 1.06f, 0.31f, 1.07f, 0.31f, 1.23f);
            Ring(C(0xD2AC54), -0.53f, 1.36f, 0.05f, 0.018f);
            Blob(C(0xA8321F), -0.44f, 1.6f, -0.4f, 1.86f, 0f, 1.94f, 0.36f, 1.86f, 0.46f, 1.62f, 0.2f, 1.7f, -0.16f, 1.7f);
            for (int i = 0; i < 6; i++) Oval(C(0xF0DDB4), -0.28f + i * 0.12f, 1.77f + (i % 2) * 0.05f, 0.018f, 0.018f);
            Line(Dark(skin, 0.45f), 0.014f, 0.3f, 1.62f, 0.4f, 1.32f);
        }

        void Elf()
        {
            var skin = C(0xC98F66);
            Blob(C(0x274632), -0.6f, 1.5f, -0.7f, 0.9f, -0.5f, 0.6f, 0.5f, 0.6f, 0.5f, 1.0f, 0.4f, 1.5f, 0.1f, 2.0f, -0.4f, 1.95f);
            Body(C(0x3F6A48), C(0x274632), 0.68f); Neck(skin, 0.12f);
            Blob(C(0x6E3A1E), -0.34f, 1.7f, -0.42f, 1.1f, -0.26f, 0.9f, -0.16f, 1.3f);
            Poly(Dark(skin, 0.15f), -0.22f, 1.5f, -0.72f, 1.66f, -0.24f, 1.32f);
            Head(skin, 0.28f, 0.4f, 0.75f); Eyes(C(0x4F8A4A), 1.42f, 0.125f, 0.054f); Brows(C(0x5A2E18), 1.54f, 0.125f, 0.026f, 0.026f); Nose(skin, 0.15f, 0.03f); Mouth(1.12f, 0.07f, C(0x8A4636));
            Blob(C(0x6E3A1E), -0.3f, 1.46f, -0.34f, 1.82f, 0.02f, 1.9f, 0.32f, 1.78f, 0.3f, 1.6f, 0.1f, 1.72f, -0.14f, 1.66f);
            Line(C(0x6E3A1E), 0.07f, -0.3f, 1.2f, -0.36f, 0.9f, -0.3f, 0.6f, -0.34f, 0.35f); for (int i = 0; i < 3; i++) Line(C(0xD2AC54), 0.03f, -0.38f, 0.85f - i * 0.2f, -0.28f, 0.85f - i * 0.2f);
            Blob(C(0x4C7C54), -0.5f, 1.2f, -0.52f, 1.75f, -0.15f, 2.08f, 0.2f, 1.98f, 0.1f, 1.92f, -0.22f, 1.86f, -0.38f, 1.6f, -0.4f, 1.2f);
            Line(C(0xE9DEC6), 0.022f, -0.3f, 1.9f, -0.5f, 2.2f); Poly(C(0xC25A34), -0.3f, 1.88f, -0.42f, 2.02f, -0.56f, 2.24f, -0.44f, 2.14f, -0.33f, 1.97f);
            Oval(C(0xD2AC54), 0.08f, 0.84f, 0.05f, 0.06f);
        }

        void Dustbound()
        {
            var bone = C(0xB9AC92);
            Body(C(0x5E5448), C(0x3C352E), 0.7f); Neck(bone, 0.1f);
            Blob(C(0x8C3A2C), -0.34f, 0.98f, -0.1f, 0.78f, 0.12f, 0.66f, 0.4f, 0.8f, 0.36f, 1.0f, 0.1f, 0.9f); Line(C(0x2A2420), 0.02f, -0.5f, 0.6f, -0.34f, 0.5f, -0.42f, 0.4f);
            Head(bone, 0.29f, 0.41f, 0.9f);
            Blob(Dark(bone, 0.5f), 0.22f, 1.3f, 0.3f, 1.22f, 0.22f, 1.08f, 0.16f, 1.18f); Blob(Dark(bone, 0.45f), -0.18f, 1.3f, -0.1f, 1.22f, -0.16f, 1.08f, -0.22f, 1.2f);
            Oval(C(0x2A2018), -0.03f, 1.42f, 0.085f, 0.075f); Oval(C(0x2A2018), 0.22f, 1.42f, 0.08f, 0.072f); Eyes(C(0xF2B04A), 1.42f, 0.13f, 0.032f, true);
            Poly(C(0x3A2E24), 0.1f, 1.32f, 0.16f, 1.22f, 0.2f, 1.32f); Mouth(1.09f, 0.1f, C(0x4A3C30)); for (int i = 0; i < 5; i++) Line(C(0x6A5C48), 0.008f, 0.04f + i * 0.035f, 1.11f, 0.04f + i * 0.035f, 1.07f);
            Blob(C(0xD8D2C4), -0.16f, 1.08f, -0.12f, 0.9f, 0.08f, 0.72f, 0.24f, 0.88f, 0.28f, 1.06f, 0.1f, 0.99f); if (mouth > 0.1f) Oval(C(0x2A2018), 0.11f, 1.08f, 0.07f, 0.04f * mouth);
            Brim(C(0x4E4234), 1.64f, 0.6f, 0.045f, 0.08f); Blob(C(0x4E4234), -0.3f, 1.62f, -0.34f, 1.94f, -0.1f, 2.08f, 0.06f, 1.94f, 0.24f, 2.06f, 0.34f, 1.92f, 0.32f, 1.62f); Line(C(0x2E261E), 0.05f, -0.28f, 1.7f, 0.3f, 1.7f); Poly(C(0x1E1812), -0.12f, 1.82f, -0.02f, 1.85f, -0.05f, 1.92f);
            for (int i = 0; i < 8; i++) { var d = C(0xC9B48C); d.a = 0.35f; Oval(d, -0.5f + i * 0.15f + 0.03f * Mathf.Sin(t + i), Mathf.Repeat(0.3f * i - t * 0.12f, 1.6f), 0.014f, 0.014f); }
        }

        void AncientElf()
        {
            var skin = C(0xDCC4B8); var gold = C(0xE2BC5C);
            Blob(C(0xE8E6EC), -0.5f, 1.7f, -0.66f, 1.0f, -0.6f, 0.2f, -0.2f, 0.3f, 0.2f, 0.9f, 0.1f, 1.8f, -0.2f, 1.95f);
            Poly(C(0x2C4A66), -0.5f, 0.6f, -0.46f, 1.2f, -0.2f, 0.95f, 0.2f, 0.92f, 0.44f, 1.12f, 0.5f, 0.6f); Body(C(0x35597A), C(0x223C54), 0.66f); Neck(skin, 0.11f);
            Line(gold, 0.022f, -0.46f, 1.2f, -0.2f, 0.95f, 0.02f, 0.7f, 0.2f, 0.92f, 0.44f, 1.12f); Line(gold, 0.018f, 0.02f, 0.7f, 0.02f, -0.1f); for (int i = 0; i < 3; i++) Ring(gold, 0.02f, 0.5f - i * 0.2f, 0.05f, 0.014f);
            Poly(Dark(skin, 0.12f), -0.22f, 1.5f, -0.86f, 1.78f, -0.24f, 1.32f);
            Head(skin, 0.27f, 0.42f, 0.7f); Eyes(C(0x4AA8D0), 1.42f, 0.125f, 0.054f); Brows(C(0xBDBAC4), 1.54f, 0.125f, 0.032f, 0.02f); Nose(skin, 0.17f, 0.02f); Mouth(1.11f, 0.065f, C(0x9A6468));
            Line(gold, 0.012f, 0.2f, 1.32f, 0.22f, 1.2f, 0.17f, 1.12f);
            Blob(C(0xF2F0F4), -0.32f, 1.4f, -0.36f, 1.84f, 0f, 1.96f, 0.3f, 1.82f, 0.29f, 1.62f, 0.08f, 1.76f, -0.16f, 1.68f);
            Line(gold, 0.03f, -0.3f, 1.66f, 0f, 1.72f, 0.3f, 1.66f); var gem = C(0x7FE0FF); gem.a = 0.35f + 0.2f * Mathf.Sin(t * 1.6f); Oval(gem, 0.12f, 1.74f, 0.11f, 0.11f); Poly(C(0x9FECFF), 0.12f, 1.66f, 0.17f, 1.74f, 0.12f, 1.86f, 0.07f, 1.74f);
        }

        void Glacian()
        {
            var skin = C(0x8FC4D8); var ice = C(0xD6F4FF);
            Body(C(0x3E5A70), C(0x24384A), 1.0f); Neck(skin, 0.26f);
            for (int i = 0; i < 9; i++) Oval(Color.Lerp(C(0xE6EEF2), C(0xB4C6D0), (i % 3) * 0.4f), -0.72f + i * 0.18f, 0.8f + 0.1f * Mathf.Sin(i * 0.8f), 0.17f, 0.15f);
            for (int i = 0; i < 5; i++) { float x = -0.3f + i * 0.14f; Poly(i % 2 == 0 ? ice : C(0xA6DCEE), x - 0.075f, 1.66f, x + 0.075f, 1.66f, x + 0.02f + (i - 2) * 0.05f, 2.02f + 0.16f * (1 - Mathf.Abs(i - 2) * 0.5f)); }
            Poly(Dark(skin, 0.25f), -0.38f, 1.74f, -0.42f, 1.3f, -0.26f, 0.98f, 0.28f, 0.94f, 0.44f, 1.28f, 0.42f, 1.72f, 0.2f, 1.84f, -0.2f, 1.84f); Poly(skin, -0.26f, 1.72f, -0.28f, 1.3f, -0.1f, 1f, 0.26f, 0.97f, 0.42f, 1.3f, 0.4f, 1.7f, 0.18f, 1.8f, -0.1f, 1.8f);
            Poly(Dark(skin, 0.35f), -0.16f, 1.56f, 0.06f, 1.5f, 0.06f, 1.46f, -0.16f, 1.48f); Poly(Dark(skin, 0.35f), 0.4f, 1.56f, 0.18f, 1.5f, 0.18f, 1.46f, 0.4f, 1.48f);
            Eyes(C(0xBFF6FF), 1.43f, 0.14f, 0.036f, true); Poly(Dark(skin, 0.2f), 0.1f, 1.44f, 0.07f, 1.24f, 0.2f, 1.22f, 0.22f, 1.28f, 0.16f, 1.46f); Mouth(1.14f, 0.11f, C(0x3E6A80));
            for (int i = 0; i < 7; i++) { float x = -0.18f + i * 0.09f; Poly(i % 2 == 0 ? ice : C(0x9AD4E8), x - 0.055f, 1.08f, x + 0.055f, 1.08f, x + 0.01f, 0.62f + 0.12f * Mathf.Abs(i - 3)); }
            Line(Pale(skin, 0.6f), 0.014f, 0.26f, 1.36f, 0.34f, 1.24f, 0.3f, 1.12f);
        }

        void Hag(int which)
        {
            bool thin = which == 1;
            var skin = thin ? C(0x9A9A86) : C(0x93A07C); var shawl = thin ? C(0x3E2E50) : C(0x5C3A5E);
            Body(shawl, Dark(shawl, 0.4f), thin ? 0.58f : 0.82f);
            for (int i = 0; i < 7; i++) Line(Pale(shawl, 0.12f), 0.012f, -0.6f + i * 0.2f, 0.66f, -0.5f + i * 0.18f, -0.1f);
            if (thin) Neck(skin, 0.08f);
            var hair = thin ? C(0x3A3A40) : C(0xC9C6BE);
            Blob(hair, -0.36f, 1.75f, -0.52f, 1.3f, -0.56f, 0.85f, -0.3f, 0.72f, -0.2f, 1.1f, 0.3f, 1.0f, 0.4f, 1.3f, 0.34f, 1.75f, 0f, 1.95f);
            Head(skin, thin ? 0.25f : 0.35f, thin ? 0.46f : 0.4f, thin ? 0.6f : 1.1f);
            Eyes(thin ? C(0xD8C04A) : C(0x8AD0A0), 1.44f, 0.135f, 0.045f); Brows(Dark(hair, 0.2f), 1.54f, 0.135f, thin ? -0.04f : 0.03f, 0.03f);
            // A long hooked nose, with a wart.
            Blob(Dark(skin, 0.16f), 0.07f, 1.46f, 0.07f, 1.28f, 0.2f, 1.2f, 0.38f, 1.1f, 0.34f, 1.26f, 0.22f, 1.42f, 0.16f, 1.48f); Oval(Dark(skin, 0.4f), 0.27f, 1.3f, 0.022f, 0.022f);
            Line(C(0x4A3A3C), 0.02f, -0.05f, 1.12f, 0.08f, 1.06f, 0.2f, 1.06f, 0.28f, 1.12f); if (mouth > 0.1f) { Oval(C(0x2A1018), 0.12f, 1.05f, 0.08f, 0.045f * mouth); Poly(C(0xE6DCB8), 0.08f, 1.08f, 0.12f, 1.08f, 0.1f, 1.04f); }
            Blob(Dark(skin, 0.1f), 0.04f, 1.0f, 0.12f, 0.88f, 0.24f, 0.88f, 0.24f, 1.0f, 0.14f, 1.02f);
            for (int i = 0; i < 3; i++) { Line(Dark(skin, 0.35f), 0.009f, -0.16f, 1.4f - i * 0.035f, -0.08f, 1.38f - i * 0.02f); Line(Dark(skin, 0.3f), 0.009f, -0.02f, 1.64f + i * 0.035f, 0.2f, 1.64f + i * 0.035f); }
            if (thin)
            {
                for (int i = 0; i < 7; i++) { float x = -0.26f + i * 0.09f; Line(C(0x2E2018), 0.03f, x, 1.72f, x + (i - 3) * 0.05f, 2.02f + 0.1f * (i % 2), x + (i - 3) * 0.1f, 2.12f + 0.08f * (i % 3)); }
                Line(C(0x2E2018), 0.06f, -0.32f, 1.72f, 0f, 1.78f, 0.32f, 1.72f); Oval(C(0xA83A4A), -0.18f, 1.8f, 0.03f, 0.03f); Oval(C(0xA83A4A), 0.1f, 1.82f, 0.03f, 0.03f);
            }
            else
            {
                // A neat bonnet tied under the chin: the kind grandmother.
                Blob(C(0xE4DCCB), -0.5f, 1.2f, -0.56f, 1.8f, -0.1f, 2.1f, 0.34f, 1.94f, 0.4f, 1.64f, 0.14f, 1.78f, -0.18f, 1.72f, -0.32f, 1.3f);
                for (int i = 0; i < 7; i++) { float a = 2.9f - i * 0.4f; Oval(C(0xF6F0E2), 0.03f + Mathf.Cos(a) * 0.4f, 1.42f + Mathf.Sin(a) * 0.42f, 0.06f, 0.06f); }
                Line(C(0x8A4A7A), 0.04f, -0.34f, 1.2f, -0.12f, 0.9f, 0.08f, 0.82f); Poly(C(0x8A4A7A), 0.08f, 0.82f, -0.08f, 0.9f, -0.08f, 0.74f); Poly(C(0x8A4A7A), 0.08f, 0.82f, 0.24f, 0.9f, 0.24f, 0.74f);
            }
        }

        void Wick()
        {
            var cloak = C(0x2E4436); var glow = C(0xB8FFC8);
            Blob(Dark(cloak, 0.4f), -0.6f, -0.1f, -0.56f, 0.7f, -0.4f, 1.2f, -0.2f, 1.62f, 0.2f, 1.62f, 0.4f, 1.2f, 0.54f, 0.7f, 0.6f, -0.1f); Blob(cloak, -0.5f, -0.1f, -0.46f, 0.7f, -0.34f, 1.2f, -0.24f, 1.66f, 0.02f, 1.8f, 0.2f, 1.56f, 0.3f, 1.1f, 0.42f, 0.6f, 0.4f, -0.1f);
            Oval(C(0x0C1410), 0.06f, 1.22f, 0.22f, 0.27f); Oval(C(0x7E9478), 0.08f, 1.15f, 0.17f, 0.18f); Oval(C(0x0C1410), 0.07f, 1.32f, 0.2f, 0.12f);
            Eyes(glow, 1.22f, 0.085f, 0.04f, true); Line(C(0x24301E), 0.016f, 0f, 1.08f, 0.07f, 1.05f - mouth * 0.03f, 0.17f, 1.09f); if (mouth > 0.1f) Oval(C(0x1A0E10), 0.08f, 1.065f, 0.05f, 0.03f * mouth);
            // The lantern she is never without.
            float sw = 0.03f * Mathf.Sin(t * 1.7f); Line(C(0x3A2A1C), 0.045f, 0.28f, 0.34f, 0.68f, 1.2f); Line(C(0x3A2A1C), 0.015f, 0.68f, 1.2f, 0.68f + sw, 1.02f);
            for (int k = 4; k >= 1; k--) { var g = glow; g.a = 0.13f; Oval(g, 0.68f + sw, 0.88f, 0.1f * k, 0.1f * k); }
            Poly(C(0x24201C), 0.58f + sw, 1.0f, 0.78f + sw, 1.0f, 0.76f + sw, 0.74f, 0.6f + sw, 0.74f); Poly(Pale(glow, 0.4f), 0.61f + sw, 0.97f, 0.75f + sw, 0.97f, 0.735f + sw, 0.78f, 0.625f + sw, 0.78f); Line(C(0x24201C), 0.014f, 0.68f + sw, 1f, 0.68f + sw, 0.76f);
            Oval(C(0x7E9478), 0.3f, 0.36f, 0.06f, 0.055f);
        }

        void Hollis()
        {
            var skin = C(0xB97C58); var coat = C(0x2F4D6E);
            Blob(C(0x5A5048), -0.3f, 1.7f, -0.46f, 1.2f, -0.4f, 0.8f, -0.2f, 0.9f, -0.16f, 1.5f);
            Body(coat, Dark(coat, 0.4f), 0.76f); Neck(skin, 0.13f); Poly(C(0xEADCB4), -0.16f, 0.9f, 0.28f, 0.9f, 0.1f, 0.5f); Poly(Dark(coat, 0.2f), -0.3f, 0.94f, -0.12f, 0.92f, 0.1f, 0.42f, -0.02f, 0.3f); Poly(Dark(coat, 0.2f), 0.4f, 0.92f, 0.24f, 0.92f, 0.1f, 0.42f, 0.2f, 0.3f);
            for (int i = 0; i < 4; i++) Oval(C(0xD7B155), 0.08f, 0.26f - i * 0.12f, 0.024f, 0.024f); Star(C(0xE9C564), 0.42f, 0.46f, 0.11f);
            Head(skin, 0.29f, 0.41f, 0.95f); Eyes(C(0x3E5A6E), 1.41f, 0.13f, 0.048f); Brows(C(0x4A4038), 1.515f, 0.13f, -0.018f, 0.034f); Nose(skin, 0.16f, 0.04f); Mouth(1.11f, 0.08f, C(0x7A4034)); Line(Dark(skin, 0.4f), 0.012f, 0.26f, 1.34f, 0.31f, 1.22f);
            Blob(C(0x6A6058), -0.3f, 1.4f, -0.32f, 1.7f, 0.3f, 1.7f, 0.28f, 1.58f, -0.18f, 1.56f); Brim(C(0x6E5238), 1.66f, 0.66f, 0.045f, 0.09f); Blob(C(0x6E5238), -0.3f, 1.64f, -0.33f, 2.0f, -0.12f, 2.12f, 0.03f, 2.02f, 0.2f, 2.12f, 0.34f, 1.98f, 0.33f, 1.64f); Line(C(0x2F4D6E), 0.055f, -0.28f, 1.72f, 0.3f, 1.72f);
        }

        void Star(Color c, float x, float y, float r)
        {
            var pts = new float[20];
            for (int i = 0; i < 10; i++) { float a = 1.5708f + i * 0.6283f, k = i % 2 == 0 ? r : r * 0.45f; pts[i * 2] = x + Mathf.Cos(a) * k; pts[i * 2 + 1] = y + Mathf.Sin(a) * k; }
            Poly(c, pts);
        }

        void Spar()
        {
            var skin = C(0xD8A888); var robe = C(0x93401E); var teal = C(0x74B8A6);
            Body(robe, Dark(robe, 0.4f), 0.76f); Neck(skin, 0.13f); Blob(Dark(robe, 0.25f), -0.5f, 1.0f, -0.4f, 0.72f, 0.1f, 0.58f, 0.46f, 0.76f, 0.46f, 1.0f, 0.1f, 0.82f);
            Ring(C(0xB8863A), 0.08f, 0.38f, 0.12f, 0.045f); for (int i = 0; i < 8; i++) { float a = i * 0.785f + t * 0.3f; Line(C(0xB8863A), 0.04f, 0.08f + Mathf.Cos(a) * 0.14f, 0.38f + Mathf.Sin(a) * 0.14f, 0.08f + Mathf.Cos(a) * 0.18f, 0.38f + Mathf.Sin(a) * 0.18f); }
            Blob(Dark(robe, 0.35f), -0.5f, 0.9f, -0.58f, 1.5f, -0.4f, 1.98f, 0.1f, 2.1f, 0.42f, 1.9f, 0.46f, 1.4f, 0.4f, 0.95f);
            Head(skin, 0.3f, 0.39f); Eyes(C(0x5A8A7C), 1.4f, 0.13f, 0.048f); Brows(C(0xB8B0A4), 1.5f, 0.13f, 0.024f, 0.03f); Nose(skin, 0.15f, 0.05f); Mouth(1.11f, 0.08f, C(0x8A4A3C)); for (int i = 0; i < 3; i++) Line(Dark(skin, 0.25f), 0.009f, -0.17f, 1.39f - i * 0.03f, -0.1f, 1.38f - i * 0.02f);
            Blob(Dark(C(0x3A2A20), 0f), 0.2f, 1.22f, 0.28f, 1.18f, 0.27f, 1.12f, 0.2f, 1.14f);
            Blob(C(0xCFC8BC), -0.28f, 1.5f, -0.28f, 1.72f, 0.28f, 1.74f, 0.28f, 1.62f, 0.02f, 1.68f); Blob(robe, -0.54f, 0.95f, -0.56f, 1.6f, -0.3f, 2.02f, 0.14f, 2.06f, 0.38f, 1.84f, 0.12f, 1.82f, -0.24f, 1.74f, -0.36f, 1.4f, -0.36f, 0.95f);
            Line(C(0x2E2018), 0.06f, -0.4f, 1.7f, 0.36f, 1.76f); for (int i = 0; i < 2; i++) { float x = -0.04f + i * 0.25f; Oval(C(0xB8863A), x, 1.77f, 0.115f, 0.115f); Oval(Dark(teal, 0.3f), x, 1.77f, 0.08f, 0.08f); Oval(Pale(teal, 0.5f), x - 0.025f, 1.8f, 0.025f, 0.025f); }
        }

        void Tallow()
        {
            var skin = C(0x8C5638); var wrap = C(0xD49B3C); var blue = C(0x3D2F6E);
            Body(C(0x7A5A3A), C(0x4E3822), 0.74f); Neck(skin, 0.13f); Blob(blue, -0.52f, 0.92f, -0.3f, 0.66f, 0.14f, 0.5f, 0.46f, 0.7f, 0.48f, 0.95f, 0.12f, 0.82f); Line(C(0xD49B3C), 0.02f, -0.4f, 0.8f, -0.1f, 0.64f, 0.2f, 0.62f, 0.42f, 0.78f);
            Line(C(0xE9DEC6), 0.02f, -0.5f, 0.5f, -0.2f, 0.2f, 0.1f, 0.16f); for (int i = 0; i < 4; i++) Oval(C(0xE9DEC6), -0.42f + i * 0.14f, 0.42f - i * 0.08f, 0.034f, 0.034f);
            Head(skin, 0.31f, 0.4f, 1.1f); Eyes(C(0x3A2416), 1.41f, 0.135f, 0.05f); Brows(C(0x24160E), 1.53f, 0.135f, 0.03f, 0.036f); Nose(skin, 0.14f, 0.06f);
            Line(C(0x5A2A1E), 0.022f, -0.02f, 1.13f, 0.1f, 1.09f, 0.24f, 1.15f); if (mouth > 0.1f) { Oval(C(0x3A1214), 0.11f, 1.1f, 0.085f, 0.055f * mouth); Line(C(0xF4EAD4), 0.018f, 0.05f, 1.125f, 0.17f, 1.125f); Oval(C(0xE2B23C), 0.15f, 1.123f, 0.013f, 0.013f); }
            Ring(C(0xE2B23C), -0.27f, 1.22f, 0.05f, 0.018f);
            Blob(Dark(wrap, 0.3f), -0.36f, 1.6f, -0.62f, 1.3f, -0.7f, 0.8f, -0.5f, 0.72f, -0.36f, 1.2f, -0.24f, 1.5f); Blob(wrap, -0.36f, 1.5f, -0.42f, 1.9f, 0f, 2.06f, 0.36f, 1.92f, 0.36f, 1.62f, 0.06f, 1.72f, -0.2f, 1.62f);
            for (int i = 0; i < 3; i++) Line(Dark(wrap, 0.25f), 0.018f, -0.36f, 1.66f + i * 0.09f, 0f, 1.82f + i * 0.07f, 0.33f, 1.72f + i * 0.08f); Oval(blue, 0.14f, 1.78f, 0.05f, 0.06f); Oval(C(0xE9C564), 0.14f, 1.78f, 0.022f, 0.028f);
        }

        void Felk()
        {
            var skin = C(0xE6C0A4); var coat = C(0x611B24);
            Body(coat, Dark(coat, 0.45f), 0.74f); Neck(skin, 0.13f); Poly(C(0xF2EADA), -0.16f, 0.94f, 0.3f, 0.94f, 0.1f, 0.4f); Blob(C(0x1C1418), -0.1f, 0.9f, 0.1f, 0.84f, 0.28f, 0.9f, 0.18f, 0.74f, 0.1f, 0.66f, 0.02f, 0.74f);
            Poly(C(0x2A1418), -0.34f, 0.94f, -0.15f, 0.92f, 0.08f, 0.36f, -0.08f, 0.2f); Poly(C(0x2A1418), 0.42f, 0.92f, 0.28f, 0.92f, 0.12f, 0.36f, 0.24f, 0.2f); Line(C(0xD7B155), 0.016f, 0.14f, 0.3f, 0.3f, 0.2f, 0.44f, 0.36f); Oval(C(0xD7B155), 0.1f, 0.76f, 0.025f, 0.025f);
            Blob(C(0x2A2024), -0.32f, 1.6f, -0.34f, 1.2f, -0.2f, 1.14f, -0.16f, 1.6f); Head(skin, 0.29f, 0.41f, 0.85f);
            Eyes(C(0x5A5A66), 1.41f, 0.13f, 0.044f); Brows(C(0x2A2024), 1.52f, 0.13f, -0.014f, 0.026f); Nose(skin, 0.18f, 0.05f); Mouth(1.08f, 0.065f, C(0x8A4A44));
            Line(C(0x2A2024), 0.036f, 0.11f, 1.17f, -0.03f, 1.15f, -0.12f, 1.19f, -0.14f, 1.24f); Line(C(0x2A2024), 0.036f, 0.11f, 1.17f, 0.25f, 1.15f, 0.33f, 1.19f, 0.35f, 1.24f);
            Ring(C(0xD7B155), 0.22f, 1.41f, 0.085f, 0.02f); Line(C(0xD7B155), 0.01f, 0.28f, 1.35f, 0.36f, 1.1f, 0.3f, 0.8f);
            Brim(C(0x1E1518), 1.68f, 0.44f, 0.035f, 0.03f); Poly(C(0x1E1518), -0.27f, 1.68f, -0.3f, 2.24f, 0.32f, 2.24f, 0.3f, 1.68f); Poly(C(0x3A2A2E), -0.19f, 1.72f, -0.21f, 2.22f, -0.12f, 2.22f, -0.11f, 1.72f); Line(C(0xD7B155), 0.06f, -0.26f, 1.75f, 0.29f, 1.75f);
        }
    }
}
