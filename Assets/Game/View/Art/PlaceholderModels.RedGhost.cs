using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's great monster, the Red Ghost: a huge red camel, high-humped and long in the leg, its hide hung
    /// with matted hair, and tied behind the hump a dead rider in a black hat and the rags of a long coat.
    /// Built big (K times a camp beast's size) so it reads at a glance. Drawn from the old Wild West tale of the red
    /// camel with a dead man on its back; the shapes are this game's own.
    /// </summary>
    public static partial class PlaceholderModels
    {
        const float GhostK = 2.3f;

        // The camel from its rump to its chest: a tucked belly, one tall hump grown out of the back, a deep chest.
        static readonly Girth[] ghostTrunk =
        {
            R(-0.475f, 0.65f, 0.035f, 0.05f, 0.07f), R(-0.41f, 0.68f, 0.09f, 0.11f, 0.13f, 0.2f), R(-0.29f, 0.71f, 0.15f, 0.13f, 0.155f, 0.1f),
            R(-0.14f, 0.72f, 0.165f, 0.145f, 0.135f, 0.1f), R(-0.04f, 0.72f, 0.172f, 0.25f, 0.14f, 0.35f), R(0.07f, 0.72f, 0.182f, 0.38f, 0.16f, 0.5f),
            R(0.17f, 0.71f, 0.186f, 0.31f, 0.185f, 0.42f), R(0.27f, 0.69f, 0.172f, 0.17f, 0.2f, 0.25f), R(0.36f, 0.67f, 0.135f, 0.125f, 0.175f), R(0.43f, 0.66f, 0.07f, 0.07f, 0.09f),
        };

        // The neck leaves the chest low, sags, and climbs to the head.
        static readonly Girth[] ghostNeck =
        {
            R(0.3f, 0.67f, 0.105f, 0.12f, 0.14f), R(0.42f, 0.7f, 0.08f, 0.095f, 0.105f), R(0.525f, 0.79f, 0.056f, 0.068f, 0.072f),
            R(0.575f, 0.93f, 0.044f, 0.053f, 0.054f), R(0.57f, 1.06f, 0.037f, 0.043f, 0.042f), R(0.55f, 1.145f, 0.036f, 0.036f, 0.036f),
        };

        // A heavy head carried level: a high brow, a long muzzle with a hanging, split lip.
        static readonly Girth[] ghostHead =
        {
            R(0.505f, 1.15f, 0.03f, 0.03f, 0.035f), R(0.545f, 1.163f, 0.052f, 0.046f, 0.062f), R(0.605f, 1.17f, 0.059f, 0.052f, 0.072f, 0.15f), R(0.665f, 1.15f, 0.043f, 0.038f, 0.06f, 0.1f),
            R(0.735f, 1.118f, 0.036f, 0.034f, 0.038f), R(0.79f, 1.1f, 0.044f, 0.038f, 0.034f), R(0.822f, 1.08f, 0.036f, 0.028f, 0.034f), R(0.834f, 1.062f, 0.018f, 0.012f, 0.018f),
        };

        static readonly Girth[] ghostJaw =
        {
            R(0.585f, 1.12f, 0.042f, 0.02f, 0.034f), R(0.68f, 1.092f, 0.035f, 0.016f, 0.032f), R(0.75f, 1.07f, 0.033f, 0.012f, 0.028f), R(0.8f, 1.044f, 0.032f, 0.01f, 0.024f), R(0.818f, 1.028f, 0.018f, 0.006f, 0.014f),
        };

        // The ghost is drawn in a camp beast's measures, K times as big.
        static void GhostPart(Limb limb, float x, float y, float z) { f.To(limb, new Vector3(x, y, z) * GhostK); }

        static void RedGhost()
        {
            GhostLeg(Limb.LegBL, Limb.ShinBL, -1, true); GhostLeg(Limb.LegBR, Limb.ShinBR, 1, true);
            GhostLeg(Limb.LegFL, Limb.ShinFL, -1, false); GhostLeg(Limb.LegFR, Limb.ShinFR, 1, false);

            GhostPart(Limb.Neck, 0f, 0.7f, 0.36f);
            f.Push(Vector3.zero, 0f, GhostK);
            Body(ghostNeck, 18, 3, true, Swatch.CamelHide);
            Body(ghostHead, 18, 2, true, Swatch.CamelHide);
            Body(ghostJaw, 11, 2, true, Swatch.CamelHide);
            Mat(ghostNeck, 0.6f, 4.4f, 78f, 130f, 14, 0.014f, 0.05f, Swatch.CamelHide); // the beard down the throat
            Mat(ghostNeck, 0.4f, 4.7f, 104f, 160f, 16, 0.016f, 0.15f);
            Mat(ghostNeck, 0.6f, 4.8f, -8f, 62f, 14, 0.014f);                  // the mane
            Mat(ghostHead, 0.6f, 2.5f, -8f, 62f, 6, 0.016f);                   // the crown of the head
            Mat(ghostJaw, 0f, 2.4f, 96f, 150f, 6, 0.008f, 0.08f);
            for (int side = -1; side <= 1; side += 2)
            {
                Eye(side, new Vector3(side * 0.045f, 1.176f, 0.632f), 0.0185f, Swatch.CamelHide);
                Ear(new Vector3(side * 0.043f, 1.2f, 0.55f), new Vector3(side * 0.076f, 1.234f, 0.52f), 0.017f, Swatch.CamelHide, Swatch.CamelHair);
                f.Blob(new Vector3(side * 0.025f, 1.112f, 0.812f), new Vector3(0.011f, 0.007f, 0.015f), 5, 3, Swatch.FeltBlack);
            }
            // A rope halter, its end broken off.
            var halter = new Vector3[11];
            for (int i = 0; i < halter.Length; i++) { float a = i * 36f; halter[i] = a < 110f || a > 250f ? Skin(ghostHead, 3.7f, a, 0.004f) : Skin(ghostJaw, 1.7f, a, 0.004f); }
            Cord(0.0055f, Swatch.Canvas, halter);
            Cord(0.0055f, Swatch.Canvas, halter[4], new Vector3(0.036f, 0.95f, 0.71f), new Vector3(0.03f, 0.84f, 0.7f));
            f.Pop();

            f.To(Limb.Base);
            f.Push(Vector3.zero, 0f, GhostK);
            Body(ghostTrunk, 26, 3, false, Swatch.CamelHide);
            Mat(ghostTrunk, 1.2f, 8.4f, 96f, 124f, 22, 0.018f, 0.12f);                   // the belly fringe
            Mat(ghostTrunk, 0.3f, 8.5f, 74f, 100f, 18, 0.014f, 0.03f, Swatch.CamelHide);
            Mat(ghostTrunk, 0.2f, 1.7f, 48f, 88f, 6, 0.014f);                            // the rump
            Mat(ghostTrunk, 0.2f, 1.7f, 8f, 54f, 6, 0.016f);
            Mat(ghostTrunk, 5.8f, 8.6f, 60f, 104f, 9, 0.02f, 0.05f);                     // the shoulders
            Mat(ghostTrunk, 3.4f, 7.2f, 66f, 96f, 12, 0.016f, 0f, Swatch.CamelHide);     // the hump, layer over layer
            Mat(ghostTrunk, 3.6f, 7f, 44f, 84f, 11, 0.02f);
            Mat(ghostTrunk, 3.8f, 6.8f, 22f, 60f, 10, 0.024f);
            Mat(ghostTrunk, 4f, 6.5f, -8f, 38f, 8, 0.028f);
            Cord(0.013f, Swatch.CamelHide, new Vector3(0f, 0.7f, -0.45f), new Vector3(0f, 0.6f, -0.515f), new Vector3(0f, 0.47f, -0.52f));
            var tuft = new[] { R(-0.52f, 0.52f, 0.013f, 0.013f, 0.013f), R(-0.523f, 0.465f, 0.022f, 0.022f, 0.022f), R(-0.523f, 0.41f, 0.024f, 0.024f, 0.024f), R(-0.52f, 0.33f, 0.004f, 0.004f, 0.004f) };
            Body(tuft, 8, 2, true, Swatch.CamelHair);
            Locks(tuft, new Vector2(0.3f, 0f), new Vector2(0.3f, 360f), new Vector2(2f, 0f), 6, 0.012f, 0f, Swatch.CamelHair);
            GhostRider();
            f.Pop();
        }

        // A long thin leg with a knob of a knee, hair to the knee, and a broad soft foot of two toes.
        static void GhostLeg(Limb limb, Limb shin, int side, bool hind)
        {
            float x = side * 0.115f, z = hind ? -0.3f : 0.3f;
            GhostPart(limb, x, 0.62f, z);
            f.Bends(shin, new Vector3(x, hind ? 0.34f : 0.335f, hind ? z - 0.045f : z + 0.004f) * GhostK, 0.03f * GhostK);
            var leg = hind
                ? new[] { R(z + 0.02f, 0.72f, 0.06f, 0.1f, 0.09f, 0f, x * 0.8f), R(z + 0.02f, 0.58f, 0.058f, 0.08f, 0.08f, 0f, x), R(z - 0.005f, 0.45f, 0.037f, 0.044f, 0.046f, 0f, x), R(z - 0.045f, 0.34f, 0.034f, 0.032f, 0.04f, 0f, x), R(z - 0.035f, 0.21f, 0.022f, 0.023f, 0.025f, 0f, x), R(z - 0.02f, 0.08f, 0.026f, 0.027f, 0.027f, 0f, x), R(z - 0.01f, 0.03f, 0.04f, 0.045f, 0.035f, 0f, x) }
                : new[] { R(z, 0.7f, 0.06f, 0.075f, 0.09f, 0f, x * 0.8f), R(z, 0.55f, 0.049f, 0.056f, 0.06f, 0f, x), R(z, 0.43f, 0.033f, 0.036f, 0.036f, 0f, x), R(z + 0.004f, 0.335f, 0.039f, 0.045f, 0.034f, 0f, x), R(z, 0.21f, 0.022f, 0.024f, 0.024f, 0f, x), R(z, 0.08f, 0.026f, 0.027f, 0.027f, 0f, x), R(z + 0.008f, 0.03f, 0.04f, 0.045f, 0.035f, 0f, x) };
            f.Push(Vector3.zero, 0f, GhostK);
            Body(leg, 12, 2, true, Swatch.CamelHide, Swatch.CamelHide, Swatch.CamelHide, Swatch.CamelHair, Swatch.CamelHair, Swatch.CamelHair);
            Locks(leg, new Vector2(1.9f, 0f), new Vector2(1.9f, 360f), new Vector2(1.5f, 0f), 8, 0.014f, 0f, Swatch.CamelHair);
            Locks(leg, new Vector2(1f, 0f), new Vector2(1f, 360f), new Vector2(1.5f, 0f), 9, 0.016f, 0f, Swatch.CamelHair);
            for (int toe = -1; toe <= 1; toe += 2) f.Blob(new Vector3(x + toe * 0.024f, 0.02f, z + (hind ? 0.035f : 0.05f)), new Vector3(0.031f, 0.022f, 0.049f), 6, 3, Swatch.CamelHair);
            f.Pop();
        }

        // The dead man behind the hump, tied on at the waist, the hands and under the belly, his head lolling.
        static void GhostRider()
        {
            // An old blanket under him, its ends in rags.
            for (int side = -1; side <= 1; side += 2)
            {
                int way = side;
                Fall(9, 5, side < 0, true, new[] { Swatch.Felt, Swatch.Canvas, Swatch.Felt, Swatch.Felt, Swatch.Felt }, (i, t) =>
                {
                    float a = t * (92f + 34f * Uneven(i + way * 3)), low = Mathf.Max(0f, a - 96f);
                    var p = Skin(ghostTrunk, Mathf.Lerp(1.35f, 3.5f, i / 8f), way * Mathf.Min(a, 96f), 0.02f + 0.008f * t * (i & 1));
                    p.y -= low * 0.003f;
                    return p;
                });
            }
            // Spine, breastbone and ribs, dark between them; the chest leans over the hump.
            var ribs = new Girth[17]; var paint = new Swatch[ribs.Length - 1];
            for (int i = 0; i < ribs.Length; i++)
            {
                float t = i / (ribs.Length - 1f), size = Mathf.Sin((0.2f + 0.66f * t) * Mathf.PI) * (i % 3 == 2 ? 0.8f : 1f);
                ribs[i] = R(-0.225f + 0.075f * t, 0.985f + 0.2f * t + (i % 3 == 1 ? -0.006f : 0f), 0.08f * size, 0.05f * size, 0.05f * size);
                if (i < paint.Length) paint[i] = i % 3 == 0 ? Swatch.OldBone : Swatch.FeltBlack;
            }
            Body(ribs, 12, 1, false, paint);
            Cord(0.009f, Swatch.OldBone, new Vector3(0f, 1.05f, -0.156f), new Vector3(0f, 1.11f, -0.128f), new Vector3(0f, 1.165f, -0.118f));
            Cord(0.013f, Swatch.OldBone, new Vector3(0f, 0.88f, -0.2f), new Vector3(0f, 1f, -0.222f), new Vector3(0f, 1.24f, -0.172f));
            f.Blob(new Vector3(0f, 0.9f, -0.2f), new Vector3(0.07f, 0.035f, 0.05f), 6, 3, Swatch.OldBone);
            for (int side = -1; side <= 1; side += 2)
            {
                // Legs astride the camel, hanging down its flanks: the rags of trousers, a bare shin, a boot.
                var knee = new Vector3(side * 0.212f, 0.79f, -0.11f); var foot = new Vector3(side * 0.222f, 0.58f, -0.17f);
                Tube(new[] { new Vector3(side * 0.045f, 0.905f, -0.2f), new Vector3(side * 0.15f, 0.89f, -0.15f), knee, Vector3.Lerp(knee, foot, 0.3f) }, new[] { 0.036f, 0.036f, 0.03f, 0.036f }, 8, One(Swatch.Felt), 2, 0.06f);
                Cord(0.011f, Swatch.OldBone, knee, foot);
                Tube(new[] { Vector3.Lerp(knee, foot, 0.62f), foot }, new[] { 0.029f, 0.024f }, 8, One(Swatch.Leather), 1);
                Body(new[] { R(foot.z - 0.02f, foot.y - 0.02f, 0.02f, 0.022f, 0.02f, 0f, foot.x), R(foot.z + 0.02f, foot.y - 0.025f, 0.022f, 0.02f, 0.015f, 0f, foot.x), R(foot.z + 0.065f, foot.y - 0.032f, 0.016f, 0.01f, 0.008f, 0f, foot.x) }, 9, 1, true, Swatch.Leather);
                // Arms: a torn sleeve, a bare forearm, the hands tied to the hump.
                var elbow = new Vector3(side * 0.125f, 1.05f, -0.1f); var hand = Skin(ghostTrunk, 3.9f, side * 14f, 0.04f);
                Tube(new[] { new Vector3(side * 0.075f, 1.185f, -0.18f), new Vector3(side * 0.115f, 1.12f, -0.15f), Vector3.Lerp(elbow, hand, 0.15f) }, new[] { 0.03f, 0.031f, 0.036f }, 8, One(Swatch.Duster), 2, 0.08f);
                Cord(0.0105f, Swatch.OldBone, elbow, Vector3.Lerp(elbow, hand, 0.5f), hand);
                f.Blob(hand, new Vector3(0.02f, 0.012f, 0.026f), 6, 3, Swatch.OldBone);
            }
            GhostSkull();
            // The long coat, open in front, spread over the rump and down both flanks in folds, torn to strips at the hem.
            const int cols = 33;
            Fall(cols, 6, false, true, One(Swatch.Duster), (i, t) =>
            {
                float a = Mathf.Lerp(-128f, 128f, i / (cols - 1f)) * Mathf.Deg2Rad, sin = Mathf.Sin(a), cos = Mathf.Cos(a), away = Mathf.Abs(sin);
                float torn = (i % 3 == 1 ? 0.2f : 0.05f) * Uneven(i + 3), hem = Mathf.Lerp(0.85f, 0.62f, away * away) + torn;
                // From the collar over the shoulders, drawn in by the rope at the waist, then wide over the rump.
                float top = Mathf.Min(1f, t * 6f), flare = Mathf.Max(0f, (t - 0.42f) / 0.58f);
                float wide = Mathf.Lerp(0.045f, 0.1f, top) + 0.125f * flare, deep = Mathf.Lerp(0.035f, 0.064f, top) + 0.17f * flare;
                float fold = 1f + 0.16f * t * Mathf.Sin(i * 1.75f) + 0.07f * t * Mathf.Sin(i * 0.9f + 5f * t);
                return new Vector3(sin * wide * fold, Mathf.Lerp(1.215f - 0.025f * top, hem, t), -0.185f - cos * deep * fold);
            });
            // The ropes: round his waist, over his thighs and under the belly, and his hands to the hump.
            FineHoop(Matrix4x4.TRS(new Vector3(0f, 1.01f, -0.19f), Quaternion.Euler(12f, 0f, 0f), new Vector3(1f, 1f, 0.66f)), 0.108f, 0.009f, 7, Swatch.Canvas);
            var girth = new Vector3[9];
            for (int i = 0; i < girth.Length; i++) girth[i] = Skin(ghostTrunk, 2.9f, Mathf.Lerp(42f, 318f, i / (girth.Length - 1f)), Mathf.Min(i, girth.Length - 1 - i) < 2 ? 0.055f : 0.024f);
            Cord(0.008f, Swatch.Canvas, girth);
            Cord(0.008f, Swatch.Canvas, Skin(ghostTrunk, 3.85f, 30f, 0.03f), Skin(ghostTrunk, 3.9f, 12f, 0.052f), Skin(ghostTrunk, 3.9f, -12f, 0.052f), Skin(ghostTrunk, 3.85f, -30f, 0.03f));
        }

        // The skull under a wide black hat, fallen to one side: deep dark sockets, no nose, the jaw hanging open.
        static void GhostSkull()
        {
            f.Push(At(0f, 1.225f, -0.172f, 10f, 6f, -13f));
            f.Push(new Vector3(0f, -1.225f, 0.172f));
            Body(new[]
            {
                R(-0.148f, 1.252f, 0.026f, 0.02f, 0.05f), R(-0.15f, 1.27f, 0.037f, 0.03f, 0.052f), R(-0.155f, 1.288f, 0.054f, 0.045f, 0.054f), R(-0.16f, 1.306f, 0.05f, 0.058f, 0.05f),
                R(-0.162f, 1.326f, 0.058f, 0.066f, 0.06f), R(-0.165f, 1.352f, 0.058f, 0.066f, 0.054f), R(-0.168f, 1.38f, 0.04f, 0.045f, 0.04f),
            }, 16, 3, false, Swatch.OldBone);
            Body(new[] { R(-0.18f, 1.272f, 0.044f, 0.01f, 0.012f), R(-0.145f, 1.232f, 0.037f, 0.006f, 0.01f), R(-0.108f, 1.222f, 0.026f, 0.012f, 0.009f) }, 10, 2, true, Swatch.OldBone);
            f.Blob(new Vector3(0f, 1.277f, -0.106f), new Vector3(0.008f, 0.013f, 0.01f), 5, 3, Swatch.FeltBlack);
            for (int side = -1; side <= 1; side += 2) f.Blob(new Vector3(side * 0.024f, 1.306f, -0.118f), new Vector3(0.0165f, 0.0155f, 0.016f), 7, 4, Swatch.FeltBlack);
            f.Push(new Vector3(0f, 1.36f, -0.168f));
            FineBrim(0f, 0.128f, 0.135f, Swatch.FeltBlack, 0.03f, -0.02f, -0.014f, 0f, Swatch.FeltBlack);
            FineCrown(0f, new Vector2(0.064f, 0.072f), new Vector2(0.055f, 0.062f), 0.082f, 0.02f, Swatch.FeltBlack, Swatch.Leather, 0.018f, 0f);
            f.Pop(); f.Pop(); f.Pop();
        }
    }
}
