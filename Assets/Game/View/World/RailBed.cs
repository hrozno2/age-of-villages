using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A railway's gravel bed (shared by the train's line and Ironhorse's): a bank with an uneven shoulder and a ragged
    /// foot instead of a smooth ramp, broken stone lying over it and spilt past it, and dry weeds along the edge.
    /// Built into the line's one mesh; half the stones and no weeds on Low.
    /// </summary>
    internal static class RailBed
    {
        /// <summary>One length of bank from a to b (on the ground), side pointing right of the way at each end.</summary>
        public static void Bank(MeshKit k, Vector3 a, Vector3 b, Vector3 sideA, Vector3 sideB, float top, float foot, float high, int index, int seed)
        {
            var up = Vector3.up * high;
            for (int s = -1; s <= 1; s += 2)
            {
                float ta = top + Rough(index, s, seed) * 0.14f, tb = top + Rough(index + 1, s, seed) * 0.14f;
                float fa = foot + Rough(index, s, seed + 1) * 0.5f, fb = foot + Rough(index + 1, s, seed + 1) * 0.5f;
                // Half way down the bank breaks: steep above, spilt out flat below.
                float ma = Mathf.Lerp(ta, fa, 0.42f + Rough(index, s, seed + 2) * 0.2f), mb = Mathf.Lerp(tb, fb, 0.42f + Rough(index + 1, s, seed + 2) * 0.2f);
                var t0 = a + sideA * (s * ta) + up; var t1 = b + sideB * (s * tb) + up;
                var m0 = a + sideA * (s * ma) + up * 0.42f; var m1 = b + sideB * (s * mb) + up * 0.42f;
                var f0 = a + sideA * (s * fa) - Vector3.up * 0.02f; var f1 = b + sideB * (s * fb) - Vector3.up * 0.02f;
                if (s > 0) { k.Quad(m0, t0, t1, m1, Swatch.RockDark); k.Quad(f0, m0, m1, f1, Swatch.Rock); k.Quad(a + up, b + up, t1, t0, Swatch.Rock); }
                else { k.Quad(m1, t1, t0, m0, Swatch.RockDark); k.Quad(f1, m1, m0, f0, Swatch.Rock); k.Quad(t0, t1, b + up, a + up, Swatch.Rock); }
            }
        }

        /// <summary>The loose stone and weeds over the same length.</summary>
        public static void Gravel(MeshKit k, Vector3 a, Vector3 b, Vector3 side, float top, float foot, float high, int index, int seed, bool low)
        {
            float len = (b - a).magnitude;
            int stones = Mathf.RoundToInt(len * (low ? 4f : 9f));
            for (int i = 0; i < stones; i++)
            {
                int id = index * 32 + i;
                // Thickest on the shoulder, thinning out over the foot and past it.
                float h = Noise.Hash(id, 1, seed + 5), far = Mathf.Lerp(top * 0.1f, foot + 0.75f, h * (0.45f + 0.55f * h));
                float s = (i & 1) == 0 ? -1f : 1f;
                float y = far < top ? high : Mathf.Max(0f, high * (1f - (far - top) / Mathf.Max(0.05f, foot - top)));
                float size = 0.09f + 0.17f * Noise.Hash(id, 2, seed + 5) * Noise.Hash(id, 3, seed + 5);
                if (far < top) size *= 0.7f;
                var at = Vector3.Lerp(a, b, Noise.Hash(id, 4, seed + 5)) + side * (s * far) + Vector3.up * (y - size * 0.25f);
                k.Push(at, Noise.Hash(id, 5, seed + 5) * 360f);
                float n = Noise.Hash(id, 6, seed + 5);
                k.Taper(Vector3.zero, new Vector2(size * 1.35f, size), new Vector2(size * 0.7f, size * 0.5f), size * 0.8f,
                    n < 0.5f ? Swatch.RockDark : Swatch.Rock, n < 0.75f ? Swatch.Rock : Swatch.IceStone);
                k.Pop();
            }
            if (low) return;
            for (int s = -1; s <= 1; s += 2)
            {
                if (Noise.Hash(index, s + 2, seed + 7) > 0.4f) continue;
                var root = Vector3.Lerp(a, b, Noise.Hash(index, s + 4, seed + 7)) + side * (s * (foot + Noise.Hash(index, s + 6, seed + 7) * 0.4f));
                for (int i = 0; i < 4; i++)
                {
                    float yaw = (i * 0.25f + Noise.Hash(index * 4 + i, s + 8, seed + 7) * 0.2f) * Mathf.PI * 2f, tall = 0.22f + 0.22f * Noise.Hash(index * 4 + i, s + 10, seed + 7);
                    var lean = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                    var wide = new Vector3(-lean.z, 0f, lean.x) * 0.045f;
                    var tip = root + lean * 0.16f + Vector3.up * tall;
                    k.Tri(root - wide, root + wide, tip, Swatch.Tuft);
                    k.Tri(root + wide, root - wide, tip, Swatch.Tuft);
                }
            }
        }

        static float Rough(int i, int side, int seed) { return Noise.Hash(i, side + 2, seed) - 0.5f; }
    }
}
