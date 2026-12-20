using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Geometry for the war table, gathered as plain lists (so it can be put together on another thread) and turned into
    /// a mesh at the end. Every vertex carries the region it belongs to, what kind of thing it is (see the Kind
    /// constants; the shader moves and colours each kind its own way), a lamp's glow, and the point it stands on.
    /// Shapes are placed by <see cref="At"/>: a spot, a turn and a size.
    /// </summary>
    public sealed class TableMesh
    {
        /// <summary>Solid things; cloth (waves, wears the emblem); leaves and grass (sway, die of blight); a cloud's puff.</summary>
        public const float Solid = 0f, Cloth = 1f, Leaf = 2f, Puff = 3f;
        /// <summary>The region number for things that belong to none.</summary>
        public const int NoRegion = 39;

        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(), foot = new List<Vector3>();
        readonly List<Color32> c = new List<Color32>();
        readonly List<Vector4> info = new List<Vector4>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        public int Region = NoRegion;
        public float Kind, Glow;
        /// <summary>Things darken towards the ground over this height (0: not at all).</summary>
        public float Grounding = 0.5f;
        Vector3 spot;
        float sin, cos = 1f, size = 1f;

        public int Vertices { get { return v.Count; } }
        public int Triangles { get { return t.Count / 3; } }

        public TableMesh At(Vector3 at, float yaw = 0f, float scale = 1f)
        {
            spot = at; size = scale;
            sin = Mathf.Sin(yaw * Mathf.Deg2Rad); cos = Mathf.Cos(yaw * Mathf.Deg2Rad);
            return this;
        }

        static Color32 Shade(Color32 a, float k) { return new Color32((byte)Mathf.Clamp(a.r * k, 0f, 255f), (byte)Mathf.Clamp(a.g * k, 0f, 255f), (byte)Mathf.Clamp(a.b * k, 0f, 255f), a.a); }
        public static Color32 Rgb(int hex, float k = 1f) { return Shade(new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255), k); }

        int Vert(Vector3 p, Vector3 normal, Color32 col, Vector2 at = default)
        {
            float lit = Grounding > 0f && p.y < Grounding ? Mathf.Lerp(0.62f, 1f, Mathf.Clamp01(p.y / Grounding)) : 1f;
            v.Add(spot + new Vector3((p.x * cos + p.z * sin) * size, p.y * size, (p.z * cos - p.x * sin) * size));
            n.Add(new Vector3(normal.x * cos + normal.z * sin, normal.y, normal.z * cos - normal.x * sin));
            c.Add(lit < 1f ? Shade(col, lit) : col);
            info.Add(new Vector4(Region, Kind, Glow, p.y * size));
            foot.Add(spot);
            uv.Add(at);
            return v.Count - 1;
        }

        /// <summary>One vertex where it stands, for meshes that share theirs (the ground); join them with <see cref="Link"/>.</summary>
        public int Point(Vector3 at, Vector3 normal, Color32 col)
        {
            spot = at; sin = 0f; cos = 1f; size = 1f;
            return Vert(Vector3.zero, normal, col);
        }

        public void Link(int a, int b, int d) { Tri(a, b, d); }

        void Tri(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }

        public void Face(Vector3 a, Vector3 b, Vector3 d, Color32 col)
        {
            var nn = Vector3.Cross(b - a, d - a).normalized;
            Tri(Vert(a, nn, col), Vert(b, nn, col), Vert(d, nn, col));
        }

        /// <summary>A flat four-sided face, its corners clockwise as seen from the front.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color32 col)
        {
            var nn = Vector3.Cross(b - a, e - a).normalized;
            int i = Vert(a, nn, col, new Vector2(0, 0)), j = Vert(b, nn, col, new Vector2(0, 1)), k = Vert(d, nn, col, new Vector2(1, 1)), l = Vert(e, nn, col, new Vector2(1, 0));
            Tri(i, j, k); Tri(i, k, l);
        }

        /// <summary>A block standing on <paramref name="at"/>, its top narrowed by <paramref name="taper"/>.</summary>
        public void Box(Vector3 at, Vector3 s, Color32 col, float taper = 1f)
        {
            float x = s.x * 0.5f, z = s.z * 0.5f, tx = x * taper, tz = z * taper;
            Vector3 a = at + new Vector3(-x, 0, -z), b = at + new Vector3(x, 0, -z), d = at + new Vector3(x, 0, z), e = at + new Vector3(-x, 0, z);
            Vector3 a2 = at + new Vector3(-tx, s.y, -tz), b2 = at + new Vector3(tx, s.y, -tz), d2 = at + new Vector3(tx, s.y, tz), e2 = at + new Vector3(-tx, s.y, tz);
            Quad(a, a2, b2, b, col); Quad(b, b2, d2, d, col); Quad(d, d2, e2, e, col); Quad(e, e2, a2, a, col); Quad(a2, e2, d2, b2, col);
        }

        /// <summary>A pitched roof, its ridge along x, over a box of this footprint; gable ends in the wall's colour.</summary>
        public void Roof(Vector3 at, Vector3 s, Color32 roof, Color32 wall, float eave = 0.06f)
        {
            float x = s.x * 0.5f, z = s.z * 0.5f;
            Vector3 r1 = at + new Vector3(-x - eave, s.y, 0), r2 = at + new Vector3(x + eave, s.y, 0);
            float drop = eave * s.y / z;
            Vector3 a = at + new Vector3(-x - eave, -drop, -z - eave), b = at + new Vector3(x + eave, -drop, -z - eave);
            Vector3 d = at + new Vector3(x + eave, -drop, z + eave), e = at + new Vector3(-x - eave, -drop, z + eave);
            Quad(a, r1, r2, b, roof); Quad(d, r2, r1, e, roof);
            Face(at + new Vector3(-x, 0, z), at + new Vector3(-x, s.y, 0), at + new Vector3(-x, 0, -z), wall);
            Face(at + new Vector3(x, 0, -z), at + new Vector3(x, s.y, 0), at + new Vector3(x, 0, z), wall);
        }

        /// <summary>A round (or few-sided) column between two radii; a cone when the upper one is 0.</summary>
        public void Cone(Vector3 at, float r0, float r1, float h, int sides, Color32 col, bool cap = false, float spin = 0f, bool smooth = true)
        {
            float slope = (r0 - r1) / Mathf.Max(0.001f, h);
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides + spin) * Mathf.PI * 2f, b = ((i + 1) / (float)sides + spin) * Mathf.PI * 2f;
                var da = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var db = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                var mid = (da + db).normalized;
                var na = (smooth ? da : mid) + Vector3.up * slope; var nb = (smooth ? db : mid) + Vector3.up * slope;
                na.Normalize(); nb.Normalize();
                int p = Vert(at + da * r0, na, col), q = Vert(at + db * r0, nb, col);
                int s = Vert(at + da * r1 + Vector3.up * h, na, col);
                Tri(p, s, q);
                if (r1 > 0.001f) { int u = Vert(at + db * r1 + Vector3.up * h, nb, col); Tri(q, s, u); if (cap) Face(at + Vector3.up * h, at + db * r1 + Vector3.up * h, at + da * r1 + Vector3.up * h, col); }
            }
        }

        static readonly Vector3[] ico = MakeIco(0, out icoT);
        static int[] icoT;
        static readonly Vector3[] ico1 = MakeIco(1, out ico1T);
        static int[] ico1T;

        static Vector3[] MakeIco(int split, out int[] tris)
        {
            float p = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var vs = new List<Vector3> { new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0), new Vector3(0, -1, p), new Vector3(0, 1, p),
                new Vector3(0, -1, -p), new Vector3(0, 1, -p), new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1) };
            var ts = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < split; s++)
            {
                var mids = new Dictionary<long, int>(); var next = new List<int>();
                for (int i = 0; i < ts.Count; i += 3)
                {
                    int a = ts[i], b = ts[i + 1], c = ts[i + 2], ab = Mid(vs, mids, a, b), bc = Mid(vs, mids, b, c), ca = Mid(vs, mids, c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                ts = next;
            }
            for (int i = 0; i < vs.Count; i++) vs[i] = vs[i].normalized;
            tris = ts.ToArray();
            return vs.ToArray();
        }

        static int Mid(List<Vector3> vs, Dictionary<long, int> mids, int a, int b)
        {
            long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
            if (mids.TryGetValue(key, out int i)) return i;
            vs.Add((vs[a] + vs[b]) * 0.5f); mids[key] = vs.Count - 1;
            return vs.Count - 1;
        }

        /// <summary>A lumpy ball: tree crowns, rocks, puffs. Its top is lighter than its underside.</summary>
        public void Blob(Vector3 at, Vector3 r, Color32 col, float jitter, int seed, bool fine = false, float contrast = 0.22f)
        {
            var pts = fine ? ico1 : ico; var ts = fine ? ico1T : icoT;
            int first = v.Count;
            for (int i = 0; i < pts.Length; i++)
            {
                float k = 1f + (WarLand.Hash(i, seed, 77) - 0.5f) * 2f * jitter;
                var d = pts[i];
                Vert(at + new Vector3(d.x * r.x, d.y * r.y, d.z * r.z) * k, new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized, Shade(col, 1f + d.y * contrast), new Vector2(d.x, d.y));
            }
            for (int i = 0; i < ts.Length; i += 3) Tri(first + ts[i], first + ts[i + 1], first + ts[i + 2]);
        }

        /// <summary>A strip along a line of points, lying on the land: <paramref name="col"/>'s alpha is its strength, uv.y its length so far.</summary>
        public void Ribbon(List<Vector3> line, float width, Color32 col, float taperEnd = 1f)
        {
            At(Vector3.zero);
            float run = 0f; int before = -1;
            for (int i = 0; i < line.Count; i++)
            {
                var d = (i + 1 < line.Count ? line[i + 1] : line[i]) - (i > 0 ? line[i - 1] : line[i]); d.y = 0f; d.Normalize();
                var side = new Vector3(-d.z, 0, d.x) * width * 0.5f * Mathf.Lerp(1f, taperEnd, i / (float)(line.Count - 1));
                if (i > 0) run += Vector3.Distance(line[i], line[i - 1]);
                int a = Vert(line[i] + side, Vector3.up, col, new Vector2(0, run)); Vert(line[i] - side, Vector3.up, col, new Vector2(1, run));
                if (before >= 0) { Tri(before, a, before + 1); Tri(before + 1, a, a + 1); }
                before = a;
            }
        }

        /// <summary>A soft puff that always faces the viewer: the shader spreads it round <paramref name="at"/> by half its width and height.</summary>
        public void Sprite(Vector3 at, float halfWidth, float halfHeight, Color32 col, float seed)
        {
            At(at);
            var size = new Vector3(halfWidth, halfHeight, seed);
            int i = Vert(Vector3.zero, size, col, new Vector2(-1, -1)), j = Vert(Vector3.zero, size, col, new Vector2(-1, 1)), k = Vert(Vector3.zero, size, col, new Vector2(1, 1)), l = Vert(Vector3.zero, size, col, new Vector2(1, -1));
            Tri(i, j, k); Tri(i, k, l);
        }

        /// <summary>An arrow's head: a flat point whose strip carries on from the shaft's.</summary>
        public void Pointer(Vector3 left, Vector3 tip, Vector3 right, Color32 col, float run)
        {
            Tri(Vert(left, Vector3.up, col, new Vector2(0.5f, run)), Vert(tip, Vector3.up, col, new Vector2(0.5f, run + 1f)), Vert(right, Vector3.up, col, new Vector2(0.5f, run)));
        }

        /// <summary>A hanging flag, its pole at x = 0, in strips so that it can wave.</summary>
        public void Banner(Vector3 top, float w, float h, Color32 col)
        {
            const int parts = 6;
            int before = -1;
            for (int i = 0; i <= parts; i++)
            {
                float u = i / (float)parts;
                int a = Vert(top + new Vector3(u * w, 0, 0), Vector3.back, col, new Vector2(u, 1)); Vert(top + new Vector3(u * w, -h, 0), Vector3.back, col, new Vector2(u, 0));
                if (before >= 0) { Tri(before, a, before + 1); Tri(before + 1, a, a + 1); }
                before = a;
            }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, info); m.SetUVs(1, foot); m.SetUVs(2, uv);
            m.SetTriangles(t, 0, true);
            m.UploadMeshData(true);
            return m;
        }
    }
}
