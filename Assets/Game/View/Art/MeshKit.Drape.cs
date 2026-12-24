using UnityEngine;

namespace AgeOfVillages.View
{
    public sealed partial class MeshKit
    {
        /// <summary>A point of a surface: u runs across it (0 to 1), v from its head (0) to its foot (1).</summary>
        public delegate Vector3 Surface(float u, float v);

        static Vector3 NormalOf(Surface p, float u, float v)
        {
            const float e = 0.01f;
            u = Mathf.Clamp(u, e, 1f - e); v = Mathf.Clamp(v, 2f * e, 1f - e); // off the very head, where a cone's corners meet
            return Vector3.Cross(p(u + e, v) - p(u - e, v), p(u, v + e) - p(u, v - e)).normalized;
        }

        /// <summary>
        /// A smooth curved surface: canvas, hide, bent iron, a sail. It is seen from the side that looks along facing (from both
        /// when twoSided). paint gives each column its swatch, so stripes are columns. Low graphics draws half the rows.
        /// </summary>
        public void Drape(Surface p, int cols, int rows, System.Func<int, Swatch> paint, Vector3 facing, bool twoSided = false)
        {
            if (!Fine) rows = (rows + 1) / 2;
            float turn = Vector3.Dot(NormalOf(p, 0.5f, 0.5f), facing) < 0f ? -1f : 1f;
            for (int c = 0; c < cols; c++)
            {
                float u0 = c / (float)cols, u1 = (c + 1f) / cols;
                var s = paint(c);
                for (int r = 0; r < rows; r++)
                {
                    float v0 = r / (float)rows, v1 = (r + 1f) / rows;
                    Soft(p(u0, v1), p(u0, v0), p(u1, v0), p(u1, v1), NormalOf(p, u0, v1) * turn, NormalOf(p, u0, v0) * turn, NormalOf(p, u1, v0) * turn, NormalOf(p, u1, v1) * turn, s, 1f - v1, 1f - v0);
                    if (twoSided) Soft(p(u0, v1), p(u0, v0), p(u1, v0), p(u1, v1), NormalOf(p, u0, v1) * -turn, NormalOf(p, u0, v0) * -turn, NormalOf(p, u1, v0) * -turn, NormalOf(p, u1, v1) * -turn, s, 1f - v1, 1f - v0);
                }
            }
        }

        /// <summary>Lays everything drawn so far, made on level ground, on the ground as it is.</summary>
        public void Settle()
        {
            for (int i = 0; i < verts.Count; i++) verts[i] += Vector3.up * WorldGround.Height(verts[i].x, verts[i].z);
        }

        /// <summary>Leaves laid like shakes over a surface, points down the slope, lit as part of it.</summary>
        public void Leaves(Surface p, int across, int rows, System.Func<int, Swatch> paint, Vector3 facing)
        {
            float turn = Vector3.Dot(NormalOf(p, 0.5f, 0.5f), facing) < 0f ? -1f : 1f, w = 0.66f / across;
            for (int r = 0; r < rows; r++)
                for (int i = 0; i < across; i++)
                {
                    float q = Noise.Hash(i, r, 83), u = (i + 0.5f + (r % 2) * 0.5f + (q - 0.5f) * 0.3f) / (across + 0.5f), v0 = r / (float)rows, v1 = Mathf.Min(1f, (r + 1.6f) / rows), vm = Mathf.Lerp(v0, v1, 0.45f);
                    var n = NormalOf(p, u, vm) * turn; var tip = p(u, v1) + n * (0.045f + 0.03f * q); var head = p(u, v0) + n * 0.01f;
                    var l = p(Mathf.Max(0f, u - w), vm) + n * 0.03f; var o = p(Mathf.Min(1f, u + w), vm) + n * 0.03f;
                    var lean = (tip - head).normalized * (0.5f * q - 0.1f);
                    var side = (o - l).normalized * 0.3f;
                    Soft(tip, l, head, o, n + lean, n + lean - side, n, n + lean + side, paint(i * 3 + r * 5));
                }
        }

        // A quad with these normals, wound to be seen from the side they look to.
        void Soft(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Swatch s, float foot = 0f, float head = 1f)
        {
            if (Vector3.Dot(Vector3.Cross(c - a, d - b), na + nb + nc + nd) >= 0f) Curved(a, b, c, d, na, nb, nc, nd, s, foot, head);
            else Curved(d, c, b, a, nd, nc, nb, na, s, foot, head);
        }
    }
}
