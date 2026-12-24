using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The desert's camp animals, coyote and grizzly: their measures (see <see cref="FourLegs"/>), and what is theirs alone.
    /// </summary>
    public static partial class PlaceholderModels
    {
        /// <summary>Four legs with a bend at the knee or hock: thigh thick, paw wide. Base stays selected.</summary>
        static void BeastLegs(float hip, float shoulderZ, float hipZ, float halfX, float thigh, float paw, float hock, Swatch leg, Swatch foot)
        {
            Limb[] legs = { Limb.LegBL, Limb.LegBR, Limb.LegFL, Limb.LegFR };
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1 : 1) * halfX, z = i < 2 ? hipZ : shoulderZ, bend = i < 2 ? -hock : hock * 0.35f;
                f.To(legs[i], new Vector3(x, hip, z));
                Loft(new[] { new Vector3(x, hip + thigh * 0.5f, z), new Vector3(x, hip * 0.45f, z + bend), new Vector3(x, 0f, z + paw * 0.2f) },
                    new[] { new Vector2(thigh * 0.75f, thigh * (i < 2 ? 1.25f : 1f)), new Vector2(paw * 0.62f, paw * 0.75f), new Vector2(paw * 0.85f, paw * 1.2f) }, 4, new[] { leg, foot }, false, Mathf.PI * 0.25f);
            }
            f.To(Limb.Base);
        }

        static void Ear(Vector3 root, Vector3 tip, float half, Swatch back, Swatch inside)
        {
            if (fine) { Tube(new[] { root, Vector3.Lerp(root, tip, 0.45f), tip }, new[] { half * 0.95f, half * 0.75f, 0.003f }, 6, One(back), 2); return; }
            var w = new Vector3(half, 0f, 0f);
            f.Tri(root - w, tip, root + w, back);
            f.Tri(root + w, tip, root - w, inside);
        }

        /// <summary>A small painted eye on the side of the head, looking out and forward.</summary>
        static void BeastEye(int side, Vector3 at, float r)
        {
            if (fine) { f.Blob(at, new Vector3(r * 0.55f, r, r), 6, 4, Swatch.FeltBlack); return; }
            var u = new Vector3(0f, r, 0f); var v = new Vector3(-side * r * 0.8f, 0f, r);
            if (side > 0) f.Quad(at - u - v, at + u - v, at + u + v, at - u + v, Swatch.FeltBlack);
            else f.Quad(at - u + v, at + u + v, at + u - v, at - u - v, Swatch.FeltBlack);
        }

        // A lean dog of the badlands: long legs, a deep chest and a tucked belly, a narrow face. Cream below, rusty at the
        // legs and muzzle, a grizzled dark saddle, a thick tail with a black tip.
        static readonly FourLegs coyote = new FourLegs
        {
            Coat = Swatch.CoyoteCoat, Knee = 4, Soft = 0.022f,
            Trunk = new[]
            {
                H(-0.24f, 0.29f, 0.018f, 0.022f, 0.026f, 0.15f, 0.62f), H(-0.21f, 0.29f, 0.044f, 0.044f, 0.052f, 0.12f, 0.7f), H(-0.15f, 0.29f, 0.057f, 0.052f, 0.06f, 0.1f, 0.76f),
                H(-0.07f, 0.292f, 0.05f, 0.047f, 0.047f, 0.04f, 0.8f), H(0.01f, 0.291f, 0.054f, 0.049f, 0.06f, 0.03f, 0.82f), H(0.09f, 0.288f, 0.06f, 0.056f, 0.077f, 0.03f, 0.84f),
                H(0.14f, 0.286f, 0.052f, 0.054f, 0.068f, 0.05f, 0.84f), H(0.17f, 0.284f, 0.03f, 0.03f, 0.04f, 0.08f, 0.7f),
            },
            Head = new[]
            {
                H(0.1f, 0.292f, 0.058f, 0.06f, 0.082f, 0.05f, 0.84f), H(0.162f, 0.312f, 0.055f, 0.06f, 0.084f, 0.04f, 0.8f), H(0.212f, 0.36f, 0.045f, 0.047f, 0.06f, 0.03f, 0.72f),
                H(0.254f, 0.394f, 0.043f, 0.038f, 0.046f, 0.04f, 0.58f), H(0.292f, 0.403f, 0.05f, 0.036f, 0.041f, 0.05f, 0.5f), H(0.326f, 0.395f, 0.038f, 0.03f, 0.032f, 0.06f, 0.46f),
                H(0.354f, 0.384f, 0.0235f, 0.02f, 0.019f, 0.08f, 0.42f), H(0.388f, 0.373f, 0.0175f, 0.0155f, 0.0125f, 0.1f, 0.42f), H(0.415f, 0.366f, 0.0145f, 0.0125f, 0.0095f, 0.18f, 0.5f),
            },
            Jaw = new[]
            {
                H(0.31f, 0.369f, 0.029f, 0.008f, 0.015f, 0.04f, 0.1f), H(0.352f, 0.3605f, 0.019f, 0.005f, 0.0115f, 0.04f, 0.1f),
                H(0.386f, 0.354f, 0.014f, 0.004f, 0.0085f, 0.05f, 0.12f), H(0.407f, 0.351f, 0.0095f, 0.003f, 0.0055f, 0.1f, 0.2f),
            },
            Tail = new[]
            {
                H(-0.325f, 0.052f, 0.008f, 0.008f, 0.008f, 1f, 1f), H(-0.318f, 0.09f, 0.022f, 0.022f, 0.022f, 0.9f, 1f), H(-0.306f, 0.145f, 0.032f, 0.033f, 0.032f, 0.25f, 0.8f),
                H(-0.29f, 0.205f, 0.033f, 0.036f, 0.033f, 0.2f, 0.74f), H(-0.262f, 0.262f, 0.026f, 0.028f, 0.026f, 0.25f, 0.72f), H(-0.225f, 0.302f, 0.018f, 0.018f, 0.018f, 0.3f, 0.7f),
            },
            Fore = new[]
            {
                H(0.14f, 0.32f, 0.02f, 0.034f, 0.03f, 0.45f, 0.6f, 0.034f), H(0.146f, 0.268f, 0.027f, 0.04f, 0.034f, 0.4f, 0.45f, 0.04f), H(0.132f, 0.216f, 0.0215f, 0.027f, 0.028f, 0.38f, 0.4f, 0.044f),
                H(0.128f, 0.16f, 0.0138f, 0.016f, 0.016f, 0.34f, 0.38f, 0.045f), H(0.131f, 0.1f, 0.0118f, 0.013f, 0.0135f, 0.24f, 0.38f, 0.045f), H(0.131f, 0.05f, 0.0108f, 0.0115f, 0.0125f, 0.2f, 0.32f, 0.045f),
                H(0.141f, 0.013f, 0.0165f, 0.022f, 0.017f, 0.12f, 0.24f, 0.045f),
            },
            Hind = new[]
            {
                H(-0.17f, 0.322f, 0.021f, 0.034f, 0.034f, 0.5f, 0.62f, 0.032f), H(-0.152f, 0.264f, 0.031f, 0.048f, 0.042f, 0.42f, 0.46f, 0.04f), H(-0.136f, 0.21f, 0.0235f, 0.03f, 0.036f, 0.36f, 0.42f, 0.044f),
                H(-0.168f, 0.158f, 0.015f, 0.018f, 0.02f, 0.36f, 0.38f, 0.045f), H(-0.204f, 0.112f, 0.0125f, 0.013f, 0.0165f, 0.34f, 0.38f, 0.045f), H(-0.198f, 0.056f, 0.0118f, 0.0125f, 0.0125f, 0.28f, 0.36f, 0.045f),
                H(-0.184f, 0.013f, 0.017f, 0.0225f, 0.016f, 0.25f, 0.3f, 0.045f),
            },
        };

        static void Coyote()
        {
            var b = coyote; var coat = b.Coat;
            Beast(b);
            for (int i = 0; i < 5; i++) Pelt(b.Trunk, coat, 1.6f + i * 1.2f, -112f, 112f, -1.3f, 10f, 11, 0.009f);
            f.To(Limb.Upper);
            Pelt(b.Head, coat, 1f, -168f, 168f, -1f, 0f, 12, 0.012f);
            Pelt(b.Head, coat, 1.9f, -168f, 168f, -1f, 0f, 12, 0.012f);
            Pelt(b.Head, coat, 2.9f, -168f, 168f, -1.1f, 0f, 11, 0.01f);
            Teeth(b.Head, new Vector2(7.6f, 140f), new Vector2(6.2f, 128f), 4, new Vector3(0f, -0.007f, 0f), 1.8f, Swatch.OldBone);
            Teeth(b.Head, new Vector2(7.6f, -140f), new Vector2(6.2f, -128f), 4, new Vector3(0f, -0.007f, 0f), 1.8f, Swatch.OldBone);
            f.Blob(new Vector3(0f, 0.3695f, 0.4235f), new Vector3(0.012f, 0.0095f, 0.009f), 6, 3, Swatch.FeltBlack);
            for (int side = -1; side <= 1; side += 2)
            {
                EarShell(side, new Vector3(side * 0.032f, 0.424f, 0.266f), new Vector3(side * 0.052f, 0.496f, 0.258f), 0.0245f, 0.015f, 0f, coat, 0.5f, 0.06f);
                BeastEye(side, Skin(b.Head, 5.0f, side * 50f, -0.001f), 0.0066f, Swatch.GoldFleck, 0.8f);
            }
            f.To(Limb.LegL);
            for (int i = 0; i < 4; i++) Pelt(b.Tail, coat, 1.4f + i, -170f, 170f, -1.4f, 0f, 9, 0.01f);
            f.To(Limb.Base);
        }

        // A heavy bear: the hump over the shoulders is its highest point, the broad head hangs low in front of it, thick legs
        // on flat feet with long claws. Dark brown, darkest at the legs, the hump and back tipped with straw, a pale muzzle.
        static readonly FourLegs grizzly = new FourLegs
        {
            Coat = Swatch.BearCoat, Knee = 2, Soft = 0.05f,
            Trunk = new[]
            {
                H(-0.4f, 0.385f, 0.05f, 0.06f, 0.07f, 0.2f, 0.45f), H(-0.355f, 0.385f, 0.11f, 0.11f, 0.12f, 0.18f, 0.5f), H(-0.26f, 0.38f, 0.15f, 0.14f, 0.14f, 0.16f, 0.55f),
                H(-0.13f, 0.375f, 0.158f, 0.135f, 0.145f, 0.14f, 0.58f), H(0.01f, 0.375f, 0.16f, 0.14f, 0.155f, 0.14f, 0.64f), H(0.12f, 0.385f, 0.158f, 0.185f, 0.165f, 0.14f, 0.82f, 0f, 0.25f),
                H(0.2f, 0.39f, 0.148f, 0.205f, 0.165f, 0.14f, 0.88f, 0f, 0.3f), H(0.27f, 0.385f, 0.115f, 0.15f, 0.14f, 0.16f, 0.75f, 0f, 0.15f), H(0.32f, 0.38f, 0.06f, 0.08f, 0.08f, 0.2f, 0.6f),
            },
            Head = new[]
            {
                H(0.2f, 0.4f, 0.11f, 0.13f, 0.12f, 0.16f, 0.8f), H(0.29f, 0.405f, 0.108f, 0.115f, 0.112f, 0.16f, 0.72f), H(0.365f, 0.405f, 0.098f, 0.088f, 0.092f, 0.2f, 0.6f),
                H(0.425f, 0.402f, 0.096f, 0.072f, 0.078f, 0.28f, 0.55f), H(0.472f, 0.388f, 0.078f, 0.06f, 0.062f, 0.4f, 0.58f), H(0.506f, 0.368f, 0.051f, 0.042f, 0.036f, 0.7f, 0.74f),
                H(0.546f, 0.354f, 0.041f, 0.034f, 0.026f, 0.85f, 0.85f), H(0.582f, 0.347f, 0.034f, 0.029f, 0.02f, 0.8f, 0.8f),
            },
            Jaw = new[]
            {
                H(0.46f, 0.342f, 0.06f, 0.012f, 0.028f, 0.35f, 0.5f), H(0.512f, 0.331f, 0.042f, 0.008f, 0.021f, 0.6f, 0.65f),
                H(0.55f, 0.324f, 0.033f, 0.006f, 0.016f, 0.7f, 0.7f), H(0.574f, 0.321f, 0.023f, 0.004f, 0.01f, 0.7f, 0.7f),
            },
            Tail = new[] { H(-0.44f, 0.38f, 0.012f, 0.012f, 0.012f, 0.3f, 0.4f), H(-0.42f, 0.41f, 0.028f, 0.028f, 0.028f, 0.3f, 0.4f), H(-0.385f, 0.43f, 0.03f, 0.03f, 0.03f, 0.3f, 0.4f) },
            Fore = new[]
            {
                H(0.19f, 0.42f, 0.06f, 0.085f, 0.08f, 0.25f, 0.4f, 0.085f), H(0.195f, 0.32f, 0.062f, 0.08f, 0.078f, 0.2f, 0.28f, 0.108f), H(0.19f, 0.225f, 0.052f, 0.06f, 0.064f, 0.14f, 0.18f, 0.115f),
                H(0.192f, 0.14f, 0.043f, 0.047f, 0.049f, 0.1f, 0.12f, 0.116f), H(0.196f, 0.075f, 0.041f, 0.044f, 0.045f, 0.07f, 0.08f, 0.116f), H(0.212f, 0.022f, 0.048f, 0.062f, 0.05f, 0.06f, 0.07f, 0.116f),
            },
            Hind = new[]
            {
                H(-0.265f, 0.42f, 0.065f, 0.095f, 0.095f, 0.3f, 0.45f, 0.08f), H(-0.255f, 0.31f, 0.07f, 0.095f, 0.09f, 0.2f, 0.3f, 0.105f), H(-0.235f, 0.21f, 0.055f, 0.066f, 0.07f, 0.14f, 0.18f, 0.113f),
                H(-0.262f, 0.13f, 0.042f, 0.047f, 0.05f, 0.1f, 0.12f, 0.114f), H(-0.27f, 0.07f, 0.04f, 0.042f, 0.046f, 0.07f, 0.08f, 0.114f), H(-0.24f, 0.022f, 0.047f, 0.072f, 0.05f, 0.06f, 0.07f, 0.114f),
            },
        };

        static void Grizzly()
        {
            var b = grizzly; var coat = b.Coat;
            Beast(b);
            for (int i = 0; i < 7; i++) Pelt(b.Trunk, coat, 1.2f + i * 0.95f, -118f, 118f, -1.2f, 16f, 11, 0.018f, 0.03f);
            f.To(Limb.Upper);
            for (int i = 0; i < 3; i++) Pelt(b.Head, coat, 0.9f + i * 0.9f, -160f, 160f, -1.1f, 0f, 11, 0.016f);
            Teeth(b.Head, new Vector2(6.7f, 140f), new Vector2(5.3f, 128f), 4, new Vector3(0f, -0.015f, 0f), 1.8f, Swatch.OldBone);
            Teeth(b.Head, new Vector2(6.7f, -140f), new Vector2(5.3f, -128f), 4, new Vector3(0f, -0.015f, 0f), 1.8f, Swatch.OldBone);
            f.Blob(new Vector3(0f, 0.361f, 0.594f), new Vector3(0.025f, 0.018f, 0.015f), 6, 3, Swatch.FeltBlack);
            for (int side = -1; side <= 1; side += 2)
            {
                EarShell(side, new Vector3(side * 0.07f, 0.447f, 0.404f), new Vector3(side * 0.1f, 0.492f, 0.396f), 0.027f, 0.018f, 1f, coat, 0.42f, 0.75f);
                BeastEye(side, Skin(b.Head, 4.3f, side * 46f, -0.001f), 0.0095f, Swatch.TimberDark, 0.9f);
            }
            for (int i = 0; i < 4; i++)
            {
                f.To(beastLeg[i]);
                Pelt(Leg(b, i), coat, 1.15f, -170f, 170f, 1.2f, 0f, 8, 0.012f);
                Teeth(Leg(b, i), new Vector2(4.95f, -48f), new Vector2(4.95f, 48f), 5, new Vector3(0f, -0.014f, 0.034f), 0.9f, Swatch.OldBone);
            }
            f.To(Limb.Base);
        }
    }
}
