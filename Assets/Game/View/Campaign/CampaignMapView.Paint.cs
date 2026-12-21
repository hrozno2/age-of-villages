using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // What the war table draws with the vector painter: the marks on each region, the compass and
    // the legend's swatches. Each runs only when its element is marked for a repaint.
    public sealed partial class CampaignMapView
    {
        static readonly Color InkColour = new Color(0.16f, 0.10f, 0.05f, 1f);
        static readonly Color BrassLight = new Color(0.96f, 0.84f, 0.50f, 1f);
        static readonly Color BrassDark = new Color(0.50f, 0.36f, 0.13f, 1f);
        static readonly Color Cream = new Color(0.96f, 0.91f, 0.80f, 1f);
        static readonly Color Oxblood = new Color(0.62f, 0.13f, 0.09f, 1f);
        static readonly Color HiddenDisc = new Color(0.95f, 0.92f, 0.84f, 1f);

        static void Disc(Painter2D p, Vector2 c, float r, Color fill)
        {
            p.fillColor = fill;
            p.BeginPath(); p.Arc(c, r, 0f, 360f); p.Fill();
        }

        static void Ring(Painter2D p, Vector2 c, float r, Color stroke, float width)
        {
            p.strokeColor = stroke; p.lineWidth = width;
            p.BeginPath(); p.Arc(c, r, 0f, 360f); p.Stroke();
        }

        static void Shape(Painter2D p, List<Vector2> pts, Color fill, Color stroke, float width)
        {
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Count; i++) p.LineTo(pts[i]);
            p.ClosePath();
            p.fillColor = fill; p.Fill();
            if (width > 0f) { p.strokeColor = stroke; p.lineWidth = width; p.Stroke(); }
        }

        static void Stroke(Painter2D p, Vector2 a, Vector2 b, Color colour, float width)
        {
            p.strokeColor = colour; p.lineWidth = width;
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
        }

        // ---------------- A region's plate ----------------

        // The picked region: a brass ring lying round its town, with a point to each quarter.
        static void PaintRing(Painter2D p, Vector2 c)
        {
            const float rx = 37f, ry = 31f;
            Vector2 On(float degrees, float k) { float a = degrees * Mathf.Deg2Rad; return c + new Vector2(Mathf.Cos(a) * rx * k, Mathf.Sin(a) * ry * k); }
            for (int pass = 0; pass < 3; pass++)
            {
                p.lineWidth = pass == 0 ? 8.5f : pass == 1 ? 5.5f : 1.6f;
                p.strokeColor = pass == 0 ? new Color(0.10f, 0.055f, 0.025f, 0.85f) : pass == 1 ? new Color(0.78f, 0.58f, 0.24f) : new Color(1f, 0.92f, 0.66f);
                p.BeginPath(); p.MoveTo(On(0f, 1f));
                for (int k = 1; k <= 48; k++) p.LineTo(On(k * 7.5f, 1f));
                p.ClosePath(); p.Stroke();
            }
            for (int k = 0; k < 8; k++)
            {
                float a = k * 45f, far = k % 2 == 0 ? 1.42f : 1.22f;
                p.BeginPath(); p.MoveTo(On(a - 8f, 1.04f)); p.LineTo(On(a, far)); p.LineTo(On(a + 8f, 1.04f)); p.ClosePath();
                p.fillColor = new Color(0.93f, 0.76f, 0.40f); p.Fill();
                p.lineWidth = 1.2f; p.strokeColor = new Color(0.10f, 0.055f, 0.025f, 0.9f); p.Stroke();
            }
        }

        void PaintPlate(MeshGenerationContext ctx, int i)
        {
            var box = plates[i].contentRect;
            if (float.IsNaN(box.width) || box.width < 8f) return;
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            var t = defs.Territories[i];
            int owner = game.Owner(i), me = game.Player;
            var c = box.center;

            // Unknown land carries no town; if it can be attacked it still gets its gold ring, so the rings and the count agree.
            if (hiddenOf(i)) { if (canAttack[i]) { Ring(p, c, 11.5f, InkColour, 4.2f); Ring(p, c, 11.5f, new Color(1f, 0.80f, 0.30f), 2.4f); } return; }
            Color col = owner >= 0 ? (Color)WarTowns.Tint(defs.Factions[owner].Id) : Color.clear;
            Symbol(p, c, col, owner >= 0, t.Capital, canAttack[i], owner != me && game.SpineLocked(i, out _));
        }

        // Thin lines from the picked region to the lands next to it: gold where you can march, pale elsewhere.
        void PaintLinks(MeshGenerationContext ctx)
        {
            if (selected < 0 || selected >= spots.Length || table == null) return;
            var p = ctx.painter2D; p.lineCap = LineCap.Round;
            var a = spots[selected];
            foreach (int n in defs.Territories[selected].Links)
            {
                if (n < 0 || n >= spots.Length) continue;
                var b = spots[n]; var d = b - a; float len = d.magnitude;
                if (len < 30f) continue;
                d /= len;
                bool go = canAttack[n];
                p.strokeColor = go ? new Color(1f, 0.82f, 0.36f, 0.85f) : new Color(0.95f, 0.90f, 0.80f, 0.45f); p.lineWidth = go ? 2.2f : 1.4f;
                for (float t = 14f; t < len - 14f; t += 10f) { p.BeginPath(); p.MoveTo(a + d * t); p.LineTo(a + d * Mathf.Min(t + 6f, len - 14f)); p.Stroke(); }
            }
        }

        static void Hatched(Painter2D p, Rect r)
        {
            p.fillColor = new Color(0.30f, 0.27f, 0.23f); p.strokeColor = InkColour; p.lineWidth = 1.2f;
            p.BeginPath(); p.MoveTo(r.position); p.LineTo(new Vector2(r.xMax, r.y)); p.LineTo(r.max); p.LineTo(new Vector2(r.x, r.yMax)); p.ClosePath(); p.Fill(); p.Stroke();
            p.strokeColor = new Color(0.66f, 0.58f, 0.45f); p.lineWidth = 1.4f;
            for (float k = -r.height; k < r.width; k += 5f)
            {
                float x0 = Mathf.Max(r.x, r.x + k), x1 = Mathf.Min(r.xMax, r.x + k + r.height);
                p.BeginPath(); p.MoveTo(new Vector2(x0, r.yMax - (x0 - r.x - k))); p.LineTo(new Vector2(x1, r.yMax - (x1 - r.x - k))); p.Stroke();
            }
        }

        /// <summary>The map's one symbol: a town (filled in its holder's colour, hollow when nobody holds it), a star over
        /// it for a capital, a gold ring round it where you can attack, a padlock beside it where the way is shut.</summary>
        internal static void Symbol(Painter2D p, Vector2 c, Color fill, bool held, bool capital, bool attack, bool shut)
        {
            if (attack && !shut) { Ring(p, c, 11.5f, InkColour, 4.2f); Ring(p, c, 11.5f, new Color(1f, 0.80f, 0.30f), 2.4f); }
            // The town itself stands on the table; the map adds only what it cannot say.
            if (capital) Shape(p, PaintKit.Star(c + new Vector2(-15f, 2f), 6.4f, 2.7f, 5, -90f), BrassLight, InkColour, 1.3f);
            if (shut)
            {
                var at = c + new Vector2(10f, 5f);
                Disc(p, at, 5.6f, InkColour);
                p.strokeColor = Cream; p.lineWidth = 1.2f;
                p.BeginPath(); p.Arc(at + new Vector2(0f, -0.7f), 2f, 180f, 360f); p.Stroke();
                p.fillColor = Cream;
                p.BeginPath(); p.MoveTo(at + new Vector2(-2.7f, -0.7f)); p.LineTo(at + new Vector2(2.7f, -0.7f));
                p.LineTo(at + new Vector2(2.7f, 3f)); p.LineTo(at + new Vector2(-2.7f, 3f)); p.ClosePath(); p.Fill();
            }
        }

        // The legend's key: a small plate in the faction's colours, or the dashed blank of unheld land.
        void PaintSwatch(MeshGenerationContext ctx, int faction, bool mine)
        {
            var p = ctx.painter2D;
            var c = new Vector2(11f, 11f);
            if (faction < 0)
            {
                Disc(p, c, 8.5f, HiddenDisc);
                p.strokeColor = InkColour; p.lineWidth = 1.5f;
                for (int k = 0; k < 8; k++) { p.BeginPath(); p.Arc(c, 8.5f, k * 45f, k * 45f + 26f); p.Stroke(); }
                return;
            }
            string id = defs.Factions[faction].Id;
            // The same flag as on the table: its colour and its emblem.
            Disc(p, c, 10.5f, mine ? BrassLight : FactionArt.Of(id).Ink);
            Ring(p, c, 10.5f, InkColour, 1.2f);
            Disc(p, c, mine ? 8.6f : 9.4f, (Color)WarTowns.Tint(id));
            if (faction != game.Elder) FactionArt.Draw(p, id, new Rect(c.x - 7f, c.y - 7f, 14f, 14f));
        }

        // ---------------- The compass ----------------
    }
}
