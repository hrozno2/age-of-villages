using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hazards round: the three creatures of Hangmoss Bayou's camps, in the same parts as the desert's (four
    /// rigged legs, a neck part, glow parts for the eyes), drawn smooth on Medium and High. All three are this game's own inventions.
    /// </summary>
    public static partial class PlaceholderModels
    {
        /// <summary>True for the swamp camp creatures (drawn as animals: no race, no team colours).</summary>
        static bool SwampCreature(string id) { return id == "lanterneye" || id == "mudjaw" || id == "hollowback"; }

        /// <summary>Builds a swamp creature's figure; false when the id is not one.</summary>
        static bool Swamp(string id, out float height)
        {
            switch (id)
            {
                case "lanterneye": LanternEye(); height = 0.5f; return true;
                case "mudjaw": Mudjaw(); height = 0.46f; return true;
                case "hollowback": Hollowback(); height = 0.95f; return true;
                default: height = 0f; return false;
            }
        }

        static void LanternEye()
        {
            // A night stalker: gaunt and black on long bent legs, the shoulders higher than the hips, ribs showing pale, a
            // whip tail, and a small head that is mostly two round yellow eyes, bright enough to see across the swamp.
            BeastLegs(0.32f, 0.16f, -0.16f, 0.06f, 0.055f, 0.026f, 0.06f, Swatch.FeltBlack, Swatch.FeltBlack);
            Loft(new[] { new Vector3(0f, 0.31f, -0.24f), new Vector3(0f, 0.34f, -0.14f), new Vector3(0f, 0.37f, 0.02f), new Vector3(0f, 0.39f, 0.15f), new Vector3(0f, 0.4f, 0.23f) },
                new[] { new Vector2(0.03f, 0.035f), new Vector2(0.06f, 0.07f), new Vector2(0.042f, 0.05f), new Vector2(0.07f, 0.1f), new Vector2(0.04f, 0.05f) }, 6,
                new[] { Swatch.FeltBlack, Swatch.FeltBlack, Swatch.Felt, Swatch.FeltBlack });
            for (int i = 0; i < 3; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = 0.035f + i * 0.045f, x = side * (0.056f + i * 0.008f);
                    Rod(new Vector3(x, 0.335f, z), new Vector3(x * 0.92f, 0.425f, z + 0.012f), 0.014f, 0.01f, Swatch.Weathered);
                }
            Loft(new[] { new Vector3(0f, 0.33f, -0.22f), new Vector3(0f, 0.44f, -0.37f), new Vector3(0f, 0.4f, -0.5f), new Vector3(0f, 0.46f, -0.58f) },
                new[] { new Vector2(0.022f, 0.022f), new Vector2(0.015f, 0.015f), new Vector2(0.014f, 0.014f), new Vector2(0.004f, 0.004f) }, 3, new[] { Swatch.FeltBlack, Swatch.FeltBlack, Swatch.FeltBlack }, false);
            f.To(Limb.Neck, new Vector3(0f, 0.4f, 0.19f));
            Loft(new[] { new Vector3(0f, 0.39f, 0.17f), new Vector3(0f, 0.48f, 0.27f) }, new[] { new Vector2(0.042f, 0.05f), new Vector2(0.034f, 0.036f) }, 5, new[] { Swatch.FeltBlack }, false);
            Loft(new[] { new Vector3(0f, 0.51f, 0.22f), new Vector3(0f, 0.505f, 0.29f), new Vector3(0f, 0.475f, 0.37f) }, new[] { new Vector2(0.045f, 0.04f), new Vector2(0.075f, 0.06f), new Vector2(0.03f, 0.024f) }, 6, new[] { Swatch.FeltBlack, Swatch.Felt });
            for (int side = -1; side <= 1; side += 2)
            {
                Ear(new Vector3(side * 0.045f, 0.54f, 0.26f), new Vector3(side * 0.09f, 0.67f, 0.22f), 0.026f, Swatch.FeltBlack, Swatch.Felt);
                f.Gem(new Vector3(side * 0.042f, 0.515f, 0.325f), 0.036f, Swatch.Hay);
            }
            f.To(Limb.Base);
        }

        static void Mudjaw()
        {
            // A bog lurker: low and very wide, a double row of mossy plates down the back on to a heavy dragging tail, legs
            // splayed out, and a flat jaw half as long as the rest of it, a little open, with pale teeth down both sides.
            Limb[] legs = { Limb.LegBL, Limb.LegBR, Limb.LegFL, Limb.LegFR };
            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f, z = i < 2 ? -0.2f : 0.15f;
                f.To(legs[i], new Vector3(side * 0.16f, 0.16f, z));
                Rod(new Vector3(side * 0.14f, 0.18f, z), new Vector3(side * 0.28f, 0.11f, z), 0.11f, 0.08f, Swatch.Juniper);
                if (fine) FineLoft(new[] { new Vector3(side * 0.285f, 0.13f, z), new Vector3(side * 0.285f, 0.06f, z + 0.02f), new Vector3(side * 0.29f, 0.015f, z + 0.05f) },
                    new[] { new Vector2(0.04f, 0.035f), new Vector2(0.045f, 0.05f), new Vector2(0.06f, 0.075f) }, 5, new[] { Swatch.Juniper, Swatch.Pine }, true); // a webbed foot
                else f.Taper(new Vector3(side * 0.285f, 0f, z + 0.035f), new Vector2(0.1f, 0.15f), new Vector2(0.075f, 0.07f), 0.12f, Swatch.Pine, Swatch.Juniper, new Vector2(0f, -0.035f));
            }
            f.To(Limb.Base);
            Loft(new[] { new Vector3(0f, 0.04f, -0.78f), new Vector3(0f, 0.09f, -0.55f), new Vector3(0f, 0.16f, -0.32f), new Vector3(0f, 0.18f, -0.05f), new Vector3(0f, 0.18f, 0.16f), new Vector3(0f, 0.17f, 0.27f) },
                new[] { new Vector2(0.015f, 0.02f), new Vector2(0.06f, 0.07f), new Vector2(0.15f, 0.11f), new Vector2(0.23f, 0.14f), new Vector2(0.2f, 0.125f), new Vector2(0.13f, 0.09f) }, 7,
                new[] { Swatch.Pine, Swatch.Juniper, Swatch.Juniper, Swatch.Juniper, Swatch.Juniper }, true, Mathf.PI * 0.5f);
            for (int i = 0; i < 6; i++)
            {
                float z = 0.16f - i * 0.125f, y = i < 3 ? 0.29f - i * 0.012f : 0.265f - (i - 2) * 0.052f, wide = i < 4 ? 0.07f : 0.03f, tall = i < 4 ? 0.075f : 0.06f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var root = new Vector3(side * wide, y - 0.02f, z); var tip = new Vector3(side * wide * 1.2f, y + tall, z - 0.07f);
                    if (fine) { FineRod(root, tip, 0.075f, 0.012f, Swatch.Pine); continue; } // a rounded horn of a plate
                    var a = root + new Vector3(0f, 0f, 0.06f); var b = root - new Vector3(0.03f, 0f, 0.05f); var c = root + new Vector3(0.03f, 0f, -0.05f);
                    f.Tri(a, b, tip, Swatch.Pine); f.Tri(c, a, tip, Swatch.Pine); f.Tri(b, c, tip, Swatch.Pine);
                }
            }
            f.To(Limb.Neck, new Vector3(0f, 0.18f, 0.24f));
            // The upper jaw: wide at the cheeks, drawn in, broad again at the nose. The lower one hangs open under it.
            Loft(new[] { new Vector3(0f, 0.2f, 0.2f), new Vector3(0f, 0.22f, 0.32f), new Vector3(0f, 0.21f, 0.48f), new Vector3(0f, 0.21f, 0.62f), new Vector3(0f, 0.19f, 0.68f) },
                new[] { new Vector2(0.15f, 0.1f), new Vector2(0.18f, 0.085f), new Vector2(0.11f, 0.05f), new Vector2(0.115f, 0.05f), new Vector2(0.08f, 0.03f) }, 6, new[] { Swatch.Juniper, Swatch.Juniper, Swatch.Juniper, Swatch.Pine });
            if (fine) FineLoft(new[] { new Vector3(0f, 0.11f, 0.2f), new Vector3(0f, 0.085f, 0.36f), new Vector3(0f, 0.08f, 0.52f), new Vector3(0f, 0.09f, 0.64f) },
                new[] { new Vector2(0.12f, 0.04f), new Vector2(0.13f, 0.032f), new Vector2(0.1f, 0.028f), new Vector2(0.07f, 0.022f) }, 6, new[] { Swatch.RockDark, Swatch.Juniper, Swatch.Juniper }, true); // the lower jaw
            else f.Taper(new Vector3(0f, 0.06f, 0.42f), new Vector2(0.16f, 0.4f), new Vector2(0.22f, 0.46f), 0.05f, Swatch.RockDark, Swatch.Brick);
            for (int i = 0; i < 4; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = 0.4f + i * 0.075f, x = side * (i == 0 ? 0.125f : 0.108f);
                    if (fine) { FineRod(new Vector3(x, 0.195f, z), new Vector3(x, 0.125f, z), 0.03f, 0.006f, Swatch.Canvas); continue; }
                    f.Tri(new Vector3(x, 0.19f, z - 0.022f), new Vector3(x, 0.125f, z), new Vector3(x, 0.19f, z + 0.022f), Swatch.Canvas);
                    f.Tri(new Vector3(x, 0.19f, z + 0.022f), new Vector3(x, 0.125f, z), new Vector3(x, 0.19f, z - 0.022f), Swatch.Canvas);
                }
            for (int side = -1; side <= 1; side += 2)
            {
                f.Blob(new Vector3(side * 0.1f, 0.29f, 0.33f), Vector3.one * 0.05f, 5, 2, Swatch.Pine);
                f.Gem(new Vector3(side * 0.12f, 0.305f, 0.36f), 0.028f, Swatch.Crop);
            }
            f.To(Limb.Base);
        }

        static void Hollowback()
        {
            // Old Hollowback, the bayou's guard: a hulking beast grown over like a rotten cypress stump. Bark hide,
            // hanging moss, a back split open and hollow with a sick light down inside, and a low heavy head.
            BeastLegs(0.4f, 0.28f, -0.26f, 0.21f, 0.19f, 0.13f, 0.05f, Swatch.Bark, Swatch.TimberDark);
            Loft(new[] { new Vector3(0f, 0.42f, -0.46f), new Vector3(0f, 0.48f, -0.3f), new Vector3(0f, 0.53f, -0.02f), new Vector3(0f, 0.55f, 0.24f), new Vector3(0f, 0.48f, 0.42f) },
                new[] { new Vector2(0.14f, 0.14f), new Vector2(0.28f, 0.24f), new Vector2(0.32f, 0.26f), new Vector2(0.32f, 0.29f), new Vector2(0.17f, 0.18f) }, 8,
                new[] { Swatch.Bark, Swatch.Bark, Swatch.Bark, Swatch.Bark });
            // The hollow: a ring of broken trunk on the back, dark inside, a pale rot at the bottom.
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f;
                var at = new Vector3(Mathf.Cos(a) * 0.17f, 0.7f, -0.04f + Mathf.Sin(a) * 0.19f);
                Rod(at, at + new Vector3(Mathf.Cos(a) * 0.09f, 0.16f + (i % 3) * 0.08f, Mathf.Sin(a) * 0.09f), 0.15f, 0.035f, i % 2 == 0 ? Swatch.TimberDark : Swatch.Bark);
            }
            if (fine) f.Blob(new Vector3(0, 0.72f, -0.04f), new Vector3(0.15f, 0.025f, 0.17f), 8, 3, Swatch.FeltBlack);
            else f.Block(new Vector3(0, 0.72f, -0.04f), new Vector3(0.24f, 0.02f, 0.28f), Swatch.FeltBlack);
            f.Blob(new Vector3(0, 0.76f, -0.04f), new Vector3(0.09f, 0.03f, 0.11f), 6, 3, Swatch.Crop);
            // Moss hanging off the flanks.
            for (int i = -2; i <= 2; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = i * 0.13f, low = i % 2 == 0 ? 0.2f : 0.3f;
                    var a = new Vector3(side * 0.31f, 0.6f, z - 0.075f); var b = new Vector3(side * 0.31f, 0.6f, z + 0.075f); var tip = new Vector3(side * 0.35f, low, z + 0.02f);
                    f.Tri(a, b, tip, i % 2 == 0 ? Swatch.Juniper : Swatch.Pine); f.Tri(b, a, tip, i % 2 == 0 ? Swatch.Juniper : Swatch.Pine);
                }
            f.To(Limb.Neck, new Vector3(0f, 0.5f, 0.36f));
            Loft(new[] { new Vector3(0f, 0.47f, 0.34f), new Vector3(0f, 0.46f, 0.5f), new Vector3(0f, 0.4f, 0.66f), new Vector3(0f, 0.36f, 0.76f) },
                new[] { new Vector2(0.16f, 0.16f), new Vector2(0.18f, 0.15f), new Vector2(0.12f, 0.09f), new Vector2(0.1f, 0.06f) }, 7, new[] { Swatch.Bark, Swatch.Bark, Swatch.TimberDark });
            if (fine) FineLoft(new[] { new Vector3(0f, 0.31f, 0.44f), new Vector3(0f, 0.27f, 0.58f), new Vector3(0f, 0.265f, 0.72f) },
                new[] { new Vector2(0.12f, 0.06f), new Vector2(0.11f, 0.05f), new Vector2(0.07f, 0.035f) }, 6, new[] { Swatch.TimberDark, Swatch.TimberDark }, true); // the heavy lower jaw
            else f.Taper(new Vector3(0, 0.22f, 0.6f), new Vector2(0.12f, 0.2f), new Vector2(0.2f, 0.28f), 0.09f, Swatch.TimberDark, Swatch.FeltBlack);
            // Two stub horns like snapped branches, and small deep-set eyes.
            Rod(new Vector3(-0.12f, 0.53f, 0.48f), new Vector3(-0.32f, 0.74f, 0.44f), 0.09f, 0.02f, Swatch.TimberDark);
            Rod(new Vector3(0.12f, 0.53f, 0.48f), new Vector3(0.28f, 0.66f, 0.54f), 0.09f, 0.045f, Swatch.TimberDark);
            f.Gem(new Vector3(-0.095f, 0.485f, 0.6f), 0.036f, Swatch.Crop);
            f.Gem(new Vector3(0.095f, 0.485f, 0.6f), 0.036f, Swatch.Crop);
            f.To(Limb.Base);
        }
    }
}
