using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The fog of war: what the side on this screen sees, asked of the rules-side <see cref="Sight"/> five times a
    /// second and a few eyes a frame, drawn as one flat quad over the ground (black and white where nobody of ours
    /// ever was, muted where somebody was, in full colour where somebody is), and the questions every other view puts before it draws
    /// something of the enemy's: <see cref="Sees(Vector3)"/>, <see cref="Seen"/>, <see cref="Hides"/>. A picture only:
    /// the match never hears of it. Off with the match setup's switch, in the tutorial, when the match is over and
    /// while a cutscene or replay plays; every question then answers "in sight". Added by <see cref="UnitViews"/> and
    /// <see cref="BuildingViews"/>, whichever wakes first, so it is ready before either makes a figure.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class FogOfWar : MonoBehaviour
    {
        /// <summary>Match ticks from one look round to the next.</summary>
        const int EveryTicks = 2;
        /// <summary>How long the picture takes to glide from one look to the next.</summary>
        const float GlideSeconds = 0.22f;
        /// <summary>Eyes looked through in one frame.</summary>
        const int EyesPerFrame = 48;
        /// <summary>How far the dark reaches past the map's edge, in tiles.</summary>
        const float Margin = 160f;

        /// <summary>Tests and tools: fog on or off whatever the match setup says; null follows the setup.</summary>
        public static bool? Force;

        /// <summary>A training mission that wants the fog sets this true before its match starts; otherwise a mission
        /// (<see cref="Mission"/>) plays without.</summary>
        public static bool MissionAsks;

        /// <summary>Set true by whoever starts a training mission, false again after it.</summary>
        public static bool Mission;

        static FogOfWar current;

        /// <summary>Whether there is fog now. False: everything is in sight.</summary>
        public static bool On { get { return current != null && current.on; } }

        /// <summary>The fog went on or off (a cutscene began, the match ended).</summary>
        public static event System.Action Changed;

        MatchRunner runner;
        SightDefs numbers;
        Sight sight;
        SightMap map;
        Match match;
        int viewer, lookedTick;
        bool wanted, on;
        Texture2D picture;
        byte[] dark;
        Material material;
        MeshRenderer sheet;
        Mesh mesh;
        float shownAt;
        readonly HashSet<int> noted = new HashSet<int>();
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        static readonly int SightId = Shader.PropertyToID("_FogSight"), MapId = Shader.PropertyToID("_FogSightMap"), CopyId = Shader.PropertyToID("_FogSceneCopy");
        static readonly int LowId = Shader.PropertyToID("_FogNeutralLow"), MidId = Shader.PropertyToID("_FogNeutralMid"), HighId = Shader.PropertyToID("_FogNeutralHigh");

        /// <summary>Milliseconds the fog took last frame, and the bytes it allocated (should stay 0).</summary>
        public double LastMs { get; private set; }
        public long LastBytes { get; private set; }
        /// <summary>Looks finished in this match.</summary>
        public int Looks { get { return map != null ? map.Passes : 0; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Force = null; MissionAsks = Mission = false; current = null; Changed = null; loaded = null; Found.Clear(); }

        /// <summary>Puts the fog on the match's object if it is not there yet.</summary>
        public static void AddTo(GameObject go) { if (go.GetComponent<FogOfWar>() == null) go.AddComponent<FogOfWar>(); }

        public static FogOfWar Current { get { return current; } }

        void Awake() { runner = GetComponent<MatchRunner>(); }

        void OnEnable() { current = this; if (runner != null) runner.MatchStarted += Begin; }

        void OnDisable()
        {
            if (runner != null) runner.MatchStarted -= Begin;
            if (current == this) current = null;
            Shader.SetGlobalVector(MapId, Vector4.zero); // no fog where there is no match
        }

        void OnDestroy()
        {
            if (picture != null) Destroy(picture);
            if (material != null) Destroy(material);
            if (mesh != null) Destroy(mesh);
        }

        // ---------------- the questions ----------------

        /// <summary>Whether the viewer sees this spot on the ground now.</summary>
        public static bool Sees(Vector3 at) { return !On || current.map.Sees(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z)); }

        /// <summary>Whether the viewer sees this spot now or saw it before.</summary>
        public static bool Seen(Vector3 at) { return !On || current.map.Seen(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z)); }

        /// <summary>Whether something of this owner's standing here is out of the viewer's sight. One's own never is.</summary>
        public static bool Hides(int owner, Vector3 at) { return On && !HudArt.Friend(owner, current.viewer) && !Sees(at); }

        /// <summary>The same for something at a sim position.</summary>
        public static bool Hides(int owner, Vec2i at) { return On && !HudArt.Friend(owner, current.viewer) && !Sees(WorldSpace.FromMilli(at)); }

        /// <summary>Whether this living hero is an enemy out of sight (the fallen are told to everybody).</summary>
        public static bool HidesHero(MatchState s, HeroState h)
        {
            if (!On || h == null || HudArt.Friend(h.Owner, current.viewer)) return false;
            var u = HeroSystem.HeroUnit(s, h);
            return u != null && Hides(h.Owner, u.Pos);
        }

        /// <summary>Whether this building is one of the viewer's own, a Glacian mouth (everybody sees those) or any of its footprint is in sight.</summary>
        public static bool SeesBuilding(Building b, BuildingDef def) { return !On || HudArt.Friend(b.Owner, current.viewer) || def.id == "gallerymouth" || SeesAny(b.Origin, def.width, def.height); }

        /// <summary>Whether any of this footprint is in sight.</summary>
        public static bool SeesAny(TilePos origin, int width, int height)
        {
            if (!On) return true;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (current.map.Sees(origin.X + x, origin.Y + y)) return true;
            return false;
        }

        /// <summary>Whether any of the ground under a model of this footprint (in tiles, centred here) is in sight.</summary>
        public static bool SeesAny(Vector3 centre, Vector2 footprint)
        {
            return SeesAny(new TilePos(Mathf.RoundToInt(centre.x - footprint.x * 0.5f), Mathf.RoundToInt(centre.z - footprint.y * 0.5f)),
                Mathf.Max(1, Mathf.RoundToInt(footprint.x)), Mathf.Max(1, Mathf.RoundToInt(footprint.y)));
        }

        /// <summary>Whether the viewer has had this spot in sight since it was first asked about (a crater, a new
        /// tree): for what changes on the ground and then stays.</summary>
        public static bool Remembers(TilePos at)
        {
            if (!On) return true;
            int key = at.Y * current.map.Width + at.X;
            if (current.noted.Contains(key)) return true;
            if (!current.map.Sees(at.X, at.Y)) return false;
            current.noted.Add(key);
            return true;
        }

        /// <summary>Counts up about once a second while there is fog: what is drawn over the enemy's ground only when
        /// something changes looks again when this does. 0 without fog.</summary>
        public static int Slow { get { return On ? 1 + current.map.Passes / 5 : 0; } }

        /// <summary>For the minimap: how much of the land's black and white lies over each tile, row by row from tile
        /// (0,0): 255 never seen, <see cref="DarkBefore"/> seen before, 0 in sight. Changes with every look
        /// (<see cref="Looks"/>); null before the first.</summary>
        public static byte[] Dark { get { return current != null ? current.dark : null; } }
        public const int DarkBefore = 140;

        // ---------------- in a save ----------------

        /// <summary>The buildings the viewer has had in sight in this match, by id (kept by <see cref="BuildingViews"/>).</summary>
        public static readonly HashSet<int> Found = new HashSet<int>();

        // The save just loaded, until the match in it begins.
        static SaveFile loaded;

        /// <summary>Puts into a save what the viewer has seen: the land, the buildings on it, craters and new trees.</summary>
        public static void Write(SaveFile save)
        {
            if (current == null || !current.wanted) return;
            var packed = new MemoryStream();
            using (var zip = new DeflateStream(packed, System.IO.Compression.CompressionLevel.Fastest)) zip.Write(current.map.Ever, 0, current.map.Ever.Length);
            save.Extras["explored"] = System.Convert.ToBase64String(packed.ToArray());
            save.Extras["found"] = string.Join(",", Found);
            save.Extras["noted"] = string.Join(",", current.noted);
        }

        /// <summary>The match in this save is about to begin: it remembers what was seen before.</summary>
        public static void Read(SaveFile save) { loaded = save; }

        void Recall(SaveFile save)
        {
            string explored = save.Extra("explored");
            if (explored == null) return; // saved without fog, or by an older game
            try
            {
                var land = new MemoryStream();
                using (var zip = new DeflateStream(new MemoryStream(System.Convert.FromBase64String(explored)), CompressionMode.Decompress)) zip.CopyTo(land);
                if (land.Length == map.Ever.Length) land.ToArray().CopyTo(map.Ever, 0);
            }
            catch (System.Exception e) { Debug.LogWarning("The explored land of this save can't be read: " + e.Message); }
            Ids(save.Extra("found"), Found);
            Ids(save.Extra("noted"), noted);
        }

        static void Ids(string text, HashSet<int> into)
        {
            foreach (var id in (text ?? "").Split(',')) if (int.TryParse(id, out int n)) into.Add(n);
        }

        // ---------------- the looking ----------------

        bool Wanted(Match m)
        {
            if (m == null || m.State.Winner != Winner.None) return false;
            if (Force.HasValue) return Force.Value;
            if (MatchLaunch.Tutorial || (Mission && !MissionAsks)) return false;
            if (LanGame.Playing && LanGame.Setup != null) return !LanGame.Setup.FogOff;
            var setup = SkirmishSetup.Last;
            return setup == null || setup.FogOfWar;
        }

        // A cutscene or a replay that holds the match. Over a running match (a map event, the duel, LAN) the fog stays.
        static bool SceneOn
        {
            get
            {
                var cine = CineDirector.Current;
                return cine != null && cine.Playing && current != null && (current.runner.Paused || current.runner.Match.State.Winner != Winner.None);
            }
        }

        // A new match (or a load: with what its save remembers): a whole look at once, before the other views make their figures.
        void Begin()
        {
            match = runner.Match;
            if (match == null) return;
            viewer = runner.HumanPlayer;
            var s = match.State;
            if (!Ready()) return;
            if (map == null || map.Width != s.Map.Width || map.Height != s.Map.Height)
            {
                map = new SightMap(s.Map.Width, s.Map.Height);
                MakePicture();
            }
            map.Clear();
            noted.Clear();
            Found.Clear();
            if (loaded != null) Recall(loaded);
            loaded = null;
            Look();
            wanted = Wanted(match);
            Turn(wanted && !SceneOn);
        }

        // The eyes for this match's defs; made again when a match put buildings of its own into them.
        bool Ready()
        {
            if (sight != null && sight.Fits(match.Defs)) return true;
            if (numbers == null) numbers = JsonUtility.FromJson<SightDefs>(Resources.Load<TextAsset>("sight").text);
            var wrong = SightDefs.Validate(numbers, match.Defs);
            if (wrong.Count > 0) { Debug.LogError("sight.json: " + string.Join("; ", wrong)); enabled = false; return false; }
            sight = new Sight(numbers, match.Defs);
            return true;
        }

        void Look()
        {
            if (!Ready()) return;
            lookedTick = match.State.Tick;
            map.All(sight, match.State, viewer);
            Paint(true);
        }

        void Turn(bool to)
        {
            if (sheet != null && sheet.enabled != to) sheet.enabled = to;
            if (on == to) return;
            on = to;
            SetGlobals();
            Changed?.Invoke();
        }

        void Update()
        {
            clock.Restart();
            long bytes = System.GC.GetAllocatedBytesForCurrentThread();
            Run();
            LastBytes = System.GC.GetAllocatedBytesForCurrentThread() - bytes;
            LastMs = clock.Elapsed.TotalMilliseconds;
        }

        void Run()
        {
            if (runner == null || map == null || runner.Match == null) return;
            if (match != runner.Match) return; // a load swapped it in this frame: MatchStarted follows
            if (viewer != runner.HumanPlayer) { Begin(); return; }
            wanted = Wanted(match);
            bool to = wanted && !SceneOn;
            if (to && !on && match.State.Tick != lookedTick) Look(); // back from a cutscene: not a stale picture
            if (to != on) Turn(to);
            if (!wanted) return;
            if (!map.Busy && match.State.Tick - lookedTick >= EveryTicks)
            {
                lookedTick = match.State.Tick;
                if (!Ready()) return;
                map.Begin(sight, match.State, viewer);
            }
            if (map.Busy && map.Step(EyesPerFrame)) Paint(false);
            if (on) SetGlobals();
        }

        void SetGlobals()
        {
            Shader.SetGlobalVector(MapId, new Vector4(1f / map.Width, 1f / map.Height, Glide, on ? 1f : 0f));
        }

        float Glide { get { return Mathf.Clamp01((Time.unscaledTime - shownAt) / GlideSeconds); } }

        // ---------------- the picture ----------------

        void MakePicture()
        {
            if (picture != null) Destroy(picture);
            picture = new Texture2D(map.Width, map.Height, TextureFormat.RGBA32, false, true) { name = "Fog of war", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            dark = new byte[map.Width * map.Height];
            if (material == null) material = new Material(Resources.Load<Shader>("FogOfWar")) { name = "Fog of war" };
            Shader.SetGlobalTexture(SightId, picture);
            foreach (int id in new[] { LowId, MidId, HighId }) Shader.SetGlobalVector(id, Vector4.one); // until Neutral knows the grade
            var pipe = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            Shader.SetGlobalFloat(CopyId, pipe == null || pipe.supportsCameraOpaqueTexture ? 1f : 0f);
            if (sheet == null)
            {
                var go = new GameObject("Fog of war");
                go.transform.SetParent(transform, false);
                mesh = new Mesh { name = "Fog of war" };
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                sheet = go.AddComponent<MeshRenderer>();
                sheet.sharedMaterial = material;
                sheet.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sheet.receiveShadows = false;
                sheet.enabled = false;
            }
            float x1 = map.Width + Margin, z1 = map.Height + Margin;
            mesh.Clear();
            mesh.SetVertices(new List<Vector3> { new Vector3(-Margin, 0f, -Margin), new Vector3(-Margin, 0f, z1), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, -Margin) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        }

        // Puts a finished look into the textures: what showed becomes where the glide starts from.
        void Paint(bool atOnce)
        {
            byte[] now = map.Now, ever = map.Ever;
            int k = atOnce ? 256 : (int)(Glide * 256f);
            var px = picture.GetRawTextureData<Color32>();
            for (int i = 0; i < now.Length; i++)
            {
                var c = px[i];
                byte n = now[i], e = ever[i];
                c.r = atOnce ? n : (byte)(c.r + ((c.g - c.r) * k >> 8));
                c.b = atOnce ? e : (byte)(c.b + ((c.a - c.b) * k >> 8));
                c.g = n; c.a = e;
                px[i] = c;
                // The same soft line as on the ground.
                dark[i] = (byte)((255 - (255 - DarkBefore) * Ramp(e) / 255) * (255 - Ramp(n)) / 255);
            }
            picture.Apply(false);
            Neutral();
            shownAt = Time.unscaledTime;
            if (atOnce) shownAt -= GlideSeconds;
        }

        // What the grade on the picture does to grey, taken the other way round, so that never seen land comes out black
        // and white whatever the hour, the weather or the map's own light: the pipeline's steps (the film curve, white balance,
        // contrast, filter, split toning, shadows and lights) are followed for a dark, a middling and a light grey.
        static void Neutral()
        {
            var stack = VolumeManager.instance.stack;
            // A new graphics level empties the grade until the next picture is drawn: what was worked out before still holds.
            if (stack == null || stack.GetComponent<ColorAdjustments>() == null) return;
            var adjust = stack.GetComponent<ColorAdjustments>();
            var balance = stack.GetComponent<WhiteBalance>();
            var tones = stack.GetComponent<ShadowsMidtonesHighlights>();
            var split = stack.GetComponent<SplitToning>();
            float exposure = Mathf.Pow(2f, adjust.postExposure.value), k = 1f + adjust.contrast.value * 0.01f;
            var f = adjust.colorFilter.value.linear;
            var filter = new Vector3(f.r, f.g, f.b);
            var eye = ColorUtils.ColorBalanceToLMSCoeffs(balance.temperature.value, balance.tint.value);
            var (dark, middle, bright) = ColorUtils.PrepareShadowsMidtonesHighlights(tones.shadows.value, tones.midtones.value, tones.highlights.value);
            var (splitDark, splitBright) = ColorUtils.PrepareSplitToning(split.shadows.value, split.highlights.value, split.balance.value);
            var limits = new Vector4(tones.shadowsStart.value, tones.shadowsEnd.value, tones.highlightsStart.value, tones.highlightsEnd.value);
            Vector4 low = Undo(0.015f), mid = Undo(0.12f), high = Undo(0.5f);
            low.w = exposure;

            Vector4 Undo(float grey)
            {
                var by = Vector3.one;
                for (int i = 0; i < 4; i++)
                {
                    var c = Graded(by * grey);
                    float g = Grey(c);
                    by = new Vector3(Fix(by.x, g, c.x), Fix(by.y, g, c.y), Fix(by.z, g, c.z));
                    by /= Mathf.Max(0.01f, Grey(by));
                }
                return by;
            }

            float Fix(float was, float g, float c) { return Mathf.Clamp(was * Mathf.Pow(g / Mathf.Max(1e-5f, c), 1f / Mathf.Max(0.2f, k)), 0.4f, 2.5f); }

            Vector3 Graded(Vector3 c)
            {
                c = new Vector3(Film(c.x), Film(c.y), Film(c.z));
                // White balance in the eye's cone response (the pipeline's own matrices).
                float l = (0.390405f * c.x + 0.549941f * c.y + 0.00892632f * c.z) * eye.x;
                float m = (0.0708416f * c.x + 0.963172f * c.y + 0.00135775f * c.z) * eye.y;
                float s = (0.0231082f * c.x + 0.128021f * c.y + 0.936245f * c.z) * eye.z;
                c = new Vector3(2.85847f * l - 1.62879f * m - 0.024891f * s, -0.210182f * l + 1.1582f * m + 0.000324281f * s, -0.041812f * l - 0.118169f * m + 1.06867f * s);
                c = new Vector3(Contrast(c.x) * filter.x, Contrast(c.y) * filter.y, Contrast(c.z) * filter.z);
                c = new Vector3(Mathf.Pow(c.x, 1f / 2.2f), Mathf.Pow(c.y, 1f / 2.2f), Mathf.Pow(c.z, 1f / 2.2f));
                float luma = Mathf.Clamp01(Grey(new Vector3(Mathf.Clamp01(c.x), Mathf.Clamp01(c.y), Mathf.Clamp01(c.z))) + splitDark.w);
                for (int i = 0; i < 3; i++)
                    c[i] = Mathf.Pow(Mathf.Max(0f, Soft(Soft(c[i], Mathf.Lerp(0.5f, splitDark[i], 1f - luma)), Mathf.Lerp(0.5f, splitBright[i], luma))), 2.2f);
                luma = Grey(c);
                float d = 1f - Step(limits.x, limits.y, luma), h = Step(limits.z, limits.w, luma);
                for (int i = 0; i < 3; i++) c[i] *= dark[i] * d + middle[i] * (1f - d - h) + bright[i] * h;
                return c;
            }

            float Contrast(float v) { return 0.18f * Mathf.Pow(Mathf.Max(1e-6f, v) / 0.18f, k); }
            Shader.SetGlobalVector(LowId, low);
            Shader.SetGlobalVector(MidId, mid);
            Shader.SetGlobalVector(HighId, high);
        }

        // The film curve (ACES), which comes before the grade: the pipeline grades in low dynamic range.
        static float Film(float v) { return Mathf.Max(0f, (v * (v + 0.0245786f) - 0.000090537f) / (v * (0.983729f * v + 0.432951f) + 0.238081f)); }
        static float Grey(Vector3 c) { return c.x * 0.2126f + c.y * 0.7152f + c.z * 0.0722f; }
        static float Step(float a, float b, float v) { v = Mathf.Clamp01((v - a) / Mathf.Max(1e-5f, b - a)); return v * v * (3f - 2f * v); }
        static float Soft(float c, float with)
        {
            return with < 0.5f ? 2f * c * with + c * c * (1f - 2f * with) : Mathf.Sqrt(c) * (2f * with - 1f) + 2f * c * (1f - with);
        }

        static int Ramp(int v) { v = (v - 77) * 2; return v < 0 ? 0 : v > 255 ? 255 : v; }
    }
}
