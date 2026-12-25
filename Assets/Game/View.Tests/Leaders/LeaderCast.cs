using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.Mathf;

namespace AgeOfVillages.View.Tests
{
    /// <summary>From clay to a figure the portrait studio can photograph.</summary>
    public static partial class LeaderClay
    {
        /// <summary>
        /// The part of a bust the studio's frame shows as a mesh, open at the back: a net drawn over the clay with a knot
        /// every step centimetres, scale units a centimetre.
        /// Colours are linear, the gloss in their alpha; uv holds how open the place lies, how much light goes under it, and
        /// whether the studio's two lamps behind the figure (they throw no shadows of their own) reach it.
        /// </summary>
        public static Mesh Cast(string id, float step, float scale)
        {
            var low = V(-23f, -23f, -10f);
            int nx = CeilToInt(46f / step), ny = CeilToInt(43f / step), nz = CeilToInt(30f / step), nxy = nx * ny;
            var d = new float[nxy * nz];
            const int B = 4;
            // Block by block; a block whose middle is far from the clay is not looked at closer.
            Parallel.For(0, (nz + B - 1) / B, bz =>
            {
                for (int by = 0; by < ny; by += B)
                    for (int bx = 0; bx < nx; bx += B)
                    {
                        float mid = Bust(id, low + V(bx + B / 2, by + B / 2, bz * B + B / 2) * step).D;
                        for (int z = bz * B; z < Min(nz, bz * B + B); z++)
                            for (int y = by; y < Min(ny, by + B); y++)
                                for (int x = bx; x < Min(nx, bx + B); x++)
                                    d[z * nxy + y * nx + x] = Abs(mid) > 1.3f ? mid : Bust(id, low + V(x, y, z) * step).D;
                    }
            });

            // A knot in every cell the surface goes through, in the middle of where it cuts the cell's edges.
            var at = new int[d.Length];
            var spots = new List<Vector3>();
            var tris = new List<int>();
            for (int z = 0; z < nz - 1; z++)
                for (int y = 0; y < ny - 1; y++)
                    for (int x = 0; x < nx - 1; x++)
                    {
                        int i = z * nxy + y * nx + x, cuts = 0;
                        var sum = Vector3.zero;
                        for (int e = 0; e < 12; e++)
                        {
                            // Edge e runs along axis e / 4 from one of four corners.
                            int axis = e >> 2, u = e & 1, v = (e >> 1) & 1;
                            var c = axis == 0 ? new Vector3Int(0, u, v) : axis == 1 ? new Vector3Int(u, 0, v) : new Vector3Int(u, v, 0);
                            int a = i + c.x + c.y * nx + c.z * nxy, b = a + (axis == 0 ? 1 : axis == 1 ? nx : nxy);
                            if (d[a] < 0f == d[b] < 0f) continue;
                            float t = d[a] / (d[a] - d[b]);
                            sum += V(c.x + (axis == 0 ? t : 0f), c.y + (axis == 1 ? t : 0f), c.z + (axis == 2 ? t : 0f));
                            cuts++;
                        }
                        at[i] = spots.Count;
                        if (cuts == 0) continue;
                        spots.Add(low + (V(x, y, z) + sum / cuts) * step);
                        if (x == 0 || y == 0 || z == 0) continue;
                        // The three edges at this cell's corner: four knots each round the ones the surface cuts.
                        if (d[i] < 0f != d[i + 1] < 0f) Knit(tris, d[i] < 0f, at[i], at[i - nx], at[i - nx - nxy], at[i - nxy]);
                        if (d[i] < 0f != d[i + nx] < 0f) Knit(tris, d[i] < 0f, at[i], at[i - nxy], at[i - nxy - 1], at[i - 1]);
                        if (d[i] < 0f != d[i + nxy] < 0f) Knit(tris, d[i] < 0f, at[i], at[i - 1], at[i - 1 - nx], at[i - nx]);
                    }

            var places = spots.ToArray();
            var normals = new Vector3[places.Length];
            var colors = new Color[places.Length];
            var open = new Vector4[places.Length];
            // The studio's lamps and camera, seen from the eyes of a figure 82 centimetres tall and turned by 24 degrees.
            var turned = Quaternion.Euler(0f, 24f, 0f);
            Vector3 rim = turned * V(65.6f, 28.7f, -73.8f), kick = turned * V(-73.8f, -20.5f, -49.2f), viewer = turned * V(0f, 0.1f, 1f);
            Parallel.For(0, places.Length, k =>
            {
                const float e = 0.05f;
                var p = places[k];
                var c = Bust(id, p);
                var n = V(Bust(id, p + V(e, 0f, 0f)).D - c.D, Bust(id, p + V(0f, e, 0f)).D - c.D, Bust(id, p + V(0f, 0f, e)).D - c.D).normalized;
                places[k] = p * scale;
                normals[k] = n;
                colors[k] = new Color(c.C.x, c.C.y, c.C.z, c.Gloss);
                if (Vector3.Dot(n, viewer) < -0.3f) return; // never seen
                float sky = 1f, weight = 0.375f;
                for (float h = 0.35f; h < 5f; h *= 2.3f, weight *= 0.72f) sky -= weight * Clamp01((h - Bust(id, p + n * h).D) / h);
                open[k] = new Vector4(Clamp(sky, 0.08f, 1f), c.Skin, Reach(id, p, n, rim), Reach(id, p, n, kick));
            });
            var mesh = new Mesh
            {
                name = id, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32,
                vertices = places, normals = normals, colors = colors, triangles = tris.ToArray(),
            };
            mesh.SetUVs(0, open);
            return mesh;
        }

        // How much of a lamp's light gets from there to p.
        static float Reach(string id, Vector3 p, Vector3 n, Vector3 lamp)
        {
            var way = (lamp - p).normalized;
            if (Vector3.Dot(n, way) <= 0f) return 0f;
            float light = 1f;
            for (float t = 0.5f; t < 24f && light > 0f; t *= 1.5f) light = Min(light, Clamp01(0.6f + 5f * Bust(id, p + n * 0.15f + way * t).D / t));
            return light;
        }

        static void Knit(List<int> tris, bool outward, int a, int b, int c, int d)
        {
            if (outward) { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d); }
            else { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(a); tris.Add(d); tris.Add(c); }
        }
    }
}
