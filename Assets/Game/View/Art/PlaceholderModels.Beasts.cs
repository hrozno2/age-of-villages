using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The desert's camp animals. Bodies are drawn through rings along the spine (see <see cref="Loft"/>), so each has the
    /// back line of its kind: the coyote's deep chest and tucked belly, the bear's hump over a low head. On Medium and High
    /// the same rings are drawn smooth (see <see cref="FineLoft"/>), in the animals' own colours of hide and fur.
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

        static void Coyote()
        {
            // A lean dog of the badlands, head low and ears up: sandy with a dark saddle down the back, pale below the jaw,
            // a thick tail hanging behind with a black tip.
            BeastLegs(0.22f, 0.14f, -0.15f, 0.052f, 0.06f, 0.03f, 0.04f, Swatch.Leather, Swatch.Felt);
            Loft(new[] { new Vector3(0f, 0.26f, -0.22f), new Vector3(0f, 0.265f, -0.13f), new Vector3(0f, 0.275f, 0.02f), new Vector3(0f, 0.265f, 0.14f), new Vector3(0f, 0.29f, 0.22f) },
                new[] { new Vector2(0.035f, 0.04f), new Vector2(0.07f, 0.075f), new Vector2(0.06f, 0.06f), new Vector2(0.075f, 0.095f), new Vector2(0.045f, 0.06f) }, 6,
                new[] { Swatch.Leather, Swatch.Leather, Swatch.Leather, Swatch.Leather });
            // The dark saddle over the shoulders and back.
            Loft(new[] { new Vector3(0f, 0.31f, -0.16f), new Vector3(0f, 0.33f, 0.06f), new Vector3(0f, 0.35f, 0.18f) },
                new[] { new Vector2(0.035f, 0.03f), new Vector2(0.05f, 0.035f), new Vector2(0.035f, 0.03f) }, 4, new[] { Swatch.Felt, Swatch.Felt });
            Loft(new[] { new Vector3(0f, 0.29f, -0.2f), new Vector3(0f, 0.2f, -0.31f), new Vector3(0f, 0.13f, -0.37f), new Vector3(0f, 0.06f, -0.4f) },
                new[] { new Vector2(0.022f, 0.025f), new Vector2(0.045f, 0.05f), new Vector2(0.04f, 0.042f), new Vector2(0.008f, 0.01f) }, 5, new[] { Swatch.Leather, Swatch.Leather, Swatch.FeltBlack }, false);
            f.To(Limb.Neck, new Vector3(0f, 0.29f, 0.17f));
            Loft(new[] { new Vector3(0f, 0.28f, 0.15f), new Vector3(0f, 0.35f, 0.27f) }, new[] { new Vector2(0.055f, 0.075f), new Vector2(0.045f, 0.05f) }, 5, new[] { Swatch.Leather }, false);
            Loft(new[] { new Vector3(0f, 0.365f, 0.2f), new Vector3(0f, 0.36f, 0.29f), new Vector3(0f, 0.335f, 0.335f), new Vector3(0f, 0.31f, 0.42f) },
                new[] { new Vector2(0.045f, 0.04f), new Vector2(0.06f, 0.052f), new Vector2(0.03f, 0.03f), new Vector2(0.017f, 0.018f) }, 5, new[] { Swatch.Leather, Swatch.MesaLight, Swatch.Felt });
            for (int side = -1; side <= 1; side += 2)
            {
                Ear(new Vector3(side * 0.035f, 0.39f, 0.23f), new Vector3(side * 0.055f, 0.5f, 0.235f), 0.026f, Swatch.Felt, Swatch.MesaLight);
                BeastEye(side, new Vector3(side * 0.047f, 0.375f, 0.318f), 0.011f);
            }
            f.To(Limb.Base);
        }

        static void Grizzly()
        {
            // A heavy bear: the hump over the shoulders is its highest point, the head hangs low and broad in front of it,
            // thick legs turned in, pale claws. The fur is lighter along the back.
            BeastLegs(0.24f, 0.2f, -0.2f, 0.115f, 0.115f, 0.07f, 0.03f, Swatch.HorseDark, Swatch.HorseDark);
            Limb[] legs = { Limb.LegBL, Limb.LegBR, Limb.LegFL, Limb.LegFR };
            for (int i = 0; i < 4; i++)
            {
                f.To(legs[i]);
                float cx = (i % 2 == 0 ? -1 : 1) * 0.115f, cz = (i < 2 ? -0.2f : 0.2f) + 0.074f;
                if (fine) for (int c = -1; c <= 1; c++) FineRod(new Vector3(cx + c * 0.026f, 0.018f, cz - 0.01f), new Vector3(cx + c * 0.03f, 0.004f, cz + 0.028f), 0.022f, 0.006f, Swatch.Canvas);
                else f.Block(new Vector3(cx, 0f, cz), new Vector3(0.085f, 0.025f, 0.03f), Swatch.Canvas);
            }
            f.To(Limb.Base);
            Loft(new[] { new Vector3(0f, 0.3f, -0.36f), new Vector3(0f, 0.33f, -0.22f), new Vector3(0f, 0.34f, 0f), new Vector3(0f, 0.4f, 0.14f), new Vector3(0f, 0.38f, 0.27f) },
                new[] { new Vector2(0.09f, 0.1f), new Vector2(0.18f, 0.175f), new Vector2(0.175f, 0.16f), new Vector2(0.185f, 0.21f), new Vector2(0.1f, 0.13f) }, 7,
                new[] { Swatch.Felt, Swatch.Felt, Swatch.Felt, Swatch.Felt });
            Loft(new[] { new Vector3(0f, 0.45f, -0.16f), new Vector3(0f, 0.57f, 0.13f), new Vector3(0f, 0.49f, 0.26f) },
                new[] { new Vector2(0.07f, 0.05f), new Vector2(0.1f, 0.075f), new Vector2(0.05f, 0.04f) }, 5, new[] { Swatch.Leather, Swatch.Leather });
            f.To(Limb.Neck, new Vector3(0f, 0.4f, 0.24f));
            Loft(new[] { new Vector3(0f, 0.41f, 0.22f), new Vector3(0f, 0.385f, 0.36f), new Vector3(0f, 0.35f, 0.44f), new Vector3(0f, 0.325f, 0.53f) },
                new[] { new Vector2(0.12f, 0.12f), new Vector2(0.115f, 0.1f), new Vector2(0.055f, 0.055f), new Vector2(0.042f, 0.04f) }, 6, new[] { Swatch.Felt, Swatch.Felt, Swatch.MesaLight });
            if (fine) f.Blob(new Vector3(0f, 0.355f, 0.53f), new Vector3(0.026f, 0.018f, 0.016f), 6, 3, Swatch.FeltBlack); // the nose
            else f.Block(new Vector3(0f, 0.34f, 0.525f), new Vector3(0.04f, 0.028f, 0.025f), Swatch.FeltBlack);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Blob(new Vector3(side * 0.085f, 0.49f, 0.32f), new Vector3(0.036f, 0.04f, 0.022f), 5, 2, Swatch.HorseDark);
                BeastEye(side, new Vector3(side * 0.083f, 0.405f, 0.418f), 0.014f);
            }
            f.To(Limb.Base);
        }
    }
}
