using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Code-built low-poly models for every building, unit and prop. Each building and unit type is its own
    /// composition of shapes with a recognisable silhouette, coloured from the swatch atlas, with the owner's team
    /// colour on its roof, flag, sign or bandana. Meshes are built once per (type, owner) and shared.
    /// Buildings face -z (towards the camera); units face +z (their walking direction).
    /// The mesh caches are reset on entering Play mode, because the project enters it without a domain reload.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class PlaceholderModels
    {
        /// <summary>Unit id for the master builder, who has no unit def.</summary>
        public const string BuilderId = "builder";

        sealed class Spec
        {
            public Mesh Body, Glow, Scaffold, Lit;
            public readonly List<SpinPart> Spinners = new List<SpinPart>();
            public readonly List<Vector3> Flags = new List<Vector3>();
            public readonly List<Vector3> Smoke = new List<Vector3>();
            public readonly List<FlapPart> Flaps = new List<FlapPart>();
            public float Height = 1f;
            public Vector2 Footprint = Vector2.one;
        }

        struct SpinPart
        {
            public Mesh Mesh;
            public Vector3 Position, Euler, Axis;
            public float Speed;
            public bool Glow;
        }

        // A part that swings to and fro about its pivot (a wing): its mesh, its glowing edge, and which side it is on.
        struct FlapPart
        {
            public Mesh Mesh, Glow;
            public Vector3 Pivot;
            public float Side;
        }

        static readonly Dictionary<string, Spec> specs = new Dictionary<string, Spec>();
        static readonly Dictionary<int, Mesh> flagMeshes = new Dictionary<int, Mesh>();
        static readonly MeshKit body = new MeshKit(), glow = new MeshKit(), part = new MeshKit(), lit = new MeshKit();

        /// <summary>A finished building of this def id for this owner, its root at the footprint centre on the ground.</summary>
        public static GameObject Building(string id, int owner)
        {
            var spec = SpecFor("b:" + id + ":" + owner + RaceKey(owner), () => BuildBuilding(id, owner));
            var go = Assemble(spec, "Building " + id, owner, true);
            return go;
        }

        /// <summary>A unit figure of this def id (or <see cref="BuilderId"/>) for this owner, standing at its root.</summary>
        public static GameObject Unit(string id, int owner)
        {
            var spec = SpecFor("u:" + id + ":" + owner + LevelKey(id), () => BuildUnit(id, owner));
            return Assemble(spec, "Unit " + id, owner, false, IsHeroId(id));
        }

        static Spec SpecFor(string key, System.Func<Spec> build)
        {
            if (specs.TryGetValue(key, out var s) && s.Body != null) return s;
            s = build();
            specs[key] = s;
            return s;
        }

        static GameObject Assemble(Spec spec, string name, int owner, bool building, bool hero = false)
        {
            var art = ViewArt.Require();
            var root = new GameObject(name);
            var parts = root.AddComponent<ModelParts>();
            parts.Height = spec.Height;
            parts.Footprint = spec.Footprint;

            var bodyGo = NewMeshObject("Body", root.transform, spec.Body, art.ModelMaterial, true);
            parts.Body = bodyGo.transform;

            if (spec.Lit != null)
            {
                // Window panes on the shared lamp material: dark by day, glowing at dusk.
                var windows = NewMeshObject("Windows", bodyGo.transform, spec.Lit, WindowGlow.Material, false);
                windows.GetComponent<MeshRenderer>().receiveShadows = false;
            }

            if (spec.Glow != null)
            {
                parts.Glow = NewMeshObject("Glow", bodyGo.transform, spec.Glow, art.Glow, false);
                if (building) parts.Glow.SetActive(false);
            }

            int n = spec.Spinners.Count;
            parts.Spinners = new Transform[n];
            parts.SpinAxes = new Vector3[n];
            parts.SpinSpeeds = new float[n];
            for (int i = 0; i < n; i++)
            {
                var sp = spec.Spinners[i];
                var pivot = NewMeshObject("Spinner", bodyGo.transform, sp.Mesh, sp.Glow ? art.Glow : art.ModelMaterial, !sp.Glow);
                pivot.transform.localPosition = sp.Position;
                pivot.transform.localRotation = Quaternion.Euler(sp.Euler);
                parts.Spinners[i] = pivot.transform;
                parts.SpinAxes[i] = sp.Axis;
                parts.SpinSpeeds[i] = sp.Speed;
            }

            parts.Flaps = new Transform[spec.Flaps.Count];
            parts.FlapSides = new float[spec.Flaps.Count];
            for (int i = 0; i < spec.Flaps.Count; i++)
            {
                var fp = spec.Flaps[i];
                var pivot = new GameObject("Flap");
                pivot.transform.SetParent(bodyGo.transform, false);
                pivot.transform.localPosition = fp.Pivot;
                NewMeshObject("Wing", pivot.transform, fp.Mesh, art.ModelMaterial, true);
                if (fp.Glow != null) NewMeshObject("Wing glow", pivot.transform, fp.Glow, art.Glow, false);
                parts.Flaps[i] = pivot.transform;
                parts.FlapSides[i] = fp.Side;
            }

            parts.Flags = new Transform[spec.Flags.Count];
            for (int i = 0; i < spec.Flags.Count; i++)
            {
                var flag = NewMeshObject("Flag", bodyGo.transform, FlagMesh(owner), art.ModelMaterial, true);
                flag.transform.localPosition = spec.Flags[i];
                parts.Flags[i] = flag.transform;
            }

            parts.Smoke = new ParticleSystem[spec.Smoke.Count];
            for (int i = 0; i < spec.Smoke.Count; i++)
                parts.Smoke[i] = SmokeEmitter(bodyGo.transform, spec.Smoke[i], art.Soft);

            if (!building && owner >= 0)
            {
                // The team marker on the ground under every unit, so sides read by shape as well as colour.
                var marker = NewMeshObject("Marker", root.transform, hero ? HeroMarker(owner) : TeamMarker(owner, spec.Height, hero), art.Overlay, false);
                marker.GetComponent<MeshRenderer>().receiveShadows = false;
            }

            if (building)
            {
                ContactShadow(root.transform, spec.Footprint, art.Soft);
                if (spec.Scaffold != null)
                {
                    parts.Scaffold = NewMeshObject("Scaffold", root.transform, spec.Scaffold, art.ModelMaterial, true);
                    parts.Scaffold.SetActive(false);
                }
            }
            return root;
        }

        static GameObject NewMeshObject(string name, Transform parent, Mesh mesh, Material mat, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = shadows;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        static readonly Dictionary<int, Mesh> markerMeshes = new Dictionary<int, Mesh>();

        /// <summary>
        /// A flat outline on the ground in the owner's colour: a circle for player 0, a square for player 1, a
        /// diamond for neutral monsters, with a faint fill. Big figures (the Thunderbird, heroes) get a wider one.
        /// </summary>
        static Mesh TeamMarker(int owner, float height, bool hero)
        {
            int sizeKey = hero ? 1 : height > 2.2f ? 2 : height > 1.25f ? 1 : 0;
            int key = owner * 4 + sizeKey;
            if (markerMeshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            float r = sizeKey == 2 ? 1.25f : sizeKey == 1 ? 0.62f : 0.4f;
            float w = sizeKey == 1 ? 0.12f : 0.09f;
            const float y = 0.035f;
            var col = Palette.Team(owner);
            var line = new Color(col.r, col.g, col.b, 0.95f);
            var fill = new Color(col.r, col.g, col.b, 0.22f);
            // The outline as a closed polygon: many points for the circle, four for the square and diamond.
            bool round = HudArt.Team(owner) == 0; // the player's side: round, allied towns included
            int sides = round ? 20 : 4;
            float turn = owner == 1 ? 45f : 0f;
            float outer = round ? r : owner == 1 ? r * 1.32f : r * 1.38f;
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            verts.Add(new Vector3(0, y, 0)); colors.Add(fill); uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < sides; i++)
            {
                float a = (turn + i * 360f / sides) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                verts.Add(d * (outer - w) + Vector3.up * y); colors.Add(line); uvs.Add(new Vector2(0.5f, 0.5f));
                verts.Add(d * outer + Vector3.up * y); colors.Add(line); uvs.Add(new Vector2(0.5f, 0.5f));
                verts.Add(d * (outer - w) + Vector3.up * y); colors.Add(fill); uvs.Add(new Vector2(0.5f, 0.5f));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = 1 + i * 3, b = 1 + ((i + 1) % sides) * 3;
                // The band: inner and outer edge of this side.
                tris.Add(a); tris.Add(a + 1); tris.Add(b + 1);
                tris.Add(a); tris.Add(b + 1); tris.Add(b);
                // The fill: a fan from the centre.
                tris.Add(0); tris.Add(a + 2); tris.Add(b + 2);
            }
            mesh = new Mesh { name = "Marker " + key };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            markerMeshes[key] = mesh;
            return mesh;
        }

        static readonly Dictionary<Vector2, Mesh> contactMeshes = new Dictionary<Vector2, Mesh>();

        // A soft dark patch under the footprint: the cheap ambient occlusion that sits a building on the ground.
        static void ContactShadow(Transform parent, Vector2 footprint, Material soft)
        {
            if (!contactMeshes.TryGetValue(footprint, out var mesh) || mesh == null)
            {
                float hx = footprint.x * 0.5f + 0.35f, hz = footprint.y * 0.5f + 0.35f;
                var c = Palette.ContactShadow;
                c.a = 0.55f;
                mesh = new Mesh { name = "Contact" };
                mesh.SetVertices(new List<Vector3> { new Vector3(-hx, 0.015f, -hz), new Vector3(-hx, 0.015f, hz), new Vector3(hx, 0.015f, hz), new Vector3(hx, 0.015f, -hz) });
                mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
                mesh.SetColors(new List<Color> { c, c, c, c });
                mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
                mesh.RecalculateBounds();
                contactMeshes[footprint] = mesh;
            }
            NewMeshObject("Contact", parent, mesh, soft, false);
        }

        static ParticleSystem SmokeEmitter(Transform parent, Vector3 at, Material soft)
        {
            var go = new GameObject("Smoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 4f;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var smoke = Palette.Smoke;
            main.startColor = new ParticleSystem.MinMaxGradient(smoke, smoke * 0.85f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission;
            emission.rateOverTime = 2.2f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.06f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            // A light westerly breeze, the same way the late sun leans.
            vel.x = new ParticleSystem.MinMaxCurve(0.18f, 0.3f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.15f), new GradientAlphaKey(0.3f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = soft;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        // A flag in three folds, so it reads as cloth; its pivot is the pole edge. Player 0 flies a long pennant that runs
        // out to a point; player 1 a square flag with a pale bar across it, so the two read apart without their colours.
        static Mesh FlagMesh(int owner)
        {
            if (flagMeshes.TryGetValue(owner, out var mesh) && mesh != null) return mesh;
            var k = part.Clear();
            var s = Swatches.Team(owner);
            bool square = owner == 1;
            const float h = 0.36f;
            float long_ = square ? 0.52f : 0.74f;
            float[] wave = { 0f, 0.05f, -0.03f, 0.03f };
            for (int i = 0; i < 3; i++)
            {
                float u0 = i / 3f, u1 = (i + 1) / 3f;
                float lo0 = square ? 0f : h * 0.5f * u0, hi0 = h - lo0, lo1 = square ? 0f : h * 0.5f * Mathf.Min(u1, 0.96f), hi1 = h - lo1;
                int bars = square ? 3 : 1;
                for (int b = 0; b < bars; b++)
                {
                    float f0 = b / (float)bars, f1 = (b + 1f) / bars;
                    k.Quad(new Vector3(u0 * long_, Mathf.Lerp(lo0, hi0, f0), wave[i]), new Vector3(u0 * long_, Mathf.Lerp(lo0, hi0, f1), wave[i]),
                        new Vector3(u1 * long_, Mathf.Lerp(lo1, hi1, f1), wave[i + 1]), new Vector3(u1 * long_, Mathf.Lerp(lo1, hi1, f0), wave[i + 1]),
                        bars == 3 && b == 1 ? Swatch.Canvas : s, 0.2f, 1f, true);
                }
            }
            mesh = k.ToMesh("Flag " + owner);
            flagMeshes[owner] = mesh;
            return mesh;
        }

        // Timber scaffolding around the whole footprint up to the model's height, shown while it is being built.
        static Mesh Scaffolding(Vector2 footprint, float height)
        {
            var k = part.Clear();
            float hx = footprint.x * 0.5f - 0.05f, hz = footprint.y * 0.5f - 0.05f;
            float top = Mathf.Max(0.9f, height * 0.85f);
            const float t = 0.05f;
            int nx = Mathf.Max(1, Mathf.RoundToInt(footprint.x / 0.7f)), nz = Mathf.Max(1, Mathf.RoundToInt(footprint.y / 0.7f));
            for (int i = 0; i <= nx; i++)
            {
                float x = -hx + 2f * hx * i / nx;
                k.Beam(new Vector3(x, 0, -hz), new Vector3(x, top, -hz), t, Swatch.Weathered);
                k.Beam(new Vector3(x, 0, hz), new Vector3(x, top, hz), t, Swatch.Weathered);
            }
            for (int i = 1; i < nz; i++)
            {
                float z = -hz + 2f * hz * i / nz;
                k.Beam(new Vector3(-hx, 0, z), new Vector3(-hx, top, z), t, Swatch.Weathered);
                k.Beam(new Vector3(hx, 0, z), new Vector3(hx, top, z), t, Swatch.Weathered);
            }
            for (float y = 0.45f; y <= top + 0.01f; y += 0.45f)
            {
                k.Block(new Vector3(0, y, -hz - 0.04f), new Vector3(2f * hx + 0.12f, 0.04f, 0.14f), Swatch.Plank);
                k.Block(new Vector3(0, y, hz + 0.04f), new Vector3(2f * hx + 0.12f, 0.04f, 0.14f), Swatch.Plank);
                k.Block(new Vector3(-hx - 0.04f, y, 0), new Vector3(0.14f, 0.04f, 2f * hz), Swatch.Plank);
                k.Block(new Vector3(hx + 0.04f, y, 0), new Vector3(0.14f, 0.04f, 2f * hz), Swatch.Plank);
            }
            // Cross braces on the front, and a stack of fresh planks waiting by the corner.
            k.Beam(new Vector3(-hx, 0.05f, -hz - 0.06f), new Vector3(hx, top, -hz - 0.06f), t * 0.8f, Swatch.Plank);
            k.Beam(new Vector3(hx, 0.05f, -hz - 0.06f), new Vector3(-hx, top, -hz - 0.06f), t * 0.8f, Swatch.Plank);
            for (int i = 0; i < 4; i++)
                k.Block(new Vector3(hx - 0.25f, i * 0.05f, -hz - 0.28f), new Vector3(0.5f, 0.05f, 0.18f), i % 2 == 0 ? Swatch.Plank : Swatch.Timber);
            return k.ToMesh("Scaffold");
        }

        static Spec Finish(Spec s, string name, Vector2 footprint, float height, bool building)
        {
            s.Body = body.ToMesh(name);
            s.Glow = glow.VertexCount > 0 ? glow.ToMesh(name + " glow") : null;
            s.Lit = lit.VertexCount > 0 ? lit.ToMesh(name + " windows") : null;
            lit.Clear();
            s.Footprint = footprint;
            s.Height = height;
            if (building) s.Scaffold = Scaffolding(footprint, height);
            return s;
        }

        static void AddSpinner(Spec s, Vector3 pos, Vector3 euler, Vector3 axis, float speed, string name, bool isGlow = false)
        {
            s.Spinners.Add(new SpinPart { Mesh = part.ToMesh(name), Position = pos, Euler = euler, Axis = axis, Speed = speed, Glow = isGlow });
        }
    }
}
