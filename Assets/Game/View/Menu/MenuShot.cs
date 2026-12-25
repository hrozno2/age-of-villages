using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The staged scene behind the main menu. By default a desert town at dusk or sundown (MenuShot.Town.cs): a main
    /// street of the match's own buildings with lit windows, chimney smoke and street lamps, farms, a water tower and a
    /// railway on the edge, mesas on the horizon, dust in the air, a few heroes in the street, and the camera drifting
    /// slowly over it all. The older close-up hero vignettes (a saloon street, a water tower, the railway or a canyon)
    /// remain for <see cref="ForcedScene"/>. Heroes, pose and light are drawn at random on every launch (not from any
    /// match seed). Everything is made in code; the Low graphics level drops the dust, the smoke and the outskirts.
    /// </summary>
    public sealed partial class MenuShot : MonoBehaviour
    {
        public enum Backdrop { Street, WaterTower, Railway, Canyon, Town }

        /// <summary>For screenshots: the next shot stages this backdrop instead of the town.</summary>
        public static Backdrop? ForcedScene;
        public enum TimeOfDay { Noon, Sundown, Dusk, Dawn }
        public enum Pose { Lone, Posse, Standoff }

        /// <summary>For screenshots and tests: the next shot uses this seed instead of a random one.</summary>
        public static int? ForcedSeed;

        public Backdrop Scene { get; private set; }
        public TimeOfDay Time { get; private set; }
        public Pose Stance { get; private set; }
        public readonly List<string> Heroes = new List<string>();

        /// <summary>The seed this shot was drawn from.</summary>
        public int ShotSeed { get; private set; }

        Camera cam;
        Light sun;
        Vector3 camBase, lookAt;
        float phase;
        readonly List<Object> owned = new List<Object>();
        readonly List<Transform> figures = new List<Transform>();
        GameObject stage;

        void Start()
        {
            int seed = ForcedSeed ?? System.Environment.TickCount ^ (int)(System.DateTime.Now.Ticks & 0x7fffffff);
            ForcedSeed = null;
            Build(seed);
        }

        void OnDestroy() { Clear(); GraphicsQuality.ReachShadows(0f); }

        void Clear()
        {
            if (stage != null) Destroy(stage);
            foreach (var o in owned) if (o != null) Destroy(o);
            owned.Clear(); figures.Clear(); Heroes.Clear();
            ClearLife();
        }

        /// <summary>Throws the current shot away and stages a new one from this seed.</summary>
        public void Build(int seed)
        {
            Clear();
            GraphicsQuality.ReachShadows(Low ? 46f : 62f); // the match's shadows end short of the title's middle ground
            ShotSeed = seed;
            looks = 0; rockMat = null;
            var rng = new System.Random(unchecked(seed * 486187739) ^ 0x5bd1e995); // spread neighbouring seeds
            cam = Camera.main;
            sun = FindSun();
            WorldGround.Use(null); // level ground, whatever map was played last
            stage = new GameObject("Hero shot");
            stage.transform.SetParent(transform, false);
            var art = ViewArt.Require();
            // Not the last match's people, build and seat.
            PlaceholderModels.SetRaces(null);
            PlaceholderModels.SetViewer(0);
            for (int p = 0; p < Sim.Sides.MaxSeats; p++) PlaceholderModels.SetBoardLook(p, null);

            rng.Next(4); // the old backdrop draw, kept so the rest of a seed's shot stays as it was
            var light = (TimeOfDay)rng.Next(4);
            Stance = (Pose)rng.Next(3);
            Scene = ForcedScene ?? Backdrop.Town;
            ForcedScene = null;
            Time = Scene == Backdrop.Town ? (rng.Next(3) == 0 ? TimeOfDay.Sundown : TimeOfDay.Dusk) : light;
            phase = (float)rng.NextDouble() * 100f;

            var ids = HeroIds();
            int a = rng.Next(ids.Count);
            int b = ids.Count > 1 ? (a + 1 + rng.Next(ids.Count - 1)) % ids.Count : a;
            Heroes.Add(ids[a]);
            if (Stance != Pose.Lone) Heroes.Add(ids[b]);

            // The fine (close-up) models on Medium and High, the plain ones on Low, as the graphics level says now.
            var keepDetail = TownLife.Forced;
            TownLife.Forced = GraphicsQuality.Current;
            try { Stage(art, rng); }
            finally { TownLife.Forced = keepDetail; }
        }

        void Stage(ViewArt art, System.Random rng)
        {
            Lighting(rng);
            if (Scene == Backdrop.Town)
            {
                TownMood();
                TownGround(art, rng);
                TownProps(art, rng);
                TownFigures(rng);
                Sky(art);
                TownFrame(rng);
                return;
            }
            Ground(art, rng);
            Props(art, rng);
            Figures(rng);
            Dust(art, new Vector3(0f, 0.4f, 2f), new Vector3(16f, 0.6f, 10f), 20f);
            Sky(art);
            Frame(rng);
            Grade();
        }

        static List<string> HeroIds()
        {
            var list = new List<string>();
            try
            {
                var d = DefsLoader.Load();
                if (d.heroes != null) foreach (var h in d.heroes) list.Add(h.id);
            }
            catch (System.Exception) { }
            if (list.Count == 0) list.Add(PlaceholderModels.MarshalId);
            return list;
        }

        static Light FindSun()
        {
            foreach (var l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional) return l;
            return null;
        }

        // ---------------- Light and sky ----------------

        Color skyTop, skyHorizon;
        UnityEngine.Light fill, rim;

        void Lighting(System.Random rng)
        {
            Color sunColour, ambSky, ambEq, ambGround, fog;
            float intensity, pitch;
            switch (Time)
            {
                case TimeOfDay.Noon:
                    sunColour = new Color(1f, 0.93f, 0.8f); intensity = 1.7f; pitch = 58f;
                    ambSky = new Color(0.6f, 0.68f, 0.78f); ambEq = new Color(0.72f, 0.62f, 0.5f); ambGround = new Color(0.38f, 0.3f, 0.22f);
                    fog = new Color(0.86f, 0.78f, 0.64f); skyTop = new Color(0.36f, 0.56f, 0.8f); skyHorizon = new Color(0.9f, 0.82f, 0.68f);
                    break;
                case TimeOfDay.Sundown:
                    sunColour = new Color(1f, 0.6f, 0.32f); intensity = 1.9f; pitch = 9f;
                    ambSky = new Color(0.5f, 0.42f, 0.5f); ambEq = new Color(0.7f, 0.44f, 0.3f); ambGround = new Color(0.26f, 0.17f, 0.12f);
                    fog = new Color(0.84f, 0.6f, 0.44f); skyTop = new Color(0.3f, 0.24f, 0.42f); skyHorizon = new Color(1f, 0.58f, 0.3f);
                    break;
                case TimeOfDay.Dusk:
                    sunColour = new Color(0.95f, 0.5f, 0.45f); intensity = 0.9f; pitch = 4f;
                    ambSky = new Color(0.34f, 0.36f, 0.56f); ambEq = new Color(0.46f, 0.36f, 0.44f); ambGround = new Color(0.16f, 0.13f, 0.14f);
                    fog = new Color(0.5f, 0.38f, 0.5f); skyTop = new Color(0.1f, 0.12f, 0.3f); skyHorizon = new Color(0.82f, 0.45f, 0.42f);
                    break;
                default:
                    sunColour = new Color(1f, 0.78f, 0.62f); intensity = 1.4f; pitch = 14f;
                    ambSky = new Color(0.55f, 0.6f, 0.74f); ambEq = new Color(0.78f, 0.6f, 0.58f); ambGround = new Color(0.3f, 0.24f, 0.22f);
                    fog = new Color(0.9f, 0.74f, 0.7f); skyTop = new Color(0.45f, 0.55f, 0.78f); skyHorizon = new Color(0.98f, 0.76f, 0.66f);
                    break;
            }
            // The sun stands behind the heroes and to one side, so they are rim-lit against the sky.
            float yaw = 180f + (rng.Next(2) == 0 ? -1f : 1f) * (35f + (float)rng.NextDouble() * 30f);
            if (sun != null)
            {
                sun.color = sunColour;
                sun.intensity = intensity;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 170f;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = skyHorizon;
            }

            // A fill from the front so faces are not black, and a strong rim from behind.
            fill = new GameObject("Fill light").AddComponent<UnityEngine.Light>();
            fill.transform.SetParent(stage.transform, false);
            fill.type = LightType.Directional;
            fill.color = Color.Lerp(ambSky, Color.white, 0.3f);
            fill.intensity = Time == TimeOfDay.Noon ? 0.25f : 0.45f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(18f, yaw + 180f + 25f, 0f);

            rim = new GameObject("Rim light").AddComponent<UnityEngine.Light>();
            rim.transform.SetParent(stage.transform, false);
            rim.type = LightType.Spot;
            rim.color = Color.Lerp(sunColour, Color.white, 0.2f);
            rim.intensity = 9f;
            rim.range = 9f;
            rim.spotAngle = 70f;
            rim.shadows = LightShadows.None;
            rim.transform.position = new Vector3(0.8f, 2.4f, 2.4f);
            rim.transform.LookAt(new Vector3(0.6f, 0.8f, 0f));
        }

        /// <summary>Toward the sun the eye sees (the light that falls may come from further round, as on a film set).</summary>
        Vector3 toSun = new Vector3(0.4f, 0.07f, 0.9f);

        void Sky(ViewArt art)
        {
            var shader = Resources.Load<Shader>("MenuSky");
            if (shader == null || !shader.isSupported) return; // the camera's background colour stands in
            if (Scene != Backdrop.Town && sun != null) toSun = -sun.transform.forward;
            var mat = new Material(shader) { name = "Menu sky (runtime)" };
            owned.Add(mat);
            mat.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
            mat.SetVector("_SunDir", toSun.normalized);
            bool dusk = Time == TimeOfDay.Dusk, noon = Time == TimeOfDay.Noon;
            mat.SetColor("_Zenith", dusk ? Rgb(0x35496E) : noon ? Rgb(0x4F7FB4) : Rgb(0x3E608C));
            mat.SetColor("_Upper", dusk ? Rgb(0x687099) : noon ? Rgb(0x8FB0CC) : Rgb(0x7F88AA));
            mat.SetColor("_Rose", dusk ? Rgb(0xC58C95) : noon ? Rgb(0xD8CDBB) : Rgb(0xD59A8C));
            mat.SetColor("_Gold", noon ? Rgb(0xF2E4C4) : Rgb(0xF5B566));
            mat.SetColor("_CloudLit", noon ? Rgb(0xFFF6E8) : Rgb(0xFFA47A));
            mat.SetColor("_CloudDark", dusk ? Rgb(0x565B80) : Rgb(0x666E8E));
            mat.SetFloat("_Clouds", noon ? 0.6f : 1f);
            const int sides = 32, rings = 10;
            const float radius = 520f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float el = Mathf.Lerp(-0.3f, 1.5f, r / (float)rings), az = s / (float)sides * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el)) * radius);
                }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int i = r * (sides + 1) + s, j = i + sides + 1;
                    tris.Add(i); tris.Add(i + 1); tris.Add(j);
                    tris.Add(i + 1); tris.Add(j + 1); tris.Add(j);
                }
            var mesh = new Mesh { name = "Menu sky" };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * radius * 2f);
            owned.Add(mesh);
            MeshObject("Sky", mesh, mat, false);
        }

        static Color Rgb(int v) { return new Color(((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f); }

        // A soft card in the picture (haze, a shaft of light, a glow): w by h, facing the camera's side.
        GameObject Card(string name, Vector3 at, Quaternion turn, float w, float h, Color c, Material mat)
        {
            var q = Quad(1f, c);
            owned.Add(q);
            var go = MeshObject(name, q, mat, false);
            go.transform.SetPositionAndRotation(at, turn);
            go.transform.localScale = new Vector3(w, h, 1f);
            return go;
        }

        static Mesh Quad(float size, Color c)
        {
            var m = new Mesh { name = "Glow quad" };
            float h = size * 0.5f;
            m.vertices = new[] { new Vector3(-h, -h, 0), new Vector3(h, -h, 0), new Vector3(h, h, 0), new Vector3(-h, h, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.colors = new[] { c, c, c, c };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            return m;
        }

        // ---------------- Ground and props ----------------

        void Ground(ViewArt art, System.Random rng)
        {
            DesertSheet(art, (x, z) => Mathf.Clamp01(1f - Mathf.Abs(z - 1.6f) / 1.4f) * (x > -32f && x < 28f ? 1f : 0f));
            var k = new MeshKit();
            for (int i = 0; i < 26; i++)
            {
                var at = new Vector3(-9f + (float)rng.NextDouble() * 18f, 0f, -2f + (float)rng.NextDouble() * 14f);
                if (Mathf.Abs(at.x - 0.5f) < 1.4f && at.z < 1.2f) continue;
                int pick = rng.Next(5);
                float yaw = (float)rng.NextDouble() * 360f;
                if (pick <= 2) PlaceholderModels.GrassTuft(k, at, yaw, 0.8f + (float)rng.NextDouble() * 0.6f, i, PlaceholderModels.Straw);
                else if (pick == 3) PlaceholderModels.Bush(k, at, yaw, 0.6f, i, PlaceholderModels.SageGrey);
                else if (at.z > 3f) PlaceholderModels.Cactus(k, at, yaw, 0.9f + (float)rng.NextDouble() * 0.6f, i);
            }
            Plants(k, "Ground", art);
            // Red cliffs on the horizon in every shot.
            Escarpment(art, rng, new Vector3(-90f, 0f, 90f), new Vector3(90f, 0f, 110f), Low ? 5 : 8, 22f, 700);
            Woods(art, rng, new Vector2(-40f, 14f), new Vector2(40f, 50f), Low ? 12 : 30, 1.2f, (x, z) => false, 9);
        }

        void Props(ViewArt art, System.Random rng)
        {
            var k = new MeshKit();
            switch (Scene)
            {
                case Backdrop.Street:
                    Building("saloon", new Vector3(-0.8f, 0f, 7f), 8f);
                    Building("house", new Vector3(3.6f, 0f, 8f), -12f);
                    Building("sheriff", new Vector3(-5.2f, 0f, 8f), 14f);
                    Building("smithy", new Vector3(7.6f, 0f, 10f), -20f);
                    Hitch(k, new Vector3(-1.4f, 0f, 3.6f));
                    Barrel(k, new Vector3(2.0f, 0f, 3.4f));
                    Barrel(k, new Vector3(2.5f, 0f, 3.9f));
                    break;
                case Backdrop.WaterTower:
                    PlaceholderModels.WaterTower(k, new Vector3(-1.2f, 0f, 6f), 15f, 3);
                    Building("windmill", new Vector3(4.5f, 0f, 9f), -30f);
                    Building("farm", new Vector3(-8f, 0f, 10f), 20f);
                    Fence(k, new Vector3(-6f, 0f, 3.2f), 9);
                    break;
                case Backdrop.Railway:
                    Railway(k, 4.2f);
                    Locomotive(k, new Vector3(3.6f, 0f, 4.2f));
                    Crossbuck(k, new Vector3(-1.7f, 0f, 2.9f));
                    Building("house", new Vector3(-1.2f, 0f, 9f), -10f);
                    Building("windmill", new Vector3(-5.5f, 0f, 11f), 15f);
                    break;
                default:
                    Escarpment(art, rng, new Vector3(-16f, 0f, 18f), new Vector3(16f, 0f, 22f), 4, 9f, 800);
                    for (int i = 0; i < 5; i++)
                        PlaceholderModels.Cactus(k, new Vector3(-6f + i * 2.8f, 0f, 4.5f + (float)rng.NextDouble() * 3f), (float)rng.NextDouble() * 360f, 1.3f, i);
                    Building("watchtower", new Vector3(4.2f, 0f, 6.5f), -15f);
                    break;
            }
            Add(k, "Props", art);
        }

        void Building(string id, Vector3 at, float yaw)
        {
            GameObject go;
            try { go = PlaceholderModels.Building(id, 0, FactionLook.Default, looks++); }
            catch (System.Exception) { return; }
            go.transform.SetParent(stage.transform, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var parts = go.GetComponent<ModelParts>();
            if (parts != null && parts.Glow != null) parts.Glow.SetActive(Time == TimeOfDay.Dusk);
            if (parts != null && parts.Smoke != null) foreach (var s in parts.Smoke) if (s != null) s.Play();
        }

        static void Hitch(MeshKit k, Vector3 at)
        {
            k.Beam(at + new Vector3(-0.8f, 0f, 0f), at + new Vector3(-0.8f, 0.7f, 0f), 0.08f, Swatch.TimberDark);
            k.Beam(at + new Vector3(0.8f, 0f, 0f), at + new Vector3(0.8f, 0.7f, 0f), 0.08f, Swatch.TimberDark);
            k.Beam(at + new Vector3(-0.9f, 0.68f, 0f), at + new Vector3(0.9f, 0.68f, 0f), 0.07f, Swatch.Timber);
        }

        static void Barrel(MeshKit k, Vector3 at)
        {
            k.Cylinder(at, 0.2f, 0.2f, 0.5f, 8, Swatch.Timber, Swatch.TimberDark);
            k.Cylinder(at + new Vector3(0, 0.12f, 0), 0.215f, 0.215f, 0.04f, 8, Swatch.Iron, Swatch.Iron);
            k.Cylinder(at + new Vector3(0, 0.36f, 0), 0.215f, 0.215f, 0.04f, 8, Swatch.Iron, Swatch.Iron);
        }

        static void Fence(MeshKit k, Vector3 from, int posts)
        {
            for (int i = 0; i < posts; i++)
            {
                var p = from + new Vector3(i * 1.4f, 0f, (i % 2) * 0.1f);
                k.Beam(p, p + Vector3.up * 0.7f, 0.07f, Swatch.Weathered);
                if (i + 1 < posts)
                {
                    var q = from + new Vector3((i + 1) * 1.4f, 0f, ((i + 1) % 2) * 0.1f);
                    k.Beam(p + Vector3.up * 0.55f, q + Vector3.up * 0.55f, 0.05f, Swatch.Weathered);
                    k.Beam(p + Vector3.up * 0.3f, q + Vector3.up * 0.3f, 0.05f, Swatch.Weathered);
                }
            }
        }

        static void WaterTower(MeshKit k, Vector3 at)
        {
            float leg = 3.2f;
            for (int i = 0; i < 4; i++)
            {
                float ax = (i % 2 == 0 ? -1f : 1f) * 0.9f, az = (i < 2 ? -1f : 1f) * 0.9f;
                k.Beam(at + new Vector3(ax * 1.15f, 0f, az * 1.15f), at + new Vector3(ax, leg, az), 0.14f, Swatch.TimberDark);
            }
            k.Beam(at + new Vector3(-1.05f, 1.4f, -1.05f), at + new Vector3(1.05f, 1.6f, -1.05f), 0.07f, Swatch.Timber);
            k.Beam(at + new Vector3(-1.05f, 1.6f, -1.05f), at + new Vector3(1.05f, 1.4f, -1.05f), 0.07f, Swatch.Timber);
            k.Block(at + new Vector3(0, leg, 0), new Vector3(2.3f, 0.12f, 2.3f), Swatch.TimberDark);
            k.Cylinder(at + new Vector3(0, leg + 0.12f, 0), 1.15f, 1.1f, 1.9f, 12, Swatch.Plank, Swatch.Plank);
            k.Cylinder(at + new Vector3(0, leg + 0.5f, 0), 1.17f, 1.17f, 0.06f, 12, Swatch.Iron, Swatch.Iron);
            k.Cylinder(at + new Vector3(0, leg + 1.5f, 0), 1.14f, 1.14f, 0.06f, 12, Swatch.Iron, Swatch.Iron);
            k.Cylinder(at + new Vector3(0, leg + 2.02f, 0), 1.25f, 0f, 0.9f, 12, Swatch.Shingle, Swatch.Shingle);
            k.Beam(at + new Vector3(0.6f, leg - 0.2f, -1.1f), at + new Vector3(0.6f, 0.2f, -1.6f), 0.08f, Swatch.Iron);
        }

        static void Railway(MeshKit k, float z, float reach = 30f, float y = 0f)
        {
            for (float x = -reach; x < reach; x += 0.75f)
                k.Block(new Vector3(x, y, z), new Vector3(0.22f, 0.08f, 1.5f), Swatch.TimberDark);
            for (int side = -1; side <= 1; side += 2)
                k.Beam(new Vector3(-reach, y + 0.12f, z + side * 0.35f), new Vector3(reach, y + 0.12f, z + side * 0.35f), 0.07f, Swatch.Iron);
        }

        static void Locomotive(MeshKit k, Vector3 at)
        {
            // The match's train shape, built across the shot (+x), parked on the line.
            k.Push(at, 90f);
            k.Block(new Vector3(0, 0.25f, 0), new Vector3(1.0f, 0.15f, 3.2f), Swatch.Iron);
            k.Push(Matrix4x4.TRS(new Vector3(0, 0.95f, 0.35f), Quaternion.Euler(90f, 0f, 0f), Vector3.one));
            k.Cylinder(new Vector3(0, -1.1f, 0), 0.48f, 0.48f, 2.2f, 10, Swatch.FeltBlack, Swatch.Brass);
            k.Pop();
            k.Cylinder(new Vector3(0, 1.35f, 1.15f), 0.16f, 0.3f, 0.75f, 8, Swatch.FeltBlack, Swatch.Iron);
            k.Blob(new Vector3(0, 1.45f, 0.35f), new Vector3(0.18f, 0.16f, 0.18f), 6, 3, Swatch.Brass);
            k.Block(new Vector3(0, 0.4f, -1.05f), new Vector3(1.1f, 1.45f, 1.0f), Swatch.TeamRedDark);
            k.Block(new Vector3(0, 1.85f, -1.05f), new Vector3(1.25f, 0.1f, 1.2f), Swatch.TimberDark);
            k.Taper(new Vector3(0, 0.12f, 1.75f), new Vector2(1.0f, 0.6f), new Vector2(0.2f, 0.1f), 0.45f, Swatch.Iron, Swatch.Iron, new Vector2(0f, -0.2f));
            for (int i = 0; i < 3; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    k.Push(Matrix4x4.TRS(new Vector3(side * 0.5f, 0.32f, -0.9f + i * 0.9f), Quaternion.Euler(0f, 0f, 90f), Vector3.one));
                    k.Cylinder(new Vector3(0, -0.06f, 0), 0.3f, 0.3f, 0.12f, 8, Swatch.TeamRed, Swatch.Iron);
                    k.Pop();
                }
            // A boxcar behind it.
            k.Block(new Vector3(0, 0.3f, -3.4f), new Vector3(1.05f, 1.15f, 2.4f), Swatch.Plank, Swatch.Shingle);
            k.Block(new Vector3(0, 1.45f, -3.4f), new Vector3(1.2f, 0.08f, 2.5f), Swatch.TimberDark);
            k.Pop();
        }

        static void Crossbuck(MeshKit k, Vector3 at)
        {
            k.Beam(at, at + Vector3.up * 2.1f, 0.12f, Swatch.TimberDark);
            var top = at + Vector3.up * 1.85f;
            k.Push(top, 45f); k.Block(new Vector3(0, -0.05f, 0), new Vector3(0.05f, 0.1f, 0.9f), Swatch.Paint); k.Pop();
            k.Push(top, -45f); k.Block(new Vector3(0, -0.05f, 0), new Vector3(0.05f, 0.1f, 0.9f), Swatch.Paint); k.Pop();
        }

        // ---------------- Heroes ----------------

        void Figures(System.Random rng)
        {
            // Hero one stands right of centre, three-quarters to the camera; the second beside or facing it.
            float lean = (float)(rng.NextDouble() - 0.5) * 6f;
            Figure(Heroes[0], 0, new Vector3(0.55f, 0f, 0f), 200f + (float)rng.NextDouble() * 25f, lean);
            if (Heroes.Count > 1)
            {
                if (Stance == Pose.Posse)
                    Figure(Heroes[1], 0, new Vector3(1.35f, 0f, 0.7f), 190f + (float)rng.NextDouble() * 20f, -lean);
                else
                    Figure(Heroes[1], 1, new Vector3(-1.3f, 0f, 3.4f), 130f + (float)rng.NextDouble() * 15f, 0f);
            }
        }

        void Figure(string id, int owner, Vector3 at, float yaw, float lean)
        {
            GameObject go;
            try { go = PlaceholderModels.Unit(id, owner); }
            catch (System.Exception) { return; }
            go.transform.SetParent(stage.transform, false);
            // A little into the ground, so the match's team ring at the feet does not read as a selection.
            go.transform.SetPositionAndRotation(at + Vector3.down * 0.04f, Quaternion.Euler(0f, yaw, lean));
            // No team marker under a hero in a picture: it reads as a selection.
            var marker = go.transform.Find("Marker");
            if (marker != null) marker.gameObject.SetActive(false);
            // Nor any glowing badge floating over one (the tinkerer's gem): a still has no markers.
            var fparts = go.GetComponent<ModelParts>();
            if (fparts != null && fparts.Glow != null) fparts.Glow.SetActive(false);
            figures.Add(go.transform);
        }

        // ---------------- Dust and camera ----------------

        ParticleSystem Dust(ViewArt art, Vector3 at, Vector3 box, float rate)
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(stage.transform, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.CeilToInt(rate * 11f);
            main.startLifetime = 9f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
            var dust = Color.Lerp(RenderSettings.fogColor, new Color(0.9f, 0.78f, 0.68f), 0.5f);
            dust.a = 0.12f;
            main.startColor = dust;
            main.prewarm = true;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            vel.y = new ParticleSystem.MinMaxCurve(0.0f, 0.08f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = art.Soft;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        void Frame(System.Random rng)
        {
            if (cam == null) return;
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            // Low, looking up at the heroes; the menu card sits on the left, the heroes on the right third.
            float side = (float)(rng.NextDouble() - 0.5) * 0.6f;
            camBase = new Vector3(-0.6f + side, 0.45f + (float)rng.NextDouble() * 0.25f, -5.8f);
            lookAt = new Vector3(-0.75f, 1.25f, 0.6f);
            Place(0f);
        }

        void Place(float t)
        {
            var drift = new Vector3(Mathf.Sin(t * 0.07f + phase) * 0.35f, Mathf.Sin(t * 0.05f + phase * 0.5f) * 0.06f, Mathf.Cos(t * 0.06f + phase) * 0.25f);
            cam.transform.position = camBase + drift;
            cam.transform.rotation = Quaternion.LookRotation(lookAt + drift * 0.3f - cam.transform.position);
        }

        void LateUpdate()
        {
            if (cam == null) return;
            float t = UnityEngine.Time.time;
            if (Scene == Backdrop.Town) { LiveOn(); return; }
            Place(t);
            // The heroes breathe: a tiny rise and fall, out of step.
            for (int i = 0; i < figures.Count; i++)
                if (figures[i] != null)
                    figures[i].localScale = new Vector3(1f, 1f + Mathf.Sin(t * 1.3f + i * 1.7f) * 0.008f, 1f);
        }

        // ---------------- Helpers ----------------

        void Add(MeshKit k, string name, ViewArt art)
        {
            var mesh = k.ToMesh(name);
            owned.Add(mesh);
            MeshObject(name, mesh, art.ModelMaterial, true);
        }

        GameObject MeshObject(string name, Mesh mesh, Material mat, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(stage.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = shadows;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }
    }
}
