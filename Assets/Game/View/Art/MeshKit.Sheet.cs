using UnityEngine;

namespace AgeOfVillages.View
{
    public sealed partial class MeshKit
    {
        /// <summary>A point of a surface: u runs across it (0 to 1), v from its head (0) to its foot (1).</summary>
        public delegate Vector3 Surface(float u, float v);

        /// <summary>
        /// A smooth curved surface: canvas, hide, bent iron, a sail. It is seen from the side that looks along facing (from both
        /// when twoSided). paint gives each column its swatch, so stripes are columns.
        /// </summary>
        public void Sheet(Surface p, int cols, int rows, System.Func<int, Swatch> paint, Vector3 facing, bool twoSided = false)
        {
            Vector3 N(float u, float v)
            {
                const float e = 0.01f;
                u = Mathf.Clamp(u, e, 1f - e); v = Mathf.Clamp(v, 2f * e, 1f - e); // off the very head, where a cone's corners meet
                return Vector3.Cross(p(u + e, v) - p(u - e, v), p(u, v + e) - p(u, v - e)).normalized;
            }
            float turn = Vector3.Dot(N(0.5f, 0.5f), facing) < 0f ? -1f : 1f;
            for (int c = 0; c < cols; c++)
            {
                float u0 = c / (float)cols, u1 = (c + 1f) / cols;
                var s = paint(c);
                for (int r = 0; r < rows; r++)
                {
                    float v0 = r / (float)rows, v1 = (r + 1f) / rows;
                    var lo0 = p(u0, v1); var hi0 = p(u0, v0); var hi1 = p(u1, v0); var lo1 = p(u1, v1);
                    var a = N(u0, v1) * turn; var b = N(u0, v0) * turn; var g = N(u1, v0) * turn; var d = N(u1, v1) * turn;
                    bool front = Vector3.Dot(Vector3.Cross(hi1 - lo0, lo1 - hi0), a + b + g + d) >= 0f;
                    if (front) Curved(lo0, hi0, hi1, lo1, a, b, g, d, s); else Curved(lo1, hi1, hi0, lo0, d, g, b, a, s);
                    if (!twoSided) continue;
                    if (front) Curved(lo1, hi1, hi0, lo0, -d, -g, -b, -a, s); else Curved(lo0, hi0, hi1, lo1, -a, -b, -g, -d, s);
                }
            }
        }
    }
}
