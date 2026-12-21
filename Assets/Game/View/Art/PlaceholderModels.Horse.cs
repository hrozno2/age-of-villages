using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>The one horse of the game: ridden by the riders and by heroes fresh from the Livery (jointed), and
    /// standing at the rails of stables (still).</summary>
    public static partial class PlaceholderModels
    {
        /// <summary>Where a rider's hips are on it, in figure units.</summary>
        const float HorseSeat = 0.64f;

        static readonly Vector3[] horseBody = { new Vector3(0f, 0.52f, -0.37f), new Vector3(0f, 0.495f, -0.25f), new Vector3(0f, 0.495f, 0.22f), new Vector3(0f, 0.55f, 0.34f) };
        static readonly Vector2[] horseGirth = { new Vector2(0.065f, 0.08f), new Vector2(0.125f, 0.14f), new Vector2(0.112f, 0.15f), new Vector2(0.055f, 0.09f) };

        /// <summary>A horse facing +z: barrel and tail on the base, four legs dark from the knee down, and a neck with the
        /// head. A blanket in the side's colour hangs down both flanks under the saddle.</summary>
        static void RiggedHorse(Swatch blanket, Swatch dark, bool saddled = true)
        {
            HorseLeg(Limb.LegBL, -0.085f, -0.265f, -0.045f);
            HorseLeg(Limb.LegBR, 0.085f, -0.265f, -0.045f);
            HorseLeg(Limb.LegFL, -0.08f, 0.235f, 0.02f);
            HorseLeg(Limb.LegFR, 0.08f, 0.235f, 0.02f);
            f.To(Limb.Base);
            HorseTrunk(blanket, dark, saddled);
            f.To(Limb.Neck, new Vector3(0f, 0.53f, 0.27f));
            HorseNeck();
            f.To(Limb.Base);
        }

        // One leg from the hip; bend is how far the knee or hock stands out of line.
        static void HorseLeg(Limb limb, float x, float z, float bend)
        {
            f.To(limb, new Vector3(x, 0.44f, z));
            if (fine) { bool hind = limb == Limb.LegBL || limb == Limb.LegBR; FineHorseLeg(limb, limb - Limb.LegFL + Limb.ShinFL, x, z, hind); return; }
            Loft(new[] { new Vector3(x, 0.5f, z), new Vector3(x, 0.22f, z + bend), new Vector3(x, 0f, z + 0.01f) },
                new[] { new Vector2(0.06f, 0.1f), new Vector2(0.032f, 0.042f), new Vector2(0.042f, 0.056f) }, 4, new[] { Swatch.Horse, Swatch.HorseDark }, false, Mathf.PI * 0.25f);
        }

        static void HorseTrunk(Swatch blanket, Swatch dark, bool saddled)
        {
            if (fine) { FineHorseTrunk(blanket, dark, saddled); return; }
            Loft(horseBody, horseGirth, 6, new[] { Swatch.Horse, Swatch.Horse, Swatch.Horse });
            Loft(new[] { new Vector3(0f, 0.57f, -0.35f), new Vector3(0f, 0.47f, -0.46f), new Vector3(0f, 0.2f, -0.47f) },
                new[] { new Vector2(0.025f, 0.03f), new Vector2(0.04f, 0.045f), new Vector2(0.012f, 0.015f) }, 3, new[] { Swatch.HorseDark, Swatch.HorseDark }, false);
            // The blanket: down the near flank, over the back, down the far one; a darker hem at each end.
            for (int side = -1; side <= 1; side += 2)
            {
                var hem0 = new Vector3(side * 0.152f, 0.4f, -0.17f); var hem1 = new Vector3(side * 0.152f, 0.4f, 0.14f);
                var fold0 = new Vector3(side * 0.135f, 0.55f, -0.17f); var fold1 = new Vector3(side * 0.135f, 0.55f, 0.14f);
                var top0 = new Vector3(0f, 0.645f, -0.17f); var top1 = new Vector3(0f, 0.63f, 0.14f);
                var low0 = new Vector3(side * 0.154f, 0.355f, -0.17f); var low1 = new Vector3(side * 0.154f, 0.355f, 0.14f);
                if (side > 0)
                {
                    f.Quad(hem0, fold0, fold1, hem1, blanket); f.Quad(fold0, top0, top1, fold1, blanket); f.Quad(low0, hem0, hem1, low1, dark);
                }
                else
                {
                    f.Quad(hem1, fold1, fold0, hem0, blanket); f.Quad(fold1, top1, top0, fold0, blanket); f.Quad(low1, hem1, hem0, low0, dark);
                }
            }
            // The saddle, its back raised behind the rider.
            if (saddled) f.Taper(new Vector3(0f, 0.61f, -0.04f), new Vector2(0.18f, 0.24f), new Vector2(0.13f, 0.27f), 0.06f, Swatch.TimberDark, Swatch.Leather);
        }

        static void HorseNeck()
        {
            if (fine) { FineHorseNeck(); return; }
            Loft(new[] { new Vector3(0f, 0.53f, 0.25f), new Vector3(0f, 0.74f, 0.4f), new Vector3(0f, 0.86f, 0.44f) },
                new[] { new Vector2(0.075f, 0.135f), new Vector2(0.05f, 0.08f), new Vector2(0.04f, 0.045f) }, 4, new[] { Swatch.Horse, Swatch.Horse }, false);
            Loft(new[] { new Vector3(0f, 0.85f, 0.4f), new Vector3(0f, 0.79f, 0.52f), new Vector3(0f, 0.66f, 0.65f) },
                new[] { new Vector2(0.05f, 0.05f), new Vector2(0.055f, 0.07f), new Vector2(0.036f, 0.038f) }, 4, new[] { Swatch.Horse, Swatch.HorseDark }, true, Mathf.PI * 0.25f);
            // The mane along the crest, and the ears.
            f.Quad(new Vector3(0f, 0.6f, 0.17f), new Vector3(0f, 0.7f, 0.2f), new Vector3(0f, 0.95f, 0.36f), new Vector3(0f, 0.84f, 0.42f), Swatch.HorseDark, true);
            for (int side = -1; side <= 1; side += 2)
            {
                var root = new Vector3(side * 0.032f, 0.87f, 0.41f);
                var tip = root + new Vector3(side * 0.012f, 0.09f, 0.01f); var lean = new Vector3(0.02f, 0f, 0f);
                f.Tri(root - lean, tip, root + lean, Swatch.HorseDark);
                f.Tri(root + lean, tip, root - lean, Swatch.Horse);
            }
        }

        /// <summary>A rider's legs down the horse's flanks, boots in the stirrups; part of the base, so they ride with it.</summary>
        static void Astride(float thick, Swatch trousers, Swatch boots)
        {
            f.To(Limb.Base);
            if (fine) { FineAstride(thick, trousers, boots); return; }
            for (int side = -1; side <= 1; side += 2)
            {
                var knee = new Vector3(side * 0.185f, HorseSeat - 0.12f, 0.12f);
                Rod(new Vector3(side * 0.08f, HorseSeat + 0.02f, -0.01f), knee, thick * 1.35f, thick * 1.1f, trousers);
                f.Taper(new Vector3(side * 0.185f, HorseSeat - 0.4f, 0.09f), new Vector2(thick * 0.8f, thick * 1.9f), new Vector2(thick * 1.05f, thick * 1.1f), 0.28f, boots, boots, new Vector2(0f, 0.02f));
            }
        }
    }
}
