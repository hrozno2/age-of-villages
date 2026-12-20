using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>The campaign panel's small drawn signs: gold, food, regions, trail, relics, banner, dread.</summary>
    public sealed class CampaignIcon : VisualElement
    {
        readonly string key;

        public CampaignIcon(string key)
        {
            this.key = key;
            pickingMode = PickingMode.Ignore;
            AddToClassList("campaign-icon");
            generateVisualContent += Paint;
        }

        static readonly Color Ink = new Color(0.10f, 0.055f, 0.025f), Brass = new Color(0.85f, 0.66f, 0.30f), Light = new Color(0.98f, 0.87f, 0.58f), Cream = new Color(0.97f, 0.92f, 0.80f),
            Wheat = new Color(0.93f, 0.74f, 0.33f), Red = new Color(0.80f, 0.28f, 0.17f), Leaf = new Color(0.55f, 0.70f, 0.40f), Gem = new Color(0.42f, 0.76f, 0.78f), Dread = new Color(0.62f, 0.45f, 0.86f);

        void Paint(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width < 4f || r.height < 4f) return;
            float s = Mathf.Min(r.width, r.height) / 20f;
            var o = r.center - new Vector2(10f, 10f) * s;
            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            Vector2 P(float x, float y) { return o + new Vector2(x, y) * s; }
            void Poly(Color c, params float[] xy)
            {
                p.fillColor = c; p.strokeColor = Ink; p.lineWidth = 1.2f * s;
                p.BeginPath(); p.MoveTo(P(xy[0], xy[1]));
                for (int i = 2; i < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1]));
                p.ClosePath(); p.Fill(); p.Stroke();
            }
            void Line(Color c, float w, params float[] xy)
            {
                p.strokeColor = c; p.lineWidth = w * s;
                p.BeginPath(); p.MoveTo(P(xy[0], xy[1]));
                for (int i = 2; i < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1]));
                p.Stroke();
            }
            void Disc(Color c, float x, float y, float radius, bool edge = true)
            {
                p.fillColor = c; p.strokeColor = Ink; p.lineWidth = 1.2f * s;
                p.BeginPath(); p.Arc(P(x, y), radius * s, 0f, 360f); p.Fill(); if (edge) p.Stroke();
            }
            switch (key)
            {
                case "gold": // two coins
                    Disc(Brass, 7.5f, 12.5f, 5.8f); Disc(Light, 7.5f, 12.5f, 3.6f, false);
                    Disc(Brass, 13f, 7.5f, 5.8f); Disc(Light, 13f, 7.5f, 3.6f, false);
                    break;
                case "food": // an ear of wheat
                    Line(Leaf, 1.8f, 5f, 18.5f, 10f, 11f, 14.5f, 2.5f);
                    for (int k = 0; k < 4; k++)
                    {
                        float x = 7.6f + k * 2f, y = 13.6f - k * 2.9f;
                        Poly(Wheat, x, y, x - 4.4f, y - 1.6f, x - 3.4f, y - 4.4f, x + 0.6f, y - 2.6f);
                        Poly(Wheat, x, y, x + 4.6f, y + 0.6f, x + 5.2f, y - 2.4f, x + 1.4f, y - 2.8f);
                    }
                    break;
                case "regions": // a planted flag
                    Line(Cream, 1.8f, 5f, 18.5f, 5f, 1.5f);
                    Poly(Red, 5.6f, 2.5f, 17f, 4.5f, 13.4f, 7.6f, 17f, 11f, 5.6f, 11f);
                    break;
                case "trail": // a signpost
                    Line(Brass, 2.2f, 10f, 18.5f, 10f, 2f);
                    Poly(Cream, 4f, 3f, 14f, 3f, 17.5f, 5.5f, 14f, 8f, 4f, 8f);
                    Poly(Cream, 16f, 9.5f, 6f, 9.5f, 2.5f, 12f, 6f, 14.5f, 16f, 14.5f);
                    break;
                case "relics": // a cut stone
                    Poly(Gem, 5.5f, 4f, 14.5f, 4f, 18.5f, 9f, 10f, 18f, 1.5f, 9f);
                    Line(Ink, 1f, 1.5f, 9f, 18.5f, 9f); Line(Ink, 1f, 7f, 9f, 10f, 18f, 13f, 9f, 10f, 4f, 7f, 9f);
                    break;
                case "banner": // a hanging banner
                    Line(Brass, 2f, 2.5f, 3f, 17.5f, 3f);
                    Poly(Red, 4.5f, 3.6f, 15.5f, 3.6f, 15.5f, 17.5f, 10f, 13.8f, 4.5f, 17.5f);
                    Disc(Light, 10f, 8.4f, 2.2f, false);
                    break;
                default: // dread: an eye
                    Poly(Dread, 1.5f, 10f, 6f, 5.4f, 14f, 5.4f, 18.5f, 10f, 14f, 14.6f, 6f, 14.6f);
                    Disc(Cream, 10f, 10f, 3.2f); Disc(Ink, 10f, 10f, 1.4f, false);
                    break;
            }
        }
    }

    /// <summary>The odds of an attack as a bar with a brass needle: red at the left, green at the right, a notch at even.</summary>
    public sealed class OddsMeter : VisualElement
    {
        readonly float value;

        /// <summary>The share filled, 0 to 1.</summary>
        public float Value { get { return value; } }

        public OddsMeter(float value)
        {
            this.value = Mathf.Clamp01(value);
            pickingMode = PickingMode.Ignore;
            AddToClassList("campaign-odds__meter");
            generateVisualContent += Paint;
        }

        static Color At(float t)
        {
            var bad = new Color(0.80f, 0.23f, 0.15f); var even = new Color(0.90f, 0.69f, 0.25f); var good = new Color(0.43f, 0.68f, 0.30f);
            return t < 0.5f ? Color.Lerp(bad, even, t * 2f) : Color.Lerp(even, good, t * 2f - 1f);
        }

        void Paint(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width < 10f || r.height < 8f) return;
            float top = 3f, bottom = r.height - 3f, w = r.width;
            MeshBits.Quad(ctx, new Rect(0f, top, w, bottom - top), Color.black, Color.black, Color.black, Color.black);
            const int parts = 20;
            for (int k = 0; k < parts; k++)
            {
                float a = k / (float)parts, b = (k + 1) / (float)parts;
                float dim = a < value ? 1f : 0.26f;
                Color ca = At(a) * dim, cb = At(b) * dim; ca.a = cb.a = 1f;
                MeshBits.Quad(ctx, new Rect(1f + (w - 2f) * a, top + 1f, (w - 2f) * (b - a), bottom - top - 2f), ca * 1.12f, cb * 1.12f, cb * 0.78f, ca * 0.78f);
            }
            var p = ctx.painter2D;
            p.lineWidth = 1f; p.strokeColor = new Color(0f, 0f, 0f, 0.65f);
            for (int k = 1; k < 4; k++) { float x = Mathf.Round(w * k / 4f) + 0.5f; p.BeginPath(); p.MoveTo(new Vector2(x, k == 2 ? top : bottom - 5f)); p.LineTo(new Vector2(x, bottom)); p.Stroke(); }
            float n = Mathf.Clamp(w * value, 5f, w - 5f);
            p.lineJoin = LineJoin.Round; p.lineWidth = 1.4f; p.strokeColor = new Color(0.10f, 0.055f, 0.025f); p.fillColor = new Color(0.98f, 0.87f, 0.58f);
            p.BeginPath(); p.MoveTo(new Vector2(n - 4.5f, 0.5f)); p.LineTo(new Vector2(n + 4.5f, 0.5f)); p.LineTo(new Vector2(n + 1.2f, 8f)); p.LineTo(new Vector2(n + 1.2f, r.height - 0.5f));
            p.LineTo(new Vector2(n - 1.2f, r.height - 0.5f)); p.LineTo(new Vector2(n - 1.2f, 8f)); p.ClosePath(); p.Fill(); p.Stroke();
        }
    }

    /// <summary>The shade a wooden frame throws on what lies inside it: darkest at the top and left, gone by the middle.</summary>
    public sealed class InnerShade : VisualElement
    {
        public InnerShade()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("campaign-inner-shade");
            generateVisualContent += ctx =>
            {
                var r = contentRect;
                if (float.IsNaN(r.width) || r.width < 80f || r.height < 80f) return;
                Color dark = new Color(0.04f, 0.02f, 0.01f, 0.78f), clear = new Color(0.04f, 0.02f, 0.01f, 0f), soft = new Color(0.04f, 0.02f, 0.01f, 0.30f);
                MeshBits.Quad(ctx, new Rect(0f, 0f, r.width, 22f), dark, dark, clear, clear);
                MeshBits.Quad(ctx, new Rect(0f, 0f, 18f, r.height), dark, clear, clear, dark);
                MeshBits.Quad(ctx, new Rect(r.width - 12f, 0f, 12f, r.height), clear, dark, dark, clear);
                MeshBits.Quad(ctx, new Rect(0f, r.height - 10f, r.width, 10f), clear, clear, dark, dark);
                // A wider, gentler darkening towards the edges.
                MeshBits.Quad(ctx, new Rect(0f, 0f, r.width * 0.16f, r.height), soft, clear, clear, soft);
                MeshBits.Quad(ctx, new Rect(r.width * 0.84f, 0f, r.width * 0.16f, r.height), clear, soft, soft, clear);
                MeshBits.Quad(ctx, new Rect(0f, r.height * 0.86f, r.width, r.height * 0.14f), clear, clear, soft, soft);
            };
        }
    }

    static class MeshBits
    {
        /// <summary>One rectangle with a colour in each corner: top left, top right, bottom right, bottom left.</summary>
        public static void Quad(MeshGenerationContext ctx, Rect r, Color a, Color b, Color c, Color d)
        {
            var m = ctx.Allocate(4, 6);
            m.SetNextVertex(new Vertex { position = new Vector3(r.xMin, r.yMin, Vertex.nearZ), tint = a });
            m.SetNextVertex(new Vertex { position = new Vector3(r.xMax, r.yMin, Vertex.nearZ), tint = b });
            m.SetNextVertex(new Vertex { position = new Vector3(r.xMax, r.yMax, Vertex.nearZ), tint = c });
            m.SetNextVertex(new Vertex { position = new Vector3(r.xMin, r.yMax, Vertex.nearZ), tint = d });
            m.SetNextIndex(0); m.SetNextIndex(1); m.SetNextIndex(2); m.SetNextIndex(0); m.SetNextIndex(2); m.SetNextIndex(3);
        }
    }
}
