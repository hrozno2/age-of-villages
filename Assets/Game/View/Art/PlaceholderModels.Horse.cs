using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>The one horse of the game: ridden by the riders and by heroes fresh from the Livery (jointed), and
    /// standing at the rails of stables (still).</summary>
    public static partial class PlaceholderModels
    {
        /// <summary>Where a rider's hips are on it, in figure units.</summary>
        const float HorseSeat = 0.64f;

        // The ridden horse on Medium and High, in the wild animals' measures (see FourLegs): withers over a deep chest, a round
        // croup, a tucked flank, hocks and fetlocks, dark hooves. Its joints are the mounted figures' own.
        static readonly FourLegs horse = new FourLegs
        {
            Coat = Swatch.HorseCoat, Knee = 3, Soft = 0.03f,
            Trunk = new[]
            {
                R(-0.41f, 0.54f, 0.05f, 0.05f, 0.07f), R(-0.375f, 0.542f, 0.1f, 0.09f, 0.115f), R(-0.29f, 0.54f, 0.129f, 0.115f, 0.135f), R(-0.18f, 0.525f, 0.121f, 0.113f, 0.125f),
                R(-0.05f, 0.51f, 0.13f, 0.122f, 0.143f), R(0.08f, 0.506f, 0.13f, 0.128f, 0.152f), R(0.18f, 0.513f, 0.12f, 0.148f, 0.155f, 0.3f), R(0.265f, 0.516f, 0.106f, 0.13f, 0.142f, 0.2f),
                R(0.325f, 0.522f, 0.076f, 0.088f, 0.1f), R(0.352f, 0.526f, 0.042f, 0.048f, 0.055f),
            },
            Head = new[]
            {
                R(0.2f, 0.53f, 0.074f, 0.095f, 0.14f), R(0.272f, 0.597f, 0.069f, 0.09f, 0.118f), R(0.338f, 0.69f, 0.054f, 0.07f, 0.088f), R(0.393f, 0.78f, 0.045f, 0.055f, 0.062f),
                R(0.435f, 0.842f, 0.043f, 0.042f, 0.052f), R(0.478f, 0.858f, 0.046f, 0.036f, 0.066f), R(0.519f, 0.828f, 0.05f, 0.036f, 0.07f), R(0.562f, 0.772f, 0.039f, 0.032f, 0.05f),
                R(0.604f, 0.715f, 0.031f, 0.027f, 0.034f), R(0.638f, 0.672f, 0.034f, 0.03f, 0.031f), R(0.657f, 0.646f, 0.027f, 0.02f, 0.021f),
            },
            Tail = new[] { R(-0.495f, 0.15f, 0.012f, 0.012f, 0.012f), R(-0.515f, 0.27f, 0.038f, 0.034f, 0.032f), R(-0.512f, 0.4f, 0.042f, 0.036f, 0.036f), R(-0.48f, 0.53f, 0.031f, 0.029f, 0.029f), R(-0.4f, 0.605f, 0.02f, 0.02f, 0.02f) },
            Fore = new[]
            {
                R(0.225f, 0.545f, 0.05f, 0.075f, 0.07f, 0f, 0.06f), R(0.24f, 0.44f, 0.05f, 0.062f, 0.056f, 0f, 0.077f), R(0.242f, 0.325f, 0.033f, 0.037f, 0.039f, 0f, 0.082f), R(0.248f, 0.225f, 0.028f, 0.031f, 0.03f, 0f, 0.082f),
                R(0.241f, 0.135f, 0.0185f, 0.02f, 0.022f, 0f, 0.082f), R(0.241f, 0.07f, 0.024f, 0.025f, 0.028f, 0f, 0.082f), R(0.253f, 0.042f, 0.0225f, 0.024f, 0.026f, 0f, 0.082f), R(0.262f, 0.01f, 0.033f, 0.04f, 0.035f, 0f, 0.082f),
            },
            Hind = new[]
            {
                R(-0.3f, 0.555f, 0.058f, 0.1f, 0.09f, 0f, 0.055f), R(-0.285f, 0.44f, 0.06f, 0.092f, 0.082f, 0f, 0.076f), R(-0.26f, 0.335f, 0.036f, 0.046f, 0.052f, 0f, 0.084f), R(-0.302f, 0.243f, 0.0265f, 0.03f, 0.038f, 0f, 0.084f),
                R(-0.314f, 0.15f, 0.019f, 0.022f, 0.023f, 0f, 0.084f), R(-0.306f, 0.074f, 0.025f, 0.026f, 0.028f, 0f, 0.084f), R(-0.294f, 0.044f, 0.0225f, 0.024f, 0.025f, 0f, 0.084f), R(-0.284f, 0.01f, 0.033f, 0.041f, 0.034f, 0f, 0.084f),
            },
        };
        static readonly Swatch[] horseLegs = { Swatch.HorseCoat, Swatch.HorseCoat, Swatch.HorseCoat, Swatch.HorseMane, Swatch.HorseMane, Swatch.HorseMane, Swatch.FeltBlack };
        static readonly Swatch[] horseFace = { Swatch.HorseCoat, Swatch.HorseCoat, Swatch.HorseCoat, Swatch.HorseCoat, Swatch.HorseCoat, Swatch.HorseCoat, Swatch.HorseCoat, Swatch.HorseCoat, Swatch.HorseMane, Swatch.HorseMane };

        static void HorseBarrel()
        {
            Body(horse.Trunk, 16, 2, true, Swatch.HorseCoat);
            Body(horse.Tail, 8, 2, true, Swatch.HorseMane);
            Locks(horse.Tail, new Vector2(3.3f, -150f), new Vector2(3.3f, 150f), new Vector2(-2.9f, 0f), 5, 0.012f, 0f, Swatch.HorseMane);
        }

        // Neck and head in one, the mane down the off side, a forelock, ears (a mule's are long), eyes, nostrils, the bridle.
        static void HorseHead(bool mule)
        {
            var r = horse.Head;
            Body(r, 14, 2, true, horseFace);
            Locks(r, new Vector2(4.6f, 2f), new Vector2(0.4f, 2f), new Vector2(-0.35f, 118f), 11, 0.022f, 0.02f, Swatch.HorseMane);
            Locks(r, new Vector2(4.7f, -10f), new Vector2(0.5f, -10f), new Vector2(-0.2f, 70f), 8, 0.03f, 0f, Swatch.HorseMane);
            Locks(r, new Vector2(4.75f, 26f), new Vector2(4.75f, -26f), new Vector2(1.5f, 0f), 3, 0.014f, 0f, Swatch.HorseMane);
            for (int side = -1; side <= 1; side += 2)
            {
                EarShell(side, new Vector3(side * 0.027f, 0.884f, 0.448f), mule ? new Vector3(side * 0.062f, 1.05f, 0.42f) : new Vector3(side * 0.04f, 0.95f, 0.462f), mule ? 0.024f : 0.016f, 0.012f, 0f, Swatch.HorseCoat, 0.55f, 0.1f);
                BeastEye(side, Skin(r, 5.75f, side * 58f, -0.003f), 0.0105f, Swatch.TimberDark, 0.25f);
                f.Blob(Skin(r, 9.05f, side * 52f, -0.002f), new Vector3(0.007f, 0.011f, 0.009f), 5, 2, Swatch.FeltBlack);
                // The bridle's cheek strap and the rein back to the hand.
                FineRod(Skin(r, 4.9f, side * 92f, 0.001f), Skin(r, 8.2f, side * 92f, 0.001f), 0.012f, 0.012f, Swatch.TimberDark);
                FineRod(Skin(r, 8.2f, side * 92f, 0.001f), new Vector3(side * 0.06f, 0.73f, 0.24f), 0.011f, 0.011f, Swatch.TimberDark);
            }
        }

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
            HorseNeck(!saddled && people == human); // the pack animal is a mule
            f.To(Limb.Base);
        }

        // One leg from the hip; bend is how far the knee or hock stands out of line.
        static void HorseLeg(Limb limb, float x, float z, float bend)
        {
            if (fine && !propHorse)
            {
                int i = System.Array.IndexOf(beastLeg, limb); var leg = Leg(horse, i);
                f.To(limb, leg[1].At);
                f.Bends(beastShin[i], leg[horse.Knee].At, horse.Soft);
                Body(leg, 9, 2, true, horseLegs);
                return;
            }
            f.To(limb, new Vector3(x, 0.44f, z));
            if (fine)
            {
                float b = bend < 0f ? -0.05f : 0.012f;
                FineLoft(new[] { new Vector3(x * 0.8f, 0.54f, z), new Vector3(x, 0.24f, z + b), new Vector3(x, 0.02f, z + 0.012f) },
                    new[] { new Vector2(0.058f, 0.1f), new Vector2(0.026f, 0.032f), new Vector2(0.032f, 0.04f) }, 4, new[] { Swatch.Horse, Swatch.HorseDark }, true);
                return;
            }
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

        static void HorseNeck(bool mule)
        {
            if (fine) { if (propHorse) PropHorseNeck(); else HorseHead(mule); return; }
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
