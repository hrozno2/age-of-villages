using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // What the war table draws with the vector painter: the plates, the trails, the rivals' marches, the compass and
    // the legend's swatches. Each runs only when its element is marked for a repaint.
    public sealed partial class CampaignMapView
    {
        static readonly Color InkColour = new Color(0.16f, 0.10f, 0.05f, 1f);
        static readonly Color BrassLight = new Color(0.96f, 0.84f, 0.50f, 1f);
        static readonly Color BrassDark = new Color(0.50f, 0.36f, 0.13f, 1f);
        static readonly Color Cream = new Color(0.96f, 0.91f, 0.80f, 1f);
        static readonly Color Oxblood = new Color(0.62f, 0.13f, 0.09f, 1f);
        static readonly Color BlankDisc = new Color(0.83f, 0.76f, 0.60f, 1f);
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
            bool mine = owner == me, hidden = owner < 0 && t.Unknown && !game.IsDiscovered(i);
            bool near = selected >= 0 && i != selected && System.Array.IndexOf(defs.Territories[selected].Links, i) >= 0;
            var c = box.center;
            float r = t.Capital ? 14.5f : 12.5f;
            float outer = mine ? r + 3f : owner >= 0 ? r + 1.5f : r;

            // Picked: a white halo; a neighbour of the picked region: a brass one.
            if (i == selected) { Disc(p, c, outer + 5f, new Color(1f, 1f, 1f, 0.9f)); Ring(p, c, outer + 5f, InkColour, 1.2f); }
            else if (near) Disc(p, c, outer + 3.5f, new Color(BrassLight.r, BrassLight.g, BrassLight.b, 0.85f));

            Disc(p, c + new Vector2(1f, 2f), outer + 0.5f, new Color(0f, 0f, 0f, 0.35f));
            if (owner >= 0)
            {
                string id = defs.Factions[owner].Id;
                var colours = FactionArt.Of(id);
                // The player's plate wears a bright brass ring; a rival's wears its own dark ink.
                Disc(p, c, outer, mine ? BrassLight : colours.Ink);
                Ring(p, c, outer, InkColour, 1.4f);
                if (mine) Ring(p, c, outer - 1.6f, BrassDark, 0.8f);
                Disc(p, c, r, (Color)CampaignMapGround.Tint(id));
                float s = r * 1.62f;
                FactionArt.Draw(p, id, new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s));
            }
            else
            {
                // Nobody's: a pale disc in a dashed ring, a question mark while the land is still unknown.
                Disc(p, c, r, hidden ? HiddenDisc : BlankDisc);
                p.strokeColor = InkColour; p.lineWidth = 1.7f; p.lineCap = LineCap.Butt;
                for (int k = 0; k < 10; k++) { p.BeginPath(); p.Arc(c, r, k * 36f, k * 36f + 21f); p.Stroke(); }
                p.lineCap = LineCap.Round;
                if (hidden)
                {
                    p.strokeColor = InkColour; p.lineWidth = 2.3f;
                    p.BeginPath(); p.Arc(c + new Vector2(0f, -2.6f), 3.6f, 180f, 400f); p.LineTo(c + new Vector2(0f, 2.4f)); p.Stroke();
                    Disc(p, c + new Vector2(0f, 6.2f), 1.5f, InkColour);
                }
                else
                {
                    var d = new List<Vector2> { c + new Vector2(0f, -4.2f), c + new Vector2(4.2f, 0f), c + new Vector2(0f, 4.2f), c + new Vector2(-4.2f, 0f) };
                    Shape(p, d, new Color(0.42f, 0.33f, 0.22f, 1f), InkColour, 0f);
                }
            }

            // A capital carries a star over its plate.
            if (t.Capital)
                Shape(p, PaintKit.Star(c + new Vector2(0f, -outer - 1.5f), 7.2f, 3.1f, 5, -90f), BrassLight, InkColour, 1.2f);

            // The player's land flies a flag.
            if (mine)
            {
                var foot = c + new Vector2(outer * 0.72f, -outer * 0.62f);
                var head = foot + new Vector2(0f, -12f);
                Stroke(p, foot, head, InkColour, 1.8f);
                var flag = new List<Vector2> { head, head + new Vector2(9.5f, 2.6f), head + new Vector2(0f, 5.6f) };
                Shape(p, flag, (Color)CampaignMapGround.Tint(defs.Factions[me].Id), InkColour, 1.1f);
            }

            // Forts: one brass stud a level, under the plate.
            int fort = game.FortLevel(i);
            for (int k = 0; k < fort && k < 3; k++)
            {
                var at = c + new Vector2((k - (Mathf.Min(fort, 3) - 1) * 0.5f) * 6.5f, outer + 2.5f);
                Disc(p, at, 2.6f, InkColour);
                Disc(p, at, 1.7f, BrassLight);
            }

            if (owner != me && game.SpineLocked(i, out _))
            {
                // Sealed: a padlock.
                var at = c + new Vector2(-outer * 0.78f, outer * 0.72f);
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
                var at = c + new Vector2(outer * 0.78f, outer * 0.72f);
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
            Disc(p, c, 10.5f, mine ? BrassLight : FactionArt.Of(id).Ink);
            Ring(p, c, 10.5f, InkColour, 1.2f);
            Disc(p, c, mine ? 7.8f : 9f, (Color)CampaignMapGround.Tint(id));
        }

        // ---------------- Trails ----------------

        Vector2 At(Rect r, int i)
        {
            var t = defs.Territories[i];
            return new Vector2(r.x + r.width * t.X / 100f, r.y + r.height * t.Y / 100f);
        }

        static void Dashes(Painter2D p, Vector2 a, Vector2 b, float trim, float dash, float gap)
        {
            float len = Vector2.Distance(a, b);
            if (len < trim * 2f + 2f) return;
            var d = (b - a) / len;
            for (float s = trim; s < len - trim; s += dash + gap)
            {
                float e = Mathf.Min(s + dash, len - trim);
                p.BeginPath(); p.MoveTo(a + d * s); p.LineTo(a + d * e); p.Stroke();
            }
        }

        void PaintTrails(MeshGenerationContext ctx)
        {
            var r = trails.contentRect;
            if (float.IsNaN(r.width) || r.width < 2f || r.height < 2f) return;
            var p = ctx.painter2D;
            p.lineCap = LineCap.Butt;
            int n = defs.Territories.Count, me = game.Player;
            // Every trail: dashed wagon ruts in faded ink.
            p.strokeColor = new Color(0.20f, 0.13f, 0.07f, 0.55f);
            p.lineWidth = 1.7f;
            for (int i = 0; i < n; i++)
                foreach (int k in defs.Territories[i].Links)
                    if (k > i) Dashes(p, At(r, i), At(r, k), 15f, 5f, 4f);

            // The roads to war: from the player's land to each region in reach this turn.
            // Thin, so nine of them do not bury the map; the picked one below is the loud one.
            p.strokeColor = new Color(Oxblood.r, Oxblood.g, Oxblood.b, 0.9f);
            p.lineWidth = 2.2f;
            for (int i = 0; i < n; i++)
            {
                if (!canAttack[i] || i == selected) continue;
                foreach (int k in defs.Territories[i].Links)
                    if (game.Owner(k) == me) Dashes(p, At(r, k), At(r, i), 16f, 6f, 5f);
            }

            // The picked region's own trails, in brass.
            if (selected < 0) return;
            for (int pass = 0; pass < 2; pass++)
            {
                p.strokeColor = pass == 0 ? InkColour : BrassLight;
                p.lineWidth = pass == 0 ? 5.5f : 3f;
                foreach (int k in defs.Territories[selected].Links)
                {
                    if (canAttack[selected] && game.Owner(k) == me) continue; // that one stays a road to war
                    Dashes(p, At(r, selected), At(r, k), 16f, 9f, 4f);
                }
            }
            if (!canAttack[selected]) return;
            // And the way in, if it can be attacked: a solid red road with an arrowhead.
            foreach (int k in defs.Territories[selected].Links)
            {
                if (game.Owner(k) != me) continue;
                Arrow(p, At(r, k), At(r, selected), Oxblood, 0f);
            }
        }

        // An arrow from one plate to another, stopping short of both, bowed sideways by a share of its length.
        static void Arrow(Painter2D p, Vector2 a, Vector2 b, Color colour, float bow)
        {
            float len = Vector2.Distance(a, b);
            if (len < 36f) return;
            var d = (b - a) / len;
            var side = new Vector2(-d.y, d.x);
            // Neighbours that sit close together leave little room: the arrow starts and ends nearer the plates.
            float trim = len < 80f ? 11f : 17f;
            var from = a + d * trim;
            var tip = b - d * (trim + 2f);
            var mid = (from + tip) * 0.5f + side * (len * bow);
            var back = (tip - mid).normalized;
            var across = new Vector2(-back.y, back.x);
            var neck = tip - back * (len < 80f ? 7f : 11f);
            p.lineCap = LineCap.Round;
            for (int pass = 0; pass < 2; pass++)
            {
                p.strokeColor = pass == 0 ? Cream : colour;
                p.lineWidth = pass == 0 ? 7f : 4f;
                p.BeginPath(); p.MoveTo(from); p.QuadraticCurveTo(mid, neck); p.Stroke();
            }
            p.BeginPath();
            p.MoveTo(tip); p.LineTo(neck + across * 7.5f); p.LineTo(neck - across * 7.5f); p.ClosePath();
            p.fillColor = colour; p.Fill();
            p.strokeColor = Cream; p.lineWidth = 1.4f; p.Stroke();
            p.lineCap = LineCap.Butt;
        }

        // The rivals' marches of the turn just ended, each in its faction's colour.
        void PaintMoves(MeshGenerationContext ctx)
        {
            var r = moves.contentRect;
            if (moveList.Count == 0 || float.IsNaN(r.width) || r.width < 2f) return;
            var p = ctx.painter2D;
            for (int i = 0; i < moveList.Count; i++)
            {
                var m = moveList[i];
                if (m.From < 0 || m.To < 0 || m.Faction < 0) continue;
                Arrow(p, At(r, m.From), At(r, m.To), (Color)CampaignMapGround.Tint(defs.Factions[m.Faction].Id), 0.14f);
            }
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
