using UnityEngine;

namespace AgeOfVillages.View
{
    // The Ancient Elves' looks of the build board (the table is in PlaceholderModels.BoardLooks.cs).
    //   stormcopper  the Storm Spire: copper roofs drawn up to points, coil masts with a crystal waiting for the lightning
    //   glassgrid    the Bright Grid: roofs of blue glass in gold frames, a crystal dome, posts tied with gold wire
    //   lanternarch  the Walking Light: deep blue domes and white arches hung with lamps
    public static partial class PlaceholderModels
    {
        static void StormRoof(in LookRoof r)
        {
            CurvedRoof(r, t => new Vector2(t, 1.75f * (1f - t) * (1f - t)), c => Swatch.Copper, Swatch.Brass);
            for (int end = -1; end <= 1; end += 2)
                body.Cylinder(new Vector3(end * r.X, r.Rise * 1.7f, 0f), 0.05f, 0f, 0.3f, 6, Swatch.Brass, Swatch.Brass, false);
        }

        // A copper mast wound with rings that narrow towards the crystal at its head; returns the height of its tip.
        static float CoilMast(Vector3 foot, float tall)
        {
            body.Cylinder(foot, 0.12f, 0.1f, 0.12f, 8, Swatch.Snow, Swatch.Snow);
            body.Cylinder(foot, 0.055f, 0.035f, tall, 8, Swatch.Copper, Swatch.Copper);
            for (int i = 0; i < 4; i++)
                body.Cylinder(foot + Vector3.up * tall * (0.5f + 0.12f * i), 0.19f - 0.032f * i, 0.19f - 0.032f * i, 0.05f, 10, Swatch.Brass, Swatch.Brass);
            return Gem(foot + Vector3.up * tall, 0.34f, Swatch.Electric);
        }

        static void StormDress(LookSite at)
        {
            RoofTheFlat(at, StormRoof, Swatch.Snow);
            if (at.Kind == LookKind.Field || at.Kind == LookKind.Tower) return;
            var top = RidgeOf(at) + Vector3.down * 0.08f;
            if (!at.Big) { body.Cylinder(top, 0.04f, 0.02f, 0.4f, 6, Swatch.Brass, Swatch.Brass); at.Top = Mathf.Max(at.Top, top.y + 0.35f); return; }
            // On the ground at the back, taller than the roof; the hall wears another on its ridge.
            at.Top = Mathf.Max(at.Top, CoilMast(at.Back(0.22f), Mathf.Max(at.Top * 0.95f, 1.7f) + 0.15f * at.Level) - 0.1f);
            if (at.Kind != LookKind.Hall) return;
            CoilMast(at.Back(0.22f, -1f), at.Top * 0.75f);
            at.Top = Mathf.Max(at.Top, CoilMast(top, 0.85f) - 0.1f);
        }

        static void GlassRoof(in LookRoof r)
        {
            // Straight panes, a gold bar over every joint.
            const int panes = 4;
            CurvedRoof(r, t => new Vector2(t, 1.08f * (1f - t) - 0.06f), c => c % 2 == 0 ? Swatch.Electric : Swatch.SkinGlacian, Swatch.GoldFleck, panes);
            float X = r.X + r.Over, Z = r.Z + r.Over, ridge = r.Rise * 1.02f, low = -0.06f * r.Rise;
            body.Beam(new Vector3(-X, ridge, 0f), new Vector3(X, ridge, 0f), 0.08f, Swatch.GoldFleck);
            for (int side = -1; side <= 1; side += 2)
            {
                body.Beam(new Vector3(-X, low, side * Z), new Vector3(X, low, side * Z), 0.06f, Swatch.GoldFleck);
                body.Beam(new Vector3(-X, (ridge + low) * 0.5f, side * Z * 0.5f), new Vector3(X, (ridge + low) * 0.5f, side * Z * 0.5f), 0.035f, Swatch.GoldFleck);
                for (int i = 1; i < panes; i++)
                {
                    float x = Mathf.Lerp(-X, X, i / (float)panes);
                    body.Beam(new Vector3(x, ridge, 0f), new Vector3(x, low, side * Z), 0.035f, Swatch.GoldFleck);
                }
            }
        }

        static void GlassDress(LookSite at)
        {
            RoofTheFlat(at, GlassRoof, Swatch.Snow);
            if (at.Kind == LookKind.Field || at.Kind == LookKind.Tower) return;
            // The grid's posts, tied with wire: two at the back, on the big ones all four corners.
            var tops = new Vector3[4];
            int posts = at.Big ? 4 : 2;
            for (int i = 0; i < posts; i++)
            {
                var foot = new Vector3((i == 0 || i == 3 ? 1f : -1f) * (at.Hx - 0.08f), 0f, (i < 2 ? 1f : -1f) * (at.Hz - 0.08f));
                float tall = at.Big ? 1.15f : 0.8f;
                body.Taper(foot, new Vector2(0.15f, 0.15f), new Vector2(0.08f, 0.08f), tall, Swatch.Snow, Swatch.GoldFleck);
                Gem(foot + Vector3.up * tall, 0.26f, Swatch.Electric);
                tops[i] = foot + Vector3.up * (tall - 0.04f);
            }
            for (int i = 0; i + 1 < posts; i++) body.Beam(tops[i], tops[i + 1], 0.024f, Swatch.GoldFleck);
            if (posts == 4) body.Beam(tops[3], tops[0], 0.024f, Swatch.GoldFleck);
            if (!at.Big) return;
            // The dome over the ridge.
            var top = RidgeOf(at);
            float r = at.Kind == LookKind.Hall ? 0.5f : 0.3f;
            body.Cylinder(top + Vector3.down * 0.12f, r * 1.08f, r * 1.08f, 0.18f, 8, Swatch.Snow, Swatch.GoldFleck);
            body.Cylinder(top + Vector3.up * 0.06f, r, r * 0.72f, r * 0.55f, 6, Swatch.Electric, Swatch.Electric);
            body.Cylinder(top + Vector3.up * (0.06f + r * 0.55f), r * 0.72f, 0f, r * 0.6f, 6, Swatch.SkinGlacian, Swatch.SkinGlacian, false);
            at.Top = Mathf.Max(at.Top, top.y + r * 1.2f);
        }

        static void LanternRoof(in LookRoof r)
        {
            // An ogee: round shoulders, then drawn up to the ridge.
            CurvedRoof(r, t => new Vector2(t, 1.12f * Mathf.Cos(t * Mathf.PI * 0.5f) + 0.5f * Mathf.Pow(1f - t, 6f)), c => Swatch.Lapis, Swatch.GoldFleck);
        }

        static void LanternDress(LookSite at)
        {
            RoofTheFlat(at, LanternRoof, Swatch.Snow);
            if (at.Kind == LookKind.Field || at.Kind == LookKind.Tower) return;
            var top = RidgeOf(at) + Vector3.down * 0.05f;
            if (!at.Big) { HangLamp(at.Back(0.14f), 1.1f); return; }
            // A white arch over the street with a great lamp in it, a lamp on a crook at each back corner.
            var foot = DoorStep(at);
            float half = at.Kind == LookKind.Hall ? 0.85f : 0.62f, high = half + 0.72f;
            StreetArch(foot, half, high, 0.11f, Swatch.Snow);
            Lamp(foot + Vector3.up * (high - 0.33f), 0.12f);
            Gem(foot + Vector3.up * high, 0.3f, Swatch.GoldFleck);
            HangLamp(at.Back(0.14f), 1.7f);
            HangLamp(at.Back(0.14f, -1f), 1.7f);
            // A round dome on the ridge, a lamp for its point.
            float r = at.Kind == LookKind.Hall ? 0.46f : 0.27f;
            body.Cylinder(top + Vector3.down * 0.05f, r, r, r * 0.7f, 10, Swatch.Snow, Swatch.GoldFleck);
            body.Blob(top + Vector3.up * r * 0.6f, new Vector3(r * 1.1f, r * 1.05f, r * 1.1f), 10, 6, Swatch.Lapis);
            Lamp(top + Vector3.up * r * 1.6f, r * 0.4f);
            at.Top = Mathf.Max(at.Top, top.y + r * 2.6f);
        }

        // A lamp of gold light between two gold caps.
        static void Lamp(Vector3 foot, float r)
        {
            body.Cylinder(foot, r * 0.7f, r, r * 0.35f, 6, Swatch.GoldFleck, Swatch.GoldFleck);
            body.Cylinder(foot + Vector3.up * r * 0.35f, r * 0.85f, r * 0.85f, r * 1.4f, 6, Swatch.Hay, Swatch.Hay);
            body.Cylinder(foot + Vector3.up * r * 1.75f, r * 1.1f, 0f, r * 0.8f, 6, Swatch.GoldFleck, Swatch.GoldFleck, false);
        }

        // A lamp hung from a crooked white post, over the plot.
        static void HangLamp(Vector3 foot, float tall)
        {
            var head = foot + Vector3.up * tall; var tip = head + new Vector3(foot.x > 0f ? -0.26f : 0.26f, 0.06f, 0f);
            body.Beam(foot, head, 0.07f, Swatch.Snow);
            body.Beam(head, tip, 0.05f, Swatch.GoldFleck);
            Lamp(tip + Vector3.down * 0.34f, 0.1f);
        }
    }
}
