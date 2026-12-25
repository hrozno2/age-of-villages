using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Builds faceted low-poly meshes out of boxes, tapers, roofs, cylinders and blobs. Every face is flat-shaded and
    /// UV-mapped across one <see cref="Swatch"/> cell of the shared atlas, bottom to top, so parts get the cell's
    /// gradient and grain. Shapes are placed through a transform stack.
    /// </summary>
    public sealed partial class MeshKit
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        // Where a corner lies on its face, from the middle (x, y), and half the face's size (z, w), in units: the model shader
        // wears a board's edges by it. Zero on triangles and on faces too small to show it.
        readonly List<Vector4> edges = new List<Vector4>();
        // Where the face lies on its surface layer (x along the grain, y across it, in units) and 1, or 2 on a single modelled shake: see SurfaceLayers. Faces
        // in one plane go on into each other; the grain follows a board's longest side.
        readonly List<Vector3> laid = new List<Vector3>();
        readonly List<int> tris = new List<int>();
        readonly Stack<Matrix4x4> stack = new Stack<Matrix4x4>();
        readonly Vector3[] corners = new Vector3[8];
        Matrix4x4 m = Matrix4x4.identity;

        public int VertexCount { get { return verts.Count; } }

        /// <summary>
        /// Races round: when set, every face asked for swatch s is painted Remap[(int)s] instead (a people's materials on
        /// a shared building shape). Indexed by swatch, <see cref="Swatches.Count"/> long. Cleared by <see cref="Clear"/>.
        /// </summary>
        public Swatch[] Remap;

        /// <summary>Rock round: when set, a loose rock asked for at a map point (x, z) this says no to is left out, so
        /// scattered stones lie in drifts (<see cref="RockScape.Stony"/>).</summary>
        public System.Func<float, float, bool> StonesAt;

        /// <summary>Rock round: when set, rocks standing on the open map (not parts of a model) are only noted here; the
        /// rock's own maker (<see cref="RockScape"/>) chooses and draws them.</summary>
        public List<LooseRock> Rocks;

        /// <summary>True when a rock is dealt with here: noted for the rock scape, or left out. Otherwise the caller draws it.</summary>
        public bool TakeRock(RockKind kind, Vector3 at, float scale, int seed)
        {
            if (stack.Count != 0) return false;
            if (StonesAt != null && kind <= RockKind.Boulder && !StonesAt(at.x, at.z)) return true;
            if (Rocks == null) return false;
            Rocks.Add(new LooseRock { Kind = kind, At = at, Scale = scale, Seed = seed });
            return true;
        }

        public MeshKit Clear()
        {
            verts.Clear(); normals.Clear(); uvs.Clear(); edges.Clear(); laid.Clear(); tris.Clear(); stack.Clear(); colors.Clear();
            m = Matrix4x4.identity;
            Remap = null;
            return this;
        }

        /// <summary>
        /// Races round: moves every vertex built so far through f (a people's proportions) and re-derives the flat
        /// normals. Done once while a model is built, never per frame.
        /// </summary>
        public void Warp(System.Func<Vector3, Vector3> f)
        {
            if (Fine) { FineWarp(f); return; }
            for (int i = 0; i < verts.Count; i++) verts[i] = f(verts[i]);
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                var n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                if (n.sqrMagnitude < 1e-12f) continue;
                n.Normalize();
                normals[a] = n; normals[b] = n; normals[c] = n;
            }
        }

        /// <summary>Moves every face painted in a row's first swatch to that row's swatch number to.</summary>
        public void Repaint(Swatch[][] rows, int to)
        {
            for (int i = 0; i < uvs.Count; i++)
            {
                int column = (int)(uvs[i].x * PlaceholderTextures.AtlasColumns), row = (int)(uvs[i].y * PlaceholderTextures.AtlasRows);
                var from = (Swatch)(row * PlaceholderTextures.AtlasColumns + column);
                foreach (var tones in rows)
                    if (tones[0] == from) { uvs[i] += PlaceholderTextures.AtlasRect(tones[to]).min - PlaceholderTextures.AtlasRect(from).min; break; }
            }
        }

        /// <summary>The height of the highest face built so far over the point (x, z), or 0 where there is none.</summary>
        public float HeightAt(float x, float z)
        {
            float best = float.NegativeInfinity;
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                var a = verts[tris[t]]; var b = verts[tris[t + 1]]; var c = verts[tris[t + 2]];
                if ((x < a.x && x < b.x && x < c.x) || (x > a.x && x > b.x && x > c.x)) continue;
                if ((z < a.z && z < b.z && z < c.z) || (z > a.z && z > b.z && z > c.z)) continue;
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-9f) continue;
                float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
                float v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                float w = 1f - u - v;
                if (u < 0f || v < 0f || w < 0f) continue;
                float y = u * a.y + v * b.y + w * c.y;
                if (y > best) best = y;
            }
            return float.IsNegativeInfinity(best) ? 0f : best;
        }

        /// <summary>How far the model built so far reaches: its highest point and its widest along x, either side.</summary>
        public void Extent(out float top, out float maxAbsX)
        {
            top = 0f; maxAbsX = 0f;
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                if (v.y > top) top = v.y;
                float ax = v.x < 0f ? -v.x : v.x;
                if (ax > maxAbsX) maxAbsX = ax;
            }
        }

        public void Push(Matrix4x4 local) { stack.Push(m); m = m * local; }

        public void Push(Vector3 position, float yaw = 0f, float scale = 1f)
        {
            Push(Matrix4x4.TRS(position, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale));
        }

        public void Pop() { m = stack.Count > 0 ? stack.Pop() : Matrix4x4.identity; }

        /// <summary>A quad given bottom-left, top-left, top-right, bottom-right as seen from its front.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Swatch s, float v0 = 0f, float v1 = 1f, bool twoSided = false)
        {
            a = m.MultiplyPoint3x4(a); b = m.MultiplyPoint3x4(b); c = m.MultiplyPoint3x4(c); d = m.MultiplyPoint3x4(d);
            AddQuad(a, b, c, d, s, v0, v1);
            if (twoSided) AddQuad(d, c, b, a, s, v0, v1);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Swatch s, float v0 = 0f, float v1 = 1f)
        {
            a = m.MultiplyPoint3x4(a); b = m.MultiplyPoint3x4(b); c = m.MultiplyPoint3x4(c);
            if (Remap != null) s = Remap[(int)s];
            var n = Vector3.Cross(b - a, c - a).normalized;
            var r = SurfacePaint.Fit(PlaceholderTextures.AtlasRect(s), s, a, (c - a).magnitude, ((a + c) * 0.5f - b).magnitude, ref v0, ref v1);
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            edges.Add(default); edges.Add(default); edges.Add(default);
            var level = Vector3.Cross(n, Vector3.up);
            level = level.sqrMagnitude < 1e-4f ? Vector3.right : level.normalized;
            Lay(s, level, Vector3.Cross(level, n), 1f, 1f, a, stackalloc[] { a, b, c });
            if (s == Swatch.Dirt)
            {
                bool path = v0 >= 0.5f;
                uvs.Add(SurfacePaint.OnGround(r, a, path)); uvs.Add(SurfacePaint.OnGround(r, b, path)); uvs.Add(SurfacePaint.OnGround(r, c, path));
            }
            else
            {
                uvs.Add(new Vector2(r.xMin, Mathf.Lerp(r.yMin, r.yMax, v0)));
                uvs.Add(new Vector2(r.center.x, Mathf.Lerp(r.yMin, r.yMax, v1)));
                uvs.Add(new Vector2(r.xMax, Mathf.Lerp(r.yMin, r.yMax, v0)));
            }
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }

        // A triangle too thin to see (a cone's tip, a blob's pole) costs an index and draws nothing: left out.
        static bool Thin(Vector3 a, Vector3 b, Vector3 c) { return Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-12f; }

        /// <summary>
        /// Rounds off the light: faces that meet at less than crease degrees share their normals, so turned and grown
        /// things show no facets while a carpenter's edges stay sharp. lift turns every normal that far toward the sky
        /// (grass, which would glitter otherwise). Works on all that is in the kit: do it per model, before adding it.
        /// </summary>
        public void Smooth(float crease, float lift = 0f)
        {
            float near = Mathf.Cos(crease * Mathf.Deg2Rad);
            var last = new Dictionary<Vector3Int, int>(verts.Count);
            var before = new int[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                var key = Vector3Int.RoundToInt(verts[i] * 2000f);
                before[i] = last.TryGetValue(key, out int j) ? j : -1;
                last[key] = i;
            }
            var made = new Vector3[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                var sum = Vector3.zero;
                for (int j = last[Vector3Int.RoundToInt(verts[i] * 2000f)]; j >= 0; j = before[j])
                    if (Vector3.Dot(normals[i], normals[j]) >= near) sum += normals[j];
                made[i] = Vector3.Lerp(sum.normalized, Vector3.up, lift).normalized;
            }
            for (int i = 0; i < made.Length; i++) normals[i] = made[i];
        }

        /// <summary>Adds a finished model (its colours as they are) at the current place.</summary>
        public void Add(MeshKit other)
        {
            int start = verts.Count;
            if (other.colors.Count > 0)
            {
                while (colors.Count < start) colors.Add(Still);
                colors.AddRange(other.colors);
                while (colors.Count < start + other.verts.Count) colors.Add(Still);
            }
            for (int i = 0; i < other.verts.Count; i++)
            {
                verts.Add(m.MultiplyPoint3x4(other.verts[i]));
                normals.Add(m.MultiplyVector(other.normals[i]).normalized);
                uvs.Add(other.uvs[i]);
                edges.Add(other.edges[i]);
                laid.Add(other.laid[i]);
            }
            for (int i = 0; i < other.tris.Count; i++) tris.Add(start + other.tris[i]);
        }

        // Lays corners on the swatch's layer: right and up are the face's own directions, w and h its size. The corners
        // come as a span: an array for each face was some 60 KB of garbage whenever a tree fell.
        void Lay(Swatch s, Vector3 right, Vector3 up, float w, float h, Vector3 middle, System.ReadOnlySpan<Vector3> at)
        {
            var layer = SurfaceLayers.Of(s);
            bool small = Mathf.Min(w, h) < 0.35f;
            // One modelled shake is a little board, not a piece of roof.
            bool shake = small && layer == SurfaceLayer.Shingles;
            bool grain = shake || layer == SurfaceLayer.Planks || layer == SurfaceLayer.Bark;
            if (!grain)
            {
                // Courses lie level and the waves of tin run up the slope, however the corners were given.
                var n = Vector3.Cross(up, right);
                if (Mathf.Abs(n.y) < 0.98f) { right = Vector3.Cross(n, Vector3.up).normalized; up = Vector3.Cross(right, n); }
            }
            bool turn = grain && (SurfaceLayers.RunsDownSlope(s) && !small || (small || layer == SurfaceLayer.Bark) && h > w);
            if (shake && Mathf.Abs(Vector3.Cross(up, right).y) < 0.98f) turn = Mathf.Abs(up.y) > Mathf.Abs(right.y); // grain runs up the roof
            var along = turn ? up : right; var over = turn ? right : up;
            float narrow = turn ? w : h, slipAlong = 0f, slip = 0f;
            if (grain && small)
            {
                // One board or beam: its own piece of the timber, and no joint running down the middle of it.
                int key = Mathf.RoundToInt((middle.x + middle.y * 3f) * 37f), row = Mathf.RoundToInt((middle.z + middle.y) * 53f);
                slipAlong = Noise.Hash(key, row, 5) * SurfaceLayers.Repeat;
                float centre = Vector3.Dot(middle, over), board = Mathf.Floor(Noise.Hash(key, row, 7) * SurfaceLayers.Boards);
                slip = (board + (narrow < SurfaceLayers.BoardWide * 1.3f ? 0.5f : 0f)) * SurfaceLayers.BoardWide - centre;
            }
            for (int i = 0; i < at.Length; i++) laid.Add(new Vector3(Vector3.Dot(at[i], along) + slipAlong, Vector3.Dot(at[i], over) + slip, shake ? 2f : 1f));
        }

        // ---- Plants: cards of leaves (drawn by Flora's material; see Flora.For) ----

        // Empty until the first card. A card's corners carry its colour, and in a how far the wind moves them; every
        // other face is white and still.
        readonly List<Color32> colors = new List<Color32>();
        static readonly Color32 Still = new Color32(255, 255, 255, 0);

        /// <summary>When set, the trees with a detailed model are noted here.</summary>
        public Grove Grove;

        /// <summary>True when detailed trees are to be noted in the grove, not written here (and nothing is being built round them).</summary>
        public bool Planting { get { return Grove != null && stack.Count == 0; } }

        /// <summary>True when there is a leaf card in it: such a mesh needs the plants' material.</summary>
        public bool Leafy { get { return colors.Count > 0; } }

        /// <summary>A world direction as the model being placed sees it.</summary>
        public Vector3 Inward(Vector3 world) { return m.transpose.MultiplyVector(world).normalized; }

        /// <summary>
        /// A card from the leaf sheet, given like <see cref="Quad"/>, seen from both sides, with a soft normal at each
        /// corner (which way the clump it belongs to bulges) and a colour at its foot and its head.
        /// </summary>
        public void Card(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Rect cell, Color32 foot, Color32 head)
        {
            while (colors.Count < verts.Count) colors.Add(Still);
            int i = verts.Count;
            verts.Add(m.MultiplyPoint3x4(a)); verts.Add(m.MultiplyPoint3x4(b)); verts.Add(m.MultiplyPoint3x4(c)); verts.Add(m.MultiplyPoint3x4(d));
            normals.Add(m.MultiplyVector(na).normalized); normals.Add(m.MultiplyVector(nb).normalized);
            normals.Add(m.MultiplyVector(nc).normalized); normals.Add(m.MultiplyVector(nd).normalized);
            // Two to the right of the atlas: how the shader knows a leaf from a painted face.
            uvs.Add(new Vector2(2f + cell.xMin, cell.yMin)); uvs.Add(new Vector2(2f + cell.xMin, cell.yMax));
            uvs.Add(new Vector2(2f + cell.xMax, cell.yMax)); uvs.Add(new Vector2(2f + cell.xMax, cell.yMin));
            colors.Add(foot); colors.Add(head); colors.Add(head); colors.Add(foot);
            for (int k = 0; k < 4; k++) { edges.Add(default); laid.Add(default); }
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Swatch s, float v0, float v1)
        {
            // Diagonals give a sound normal even when two corners meet (a cone's tip).
            var n = Vector3.Cross(c - a, d - b);
            if (n.sqrMagnitude < 1e-12f) return;
            n.Normalize();
            if (Remap != null) s = Remap[(int)s];
            // A post's boards run up it, and a face shows as much of the pattern as it is big.
            if ((v0 == 0f || v0 >= 0.8f) && v1 == 1f && SurfacePaint.RunsUp(s, (d - a).magnitude, (b - a).magnitude)) { var first = a; a = b; b = c; c = d; d = first; }
            var r = SurfacePaint.Fit(PlaceholderTextures.AtlasRect(s), s, a, Mathf.Max((d - a).magnitude, (c - b).magnitude), Mathf.Max((b - a).magnitude, (c - d).magnitude), ref v0, ref v1);
            float y0 = Mathf.Lerp(r.yMin, r.yMax, v0), y1 = Mathf.Lerp(r.yMin, r.yMax, v1);
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            normals.Add(n); normals.Add(n); normals.Add(n); normals.Add(n);
            var across = c + d - a - b; var up = b + c - a - d; // the middle lines of the face, also where two corners meet
            float hw = across.magnitude * 0.25f, hh = up.magnitude * 0.25f;
            Lay(s, across.normalized, up.normalized, hw * 2f, hh * 2f, (a + b + c + d) * 0.25f, stackalloc[] { a, b, c, d });
            if (Mathf.Min(hw, hh) < 0.14f) hw = hh = 0f;
            edges.Add(new Vector4(-hw, -hh, hw, hh)); edges.Add(new Vector4(-hw, hh, hw, hh)); edges.Add(new Vector4(hw, hh, hw, hh)); edges.Add(new Vector4(hw, -hh, hw, hh));
            uvs.Add(new Vector2(r.xMin, y0)); uvs.Add(new Vector2(r.xMin, y1));
            uvs.Add(new Vector2(r.xMax, y1)); uvs.Add(new Vector2(r.xMax, y0));
            if (!Thin(a, b, c)) { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); }
            if (!Thin(a, c, d)) { tris.Add(i); tris.Add(i + 2); tris.Add(i + 3); }
        }

        /// <summary>Eight corners: bottom then top, each in the order (-x,-z), (+x,-z), (+x,+z), (-x,+z).</summary>
        public void Hexa(Vector3[] p, Swatch side, Swatch top, bool bottom = false)
        {
            if (Fine && FineHexa(p, side, top, bottom)) return;
            PlainHexa(p, side, top, bottom);
        }

        void PlainHexa(Vector3[] p, Swatch side, Swatch top, bool bottom)
        {
            Quad(p[0], p[4], p[5], p[1], side);
            Quad(p[1], p[5], p[6], p[2], side);
            Quad(p[2], p[6], p[7], p[3], side);
            Quad(p[3], p[7], p[4], p[0], side);
            Quad(p[4], p[7], p[6], p[5], top, 0.82f, 1f);
            if (bottom) Quad(p[0], p[1], p[2], p[3], side, 0f, 0.1f);
        }

        /// <summary>A box standing on bottomCenter.</summary>
        public void Block(Vector3 bottomCenter, Vector3 size, Swatch side) { Block(bottomCenter, size, side, side); }

        public void Block(Vector3 bottomCenter, Vector3 size, Swatch side, Swatch top, bool bottom = false)
        {
            Taper(bottomCenter, new Vector2(size.x, size.z), new Vector2(size.x, size.z), size.y, side, top, Vector2.zero, bottom);
        }

        /// <summary>A box whose top face is a different size (and may be shifted): chimneys, legs, false fronts, coats.</summary>
        public void Taper(Vector3 bottomCenter, Vector2 bottomSize, Vector2 topSize, float height, Swatch side, Swatch top,
            Vector2 topShift = default, bool bottom = false)
        {
            float bx = bottomSize.x * 0.5f, bz = bottomSize.y * 0.5f, tx = topSize.x * 0.5f, tz = topSize.y * 0.5f;
            var c = bottomCenter;
            var t = bottomCenter + new Vector3(topShift.x, height, topShift.y);
            corners[0] = c + new Vector3(-bx, 0, -bz); corners[1] = c + new Vector3(bx, 0, -bz);
            corners[2] = c + new Vector3(bx, 0, bz); corners[3] = c + new Vector3(-bx, 0, bz);
            corners[4] = t + new Vector3(-tx, 0, -tz); corners[5] = t + new Vector3(tx, 0, -tz);
            corners[6] = t + new Vector3(tx, 0, tz); corners[7] = t + new Vector3(-tx, 0, tz);
            Hexa(corners, side, top, bottom);
        }

        /// <summary>A square-section beam from a to b: legs, braces, rails, posts.</summary>
        public void Beam(Vector3 a, Vector3 b, float thickness, Swatch s)
        {
            var axis = b - a;
            float len = axis.magnitude;
            if (len < 1e-5f) return;
            var rot = Quaternion.FromToRotation(Vector3.up, axis / len);
            Push(Matrix4x4.TRS(a, rot, Vector3.one));
            Block(Vector3.zero, new Vector3(thickness, len, thickness), s, s, true);
            Pop();
        }

        /// <summary>
        /// A gable roof sitting on walls whose top is at eaveCenter: two slopes with an overhang, gable triangles in
        /// the wall swatch, and the underside so it casts and reads from any angle. Ridge runs along x when alongX.
        /// </summary>
        public void Gable(Vector3 eaveCenter, float width, float depth, float rise, float overhang, Swatch roof, Swatch gable,
            bool alongX = true)
        {
            Push(Matrix4x4.TRS(eaveCenter, alongX ? Quaternion.identity : Quaternion.Euler(0, 90, 0), Vector3.one));
            float w = alongX ? width : depth, d = alongX ? depth : width;
            float X = w * 0.5f + overhang, Z = d * 0.5f + overhang;
            float drop = rise * overhang / (d * 0.5f);
            if (Fine && FineGable(X, Z, drop, rise, w * 0.5f, d * 0.5f, roof, gable)) { Pop(); return; }
            const float thick = 0.05f;
            var f0 = new Vector3(-X, -drop, -Z); var f1 = new Vector3(X, -drop, -Z);
            var r0 = new Vector3(-X, rise, 0); var r1 = new Vector3(X, rise, 0);
            var b0 = new Vector3(-X, -drop, Z); var b1 = new Vector3(X, -drop, Z);
            Quad(f0, r0, r1, f1, roof);
            Quad(b1, r1, r0, b0, roof);
            var dn = Vector3.down * thick;
            Quad(f1 + dn, r1 + dn, r0 + dn, f0 + dn, roof, 0f, 0.2f);
            Quad(b0 + dn, r0 + dn, r1 + dn, b1 + dn, roof, 0f, 0.2f);
            // Eave edges, so the roof has thickness where it overhangs.
            Quad(f0 + dn, f0, f1, f1 + dn, roof, 0f, 0.15f);
            Quad(b1 + dn, b1, b0, b0 + dn, roof, 0f, 0.15f);
            Quad(new Vector3(-X, -drop, Z) + dn, b0, r0, r0 + dn, roof, 0f, 0.15f);
            Quad(r0 + dn, r0, f0, f0 + dn, roof, 0f, 0.15f);
            Quad(f1 + dn, f1, r1, r1 + dn, roof, 0f, 0.15f);
            Quad(r1 + dn, r1, b1, b1 + dn, roof, 0f, 0.15f);
            float hw = w * 0.5f, hd = d * 0.5f;
            Tri(new Vector3(-hw, 0, hd), new Vector3(-hw, rise, 0), new Vector3(-hw, 0, -hd), gable);
            Tri(new Vector3(hw, 0, -hd), new Vector3(hw, rise, 0), new Vector3(hw, 0, hd), gable);
            Pop();
        }

        /// <summary>An n-sided prism or frustum standing on bottomCenter; rTop 0 makes a cone.</summary>
        public void Cylinder(Vector3 bottomCenter, float rBottom, float rTop, float height, int sides, Swatch side, Swatch cap,
            bool capTop = true, float yaw = 0f)
        {
            if (Fine && FineCylinder(bottomCenter, rBottom, rTop, height, sides, side, cap, capTop, yaw)) return;
            float step = Mathf.PI * 2f / sides, start = yaw * Mathf.Deg2Rad;
            var top = bottomCenter + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                float a0 = start + i * step, a1 = a0 + step;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                // Wound so the face points outward.
                Quad(bottomCenter + d0 * rBottom, top + d0 * rTop, top + d1 * rTop, bottomCenter + d1 * rBottom, side);
                if (capTop && rTop > 0f) Tri(top + d0 * rTop, top, top + d1 * rTop, cap, 0.85f, 1f);
            }
        }

        /// <summary>A faceted ellipsoid: canopies, bushes, rocks, heads.</summary>
        public void Blob(Vector3 center, Vector3 radii, int sides, int rings, Swatch s, float jitter = 0f, int seed = 0)
        {
            if (Fine && FineBlob(center, radii, sides, rings, s, jitter, seed)) return;
            for (int r = 0; r < rings; r++)
            {
                float p0 = Mathf.PI * r / rings - Mathf.PI * 0.5f, p1 = Mathf.PI * (r + 1) / rings - Mathf.PI * 0.5f;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = Mathf.PI * 2f * i / sides, a1 = Mathf.PI * 2f * (i + 1) / sides;
                    var q00 = BlobPoint(center, radii, a0, p0, jitter, seed, i, r, sides);
                    var q10 = BlobPoint(center, radii, a1, p0, jitter, seed, i + 1, r, sides);
                    var q01 = BlobPoint(center, radii, a0, p1, jitter, seed, i, r + 1, sides);
                    var q11 = BlobPoint(center, radii, a1, p1, jitter, seed, i + 1, r + 1, sides);
                    float v0 = (float)r / rings, v1 = (float)(r + 1) / rings;
                    Quad(q00, q01, q11, q10, s, v0, v1);
                }
            }
        }

        static Vector3 BlobPoint(Vector3 c, Vector3 radii, float a, float p, float jitter, int seed, int i, int r, int sides)
        {
            float k = 1f;
            // Poles are shared points, so they never split open.
            if (jitter > 0f && Mathf.Abs(p) < 1.5f) k += (Noise.Hash(i % sides, r, seed) - 0.5f) * 2f * jitter;
            return c + new Vector3(Mathf.Cos(a) * Mathf.Cos(p) * radii.x, Mathf.Sin(p) * radii.y, Mathf.Sin(a) * Mathf.Cos(p) * radii.z) * k;
        }

        /// <summary>A flat ring lying on the ground plane at height y.</summary>
        public void Ring(Vector3 center, float inner, float outer, int sides, Swatch s)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = Mathf.PI * 2f * i / sides, a1 = Mathf.PI * 2f * (i + 1) / sides;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Quad(center + d0 * inner, center + d1 * inner, center + d1 * outer, center + d0 * outer, s, 0.5f, 0.9f);
            }
        }

        /// <summary>A flat panel facing -z (signs, flags, targets), lying in the local xy plane.</summary>
        public void Panel(Vector3 bottomCenter, float width, float height, Swatch s, bool twoSided = true)
        {
            float hw = width * 0.5f;
            Quad(bottomCenter + new Vector3(-hw, 0, 0), bottomCenter + new Vector3(-hw, height, 0),
                bottomCenter + new Vector3(hw, height, 0), bottomCenter + new Vector3(hw, 0, 0), s, 0f, 1f, twoSided);
        }

        /// <summary>
        /// The way out of the model at each vertex, all faces that meet there taken together: what the outline shader
        /// pushes along, since the flat-shaded normals would tear it open at every edge. Goes in the tangents.
        /// </summary>
        List<Vector4> Outward()
        {
            var sum = new Dictionary<Vector3Int, Vector3>();
            var centre = Vector3.zero;
            for (int i = 0; i < verts.Count; i++)
            {
                centre += verts[i];
                var key = Vector3Int.RoundToInt(verts[i] * 2000f);
                sum.TryGetValue(key, out var n);
                sum[key] = n + normals[i];
            }
            if (verts.Count > 0) centre /= verts.Count;
            var list = new List<Vector4>(verts.Count);
            for (int i = 0; i < verts.Count; i++)
            {
                var n = sum[Vector3Int.RoundToInt(verts[i] * 2000f)];
                if (n.sqrMagnitude < 0.01f) n = verts[i] - centre; // a blade's edge: its two faces cancel
                n.Normalize();
                list.Add(new Vector4(n.x, n.y, n.z, 1f));
            }
            return list;
        }

        /// <summary>outlined: also keep what the hero outline needs (see <see cref="Outward"/>).</summary>
        public Mesh ToMesh(string name, bool outlined = false)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            if (outlined) mesh.SetTangents(Outward());
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, edges);
            mesh.SetUVs(2, laid);
            if (colors.Count > 0)
            {
                while (colors.Count < verts.Count) colors.Add(Still);
                mesh.SetColors(colors);
            }
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
