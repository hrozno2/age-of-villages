using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's other great monster, the Tombstone Flyer: the winged beast of the Arizona desert that a Tombstone
    /// newspaper told of in 1890. An alligator's body and jaws, eyes that stand out of its head, wide wings of bare skin
    /// and a very long tail; not a feather on it. It is drawn in the air, wings spread, and never stands.
    /// Its limbs borrow the names the kit has: the front legs are the wings, the left leg is the tail, Upper is the neck
    /// with the skull and Head the lower jaw (see <see cref="UnitView"/>'s flight).
    /// </summary>
    public static partial class PlaceholderModels
    {
        const float FlyerK = 1.6f;

        static readonly Girth[] flyerTrunk =
        {
            R(-0.36f, 0.86f, 0.055f, 0.06f, 0.055f), R(-0.25f, 0.88f, 0.1f, 0.085f, 0.09f), R(-0.08f, 0.91f, 0.125f, 0.095f, 0.12f),
            R(0.09f, 0.95f, 0.15f, 0.11f, 0.155f), R(0.22f, 1f, 0.13f, 0.105f, 0.14f), R(0.32f, 1.05f, 0.08f, 0.08f, 0.09f), R(0.37f, 1.08f, 0.05f, 0.05f, 0.05f),
        };

        static readonly Girth[] flyerNeck =
        {
            R(0.26f, 1.03f, 0.085f, 0.08f, 0.1f), R(0.38f, 1.11f, 0.065f, 0.065f, 0.075f), R(0.47f, 1.23f, 0.052f, 0.055f, 0.06f), R(0.53f, 1.36f, 0.05f, 0.055f, 0.055f), R(0.6f, 1.46f, 0.055f, 0.05f, 0.05f),
        };

        static readonly Girth[] flyerSkull =
        {
            R(0.55f, 1.49f, 0.04f, 0.035f, 0.035f), R(0.62f, 1.505f, 0.085f, 0.055f, 0.05f), R(0.71f, 1.5f, 0.088f, 0.06f, 0.045f), R(0.82f, 1.465f, 0.056f, 0.036f, 0.03f),
            R(0.96f, 1.435f, 0.042f, 0.028f, 0.024f), R(1.1f, 1.41f, 0.044f, 0.03f, 0.024f), R(1.19f, 1.392f, 0.046f, 0.034f, 0.024f), R(1.24f, 1.38f, 0.026f, 0.02f, 0.014f),
        };

        static readonly Girth[] flyerJaw =
        {
            R(0.6f, 1.462f, 0.07f, 0.02f, 0.05f), R(0.72f, 1.435f, 0.066f, 0.014f, 0.04f), R(0.88f, 1.395f, 0.042f, 0.01f, 0.026f), R(1.04f, 1.365f, 0.036f, 0.01f, 0.022f), R(1.16f, 1.345f, 0.036f, 0.01f, 0.02f), R(1.21f, 1.337f, 0.018f, 0.006f, 0.01f),
        };

        // From its tip to the hips: the back of a body is up only when its rings run forward.
        static readonly Girth[] flyerTail =
        {
            R(-1.75f, 0.88f, 0.008f, 0.016f, 0.012f), R(-1.45f, 0.78f, 0.018f, 0.032f, 0.026f), R(-1.12f, 0.74f, 0.028f, 0.042f, 0.036f), R(-0.8f, 0.77f, 0.04f, 0.052f, 0.045f), R(-0.5f, 0.83f, 0.056f, 0.062f, 0.058f), R(-0.28f, 0.87f, 0.075f, 0.075f, 0.075f),
        };

        static void TombstoneFlyer(Spec s)
        {
            if (!fine)
            {
                // Low moves a figure in one piece, so there the wings are parts of their own that beat (UnitView.Simple).
                for (int side = -1; side <= 1; side += 2)
                {
                    f.Begin(FigureScale);
                    FlyerWing(side);
                    var wing = side < 0 ? Limb.LegFL : Limb.LegFR;
                    s.Flaps.Add(new FlapPart { Mesh = f.PartMesh((int)wing, "Flyer wing", false), Pivot = f.Pivot[(int)wing] * FigureScale, Side = side });
                }
                f.Begin(FigureScale);
            }
            else for (int side = -1; side <= 1; side += 2) FlyerWing(side);

            f.To(Limb.Base);
            f.Push(Vector3.zero, 0f, FlyerK);
            Body(flyerTrunk, 20, 3, true, Swatch.LizardHide);
            Scutes(flyerTrunk, 0.4f, 5.6f, 7, 0.045f);
            f.Pop();

            f.To(Limb.LegL, new Vector3(0f, 0.87f, -0.3f) * FlyerK);
            f.Bends(Limb.ShinL, new Vector3(0f, 0.75f, -0.95f) * FlyerK, 0.3f * FlyerK, Vector3.back);
            f.Push(Vector3.zero, 0f, FlyerK);
            Body(flyerTail, 12, 3, true, Swatch.LizardHide);
            Scutes(flyerTail, 0.2f, 4.8f, 15, 0.04f);
            f.Pop();

            f.To(Limb.Upper, new Vector3(0f, 1.05f, 0.3f) * FlyerK);
            f.Push(Vector3.zero, 0f, FlyerK);
            Body(flyerNeck, 14, 3, true, Swatch.LizardHide);
            Scutes(flyerNeck, 0.4f, 3.8f, 6, 0.035f);
            Body(flyerSkull, 16, 2, true, Swatch.LizardHide);
            // A bony crest swept back from the skull.
            Body(new[] { R(0.4f, 1.62f, 0.006f, 0.01f, 0.01f), R(0.55f, 1.575f, 0.016f, 0.04f, 0.03f), R(0.68f, 1.52f, 0.02f, 0.04f, 0.02f) }, 8, 3, true, Swatch.LizardHide);
            Teeth(flyerSkull, 2.3f, 6.8f, 15, 118f, 0.055f);
            for (int side = -1; side <= 1; side += 2)
            {
                Eye(side, new Vector3(side * 0.07f, 1.54f, 0.69f), 0.03f, Swatch.LizardHide);
                f.Blob(new Vector3(side * 0.018f, 1.418f, 1.205f), new Vector3(0.009f, 0.007f, 0.013f), 5, 3, Swatch.FeltBlack);
            }
            f.Pop();

            f.To(Limb.Head, new Vector3(0f, 1.465f, 0.62f) * FlyerK);
            f.Push(Vector3.zero, 0f, FlyerK);
            Body(flyerJaw, 14, 2, true, Swatch.LizardHide);
            Teeth(flyerJaw, 1.4f, 4.7f, 12, 62f, 0.045f);
            f.Pop();

            FlyerLeg(Limb.LegBL, Limb.ShinBL, -1); FlyerLeg(Limb.LegBR, Limb.ShinBR, 1);
        }

        // A ridge of bony plates along the back, as an alligator has: a low fin cut into points.
        static void Scutes(Girth[] r, float t0, float t1, int count, float high)
        {
            for (int row = -1; row <= 1; row += 2)
                Fall(count * 2 + 1, 1, false, true, One(Swatch.LizardHide), (i, t) => Skin(r, Mathf.Lerp(t0, t1, i / (count * 2f)), row * 17f, t == 0f ? -0.01f : (i & 1) == 1 ? high : 0.002f));
        }

        // Pointed teeth along both edges of a jaw, uneven, each one its own; a is where round the jaw they stand.
        static void Teeth(Girth[] r, float t0, float t1, int count, float a, float high)
        {
            for (int side = -1; side <= 1; side += 2)
                Fall(count * 3, 1, false, true, One(Swatch.OldBone), (i, t) =>
                {
                    int k = i % 3;
                    var root = Skin(r, Mathf.Lerp(t0, t1, (i / 3 + k * 0.32f) / count), side * a, -0.004f);
                    return t == 0f || k != 1 ? root : root + new Vector3(side * 0.006f, (0.55f + 0.45f * Uneven(i)) * (a > 90f ? -high : high), 0f);
                });
        }

        // Two feet under the body, hanging as it flies, three long claws on each.
        static void FlyerLeg(Limb limb, Limb shin, int side)
        {
            f.To(limb, new Vector3(side * 0.08f, 0.85f, -0.22f) * FlyerK);
            f.Bends(shin, new Vector3(side * 0.13f, 0.67f, -0.12f) * FlyerK, 0.03f * FlyerK);
            f.Push(Vector3.zero, 0f, FlyerK);
            float x = side * 0.13f;
            Body(new[]
            {
                R(-0.22f, 0.86f, 0.045f, 0.07f, 0.06f, 0f, side * 0.07f), R(-0.16f, 0.77f, 0.045f, 0.055f, 0.055f, 0f, side * 0.11f), R(-0.115f, 0.67f, 0.028f, 0.032f, 0.03f, 0f, x),
                R(-0.17f, 0.56f, 0.019f, 0.02f, 0.02f, 0f, x), R(-0.2f, 0.47f, 0.02f, 0.02f, 0.022f, 0f, x), R(-0.17f, 0.43f, 0.03f, 0.03f, 0.016f, 0f, x),
            }, 9, 2, true, Swatch.LizardHide);
            for (int c = -1; c <= 1; c++)
            {
                Tube(new[] { new Vector3(x + c * 0.014f, 0.435f, -0.17f), new Vector3(x + c * 0.045f, 0.41f, -0.09f), new Vector3(x + c * 0.055f, 0.35f, -0.065f) }, new[] { 0.014f, 0.012f, 0.002f }, 5, new[] { Swatch.LizardHide, Swatch.OldBone }, 2);
            }
            f.Pop();
        }

        // One wing: an arm to the wrist, three long fingers from there, and skin stretched between them back to the hip,
        // hollowed out behind from finger to finger.
        static void FlyerWing(int side)
        {
            Vector3 At(float x, float y, float z) { return new Vector3(side * x, y, z); }
            Vector3 shoulder = At(0.1f, 1.03f, 0.2f), elbow = At(0.46f, 1.12f, 0.02f), wrist = At(0.84f, 1.2f, 0.2f), tip = At(1.78f, 1.14f, -0.3f), second = At(1.36f, 1.04f, -0.66f), third = At(0.84f, 0.98f, -0.72f), hip = At(0.07f, 0.88f, -0.4f);
            f.To(side < 0 ? Limb.LegFL : Limb.LegFR, shoulder * FlyerK);
            f.Bends(side < 0 ? Limb.ShinFL : Limb.ShinFR, wrist * FlyerK, 0.16f * FlyerK, Vector3.right * side);
            f.Push(Vector3.zero, 0f, FlyerK);
            Tube(new[] { At(0.02f, 1f, 0.16f), shoulder, elbow, wrist }, new[] { 0.05f, 0.052f, 0.032f, 0.03f }, Detail(12), One(Swatch.LizardHide), 3);
            foreach (var end in new[] { tip, second, third }) Tube(new[] { wrist, Vector3.Lerp(wrist, end, 0.45f) + Vector3.up * 0.03f, end }, new[] { 0.024f, 0.016f, 0.004f }, 6, One(Swatch.LizardHide), 2);
            Tube(new[] { wrist, wrist + At(0.03f, 0.035f, 0.07f), wrist + At(0.02f, 0f, 0.15f) }, new[] { 0.018f, 0.014f, 0.002f }, 5, One(Swatch.OldBone), 2);
            // The skin, column by column from the body to the tip: each runs from the front edge to the back one.
            Vector3[] behind = { hip, third, second, tip };
            const int between = 5;
            Fall(between * 3 + 1, 5, side > 0, true, One(Swatch.WingSkin), (i, t) =>
            {
                int k = Mathf.Min(i / between, 2); float u = (i - k * between) / (float)between, sag = Mathf.Sin(u * Mathf.PI);
                var front = k > 0 ? wrist : u < 0.5f ? Vector3.Lerp(shoulder, elbow, u * 2f) : Vector3.Lerp(elbow, wrist, u * 2f - 1f);
                var back = Vector3.Lerp(behind[k], behind[k + 1], u); back = Vector3.Lerp(back, k > 0 ? wrist : At(0.42f, 1.1f, 0.05f), 0.2f * sag);
                return Vector3.Lerp(front, back, t) + Vector3.up * (0.07f * sag * Mathf.Sin(t * Mathf.PI));
            });
            f.Pop();
        }
    }
}
