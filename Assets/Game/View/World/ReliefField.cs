using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Landscape round: one kind of tile (mesa, water, a ford) as a smooth field over the map, so its outline can be
    /// drawn round instead of in tile steps. The field is the tile mask blurred over about a tile either way: 0.5 lies
    /// on a straight tile edge, corners and stair-steps come out rounded. It is sampled on a lattice of
    /// <see cref="S"/> points a tile, reaching <see cref="M"/> tiles past the map's edge (the edge tiles carry on out
    /// there, then the mass ends), and <see cref="March"/> walks the lattice (marching squares) handing out the filled
    /// polygons and the outline's pieces. Built once per map, at match start; nothing here runs per frame.
    /// </summary>
    internal sealed class ReliefField
    {
        public readonly int S, M, Tw, Th, Nx, Nz;
        /// <summary>The field at the lattice points, row by row; null when the map has no such tile.</summary>
        public readonly float[] V;
        public readonly bool Any;
        readonly bool[] tile;
        readonly Vector3[] pts = new Vector3[8];
        readonly int[] crossAt = new int[4];
        readonly bool[] crossExit = new bool[4];

        public delegate void PolyFn(Vector3[] points, int count);
        public delegate void EdgeFn(Vector3 a, Vector3 b);

        public ReliefField(MapDef map, System.Func<Sim.Terrain, bool> isOn, int perTile, int margin)
        {
            S = perTile; M = margin;
            Tw = map.Width + 2 * M; Th = map.Height + 2 * M;
            Nx = Tw * S + 1; Nz = Th * S + 1;
            tile = new bool[Tw * Th];
            for (int ty = 1; ty < Th - 1; ty++)
                for (int tx = 1; tx < Tw - 1; tx++)
                {
                    int mx = Mathf.Clamp(tx - M, 0, map.Width - 1), my = Mathf.Clamp(ty - M, 0, map.Height - 1);
                    if (!isOn(map.At(mx, my))) continue;
                    tile[ty * Tw + tx] = true;
                    Any = true;
                }
            if (!Any) return;
            // Only lattice points within two tiles of such a tile can be above zero.
            var near = new bool[Tw * Th];
            for (int ty = 0; ty < Th; ty++)
                for (int tx = 0; tx < Tw; tx++)
                {
                    if (!tile[ty * Tw + tx]) continue;
                    for (int oy = -2; oy <= 2; oy++)
                        for (int ox = -2; ox <= 2; ox++)
                        {
                            int nx = tx + ox, ny = ty + oy;
                            if (nx >= 0 && ny >= 0 && nx < Tw && ny < Th) near[ny * Tw + nx] = true;
                        }
                }
            V = new float[Nx * Nz];
            for (int j = 0; j < Nz; j++)
            {
                int ty = Mathf.Min(j / S, Th - 1);
                for (int i = 0; i < Nx; i++)
                    if (near[ty * Tw + Mathf.Min(i / S, Tw - 1)]) V[j * Nx + i] = Smooth(X(i), X(j));
            }
        }

        /// <summary>World x (or z) of lattice column (or row) i.</summary>
        public float X(int i) { return (float)i / S - M; }

        /// <summary>Whether the tile at these lattice-tile coordinates (0 is M tiles before the map) is of the kind.</summary>
        public bool On(int tx, int ty) { return tx >= 0 && ty >= 0 && tx < Tw && ty < Th && tile[ty * Tw + tx]; }

        bool softened;

        /// <summary>
        /// Ground and light round: smooths the field once more, so a shore that runs in steps along a diagonal comes out
        /// as one curve. Narrow arms keep their middle. For flat things only (water, ice, lava, drifts): rock keeps the
        /// tiles' own rim, because that is what stops a figure.
        /// </summary>
        public ReliefField Soften()
        {
            if (!Any) return this;
            int r = S;
            var a = new float[V.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                bool rows = pass == 0;
                var from = rows ? V : a;
                var to = rows ? a : new float[V.Length];
                int lines = rows ? Nz : Nx, n = rows ? Nx : Nz, step = rows ? 1 : Nx, skip = rows ? Nx : 1;
                for (int l = 0; l < lines; l++)
                {
                    int o = l * skip;
                    float sum = 0f;
                    for (int i = -r; i <= r; i++) sum += from[o + Mathf.Clamp(i, 0, n - 1) * step];
                    for (int i = 0; i < n; i++)
                    {
                        to[o + i * step] = sum / (2 * r + 1);
                        sum += from[o + Mathf.Min(n - 1, i + r + 1) * step] - from[o + Mathf.Max(0, i - r) * step];
                    }
                }
                a = to;
            }
            for (int i = 0; i < a.Length; i++)
            {
                if (V[i] > 0.8f) a[i] = Mathf.Max(a[i], 0.5f + (V[i] - 0.8f));
                V[i] = a[i] < 1e-4f ? 0f : a[i];
            }
            softened = true;
            return this;
        }

        /// <summary>The field as drawn at any point, between the lattice points.</summary>
        public float At(float x, float z) { return Any ? Between(V, x, z) : 0f; }

        /// <summary>A lattice's value at any point, between its points.</summary>
        public float Between(float[] lattice, float x, float z)
        {
            float fx = Mathf.Clamp((x + M) * S, 0f, Nx - 1.001f), fz = Mathf.Clamp((z + M) * S, 0f, Nz - 1.001f);
            int i = (int)fx, j = (int)fz, k = j * Nx + i;
            fx -= i; fz -= j;
            return Mathf.Lerp(Mathf.Lerp(lattice[k], lattice[k + 1], fx), Mathf.Lerp(lattice[k + Nx], lattice[k + Nx + 1], fx), fz);
        }

        float TileAt(int x, int y) { return On(x + M, y + M) ? 1f : 0f; }

        // The mask blurred by one tile: the share of the unit square around the point that the kind covers.
        float Bilinear(float x, float z)
        {
            float fx = x - 0.5f, fz = z - 0.5f;
            int x0 = Mathf.FloorToInt(fx), z0 = Mathf.FloorToInt(fz);
            float tx = fx - x0, tz = fz - z0;
            float a = TileAt(x0, z0), b = TileAt(x0 + 1, z0), c = TileAt(x0, z0 + 1), d = TileAt(x0 + 1, z0 + 1);
            return (a + (b - a) * tx) * (1f - tz) + (c + (d - c) * tx) * tz;
        }

        /// <summary>The field at any point: 1 well inside, 0 well outside, 0.5 on a straight tile edge.</summary>
        public float Smooth(float x, float z)
        {
            const float o = 1f / 3f;
            float s = 0f;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++) s += Bilinear(x + i * o, z + j * o);
            return s / 9f;
        }

        /// <summary>The direction out of the mass at a point near its outline (zero where the field is flat).</summary>
        public Vector2 Outward(float x, float z)
        {
            const float e = 0.2f;
            var g = softened
                ? new Vector2(At(x + 0.4f, z) - At(x - 0.4f, z), At(x, z + 0.4f) - At(x, z - 0.4f))
                : new Vector2(Smooth(x + e, z) - Smooth(x - e, z), Smooth(x, z + e) - Smooth(x, z - e));
            float m = g.magnitude;
            return m < 1e-5f ? Vector2.zero : g / -m;
        }

        /// <summary>
        /// Each lattice point's distance in tiles to the nearest point below the level (0 outside the mass), a little
        /// smoothed: how deep inside the mass it lies.
        /// </summary>
        public float[] Distance(float level)
        {
            var d = new float[V.Length];
            float a = 1f / S, b = 1.41421f / S;
            for (int i = 0; i < d.Length; i++) d[i] = V[i] < level ? 0f : 1e6f;
            for (int j = 0; j < Nz; j++)
                for (int i = 0; i < Nx; i++)
                {
                    int k = j * Nx + i;
                    float v = d[k];
                    if (v <= 0f) continue;
                    if (i > 0) v = Mathf.Min(v, d[k - 1] + a);
                    if (j > 0)
                    {
                        v = Mathf.Min(v, d[k - Nx] + a);
                        if (i > 0) v = Mathf.Min(v, d[k - Nx - 1] + b);
                        if (i < Nx - 1) v = Mathf.Min(v, d[k - Nx + 1] + b);
                    }
                    d[k] = v;
                }
            for (int j = Nz - 1; j >= 0; j--)
                for (int i = Nx - 1; i >= 0; i--)
                {
                    int k = j * Nx + i;
                    float v = d[k];
                    if (v <= 0f) continue;
                    if (i < Nx - 1) v = Mathf.Min(v, d[k + 1] + a);
                    if (j < Nz - 1)
                    {
                        v = Mathf.Min(v, d[k + Nx] + a);
                        if (i < Nx - 1) v = Mathf.Min(v, d[k + Nx + 1] + b);
                        if (i > 0) v = Mathf.Min(v, d[k + Nx - 1] + b);
                    }
                    d[k] = v;
                }
            // One soft pass, so the ridges the chamfer leaves along the diagonals do not show as creases.
            var o = new float[d.Length];
            for (int j = 0; j < Nz; j++)
                for (int i = 0; i < Nx; i++)
                {
                    int k = j * Nx + i;
                    if (d[k] <= 0f || i == 0 || j == 0 || i == Nx - 1 || j == Nz - 1) { o[k] = d[k]; continue; }
                    o[k] = (d[k] * 4f + d[k - 1] + d[k + 1] + d[k - Nx] + d[k + Nx]) / 8f;
                }
            return o;
        }

        /// <summary>
        /// Walks the lattice and hands out, cell by cell, the polygon of the cell that lies inside the level (corners
        /// in order; y is the height lattice's value there, or 0 without one) and each piece of the outline crossing
        /// the cell. Cells of the tiles flagged in skipTile are left out (the caller draws those itself). A point on a
        /// shared lattice edge comes out the same from both cells, so neighbouring pieces meet without a crack.
        /// </summary>
        public void March(float level, float[] height, bool[] skipTile, PolyFn poly, EdgeFn edge)
        {
            if (!Any) return;
            for (int j = 0; j < Nz - 1; j++)
                for (int i = 0; i < Nx - 1; i++)
                {
                    int v0 = j * Nx + i, v1 = v0 + 1, v2 = v0 + Nx + 1, v3 = v0 + Nx;
                    bool i0 = V[v0] >= level, i1 = V[v1] >= level, i2 = V[v2] >= level, i3 = V[v3] >= level;
                    if (!(i0 || i1 || i2 || i3)) continue;
                    if (skipTile != null && skipTile[(j / S) * Tw + i / S]) continue;
                    int n = 0, nc = 0;
                    Step(v0, v1, i0, i1, level, height, ref n, ref nc);
                    Step(v1, v2, i1, i2, level, height, ref n, ref nc);
                    Step(v2, v3, i2, i3, level, height, ref n, ref nc);
                    Step(v3, v0, i3, i0, level, height, ref n, ref nc);
                    if (poly != null && n >= 3) poly(pts, n);
                    if (edge == null) continue;
                    for (int c = 0; c < nc; c++)
                        if (crossExit[c]) edge(pts[crossAt[c]], pts[crossAt[(c + 1) % nc]]);
                }
        }

        void Step(int a, int b, bool ina, bool inb, float level, float[] height, ref int n, ref int nc)
        {
            if (ina) pts[n++] = Point(a, height);
            if (ina == inb) return;
            // From the lower index up, whichever way the cell walks the edge.
            int lo = a < b ? a : b, hi = a < b ? b : a;
            float t = Mathf.Clamp01((level - V[lo]) / (V[hi] - V[lo]));
            var p = Vector3.Lerp(Point(lo, height), Point(hi, height), t);
            crossAt[nc] = n; crossExit[nc] = ina; nc++;
            pts[n++] = p;
        }

        Vector3 Point(int v, float[] height)
        {
            return new Vector3(X(v % Nx), height != null ? height[v] : 0f, X(v / Nx));
        }
    }

    /// <summary>
    /// Landscape round: the triangle lists of one merged, flat-shaded terrain mesh drawn with the relief texture
    /// (<see cref="MapRelief.Texture"/>): rock, wet banks, ford beds, ruin walls.
    /// </summary>
    internal sealed class ReliefMesh
    {
        readonly List<Vector3> verts = new List<Vector3>(8192);
        readonly List<Vector3> normals = new List<Vector3>(8192);
        readonly List<Vector2> uvs = new List<Vector2>(8192);
        readonly List<int> tris = new List<int>(8192);

        public int VertexCount { get { return verts.Count; } }

        /// <summary>A triangle seen from the side the given direction points to (its winding is turned to suit).</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 toward)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            n.Normalize();
            if (Vector3.Dot(n, toward) < 0f)
            {
                var p = b; b = c; c = p;
                var u = ub; ub = uc; uc = u;
                n = -n;
            }
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }

        /// <summary>The same with a normal given for each corner (a worn, rounded top); the winding follows toward.</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 na, Vector3 nb, Vector3 nc, Vector3 toward)
        {
            int at = normals.Count;
            Tri(a, b, c, ua, ub, uc, toward);
            if (normals.Count == at) return;
            bool turned = verts[at + 1] != b;
            normals[at] = na; normals[at + 1] = turned ? nc : nb; normals[at + 2] = turned ? nb : nc;
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 toward)
        {
            Tri(a, b, c, ua, ub, uc, toward);
            Tri(a, c, d, ua, uc, ud, toward);
        }

        /// <summary>
        /// A box standing on bottomCenter: its sides run from texture row vBottom at the foot to vTop at the top, its
        /// lid takes vLid; u runs along each side from u0 at uPerUnit a world unit.
        /// </summary>
        public void Box(Vector3 bottomCenter, Vector3 size, float vBottom, float vTop, float vLid, float u0, float uPerUnit)
        {
            float hx = size.x * 0.5f, hz = size.z * 0.5f;
            var c = bottomCenter;
            var p0 = c + new Vector3(-hx, 0, -hz); var p1 = c + new Vector3(hx, 0, -hz);
            var p2 = c + new Vector3(hx, 0, hz); var p3 = c + new Vector3(-hx, 0, hz);
            var up = Vector3.up * size.y;
            Side(p0, p1, up, vBottom, vTop, u0, uPerUnit, Vector3.back);
            Side(p1, p2, up, vBottom, vTop, u0 + 0.17f, uPerUnit, Vector3.right);
            Side(p2, p3, up, vBottom, vTop, u0 + 0.31f, uPerUnit, Vector3.forward);
            Side(p3, p0, up, vBottom, vTop, u0 + 0.53f, uPerUnit, Vector3.left);
            var lid = new Vector2(u0, vLid);
            Quad(p0 + up, p1 + up, p2 + up, p3 + up, lid, lid + new Vector2(size.x * uPerUnit, 0f),
                lid + new Vector2(size.x * uPerUnit, 0f), lid, Vector3.up);
        }

        void Side(Vector3 a, Vector3 b, Vector3 up, float vBottom, float vTop, float u0, float uPerUnit, Vector3 toward)
        {
            float u1 = u0 + (b - a).magnitude * uPerUnit;
            Quad(a, b, b + up, a + up, new Vector2(u0, vBottom), new Vector2(u1, vBottom), new Vector2(u1, vTop), new Vector2(u0, vTop), toward);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
