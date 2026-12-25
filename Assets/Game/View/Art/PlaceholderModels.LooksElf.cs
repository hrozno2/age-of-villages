using UnityEngine;

namespace AgeOfVillages.View
{
    // The Elves' looks: Healing Groves (houses grown out of living trees), Sharpshooters (steep silver leaves and lookouts) and Wind
    // Riders (birch halls under great leaf sails).
    public static partial class PlaceholderModels
    {
        /// <summary>A roof of leaves on both slopes under the curve y (0 at the ridge, 1 at the eave), its ridge lifted at the ends by prow.</summary>
        static void LeafRoof(in LookRoof r, System.Func<float, float> y, float prow, Swatch under, System.Func<int, Swatch> paint)
        {
            float x = r.X + r.Over, z = r.Z + r.Over;
            for (int s = -1; s <= 1; s += 2)
            {
                float side = s;
                Vector3 P(float u, float v) { float e = 2f * u - 1f; return new Vector3(x * e * (1f + 0.1f * prow * (1f - v)), y(v) * (1f + prow * e * e * (1f - v)), side * z * v); }
                body.Drape(P, 8, 6, c => under, Vector3.up);
                if (body.Fine) body.Leaves(P, Mathf.Max(3, Mathf.RoundToInt(x / 0.065f)), 9, paint, Vector3.up);
            }
            Ends(r, t => y(Mathf.Abs(t)));
        }

        // ---------------------------------------------------------------- Healing Groves

        static Swatch Green(int i) { return (i % 7) switch { 0 => Swatch.PineLight, 2 => Swatch.Leaf, 4 => Swatch.Leaf, _ => Swatch.Pine }; }

        // A deep swelling roof of living leaves.
        static void LivingRoof(in LookRoof r)
        {
            float high = r.Rise * 1.1f + 0.12f;
            LeafRoof(r, v => high * (1f - Mathf.Pow(v, 1.9f)) - 0.06f * v, -0.12f, Swatch.Pine, Green);
        }

        static void LivingDress(LookSite at)
        {
            if (at.Kind == LookKind.Tower || at.Kind == LookKind.Field) return;
            // Roots that climb the corners.
            for (int i = 0; i < 4; i++)
            {
                float sx = i % 2 == 0 ? -1f : 1f, sz = i < 2 ? -1f : 1f;
                if (!at.Roofed) break;
                var top = new Vector3(at.Eave.x + sx * at.RoofX * 0.84f, at.Eave.y + 0.05f, at.Eave.z + sz * at.RoofZ * 0.86f);
                var foot = new Vector3(Mathf.Clamp(top.x + sx * 0.3f, -at.Hx, at.Hx), 0f, Mathf.Clamp(top.z + sz * 0.26f, -at.Hz, at.Hz));
                Tube(v => new Vector3(Mathf.Lerp(foot.x, top.x, Mathf.Sqrt(v)), top.y * v, Mathf.Lerp(foot.z, top.z, Mathf.Sqrt(v))), 0.11f, 0.05f, Swatch.Bark);
            }
            if (at.Kind == LookKind.House || at.Kind == LookKind.Plain) { HouseTree(at, at.Back(0.22f), at.Roofline + 0.25f, 0.46f, 2); return; }
            float tall = at.Roofline + 0.6f + 0.12f * at.Level;
            HouseTree(at, at.Back(0.24f), tall, 0.62f + 0.04f * at.Level, 4);
            if (at.Grand) HouseTree(at, at.Back(0.24f, -1f), tall - 0.4f, 0.6f, 2);
            BannerPole(at, new Vector3(at.Hx - 0.1f, 0f, -at.Hz + 0.04f), 1.3f, Swatch.Birch);
        }

        // The tree the house grew from: a bent trunk behind it, its crown leaning over the roof.
        static void HouseTree(LookSite at, Vector3 foot, float tall, float crown, int clumps)
        {
            foot.y = 0f;
            var head = new Vector3(foot.x * 0.85f, tall - crown * 0.4f, foot.z * 0.95f);
            Tube(v => Vector3.Lerp(foot, head, v) + new Vector3(foot.x > 0f ? 0.1f : -0.1f, 0f, 0.06f) * Mathf.Sin(v * Mathf.PI), 0.2f, 0.09f, Swatch.Bark);
            for (int i = 0; i < clumps; i++)
            {
                float a = i * 2.2f + 0.6f;
                var c = head + (i == 0 ? Vector3.up * (crown * 0.32f) : new Vector3(Mathf.Cos(a) * crown * 0.62f, -crown * 0.12f, Mathf.Sin(a) * crown * 0.5f));
                float k = i == 0 ? crown * 0.72f : crown * 0.56f;
                c.x = Mathf.Clamp(c.x, k - at.Hx - 0.15f, at.Hx + 0.15f - k); c.z = Mathf.Min(c.z, at.Hz + 0.15f - k);
                if (i > 0) { var from = head + Vector3.down * 0.15f; Tube(v => Vector3.Lerp(from, c, v), 0.06f, 0.03f, Swatch.Bark); }
                Clump(c, k, i + clumps * 3);
            }
            at.Top = Mathf.Max(at.Top, tall - 0.2f);
        }

        // A mass of foliage: a dark heart and leaves standing off it all round.
        static void Clump(Vector3 c, float r, int seed)
        {
            Vector3 P(float u, float v)
            {
                float a = u * Mathf.PI * 2f, p = Mathf.PI * (0.5f - 0.8f * v), swell = 1f + 0.13f * Mathf.Sin(a * 3f + seed) * Mathf.Cos(p);
                return c + new Vector3(Mathf.Cos(a) * Mathf.Cos(p) * r, Mathf.Sin(p) * r * 0.74f, Mathf.Sin(a) * Mathf.Cos(p) * r) * swell;
            }
            body.Drape(P, 9, 6, g => Swatch.Pine, Vector3.back);
            body.Leaves(P, body.Fine ? 14 : 6, body.Fine ? 8 : 3, Green, Vector3.back);
        }

        // ---------------------------------------------------------------- Sharpshooters

        static Swatch Silver(int i) { return (i % 5) switch { 0 => Swatch.Snow, 1 => Swatch.Whitewash, 3 => Swatch.IceStone, 4 => Swatch.SkinGlacian, _ => Swatch.Snow }; }

        // A steep roof of silver leaves that sweeps out at the eaves and up to a point at both ends.
        static void SilverRoof(in LookRoof r)
        {
            float high = r.Rise * 1.5f + 0.2f;
            LeafRoof(r, v => high * Mathf.Pow(1f - v, 1.5f), 0.3f, Swatch.IceDark, Silver);
            float x = (r.X + r.Over) * 1.03f;
            for (int e = -1; e <= 1; e += 2) SilverBlade(new Vector3(e * x, high * 1.26f, 0f), r.Small ? 0.3f : 0.62f);
            if (!r.Small) body.Beam(new Vector3(-x * 0.6f, high * 1.06f, 0f), new Vector3(x * 0.6f, high * 1.06f, 0f), 0.05f, Swatch.Brass);
        }

        // A tall thin leaf of silver standing on its stalk.
        static void SilverBlade(Vector3 at, float tall)
        {
            float w = tall * 0.17f;
            for (int i = 0; i < 2; i++)
            {
                body.Push(at, i * 90f);
                body.Quad(Vector3.down * 0.05f, new Vector3(-w, tall * 0.36f, 0f), new Vector3(0f, tall, 0f), new Vector3(w, tall * 0.36f, 0f), i == 0 ? Swatch.Snow : Swatch.SkinGlacian, 0f, 1f, true);
                body.Pop();
            }
        }

        static void SilverDress(LookSite at)
        {
            if (at.Kind == LookKind.Tower || at.Kind == LookKind.Field) return;
            float x = at.Hx - 0.08f, z = -at.Hz + 0.04f;
            if (!at.Big) return;
            for (int s = -1; s <= 1; s += 2)
            {
                // White standards with the side's long banner, taller with the town.
                float tall = 1.1f + 0.35f * at.Level;
                BannerPole(at, new Vector3(s * x, 0f, z), tall, Swatch.Birch);
                SilverBlade(new Vector3(s * x, tall - 0.02f, z), 0.4f);
            }
            Lookout(at, at.Back(0.26f), at.Roofline * 0.86f + 0.1f * at.Level);
            if (at.Kind == LookKind.Hall && at.Grand) Lookout(at, at.Back(0.26f, -1f), at.Roofline * 0.8f);
        }

        // A shooter's nest on a slender birch shaft, a silver point over it.
        static void Lookout(LookSite at, Vector3 foot, float deck)
        {
            foot.y = 0f;
            body.Cylinder(foot, 0.13f, 0.08f, deck, 8, Swatch.Birch, Swatch.Birch);
            var d = foot + Vector3.up * deck;
            body.Cylinder(d + Vector3.down * 0.16f, 0.09f, 0.28f, 0.16f, 10, Swatch.Birch, Swatch.Birch);
            body.Cylinder(d, 0.28f, 0.3f, 0.12f, 10, Swatch.Birch, Swatch.IceDark);
            for (int i = 0; i < 4; i++) { float a = i * Mathf.PI * 0.5f + 0.78f; var q = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.24f; body.Beam(d + q, d + q * 0.95f + Vector3.up * 0.46f, 0.035f, Swatch.Brass); }
            float cap = 0.78f;
            Vector3 P(float u, float v) { float a = u * Mathf.PI * 2f; return d + new Vector3(Mathf.Cos(a) * 0.36f * v, 0.42f + cap * Mathf.Pow(1f - v, 1.6f), Mathf.Sin(a) * 0.36f * v); }
            body.Drape(P, 10, 4, c => Silver(c), Vector3.up);
            SilverBlade(d + Vector3.up * (0.36f + cap), 0.34f);
            at.Top = Mathf.Max(at.Top, deck + 0.6f);
        }

        // ---------------------------------------------------------------- Quick Raids

        static Swatch Sail(int c) { return (c % 4) switch { 0 => Swatch.Crop, 1 => Swatch.Hay, 2 => Swatch.Crop, _ => Swatch.PineLight }; }

        // A plain birch roof, and stretched over it a great sail with two corners pulled high.
        static void SailRoof(in LookRoof r)
        {
            body.Gable(Vector3.zero, r.X * 2f, r.Z * 2f, r.Rise, r.Over, Swatch.Birch, r.Gable, true);
            if (r.Small) return;
            float x = r.X + r.Over + 0.02f, z = r.Z + r.Over + 0.02f, low = r.Rise * 0.55f + 0.1f, tall = r.Rise + 0.75f;
            Vector3 P(float u, float v)
            {
                float a = 2f * u - 1f, b = 2f * v - 1f, pull = 0.1f;
                return new Vector3(x * a * (1f - pull * (1f - b * b)), Mathf.Lerp(low, tall, 0.5f + 0.5f * a * b) + 0.12f * (1f - a * a) * (1f - b * b), z * b * (1f - pull * (1f - a * a)));
            }
            body.Drape(P, 8, 8, Sail, Vector3.up, true);
            for (int i = 0; i < 4; i++)
            {
                var c = P(i % 2, i / 2); bool up = c.y > (low + tall) * 0.5f;
                body.Beam(new Vector3(c.x, -0.1f, c.z), c + Vector3.up * (up ? 0.22f : 0.04f), up ? 0.06f : 0.045f, Swatch.Birch);
                if (up) body.Blob(c + Vector3.up * 0.24f, Vector3.one * 0.05f, 8, 4, Swatch.Brass);
            }
        }

        static void SailDress(LookSite at)
        {
            if (at.Kind == LookKind.Tower || at.Kind == LookKind.Field) return;
            if (!at.Big) { LeafSail(at, at.Back(0.16f), at.Roofline + 0.3f, 0.7f); return; }
            float tall = at.Roofline + 0.55f + 0.1f * at.Level;
            LeafSail(at, at.Back(0.2f), tall, 1.05f + 0.15f * at.Level);
            if (at.Grand) LeafSail(at, at.Back(0.2f, -1f), tall - 0.35f, 1.1f);
            BannerPole(at, new Vector3(at.Hx - 0.08f, 0f, -at.Hz + 0.04f), 1.3f, Swatch.Birch);
        }

        // A mast with one leaf-shaped sail bellying from it, its ribs showing, a rope down to the front.
        static void LeafSail(LookSite at, Vector3 foot, float tall, float high)
        {
            foot.y = 0f;
            float inward = foot.x > 0f ? -1f : 1f, wide = Mathf.Min(high * 0.62f, at.Hx * 1.3f);
            body.Cylinder(foot, 0.055f, 0.03f, tall, 8, Swatch.Birch, Swatch.Brass);
            body.Blob(foot + Vector3.up * tall, Vector3.one * 0.06f, 8, 4, Swatch.Brass);
            Vector3 P(float u, float v)
            {
                float w = Mathf.Sin(Mathf.Pow(v, 0.8f) * Mathf.PI) * wide * u;
                return foot + new Vector3(inward * (0.03f + w), tall - 0.06f - high * v + 0.18f * u * wide, -0.34f * Mathf.Sin(u * Mathf.PI * 0.6f) * Mathf.Sin(v * Mathf.PI));
            }
            body.Drape(P, 4, 9, c => c % 2 == 0 ? Swatch.Crop : Swatch.PineLight, Vector3.back, true);
            for (int i = 1; i < 4; i++) body.Beam(P(0f, i * 0.25f) + Vector3.back * 0.02f, P(1f, i * 0.25f - 0.06f) + Vector3.back * 0.02f, 0.025f, Swatch.Birch);
            body.Beam(foot + Vector3.up * (tall * 0.96f), new Vector3(foot.x, 0f, -at.Hz + 0.1f), 0.012f, Swatch.Hay);
            at.Top = Mathf.Max(at.Top, tall - 0.4f);
        }
    }
}
