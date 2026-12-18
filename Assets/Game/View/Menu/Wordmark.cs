using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The game's name as a drawn wordmark: its own slab-serif letters (the only ones the name needs), with a cream
    /// inline down every stem like a woodtype poster, a brass face, a dark outline, a deep extrusion and a cast shadow.
    /// "AGE OF" sits small between two ruled lines with diamonds; "VILLAGES" arches gently under it; a leather ribbon
    /// under the name carries the tagline (a child label). Drawn once per size with Painter2D, nothing per frame.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class Wordmark : VisualElement
    {
        // A glyph is strokes in em units (cap height 1, y down): a polyline, its width, and whether it gets the inline.
        struct Stroke
        {
            public Vector2[] Points;
            public float Width;
            public bool Inline;
        }

        sealed class Glyph
        {
            public float Advance;
            public readonly List<Stroke> Strokes = new List<Stroke>();

            public Glyph Line(float w, bool inline, params Vector2[] pts)
            {
                Strokes.Add(new Stroke { Points = pts, Width = w, Inline = inline });
                return this;
            }
        }

        static Dictionary<char, Glyph> glyphs;
        const float Tracking = 0.07f;

        public static readonly Color Face = new Color(0.86f, 0.66f, 0.28f);
        public static readonly Color FaceLight = new Color(0.98f, 0.9f, 0.66f);
        public static readonly Color Edge = new Color(0.13f, 0.08f, 0.04f);
        public static readonly Color Depth = new Color(0.3f, 0.17f, 0.08f);
        public static readonly Color Rule = new Color(0.86f, 0.68f, 0.32f, 0.9f);
        public static readonly Color Ribbon = new Color(0.42f, 0.13f, 0.08f);
        public static readonly Color RibbonDark = new Color(0.24f, 0.07f, 0.04f);

        readonly string top, main;
        readonly Label tagline;

        // Where the ribbon is drawn (the label is placed there): fractions of the element's height.
        const float RibbonTop = 0.79f, RibbonBottom = 0.98f;

        public Wordmark(string top, string main, string tag)
        {
            this.top = top.ToUpperInvariant();
            this.main = main.ToUpperInvariant();
            name = "menu-title";
            AddToClassList("fe-wordmark");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
            tagline = new Label(tag) { name = "menu-tagline", pickingMode = PickingMode.Ignore };
            tagline.AddToClassList("fe-wordmark__tag");
            tagline.style.position = Position.Absolute;
            tagline.style.left = Length.Percent(12);
            tagline.style.right = Length.Percent(12);
            tagline.style.top = Length.Percent(RibbonTop * 100f);
            tagline.style.bottom = Length.Percent((1f - RibbonBottom) * 100f);
            Add(tagline);
        }

        /// <summary>The whole name as one line, for tests and the accessibility tree.</summary>
        public string Text { get { return top + " " + main; } }

        static float Width(string s)
        {
            float w = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                var g = GlyphOf(s[i]);
                w += g.Advance + (i + 1 < s.Length ? Tracking : 0f);
            }
            return w;
        }

        void Paint(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width < 20f || r.height < 20f) return;
            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Miter;
            p.miterLimit = 4f;
            p.lineCap = LineCap.Butt;

            // The big line fills the width (and its share of the height); the small line is 40% of its size.
            float mainW = Width(main), topW = Width(top);
            float big = Mathf.Min(r.width * 0.94f / mainW, r.height * 0.46f);
            float small = big * 0.4f;
            float topY = r.y + r.height * 0.05f;
            float mainY = topY + small + big * 0.3f;
            float cx = r.x + r.width * 0.5f;

            // "AGE OF" between two rules with diamonds at their outer ends.
            float topX = cx - topW * small * 0.5f;
            float ruleY = topY + small * 0.5f, gap = small * 0.6f, len = (r.width * 0.94f - topW * small) * 0.5f - gap;
            if (len > small)
            {
                RuleLine(p, new Vector2(topX - gap, ruleY), new Vector2(topX - gap - len, ruleY), small);
                RuleLine(p, new Vector2(topX + topW * small + gap, ruleY), new Vector2(topX + topW * small + gap + len, ruleY), small);
            }
            DrawLine(p, top, topX, topY, small, 0f);

            // "VILLAGES" on a gentle arch: the middle letters ride a little higher, each turned to the curve.
            DrawLine(p, main, cx - mainW * big * 0.5f, mainY + big * 0.06f, big, 0.07f);

            DrawRibbon(p, r);
        }

        static void RuleLine(Painter2D p, Vector2 from, Vector2 to, float size)
        {
            p.strokeColor = Edge;
            p.lineWidth = size * 0.14f;
            p.BeginPath(); p.MoveTo(from); p.LineTo(to); p.Stroke();
            p.strokeColor = Rule;
            p.lineWidth = size * 0.07f;
            p.BeginPath(); p.MoveTo(from); p.LineTo(to); p.Stroke();
            var d = size * 0.2f;
            p.fillColor = Rule;
            p.BeginPath();
            p.MoveTo(to + new Vector2(0, -d)); p.LineTo(to + new Vector2(d, 0)); p.LineTo(to + new Vector2(0, d)); p.LineTo(to + new Vector2(-d, 0));
            p.ClosePath(); p.Fill();
            var near = from + (to - from).normalized * size * 0.35f;
            float e = size * 0.11f;
            p.BeginPath();
            p.MoveTo(near + new Vector2(0, -e)); p.LineTo(near + new Vector2(e, 0)); p.LineTo(near + new Vector2(0, e)); p.LineTo(near + new Vector2(-e, 0));
            p.ClosePath(); p.Fill();
        }

        // One line of letters, every layer over the whole line before the next layer, so joins between strokes vanish.
        static void DrawLine(Painter2D p, string s, float x0, float y0, float size, float arch)
        {
            float total = Width(s);
            var placed = new List<KeyValuePair<Glyph, Matrix4x4>>();
            float x = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                var g = GlyphOf(s[i]);
                float mid = x + g.Advance * 0.5f;
                float u = total > 0f ? (mid / total) * 2f - 1f : 0f; // -1 .. 1 across the line
                float lift = arch * (1f - u * u);
                float slope = -arch * 2f * u * 2f / total; // d(lift)/dx in em
                float angle = Mathf.Atan(-slope) * Mathf.Rad2Deg;
                var pivot = new Vector3(mid, 0.5f, 0f);
                var m = Matrix4x4.Translate(new Vector3(x0, y0, 0f)) * Matrix4x4.Scale(new Vector3(size, size, 1f))
                    * Matrix4x4.Translate(new Vector3(0f, -lift, 0f)) * Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, angle))
                    * Matrix4x4.Translate(-pivot) * Matrix4x4.Translate(new Vector3(x, 0f, 0f));
                placed.Add(new KeyValuePair<Glyph, Matrix4x4>(g, m));
                x += g.Advance + Tracking;
            }

            float outline = 0.075f;
            // Cast shadow, then the extrusion stepped down and right, then the outline, the face and the inline.
            Layer(p, placed, new Vector2(0.09f, 0.12f) * size, outline, new Color(0f, 0f, 0f, 0.42f), size, false);
            const int steps = 7;
            for (int i = steps; i >= 1; i--)
                Layer(p, placed, new Vector2(0.011f, 0.014f) * i * size, outline, Color.Lerp(Edge, Depth, i / (float)steps * 0.6f + 0.2f), size, false);
            Layer(p, placed, Vector2.zero, outline, Edge, size, false);
            Layer(p, placed, Vector2.zero, 0f, Face, size, false);
            Layer(p, placed, new Vector2(0f, -0.012f) * size, -0.13f, Color.Lerp(Face, FaceLight, 0.35f), size, false);
            Layer(p, placed, Vector2.zero, 0f, FaceLight, size, true);
        }

        // Every stroke of the placed glyphs; grow widens each stroke (em), inlineOnly draws the thin inline instead.
        static void Layer(Painter2D p, List<KeyValuePair<Glyph, Matrix4x4>> placed, Vector2 offset, float grow, Color colour, float size, bool inlineOnly)
        {
            p.strokeColor = colour;
            foreach (var kv in placed)
            {
                foreach (var st in kv.Key.Strokes)
                {
                    if (inlineOnly && !st.Inline) continue;
                    float w = inlineOnly ? 0.045f : st.Width + grow;
                    if (w <= 0.005f) continue;
                    p.lineWidth = w * size;
                    p.BeginPath();
                    for (int i = 0; i < st.Points.Length; i++)
                    {
                        var v = st.Points[i];
                        if (inlineOnly) v = Shorten(st.Points, i, 0.09f);
                        var at = (Vector2)kv.Value.MultiplyPoint3x4(new Vector3(v.x, v.y, 0f)) + offset;
                        if (i == 0) p.MoveTo(at); else p.LineTo(at);
                    }
                    p.Stroke();
                }
            }
        }

        // The inline stops short of a stroke's ends, as cut into wood type.
        static Vector2 Shorten(Vector2[] pts, int i, float by)
        {
            if (pts.Length < 2) return pts[i];
            if (i == 0) return pts[0] + (pts[1] - pts[0]).normalized * by;
            if (i == pts.Length - 1) return pts[i] + (pts[i - 1] - pts[i]).normalized * by;
            return pts[i];
        }

        void DrawRibbon(Painter2D p, Rect r)
        {
            float y0 = r.y + r.height * RibbonTop, y1 = r.y + r.height * RibbonBottom, h = y1 - y0;
            float l = r.x + r.width * 0.1f, rr = r.x + r.width * 0.9f;
            float tail = h * 0.9f, notch = h * 0.35f;
            // Tails behind, folded under, then the band.
            p.fillColor = RibbonDark;
            Poly(p, new Vector2(l + h * 0.3f, y0 + h * 0.3f), new Vector2(l - tail, y0 + h * 0.3f), new Vector2(l - tail + notch, y0 + h * 0.8f),
                new Vector2(l - tail, y1 + h * 0.3f), new Vector2(l + h * 0.3f, y1 + h * 0.3f));
            Poly(p, new Vector2(rr - h * 0.3f, y0 + h * 0.3f), new Vector2(rr + tail, y0 + h * 0.3f), new Vector2(rr + tail - notch, y0 + h * 0.8f),
                new Vector2(rr + tail, y1 + h * 0.3f), new Vector2(rr - h * 0.3f, y1 + h * 0.3f));
            p.fillColor = new Color(0.08f, 0.03f, 0.02f);
            Poly(p, new Vector2(l, y1), new Vector2(l + h * 0.3f, y1 + h * 0.3f), new Vector2(l + h * 0.3f, y1));
            Poly(p, new Vector2(rr, y1), new Vector2(rr - h * 0.3f, y1 + h * 0.3f), new Vector2(rr - h * 0.3f, y1));
            p.fillColor = Ribbon;
            Poly(p, new Vector2(l, y0), new Vector2(rr, y0), new Vector2(rr, y1), new Vector2(l, y1));
            // Stitching along both edges.
            p.strokeColor = new Color(0.93f, 0.78f, 0.5f, 0.7f);
            p.lineWidth = Mathf.Max(1f, h * 0.045f);
            float dash = h * 0.22f, space = h * 0.16f;
            foreach (float y in new[] { y0 + h * 0.14f, y1 - h * 0.14f })
                for (float x = l + h * 0.2f; x + dash < rr - h * 0.2f; x += dash + space)
                {
                    p.BeginPath(); p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + dash, y)); p.Stroke();
                }
        }

        static void Poly(Painter2D p, params Vector2[] pts)
        {
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
            p.ClosePath();
            p.Fill();
        }

        // ---------------- The letters ----------------

        static Glyph GlyphOf(char c)
        {
            if (glyphs == null) Build();
            return glyphs.TryGetValue(c, out var g) ? g : glyphs[' '];
        }

        static Vector2 V(float x, float y) { return new Vector2(x, y); }

        static void Build()
        {
            glyphs = new Dictionary<char, Glyph>();
            const float stem = 0.2f, thin = 0.11f, slab = 0.1f;

            glyphs[' '] = new Glyph { Advance = 0.3f };

            glyphs['I'] = new Glyph { Advance = 0.36f }
                .Line(stem, true, V(0.18f, 0.05f), V(0.18f, 0.95f))
                .Line(slab, false, V(0f, 0.05f), V(0.36f, 0.05f))
                .Line(slab, false, V(0f, 0.95f), V(0.36f, 0.95f));

            glyphs['L'] = new Glyph { Advance = 0.68f }
                .Line(stem, true, V(0.18f, 0.05f), V(0.18f, 0.88f))
                .Line(slab, false, V(0f, 0.05f), V(0.36f, 0.05f))
                .Line(stem, false, V(0f, 0.9f), V(0.68f, 0.9f))
                .Line(0.08f, false, V(0.64f, 0.62f), V(0.64f, 1f));

            glyphs['E'] = new Glyph { Advance = 0.7f }
                .Line(stem, true, V(0.18f, 0.12f), V(0.18f, 0.88f))
                .Line(stem, false, V(0f, 0.1f), V(0.66f, 0.1f))
                .Line(0.08f, false, V(0.62f, 0f), V(0.62f, 0.38f))
                .Line(0.16f, false, V(0.18f, 0.5f), V(0.52f, 0.5f))
                .Line(0.06f, false, V(0.5f, 0.37f), V(0.5f, 0.63f))
                .Line(stem, false, V(0f, 0.9f), V(0.7f, 0.9f))
                .Line(0.08f, false, V(0.66f, 0.62f), V(0.66f, 1f));

            glyphs['F'] = new Glyph { Advance = 0.66f }
                .Line(stem, true, V(0.18f, 0.12f), V(0.18f, 0.95f))
                .Line(stem, false, V(0f, 0.1f), V(0.66f, 0.1f))
                .Line(0.08f, false, V(0.62f, 0f), V(0.62f, 0.38f))
                .Line(0.16f, false, V(0.18f, 0.52f), V(0.52f, 0.52f))
                .Line(0.06f, false, V(0.5f, 0.39f), V(0.5f, 0.65f))
                .Line(slab, false, V(0f, 0.95f), V(0.38f, 0.95f));

            glyphs['V'] = new Glyph { Advance = 0.84f }
                .Line(stem, true, V(0.14f, 0.05f), V(0.41f, 0.97f))
                .Line(thin, false, V(0.7f, 0.05f), V(0.44f, 0.97f))
                .Line(slab, false, V(-0.02f, 0.05f), V(0.32f, 0.05f))
                .Line(slab, false, V(0.56f, 0.05f), V(0.84f, 0.05f));

            glyphs['A'] = new Glyph { Advance = 0.86f }
                .Line(thin, false, V(0.41f, 0.05f), V(0.13f, 0.95f))
                .Line(stem, true, V(0.4f, 0.05f), V(0.71f, 0.95f))
                .Line(slab, false, V(0.28f, 0.05f), V(0.5f, 0.05f))
                .Line(slab, false, V(0.22f, 0.66f), V(0.6f, 0.66f))
                .Line(slab, false, V(-0.02f, 0.95f), V(0.27f, 0.95f))
                .Line(slab, false, V(0.54f, 0.95f), V(0.88f, 0.95f));

            var o = new List<Vector2>();
            PaintKit.Arc(o, V(0.42f, 0.5f), 0.31f, 0.4f, -90f, 270f, 40);
            glyphs['O'] = new Glyph { Advance = 0.84f }.Line(stem, true, o.ToArray());

            var gArc = new List<Vector2>();
            PaintKit.Arc(gArc, V(0.43f, 0.5f), 0.31f, 0.4f, -40f, -338f, 36);
            glyphs['G'] = new Glyph { Advance = 0.88f }
                .Line(stem, true, gArc.ToArray())
                .Line(0.12f, false, V(0.47f, 0.6f), V(0.82f, 0.6f))
                .Line(0.18f, false, V(0.72f, 0.56f), V(0.72f, 0.94f))
                .Line(0.08f, false, V(0.7f, 0.06f), V(0.7f, 0.34f));

            var sPath = new List<Vector2>();
            PaintKit.Arc(sPath, V(0.39f, 0.285f), 0.25f, 0.195f, -25f, -270f, 22);
            PaintKit.Arc(sPath, V(0.41f, 0.705f), 0.265f, 0.215f, -90f, 155f, 24);
            glyphs['S'] = new Glyph { Advance = 0.8f }
                .Line(0.18f, true, sPath.ToArray())
                .Line(0.08f, false, V(0.63f, 0.06f), V(0.63f, 0.32f))
                .Line(0.08f, false, V(0.16f, 0.68f), V(0.16f, 0.95f));
        }
    }
}
