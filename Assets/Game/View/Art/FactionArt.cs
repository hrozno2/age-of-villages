using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The four factions' marks and colour pairs, drawn in code (no images), for any UI Toolkit panel: the front end's
    /// faction cards and loading screen, the HUD and the campaign map. Ids are the roadmap's: compact, saints, kin and
    /// dominion; any other id gets a plain neutral ring. Use <see cref="FactionEmblem"/> as an element, or
    /// <see cref="Draw"/> inside your own generateVisualContent.
    /// </summary>
    public static class FactionArt
    {
        public const string Compact = "compact", Saints = "saints", Kin = "kin", Dominion = "dominion";
        /// <summary>The campaign's fifth power, the Elder Pact: not a faction a town can be, only colours for the campaign map.</summary>
        public const string Elder = "elder";
        /// <summary>Two more logos for a player's own outfit (look only, see <see cref="Banners"/>).</summary>
        public const string Horseshoe = "horseshoe", Cactus = "cactus";

        /// <summary>The roadmap's four faction ids, in their fixed order.</summary>
        public static readonly string[] Ids = { Compact, Saints, Kin, Dominion };

        /// <summary>A faction's colour pair: the field (Primary), the mark (Secondary), and a dark ink for outlines.</summary>
        public struct Colours
        {
            public Color Primary, Secondary, Ink;
        }

        static Color Hex(int rgb) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f); }

        static readonly Colours CompactColours = new Colours { Primary = Hex(0x2F4D6E), Secondary = Hex(0xEADCB4), Ink = Hex(0x121F2E) };
        static readonly Colours SaintsColours = new Colours { Primary = Hex(0x93401E), Secondary = Hex(0x74B8A6), Ink = Hex(0x33140A) };
        static readonly Colours KinColours = new Colours { Primary = Hex(0xD49B3C), Secondary = Hex(0x3D2F6E), Ink = Hex(0x2B1D06) };
        static readonly Colours DominionColours = new Colours { Primary = Hex(0x611B24), Secondary = Hex(0xD7B155), Ink = Hex(0x26090D) };
        static readonly Colours ElderColours = new Colours { Primary = Hex(0x3B2A5C), Secondary = Hex(0xBFE3EE), Ink = Hex(0x150D24) };
        static readonly Colours HorseshoeColours = new Colours { Primary = Hex(0x3E5B3A), Secondary = Hex(0xE2C27A), Ink = Hex(0x15200F) };
        static readonly Colours CactusColours = new Colours { Primary = Hex(0xB86A3C), Secondary = Hex(0x2F6B4A), Ink = Hex(0x3A1C0B) };
        static readonly Colours NeutralColours = new Colours { Primary = Hex(0x6B5A44), Secondary = Hex(0xD9C9A0), Ink = Hex(0x241A10) };

        public static Colours Of(string id)
        {
            switch (id)
            {
                case Compact: return CompactColours;
                case Saints: return SaintsColours;
                case Kin: return KinColours;
                case Dominion: return DominionColours;
                case Elder: return ElderColours;
                case Horseshoe: return HorseshoeColours;
                case Cactus: return CactusColours;
                default: return NeutralColours;
            }
        }

        /// <summary>Draws the faction's mark to fill the largest square that fits in <paramref name="r"/>.</summary>
        public static void Draw(Painter2D p, string id, Rect r, float alpha = 1f)
        {
            float s = Mathf.Min(r.width, r.height);
            if (float.IsNaN(s) || s < 2f) return;
            var o = new Vector2(r.x + (r.width - s) * 0.5f, r.y + (r.height - s) * 0.5f);
            var c = Of(id);
            if (alpha < 1f) { c.Primary.a = alpha; c.Secondary.a = alpha; c.Ink.a = alpha; }
            var k = new Pen(p, o, s);
            p.lineJoin = LineJoin.Round;
            switch (id)
            {
                case Compact: DrawCompact(k, c); break;
                case Saints: DrawSaints(k, c); break;
                case Kin: DrawKin(k, c); break;
                case Dominion: DrawDominion(k, c); break;
                case Horseshoe: DrawHorseshoe(k, c); break;
                case Cactus: DrawCactus(k, c); break;
                default: DrawNeutral(k, c); break;
            }
        }

        // Homesteaders and lawmen: a shield with a roof over a five-point star.
        static void DrawCompact(Pen k, Colours c)
        {
            var shield = new List<Vector2> { new Vector2(0.14f, 0.1f), new Vector2(0.86f, 0.1f), new Vector2(0.86f, 0.5f) };
            PaintKit.Quad(shield, new Vector2(0.86f, 0.5f), new Vector2(0.86f, 0.8f), new Vector2(0.5f, 0.95f), 10);
            PaintKit.Quad(shield, new Vector2(0.5f, 0.95f), new Vector2(0.14f, 0.8f), new Vector2(0.14f, 0.5f), 10);
            k.Shape(shield, c.Primary, c.Ink, 0.06f);
            k.Outline(PaintKit.Inset(shield, new Vector2(0.5f, 0.5f), 0.86f), c.Secondary, 0.03f);
            k.Line(c.Secondary, 0.07f, new Vector2(0.28f, 0.38f), new Vector2(0.5f, 0.22f), new Vector2(0.72f, 0.38f));
            k.Fill(PaintKit.Star(new Vector2(0.5f, 0.6f), 0.2f, 0.085f, 5, -90f), c.Secondary);
        }

        // Salvagers of the First Landing: a gear with a landing spire and its halo.
        static void DrawSaints(Pen k, Colours c)
        {
            var center = new Vector2(0.5f, 0.5f);
            k.Shape(PaintKit.Gear(center, 0.47f, 0.39f, 12), c.Primary, c.Ink, 0.05f);
            k.Shape(PaintKit.Circle(center, 0.29f, 32), Color.Lerp(c.Ink, c.Primary, 0.25f), c.Secondary, 0.03f);
            k.Fill(new List<Vector2> { new Vector2(0.5f, 0.27f), new Vector2(0.585f, 0.64f), new Vector2(0.415f, 0.64f) }, c.Secondary);
            k.Line(c.Secondary, 0.04f, new Vector2(0.44f, 0.6f), new Vector2(0.35f, 0.72f));
            k.Line(c.Secondary, 0.04f, new Vector2(0.56f, 0.6f), new Vector2(0.65f, 0.72f));
            k.Line(c.Secondary, 0.035f, new Vector2(0.32f, 0.73f), new Vector2(0.68f, 0.73f));
            k.Outline(PaintKit.Ellipse(new Vector2(0.5f, 0.24f), 0.12f, 0.035f, 24), c.Secondary, 0.025f);
        }

        // Riders of the deep desert: a tent arch over a sun and two dunes.
        static void DrawKin(Pen k, Colours c)
        {
            var arch = new List<Vector2> { new Vector2(0.12f, 0.92f), new Vector2(0.12f, 0.55f) };
            PaintKit.Quad(arch, new Vector2(0.12f, 0.55f), new Vector2(0.14f, 0.18f), new Vector2(0.5f, 0.05f), 10);
            PaintKit.Quad(arch, new Vector2(0.5f, 0.05f), new Vector2(0.86f, 0.18f), new Vector2(0.88f, 0.55f), 10);
            arch.Add(new Vector2(0.88f, 0.92f));
            k.Shape(arch, c.Primary, c.Ink, 0.06f);
            var sun = new Vector2(0.5f, 0.43f);
            k.Fill(PaintKit.Circle(sun, 0.13f, 28), c.Secondary);
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f - 90f) * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                if (d.y > 0.5f) continue; // the dunes cover the lower rays
                k.Line(c.Secondary, 0.03f, sun + d * 0.17f, sun + d * 0.235f);
            }
            k.Fill(Dune(0.66f, 0.05f, 0.4f), Color.Lerp(c.Secondary, c.Primary, 0.45f));
            k.Fill(Dune(0.76f, 0.045f, 1.7f), c.Secondary);
        }

        static List<Vector2> Dune(float y, float amp, float phase)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i <= 16; i++)
            {
                float x = Mathf.Lerp(0.15f, 0.85f, i / 16f);
                pts.Add(new Vector2(x, y + Mathf.Sin(x * 9f + phase) * amp));
            }
            pts.Add(new Vector2(0.85f, 0.89f));
            pts.Add(new Vector2(0.15f, 0.89f));
            return pts;
        }

        // The steam-and-rail company: an octagon with a winged driving wheel.
        static void DrawDominion(Pen k, Colours c)
        {
            var center = new Vector2(0.5f, 0.5f);
            k.Shape(PaintKit.Circle(center, 0.47f, 8, 22.5f), c.Primary, c.Ink, 0.05f);
            k.Outline(PaintKit.Circle(center, 0.4f, 8, 22.5f), c.Secondary, 0.025f);
            var hub = new Vector2(0.5f, 0.54f);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.47f + i * 0.08f, len = 0.2f - i * 0.045f;
                k.Line(c.Secondary, 0.045f, new Vector2(0.31f, y), new Vector2(0.31f - len, y - 0.03f));
                k.Line(c.Secondary, 0.045f, new Vector2(0.69f, y), new Vector2(0.69f + len, y - 0.03f));
            }
            k.Outline(PaintKit.Circle(hub, 0.18f, 28), c.Secondary, 0.05f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                k.Line(c.Secondary, 0.025f, hub + d * 0.04f, hub + d * 0.17f);
            }
            k.Fill(PaintKit.Circle(hub, 0.05f, 16), c.Secondary);
            k.Line(c.Secondary, 0.045f, new Vector2(0.38f, 0.27f), new Vector2(0.5f, 0.19f), new Vector2(0.62f, 0.27f));
        }

        // A round badge with a horseshoe, open end up, and its nail holes.
        static void DrawHorseshoe(Pen k, Colours c)
        {
            var center = new Vector2(0.5f, 0.5f);
            k.Shape(PaintKit.Circle(center, 0.46f, 32), c.Primary, c.Ink, 0.05f);
            var shoe = new List<Vector2>();
            PaintKit.Arc(shoe, new Vector2(0.5f, 0.5f), 0.25f, 0.27f, -60f, 240f, 24);
            k.Line(c.Secondary, 0.11f, shoe.ToArray());
            for (int i = 0; i < 6; i++)
            {
                float a = (-30f + i * 48f) * Mathf.Deg2Rad;
                k.Fill(PaintKit.Circle(center + new Vector2(Mathf.Cos(a) * 0.25f, Mathf.Sin(a) * 0.27f), 0.018f, 8), c.Ink);
            }
        }

        // A sunset disc with a saguaro standing in front of it.
        static void DrawCactus(Pen k, Colours c)
        {
            var center = new Vector2(0.5f, 0.5f);
            k.Shape(PaintKit.Circle(center, 0.46f, 32), c.Primary, c.Ink, 0.05f);
            k.Fill(PaintKit.Circle(new Vector2(0.5f, 0.42f), 0.22f, 28), Color.Lerp(c.Primary, Color.white, 0.35f));
            k.Line(c.Secondary, 0.11f, new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.22f));
            k.Line(c.Secondary, 0.08f, new Vector2(0.5f, 0.6f), new Vector2(0.33f, 0.6f), new Vector2(0.33f, 0.4f));
            k.Line(c.Secondary, 0.08f, new Vector2(0.5f, 0.52f), new Vector2(0.67f, 0.52f), new Vector2(0.67f, 0.32f));
            k.Line(c.Ink, 0.04f, new Vector2(0.2f, 0.82f), new Vector2(0.8f, 0.82f));
        }

        static void DrawNeutral(Pen k, Colours c)
        {
            var center = new Vector2(0.5f, 0.5f);
            k.Shape(PaintKit.Circle(center, 0.44f, 32), c.Primary, c.Ink, 0.05f);
            k.Line(c.Secondary, 0.07f, new Vector2(0.3f, 0.5f), new Vector2(0.7f, 0.5f));
        }

        // Shapes in the unit square, scaled into the emblem's square.
        struct Pen
        {
            readonly Painter2D p;
            readonly Vector2 o;
            readonly float s;

            public Pen(Painter2D p, Vector2 o, float s) { this.p = p; this.o = o; this.s = s; }

            Vector2 At(Vector2 v) { return o + v * s; }

            void Path(List<Vector2> pts, bool close)
            {
                p.BeginPath();
                p.MoveTo(At(pts[0]));
                for (int i = 1; i < pts.Count; i++) p.LineTo(At(pts[i]));
                if (close) p.ClosePath();
            }

            public void Fill(List<Vector2> pts, Color fill)
            {
                p.fillColor = fill;
                Path(pts, true);
                p.Fill();
            }

            public void Shape(List<Vector2> pts, Color fill, Color edge, float width)
            {
                p.strokeColor = edge;
                p.lineWidth = width * s;
                Path(pts, true);
                p.Stroke();
                Fill(pts, fill);
            }

            public void Outline(List<Vector2> pts, Color edge, float width)
            {
                p.strokeColor = edge;
                p.lineWidth = width * s;
                Path(pts, true);
                p.Stroke();
            }

            public void Line(Color edge, float width, params Vector2[] pts)
            {
                p.strokeColor = edge;
                p.lineWidth = width * s;
                p.lineCap = LineCap.Round;
                p.BeginPath();
                p.MoveTo(At(pts[0]));
                for (int i = 1; i < pts.Length; i++) p.LineTo(At(pts[i]));
                p.Stroke();
                p.lineCap = LineCap.Butt;
            }
        }
    }

    /// <summary>Point lists for Painter2D shapes (circles, ellipses, stars, gears, curves), shared by the code-drawn art.</summary>
    public static class PaintKit
    {
        public static List<Vector2> Circle(Vector2 c, float r, int sides, float startDeg = -90f)
        {
            return Ellipse(c, r, r, sides, startDeg);
        }

        public static List<Vector2> Ellipse(Vector2 c, float rx, float ry, int sides, float startDeg = -90f)
        {
            var pts = new List<Vector2>(sides);
            for (int i = 0; i < sides; i++)
            {
                float a = (startDeg + i * 360f / sides) * Mathf.Deg2Rad;
                pts.Add(c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry));
            }
            return pts;
        }

        /// <summary>Points along an elliptical arc from <paramref name="fromDeg"/> to <paramref name="toDeg"/> (screen angles, y down).</summary>
        public static void Arc(List<Vector2> pts, Vector2 c, float rx, float ry, float fromDeg, float toDeg, int steps)
        {
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, i / (float)steps) * Mathf.Deg2Rad;
                pts.Add(c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry));
            }
        }

        public static List<Vector2> Star(Vector2 c, float outer, float inner, int points, float startDeg)
        {
            var pts = new List<Vector2>(points * 2);
            for (int i = 0; i < points * 2; i++)
            {
                float a = (startDeg + i * 180f / points) * Mathf.Deg2Rad;
                float r = i % 2 == 0 ? outer : inner;
                pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            return pts;
        }

        public static List<Vector2> Gear(Vector2 c, float outer, float inner, int teeth)
        {
            var pts = new List<Vector2>(teeth * 4);
            float step = 360f / teeth;
            for (int i = 0; i < teeth; i++)
            {
                float a = i * step - 90f;
                foreach (var f in new[] { -0.28f, -0.16f, 0.16f, 0.28f })
                {
                    float r = Mathf.Abs(f) < 0.2f ? outer : inner;
                    float rad = (a + f * step) * Mathf.Deg2Rad;
                    pts.Add(c + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * r);
                }
            }
            return pts;
        }

        /// <summary>Adds a quadratic curve's points after <paramref name="from"/> (which is assumed already in the list).</summary>
        public static void Quad(List<Vector2> pts, Vector2 from, Vector2 control, Vector2 to, int steps)
        {
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps, u = 1f - t;
                pts.Add(u * u * from + 2f * u * t * control + t * t * to);
            }
        }

        /// <summary>The shape scaled about <paramref name="c"/>.</summary>
        public static List<Vector2> Inset(List<Vector2> pts, Vector2 c, float scale)
        {
            var o = new List<Vector2>(pts.Count);
            foreach (var v in pts) o.Add(c + (v - c) * scale);
            return o;
        }
    }

    /// <summary>A faction's mark as an element: set <see cref="Faction"/> and give it a size.</summary>
    public sealed class FactionEmblem : VisualElement
    {
        string faction;
        float alpha = 1f;

        public FactionEmblem(string id)
        {
            faction = id;
            pickingMode = PickingMode.Ignore;
            AddToClassList("faction-emblem");
            generateVisualContent += ctx => FactionArt.Draw(ctx.painter2D, faction, contentRect, alpha);
        }

        public string Faction
        {
            get { return faction; }
            set { if (faction == value) return; faction = value; MarkDirtyRepaint(); }
        }

        /// <summary>1 for the full mark; less for a faded one (an unpicked choice).</summary>
        public float Alpha
        {
            get { return alpha; }
            set { if (Mathf.Approximately(alpha, value)) return; alpha = value; MarkDirtyRepaint(); }
        }
    }
}
