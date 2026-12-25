using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hero portraits photographed from the heroes' own figures, in their people and side colours, the way a studio
    /// would: a long lens, a warm key light from the front left, a cool rim light from behind, the fine figure whatever
    /// the graphics level. One picture a frame, far under the map where no other camera looks, each kept once taken
    /// (on a clear background: the frame and its painted backdrop are the UI's). The wiki's buildings and soldiers are taken
    /// here as well, from above and on a piece of ground (<see cref="AskPlace"/>). Where nothing can be drawn (no
    /// graphics device) nothing is asked and the portraits keep their drawn icons.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class PortraitStudio
    {
        /// <summary>The sizes taken: the HUD's square faces, and the people screen's wide plates.</summary>
        public const int Small = 160, PlateWidth = 384, PlateHeight = 240;

        static readonly Vector3 Studio = new Vector3(-40f, -340f, -40f);
        const float Fov = 17f;

        struct Job { public string Key, Hero, Race; public string[] Group; public System.Func<GameObject> Place; public float Wide, Turn; public int Owner, Width, Height; public System.Action<Texture2D> Done; }

        static readonly Dictionary<string, Texture2D> taken = new Dictionary<string, Texture2D>();
        static readonly List<Job> jobs = new List<Job>();
        static Runner runner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { jobs.Clear(); runner = null; }

        /// <summary>How many portraits are still to be taken (tests).</summary>
        public static int Left { get { return jobs.Count; } }

        /// <summary>
        /// Asks for a hero's portrait: <paramref name="done"/> gets it at once when it was taken before, else a frame or
        /// more later. <paramref name="race"/> null is the race the owner's figures are drawn as in this match; a race
        /// id is that people's look (the front end, which has no match).
        /// </summary>
        public static void Ask(string hero, int owner, string race, int size, System.Action<Texture2D> done)
        {
            Ask(hero, owner, race, size, size, done);
        }

        /// <summary>As <see cref="Ask(string,int,string,int,System.Action{Texture2D})"/>, a picture wider than tall.</summary>
        public static void Ask(string hero, int owner, string race, int width, int height, System.Action<Texture2D> done)
        {
            if (string.IsNullOrEmpty(hero) || !PlaceholderModels.IsHeroId(hero) || done == null) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            string key = Key(hero, owner, race, width, height);
            if (taken.TryGetValue(key, out var t) && t != null) { done(t); return; }
            Add(new Job { Key = key, Hero = hero, Race = race, Owner = owner, Width = width, Height = height, Done = done });
        }

        /// <summary>
        /// Asks for a picture of up to three figures side by side, whole, in this match's looks (the play style board): unit
        /// ids of the owner's, with ! before the id the other side's, with # one of the owner's buildings.
        /// </summary>
        public static void AskGroup(string[] group, int owner, int width, int height, System.Action<Texture2D> done)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            string key = string.Join("+", group) + ":" + owner + ":" + PlaceholderModels.RaceOf(0) + ":" + PlaceholderModels.RaceOf(1) + ":" + width + "x" + height;
            if (taken.TryGetValue(key, out var t) && t != null) { done(t); return; }
            Add(new Job { Key = key, Hero = group[0], Group = group, Owner = owner, Width = width, Height = height, Done = done });
        }

        static void Add(Job job)
        {
            jobs.Add(job);
            if (runner != null) return;
            var go = new GameObject("Portrait studio") { hideFlags = HideFlags.HideInHierarchy };
            runner = go.AddComponent<Runner>();
        }

        // The figures in a row, the middle one a step nearer the camera, all turned a little to the light.
        static GameObject Together(Job job)
        {
            var all = new GameObject("Group");
            float x = 0f;
            for (int i = 0; i < job.Group.Length; i++)
            {
                string id = job.Group[i].TrimStart('!', '#');
                var one = job.Group[i][0] == '#' ? PlaceholderModels.Building(id, job.Owner) : PlaceholderModels.Unit(id, job.Group[i][0] == '!' ? 1 - job.Owner : job.Owner);
                one.transform.SetParent(all.transform, false);
                one.transform.localRotation = Quaternion.Euler(0f, job.Group[i][0] == '#' ? 148f : -32f, 0f); // a building's front looks the other way
                foreach (Transform child in one.transform) if (child.name == "Marker") child.gameObject.SetActive(false); // the side's ring on the ground
                var size = Bounds(one).size;
                x += size.x * 0.38f; // they stand close, a shoulder before the next
                one.transform.localPosition = new Vector3(x, 0f, i == 1 ? size.z * 0.5f : 0f);
                x += size.x * 0.38f;
            }
            return all;
        }

        static Bounds Bounds(GameObject g)
        {
            var parts = g.GetComponentsInChildren<MeshRenderer>();
            var b = parts[0].bounds;
            foreach (var r in parts) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>
        /// A building of ours on open ground. <paramref name="plan"/>: farther off, with these friends (or none) wall to
        /// wall beside it: right, left, then behind. (A building's front looks the other way than a figure's.)
        /// </summary>
        public static void AskPlace(string building, List<string> friends, bool plan, int width, int height, System.Action<Texture2D> done)
        {
            string beside = friends != null ? string.Join("+", friends) : "";
            Place(building + "+" + beside, () => Group(building, friends), 158f, plan ? 7.5f : 0f, width, height, done);
        }

        /// <summary>One of our soldiers, the same way.</summary>
        public static void AskSoldier(string unit, int width, int height, System.Action<Texture2D> done)
        {
            Place("soldier " + unit, () => PlaceholderModels.Unit(PlaceholderModels.SoldierFigure(unit), 0), -28f, 0f, width, height, done);
        }

        static void Place(string what, System.Func<GameObject> make, float turn, float wide, int width, int height, System.Action<Texture2D> done)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            string key = what + ":" + wide + ":" + PlaceholderModels.RaceOf(0) + ":" + width + "x" + height;
            if (taken.TryGetValue(key, out var t) && t != null) { done(t); return; }
            Add(new Job { Key = key, Hero = what, Place = make, Turn = turn, Wide = wide, Width = width, Height = height, Done = done });
        }

        static GameObject Group(string building, List<string> friends)
        {
            var main = PlaceholderModels.Building(building, 0);
            if (friends == null) return main;
            var size = main.GetComponent<ModelParts>().Footprint;
            for (int i = 0; i < friends.Count; i++)
            {
                var f = PlaceholderModels.Building(friends[i], 0);
                var fp = f.GetComponent<ModelParts>().Footprint;
                f.transform.SetParent(main.transform, false);
                f.transform.localPosition = i < 2 ? new Vector3((i == 0 ? 1f : -1f) * (size.x + fp.x) * 0.5f, 0f, 0f) : new Vector3(0f, 0f, (size.y + fp.y) * 0.5f);
            }
            return main;
        }

        /// <summary>A portrait already taken, or null.</summary>
        public static Texture2D Taken(string hero, int owner, string race, int size)
        {
            return taken.TryGetValue(Key(hero, owner, race, size, size), out var t) ? t : null;
        }

        static string Key(string hero, int owner, string race, int width, int height)
        {
            return hero + ":" + Mathf.Clamp(owner, 0, 1) + ":" + (race ?? PlaceholderModels.RaceOf(owner)) + ":" + width + "x" + height + (WholeFigure ? ":whole" : "");
        }

        /// <summary>Takes the next portrait asked for; called once a frame by the studio's runner.</summary>
        static void Step()
        {
            if (jobs.Count == 0) return;
            var job = jobs[0];
            jobs.RemoveAt(0);
            if (!taken.TryGetValue(job.Key, out var tex) || tex == null)
            {
                try { tex = Take(job); }
                catch (System.Exception e) { Debug.LogWarning("No portrait of " + job.Hero + ": " + e.Message); tex = null; }
                if (tex == null) return;
                taken[job.Key] = tex;
            }
            job.Done(tex);
            // Everyone else who asked for the same picture gets it now too.
            for (int i = jobs.Count - 1; i >= 0; i--)
                if (jobs[i].Key == job.Key) { var d = jobs[i].Done; jobs.RemoveAt(i); d(tex); }
        }

        // Where each hero's eyes are, as a share of the figure's height (read off the whole-figure sheet the portrait test
        // writes), and how much of the figure the frame holds from top to bottom: the eyes a little above the middle,
        // the whole hat and the shoulders in.
        static void Framing(string hero, out float eyes, out float span)
        {
            switch (hero)
            {
                case PlaceholderModels.MarshalId: eyes = 0.80f; span = 0.48f; return;
                case PlaceholderModels.PreacherId: eyes = 0.66f; span = 0.44f; return;
                case PlaceholderModels.TinkererId: eyes = 0.64f; span = 0.48f; return;
                case PlaceholderModels.ProspectorId: eyes = 0.72f; span = 0.46f; return;
                case PlaceholderModels.OutlawId: eyes = 0.80f; span = 0.44f; return;
                case PlaceholderModels.WranglerId: eyes = 0.76f; span = 0.46f; return;
                case PlaceholderModels.SapperId: eyes = 0.74f; span = 0.46f; return;
                case PlaceholderModels.SawbonesId: eyes = 0.72f; span = 0.50f; return;
                default: eyes = 0.75f; span = 0.48f; return;
            }
        }

        /// <summary>Set by the portrait test: the whole figure in the frame, to see where the faces sit.</summary>
        public static bool WholeFigure;

        static Texture2D Take(Job job)
        {
            GameObject figure = null, stage = null;
            var level = FigureStyle.LevelOverride;
            bool swap = job.Race != null && job.Race != PlaceholderModels.RaceOf(job.Owner);
            string[] before = swap ? new[] { PlaceholderModels.RaceOf(0), PlaceholderModels.RaceOf(1) } : null;
            var lights = new List<Light>();
            var probe = RenderSettings.ambientProbe;
            bool fog = RenderSettings.fog;
            var sight = Shader.GetGlobalVector("_FogSightMap");
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(job.Width, job.Height, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4, sRGB = true });
            try
            {
                FigureStyle.LevelOverride = GraphicsQuality.Level.High;
                if (swap) PlaceholderModels.SetRaces(new[] { job.Race, job.Race });
                figure = job.Place != null ? job.Place() : job.Group != null ? Together(job) : PlaceholderModels.Unit(job.Hero, Mathf.Clamp(job.Owner, 0, 1));
                if (swap) PlaceholderModels.SetRaces(before[0] == "" && before[1] == "" ? null : before);
                swap = false;

                stage = new GameObject("Portrait stage");
                stage.transform.position = Studio;
                figure.transform.SetParent(stage.transform, false);
                if (job.Group == null) figure.transform.localRotation = Quaternion.Euler(0f, -24f, 0f); // three quarters, facing the light
                var whole = Bounds(figure);
                float tall = job.Group != null ? whole.size.magnitude : figure.GetComponent<ModelParts>().Height;
                Framing(job.Hero, out float eyes, out float span);
                // A wide plate holds the chest too, the eyes higher in it (its title runs across the foot).
                bool wide = job.Width > job.Height;
                span *= wide ? 1.15f : 0.9f;
                if (WholeFigure) { eyes = 0.62f; span = 1.3f; }

                // The camera a little above the eyes, looking just down; the lens long, so the face is not drawn out.
                var look = Studio + Vector3.up * (tall * eyes - tall * span * (wide ? 0.13f : 0.08f));
                float away = tall * span * 0.5f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
                if (job.Group != null)
                {
                    look = whole.center;
                    away = whole.extents.z * 0.5f + 1.04f * Mathf.Max(whole.extents.y, whole.extents.x * job.Height / job.Width) / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
                }
                var camGo = new GameObject("Portrait camera");
                camGo.transform.SetParent(stage.transform, false);
                var dir = Quaternion.Euler(-6f, 0f, 0f) * Vector3.forward;
                if (job.Place != null)
                {
                    figure.transform.localRotation = Quaternion.Euler(0f, job.Turn, 0f);
                    whole = Bounds(figure); // as it stands now; seen from above, its depth takes room too
                    float size = job.Wide > 0f ? job.Wide : 1.12f * Mathf.Max(whole.size.y * 0.83f + whole.size.z * 0.56f, whole.size.x * job.Height / job.Width);
                    dir = Quaternion.Euler(-34f, 0f, 0f) * Vector3.forward;
                    look = job.Wide > 0f ? Studio + Vector3.up * tall * 0.2f : whole.center;
                    away = size * 0.5f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
                    tall = size; // the lamps and the camera's reach go by the picture
                    Ground(stage.transform, size * 4f);
                }
                camGo.transform.position = look + dir * away;
                camGo.transform.LookAt(look);
                var cam = camGo.AddComponent<Camera>();
                cam.enabled = false;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.fieldOfView = Fov;
                cam.aspect = job.Width / (float)job.Height;
                cam.nearClipPlane = Mathf.Max(0.05f, away - tall * 1.5f);
                cam.farClipPlane = away + tall * (job.Place != null ? 6f : 1.5f);
                cam.allowHDR = false;
                cam.allowMSAA = true;
                cam.targetTexture = rt;
                var data = camGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.renderShadows = true;
                data.antialiasing = AntialiasingMode.None;

                // The lights: a warm key high on the front left, a cool rim behind on the right, a soft fill off the
                // ground; the scene's own lights are off for the one picture.
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                    if (l.enabled) { l.enabled = false; lights.Add(l); }
                var key = Lamp(stage.transform, "Key", LightType.Directional, new Color(1f, 0.86f, 0.68f), 2.3f);
                key.transform.rotation = Quaternion.LookRotation(new Vector3(0.62f, -0.55f, -0.56f));
                key.shadows = LightShadows.Soft;
                key.shadowStrength = 0.75f;
                if (job.Place == null) // on open ground these two would burn a spot into it
                {
                    var rim = Lamp(stage.transform, "Rim", LightType.Point, new Color(0.62f, 0.78f, 1f), 14f);
                    rim.range = tall * 3f;
                    rim.transform.position = Studio + new Vector3(tall * 0.8f, tall * 1.1f, -tall * 0.9f);
                    var kick = Lamp(stage.transform, "Kick", LightType.Point, new Color(1f, 0.62f, 0.36f), 6f);
                    kick.range = tall * 2.6f;
                    kick.transform.position = Studio + new Vector3(-tall * 0.9f, tall * 0.5f, -tall * 0.6f);
                }
                var ambient = new SphericalHarmonicsL2();
                ambient.AddAmbientLight(new Color(0.42f, 0.36f, 0.32f));
                ambient.AddDirectionalLight(Vector3.down, new Color(0.22f, 0.15f, 0.10f), 0.6f); // dust thrown up
                RenderSettings.ambientProbe = ambient;
                RenderSettings.fog = false;
                Shader.SetGlobalVector("_FogSightMap", new Vector4(sight.x, sight.y, sight.z, 0f));

                cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(job.Width, job.Height, TextureFormat.RGBA32, true)
                {
                    name = "Portrait " + job.Key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear,
                    hideFlags = HideFlags.HideAndDontSave, anisoLevel = 1,
                };
                tex.ReadPixels(new Rect(0, 0, job.Width, job.Height), 0, 0, false);
                RenderTexture.active = prev;
                Clear(tex);
                tex.Apply(true, false);
                return tex;
            }
            finally
            {
                if (swap) PlaceholderModels.SetRaces(before[0] == "" && before[1] == "" ? null : before);
                FigureStyle.LevelOverride = level;
                foreach (var l in lights) if (l != null) l.enabled = true;
                RenderSettings.ambientProbe = probe;
                RenderSettings.fog = fog;
                Shader.SetGlobalVector("_FogSightMap", sight);
                RenderTexture.ReleaseTemporary(rt);
                if (stage != null) { stage.SetActive(false); Object.Destroy(stage); }
                else if (figure != null) { figure.SetActive(false); Object.Destroy(figure); }
            }
        }

        static Mesh ground;

        static void Ground(Transform stage, float size)
        {
            if (ground == null)
            {
                var kit = new MeshKit();
                kit.Block(new Vector3(0f, -0.1f, 0f), new Vector3(1f, 0.1f, 1f), Swatch.Dirt, Swatch.Dirt);
                ground = kit.ToMesh("Studio ground");
                ground.hideFlags = HideFlags.HideAndDontSave;
            }
            var go = new GameObject("Ground");
            go.transform.SetParent(stage, false);
            go.transform.localScale = new Vector3(size, 1f, size);
            go.AddComponent<MeshFilter>().sharedMesh = ground;
            go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
        }

        static Light Lamp(Transform stage, string name, LightType type, Color c, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(stage, false);
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = c;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        // Where the renderer kept no alpha the background is the clear black: it is made clear here instead.
        static void Clear(Texture2D tex)
        {
            var px = tex.GetPixels32();
            bool kept = false;
            for (int i = 0; i < px.Length && !kept; i++) kept = px[i].a < 250;
            if (kept) return;
            for (int i = 0; i < px.Length; i++)
                if (px[i].r + px[i].g + px[i].b < 6) px[i] = new Color32(0, 0, 0, 0);
            tex.SetPixels32(px);
        }

        // ---------------- Painted backdrops (made in code once per colour) ----------------

        static readonly Dictionary<int, Texture2D> backdrops = new Dictionary<int, Texture2D>();
        static readonly Dictionary<string, Texture2D> homelands = new Dictionary<string, Texture2D>();

        /// <summary>A hero's backdrop: their colour lit from behind the head, falling off to a dark edge, with grain.</summary>
        public static Texture2D Backdrop(Color c)
        {
            int k = ((int)(c.r * 255) << 16) | ((int)(c.g * 255) << 8) | (int)(c.b * 255);
            if (backdrops.TryGetValue(k, out var t) && t != null) return t;
            const int n = 64;
            t = Canvas(n, n, "Portrait backdrop");
            var px = new Color32[n * n];
            var deep = new Color(c.r * 0.28f + 0.03f, c.g * 0.26f + 0.025f, c.b * 0.26f + 0.02f);
            var glow = Color.Lerp(c, Color.white, 0.18f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (n - 1f) - 0.5f, v = y / (n - 1f) - 0.62f; // the light sits behind the head
                    float d = Mathf.Sqrt(u * u + v * v * 0.8f);
                    float a = Mathf.Clamp01(1f - d / 0.78f);
                    var col = Color.Lerp(deep, glow, a * (0.4f + 0.55f * a));
                    px[y * n + x] = Grain(col, x, y, 0.02f);
                }
            t.SetPixels32(px); t.Apply(false, true);
            backdrops[k] = t;
            return t;
        }

        /// <summary>
        /// A people's homeland as a film still's sky: dark above, the horizon lit low, a sun or a glow behind the figure,
        /// and the land's own colour (desert dusk, forest, red rock, ice, lapis and gold, bog light).
        /// </summary>
        public static Texture2D Homeland(string race)
        {
            race = race ?? "";
            if (homelands.TryGetValue(race, out var t) && t != null) return t;
            Color top, horizon, land, sun;
            switch (race)
            {
                case "elf": top = Hex(0x101C18); horizon = Hex(0x7C9A55); land = Hex(0x1E2A18); sun = Hex(0xE9E0A6); break;
                case "orc": top = Hex(0x230F0D); horizon = Hex(0xC4552F); land = Hex(0x4A1C12); sun = Hex(0xF2A25A); break;
                case "glacian": top = Hex(0x0E1828); horizon = Hex(0x9CC2DA); land = Hex(0x5D7A90); sun = Hex(0xF2F7FA); break;
                case "ancient_elf": top = Hex(0x0E1434); horizon = Hex(0xC9A24A); land = Hex(0x1E2550); sun = Hex(0xFFF0C2); break;
                case "hag": top = Hex(0x0C1210); horizon = Hex(0x5E7A58); land = Hex(0x18231F); sun = Hex(0x8FF0A8); break;
                default: top = Hex(0x221828); horizon = Hex(0xE08A40); land = Hex(0x5A3220); sun = Hex(0xFFD08A); break;
            }
            const int w = 256, h = 160;
            t = Canvas(w, h, "Homeland " + race);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (w - 1f), v = y / (h - 1f); // v 0 at the bottom
                    float ridge = 0.30f + 0.05f * Mathf.Sin(u * 7.1f + 0.6f) + 0.03f * Mathf.Sin(u * 17.3f + 2.1f);
                    Color col;
                    if (v < ridge) col = Color.Lerp(land * 0.55f, land, v / ridge);
                    else
                    {
                        float k = Mathf.Clamp01((v - ridge) / (1f - ridge));
                        col = Color.Lerp(horizon, top, Mathf.Pow(k, 0.6f));
                    }
                    float du = (u - 0.5f) * 1.5f, dv = v - ridge - 0.08f;
                    float s = Mathf.Clamp01(1f - Mathf.Sqrt(du * du + dv * dv) / 0.55f);
                    col = Color.Lerp(col, sun, s * s * (v < ridge ? 0.15f : 0.75f));
                    float edge = Mathf.Clamp01(Mathf.Sqrt((u - 0.5f) * (u - 0.5f) * 1.6f + (v - 0.55f) * (v - 0.55f)) - 0.38f) * 1.3f;
                    col *= 1f - edge * 0.7f;
                    col.a = 1f;
                    px[y * w + x] = Grain(col, x, y, 0.012f);
                }
            t.SetPixels32(px); t.Apply(false, true);
            homelands[race] = t;
            return t;
        }

        static Texture2D fade;

        /// <summary>Clear at the top to dark at the foot: the shade a plate's title sits on.</summary>
        public static Texture2D Fade
        {
            get
            {
                if (fade != null) return fade;
                fade = Canvas(4, 32, "Title fade");
                var px = new Color32[4 * 32];
                for (int y = 0; y < 32; y++)
                {
                    float a = Mathf.Clamp01(1f - y / 31f);
                    a = a * a * (3f - 2f * a);
                    for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color32(12, 7, 4, (byte)(a * 215f));
                }
                fade.SetPixels32(px); fade.Apply(false, true);
                return fade;
            }
        }

        static Texture2D Canvas(int w, int h, string name)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave,
            };
        }

        // Film grain: a fixed hash per pixel, a few percent up or down.
        static Color32 Grain(Color c, int x, int y, float amount)
        {
            uint hsh = (uint)(x * 73856093) ^ (uint)(y * 19349663);
            hsh = (hsh ^ (hsh >> 13)) * 1274126177u;
            float g = ((hsh & 1023) / 1023f - 0.5f) * 2f * amount;
            return new Color(Mathf.Clamp01(c.r + g), Mathf.Clamp01(c.g + g), Mathf.Clamp01(c.b + g), 1f);
        }

        static Color Hex(int rgb) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f); }

        sealed class Runner : MonoBehaviour
        {
            void Update() { Step(); }

            // A new scene starts its own list: what the last one asked for has nowhere to go.
            void OnDestroy() { if (runner == this) { runner = null; jobs.Clear(); } }
        }
    }
}
