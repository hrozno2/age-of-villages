using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The one water look for rivers, the arroyo's trickle and wells, for any view to call (view only):
    /// <list type="bullet">
    /// <item><see cref="Material"/>: the shared water material (clear shallows, depth colour, sky glints, shore foam);
    /// on Low a plain lit one. Never destroy it.</item>
    /// <item><see cref="Ribbon"/>: a water surface mesh along a centre line (uv.x 0..1 across, uv.y along in units).</item>
    /// <item><see cref="Pool"/>: a round water disc (a well, a water hole).</item>
    /// <item><see cref="Banks"/>: reeds, wet stones and rushes along both banks, into a caller's MeshKit (draw the kit's
    /// mesh with <c>ViewArt.ModelMaterial</c>).</item>
    /// <item><see cref="Register"/>: tells the ground where water runs, so the sand beside it is dark and wet.</item>
    /// </list>
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class DesertWater
    {
        static Material material, plain;
        static readonly Dictionary<object, Vector3[]> lines = new Dictionary<object, Vector3[]>();
        static readonly List<object> order = new List<object>();

        /// <summary>Bumped whenever the registered water changes (the ground re-bakes its wet sand).</summary>
        public static int Version { get; private set; }

        /// <summary>The shared water material for the current graphics level.</summary>
        public static Material Material
        {
            get
            {
                if (TerrainDetail.Tuning.water)
                {
                    if (material == null)
                    {
                        var shader = Resources.Load<Shader>("DesertWater");
                        if (shader != null && shader.isSupported)
                        {
                            material = new Material(shader) { name = "Desert water (runtime)" };
                            material.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
                        }
                    }
                    if (material != null) return material;
                }
                if (plain == null)
                {
                    var art = ViewArt.Current != null ? ViewArt.Current : Object.FindAnyObjectByType<ViewArt>();
                    plain = art != null && art.Ground != null ? new Material(art.Ground) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    plain.name = "Water plain (runtime)";
                    plain.SetColor("_BaseColor", Palette.Water);
                    plain.SetFloat("_Smoothness", 0.9f);
                }
                return plain;
            }
        }

        /// <summary>
        /// Ground and light round: a river's or the sea's own water in a map's colours, on the graphics levels that draw
        /// water (null on Low: the caller keeps its plain lit sheet). For flat sheets lying just over the ground: the
        /// depth comes from uv.x (0 at the bank, 1 out in the stream). The caller owns and destroys it.
        /// </summary>
        public static Material Body(MapLook look)
        {
            if (!TerrainDetail.Tuning.water) return null;
            var shader = Resources.Load<Shader>("DesertWater");
            if (shader == null || !shader.isSupported) return null;
            var m = new Material(shader) { name = "River water (runtime)" };
            m.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
            m.SetColor("_Shallow", Color.Lerp(look.Water, look.Sand, 0.5f));
            m.SetColor("_Deep", Color.Lerp(new Color(look.Water.r * 0.55f, look.Water.g * 0.58f, look.Water.b * 0.6f, 1f), look.Wet, 0.22f));
            m.SetColor("_Sky", Color.Lerp(look.Water, Color.white, 0.4f));
            m.SetFloat("_Sheet", 1f);
            m.SetFloat("_EdgeFoam", 0f);
            m.SetFloat("_Alpha", 0.96f);
            return m;
        }

        /// <summary>Frees the shared materials (the scene's terrain does this when it goes).</summary>
        public static void Release()
        {
            if (material != null) Object.Destroy(material);
            if (plain != null) Object.Destroy(plain);
            material = plain = null;
        }

        /// <summary>
        /// A water surface along a centre line in world x/z at height y: halfWidth either side, optionally wobbled by
        /// up to wobble units so the banks are not ruled lines. The caller owns (and destroys) the mesh.
        /// </summary>
        public static Mesh Ribbon(IList<Vector2> centre, float halfWidth, float y, float wobble = 0f, int seed = 0)
        {
            var verts = new List<Vector3>(centre.Count * 2);
            var normals = new List<Vector3>(centre.Count * 2);
            var uvs = new List<Vector2>(centre.Count * 2);
            var tris = new List<int>(centre.Count * 6);
            float along = 0f;
            for (int i = 0; i < centre.Count; i++)
            {
                var prev = centre[Mathf.Max(0, i - 1)];
                var next = centre[Mathf.Min(centre.Count - 1, i + 1)];
                var dir = (next - prev).normalized;
                var side = new Vector2(-dir.y, dir.x);
                if (i > 0) along += (centre[i] - centre[i - 1]).magnitude;
                float hl = halfWidth + (wobble > 0f ? (Noise.Value(along * 0.4f, 1.3f, seed + 8101) - 0.5f) * 2f * wobble : 0f);
                float hr = halfWidth + (wobble > 0f ? (Noise.Value(along * 0.4f, 7.7f, seed + 8102) - 0.5f) * 2f * wobble : 0f);
                var l = centre[i] + side * hl; var r = centre[i] - side * hr;
                verts.Add(new Vector3(l.x, y, l.y)); verts.Add(new Vector3(r.x, y, r.y));
                normals.Add(Vector3.up); normals.Add(Vector3.up);
                uvs.Add(new Vector2(0f, along)); uvs.Add(new Vector2(1f, along));
                if (i > 0)
                {
                    int k = verts.Count - 4;
                    tris.Add(k); tris.Add(k + 2); tris.Add(k + 3);
                    tris.Add(k); tris.Add(k + 3); tris.Add(k + 1);
                }
            }
            var mesh = new Mesh { name = "Water ribbon" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A flat round water disc centred on the origin (uv.x 0.5 at the middle, 0 at the rim, for foam).</summary>
        public static Mesh Pool(float radius, int sides = 20)
        {
            var verts = new List<Vector3> { Vector3.zero };
            var uvs = new List<Vector2> { new Vector2(0.5f, 0f) };
            var tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                uvs.Add(new Vector2(0f, a * radius));
                tris.Add(0); tris.Add(1 + (i + 1) % sides); tris.Add(1 + i);
            }
            var mesh = new Mesh { name = "Water pool" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Bank dressing along both sides of a water line: reed clumps, rushes and dark wet stones a little beyond
        /// halfWidth, seeded, roughly density clumps a unit of bank. Skips points the keep predicate rejects (lanes,
        /// fords, bridges), when given.
        /// </summary>
        public static void Banks(MeshKit k, IList<Vector2> centre, float halfWidth, int seed, float density = 0.6f,
            System.Func<Vector2, bool> keep = null)
        {
            for (int i = 0; i + 1 < centre.Count; i++)
            {
                var a = centre[i]; var b = centre[i + 1];
                float len = (b - a).magnitude;
                if (len < 1e-4f) continue;
                var dir = (b - a) / len;
                var side = new Vector2(-dir.y, dir.x);
                int n = Mathf.Max(1, Mathf.RoundToInt(len * density * 2f));
                for (int j = 0; j < n; j++)
                {
                    float t = (j + Noise.Hash(i, j, seed + 8201)) / n;
                    int bank = Noise.Hash(i, j, seed + 8202) > 0.5f ? 1 : -1;
                    float roll = Noise.Hash(i, j, seed + 8203);
                    if (roll > density) continue;
                    var p = a + (b - a) * t + side * bank * (halfWidth + 0.1f + Noise.Hash(i, j, seed + 8204) * 0.5f);
                    if (keep != null && !keep(p)) continue;
                    var at = new Vector3(p.x, WorldGround.Height(p.x, p.y), p.y);
                    float yaw = Noise.Hash(i, j, seed + 8205) * 360f;
                    int id = seed + i * 131 + j;
                    float pick = Noise.Hash(i, j, seed + 8206);
                    if (pick < 0.55f) PlaceholderModels.Reeds(k, at, yaw, 0.8f + roll * 0.6f, id);
                    else if (pick < 0.85f) PlaceholderModels.WetStone(k, at, yaw, 0.8f + roll, id);
                    else PlaceholderModels.Tuft(k, at, yaw, 1.1f, id);
                }
            }
        }

        /// <summary>
        /// Registers (or replaces) a water line under a key of the caller's choosing, so the ground darkens the sand
        /// within about halfWidth + 1.5 units of it. Pass the same key to <see cref="Unregister"/> when it goes.
        /// </summary>
        public static void Register(object key, IList<Vector2> centre, float halfWidth)
        {
            if (key == null || centre == null || centre.Count < 2) return;
            var segs = new Vector3[(centre.Count - 1) * 2];
            for (int i = 0; i + 1 < centre.Count; i++)
            {
                segs[i * 2] = new Vector3(centre[i].x, centre[i].y, halfWidth);
                segs[i * 2 + 1] = new Vector3(centre[i + 1].x, centre[i + 1].y, halfWidth);
            }
            if (!lines.ContainsKey(key)) order.Add(key);
            lines[key] = segs;
            Version++;
        }

        public static void Unregister(object key)
        {
            if (key == null || !lines.Remove(key)) return;
            order.Remove(key);
            Version++;
        }

        /// <summary>Every registered water segment as point pairs (x, z, half width), in registration order.</summary>
        public static void Segments(List<Vector3> into)
        {
            for (int i = 0; i < order.Count; i++) into.AddRange(lines[order[i]]);
        }
    }
}
