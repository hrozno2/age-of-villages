using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// One dynamic mesh of coloured quads, rebuilt every frame without allocating: health bars, rings, tracers,
    /// flashes. Everything in a batch shares one material and draws in one call.
    /// </summary>
    public sealed class QuadBatch
    {
        readonly Mesh mesh;
        readonly MeshRenderer shown;
        MaterialPropertyBlock tint;
        float strength = 1f;
        static readonly int ColorId = Shader.PropertyToID("_Color");
        readonly List<Vector3> verts = new List<Vector3>(1024);
        readonly List<Color32> colors = new List<Color32>(1024);
        readonly List<Vector2> uvs = new List<Vector2>(1024);
        readonly List<int> tris = new List<int>(1536);
        static readonly Vector2 Uv00 = new Vector2(0, 0), Uv01 = new Vector2(0, 1), Uv11 = new Vector2(1, 1), Uv10 = new Vector2(1, 0);

        public QuadBatch(string name, Transform parent, Material material, int layer = 0)
        {
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            shown = r;
        }

        /// <summary>
        /// How strongly the whole batch shows, 0 (not drawn at all) to 1, without building its mesh again: for marks that
        /// stand still but come and go. Only for the plain alpha-blended overlay material.
        /// </summary>
        public void Fade(float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            if (alpha == strength) return;
            strength = alpha;
            shown.enabled = alpha > 0.004f;
            if (!shown.enabled) return;
            if (tint == null) tint = new MaterialPropertyBlock();
            tint.SetColor(ColorId, new Color(1f, 1f, 1f, alpha));
            shown.SetPropertyBlock(alpha < 1f ? tint : null);
        }

        public void Begin()
        {
            verts.Clear(); colors.Clear(); uvs.Clear(); tris.Clear();
        }

        /// <summary>Corners bottom-left, top-left, top-right, bottom-right as seen from the side that shows.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 col)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            colors.Add(col); colors.Add(col); colors.Add(col); colors.Add(col);
            uvs.Add(Uv00); uvs.Add(Uv01); uvs.Add(Uv11); uvs.Add(Uv10);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        /// <summary>A quad with its own texture coordinates (a font glyph), corners as for <see cref="Quad"/>.</summary>
        public void QuadUv(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 col, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            colors.Add(col); colors.Add(col); colors.Add(col); colors.Add(col);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        /// <summary>A camera-facing quad centred on c, spanning right and up (already scaled to half sizes).</summary>
        public void Billboard(Vector3 c, Vector3 right, Vector3 up, Color32 col)
        {
            Quad(c - right - up, c - right + up, c + right + up, c + right - up, col);
        }

        /// <summary>A ribbon from a to b that turns its face towards the camera.</summary>
        public void Line(Vector3 a, Vector3 b, float width, Color32 col, Vector3 cameraPos)
        {
            var along = b - a;
            if (along.sqrMagnitude < 1e-8f) return;
            var side = Vector3.Cross(along, cameraPos - (a + b) * 0.5f);
            if (side.sqrMagnitude < 1e-8f) return;
            side = side.normalized * (width * 0.5f);
            Quad(a - side, b - side, b + side, a + side, col);
        }

        /// <summary>A flat ribbon lying on the ground (y fixed) from a to b.</summary>
        public void GroundLine(Vector3 a, Vector3 b, float width, Color32 col)
        {
            var along = b - a;
            along.y = 0f;
            if (along.sqrMagnitude < 1e-8f) return;
            var side = new Vector3(-along.z, 0f, along.x).normalized * (width * 0.5f);
            Quad(a + side, b + side, b - side, a - side, col);
        }

        public void End()
        {
            mesh.Clear();
            if (verts.Count == 0) return;
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0, false);
            mesh.bounds = new Bounds(new Vector3(64f, 0f, 64f), new Vector3(420f, 100f, 420f));
        }
    }
}
