using System.Linq;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The four-legged animals: one builder for all of them, and what lies on their skin (fur, ears, eyes, teeth). A kind is
    /// nothing but its measures: rings (see <see cref="Girth"/>) for the trunk, the neck with the head on it, the lower jaw,
    /// the tail, a fore and a hind leg, each ring with its place in the kind's coat, so colours run on from part to part.
    /// The legs start inside the trunk as shoulder and thigh. Low draws every second ring, with fewer sides and no fur.
    /// </summary>
    public static partial class PlaceholderModels
    {
        sealed class FourLegs
        {
            public Swatch Coat;
            /// <summary>From the rump to the chest, from the shoulders to the nose, from the cheeks to the chin, from the
            /// tip of the tail to its root; the right legs from the body to the ground.</summary>
            public Girth[] Trunk, Head, Jaw, Tail, Fore, Hind;
            /// <summary>The leg ring its lower half swings at, and how long the bend is.</summary>
            public int Knee = 3;
            public float Soft = 0.02f;
        }

        /// <summary>A ring of an animal: see <see cref="R"/>, and where in its coat the belly and the back lie.</summary>
        static Girth H(float z, float y, float side, float up, float down, float belly, float back, float x = 0f, float ridge = 0f)
        {
            var g = R(z, y, side, up, down, ridge, x);
            g.Coat = new Vector2(belly, back);
            return g;
        }

        static readonly Limb[] beastLeg = { Limb.LegBL, Limb.LegBR, Limb.LegFL, Limb.LegFR }, beastShin = { Limb.ShinBL, Limb.ShinBR, Limb.ShinFL, Limb.ShinFR };

        /// <summary>The whole animal but for its fur, ears, eyes and teeth. Its neck is the Upper limb, its jaw the Head, its
        /// tail LegL (as on the Tombstone Flyer). Base stays selected.</summary>
        static void Beast(FourLegs b)
        {
            for (int i = 0; i < 4; i++)
            {
                var leg = Leg(b, i);
                f.To(beastLeg[i], leg[1].At);
                f.Bends(beastShin[i], leg[b.Knee].At, b.Soft);
                Body(Few(leg), 12, 2, true, b.Coat);
            }
            f.To(Limb.LegL, b.Tail[b.Tail.Length - 1].At);
            Body(b.Tail, 10, 2, true, b.Coat);
            f.To(Limb.Upper, b.Head[1].At);
            Body(b.Head, 18, 2, true, b.Coat);
            f.To(Limb.Head, b.Jaw[0].At);
            Body(b.Jaw, 10, 1, true, b.Coat);
            f.To(Limb.Base);
            Body(Few(b.Trunk), 20, 2, true, b.Coat);
        }

        static Girth[] Few(Girth[] r) { return fine ? r : r.Where((g, i) => i % 2 == 0 || i == r.Length - 1).ToArray(); }

        // Leg i of four: hind ones first, left before right; the left is the right one's mirror image.
        static Girth[] Leg(FourLegs b, int i)
        {
            var leg = (Girth[])(i < 2 ? b.Hind : b.Fore).Clone();
            if (i % 2 == 0) for (int k = 0; k < leg.Length; k++) leg[k].At.x = -leg[k].At.x;
            return leg;
        }

        /// <summary>
        /// A row of fur: locks growing side by side across the skin at ring place t, from angle a0 to a1, lying back along the
        /// body by lie (in rings) and sinking to the belly by sink degrees. stand is how far their middles stand off; past the
        /// widest point they hang, by hang at most. Each lock has the coat's colour where it grows, a little lighter or darker.
        /// </summary>
        static void Pelt(Girth[] r, Swatch coat, float t, float a0, float a1, float lie, float sink, int locks, float stand, float hang = 0f)
        {
            if (!fine) return;
            int cols = Mathf.Max(3, Mathf.RoundToInt(locks * Mathf.Min(1f, detail * 1.25f))) * 2 + 1, seed = Mathf.RoundToInt(t * 37f + a0);
            Vector2 On(int i, float far)
            {
                bool mid = (i & 1) == 1;
                far *= mid ? 0.7f + 0.3f * Uneven(seed + i) : 0.45f + 0.15f * Uneven(seed + i);
                float a = Mathf.Lerp(a0, a1, (i + 0.6f * (Uneven(seed + i * 5) - 0.5f)) / (cols - 1f));
                a += (Mathf.Abs(a) < 1f ? 0f : Mathf.Sign(a)) * sink * far + (Uneven(seed + i * 7) - 0.5f) * (a1 - a0) / cols * 2.4f * far * far;
                return new Vector2(t + lie * far + (Uneven(seed + i * 3) - 0.5f) * 0.3f * lie * (1f - far), a);
            }
            Fall(cols, 3, lie > 0f, false, One(coat), (i, far) =>
            {
                var on = On(i, far); bool mid = (i & 1) == 1;
                var p = Skin(r, on.x, on.y, far == 0f ? -0.008f : stand * (mid ? 1f : 0.2f));
                p.y -= hang * far * far * Mathf.Max(0f, -Mathf.Cos(on.y * Mathf.Deg2Rad) + 0.3f) * (mid ? 1f : 0.5f);
                return p;
            }, (i, far) =>
            {
                var on = On(i, far);
                return Mathf.Clamp01(Shade(r, on.x, on.y) + (Uneven(seed + (i >> 1) * 11) - 0.5f) * 0.16f + (far - 0.5f) * 0.12f);
            });
        }

        /// <summary>An ear: a cupped leaf, open to the front and side, pale inside. half is its half width, cup its depth, round
        /// 0 for a pointed one and 1 for a round one; back and inside are places in the coat.</summary>
        static void EarShell(int side, Vector3 root, Vector3 tip, float half, float cup, float round, Swatch coat, float back, float inside)
        {
            var up = tip - root; var across = new Vector3(0.86f, 0f, -side * 0.5f);
            var behind = Vector3.Cross(up, across).normalized;
            if (behind.z > 0f) behind = -behind;
            for (int face = 0; face < 2; face++)
            {
                bool inner = face == 1;
                Fall(fine ? 5 : 3, fine ? 4 : 2, inner, false, One(coat), (i, h) =>
                {
                    float u = i / (fine ? 4f : 2f) * 2f - 1f;
                    float wide = half * Mathf.Lerp(Mathf.Pow(1f - h, 0.8f) * (1f + 1.2f * h), Mathf.Sqrt(1f - h * h), round);
                    return root + up * h + across * (u * wide) + behind * (cup * (1f - u * u) * (1f - 0.7f * h) - (inner ? half * 0.12f : 0f));
                }, (i, h) => inner ? inside : back + 0.15f * h);
            }
        }

        /// <summary>An eye set into the head: a dark rim, the iris and the pupil on one small dome. pupil is its half width: 0.5
        /// round, less for a slit.</summary>
        static void BeastEye(int side, Vector3 at, float r, Swatch iris, float ahead = 0.5f, float up = 0.12f, float pupil = 0.5f)
        {
            if (!fine) { f.Gem(at, r, iris); return; }
            f.Push(Matrix4x4.TRS(at, Quaternion.LookRotation(new Vector3(side, up, ahead)), Vector3.one * r));
            const int cols = 8;
            var p = new Vector3[cols * 4];
            for (int row = 0; row < 4; row++)
                for (int i = 0; i < cols; i++)
                {
                    float a = i * Mathf.PI * 2f / cols, wide = row == 0 ? 1.3f : row == 1 ? 0.95f : row == 2 ? pupil : 0f, high = row == 0 ? 1.1f : row == 1 ? 0.88f : row == 2 ? 0.6f : 0f;
                    p[row * cols + i] = new Vector3(Mathf.Cos(a) * wide, -Mathf.Sin(a) * high, row == 0 ? -0.25f : row == 1 ? 0.3f : row == 2 ? 0.62f : 0.72f);
                }
            f.Sheet(p, cols, 4, true, false, new[] { Swatch.FeltBlack, iris, Swatch.BlackIron }, 0.3f, 0.95f);
            f.Pop();
        }

        /// <summary>A row of teeth or claws growing from the skin on a line from one place to another (x along the rings, y round
        /// them in degrees), each by way; the first is fang times as long.</summary>
        static void Teeth(Girth[] r, Vector2 from, Vector2 to, int teeth, Vector3 way, float fang, Swatch s)
        {
            int cols = (fine ? teeth : (teeth + 1) / 2) * 2 + 1;
            Fall(cols, 1, false, true, One(s), (i, t) =>
            {
                var on = Vector2.Lerp(from, to, i / (cols - 1f));
                var root = Skin(r, on.x, on.y, -0.002f);
                return t == 0f || (i & 1) == 0 ? root : root + way * (i == 1 ? fang : 0.75f + 0.25f * Uneven(i));
            }, (i, t) => 0.5f + 0.4f * t);
        }
    }
}
