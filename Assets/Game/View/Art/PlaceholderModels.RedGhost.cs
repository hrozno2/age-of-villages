using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's great monster, the Red Ghost: a huge red camel, high-humped and long in the leg, with a pale
    /// skeleton in a black hat riding behind the hump. Built big (K times a camp beast's size) so it reads at a glance.
    /// Drawn from the old Wild West tale of the red camel with a dead man on its back; the shapes are this game's own.
    /// </summary>
    public static partial class PlaceholderModels
    {
        const float GhostK = 2.3f;

        static Vector3 G(float x, float y, float z) { return new Vector3(x, y, z) * GhostK; }
        static Vector2 G(float x, float y) { return new Vector2(x, y) * GhostK; }

        static void RedGhost()
        {
            // Four long legs, knobbed at the knee, on wide soft feet.
            BeastLegs(0.62f * GhostK, 0.3f * GhostK, -0.3f * GhostK, 0.12f * GhostK, 0.085f * GhostK, 0.075f * GhostK, 0.05f * GhostK, Swatch.BarnRed, Swatch.TimberDark);
            // A deep barrel of a body and one tall hump.
            Loft(new[] { G(0f, 0.6f, -0.44f), G(0f, 0.68f, -0.3f), G(0f, 0.72f, 0f), G(0f, 0.7f, 0.28f), G(0f, 0.63f, 0.42f) },
                new[] { G(0.07f, 0.07f), G(0.17f, 0.17f), G(0.2f, 0.2f), G(0.18f, 0.19f), G(0.1f, 0.11f) }, 8,
                new[] { Swatch.BarnRed, Swatch.Brick, Swatch.BarnRed, Swatch.BarnRed });
            f.Blob(G(0f, 0.9f, 0.08f), G(0.14f, 0.2f, 0.19f), 8, 5, Swatch.Brick);
            Rod(G(0f, 0.64f, -0.44f), G(0f, 0.42f, -0.52f), 0.03f * GhostK, 0.012f * GhostK, Swatch.TimberDark);
            // A tattered saddle blanket over the rump.
            f.Block(G(0f, 0.86f, -0.2f), G(0.36f, 0.025f, 0.24f), Swatch.FeltBlack, Swatch.Leather);
            // The long bent neck and the head: a heavy muzzle, small ears, eyes that glow.
            f.To(Limb.Neck, G(0f, 0.7f, 0.36f));
            Loft(new[] { G(0f, 0.66f, 0.34f), G(0f, 0.78f, 0.52f), G(0f, 1.0f, 0.58f), G(0f, 1.12f, 0.6f) },
                new[] { G(0.09f, 0.1f), G(0.07f, 0.075f), G(0.06f, 0.06f), G(0.06f, 0.06f) }, 7, new[] { Swatch.BarnRed, Swatch.BarnRed, Swatch.Brick }, false);
            Loft(new[] { G(0f, 1.15f, 0.55f), G(0f, 1.15f, 0.66f), G(0f, 1.09f, 0.8f) },
                new[] { G(0.07f, 0.07f), G(0.065f, 0.06f), G(0.045f, 0.04f) }, 7, new[] { Swatch.Brick, Swatch.BarnRed });
            for (int side = -1; side <= 1; side += 2)
            {
                Ear(G(side * 0.04f, 1.2f, 0.56f), G(side * 0.075f, 1.28f, 0.51f), 0.02f * GhostK, Swatch.BarnRed, Swatch.TimberDark);
                f.Gem(G(side * 0.055f, 1.18f, 0.66f), 0.017f * GhostK, Swatch.Crop);
            }
            f.To(Limb.Base);
            GhostRider();
        }

        // The dead man riding behind the hump: bone-white, hat pulled low, hands on the reins.
        static void GhostRider()
        {
            const Swatch Bone = Swatch.Whitewash;
            f.Blob(G(0f, 0.91f, -0.2f), G(0.07f, 0.035f, 0.05f), 6, 3, Bone);
            Rod(G(0f, 0.91f, -0.2f), G(0f, 1.2f, -0.18f), 0.02f * GhostK, 0.016f * GhostK, Bone);
            for (int side = -1; side <= 1; side += 2)
            {
                // Legs astride the camel, hanging down its flanks.
                Rod(G(side * 0.05f, 0.9f, -0.2f), G(side * 0.21f, 0.8f, -0.12f), 0.022f * GhostK, 0.016f * GhostK, Bone);
                Rod(G(side * 0.21f, 0.8f, -0.12f), G(side * 0.22f, 0.58f, -0.18f), 0.016f * GhostK, 0.012f * GhostK, Bone);
                f.Blob(G(side * 0.22f, 0.57f, -0.15f), G(0.025f, 0.02f, 0.05f), 5, 2, Swatch.Leather);
                // Ribs, three a side, curving forward from the spine.
                for (int i = 0; i < 3; i++)
                {
                    float y = 1.0f + i * 0.055f;
                    Rod(G(0f, y, -0.21f), G(side * 0.075f, y - 0.015f, -0.15f), 0.011f * GhostK, 0.009f * GhostK, Bone);
                    Rod(G(side * 0.075f, y - 0.015f, -0.15f), G(side * 0.02f, y - 0.03f, -0.1f), 0.009f * GhostK, 0.007f * GhostK, Bone);
                }
                // Arms down to the reins.
                Rod(G(side * 0.085f, 1.18f, -0.18f), G(side * 0.12f, 1.04f, -0.09f), 0.016f * GhostK, 0.012f * GhostK, Bone);
                Rod(G(side * 0.12f, 1.04f, -0.09f), G(side * 0.05f, 1.0f, 0.03f), 0.012f * GhostK, 0.01f * GhostK, Bone);
            }
            Rod(G(-0.09f, 1.19f, -0.18f), G(0.09f, 1.19f, -0.18f), 0.018f * GhostK, 0.018f * GhostK, Bone);
            Rod(G(0f, 1.0f, 0.03f), G(0f, 1.14f, 0.6f), 0.006f * GhostK, 0.006f * GhostK, Swatch.Leather); // the reins
            // The skull, dark-eyed, with a red glow deep in each socket; a wide black hat.
            f.Blob(G(0f, 1.31f, -0.17f), G(0.062f, 0.072f, 0.068f), 7, 4, Bone);
            f.Block(G(0f, 1.23f, -0.14f), G(0.07f, 0.035f, 0.06f), Bone);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Blob(G(side * 0.024f, 1.32f, -0.112f), G(0.018f, 0.02f, 0.012f), 5, 2, Swatch.FeltBlack);
                f.Gem(G(side * 0.024f, 1.32f, -0.104f), 0.008f * GhostK, Swatch.BarnRed);
            }
            f.Blob(G(0f, 1.37f, -0.17f), G(0.12f, 0.01f, 0.12f), 10, 2, Swatch.FeltBlack);
            f.Blob(G(0f, 1.41f, -0.17f), G(0.07f, 0.05f, 0.075f), 8, 3, Swatch.FeltBlack);
            // A ragged duster blowing back off the shoulders.
            for (int side = -1; side <= 1; side += 2)
            {
                var a = G(side * 0.09f, 1.18f, -0.2f); var b = G(side * 0.11f, 0.92f, -0.34f); var c = G(side * 0.03f, 0.98f, -0.4f);
                f.Tri(a, b, c, Swatch.Duster); f.Tri(a, c, b, Swatch.Duster);
            }
        }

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
    }
}
