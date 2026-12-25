using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The close-up version of the shapes (Medium and High graphics): with <see cref="Fine"/> set, the same calls give
    /// timbers whose edges are rounded off and catch the light, walls of single lapped boards, roofs of single shakes,
    /// boards or sheets with the ridge sagging a little, and round things that are round. A box is only given what it is
    /// big enough to show. Low keeps the plain shapes, so a model is written once.
    /// </summary>
    public sealed partial class MeshKit
    {
        /// <summary>Set while a close-up model is built. <see cref="Clear"/> leaves it as it is.</summary>
        public bool Fine;

        /// <summary>How high one wall board shows, how wide one roof board and one shake lie, in units.</summary>
        public const float WallBoard = 0.1f, RoofBoard = 0.115f, Shake = 0.12f, Sheet = 0.36f;

        // Corners of each face of a box in the order Quad takes them: front, right, back, left, top, bottom.
        static readonly int[] boxFaces = { 0, 4, 5, 1, 1, 5, 6, 2, 2, 6, 7, 3, 3, 7, 4, 0, 4, 7, 6, 5, 0, 1, 2, 3 };
        // Its edges: two corners and the two faces that meet there.
        static readonly int[] boxEdges =
        {
            0, 4, 3, 0, 1, 5, 0, 1, 2, 6, 1, 2, 3, 7, 2, 3, 4, 5, 0, 4, 5, 6, 1, 4, 6, 7, 2, 4, 7, 4, 3, 4,
            0, 1, 0, 5, 1, 2, 1, 5, 2, 3, 2, 5, 3, 0, 3, 5,
        };
        // The three faces at each corner.
        static readonly int[] boxCorners = { 0, 3, 5, 0, 1, 5, 1, 2, 5, 2, 3, 5, 0, 3, 4, 0, 1, 4, 1, 2, 4, 2, 3, 4 };

        // Where face f has its corner c: position, normal and the vertex that stands there, in mesh space.
        readonly Vector3[] at = new Vector3[48];
        readonly Vector3[] faceNormal = new Vector3[6];
        readonly int[] atVert = new int[48];
        readonly Vector3[] rim = new Vector3[8];

        Swatch Real(Swatch s) { return Remap != null ? Remap[(int)s] : s; }

        // One vertex in mesh space, painted like the vertex it stands by. The one place here that adds to the vertex lists:
        // a further list per vertex has to be copied from `like` here too.
        int Vert(Vector3 p, Vector3 n, int like)
        {
            verts.Add(p); normals.Add(n); uvs.Add(uvs[like]); edges.Add(edges[like]); laid.Add(laid[like]);
            return verts.Count - 1;
        }

        /// <summary>A quad whose corners have normals of their own, so it shades as part of a curve.</summary>
        public void Curved(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Swatch s, float v0 = 0f, float v1 = 1f)
        {
            int i = verts.Count;
            Quad(a, b, c, d, s, v0, v1);
            if (verts.Count == i) return;
            // A long upright piece is stored with its corners turned one on (see AddQuad), so look where a went.
            var first = m.MultiplyPoint3x4(a);
            int turn = (verts[i] - first).sqrMagnitude <= (verts[i + 3] - first).sqrMagnitude ? 0 : 3;
            SetNormal(i + turn % 4, na); SetNormal(i + (turn + 1) % 4, nb); SetNormal(i + (turn + 2) % 4, nc); SetNormal(i + (turn + 3) % 4, nd);
        }

        void SetNormal(int i, Vector3 n) { normals[i] = m.MultiplyVector(n).normalized; }

        /// <summary>A quad turned so its front looks along facing.</summary>
        void Toward(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Swatch s, float v0 = 0f, float v1 = 1f)
        {
            if (Vector3.Dot(Vector3.Cross(c - a, d - b), facing) >= 0f) Quad(a, b, c, d, s, v0, v1);
            else Quad(d, c, b, a, s, v0, v1);
        }

        // ---------------------------------------------------------------- boxes

        bool FineHexa(Vector3[] p, Swatch side, Swatch top, bool bottom)
        {
            float least = float.MaxValue;
            for (int e = 0; e < 12; e++) least = Mathf.Min(least, (p[boxEdges[e * 4]] - p[boxEdges[e * 4 + 1]]).magnitude);
            if (side == top && IsRoofing(Real(side)) && RoofSlab(p, side, least)) return true;
            if (least < 0.032f) return false;
            float b = Mathf.Min(0.02f, least * 0.25f);
            var middle = Vector3.zero;
            for (int i = 0; i < 8; i++) middle += p[i] / 8f;
            int faces = bottom ? 6 : 5;
            for (int f = 0; f < faces; f++)
            {
                for (int k = 0; k < 4; k++)
                {
                    int c = boxFaces[f * 4 + k], before = boxFaces[f * 4 + (k + 3) % 4], after = boxFaces[f * 4 + (k + 1) % 4];
                    var q = p[c];
                    // Without a floor the foot of a wall runs down to the ground unrounded.
                    if (bottom || f == 4 || (c < 4) == (before < 4) || c >= 4) q += (p[before] - p[c]).normalized * b;
                    if (bottom || f == 4 || (c < 4) == (after < 4) || c >= 4) q += (p[after] - p[c]).normalized * b;
                    rim[k] = q;
                }
                int start = verts.Count;
                if (f == 4) Quad(rim[0], rim[1], rim[2], rim[3], top, 0.82f, 1f);
                else if (f == 5) Quad(rim[0], rim[1], rim[2], rim[3], side, 0f, 0.1f);
                else Quad(rim[0], rim[1], rim[2], rim[3], side);
                if (verts.Count == start) return true; // flat: nothing to round
                faceNormal[f] = normals[start];
                for (int k = 0; k < 4; k++)
                {
                    int slot = f * 8 + boxFaces[f * 4 + k];
                    at[slot] = m.MultiplyPoint3x4(rim[k]);
                    for (int j = 0; j < 4; j++) if ((verts[start + j] - at[slot]).sqrMagnitude < 1e-9f) atVert[slot] = start + j;
                }
                if (f < 4 && least > 0.055f) Siding(rim[0], rim[1], rim[2], rim[3], side);
            }
            var heart = m.MultiplyPoint3x4(middle);
            for (int e = 0; e < (bottom ? 12 : 8); e++)
            {
                int c0 = boxEdges[e * 4], c1 = boxEdges[e * 4 + 1], f0 = boxEdges[e * 4 + 2], f1 = boxEdges[e * 4 + 3];
                int a = f0 * 8 + c0, d = f0 * 8 + c1, a2 = f1 * 8 + c0, d2 = f1 * 8 + c1;
                int i = Vert(at[a], faceNormal[f0], atVert[a]);
                Vert(at[d], faceNormal[f0], atVert[d]); Vert(at[d2], faceNormal[f1], atVert[d]); Vert(at[a2], faceNormal[f1], atVert[a]);
                bool out_ = Vector3.Dot(Vector3.Cross(at[d2] - at[a], at[a2] - at[d]), (at[a] + at[d2]) * 0.5f - heart) >= 0f;
                Wind(i, i + 1, i + 2, out_); Wind(i, i + 2, i + 3, out_);
            }
            for (int c = bottom ? 0 : 4; c < 8; c++)
            {
                int f0 = boxCorners[c * 3], f1 = boxCorners[c * 3 + 1], f2 = boxCorners[c * 3 + 2];
                var a = at[f0 * 8 + c]; var d = at[f1 * 8 + c]; var g = at[f2 * 8 + c];
                int i = Vert(a, faceNormal[f0], atVert[f0 * 8 + c]);
                Vert(d, faceNormal[f1], atVert[f0 * 8 + c]); Vert(g, faceNormal[f2], atVert[f0 * 8 + c]);
                Wind(i, i + 1, i + 2, Vector3.Dot(Vector3.Cross(d - a, g - a), a - heart) >= 0f);
            }
            return true;
        }

        void Wind(int a, int b, int c, bool asGiven) { tris.Add(a); tris.Add(asGiven ? b : c); tris.Add(asGiven ? c : b); }

        // A wall of lapped boards over the face a (foot left), b (top left), c (top right), d (foot right): each board leans
        // out over the one below it, is made of two lengths, and has a tone of its own.
        void Siding(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Swatch s)
        {
            var real = Real(s);
            if (Swatches.Pattern(real) != SwatchPattern.Boards) return;
            float wide = Mathf.Min((d - a).magnitude, (c - b).magnitude), high = (b - a).magnitude;
            if (wide < 0.4f || high < 0.4f) return;
            var n = Vector3.Cross(c - a, d - b).normalized;
            if (Mathf.Abs(n.y) > 0.15f) return;
            int rows = Mathf.Max(1, Mathf.RoundToInt(high / WallBoard)), seed = Mathf.RoundToInt((a.x * 3f + a.z * 5f + a.y) * 20f);
            for (int r = 0; r < rows; r++)
            {
                float v0 = r / (float)rows, v1 = (r + 1f) / rows, cut = 0.2f + 0.6f * Noise.Hash(r, seed, 91);
                for (int h = 0; h < 2; h++) Lap(a, b, c, d, n, h == 0 ? 0f : cut + 0.003f, h == 0 ? cut - 0.003f : 1f, v0, v1, s, seed + r * 2 + h);
            }
        }

        // One length of a lapped board: its face, and the shaded underside of its lower edge.
        void Lap(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float u0, float u1, float v0, float v1, Swatch s, int seed)
        {
            float foot = 0.013f + 0.008f * Noise.Hash(seed, 3, 92), head = 0.003f;
            var l0 = Vector3.Lerp(Vector3.Lerp(a, d, u0), Vector3.Lerp(b, c, u0), v0); var r0 = Vector3.Lerp(Vector3.Lerp(a, d, u1), Vector3.Lerp(b, c, u1), v0);
            var l1 = Vector3.Lerp(Vector3.Lerp(a, d, u0), Vector3.Lerp(b, c, u0), v1); var r1 = Vector3.Lerp(Vector3.Lerp(a, d, u1), Vector3.Lerp(b, c, u1), v1);
            int i = verts.Count;
            Quad(l0 + n * foot, l1 + n * head, r1 + n * head, r0 + n * foot, s);
            OneBoard(i, s, seed);
            i = verts.Count;
            Toward(l0, l0 + n * foot, r0 + n * foot, r0, l0 - l1, s);
            OneBoard(i, s, seed);
        }

        // Takes a face's grain from the middle of one painted board, so the painted laps do not fight the modelled ones.
        void OneBoard(int i, Swatch s, int seed)
        {
            if (verts.Count < i + 4) return;
            const float lap = 0.085f / SurfacePaint.Tall;
            var r = PlaceholderTextures.AtlasRect(Real(s));
            float k = 4 + Mathf.FloorToInt(Noise.Hash(seed, 7, 93) * 12f), lo = r.yMin + r.height * (k + 0.34f) * lap, hi = r.yMin + r.height * (k + 0.92f) * lap;
            for (int j = 0; j < 4; j++) uvs[i + j] = new Vector2(uvs[i + j].x, j == 0 || j == 3 ? lo : hi);
        }

        /// <summary>The boarded end of a roof: lapped boards cut to the slope.</summary>
        void GableBoards(Vector3 left, Vector3 tip, Vector3 right, Swatch s)
        {
            if (Swatches.Pattern(Real(s)) != SwatchPattern.Boards) return;
            var n = Vector3.Cross(tip - left, right - left).normalized;
            float high = Vector3.Cross(tip - left, (right - left).normalized).magnitude;
            int rows = Mathf.Max(1, Mathf.RoundToInt(high / WallBoard));
            for (int r = 0; r < rows; r++)
            {
                float v0 = r / (float)rows, v1 = (r + 0.96f) / rows;
                var l0 = Vector3.Lerp(left, tip, v0); var r0 = Vector3.Lerp(right, tip, v0);
                var l1 = Vector3.Lerp(left, tip, v1); var r1 = Vector3.Lerp(right, tip, v1);
                int i = verts.Count;
                Quad(l0 + n * 0.018f, l1 + n * 0.004f, r1 + n * 0.004f, r0 + n * 0.018f, s);
                OneBoard(i, s, r * 5 + 3);
                i = verts.Count;
                Toward(l0, l0 + n * 0.018f, r0 + n * 0.018f, r0, l0 - l1, s);
                OneBoard(i, s, r * 5 + 3);
            }
        }

        // ---------------------------------------------------------------- roofs

        static bool IsRoofing(Swatch s)
        {
            var p = Swatches.Pattern(s);
            return p == SwatchPattern.RoofBoards || p == SwatchPattern.Shingles || p == SwatchPattern.WaveIron;
        }

        // A flat roof board given as a box (a porch, a shed): the same box, plain, with roofing laid on its top.
        bool RoofSlab(Vector3[] p, Swatch s, float least)
        {
            if (least > 0.12f) return false;
            // The top's highest edge is the head of the slope.
            int best = 0;
            float high = float.MinValue;
            for (int e = 0; e < 4; e++)
            {
                float y = p[4 + e].y + p[4 + (e + 1) % 4].y + (e == 2 ? 1e-4f : 0f);
                if (y > high) { high = y; best = e; }
            }
            var h0 = p[4 + best]; var h1 = p[4 + (best + 1) % 4]; var e1 = p[4 + (best + 2) % 4]; var e0 = p[4 + (best + 3) % 4];
            if ((h1 - h0).magnitude < 0.25f || (e0 - h0).magnitude < 0.12f) return false;
            PlainHexa(p, Swatch.TimberDark, Swatch.TimberDark, true);
            RoofFace(h0, h1, e0, e1, s, 0.008f, Mathf.RoundToInt(h0.x * 70f + e0.z * 90f));
            return true;
        }

        /// <summary>
        /// Roofing laid over one slope, from the ridge h0-h1 down to the eave e0-e1: shakes in rows, boards in two
        /// courses, or lapped sheets of wave iron. The middle of the ridge hangs down by sag.
        /// </summary>
        public void RoofFace(Vector3 h0, Vector3 h1, Vector3 e0, Vector3 e1, Swatch s, float sag, int seed)
        {
            var n = Vector3.Cross(h1 - h0, e0 - h0);
            if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(e1 - e0, e0 - h0);
            n.Normalize();
            if (n.y < 0f) n = -n;
            float len = Mathf.Max((h1 - h0).magnitude, (e1 - e0).magnitude), slope = ((e0 + e1) * 0.5f - (h0 + h1) * 0.5f).magnitude;
            if (slope < 0.02f) return;
            Vector3 P(float u, float t, float lift)
            {
                return Vector3.LerpUnclamped(Vector3.Lerp(h0, h1, u), Vector3.Lerp(e0, e1, u), t) + n * lift + Vector3.down * (sag * 4f * u * (1f - u) * (1f - 0.45f * t));
            }
            switch (Swatches.Pattern(Real(s)))
            {
                case SwatchPattern.Shingles:
                {
                    int rows = Mathf.Max(1, Mathf.RoundToInt(slope / (Shake * 1.05f)));
                    for (int r = 0; r < rows; r++)
                    {
                        float t0 = Mathf.Max(0f, (r - 0.25f) / rows), t1 = (r + 1f) / rows;
                        float across = Mathf.Lerp((h1 - h0).magnitude, (e1 - e0).magnitude, (r + 0.5f) / rows);
                        int count = Mathf.Max(1, Mathf.RoundToInt(across / Shake));
                        for (int i = 0; i < count; i++)
                        {
                            float own = Noise.Hash(i, r, seed + 11), j0 = i == 0 ? 0f : (Noise.Hash(i, r, seed) - 0.5f) * 0.4f, j1 = i == count - 1 ? 0f : (Noise.Hash(i + 1, r, seed) - 0.5f) * 0.4f;
                            float u0 = (i + j0) / count + 0.002f, u1 = (i + 1 + j1) / count - 0.002f, low = t1 + (0.02f * own - 0.004f) / slope;
                            float lift = 0.016f + 0.012f * own;
                            int at0 = verts.Count;
                            Toward(P(u0, low, lift), P(u0, t0, 0.004f), P(u1, t0, 0.004f), P(u1, low, lift + 0.004f * (own - 0.5f)), n, s);
                            OneShake(at0, s, seed + i * 3 + r * 17);
                            at0 = verts.Count;
                            Toward(P(u0, low, -0.002f), P(u0, low, lift), P(u1, low, lift + 0.004f * (own - 0.5f)), P(u1, low, -0.002f), P(0.5f, 1f, 0f) - P(0.5f, 0f, 0f), s);
                            OneShake(at0, s, seed + i * 3 + r * 17);
                        }
                    }
                    break;
                }
                case SwatchPattern.WaveIron:
                {
                    int cols = Mathf.Max(1, Mathf.RoundToInt(len / Sheet));
                    const int ribs = 4;
                    var along = (e1 - e0).normalized;
                    for (int i = 0; i < cols; i++)
                    {
                        float cut = slope > 0.6f ? 0.42f + 0.22f * Noise.Hash(i, 1, seed) : 0f;
                        for (int c = cut > 0f ? 0 : 1; c < 2; c++)
                        {
                            // The lower sheet first; the upper one laps over its head.
                            float t0 = c == 0 ? 0f : cut, t1 = c == 0 ? cut + 0.06f : 1f + 0.03f * Noise.Hash(i, 2, seed) / slope;
                            float own = Noise.Hash(i, c, seed + 5), lift = (c == 0 ? 0.022f : 0.009f) + 0.007f * ((i + c) % 2), askew = (own - 0.5f) * 0.012f;
                            float u0 = Mathf.Max(0f, (i - 0.05f) / cols), u1 = Mathf.Min(1f, (i + 1.05f) / cols);
                            for (int k = 0; k < ribs * 2; k++)
                            {
                                float a0 = Mathf.Lerp(u0, u1, k / (ribs * 2f)), a1 = Mathf.Lerp(u0, u1, (k + 1f) / (ribs * 2f)), tilt = k % 2 == 0 ? 0.55f : -0.55f;
                                var n0 = n + along * tilt; var n1 = n - along * tilt;
                                var q0 = P(a0, t1, lift + askew); var q1 = P(a0, t0, lift); var q2 = P(a1, t0, lift); var q3 = P(a1, t1, lift - askew);
                                if (Vector3.Dot(Vector3.Cross(q2 - q0, q3 - q1), n) >= 0f) Curved(q0, q1, q2, q3, n0, n0, n1, n1, s);
                                else Curved(q3, q2, q1, q0, n1, n1, n0, n0, s);
                                OneSheet(verts.Count - 4, s, seed + i * 5 + c, k / (ribs * 2f), (k + 1f) / (ribs * 2f), c == 0 ? 0.55f : 0.05f, c == 0 ? 0.95f : 0.5f);
                            }
                            Toward(P(u0, t1, lift - 0.02f), P(u0, t1, lift), P(u1, t1, lift), P(u1, t1, lift - 0.02f), P(0.5f, 1f, 0f) - P(0.5f, 0f, 0f), s, 0f, 0.1f);
                        }
                    }
                    break;
                }
                default:
                {
                    int count = Mathf.Max(1, Mathf.RoundToInt(len / RoofBoard));
                    for (int i = 0; i < count; i++)
                    {
                        float j0 = i == 0 ? 0f : (Noise.Hash(i, 0, seed) - 0.5f) * 0.36f, j1 = i == count - 1 ? 0f : (Noise.Hash(i + 1, 0, seed) - 0.5f) * 0.36f;
                        float gap = 0.005f / len, u0 = (i + j0) / count + gap, u1 = (i + 1 + j1) / count - gap;
                        float cut = slope > 0.7f ? 0.4f + 0.25f * Noise.Hash(i, 2, seed) : 0f;
                        for (int c = cut > 0f ? 0 : 1; c < 2; c++)
                        {
                            float own = Noise.Hash(i, c, seed + 5), t0 = c == 0 ? 0f : cut, t1 = c == 0 ? cut + 0.03f : 1f + (0.035f * own - 0.01f) / slope;
                            float l0 = c == 0 ? 0.024f : 0.01f, l1 = l0 + 0.012f * own;
                            Slat(P(u0, t1, l1), P(u0, t0, l0), P(u1, t0, l0), P(u1, t1, l1 + 0.008f * (own - 0.5f)), n, 0.026f, s, seed + i * 3 + c);
                        }
                    }
                    break;
                }
            }
        }

        // One board lying on a slope: its top, its lower end and both edges.
        void Slat(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float thick, Swatch s, int seed)
        {
            int i = verts.Count;
            Toward(a, b, c, d, n, s);
            OneRoofBoard(i, s, seed);
            var dn = n * -thick;
            i = verts.Count;
            Toward(a + dn, a, d, d + dn, a - b, s); OneRoofBoard(i, s, seed);
            i = verts.Count;
            Toward(a + dn, a, b, b + dn, a - d, s); OneRoofBoard(i, s, seed);
            i = verts.Count;
            Toward(d + dn, d, c, c + dn, d - a, s); OneRoofBoard(i, s, seed);
        }

        void OneRoofBoard(int i, Swatch s, int seed)
        {
            if (verts.Count < i + 4 || Swatches.Pattern(Real(s)) != SwatchPattern.RoofBoards) return;
            const float wide = 0.08f / SurfacePaint.Wide;
            float k = 1 + Mathf.FloorToInt(Noise.Hash(seed, 9, 94) * 22f);
            Across(i, Real(s), (k + 0.25f) * wide, (k + 0.85f) * wide);
        }

        void OneShake(int i, Swatch s, int seed)
        {
            if (verts.Count < i + 4) return;
            const float high = 0.11f, wide = 0.1f;
            var real = Real(s);
            int row = 2 + Mathf.FloorToInt(Noise.Hash(seed, 5, 95) * 9f), n = 2 + Mathf.FloorToInt(Noise.Hash(seed, 6, 95) * 15f);
            float shift = (row & 1) * 0.06f + Noise.Hash(row, 3, (int)real) * 0.05f;
            Across(i, real, ((n + 0.16f) * wide - shift) / SurfacePaint.Wide, ((n + 0.9f) * wide - shift) / SurfacePaint.Wide);
            var r = PlaceholderTextures.AtlasRect(real);
            for (int j = 0; j < 4; j++) uvs[i + j] = new Vector2(uvs[i + j].x, r.yMin + r.height * (row + (j == 0 || j == 3 ? 0.46f : 0.94f)) * high / SurfacePaint.Tall);
        }

        // The part of one painted sheet under one rib.
        void OneSheet(int i, Swatch s, int seed, float k0, float k1, float v0, float v1)
        {
            if (i < 0) return;
            var real = Real(s);
            float col = Mathf.FloorToInt(Noise.Hash(seed, 8, 96) * 5f) * Sheet, lo = (col + 0.02f) / SurfacePaint.Wide, hi = (col + Sheet - 0.02f) / SurfacePaint.Wide;
            Across(i, real, Mathf.Lerp(lo, hi, k0), Mathf.Lerp(lo, hi, k1));
            var r = PlaceholderTextures.AtlasRect(real);
            for (int j = 0; j < 4; j++) uvs[i + j] = new Vector2(uvs[i + j].x, r.yMin + r.height * (j == 0 || j == 3 ? v0 : v1));
        }

        void Across(int i, Swatch real, float u0, float u1)
        {
            var r = PlaceholderTextures.AtlasRect(real);
            for (int j = 0; j < 4; j++) uvs[i + j] = new Vector2(r.xMin + r.width * Mathf.Clamp01(j < 2 ? u0 : u1), uvs[i + j].y);
        }

        /// <summary>How far the middle of a ridge this long hangs down.</summary>
        public static float Sag(float length) { return Mathf.Min(0.045f, 0.02f * length); }

        bool FineGable(float X, float Z, float drop, float rise, float hw, float hd, Swatch roof, Swatch gable)
        {
            if (!IsRoofing(Real(roof))) return false;
            float sag = X > 0.35f ? Sag(2f * X) : 0f, over = X - hw;
            int seed = Mathf.RoundToInt(X * 130f + Z * 70f);
            const float thick = 0.05f;
            for (int side = -1; side <= 1; side += 2)
            {
                var h0 = new Vector3(-X, rise, 0); var h1 = new Vector3(X, rise, 0);
                var e0 = new Vector3(-X, -drop, side * Z); var e1 = new Vector3(X, -drop, side * Z);
                RoofFace(h0, h1, e0, e1, roof, sag, seed + side);
                // The boarding under it, in lengths that follow the sag, and its edges.
                const int lengths = 4;
                var up = Vector3.Cross(h1 - h0, e0 - h0); if (up.y < 0f) up = -up;
                for (int i = 0; i < lengths; i++)
                {
                    float u0 = i / (float)lengths, u1 = (i + 1f) / lengths, s0 = sag * 4f * u0 * (1f - u0), s1 = sag * 4f * u1 * (1f - u1);
                    var a = Vector3.Lerp(e0, e1, u0) + Vector3.down * s0 * 0.55f; var b = Vector3.Lerp(h0, h1, u0) + Vector3.down * s0;
                    var c = Vector3.Lerp(h0, h1, u1) + Vector3.down * s1; var d = Vector3.Lerp(e0, e1, u1) + Vector3.down * s1 * 0.55f;
                    var dn = Vector3.down * thick;
                    Toward(a, b, c, d, up, Swatch.TimberDark);
                    Toward(a + dn, b + dn, c + dn, d + dn, -up, Swatch.TimberDark);
                    Toward(a + dn, a, d, d + dn, new Vector3(0, 0, side), Swatch.TimberDark);
                }
                for (int e = -1; e <= 1; e += 2)
                {
                    var a = e < 0 ? e0 : e1; var b = e < 0 ? h0 : h1;
                    Toward(a + Vector3.down * thick, a, b, b + Vector3.down * thick, new Vector3(e, 0, 0), Swatch.TimberDark);
                }
            }
            var l = new Vector3(-hw, 0, hd); var t = new Vector3(-hw, rise, 0); var r = new Vector3(-hw, 0, -hd);
            Tri(l, t, r, gable); GableBoards(l, t, r, gable);
            l = new Vector3(hw, 0, -hd); t = new Vector3(hw, rise, 0); r = new Vector3(hw, 0, hd);
            Tri(l, t, r, gable); GableBoards(l, t, r, gable);
            return true;
        }

        // ---------------------------------------------------------------- round things

        bool FineCylinder(Vector3 foot, float rBottom, float rTop, float height, int sides, Swatch side, Swatch cap, bool capTop, float yaw)
        {
            var pattern = Swatches.Pattern(Real(side));
            float r = Mathf.Max(rBottom, rTop), step = Mathf.PI * 2f / sides, start = yaw * Mathf.Deg2Rad;
            if (IsRoofing(Real(side)) && rBottom > 0.2f && height > 0.1f)
            {
                // A pointed roof on its corners: each side is a slope of roofing with a bead over the hip.
                for (int i = 0; i < sides; i++)
                {
                    var d0 = new Vector3(Mathf.Cos(start + i * step), 0, Mathf.Sin(start + i * step)); var d1 = new Vector3(Mathf.Cos(start + (i + 1) * step), 0, Mathf.Sin(start + (i + 1) * step));
                    var top = foot + Vector3.up * height;
                    Quad(foot + d0 * rBottom, top + d0 * rTop, top + d1 * rTop, foot + d1 * rBottom, Swatch.TimberDark);
                    RoofFace(top + d0 * rTop, top + d1 * rTop, foot + d0 * rBottom, foot + d1 * rBottom, side, 0f, i * 7 + sides);
                    if (capTop && rTop > 0f) Tri(top + d0 * rTop, top, top + d1 * rTop, cap, 0.85f, 1f);
                    Beam(foot + d0 * (rBottom + 0.012f), top + d0 * (rTop + 0.012f), 0.034f, Swatch.TimberDark);
                }
                return true;
            }
            // Four sides are meant square, and a wide deck or roof made of boards keeps its corners.
            if (sides <= 4 || height <= 0f || (r > 0.3f && (pattern == SwatchPattern.Boards || IsRoofing(Real(side))))) return false;
            int n = r > 0.3f ? 28 : r > 0.1f ? 18 : r > 0.045f ? 12 : 8;
            n = Mathf.Max(n, sides);
            step = Mathf.PI * 2f / n;
            var head = foot + Vector3.up * height;
            float lean = (rBottom - rTop) / height;
            // Masonry runs round unbroken, to and fro over the cell; staves and bark stay one to a side.
            bool runs = pattern == SwatchPattern.Masonry || pattern == SwatchPattern.Bricks || pattern == SwatchPattern.Plaster;
            var rect = PlaceholderTextures.AtlasRect(Real(side));
            for (int i = 0; i < n; i++)
            {
                float a0 = start + i * step, a1 = a0 + step;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                var n0 = d0 + Vector3.up * lean; var n1 = d1 + Vector3.up * lean;
                int at0 = verts.Count;
                Curved(foot + d0 * rBottom, head + d0 * rTop, head + d1 * rTop, foot + d1 * rBottom, n0, n0, n1, n1, side);
                if (runs && verts.Count == at0 + 4)
                {
                    float w = step * r / SurfacePaint.Wide;
                    float u0 = Mathf.PingPong(i * w, 1f), u1 = Mathf.PingPong((i + 1) * w, 1f), v1 = Mathf.Min(1f, height / SurfacePaint.Tall);
                    uvs[at0] = new Vector2(rect.xMin + rect.width * u0, rect.yMin); uvs[at0 + 1] = new Vector2(rect.xMin + rect.width * u0, rect.yMin + rect.height * v1);
                    uvs[at0 + 2] = new Vector2(rect.xMin + rect.width * u1, rect.yMin + rect.height * v1); uvs[at0 + 3] = new Vector2(rect.xMin + rect.width * u1, rect.yMin);
                }
                if (capTop && rTop > 0f) Tri(head + d0 * rTop, head, head + d1 * rTop, cap, 0.85f, 1f);
            }
            return true;
        }

        bool FineBlob(Vector3 centre, Vector3 radii, int sides, int rings, Swatch s, float jitter, int seed)
        {
            float big = Mathf.Max(radii.x, Mathf.Max(radii.y, radii.z));
            int n = big > 0.25f ? 20 : big > 0.08f ? 14 : 8, k = big > 0.25f ? 10 : big > 0.08f ? 7 : 4;
            Vector3 At(float i, float r)
            {
                float a = Mathf.PI * 2f * i / n, p = Mathf.PI * r / k - Mathf.PI * 0.5f, swell = 1f;
                // The same lumps as the plain shape, run smoothly from one to the next and dying away at the poles.
                if (jitter > 0f) swell += (Lump((i / n) * sides, (r / k) * rings, sides, seed) - 0.5f) * 2f * jitter * Mathf.Clamp01(Mathf.Cos(p) * 2f);
                return centre + new Vector3(Mathf.Cos(a) * Mathf.Cos(p) * radii.x, Mathf.Sin(p) * radii.y, Mathf.Sin(a) * Mathf.Cos(p) * radii.z) * swell;
            }
            Vector3 Out(float i, float r)
            {
                float c = Mathf.Clamp(r, 0.06f, k - 0.06f);
                // Made bigger first: near the poles of a small blob the product is so short that normalized gives nothing, and it drew black.
                var d = Vector3.Cross((At(i, c + 0.05f) - At(i, c - 0.05f)) * (100f / big), (At(i + 0.05f, c) - At(i - 0.05f, c)) * (100f / big));
                return Vector3.Dot(d, At(i, c) - centre) < 0f ? -d.normalized : d.normalized;
            }
            for (int r = 0; r < k; r++)
                for (int i = 0; i < n; i++)
                    Curved(At(i, r), At(i, r + 1), At(i + 1, r + 1), At(i + 1, r), Out(i, r), Out(i, r + 1), Out(i + 1, r + 1), Out(i + 1, r), s, (float)r / k, (r + 1f) / k);
            return true;
        }

        static float Lump(float x, float y, int around, int seed)
        {
            int i = Mathf.FloorToInt(x), r = Mathf.FloorToInt(y);
            float tx = Mathf.SmoothStep(0f, 1f, x - i), ty = Mathf.SmoothStep(0f, 1f, y - r);
            int a = ((i % around) + around) % around, b = (a + 1) % around;
            return Mathf.Lerp(Mathf.Lerp(Noise.Hash(a, r, seed), Noise.Hash(b, r, seed), tx), Mathf.Lerp(Noise.Hash(a, r + 1, seed), Noise.Hash(b, r + 1, seed), tx), ty);
        }

        // ---------------------------------------------------------------- a people's proportions

        // Moves the vertices and turns their normals with them, so what was round stays round.
        void FineWarp(System.Func<Vector3, Vector3> f)
        {
            const float e = 0.004f;
            for (int i = 0; i < verts.Count; i++)
            {
                var p = verts[i]; var n = normals[i];
                var t1 = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var t2 = Vector3.Cross(n, t1);
                var to = Vector3.Cross(f(p + t1 * e) - f(p - t1 * e), f(p + t2 * e) - f(p - t2 * e));
                if (to.sqrMagnitude > 1e-14f) { to.Normalize(); normals[i] = Vector3.Dot(to, n) < 0f ? -to : to; }
                verts[i] = f(p);
            }
        }
    }
}
