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
            /// <summary>Where the door stands along the front, for the path worn to it; <see cref="NoDoor"/> without one, NaN where the earth is not worn at all.</summary>
            public float Door = float.NaN;
            /// <summary>The roof as a people's builders read it off the plain shape (see RaceLook).</summary>
            public bool Roofed;
            public RoofBox Roof;
            public float PlainTop;
            public Outline Outline;
            /// <summary>It is known by the great piece on its top (a fist, a hat): a people's crown goes to a back corner.</summary>
            public bool OwnTop;
        }

        const float NoDoor = 50f;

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

        /// <summary>
        /// Whose screen this is (see <see cref="Palette.Seen"/>). Models carry their side's colour and shape, so the ones
        /// made for the other seat are dropped: call it before a match's models are made.
        /// </summary>
        public static void SetViewer(int player)
        {
            if (player == Palette.Viewer) return;
            Palette.Viewer = player;
            specs.Clear(); rigSpecs.Clear(); flagMeshes.Clear(); markerMeshes.Clear(); heroMarkers.Clear(); rims.Clear(); teamBarFills.Clear();
            foreach (var made in new[] { fallenHats, wagonMesh, wagonBed }) System.Array.Clear(made, 0, made.Length);
        }

        /// <summary>A finished building of this def id for this owner, its root at the footprint centre on the ground.</summary>
        public static GameObject Building(string id, int owner)
        {
            var spec = BuildingSpec("b:" + id + ":" + owner + RaceKey(owner), id, owner, () => BuildBuilding(id, owner));
            var go = Assemble(spec, "Building " + id, owner, true);
            return go;
        }

        /// <summary>The figure a monster of the core game borrows until it has its own; any other id is its own.</summary>
        public static string Figure(string id) { return id == "flyer" ? "thunderbird" : id; }

        /// <summary>A unit figure of this def id (or <see cref="BuilderId"/>) for this owner, standing at its root.</summary>
        public static GameObject Unit(string id, int owner)
        {
            id = Figure(id);
            return Assemble(UnitSpec(id, owner), "Unit " + id, owner, false, IsHeroId(id));
        }

        static Spec UnitSpec(string id, int owner) { return SpecFor("u:" + id + ":" + owner + LevelKey(id), () => BuildUnit(id, owner)); }

        /// <summary>Makes a figure's model ahead of the moment it is needed.</summary>
        public static void MakeUnit(string id, int owner) { UnitSpec(Figure(id), owner); }

        // Buildings come in two makes: the close-up one for Medium and High (see MeshKit.Fine) and the plain one for Low.
        // Both are kept once built, so changing the setting back and forth costs nothing the second time.
        internal static bool DrawsCloseUp { get { return (TownLife.Forced ?? TownLife.Detail) != GraphicsQuality.Level.Low; } }

        static string CloseKey(string key) { return DrawsCloseUp ? key + ":close" : key; }

        static T CloseUp<T>(System.Func<T> build)
        {
            bool was = body.Fine;
            body.Fine = part.Fine = DrawsCloseUp;
            try { return build(); }
            finally { body.Fine = part.Fine = was; }
        }

        // The plain model of the building whose close-up one is being built, for a people that shapes its own roofs: where
        // the roof runs is read off broad plain slopes, not off single shakes.
        static Spec plainTwin;

        static Spec BuildingSpec(string key, string id, int owner, System.Func<Spec> build)
        {
            if (!DrawsCloseUp) return SpecFor(key, build);
            return SpecFor(CloseKey(key), () =>
            {
                var twin = NeedsTwin(id, owner) ? SpecFor(key, build) : null;
                plainTwin = twin;
                try { return CloseUp(build); }
                finally { plainTwin = null; }
            });
        }

        static bool NeedsTwin(string id, int owner)
        {
            string race = RaceLooks(id) ? BuildingRace(owner) : "";
            if (BoardLookOf(owner) != null) return false; // a build's look has no people's crown
            return !string.IsNullOrEmpty(race) && race != "orc";
        }

        static bool Made(string key) { return specs.TryGetValue(key, out var s) && s.Body != null; }

        static Spec SpecFor(string key, System.Func<Spec> build)
        {
            if (specs.TryGetValue(key, out var s) && s.Body != null) return s;
            long t0 = PerfProbe.Begin();
            s = build();
            PerfProbe.EndNamed("model made", t0);
            specs[key] = s;
            return s;
        }

        static GameObject Assemble(Spec spec, string name, int owner, bool building, bool hero = false)
        {
            var art = ViewArt.Require();
            // People and beasts stay clear; buildings wear.
            var models = building ? art.ModelMaterial : art.FigureMaterial;
            var root = new GameObject(name);
            var parts = root.AddComponent<ModelParts>();
            parts.Height = spec.Height;
            parts.Footprint = spec.Footprint;
            parts.Door = spec.Door;
            parts.Outline = spec.Outline;

            var bodyGo = NewMeshObject("Body", root.transform, spec.Body, Flora.For(spec.Body, models), true); // a grove is drawn as the forest is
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
                var pivot = NewMeshObject("Spinner", bodyGo.transform, sp.Mesh, sp.Glow ? art.Glow : models, !sp.Glow);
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
                NewMeshObject("Wing", pivot.transform, fp.Mesh, models, true);
                if (fp.Glow != null) NewMeshObject("Wing glow", pivot.transform, fp.Glow, art.Glow, false);
                parts.Flaps[i] = pivot.transform;
                parts.FlapSides[i] = fp.Side;
            }

            parts.Flags = new Transform[spec.Flags.Count];
            for (int i = 0; i < spec.Flags.Count; i++)
            {
                var flag = NewMeshObject("Flag", bodyGo.transform, FlagMesh(owner), models, true);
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
                marker.layer = MarkNeeds.Layer;
                marker.GetComponent<MeshRenderer>().receiveShadows = false;
            }

            if (building)
            {
                ContactShadow(root.transform, spec.Footprint, spec.Door, art.Soft);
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

        /// <summary>How many strengths a unit's mark comes in, from 0 (quiet) to this less one (a mixed fight, a hover).</summary>
        public const int MarkSteps = 4;

        /// <summary>
        /// A flat outline on the ground in the owner's colour: a circle for your own side, a square for the rival, a
        /// diamond for neutral monsters, with a faint fill. Big figures (the Thunderbird, heroes) get a wider one.
        /// At step 0 it is a thin line with soft edges that the ground shows through; each step up is firmer.
        /// </summary>
        public static Mesh TeamMarker(int owner, float height, bool hero, int step = 0)
        {
            int sizeKey = hero ? 1 : height > 2.2f ? 2 : height > 1.25f ? 1 : 0;
            step = Mathf.Clamp(step, 0, MarkSteps - 1);
            int key = (owner * 4 + sizeKey) * MarkSteps + step;
            if (markerMeshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            float k = step / (MarkSteps - 1f);
            // Distances are to a corner: the square's and the diamond's reach further for the same width of line.
            int look = Palette.Seen(owner);
            bool round = HudArt.Team(look) == 0; // the player's side: round, allied towns included
            float reach = round ? 1f : look == 1 ? 1.32f : 1.38f, corner = round ? 1f : 1.414f;
            float r = (sizeKey == 2 ? 1.25f : sizeKey == 1 ? 0.62f : 0.4f) * reach;
            float w = Mathf.Lerp(0.035f, sizeKey == 1 ? 0.1f : 0.075f, k) * corner, soft = Mathf.Lerp(0.03f, 0.015f, k) * corner;
            var col = Palette.Team(owner);
            float rest = owner == Sim.Camps.Neutral ? 0f : 1f; // monsters at home wear no mark: it comes with a fight
            var line = new Color(col.r, col.g, col.b, Mathf.Lerp(0.5f * rest, 0.95f, k));
            var none = new Color(col.r, col.g, col.b, 0f);
            var fill = new Color(col.r, col.g, col.b, Mathf.Lerp(0.05f * rest, 0.22f, k));
            int sides = round ? 20 : 4;
            var at = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = ((look == 1 ? 45f : 0f) + i * 360f / sides) * Mathf.Deg2Rad;
                at[i] = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            }
            var f = new Flat();
            f.Band(at, 0f, r - w - soft, fill, fill);
            f.Band(at, r - w - soft, r - w, fill, line);
            f.Band(at, r - w, r, line, line);
            f.Band(at, r, r + soft, line, none);
            mesh = new Mesh { name = "Marker " + key };
            mesh.SetVertices(f.Verts);
            mesh.SetColors(f.Colors);
            var uvs = new List<Vector2>(f.Verts.Count);
            for (int i = 0; i < f.Verts.Count; i++) uvs.Add(new Vector2(0.5f, 0.5f));
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(f.Tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            markerMeshes[key] = mesh;
            return mesh;
        }

        static readonly Dictionary<Vector3, Mesh> contactMeshes = new Dictionary<Vector3, Mesh>();

        // What sits a building on the ground, in one see-through mesh: trodden earth that is full under the walls and fades
        // out unevenly into the ground round them, pulled out towards the street in front of the door, and over it a soft
        // dark patch under the footprint (the cheap ambient occlusion).
        static GameObject ContactShadow(Transform parent, Vector2 footprint, float door, Material soft, bool burnt = false)
        {
            bool worn = !float.IsNaN(door);
            var key = new Vector3(footprint.x, footprint.y, burnt ? 99f : worn ? door : -99f);
            if (!contactMeshes.TryGetValue(key, out var mesh) || mesh == null)
            {
                var verts = new List<Vector3>();
                var uvs = new List<Vector2>();
                var colors = new List<Color>();
                var tris = new List<int>();
                var mid = new Vector2(0.5f, 0.5f); // the soft spot's full middle: here the mesh itself does the fading
                if (worn)
                {
                    const int n = 16, rings = 3;
                    int seed = Mathf.RoundToInt(door * 100f) + Mathf.RoundToInt(footprint.x * 7f);
                    var earth = burnt ? Palette.BurntEarth : Palette.TroddenEarth;
                    verts.Add(new Vector3(0f, 0.011f, 0f)); uvs.Add(mid); colors.Add(earth);
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * Mathf.PI * 2f / n, c = Mathf.Cos(a), s = Mathf.Sin(a);
                        // A rounded rectangle, not an oval, so the corners of the plot are covered too.
                        float m = Mathf.Lerp(1f, 1f / Mathf.Max(Mathf.Abs(c), Mathf.Abs(s)), 0.7f);
                        var edge = new Vector3(c * m * footprint.x * 0.5f, 0.011f, s * m * footprint.y * 0.5f);
                        float path = s < 0f ? Mathf.Clamp01(1f - Mathf.Abs(edge.x - door) / 0.6f) : 0f;
                        var outward = new Vector3(c, 0f, s);
                        for (int k = 0; k < rings; k++)
                        {
                            float wild = Noise.Hash(i, seed, 61 + k), reach = k == 0 ? -0.16f + 0.14f * wild : k == 1 ? 0.06f + 0.2f * wild + 0.2f * path : 0.4f + 0.42f * wild + 0.35f * path;
                            verts.Add(edge + outward * reach); uvs.Add(mid);
                            colors.Add(new Color(earth.r, earth.g, earth.b, earth.a * (k == 0 ? 1f : k == 1 ? 0.45f + 0.35f * wild : 0f)));
                        }
                        int at = 1 + i * rings, to = 1 + (i + 1) % n * rings;
                        tris.Add(0); tris.Add(to); tris.Add(at);
                        for (int k = 0; k + 1 < rings; k++)
                        {
                            tris.Add(at + k); tris.Add(to + k); tris.Add(to + k + 1);
                            tris.Add(at + k); tris.Add(to + k + 1); tris.Add(at + k + 1);
                        }
                    }
                }
                float hx = footprint.x * 0.5f + 0.35f, hz = footprint.y * 0.5f + 0.35f;
                var dark = Palette.ContactShadow;
                dark.a = 0.55f;
                int f = verts.Count;
                verts.Add(new Vector3(-hx, 0.015f, -hz)); verts.Add(new Vector3(-hx, 0.015f, hz)); verts.Add(new Vector3(hx, 0.015f, hz)); verts.Add(new Vector3(hx, 0.015f, -hz));
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(1, 0));
                for (int i = 0; i < 4; i++) colors.Add(dark);
                tris.Add(f); tris.Add(f + 1); tris.Add(f + 2); tris.Add(f); tris.Add(f + 2); tris.Add(f + 3);
                mesh = new Mesh { name = "Contact" };
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(colors);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                contactMeshes[key] = mesh;
            }
            return NewMeshObject("Contact", parent, mesh, soft, false);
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
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.24f);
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
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.42f, 0.15f), new GradientAlphaKey(0.2f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = soft;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        // A flag in three folds, so it reads as cloth; its pivot is the pole edge. Your own town flies a long pennant that runs
        // out to a point; the rival a square flag with a pale bar across it, so the two read apart without their colours.
        static Mesh FlagMesh(int owner)
        {
            if (flagMeshes.TryGetValue(owner, out var mesh) && mesh != null) return mesh;
            var k = part.Clear();
            var s = Swatches.Team(owner);
            bool square = Palette.Seen(owner) == 1;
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

        // Light scaffolding round the footprint while it is being built: a few thin poles, each a little higher than the
        // roof behind it, one rail along their tops and one walkway of planks on the front and a side. Built from the body
        // that was just put together, so it follows its roof.
        static Mesh Scaffolding(Vector2 footprint)
        {
            var k = part.Clear();
            float hx = footprint.x * 0.5f - 0.04f, hz = footprint.y * 0.5f - 0.04f;
            const float t = 0.034f;
            int nx = Mathf.Max(1, Mathf.RoundToInt(footprint.x / 1.1f)), nz = Mathf.Max(1, Mathf.RoundToInt(footprint.y / 1.1f));
            Vector3 Pole(float x, float z)
            {
                float roof = 0f;
                for (int i = 1; i <= 3; i++) roof = Mathf.Max(roof, body.HeightAt(x * (1f - i * 0.13f), z * (1f - i * 0.13f)));
                return new Vector3(x, Mathf.Clamp(roof + 0.12f, 0.6f, 2.1f), z);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var prev = Pole(-hx, s * hz);
                k.Beam(new Vector3(prev.x, 0, prev.z), prev, t, Swatch.Weathered);
                for (int i = 1; i <= nx; i++)
                {
                    var p = Pole(-hx + 2f * hx * i / nx, s * hz);
                    k.Beam(new Vector3(p.x, 0, p.z), p, t, Swatch.Weathered);
                    k.Beam(prev + Vector3.down * 0.08f, p + Vector3.down * 0.08f, t * 0.8f, Swatch.Weathered);
                    prev = p;
                }
                prev = Pole(s * hx, -hz);
                for (int i = 1; i <= nz; i++)
                {
                    var p = Pole(s * hx, -hz + 2f * hz * i / nz);
                    if (i < nz) k.Beam(new Vector3(p.x, 0, p.z), p, t, Swatch.Weathered);
                    k.Beam(prev + Vector3.down * 0.08f, p + Vector3.down * 0.08f, t * 0.8f, Swatch.Weathered);
                    prev = p;
                }
            }
            float walk = Mathf.Max(0.35f, Mathf.Min(Pole(-hx, -hz).y, Pole(hx, -hz).y) * 0.55f);
            k.Block(new Vector3(0, walk, -hz - 0.05f), new Vector3(2f * hx + 0.12f, 0.03f, 0.15f), Swatch.Plank, Swatch.Plank, true);
            k.Block(new Vector3(hx + 0.05f, walk, 0), new Vector3(0.15f, 0.03f, 2f * hz), Swatch.Plank, Swatch.Plank, true);
            // One brace, and a stack of fresh planks waiting by the corner.
            k.Beam(new Vector3(-hx, 0.05f, -hz - 0.03f), new Vector3(-hx + 2f * hx / nx, walk, -hz - 0.03f), t * 0.8f, Swatch.Weathered);
            for (int i = 0; i < 3; i++)
                k.Block(new Vector3(hx - 0.25f, i * 0.05f, -hz - 0.28f), new Vector3(0.5f, 0.05f, 0.18f), i % 2 == 0 ? Swatch.Plank : Swatch.Timber);
            return k.ToMesh("Scaffold");
        }

        static Spec Finish(Spec s, string name, Vector2 footprint, float height, bool building)
        {
            if (building && variant > 0) body.Repaint(RoofTones, variant);
            if (building) s.Outline = OutlineOf(name);
            s.Body = body.ToMesh(name);
            s.Glow = glow.VertexCount > 0 ? glow.ToMesh(name + " glow") : null;
            s.Lit = lit.VertexCount > 0 ? lit.ToMesh(name + " windows") : null;
            lit.Clear();
            s.Footprint = footprint;
            s.Height = height;
            if (building) s.Scaffold = Scaffolding(footprint);
            return s;
        }

        static void AddSpinner(Spec s, Vector3 pos, Vector3 euler, Vector3 axis, float speed, string name, bool isGlow = false)
        {
            s.Spinners.Add(new SpinPart { Mesh = part.ToMesh(name), Position = pos, Euler = euler, Axis = axis, Speed = speed, Glow = isGlow });
        }
    }
}
