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

        void PaintPlate(MeshGenerationContext ctx, int i)
        {
            var box = plates[i].contentRect;
            if (float.IsNaN(box.width) || box.width < 8f) return;
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            var t = defs.Territories[i];
            int owner = game.Owner(i), me = game.Player;
            var c = box.center;

            if (hiddenOf(i))
            {
                // A question mark on the clouds.
                p.lineWidth = 6.5f; p.strokeColor = new Color(1f, 0.98f, 0.92f, 0.9f);
                for (int pass = 0; pass < 2; pass++)
                {
                    p.BeginPath(); p.Arc(c + new Vector2(0f, -4.6f), 6.2f, 180f, 400f); p.LineTo(c + new Vector2(0f, 4.6f)); p.Stroke();
                    Disc(p, c + new Vector2(0f, 11f), pass == 0 ? 4.4f : 2.6f, p.strokeColor);
                    p.lineWidth = 3.4f; p.strokeColor = InkColour;
                }
            }

            // Forts: one brass stud a level, under the town.
            int fort = game.FortLevel(i);
            for (int k = 0; k < fort && k < 3; k++)
            {
                var at = c + new Vector2((k - (Mathf.Min(fort, 3) - 1) * 0.5f) * 8f, 12.5f);
                Disc(p, at, 3.4f, InkColour);
                Disc(p, at, 2.3f, BrassLight);
            }

            // A capital carries a star beside its town.
            if (t.Capital) Shape(p, PaintKit.Star(c + new Vector2(-15f, 4f), 7.2f, 3.1f, 5, -90f), BrassLight, InkColour, 1.2f);

            if (owner != me && game.SpineLocked(i, out _))
            {
                // Sealed: a padlock.
                var at = c + new Vector2(14f, 9f);
                Disc(p, at, 6.8f, InkColour);
                p.strokeColor = Cream; p.lineWidth = 1.4f;
                p.BeginPath(); p.Arc(at + new Vector2(0f, -0.8f), 2.3f, 180f, 360f); p.Stroke();
                p.fillColor = Cream;
                p.BeginPath(); p.MoveTo(at + new Vector2(-3.2f, -0.8f)); p.LineTo(at + new Vector2(3.2f, -0.8f));
                p.LineTo(at + new Vector2(3.2f, 3.6f)); p.LineTo(at + new Vector2(-3.2f, 3.6f)); p.ClosePath(); p.Fill();
            }
            else if (canAttack[i])
            {
                // In reach this turn: a marksman's sight on a brass seal. (Crossed pistols on red read as a
                // "forbidden" cross at this size.)
                var at = c + new Vector2(14f, 9f);
                Disc(p, at, 8.4f, InkColour);
                Disc(p, at, 7.2f, BrassLight);
                Ring(p, at, 4.3f, InkColour, 1.3f);
                for (int k = 0; k < 4; k++)
                {
                    var dir = new Vector2(k == 0 ? 1f : k == 1 ? -1f : 0f, k == 2 ? 1f : k == 3 ? -1f : 0f);
                    Stroke(p, at + dir * 2.6f, at + dir * 6.6f, InkColour, 1.4f);
                }
                Disc(p, at, 1.3f, Oxblood);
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

        static void PaintCompass(MeshGenerationContext ctx)
        {
            var box = ctx.visualElement.contentRect;
            if (float.IsNaN(box.width) || box.width < 20f) return;
            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Miter;
            var c = new Vector2(box.center.x, box.center.y + 5f);
            float r = Mathf.Min(box.width, box.height) * 0.5f - 9f;
            var ink = new Color(InkColour.r, InkColour.g, InkColour.b, 0.8f);
            Ring(p, c, r * 0.62f, ink, 1.2f);
            Ring(p, c, r * 0.5f, ink, 0.7f);
            // Eight points: the four winds long, the four between them short; each half light, half dark.
            for (int k = 0; k < 8; k++)
            {
                bool main = (k & 1) == 0;
                float a = (k * 45f - 90f) * Mathf.Deg2Rad, len = main ? r : r * 0.55f, wide = main ? r * 0.17f : r * 0.12f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var s = new Vector2(-d.y, d.x);
                var tipAt = c + d * len;
                p.fillColor = new Color(BrassLight.r, BrassLight.g, BrassLight.b, 0.9f);
                p.BeginPath(); p.MoveTo(c); p.LineTo(c + (d + s) * wide); p.LineTo(tipAt); p.ClosePath(); p.Fill();
                p.fillColor = ink;
                p.BeginPath(); p.MoveTo(c); p.LineTo(c + (d - s) * wide); p.LineTo(tipAt); p.ClosePath(); p.Fill();
                p.strokeColor = ink; p.lineWidth = 0.8f;
                p.BeginPath(); p.MoveTo(c + (d + s) * wide); p.LineTo(tipAt); p.LineTo(c + (d - s) * wide); p.Stroke();
            }
            Disc(p, c, 2.2f, ink);
            // N, over the north point.
            var n = c + new Vector2(0f, -r - 7f);
            p.strokeColor = ink; p.lineWidth = 1.6f; p.lineJoin = LineJoin.Miter;
            p.BeginPath(); p.MoveTo(n + new Vector2(-3f, 4f)); p.LineTo(n + new Vector2(-3f, -4f)); p.LineTo(n + new Vector2(3f, 4f)); p.LineTo(n + new Vector2(3f, -4f)); p.Stroke();
        }
    }
}
