using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>The rounded half of the kit: sheets with shared, smooth normals, boxes with a small bevel, and the one
    /// skinned mesh a jointed figure is drawn with.</summary>
    public sealed partial class MeshKit
    {
        Vector3[] sheetAt = new Vector3[256], sheetN = new Vector3[256];

        /// <summary>
        /// A smooth surface through a grid of points, rows * cols of them (row by row). Seen from its front the rows go up
        /// and the columns to the left when they turn from x to z; flip turns it over. wrap closes each row into a ring.
        /// bands holds one swatch per strip between two rows (or one for all). v holds where each point lies in its
        /// swatch's cell, 0 at the bottom; without it the rows run from v0 to v1. lay says where each point lies on its
        /// surface layer, so that hair runs along a lock (a ring has one point more a row, to close on); without it the
        /// layer is wrapped round the figure.
        /// </summary>
        public void Smooth(Vector3[] p, int cols, int rows, bool wrap, bool flip, Swatch[] bands, float v0 = 0f, float v1 = 1f, float[] v = null, Vector2[] lay = null)
        {
            int n = cols * rows;
            if (sheetAt.Length < n) { sheetAt = new Vector3[n * 2]; sheetN = new Vector3[n * 2]; }
            for (int i = 0; i < n; i++) { sheetAt[i] = m.MultiplyPoint3x4(p[i]); sheetN[i] = Vector3.zero; }
            int strips = wrap ? cols : cols - 1;
            for (int r = 0; r + 1 < rows; r++)
                for (int c = 0; c < strips; c++)
                {
                    int a = r * cols + c, b = a + cols, d = r * cols + (c + 1) % cols, e = d + cols;
                    var face = Vector3.Cross(sheetAt[e] - sheetAt[a], sheetAt[d] - sheetAt[b]);
                    sheetN[a] += face; sheetN[b] += face; sheetN[d] += face; sheetN[e] += face;
                }
            // A row drawn together into one point is one point of the surface.
            for (int r = 0; r < rows; r++)
            {
                bool one = true; var sum = Vector3.zero;
                for (int c = 0; c < cols && one; c++) { one = (sheetAt[r * cols + c] - sheetAt[r * cols]).sqrMagnitude < 1e-10f; sum += sheetN[r * cols + c]; }
                if (one) for (int c = 0; c < cols; c++) sheetN[r * cols + c] = sum;
            }
            float sign = flip ? -1f : 1f;
            int across = wrap ? cols + 1 : cols, first = 0;
            Swatch last = default;
            for (int r = 0; r + 1 < rows; r++)
            {
                var s = bands[bands.Length == 1 ? 0 : r];
                if (Remap != null) s = Remap[(int)s];
                bool fresh = r == 0 || s != last;
                last = s;
                if (fresh) { first = verts.Count; Row(r, cols, rows, across, s, sign, v0, v1, v, lay); }
                else first += across;
                Row(r + 1, cols, rows, across, s, sign, v0, v1, v, lay);
                for (int c = 0; c < strips; c++)
                {
                    int a = first + c, b = a + across, d = a + 1, e = b + 1;
                    if (flip) { Corner(a, d, e); Corner(a, e, b); }
                    else { Corner(a, b, e); Corner(a, e, d); }
                }
            }
        }

        // Where a rounded point lies on its surface layer: the weave and grain wrapped round the figure, a person's
        // cloth finer than a wall's boards; no board edges to wear.
        void Worn(Vector3 at) { Worn(new Vector2(at.x * 0.8f + at.z * 0.6f, at.y)); }

        void Worn(Vector2 at)
        {
            const float fine = 4f;
            edges.Add(default);
            laid.Add(new Vector3(at.x * fine, at.y * fine, 1f));
        }

        void Corner(int a, int b, int c)
        {
            if (Thin(verts[a], verts[b], verts[c])) return;
            tris.Add(a); tris.Add(b); tris.Add(c);
        }

        void Row(int r, int cols, int rows, int across, Swatch s, float sign, float v0, float v1, float[] v, Vector2[] lay)
        {
            var cell = PlaceholderTextures.AtlasRect(s);
            float size = lay != null ? m.MultiplyVector(Vector3.right).magnitude : 1f;
            for (int c = 0; c < across; c++)
            {
                int i = r * cols + c % cols;
                verts.Add(sheetAt[i]);
                if (lay != null) Worn(lay[r * across + c] * size); else Worn(sheetAt[i]);
                var n = sheetN[i] * sign;
                normals.Add(n.sqrMagnitude > 1e-16f ? n / Mathf.Sqrt(n.sqrMagnitude) : Vector3.up);
                uvs.Add(new Vector2(Mathf.Lerp(cell.xMin, cell.xMax, c / (float)(across - 1)), Mathf.Lerp(cell.yMin, cell.yMax, v != null ? v[i] : Mathf.Lerp(v0, v1, r / (float)(rows - 1)))));
            }
        }

        static readonly int[] softFaces = { 0, 4, 5, 1, 1, 5, 6, 2, 2, 6, 7, 3, 3, 7, 4, 0, 4, 7, 6, 5, 0, 1, 2, 3 };
        static readonly int[] softNext = { 1, 3, 4, 0, 2, 5, 1, 3, 6, 2, 0, 7, 5, 7, 0, 4, 6, 1, 5, 7, 2, 6, 4, 3 };
        readonly Vector3[] boxP = new Vector3[8], boxN = new Vector3[6];
        readonly Vector3[] boxAt = new Vector3[48];

        /// <summary>The eight corners of <see cref="Hexa"/> with every edge taken off by bevel, so it catches the light.</summary>
        public void SoftHexa(Vector3[] p, float bevel, Swatch side, Swatch top)
        {
            if (Remap != null) { side = Remap[(int)side]; top = Remap[(int)top]; }
            for (int i = 0; i < 8; i++) boxP[i] = m.MultiplyPoint3x4(p[i]);
            float scale = m.MultiplyVector(Vector3.right).magnitude;
            bevel *= scale;
            for (int k = 0; k < 6; k++)
                boxN[k] = Vector3.Cross(boxP[softFaces[k * 4 + 2]] - boxP[softFaces[k * 4]], boxP[softFaces[k * 4 + 3]] - boxP[softFaces[k * 4 + 1]]).normalized;
            int start = verts.Count;
            for (int k = 0; k < 6; k++)
            {
                var r = PlaceholderTextures.AtlasRect(k == 4 ? top : side);
                for (int q = 0; q < 4; q++)
                {
                    int i = softFaces[k * 4 + q];
                    var at = boxP[i];
                    for (int e = 0; e < 3; e++)
                    {
                        int j = softNext[i * 3 + e];
                        bool on = false;
                        for (int w = 0; w < 4; w++) on |= softFaces[k * 4 + w] == j;
                        if (!on) continue;
                        var edge = boxP[j] - boxP[i];
                        float len = edge.magnitude;
                        if (len > 1e-6f) at += edge * (Mathf.Min(bevel, len * 0.3f) / len);
                    }
                    boxAt[k * 8 + i] = at;
                    verts.Add(at); normals.Add(boxN[k]); Worn(at);
                    uvs.Add(new Vector2(q < 2 ? r.xMin : r.xMax, q == 0 || q == 3 ? Mathf.Lerp(r.yMin, r.yMax, k == 4 ? 0.82f : 0f) : r.yMax));
                }
                int a = start + k * 4;
                Corner(a, a + 1, a + 2); Corner(a, a + 2, a + 3);
            }
            var cell = PlaceholderTextures.AtlasRect(side);
            var uv = new Vector2(cell.center.x, Mathf.Lerp(cell.yMin, cell.yMax, 0.9f));
            // Edges, then corners: each takes the normals of the faces it joins.
            for (int i = 0; i < 8; i++)
                for (int e = 0; e < 3; e++)
                {
                    int j = softNext[i * 3 + e];
                    if (j < i) continue;
                    int f0 = -1, f1 = -1;
                    for (int k = 0; k < 6; k++) if (Has(k, i) && Has(k, j)) { if (f0 < 0) f0 = k; else f1 = k; }
                    int s = verts.Count;
                    Bevel(f0, i, uv); Bevel(f0, j, uv); Bevel(f1, j, uv); Bevel(f1, i, uv);
                    Facing(s, s + 1, s + 2); Facing(s, s + 2, s + 3);
                }
            for (int i = 0; i < 8; i++)
            {
                int s = verts.Count;
                for (int k = 0; k < 6; k++) if (Has(k, i)) Bevel(k, i, uv);
                Facing(s, s + 1, s + 2);
            }
        }

        static bool Has(int face, int corner)
        {
            for (int w = 0; w < 4; w++) if (softFaces[face * 4 + w] == corner) return true;
            return false;
        }

        void Bevel(int face, int corner, Vector2 uv) { Worn(boxAt[face * 8 + corner]); verts.Add(boxAt[face * 8 + corner]); normals.Add(boxN[face]); uvs.Add(uv); }

        // Adds the triangle the way round that its normals look.
        void Facing(int a, int b, int c)
        {
            var n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
            if (Vector3.Dot(n, normals[a] + normals[b] + normals[c]) >= 0f) Corner(a, b, c); else Corner(a, c, b);
        }

        /// <summary>Where a limb bends on its own: the bone below the joint, and where the joint is (in the limb's own space).</summary>
        public struct Bend
        {
            public int Bone;
            public Vector3 At;
            /// <summary>Half the length over which the two bones share the surface.</summary>
            public float Soft;
            /// <summary>Which way the lower bone lies: down for a leg, outward for a wing, back for a tail.</summary>
            public Vector3 Way;
        }

        /// <summary>
        /// One mesh for a whole jointed figure: kit i is moved to its pivot and follows bone i; what lies below a bend
        /// follows the bend's bone, blended over the joint, so a knee stays whole.
        /// </summary>
        public static Mesh Skinned(string name, MeshKit[] kits, Vector3[] pivots, Bend[] bends, Vector3[] bonePivots, bool outlined)
        {
            var all = new MeshKit();
            var weights = new List<BoneWeight>();
            for (int i = 0; i < kits.Length; i++)
            {
                var k = kits[i];
                if (k.verts.Count == 0) continue;
                int start = all.verts.Count;
                for (int q = 0; q < k.verts.Count; q++)
                {
                    var at = k.verts[q];
                    all.verts.Add(at + pivots[i]); all.normals.Add(k.normals[q]); all.uvs.Add(k.uvs[q]); all.edges.Add(k.edges[q]); all.laid.Add(k.laid[q]);
                    var w = new BoneWeight { boneIndex0 = i, weight0 = 1f };
                    if (bends[i].Bone > 0)
                    {
                        float below = Mathf.SmoothStep(0f, 1f, (Vector3.Dot(at - bends[i].At, bends[i].Way) + bends[i].Soft) / (2f * bends[i].Soft));
                        if (below >= 0.5f) { w.boneIndex0 = bends[i].Bone; w.weight0 = below; w.boneIndex1 = i; w.weight1 = 1f - below; }
                        else { w.weight0 = 1f - below; w.boneIndex1 = bends[i].Bone; w.weight1 = below; }
                    }
                    weights.Add(w);
                }
                for (int q = 0; q < k.tris.Count; q++) all.tris.Add(start + k.tris[q]);
            }
            var mesh = new Mesh { name = name };
            if (all.verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(all.verts);
            mesh.SetNormals(all.normals);
            if (outlined) mesh.SetTangents(all.Outward());
            mesh.SetUVs(0, all.uvs);
            mesh.SetUVs(1, all.edges);
            mesh.SetUVs(2, all.laid);
            mesh.SetTriangles(all.tris, 0);
            mesh.boneWeights = weights.ToArray();
            var rest = new Matrix4x4[bonePivots.Length];
            for (int i = 0; i < rest.Length; i++) rest[i] = Matrix4x4.Translate(-bonePivots[i]);
            mesh.bindposes = rest;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
