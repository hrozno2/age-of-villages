using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The Badlands railway on screen: rails and sleepers along the arroyo (raised on a trestle over the Thunderbird's
    /// hollow), crossing signals at the lanes that flash through the warning and the run, a low-poly locomotive with
    /// cars and smoke that follows the sim's train, and a "Train coming" toast. Adds itself to the scene's MatchRunner.
    /// Purely visual: it only reads the match.
    /// </summary>
    public sealed class TrainView : MonoBehaviour
    {
        const float RailGauge = 0.7f, SleeperStep = 0.75f, TrestleHeight = 1.4f, TrestleRamp = 3f;
        const float ToastSeconds = 4f;
        const int Cars = 3;

        MatchRunner runner;
        readonly List<Object> owned = new List<Object>();
        readonly List<GameObject> built = new List<GameObject>();
        readonly List<Vector3> lamps = new List<Vector3>();
        Transform[] cars;
        float[] carOffsets;
        ParticleSystem smoke;
        QuadBatch glow;
        Camera cam;
        int builtSeed = int.MinValue;
        MapDef builtMap; // a load can swap in another map on the same seed
        TrainPhase shownPhase;
        Label toast;
        float toastUntil;

        /// <summary>Whether the crossing lights flash now (warning or run), for tests.</summary>
        public bool SignalsOn { get; private set; }

        /// <summary>The locomotive's object while the match has a train, else null.</summary>
        public Transform Locomotive { get { return cars != null && cars.Length > 0 ? cars[0] : null; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { Attach(); }

        static void Attach()
        {
            var runner = FindAnyObjectByType<MatchRunner>();
            if (runner != null && runner.GetComponent<TrainView>() == null) runner.gameObject.AddComponent<TrainView>();
        }

        void Awake() { runner = GetComponent<MatchRunner>(); }

        void OnEnable() { if (runner != null) runner.MatchStarted += Rebuild; }

        void OnDisable() { if (runner != null) runner.MatchStarted -= Rebuild; }

        void Start() { Rebuild(); }

        void OnDestroy() { Clear(); }

        void Clear()
        {
            foreach (var g in built) if (g != null) Destroy(g);
            foreach (var o in owned) if (o != null) Destroy(o);
            built.Clear(); owned.Clear(); lamps.Clear();
            cars = null; smoke = null; glow = null;
        }

        void Rebuild()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            if (builtSeed == runner.Seed && builtMap == m.State.Map && built.Count > 0) return;
            Clear();
            builtSeed = runner.Seed;
            builtMap = m.State.Map;
            shownPhase = m.State.Lane.Train.Phase;
            if (!TrainSystem.Active(m.State, m.Defs)) return;
            var art = ViewArt.Require();
            BuildTrack(m, art);
            BuildTrain(m, art);
            var go = new GameObject("Train signals");
            go.transform.SetParent(transform, false);
            built.Add(go);
            glow = new QuadBatch("Signal lights", go.transform, art.SoftGlow);
        }

        // Height of the rails at this distance along the track: up on the trestle over the Thunderbird's hollow.
        static float Height(MatchState s, GameDefs d, float along)
        {
            float half = d.train.trestleHalfLength / (float)Geo.Tile, best = 0f;
            if (half <= 0f) return 0f;
            for (int c = 0; c < s.Lane.Camps.Length; c++)
            {
                if (!Camps.IsBoss(s, d, c)) continue;
                TrainSystem.Project(s, Camps.Centre(s, c), out long at, out _);
                float dist = Mathf.Abs(along - at / (float)Geo.Tile);
                best = Mathf.Max(best, Mathf.Clamp01((half - dist) / TrestleRamp));
            }
            return best * TrestleHeight;
        }

        static Vector3 At(MatchState s, float alongTiles, float acrossTiles, float y)
        {
            var p = WorldSpace.FromMilli(TrainSystem.PointAt(s, (long)(alongTiles * Geo.Tile), (long)(acrossTiles * Geo.Tile)));
            p.y = y;
            return p;
        }

        void BuildTrack(Match m, ViewArt art)
        {
            var s = m.State; var d = m.Defs;
            float len = TrainSystem.Length(s) / (float)Geo.Tile;
            var kit = new MeshKit();
            var dir = (WorldSpace.FromMilli(TrainSystem.TrackEnd(s)) - WorldSpace.FromMilli(TrainSystem.TrackStart(s))).normalized;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            for (float a = 0.3f; a < len; a += SleeperStep)
            {
                float h = Height(s, d, a);
                var c = At(s, a, 0f, h + 0.02f);
                kit.Push(c, yaw);
                kit.Block(Vector3.zero, new Vector3(RailGauge * 2.1f, 0.08f, 0.22f), Swatch.TimberDark);
                kit.Pop();
                // Trestle bents: timber legs down to the ground under the raised part.
                if (h > 0.2f && Mathf.Repeat(a, SleeperStep * 3f) < SleeperStep)
                {
                    kit.Beam(At(s, a, -1.0f, 0f), At(s, a, -RailGauge, h), 0.12f, Swatch.Timber);
                    kit.Beam(At(s, a, 1.0f, 0f), At(s, a, RailGauge, h), 0.12f, Swatch.Timber);
                    kit.Beam(At(s, a, -0.8f, h * 0.45f), At(s, a, 0.8f, h * 0.45f), 0.08f, Swatch.Timber);
                }
            }
            const float seg = 2f;
            for (float a = 0f; a < len; a += seg)
            {
                float b = Mathf.Min(len, a + seg);
                for (int side = -1; side <= 1; side += 2)
                    kit.Beam(At(s, a, side * RailGauge * 0.5f, Height(s, d, a) + 0.1f), At(s, b, side * RailGauge * 0.5f, Height(s, d, b) + 0.1f), 0.07f, Swatch.Iron);
            }
            // Crossing signals: a crossbuck post on each side of each lane crossing, lamps lit by Update.
            float off = d.train.halfWidth / (float)Geo.Tile + 1.3f;
            foreach (var x in TrainSystem.Crossings(s))
            {
                TrainSystem.Project(s, x, out long xa, out _);
                float along = xa / (float)Geo.Tile;
                for (int side = -1; side <= 1; side += 2)
                {
                    var foot = At(s, along + side * 2.4f, side * off, 0f);
                    kit.Beam(foot, foot + Vector3.up * 2.1f, 0.12f, Swatch.TimberDark);
                    var top = foot + Vector3.up * 1.85f;
                    kit.Push(top, yaw + 45f);
                    kit.Block(new Vector3(0, -0.05f, 0), new Vector3(0.9f, 0.1f, 0.05f), Swatch.Paint);
                    kit.Pop();
                    kit.Push(top, yaw - 45f);
                    kit.Block(new Vector3(0, -0.05f, 0), new Vector3(0.9f, 0.1f, 0.05f), Swatch.Paint);
                    kit.Pop();
                    var right = Vector3.Cross(Vector3.up, dir) * 0.22f;
                    lamps.Add(foot + Vector3.up * 1.4f - right);
                    lamps.Add(foot + Vector3.up * 1.4f + right);
                }
            }
            var mesh = kit.ToMesh("Railway");
            owned.Add(mesh);
            MeshObject("Railway", mesh, art.ModelMaterial, ShadowCastingMode.On, transform);
        }

        void BuildTrain(Match m, ViewArt art)
        {
            var kit = new MeshKit();
            // The locomotive, built along +z: boiler, smokestack, cab, cow-catcher, wheels.
            kit.Block(new Vector3(0, 0.25f, 0), new Vector3(1.0f, 0.15f, 3.2f), Swatch.Iron);
            kit.Push(Matrix4x4.TRS(new Vector3(0, 0.95f, 0.35f), Quaternion.Euler(90f, 0f, 0f), Vector3.one));
            kit.Cylinder(new Vector3(0, -1.1f, 0), 0.48f, 0.48f, 2.2f, 8, Swatch.FeltBlack, Swatch.Brass);
            kit.Pop();
            kit.Cylinder(new Vector3(0, 1.35f, 1.15f), 0.16f, 0.3f, 0.75f, 8, Swatch.FeltBlack, Swatch.Iron);
            kit.Blob(new Vector3(0, 1.45f, 0.35f), new Vector3(0.18f, 0.16f, 0.18f), 6, 3, Swatch.Brass);
            kit.Block(new Vector3(0, 0.4f, -1.05f), new Vector3(1.1f, 1.45f, 1.0f), Swatch.TeamRedDark);
            kit.Block(new Vector3(0, 1.85f, -1.05f), new Vector3(1.25f, 0.1f, 1.2f), Swatch.TimberDark);
            kit.Taper(new Vector3(0, 0.12f, 1.75f), new Vector2(1.0f, 0.6f), new Vector2(0.2f, 0.1f), 0.45f, Swatch.Iron, Swatch.Iron, new Vector2(0f, -0.2f));
            for (int i = 0; i < 3; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = -0.9f + i * 0.9f;
                    kit.Push(Matrix4x4.TRS(new Vector3(side * 0.5f, 0.32f, z), Quaternion.Euler(0f, 0f, 90f), Vector3.one));
                    kit.Cylinder(new Vector3(0, -0.06f, 0), 0.3f, 0.3f, 0.12f, 8, Swatch.TeamRed, Swatch.Iron);
                    kit.Pop();
                }
            var loco = kit.ToMesh("Locomotive");
            owned.Add(loco);

            kit.Clear();
            // A boxcar: plank body, roof, wheels.
            kit.Block(new Vector3(0, 0.3f, 0), new Vector3(1.05f, 1.15f, 2.4f), Swatch.Plank, Swatch.Shingle);
            kit.Block(new Vector3(0, 1.45f, 0), new Vector3(1.2f, 0.08f, 2.5f), Swatch.TimberDark);
            kit.Block(new Vector3(0, 0.55f, 0), new Vector3(1.08f, 0.6f, 0.9f), Swatch.Weathered);
            for (int i = 0; i < 2; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    kit.Push(Matrix4x4.TRS(new Vector3(side * 0.5f, 0.28f, i == 0 ? -0.8f : 0.8f), Quaternion.Euler(0f, 0f, 90f), Vector3.one));
                    kit.Cylinder(new Vector3(0, -0.06f, 0), 0.26f, 0.26f, 0.12f, 8, Swatch.Iron, Swatch.Iron);
                    kit.Pop();
                }
            var car = kit.ToMesh("Boxcar");
            owned.Add(car);

            var root = new GameObject("Train");
            root.transform.SetParent(transform, false);
            built.Add(root);
            cars = new Transform[Cars + 1];
            carOffsets = new float[Cars + 1];
            float length = m.Defs.train.length / (float)Geo.Tile;
            float step = length / (Cars + 1);
            for (int i = 0; i <= Cars; i++)
            {
                var go = MeshObject(i == 0 ? "Locomotive" : "Car " + i, i == 0 ? loco : car, art.ModelMaterial, ShadowCastingMode.On, root.transform);
                cars[i] = go.transform;
                carOffsets[i] = step * (i + 0.5f);
                go.SetActive(false);
            }
            smoke = Smoke(cars[0], art.Soft);
        }

        GameObject MeshObject(string name, Mesh mesh, Material mat, ShadowCastingMode shadows, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (parent == transform) built.Add(go);
            return go;
        }

        static ParticleSystem Smoke(Transform loco, Material soft)
        {
            var go = new GameObject("Smoke");
            go.transform.SetParent(loco, false);
            go.transform.localPosition = new Vector3(0f, 2.1f, 1.15f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            main.startLifetime = 2.2f;
            main.startSpeed = 0.8f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startColor = new Color(0.32f, 0.3f, 0.29f, 0.8f);
            main.gravityModifier = -0.05f;
            var emission = ps.emission;
            emission.rateOverTime = 28f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.1f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0.35f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = soft;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            if (builtSeed != runner.Seed || builtMap != m.State.Map) Rebuild();
            var s = m.State; var d = m.Defs;
            var t = s.Lane.Train;
            UpdateToast(t.Phase);
            if (cars == null) return;
            SignalsOn = t.Phase != TrainPhase.Idle;
            DrawLamps();
            bool running = TrainSystem.Body(s, d, out _, out _);
            if (running && !smoke.isPlaying) smoke.Play();
            else if (!running && smoke.isPlaying) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            float len = TrainSystem.Length(s) / (float)Geo.Tile;
            float front = (t.Front + (running && s.Winner == Winner.None ? d.train.speed * runner.TickAlpha : 0f)) / Geo.Tile;
            for (int i = 0; i < cars.Length; i++)
            {
                float fromStart = front - carOffsets[i];
                bool show = running && fromStart > -1f && fromStart < len + 1f;
                if (cars[i].gameObject.activeSelf != show) cars[i].gameObject.SetActive(show);
                if (!show) continue;
                float along = t.Dir > 0 ? fromStart : len - fromStart;
                float ahead = along + t.Dir * 0.6f, behind = along - t.Dir * 0.6f;
                var a = At(s, ahead, 0f, Height(s, d, ahead) + 0.1f);
                var b = At(s, behind, 0f, Height(s, d, behind) + 0.1f);
                cars[i].position = (a + b) * 0.5f;
                cars[i].rotation = Quaternion.LookRotation(a - b, Vector3.up);
            }
        }

        void DrawLamps()
        {
            glow.Begin();
            if (SignalsOn)
            {
                if (cam == null) cam = Camera.main;
                var right = cam != null ? cam.transform.right : Vector3.right;
                var up = cam != null ? cam.transform.up : Vector3.up;
                // The two lamps of each post take turns, twice a second.
                int phase = Mathf.FloorToInt(Time.time * 4f) & 1;
                var red = new Color32(255, 60, 30, 255);
                for (int i = 0; i < lamps.Count; i++)
                    if ((i & 1) == phase) glow.Billboard(lamps[i], right * 0.35f, up * 0.35f, red);
            }
            glow.End();
        }

        // "Train coming" through the HUD's toast line when a warning starts.
        void UpdateToast(TrainPhase phase)
        {
            if (phase == TrainPhase.Warning && shownPhase != TrainPhase.Warning) Say("Train coming! Clear the tracks");
            shownPhase = phase;
            if (toastUntil > 0f && Time.unscaledTime >= toastUntil && toast != null)
            {
                toastUntil = 0f;
                toast.AddToClassList("hidden");
            }
        }

        void Say(string text)
        {
            if (toast == null)
            {
                var doc = FindAnyObjectByType<UIDocument>();
                toast = doc != null && doc.rootVisualElement != null ? doc.rootVisualElement.Q<Label>("hero-toast") : null;
            }
            if (toast == null) return;
            toast.text = text;
            toast.RemoveFromClassList("hidden");
            toastUntil = Time.unscaledTime + ToastSeconds;
        }
    }
}
