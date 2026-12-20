using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Dresses the map view's world as the Long Dry (view only, nothing reaches the sim). Whenever the map view builds
    /// a map it bakes the zone masks and puts the desert ground shader on the ground and hills, the water look on the
    /// arroyo's trickle, scatters the seeded props and set pieces, rings the world with buttes and far mountains, and
    /// hangs a sky dome. What it draws follows the graphics level (<see cref="TerrainDetail"/>). Added by AmbientLife.
    /// </summary>
    public sealed class DesertScape : MonoBehaviour
    {
        MatchRunner runner;
        MapView mapView;
        Vector2[] builtRoads;
        int builtWater = -1;
        readonly List<GameObject> built = new List<GameObject>();
        readonly List<Object> owned = new List<Object>();
        readonly List<Vector3> water = new List<Vector3>();
        DesertZones zones;
        Material groundMat;
        Texture2D zoneTex, useTex;
        Transform sky;
        // The map view's own materials on the renderers this dresses, put back when the dressing goes.
        readonly List<KeyValuePair<Renderer, Material>> swapped = new List<KeyValuePair<Renderer, Material>>();

        /// <summary>The fires of the scattered camps (DesertLife puts smoke on them).</summary>
        public readonly List<Vector3> Fires = new List<Vector3>();

        /// <summary>The zones of the current build (null before the first).</summary>
        public DesertZones Zones { get { return zones; } }

        /// <summary>Props and set pieces placed by the last build, for tests.</summary>
        public int PropCount { get; private set; }
        public int SetPieceCount { get; private set; }
        /// <summary>Map looks round: the landmark pieces of the last build.</summary>
        public int LandmarkCount { get; private set; }

        /// <summary>Rock round: the standing rock of the last build (tests read its counts and places).</summary>
        public RockScape Rock { get; private set; }

        /// <summary>Where each scattered prop and set piece stands (map xz).</summary>
        public readonly List<Vector2> Placed = new List<Vector2>();

        /// <summary>True when the ground wears the desert shader.</summary>
        public bool GroundDressed { get; private set; }

        /// <summary>Raised after each build (DesertLife re-reads the fires and lanes).</summary>
        public event System.Action Built;

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            if (runner == null) runner = FindAnyObjectByType<MatchRunner>();
            mapView = GetComponent<MapView>();
            if (mapView == null) mapView = FindAnyObjectByType<MapView>();
        }

        void OnDestroy()
        {
            Clear();
            DesertWater.Release();
        }

        void LateUpdate()
        {
            if (mapView == null || runner == null || runner.Match == null) return;
            var roads = mapView.Roads;
            if (roads == null) return;
            if (roads != builtRoads) Rebuild(roads);
            else if (builtWater != DesertWater.Version && zones != null && groundMat != null) Rebake();
            if (sky != null)
            {
                var cam = Camera.main;
                if (cam != null) sky.position = cam.transform.position;
            }
        }

        /// <summary>Builds everything for the map view's current map now (tests call it to rebuild at a forced level).</summary>
        public void Rebuild() { if (mapView != null && mapView.Roads != null) Rebuild(mapView.Roads); }

        void Rebuild(Vector2[] roads)
        {
            Clear();
            builtRoads = roads;
            var m = runner.Match;
            var art = ViewArt.Require();
            var tune = TerrainDetail.Tuning;
            var tuning = TerrainTuning.Current;
            var wind = tuning.Wind;
            zones = new DesertZones(m, MapView.Border, runner.Seed, roads, WallLine(m));

            var groundShader = tune.groundShader ? Resources.Load<Shader>("DesertGround") : null;
            GroundDressed = false;
            if (groundShader != null && groundShader.isSupported)
            {
                var ground = Child("Ground");
                if (ground != null)
                {
                    var r = ground.GetComponent<MeshRenderer>();
                    var baseTex = r.sharedMaterial != null ? r.sharedMaterial.GetTexture("_BaseMap") : null;
                    groundMat = new Material(groundShader) { name = "Desert ground (runtime)" };
                    owned.Add(groundMat);
                    groundMat.SetTexture("_BaseMap", baseTex);
                    groundMat.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
                    groundMat.SetVector("_WindDir", new Vector4(wind.x, wind.z, 0, 0));
                    MapLook.Of(m.State.Map).Apply(groundMat); // weather maps round: the layout's zone colours
                    GroundMaterials.Dress(groundMat, MapLook.Of(m.State.Map));
                    Bake(new Vector2(wind.x, wind.z));
                    Swap(r, groundMat);
                    GroundDressed = true;
                }
                var hills = Child("Hills");
                if (hills != null)
                {
                    var r = hills.GetComponent<MeshRenderer>();
                    var hillsMat = new Material(groundShader) { name = "Desert hills (runtime)" };
                    owned.Add(hillsMat);
                    if (r.sharedMaterial != null) hillsMat.SetTexture("_BaseMap", r.sharedMaterial.GetTexture("_BaseMap"));
                    hillsMat.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
                    hillsMat.SetVector("_WindDir", new Vector4(wind.x, wind.z, 0, 0));
                    hillsMat.SetFloat("_MaskMode", 1f);
                    MapLook.Of(m.State.Map).Apply(hillsMat);
                    GroundMaterials.Dress(hillsMat, MapLook.Of(m.State.Map));
                    Swap(r, hillsMat);
                }
            }
            else
            {
                // Map looks round: on the plain lit ground the hills beyond the map still take the layout's colour
                // (snow, ash, sea-grey, prairie gold) instead of the desert tile.
                var hillLook = MapLook.Of(m.State.Map);
                // Low graphics: the paint with the materials' colours only, for less than the plain lit shader costs.
                var lite = Resources.Load<Shader>("DesertGround");
                var plain = Child("Ground");
                if (lite != null && lite.isSupported && plain != null)
                {
                    var r = plain.GetComponent<MeshRenderer>();
                    var liteMat = new Material(lite) { name = "Ground, Low (runtime)" };
                    owned.Add(liteMat);
                    if (r.sharedMaterial != null) liteMat.SetTexture("_BaseMap", r.sharedMaterial.GetTexture("_BaseMap"));
                    GroundMaterials.Dress(liteMat, hillLook);
                    liteMat.EnableKeyword("_GROUND_LITE");
                    Swap(r, liteMat);
                }
                var hills = Child("Hills");
                if (hills != null)
                {
                    var r = hills.GetComponent<MeshRenderer>();
                    var hillsMat = new Material(art.Ground) { name = "Hills (runtime)" };
                    owned.Add(hillsMat);
                    if (hillLook.HillColor.a > 0f) hillsMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
                    else if (r.sharedMaterial != null) hillsMat.SetTexture("_BaseMap", r.sharedMaterial.GetTexture("_BaseMap"));
                    hillsMat.SetColor("_BaseColor", hillLook.HillColor.a > 0f ? hillLook.HillColor : Over(hillLook.Earth, Palette.Desert));
                    Swap(r, hillsMat);
                }
            }
            if (tune.water)
            {
                var stream = Child("Stream");
                if (stream != null) Swap(stream.GetComponent<MeshRenderer>(), DesertWater.Material);
            }

            var props = new DesertProps(zones, tune, runner.Seed);
            var forest = Forest.On(gameObject, art.ModelMaterial, "Detailed desert trees");
            if (forest != null) props.Grove = new Grove();
            props.Build();
            if (forest != null) foreach (var part in props.Grove.Split(16)) forest.Set(part.Key, part.Value);
            foreach (var kv in props.Meshes)
            {
                owned.Add(kv.Key);
                MeshObject(kv.Key.name, kv.Key, Flora.For(kv.Key, art.ModelMaterial), kv.Value ? ShadowCastingMode.On : ShadowCastingMode.Off);
            }
            if (props.Rock.Chunks.Count > 0)
            {
                // Rock round: cliffs, buttresses and rock groups, in the map's own stone.
                var rockMat = RockLook.Material(MapLook.Of(m.State.Map), art);
                owned.Add(rockMat);
                foreach (var chunk in props.Rock.Chunks)
                {
                    if (chunk.Value.Tris.Count == 0) continue;
                    var mesh = chunk.Value.ToMesh("Rock " + chunk.Key);
                    owned.Add(mesh);
                    var near = MeshObject(mesh.name, mesh, rockMat, ShadowCastingMode.On);
                    if (chunk.Value.Far == null || chunk.Value.Far.Tris.Count == 0) continue;
                    // Zoomed out, the same rock in a quarter of the triangles.
                    var coarse = chunk.Value.Far.ToMesh(mesh.name + " far");
                    owned.Add(coarse);
                    var far = MeshObject(coarse.name, coarse, rockMat, ShadowCastingMode.On);
                    var lod = near.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(0.5f, new Renderer[] { near.GetComponent<MeshRenderer>() }), new LOD(0f, new Renderer[] { far.GetComponent<MeshRenderer>() }) });
                    lod.RecalculateBounds();
                    // The change comes at about 44 units from the camera, whatever the piece's size.
                    float half = Mathf.Tan((Camera.main != null ? Camera.main.fieldOfView : 45f) * 0.5f * Mathf.Deg2Rad);
                    float at = Mathf.Clamp(lod.size * Mathf.Max(0.01f, QualitySettings.lodBias) / (2f * 44f * half), 0.05f, 0.98f);
                    lod.SetLODs(new[] { new LOD(at, new Renderer[] { near.GetComponent<MeshRenderer>() }), new LOD(0f, new Renderer[] { far.GetComponent<MeshRenderer>() }) });
                }
            }
            Rock = props.Rock;
            if (props.Sea != null)
            {
                // The sea beyond a shore map's edge, in the map's own water colour.
                var seaMat = DesertWater.Body(MapLook.Of(m.State.Map));
                if (seaMat == null)
                {
                    seaMat = new Material(art.Ground) { name = "Sea (runtime)" };
                    seaMat.SetColor("_BaseColor", MapLook.Of(m.State.Map).Water);
                    seaMat.SetFloat("_Smoothness", 0.85f);
                }
                owned.Add(seaMat);
                owned.Add(props.Sea);
                MeshObject("Sea beyond", props.Sea, seaMat, ShadowCastingMode.Off);
            }
            LandmarkCount = props.LandmarkCount;
            Fires.Clear();
            Fires.AddRange(props.Fires);
            PropCount = props.PropCount;
            SetPieceCount = props.SetPieceCount;
            Placed.Clear();
            Placed.AddRange(props.Placed);

            if (tune.mountains)
            {
                var mountains = DesertProps.Mountains(m.State.Map, MapView.Border, runner.Seed);
                owned.Add(mountains);
                MeshObject("Far mountains", mountains, art.ModelMaterial, ShadowCastingMode.Off);
            }
            if (tune.sky) BuildSky();
            Built?.Invoke();
        }

        // The tint that turns a texture of one mean colour into another (never brighter than the texture).
        static Color Over(Color want, Color have)
        {
            return new Color(Mathf.Min(1f, want.r / have.r), Mathf.Min(1f, want.g / have.g), Mathf.Min(1f, want.b / have.b), 1f);
        }

        void Bake(Vector2 wind)
        {
            water.Clear();
            DesertWater.Segments(water);
            builtWater = DesertWater.Version;
            if (zoneTex != null) Destroy(zoneTex);
            if (useTex != null) Destroy(useTex);
            zones.Bake(wind, water, out zoneTex, out useTex);
            groundMat.SetTexture("_ZoneMap", zoneTex);
            groundMat.SetTexture("_UseMap", useTex);
            groundMat.SetFloat("_MaskTexel", 1f / zoneTex.width);
        }

        void Rebake()
        {
            var wind = TerrainTuning.Current.Wind;
            Bake(new Vector2(wind.x, wind.z));
        }

        void BuildSky()
        {
            var shader = Resources.Load<Shader>("DesertSky");
            if (shader == null || !shader.isSupported) return;
            var mat = new Material(shader) { name = "Desert sky (runtime)" };
            mat.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
            mat.SetColor("_Horizon", RenderSettings.fogColor);
            owned.Add(mat);
            var mesh = Dome(24, 12);
            owned.Add(mesh);
            var go = MeshObject("Sky", mesh, mat, ShadowCastingMode.Off);
            go.GetComponent<MeshRenderer>().receiveShadows = false;
            go.transform.localScale = Vector3.one * 330f;
            sky = go.transform;
        }

        // A unit sphere with its faces pointing out (the sky shader culls front faces, so it is seen from inside).
        static Mesh Dome(int sides, int rings)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float p = Mathf.PI * r / rings - Mathf.PI * 0.5f;
                for (int i = 0; i <= sides; i++)
                {
                    float a = Mathf.PI * 2f * i / sides;
                    verts.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Sin(a) * Mathf.Cos(p)));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a = r * (sides + 1) + i, b = a + sides + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            var mesh = new Mesh { name = "Sky dome" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            return mesh;
        }

        Transform Child(string name)
        {
            return mapView != null ? mapView.transform.Find(name) : null;
        }

        // The Town Walls' preset lines, kept clear like the map view keeps them clear of trees.
        internal static HashSet<long> WallLine(Match m)
        {
            var set = new HashSet<long>();
            var s = m.State;
            if (!FortSystem.Active(s, m.Defs)) return set;
            for (int p = 0; p < s.Map.TownHalls.Length; p++)
                foreach (var kv in BotWalls.TownWallOutline(s, m.Defs, p)) set.Add(((long)kv.Key.X << 32) | (uint)kv.Key.Y);
            return set;
        }

        void Swap(Renderer r, Material m)
        {
            swapped.Add(new KeyValuePair<Renderer, Material>(r, r.sharedMaterial));
            r.sharedMaterial = m;
        }

        void Clear()
        {
            for (int i = 0; i < swapped.Count; i++)
                if (swapped[i].Key != null && swapped[i].Value != null) swapped[i].Key.sharedMaterial = swapped[i].Value;
            swapped.Clear();
            for (int i = 0; i < built.Count; i++) if (built[i] != null) Destroy(built[i]);
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            built.Clear();
            owned.Clear();
            if (zoneTex != null) Destroy(zoneTex);
            if (useTex != null) Destroy(useTex);
            zoneTex = useTex = null;
            groundMat = null;
            sky = null;
            GroundDressed = false;
        }

        GameObject MeshObject(string name, Mesh mesh, Material mat, ShadowCastingMode shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            built.Add(go);
            return go;
        }
    }
}
