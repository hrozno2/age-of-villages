using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>A chip on a setup card: a short fact, good (1), bad (-1) or plain (0) for the player who picks it.</summary>
    public struct SetupChip
    {
        public string Text;
        public int Tone;
        public SetupChip(string text, int tone) { Text = text; Tone = tone; }
    }

    /// <summary>
    /// A people's portrait for its poster, drawn in code: a bust on a sepia plate, told apart by outline (a wide hat,
    /// long ears, tusks under a bowler, a beard under a fur cap). A race this file does not know gets the plain bust.
    /// </summary>
    public sealed class RaceBust : VisualElement
    {
        readonly string race;

        public RaceBust(string raceId)
        {
            race = raceId ?? "";
            pickingMode = PickingMode.Ignore;
            AddToClassList("sk-bust");
            generateVisualContent += Paint;
        }

        Rect box;

        Vector2 P(float x, float y) { return new Vector2(box.xMin + x * box.width, box.yMin + y * box.height); }

        void Poly(Painter2D p, Color c, params float[] xy)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(P(xy[0], xy[1]));
            for (int i = 2; i + 1 < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1]));
            p.ClosePath();
            p.Fill();
        }

        // Ancient Elves: white hair parted over the brow, a gold circlet with a star point, a blue stone, gold at the collar.
        void Circlet(Painter2D p, Color gold)
        {
            Poly(p, Palette.Snow, 0.325f, 0.46f, 0.335f, 0.35f, 0.42f, 0.28f, 0.5f, 0.27f, 0.5f, 0.31f, 0.40f, 0.36f);
            Poly(p, Palette.Snow, 0.675f, 0.46f, 0.665f, 0.35f, 0.58f, 0.28f, 0.5f, 0.27f, 0.5f, 0.31f, 0.60f, 0.36f);
            Poly(p, gold, 0.325f, 0.36f, 0.5f, 0.385f, 0.675f, 0.36f, 0.675f, 0.39f, 0.5f, 0.42f, 0.325f, 0.39f);
            Poly(p, gold, 0.46f, 0.39f, 0.5f, 0.20f, 0.54f, 0.39f);
            Poly(p, gold, 0.385f, 0.37f, 0.40f, 0.29f, 0.425f, 0.38f);
            Poly(p, gold, 0.615f, 0.37f, 0.60f, 0.29f, 0.575f, 0.38f);
            Poly(p, new Color(0.31f, 0.76f, 0.97f), 0.5f, 0.34f, 0.525f, 0.39f, 0.5f, 0.44f, 0.475f, 0.39f);
            Poly(p, gold, 0.38f, 0.70f, 0.42f, 0.70f, 0.5f, 0.87f, 0.58f, 0.70f, 0.62f, 0.70f, 0.5f, 0.93f);
        }

        void Disc(Painter2D p, Color c, float x, float y, float r, float from = 0f, float to = 360f)
        {
            p.fillColor = c;
            p.BeginPath();
            p.Arc(P(x, y), r * box.width, from, to);
            p.ClosePath();
            p.Fill();
        }

        // Hag Covens: a frilled bonnet round the face, a long nose, the shawl's tied knot and a lantern held up beside it.
        void Bonnet(Painter2D p, Color skin)
        {
            Color frill = new Color(0.89f, 0.86f, 0.80f), fold = new Color(0.72f, 0.68f, 0.60f), glow = Palette.HagGlow, iron = new Color(0.17f, 0.15f, 0.14f);
            for (int i = 0; i < 9; i++)
            {
                float a = Mathf.PI * (0.92f + i * 0.145f);
                Disc(p, i % 2 == 0 ? frill : fold, 0.5f + Mathf.Cos(a) * 0.215f, 0.45f + Mathf.Sin(a) * 0.225f, 0.06f);
            }
            Poly(p, fold, 0.31f, 0.50f, 0.345f, 0.30f, 0.43f, 0.23f, 0.57f, 0.23f, 0.655f, 0.30f, 0.69f, 0.50f, 0.64f, 0.40f, 0.57f, 0.335f, 0.43f, 0.335f, 0.36f, 0.40f);
            Poly(p, frill, 0.335f, 0.56f, 0.38f, 0.60f, 0.49f, 0.685f, 0.47f, 0.72f, 0.35f, 0.64f);
            Poly(p, frill, 0.665f, 0.56f, 0.62f, 0.60f, 0.51f, 0.685f, 0.53f, 0.72f, 0.65f, 0.64f);
            Poly(p, new Color(skin.r * 0.82f, skin.g * 0.84f, skin.b * 0.78f), 0.485f, 0.46f, 0.52f, 0.46f, 0.555f, 0.565f, 0.50f, 0.555f); // the nose
            Poly(p, new Color(0.30f, 0.20f, 0.16f), 0.435f, 0.585f, 0.50f, 0.60f, 0.575f, 0.575f, 0.50f, 0.615f); // a small sweet smile
            Poly(p, iron, 0.80f, 0.44f, 0.83f, 0.44f, 0.83f, 0.54f, 0.80f, 0.54f);
            Disc(p, new Color(glow.r, glow.g, glow.b, 0.28f), 0.815f, 0.62f, 0.12f);
            Poly(p, glow, 0.77f, 0.555f, 0.86f, 0.555f, 0.845f, 0.69f, 0.785f, 0.69f);
            Poly(p, iron, 0.755f, 0.53f, 0.875f, 0.53f, 0.86f, 0.56f, 0.77f, 0.56f);
            Poly(p, iron, 0.775f, 0.685f, 0.855f, 0.685f, 0.87f, 0.715f, 0.76f, 0.715f);
        }

        void Paint(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width < 8f || r.height < 8f) return;
            float s = Mathf.Min(r.width, r.height);
            box = new Rect(r.center.x - s * 0.5f, r.center.y - s * 0.5f, s, s);
            var p = ctx.painter2D;

            Color skin = Palette.Skin, coat = new Color(0.30f, 0.36f, 0.43f), hat = new Color(0.24f, 0.15f, 0.09f), band = new Color(0.48f, 0.14f, 0.09f);
            if (race == "elf") { skin = Palette.SkinElf; coat = new Color(0.25f, 0.38f, 0.27f); hat = new Color(0.20f, 0.26f, 0.18f); band = new Color(0.81f, 0.65f, 0.30f); }
            else if (race == "orc") { skin = Palette.SkinOrc; coat = new Color(0.42f, 0.22f, 0.13f); hat = new Color(0.13f, 0.10f, 0.08f); band = new Color(0.81f, 0.65f, 0.30f); }
            else if (race == "glacian") { skin = Palette.SkinGlacian; coat = new Color(0.27f, 0.35f, 0.47f); hat = new Color(0.86f, 0.90f, 0.93f); band = new Color(0.55f, 0.66f, 0.76f); }
            else if (race == "ancient_elf") { skin = Palette.SkinElf; coat = Palette.Lapis; hat = Palette.Snow; band = Palette.GoldFleck; }
            else if (race == "hag") { skin = Palette.SkinHag; coat = Palette.HagShawl; } // Hag Covens
            var shade = new Color(skin.r * 0.78f, skin.g * 0.76f, skin.b * 0.74f);
            var ink = new Color(0.17f, 0.11f, 0.07f);
            bool orc = race == "orc";

            // The plate: a dark wooden frame round an evening sky with the sun behind the head.
            Poly(p, new Color(0.20f, 0.12f, 0.07f), 0f, 0f, 1f, 0f, 1f, 1f, 0f, 1f);
            Poly(p, new Color(0.60f, 0.38f, 0.21f), 0.05f, 0.05f, 0.95f, 0.05f, 0.95f, 0.95f, 0.05f, 0.95f);
            Disc(p, new Color(0.77f, 0.54f, 0.29f), 0.5f, 0.47f, 0.36f);

            if (race == "elf") Poly(p, new Color(0.88f, 0.80f, 0.55f), 0.31f, 0.36f, 0.69f, 0.36f, 0.73f, 0.80f, 0.27f, 0.80f); // long hair
            bool ancient = race == "ancient_elf";
            if (ancient) Poly(p, Palette.Snow, 0.30f, 0.40f, 0.40f, 0.27f, 0.60f, 0.27f, 0.70f, 0.40f, 0.74f, 0.88f, 0.26f, 0.88f); // white hair, loose
            float w = orc ? 0.07f : 0f;
            Poly(p, coat, 0.10f - w, 0.95f, 0.17f - w, 0.80f, 0.38f, 0.70f, 0.62f, 0.70f, 0.83f + w, 0.80f, 0.90f + w, 0.95f);
            Poly(p, new Color(coat.r * 0.7f, coat.g * 0.7f, coat.b * 0.7f), 0.44f, 0.72f, 0.56f, 0.72f, 0.50f, 0.90f); // collar
            Poly(p, shade, 0.44f, 0.58f, 0.56f, 0.58f, 0.56f, 0.73f, 0.44f, 0.73f);
            if (race == "elf" || ancient)
            {
                Poly(p, skin, 0.345f, 0.43f, 0.22f, 0.30f, 0.35f, 0.52f);
                Poly(p, skin, 0.655f, 0.43f, 0.78f, 0.30f, 0.65f, 0.52f);
            }
            Disc(p, skin, 0.5f, 0.47f, orc ? 0.19f : 0.17f);
            Disc(p, ink, 0.435f, 0.47f, 0.02f);
            Disc(p, ink, 0.565f, 0.47f, 0.02f);

            if (orc)
            {
                var ivory = new Color(0.95f, 0.92f, 0.80f);
                Poly(p, ivory, 0.40f, 0.60f, 0.425f, 0.50f, 0.45f, 0.60f);
                Poly(p, ivory, 0.55f, 0.60f, 0.575f, 0.50f, 0.60f, 0.60f);
                Disc(p, hat, 0.5f, 0.36f, 0.17f, 180f, 360f); // a bowler
                Poly(p, hat, 0.27f, 0.345f, 0.73f, 0.345f, 0.71f, 0.385f, 0.29f, 0.385f);
                Poly(p, band, 0.335f, 0.315f, 0.665f, 0.315f, 0.665f, 0.345f, 0.335f, 0.345f);
            }
            else if (ancient) Circlet(p, band);
            else if (race == "hag") Bonnet(p, skin);
            else if (race == "glacian")
            {
                var beard = new Color(0.93f, 0.96f, 0.98f);
                Poly(p, beard, 0.34f, 0.50f, 0.42f, 0.545f, 0.58f, 0.545f, 0.66f, 0.50f, 0.62f, 0.72f, 0.50f, 0.84f, 0.38f, 0.72f);
                Disc(p, hat, 0.5f, 0.40f, 0.19f, 180f, 360f); // a fur cap
                Poly(p, band, 0.30f, 0.37f, 0.70f, 0.37f, 0.70f, 0.42f, 0.30f, 0.42f);
            }
            else
            {
                bool elf = race == "elf";
                float top = elf ? 0.24f : 0.17f, brim = elf ? 0.30f : 0.33f;
                Poly(p, hat, 0.36f, 0.37f, 0.385f, top, 0.5f, top + 0.03f, 0.615f, top, 0.64f, 0.37f); // the crown
                Poly(p, band, 0.365f, 0.33f, 0.635f, 0.33f, 0.64f, 0.37f, 0.36f, 0.37f);
                p.fillColor = hat; // the brim, a flat lens
                p.BeginPath();
                p.MoveTo(P(0.5f - brim, 0.375f));
                p.BezierCurveTo(P(0.5f - brim * 0.6f, 0.43f), P(0.5f + brim * 0.6f, 0.43f), P(0.5f + brim, 0.375f));
                p.BezierCurveTo(P(0.5f + brim * 0.6f, 0.345f), P(0.5f - brim * 0.6f, 0.345f), P(0.5f - brim, 0.375f));
                p.ClosePath();
                p.Fill();
                if (elf) Poly(p, new Color(0.93f, 0.90f, 0.80f), 0.60f, 0.33f, 0.74f, 0.10f, 0.78f, 0.13f, 0.645f, 0.34f); // a feather
            }
        }
    }

    /// <summary>A weather's mark, drawn in code: a sun for clear skies and heat, a flake for snow, a bolt, a funnel, drops, ash, fog bars; a cloud for any other.</summary>
    public sealed class WeatherGlyph : VisualElement
    {
        string id;
        WeatherDef def;

        public WeatherGlyph(WeatherDef w)
        {
            def = w;
            id = w != null ? w.id ?? "" : "";
            pickingMode = PickingMode.Ignore;
            AddToClassList("sk-glyph");
            generateVisualContent += Paint;
        }

        void Paint(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width < 6f || r.height < 6f) return;
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            var p = ctx.painter2D;
            var col = resolvedStyle.color;
            p.strokeColor = col; p.fillColor = col;
            p.lineWidth = Mathf.Max(1.5f, s * 0.09f);
            p.lineCap = LineCap.Round;

            bool lightning = def != null && def.lightningEveryTicks > 0, wind = def != null && def.windPush > 0;
            if (def == null || id == "heat")
            {
                p.BeginPath(); p.Arc(c, s * 0.2f, 0f, 360f);
                if (def != null) p.Fill(); else p.Stroke();
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Line(p, c + d * s * 0.31f, c + d * s * 0.44f);
                }
            }
            else if (id == "snow" || id == "snowfall")
            {
                for (int i = 0; i < 3; i++)
                {
                    float a = i * Mathf.PI / 3f + Mathf.PI / 2f;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Line(p, c - d * s * 0.42f, c + d * s * 0.42f);
                }
            }
            else if (wind || id == "twister")
            {
                for (int i = 0; i < 4; i++)
                {
                    float half = s * (0.42f - i * 0.1f), y = c.y - s * 0.33f + i * s * 0.22f;
                    Line(p, new Vector2(c.x - half + i * s * 0.04f, y), new Vector2(c.x + half + i * s * 0.04f, y));
                }
            }
            else if (id == "fog" || id == "dust")
            {
                for (int i = 0; i < 4; i++)
                {
                    float y = c.y - s * 0.33f + i * s * 0.22f, shift = (i % 2 == 0 ? -1f : 1f) * s * 0.08f;
                    Line(p, new Vector2(c.x - s * 0.34f + shift, y), new Vector2(c.x + s * 0.34f + shift, y));
                }
            }
            else
            {
                // A cloud, and under it what it drops.
                var top = new Vector2(c.x, c.y - s * 0.14f);
                p.BeginPath(); p.Arc(top + new Vector2(-s * 0.17f, s * 0.04f), s * 0.15f, 0f, 360f); p.Fill();
                p.BeginPath(); p.Arc(top + new Vector2(s * 0.02f, -s * 0.05f), s * 0.2f, 0f, 360f); p.Fill();
                p.BeginPath(); p.Arc(top + new Vector2(s * 0.2f, s * 0.05f), s * 0.14f, 0f, 360f); p.Fill();
                float y0 = c.y + s * 0.16f, y1 = c.y + s * 0.42f;
                if (lightning)
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x + s * 0.06f, y0 - s * 0.04f)); p.LineTo(new Vector2(c.x - s * 0.1f, y0 + s * 0.14f));
                    p.LineTo(new Vector2(c.x + s * 0.02f, y0 + s * 0.14f)); p.LineTo(new Vector2(c.x - s * 0.06f, y1 + s * 0.04f));
                    p.Stroke();
                }
                else if (id == "ash")
                {
                    for (int i = 0; i < 5; i++)
                    {
                        p.BeginPath(); p.Arc(new Vector2(c.x - s * 0.26f + i * s * 0.13f, i % 2 == 0 ? y0 + s * 0.04f : y1 - s * 0.04f), s * 0.04f, 0f, 360f); p.Fill();
                    }
                }
                else if (id == "rain")
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float x = c.x - s * 0.18f + i * s * 0.2f;
                        Line(p, new Vector2(x + s * 0.04f, y0), new Vector2(x - s * 0.04f, y1));
                    }
                }
            }
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b) { p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke(); }
    }
}
