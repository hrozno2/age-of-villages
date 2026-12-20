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

            if (i == selected) PaintRing(p, c);

            // One small mark a region: a dot in the holder's colour, a star for a capital; a padlock beside it when the
            // way is sealed, a brass ring round it when it can be attacked. Unknown land shows only a faint speck.
            if (hiddenOf(i)) { Disc(p, c, 3.2f, new Color(0.10f, 0.08f, 0.07f, 0.55f)); Disc(p, c, 2.2f, new Color(0.92f, 0.90f, 0.86f, 0.7f)); return; }
            Color col = owner >= 0 ? (Color)WarTowns.Tint(defs.Factions[owner].Id) : new Color(0.88f, 0.83f, 0.70f);
            bool shut = owner != me && game.SpineLocked(i, out _);
            if (canAttack[i] && !shut) { Ring(p, c, 10.5f, InkColour, 3.6f); Ring(p, c, 10.5f, BrassLight, 1.8f); }
            if (t.Capital) Shape(p, PaintKit.Star(c, 8.4f, 3.7f, 5, -90f), col, owner == me ? BrassLight : InkColour, 1.6f);
            else { Disc(p, c, 5.4f, owner == me ? BrassLight : InkColour); Disc(p, c, 4.0f, col); }
            if (shut)
            {
                var at = c + new Vector2(10f, -8f);
                Disc(p, at, 5.2f, InkColour);
                p.strokeColor = Cream; p.lineWidth = 1.1f;
                p.BeginPath(); p.Arc(at + new Vector2(0f, -0.6f), 1.8f, 180f, 360f); p.Stroke();
                p.fillColor = Cream;
                p.BeginPath(); p.MoveTo(at + new Vector2(-2.5f, -0.6f)); p.LineTo(at + new Vector2(2.5f, -0.6f));
                p.LineTo(at + new Vector2(2.5f, 2.8f)); p.LineTo(at + new Vector2(-2.5f, 2.8f)); p.ClosePath(); p.Fill();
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
