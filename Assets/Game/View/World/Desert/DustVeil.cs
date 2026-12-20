using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The dusty air of a map (view only): the far part of the picture pales into the map's haze, with a few wisps
    /// drifting on the wind (DustVeil.shader), so the near ground stands out from the far. It follows whatever the main
    /// camera sees, at any height, and reads the haze's colour from the fog, which the time of day, the map's sky and
    /// the weather set. One quad over the upper half of the picture: what the camera looks at always keeps its full contrast, near or far; no wisps on Low. Added by Atmosphere.
    /// </summary>
    public sealed class DustVeil : MonoBehaviour
    {
        /// <summary>How far down the picture the veil reaches (0 the bottom, 1 the top).</summary>
        const float Low = 0.5f, Starts = 0.58f;

        static readonly int TintId = Shader.PropertyToID("_Tint"), VeilId = Shader.PropertyToID("_Veil"),
            DriftId = Shader.PropertyToID("_Drift"), WindId = Shader.PropertyToID("_Wind"), SpanId = Shader.PropertyToID("_Span"),
            C0 = Shader.PropertyToID("_Corner0"), C1 = Shader.PropertyToID("_Corner1"), C2 = Shader.PropertyToID("_Corner2"),
            C3 = Shader.PropertyToID("_Corner3");

        Material material;
        Mesh mesh;
        MeshRenderer quad;
        Camera main;
        Vector3 wind;

        /// <summary>How much of the haze this map has: 1 as tuned, 0 none.</summary>
        public float Share = 1f;

        void Awake()
        {
            var shader = Resources.Load<Shader>("DustVeil");
            if (shader == null || !shader.isSupported) { enabled = false; return; }
            material = new Material(shader) { name = "Dust veil (runtime)" };
            material.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
            mesh = new Mesh { name = "Dust veil" };
            mesh.SetVertices(new List<Vector3> { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0) });
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            var go = new GameObject("Dust veil");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            quad = go.AddComponent<MeshRenderer>();
            quad.sharedMaterial = material;
            quad.shadowCastingMode = ShadowCastingMode.Off;
            quad.receiveShadows = false;
            quad.lightProbeUsage = LightProbeUsage.Off;
            quad.reflectionProbeUsage = ReflectionProbeUsage.Off;
            quad.forceRenderingOff = true;
            wind = TerrainTuning.Current.Wind;
        }

        void OnEnable() { RenderPipelineManager.beginCameraRendering += Before; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Before; }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (mesh != null) Destroy(mesh);
        }

        // Only the match's own camera looks through the dust: portraits and the minimap do not.
        void Before(ScriptableRenderContext context, Camera cam)
        {
            if (quad == null) return;
            if (main == null) main = Camera.main;
            float veil = TerrainTuning.Current.veil * Share;
            bool on = cam == main && veil > 0.005f && !cam.orthographic;
            quad.forceRenderingOff = !on;
            if (!on) return;
            var a = Under(cam, 0f, Low); var b = Under(cam, 1f, Low); var c = Under(cam, 0f, 1f); var d = Under(cam, 1f, 1f);
            material.SetVector(C0, a); material.SetVector(C1, b); material.SetVector(C2, c); material.SetVector(C3, d);
            var t = cam.transform;
            material.SetVector(SpanId, new Vector4(Vector3.Dot(Under(cam, 0.5f, Starts) - t.position, t.forward), Vector3.Dot(c - t.position, t.forward), 0f, 0f));
            var haze = RenderSettings.fogColor;
            haze.a = 1f;
            material.SetColor(TintId, haze);
            material.SetFloat(VeilId, veil);
            material.SetFloat(DriftId, TerrainDetail.Tuning.groundShader ? Share : 0f);
            var blown = wind * (ViewClock.Time * 1.1f);
            material.SetVector(WindId, new Vector4(blown.x, blown.z, 0f, 0f));
        }

        // Where the ground lies under a point of the picture (far along the ray when it never meets the ground).
        static Vector3 Under(Camera cam, float x, float y)
        {
            var ray = cam.ViewportPointToRay(new Vector3(x, y, 0f));
            float far = ray.direction.y < -0.02f ? -ray.origin.y / ray.direction.y : 250f;
            return ray.origin + ray.direction * Mathf.Clamp(far, 1f, 250f);
        }
    }
}
