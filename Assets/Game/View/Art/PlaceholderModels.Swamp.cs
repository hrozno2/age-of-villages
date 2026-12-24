using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hazards round: the three creatures of Hangmoss Bayou's camps, built as the desert's are (see <see cref="FourLegs"/>).
    /// All three are this game's own inventions.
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

        // A starving black cat: high shoulders over a slung back, every rib to be seen on the flank, big paws, a long tail
        // and a small round head carried low, with two lamps of eyes.
        static readonly FourLegs lanternEye = new FourLegs
        {
            Coat = Swatch.CatCoat, Knee = 4, Soft = 0.022f,
            Trunk = new[]
            {
                H(-0.27f, 0.335f, 0.02f, 0.02f, 0.025f, 0.25f, 0.4f), H(-0.23f, 0.333f, 0.046f, 0.048f, 0.05f, 0.2f, 0.5f), H(-0.165f, 0.33f, 0.054f, 0.054f, 0.052f, 0.18f, 0.5f),
                H(-0.09f, 0.322f, 0.042f, 0.046f, 0.036f, 0.18f, 0.46f), H(-0.03f, 0.32f, 0.044f, 0.044f, 0.046f, 0.12f, 0.42f),
                H(-0.008f, 0.32f, 0.053f, 0.045f, 0.051f, 0.45f, 0.6f), H(0.014f, 0.32f, 0.046f, 0.046f, 0.056f, 0.05f, 0.4f), H(0.036f, 0.32f, 0.056f, 0.047f, 0.06f, 0.45f, 0.6f),
                H(0.058f, 0.32f, 0.049f, 0.049f, 0.064f, 0.05f, 0.4f), H(0.08f, 0.321f, 0.058f, 0.052f, 0.067f, 0.45f, 0.6f), H(0.102f, 0.322f, 0.052f, 0.056f, 0.069f, 0.08f, 0.42f),
                H(0.145f, 0.327f, 0.054f, 0.068f, 0.067f, 0.15f, 0.55f, 0f, 0.35f), H(0.19f, 0.33f, 0.04f, 0.05f, 0.052f, 0.15f, 0.5f), H(0.22f, 0.332f, 0.02f, 0.024f, 0.028f, 0.2f, 0.45f),
            },
            Head = new[]
            {
                H(0.12f, 0.335f, 0.038f, 0.046f, 0.054f, 0.15f, 0.5f), H(0.185f, 0.362f, 0.036f, 0.04f, 0.045f, 0.15f, 0.5f), H(0.236f, 0.392f, 0.034f, 0.034f, 0.037f, 0.15f, 0.48f),
                H(0.272f, 0.41f, 0.042f, 0.036f, 0.037f, 0.2f, 0.48f), H(0.306f, 0.414f, 0.049f, 0.036f, 0.038f, 0.25f, 0.5f), H(0.336f, 0.407f, 0.042f, 0.029f, 0.031f, 0.3f, 0.52f),
                H(0.36f, 0.396f, 0.027f, 0.02f, 0.021f, 0.5f, 0.6f), H(0.382f, 0.389f, 0.021f, 0.014f, 0.015f, 0.65f, 0.6f),
            },
            Jaw = new[] { H(0.31f, 0.381f, 0.034f, 0.008f, 0.017f, 0.3f, 0.5f), H(0.344f, 0.3745f, 0.024f, 0.006f, 0.014f, 0.45f, 0.6f), H(0.37f, 0.371f, 0.016f, 0.004f, 0.01f, 0.6f, 0.7f) },
            Tail = new[]
            {
                H(-0.59f, 0.23f, 0.0085f, 0.0085f, 0.0085f, 0.1f, 0f), H(-0.55f, 0.18f, 0.012f, 0.012f, 0.012f, 0.25f, 0.1f), H(-0.48f, 0.17f, 0.0125f, 0.0125f, 0.0125f, 0.35f, 0.15f),
                H(-0.42f, 0.215f, 0.013f, 0.013f, 0.013f, 0.4f, 0.2f), H(-0.37f, 0.285f, 0.0135f, 0.0135f, 0.0135f, 0.42f, 0.25f), H(-0.31f, 0.335f, 0.0145f, 0.0145f, 0.0145f, 0.45f, 0.25f),
                H(-0.25f, 0.348f, 0.018f, 0.018f, 0.018f, 0.45f, 0.3f),
            },
            Fore = new[]
            {
                H(0.13f, 0.362f, 0.02f, 0.036f, 0.032f, 0.4f, 0.55f, 0.03f), H(0.15f, 0.3f, 0.0255f, 0.036f, 0.032f, 0.35f, 0.42f, 0.041f), H(0.132f, 0.24f, 0.0205f, 0.025f, 0.026f, 0.3f, 0.36f, 0.045f),
                H(0.13f, 0.17f, 0.0155f, 0.0175f, 0.0175f, 0.26f, 0.32f, 0.046f), H(0.133f, 0.1f, 0.0135f, 0.0145f, 0.015f, 0.2f, 0.28f, 0.046f), H(0.134f, 0.055f, 0.013f, 0.0135f, 0.0145f, 0.16f, 0.25f, 0.046f),
                H(0.15f, 0.015f, 0.021f, 0.029f, 0.019f, 0.12f, 0.3f, 0.046f),
            },
            Hind = new[]
            {
                H(-0.195f, 0.358f, 0.02f, 0.038f, 0.036f, 0.4f, 0.52f, 0.028f), H(-0.17f, 0.29f, 0.033f, 0.054f, 0.046f, 0.34f, 0.42f, 0.04f), H(-0.146f, 0.228f, 0.0245f, 0.033f, 0.037f, 0.3f, 0.36f, 0.045f),
                H(-0.184f, 0.168f, 0.015f, 0.0185f, 0.021f, 0.26f, 0.32f, 0.046f), H(-0.23f, 0.116f, 0.0128f, 0.0145f, 0.0175f, 0.22f, 0.3f, 0.046f), H(-0.219f, 0.055f, 0.0125f, 0.0135f, 0.0135f, 0.16f, 0.25f, 0.046f),
                H(-0.198f, 0.015f, 0.0205f, 0.0295f, 0.018f, 0.12f, 0.3f, 0.046f),
            },
        };

        static void LanternEye()
        {
            var b = lanternEye; var coat = b.Coat;
            Beast(b);
            Pelt(b.Trunk, coat, 12.2f, -70f, 70f, -1.3f, 6f, 7, 0.006f);
            f.To(Limb.Upper);
            for (int i = 0; i < 3; i++) Pelt(b.Head, coat, 0.9f + i * 0.8f, -165f, 165f, -0.9f, 0f, 9, 0.007f);
            for (int side = -1; side <= 1; side += 2)
            {
                Teeth(b.Head, new Vector2(6.75f, side * 140f), new Vector2(5.6f, side * 125f), 3, new Vector3(0f, -0.007f, 0f), 2.6f, Swatch.OldBone);
                EarShell(side, new Vector3(side * 0.03f, 0.436f, 0.292f), new Vector3(side * 0.052f, 0.496f, 0.282f), 0.022f, 0.014f, 0.15f, coat, 0.4f, 0.95f);
                BeastEye(side, Skin(b.Head, 5.05f, side * 47f, -0.002f), 0.0125f, Swatch.GoldFleck, 1.1f, 0.2f, 0.17f);
            }
            f.Blob(new Vector3(0f, 0.3905f, 0.3915f), new Vector3(0.009f, 0.0065f, 0.006f), 6, 3, Swatch.FeltBlack);
            f.To(Limb.Base);
        }

        // A great bog gator: wide and low, legs out to the sides, rows of keeled plates from the neck to the end of a heavy
        // tail, a long flat snout, pale below and black-green above.
        static readonly FourLegs mudjaw = new FourLegs
        {
            Coat = Swatch.GatorHide, Knee = 3, Soft = 0.03f,
            Trunk = new[]
            {
                H(-0.33f, 0.15f, 0.07f, 0.065f, 0.062f, 0.05f, 0.75f), H(-0.26f, 0.158f, 0.118f, 0.085f, 0.08f, 0.02f, 0.8f), H(-0.14f, 0.165f, 0.165f, 0.095f, 0.095f, 0f, 0.82f),
                H(-0.01f, 0.17f, 0.182f, 0.1f, 0.1f, 0f, 0.82f), H(0.11f, 0.172f, 0.16f, 0.095f, 0.092f, 0f, 0.8f), H(0.19f, 0.172f, 0.122f, 0.085f, 0.082f, 0.02f, 0.8f), H(0.25f, 0.17f, 0.075f, 0.065f, 0.062f, 0.05f, 0.75f),
            },
            Head = new[]
            {
                H(0.19f, 0.172f, 0.112f, 0.08f, 0.078f, 0.02f, 0.8f), H(0.27f, 0.176f, 0.104f, 0.073f, 0.07f, 0.02f, 0.78f), H(0.34f, 0.183f, 0.11f, 0.066f, 0.05f, 0.1f, 0.74f),
                H(0.4f, 0.188f, 0.102f, 0.056f, 0.03f, 0.25f, 0.72f), H(0.46f, 0.178f, 0.084f, 0.036f, 0.022f, 0.3f, 0.7f), H(0.54f, 0.166f, 0.074f, 0.027f, 0.018f, 0.3f, 0.7f),
                H(0.61f, 0.159f, 0.073f, 0.025f, 0.017f, 0.3f, 0.72f), H(0.66f, 0.158f, 0.068f, 0.029f, 0.015f, 0.3f, 0.78f), H(0.695f, 0.154f, 0.044f, 0.02f, 0.01f, 0.3f, 0.8f),
            },
            Jaw = new[]
            {
                H(0.31f, 0.14f, 0.098f, 0.012f, 0.038f, 0f, 0.3f), H(0.4f, 0.14f, 0.09f, 0.01f, 0.032f, 0f, 0.3f), H(0.5f, 0.139f, 0.074f, 0.008f, 0.024f, 0f, 0.3f),
                H(0.6f, 0.14f, 0.066f, 0.007f, 0.018f, 0f, 0.35f), H(0.675f, 0.142f, 0.046f, 0.005f, 0.012f, 0.05f, 0.4f),
            },
            Tail = new[]
            {
                H(-0.82f, 0.032f, 0.01f, 0.026f, 0.014f, 0.2f, 0.95f, 0.112f, 0.5f), H(-0.73f, 0.052f, 0.02f, 0.044f, 0.028f, 0.15f, 0.92f, 0.066f, 0.5f), H(-0.62f, 0.078f, 0.033f, 0.054f, 0.042f, 0.12f, 0.88f, 0.03f, 0.5f),
                H(-0.5f, 0.11f, 0.05f, 0.06f, 0.054f, 0.08f, 0.85f, 0.008f, 0.45f), H(-0.38f, 0.14f, 0.072f, 0.066f, 0.062f, 0.05f, 0.82f, 0f, 0.3f), H(-0.27f, 0.155f, 0.09f, 0.07f, 0.07f, 0.03f, 0.8f),
            },
            Fore = new[]
            {
                H(0.15f, 0.185f, 0.05f, 0.05f, 0.05f, 0.4f, 0.6f, 0.1f), H(0.15f, 0.15f, 0.052f, 0.046f, 0.046f, 0.35f, 0.55f, 0.165f), H(0.13f, 0.105f, 0.04f, 0.034f, 0.036f, 0.35f, 0.5f, 0.212f),
                H(0.15f, 0.055f, 0.03f, 0.028f, 0.03f, 0.35f, 0.55f, 0.22f), H(0.178f, 0.014f, 0.042f, 0.05f, 0.034f, 0.45f, 0.65f, 0.232f),
            },
            Hind = new[]
            {
                H(-0.2f, 0.18f, 0.055f, 0.065f, 0.065f, 0.4f, 0.6f, 0.09f), H(-0.185f, 0.15f, 0.06f, 0.06f, 0.06f, 0.35f, 0.55f, 0.16f), H(-0.165f, 0.11f, 0.046f, 0.042f, 0.044f, 0.35f, 0.5f, 0.216f),
                H(-0.21f, 0.058f, 0.031f, 0.03f, 0.033f, 0.35f, 0.55f, 0.224f), H(-0.178f, 0.014f, 0.044f, 0.062f, 0.036f, 0.45f, 0.65f, 0.238f),
            },
        };

        static void Mudjaw()
        {
            var b = mudjaw; var plate = new Vector3(0f, 0.034f, -0.016f);
            Beast(b);
            for (int side = -1; side <= 1; side += 2)
            {
                // Keeled plates: four rows along the back, two on the tail that meet in one high comb.
                f.To(Limb.Base);
                Plates(b.Trunk, new Vector2(5.8f, side * 12f), new Vector2(0.3f, side * 14f), 11, plate);
                Plates(b.Trunk, new Vector2(5.6f, side * 34f), new Vector2(0.4f, side * 36f), 10, plate * 0.75f);
                f.To(Limb.LegL);
                Plates(b.Tail, new Vector2(0.4f, side * 14f), new Vector2(3f, side * 7f), 7, plate * 1.15f);
                f.To(Limb.Upper);
                Plates(b.Head, new Vector2(2.1f, side * 13f), new Vector2(0.4f, side * 15f), 4, plate * 0.8f);
                Teeth(b.Head, new Vector2(7.4f, side * 118f), new Vector2(3.6f, side * 106f), 11, new Vector3(side * 0.002f, -0.021f, 0f), 1.1f, Swatch.OldBone);
                f.Blob(Skin(b.Head, 3.1f, side * 30f, 0.002f), new Vector3(0.026f, 0.025f, 0.032f), 7, 4, b.Coat);
                BeastEye(side, Skin(b.Head, 3.2f, side * 38f, 0.02f), 0.0125f, Swatch.GoldFleck, 0.5f, 0.35f, 0.2f);
                f.Blob(Skin(b.Head, 7.3f, side * 26f, -0.001f), new Vector3(0.012f, 0.009f, 0.014f), 6, 3, Swatch.FeltBlack);
                f.To(Limb.Head);
                Teeth(b.Jaw, new Vector2(3.9f, side * 72f), new Vector2(1f, side * 80f), 8, new Vector3(side * 0.003f, 0.019f, 0f), 1.4f, Swatch.OldBone);
            }
            f.To(Limb.LegL);
            Plates(b.Tail, new Vector2(2.9f, 0f), new Vector2(4.95f, 0f), 8, plate * 1.3f);
            for (int i = 0; i < 4; i++)
            {
                f.To(beastLeg[i]);
                Teeth(Leg(b, i), new Vector2(3.95f, -44f), new Vector2(3.95f, 44f), 4, new Vector3(0f, -0.01f, 0.026f), 0.9f, Swatch.FeltBlack);
            }
            f.To(Limb.Base);
        }

        // Keeled plates in a row over the skin, each a low sawtooth leaning back, to be seen from both sides.
        static void Plates(Girth[] r, Vector2 from, Vector2 to, int plates, Vector3 way)
        {
            int cols = (fine ? plates : (plates + 1) / 2) * 2 + 1;
            Fall(cols, 1, false, true, One(Swatch.GatorHide), (i, t) =>
            {
                var on = Vector2.Lerp(from, to, i / (cols - 1f));
                var root = Skin(r, on.x, on.y, -0.004f);
                return t == 0f || (i & 1) == 0 ? root : root + way * (0.6f + 0.6f * Uneven(i * 3 + plates));
            }, (i, t) => 0.85f - 0.4f * t);
        }

        // Old Hollowback, the bayou's guard: as heavy as a bison, bark for a hide and moss for a coat. Its back has caved in;
        // the bones round the hollow stand up out of the skin and bend over it, and something pale rots down inside.
        static readonly FourLegs hollowback = new FourLegs
        {
            Coat = Swatch.StumpHide, Knee = 2, Soft = 0.06f,
            Trunk = new[]
            {
                H(-0.45f, 0.45f, 0.07f, 0.08f, 0.09f, 0.4f, 0.5f), H(-0.39f, 0.455f, 0.175f, 0.16f, 0.18f, 0.45f, 0.35f), H(-0.26f, 0.465f, 0.235f, 0.19f, 0.215f, 0.5f, 0.35f),
                H(-0.12f, 0.475f, 0.255f, 0.145f, 0.23f, 0.5f, 0.8f), H(0.03f, 0.49f, 0.262f, 0.15f, 0.24f, 0.5f, 0.85f), H(0.16f, 0.51f, 0.258f, 0.225f, 0.25f, 0.5f, 0.4f),
                H(0.26f, 0.52f, 0.232f, 0.265f, 0.24f, 0.5f, 0.3f, 0f, 0.15f), H(0.35f, 0.5f, 0.165f, 0.19f, 0.19f, 0.5f, 0.35f), H(0.41f, 0.47f, 0.08f, 0.1f, 0.1f, 0.5f, 0.4f),
            },
            Head = new[]
            {
                H(0.24f, 0.5f, 0.16f, 0.19f, 0.17f, 0.5f, 0.3f), H(0.37f, 0.475f, 0.148f, 0.155f, 0.15f, 0.5f, 0.32f), H(0.47f, 0.445f, 0.132f, 0.118f, 0.12f, 0.5f, 0.36f),
                H(0.55f, 0.415f, 0.134f, 0.104f, 0.095f, 0.5f, 0.4f), H(0.61f, 0.375f, 0.1f, 0.072f, 0.07f, 0.55f, 0.5f), H(0.68f, 0.335f, 0.076f, 0.054f, 0.045f, 0.6f, 0.55f),
                H(0.74f, 0.31f, 0.072f, 0.05f, 0.036f, 0.7f, 0.65f), H(0.775f, 0.298f, 0.05f, 0.034f, 0.022f, 0.8f, 0.75f),
            },
            Jaw = new[]
            {
                H(0.53f, 0.325f, 0.088f, 0.015f, 0.05f, 0.5f, 0.6f), H(0.61f, 0.298f, 0.074f, 0.012f, 0.042f, 0.5f, 0.6f), H(0.69f, 0.274f, 0.062f, 0.01f, 0.032f, 0.55f, 0.65f), H(0.745f, 0.262f, 0.042f, 0.008f, 0.02f, 0.6f, 0.7f),
            },
            Tail = new[] { H(-0.585f, 0.24f, 0.014f, 0.014f, 0.014f, 0.6f, 0.6f), H(-0.56f, 0.35f, 0.034f, 0.034f, 0.034f, 0.4f, 0.5f), H(-0.5f, 0.45f, 0.046f, 0.046f, 0.046f, 0.35f, 0.5f), H(-0.42f, 0.5f, 0.055f, 0.055f, 0.055f, 0.35f, 0.5f) },
            Fore = new[]
            {
                H(0.21f, 0.53f, 0.09f, 0.125f, 0.115f, 0.35f, 0.35f, 0.13f), H(0.22f, 0.4f, 0.1f, 0.112f, 0.105f, 0.4f, 0.42f, 0.168f), H(0.21f, 0.275f, 0.08f, 0.086f, 0.088f, 0.45f, 0.5f, 0.18f),
                H(0.212f, 0.17f, 0.066f, 0.069f, 0.07f, 0.5f, 0.55f, 0.182f), H(0.216f, 0.085f, 0.065f, 0.067f, 0.067f, 0.6f, 0.6f, 0.182f), H(0.236f, 0.024f, 0.08f, 0.094f, 0.076f, 0.7f, 0.65f, 0.182f),
            },
            Hind = new[]
            {
                H(-0.29f, 0.5f, 0.1f, 0.135f, 0.13f, 0.35f, 0.35f, 0.12f), H(-0.28f, 0.38f, 0.105f, 0.13f, 0.12f, 0.4f, 0.42f, 0.158f), H(-0.258f, 0.262f, 0.08f, 0.09f, 0.095f, 0.45f, 0.5f, 0.172f),
                H(-0.292f, 0.165f, 0.063f, 0.067f, 0.072f, 0.5f, 0.55f, 0.174f), H(-0.3f, 0.085f, 0.062f, 0.064f, 0.067f, 0.6f, 0.6f, 0.174f), H(-0.268f, 0.024f, 0.077f, 0.1f, 0.072f, 0.7f, 0.65f, 0.174f),
            },
        };

        static void Hollowback()
        {
            var b = hollowback;
            Beast(b);
            // The bones round the hollow, bent in over it.
            for (int i = 0; i < 6; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float t = 1.7f + i * 0.72f, tall = 0.2f + 0.08f * Uneven(i * 2 + side) - 0.02f * Mathf.Abs(i - 3f);
                    var foot = Skin(b.Trunk, t, side * (i == 0 || i == 5 ? 26f : 40f), -0.03f);
                    Tube(new[] { foot, foot + new Vector3(side * 0.035f, tall * 0.55f, -0.02f), foot + new Vector3(side * (0.02f - 0.05f * Uneven(i)), tall, -0.075f) }, new[] { 0.036f, 0.025f, 0.006f }, fine ? Detail(7) : 4, One(b.Coat), 2, 0f, 0.8f, 0.08f);
                }
            f.Blob(Skin(b.Trunk, 3.5f, 0f, -0.012f), new Vector3(0.075f, 0.03f, 0.12f), 9, 4, Swatch.HangMoss);
            // Moss hanging from its flanks, its neck and its throat.
            for (int i = 0; i < 9; i += fine ? 1 : 2)
            {
                float t = 0.9f + 0.62f * i, high = 48f + 44f * Uneven(i * 5);
                Locks(b.Trunk, new Vector2(t, (i & 1) == 0 ? high : -high), new Vector2(t + 1.3f, (i & 1) == 0 ? high : -high), new Vector2(0f, (i & 1) == 0 ? 42f : -42f), 7, 0.014f, 0.1f + 0.1f * Uneven(i), Swatch.HangMoss);
            }
            f.To(Limb.Upper);
            Mat(b.Head, 0.7f, 2.9f, 70f, 104f, 9, 0.012f, 0.14f, Swatch.HangMoss);
            for (int side = -1; side <= 1; side += 2)
            {
                // Horns like snapped branches, tusks, small eyes far back under the brow.
                var root = Skin(b.Head, 2.9f, side * 62f, -0.02f);
                Tube(new[] { root, root + new Vector3(side * 0.1f, 0.035f, 0f), root + new Vector3(side * 0.165f, 0.12f, 0.03f), root + new Vector3(side * 0.15f, side > 0 ? 0.2f : 0.25f, 0.075f) },
                    new[] { 0.04f, 0.034f, 0.022f, side > 0 ? 0.012f : 0.004f }, Detail(8), One(Swatch.Bark), 2, 0f, 0.1f, 0.85f);
                BeastEye(side, Skin(b.Head, 3.55f, side * 56f, -0.003f), 0.015f, Swatch.GoldFleck, 0.9f, 0.05f);
                f.Blob(Skin(b.Head, 6.75f, side * 34f, -0.002f), new Vector3(0.015f, 0.011f, 0.013f), 6, 3, Swatch.FeltBlack);
            }
            f.To(Limb.Head);
            for (int side = -1; side <= 1; side += 2)
            {
                var root = Skin(b.Jaw, 2.2f, side * 76f, -0.012f);
                Tube(new[] { root, root + new Vector3(side * 0.024f, 0.045f, 0.012f), root + new Vector3(side * 0.02f, 0.095f, 0.006f) }, new[] { 0.014f, 0.011f, 0.003f }, 6, One(Swatch.OldBone), 2, 0f, 0.3f, 0.95f);
            }
            for (int i = 0; i < 4; i++)
            {
                f.To(beastLeg[i]);
                Teeth(Leg(b, i), new Vector2(4.95f, -52f), new Vector2(4.95f, 52f), 4, new Vector3(0f, -0.018f, 0.03f), 0.9f, Swatch.FeltBlack);
            }
            f.To(Limb.Base);
        }
    }
}
