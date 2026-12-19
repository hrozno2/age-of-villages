using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Weather round: draws the match's weather while its spell is on (view only; it reads the match clock and the
    /// weather id, and writes nothing the rules read). Streaks or flakes in a box that follows the camera, in one
    /// mesh with a fixed buffer (one draw call, nothing allocated per frame), and a tint that goes through
    /// <see cref="Atmosphere"/> (sun, fog, ambient and its colour grade), fading in and out over about a second.
    /// Lightning: a brief brightening at most once in four seconds, never with flashes turned off
    /// (<see cref="FlashesKey"/>), and <see cref="Strike"/> for a bolt at a place. Frozen while the match is paused.
    /// Added by <see cref="Atmosphere"/>.
    /// </summary>
    public sealed class WeatherView : MonoBehaviour
    {
        /// <summary>The most quads the mesh ever holds: the particles and the bolts together.</summary>
        public const int MaxQuads = 400;
        const int MaxBolts = 4, BoltSegments = 6, BoltQuads = BoltSegments + 1;
        /// <summary>The most particles drawn at the High graphics level; fewer on Medium and Low.</summary>
        public const int MaxParticles = MaxQuads - MaxBolts * BoltQuads;
        /// <summary>PlayerPrefs: 0 turns lightning flashes off (photosensitivity). On unless set.</summary>
        public const string FlashesKey = "video.flashes";
        /// <summary>The least time between two lightning flashes, seconds.</summary>
        public const float FlashGap = 4f;
        const float FadeSeconds = 1f, BoltLife = 0.4f, FlashLife = 0.36f, FlashStrength = 0.6f;
        // The box the particles live in, centred on the camera's focus: wide enough for the widest zoom.
        static readonly Vector3 Box = new Vector3(60f, 16f, 48f);

        enum Shape : byte { None, Streak, Flake }

        // One weather's look at full strength. Speeds in metres a second; Wind scales the map's wind direction.
        struct Look
        {
            public string Id;
            public Shape Shape;
            public float Wind, Fall, Sway, Length, Size, Floor, Ceiling, Density;
            public Color32 Color;
            public bool Flash, Debris;
            public WeatherGrade Grade;
        }

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

        static WeatherGrade G(Color filter, float saturation, float contrast, Color haze, float hazeAmount, float sun, float fogScale)
        {
            return new WeatherGrade { Filter = filter, Saturation = saturation, Contrast = contrast, Haze = haze, HazeAmount = hazeAmount, Sun = sun, FogScale = fogScale };
        }

        static readonly Look Dust = new Look
        {
            Id = "dust", Shape = Shape.Streak, Wind = 9f, Fall = 0f, Sway = 0.35f, Length = 1.7f, Size = 0.2f, Floor = 0.15f, Ceiling = 3.2f, Density = 1f,
            Color = new Color32(214, 180, 128, 105),
            Grade = G(C(1f, 0.9f, 0.72f), -8f, -6f, C(0.79f, 0.66f, 0.47f), 0.65f, 0.9f, 0.55f),
        };
        static readonly Look Snow = new Look
        {
            Id = "snow", Shape = Shape.Flake, Wind = 1.6f, Fall = 2.3f, Sway = 0.6f, Size = 0.16f, Floor = 0f, Ceiling = 14f, Density = 1f,
            Color = new Color32(242, 247, 255, 225),
            Grade = G(C(0.86f, 0.93f, 1.05f), -22f, -4f, C(0.84f, 0.89f, 0.96f), 0.7f, 0.85f, 0.6f),
        };
        static readonly Look Rain = new Look
        {
            Id = "rain", Shape = Shape.Streak, Wind = 3.5f, Fall = 22f, Sway = 0f, Length = 1.2f, Size = 0.05f, Floor = 0f, Ceiling = 14f, Density = 1f,
            Color = new Color32(176, 196, 222, 125),
            Grade = G(C(0.74f, 0.8f, 0.9f), -10f, 2f, C(0.5f, 0.56f, 0.64f), 0.6f, 0.72f, 0.7f),
        };
        static readonly Look Thunder = new Look
        {
            Id = "thunder", Shape = Shape.Streak, Wind = 5f, Fall = 24f, Sway = 0f, Length = 1.3f, Size = 0.05f, Floor = 0f, Ceiling = 14f, Density = 1f,
            Color = new Color32(170, 188, 218, 130), Flash = true,
            Grade = G(C(0.64f, 0.7f, 0.82f), -14f, 4f, C(0.4f, 0.45f, 0.54f), 0.65f, 0.6f, 0.65f),
        };
        static readonly Look Heat = new Look
        {
            Id = "heat", Shape = Shape.None,
            Grade = G(C(1.08f, 0.97f, 0.82f), 6f, 4f, C(0.95f, 0.8f, 0.55f), 0.3f, 1.12f, 0.9f),
        };
        static readonly Look Ash = new Look
        {
            Id = "ash", Shape = Shape.Flake, Wind = 0.5f, Fall = 0.7f, Sway = 0.5f, Size = 0.13f, Floor = 0f, Ceiling = 12f, Density = 0.8f,
            Color = new Color32(98, 92, 90, 205),
            Grade = G(C(0.84f, 0.71f, 0.67f), -18f, -4f, C(0.45f, 0.36f, 0.34f), 0.6f, 0.72f, 0.65f),
        };
        static readonly Look Gale = new Look
        {
            Id = "wind", Shape = Shape.Streak, Wind = 26f, Fall = 0.6f, Sway = 0.8f, Length = 2.8f, Size = 0.07f, Floor = 0.2f, Ceiling = 8f, Density = 0.85f,
            Color = new Color32(228, 218, 198, 95), Debris = true,
            Grade = G(C(0.82f, 0.84f, 0.82f), -12f, 0f, C(0.6f, 0.6f, 0.56f), 0.5f, 0.8f, 0.7f),
        };
        static readonly Look Fog = new Look
        {
            Id = "fog", Shape = Shape.None,
            Grade = G(C(0.93f, 0.95f, 0.97f), -20f, -22f, C(0.82f, 0.85f, 0.88f), 0.9f, 0.75f, 0.28f),
        };
        // A weather this view has no look for: a faint grey cast, so it still reads as weather.
        static readonly Look Unknown = new Look
        {
            Id = "", Shape = Shape.None,
            Grade = G(C(0.92f, 0.93f, 0.95f), -8f, -4f, C(0.75f, 0.75f, 0.75f), 0.3f, 0.9f, 0.85f),
        };

        // Exact ids first; then anything whose id holds one of these words. Order matters: "thunderstorm" before "storm".
        static readonly string[] Words = { "thunder", "lightning", "hurricane", "twister", "tornado", "wind", "gale", "storm", "dust", "sand", "blizzard", "snow", "rain", "heat", "ash", "fog", "mist" };
        static readonly Look[] WordLooks = { Thunder, Thunder, Gale, Gale, Gale, Gale, Gale, Thunder, Dust, Dust, Snow, Snow, Rain, Heat, Ash, Fog, Fog };

        static Look LookFor(string id)
        {
            if (string.IsNullOrEmpty(id)) return Unknown;
            switch (id)
            {
                case "dust": return Dust;
                case "snow": return Snow;
                case "rain": return Rain;
                case "heat": return Heat;
                case "ash": return Ash;
                case "fog": return Fog;
                case "thunder": case "storm": return Thunder;
                case "wind": case "hurricane": case "twister": return Gale;
            }
            for (int i = 0; i < Words.Length; i++)
                if (id.IndexOf(Words[i], System.StringComparison.OrdinalIgnoreCase) >= 0) return WordLooks[i];
            return Unknown;
        }

        struct Bolt
        {
            public Vector3 At;
            public float Born;
            public int Seed;
        }

        MatchRunner runner;
        Atmosphere atmosphere;
        RtsCamera rts;
        Camera cam;
        Mesh mesh;
        MeshRenderer meshRenderer;
        bool built;

        // Fixed buffers, written in place every frame the weather shows.
        readonly Vector3[] verts = new Vector3[MaxQuads * 4];
        readonly Color32[] colors = new Color32[MaxQuads * 4];
        // Each particle's place in the box (0 to 1 on each axis) and a number of its own (0 to 1).
        readonly Vector3[] seeds = new Vector3[MaxParticles];
        readonly float[] odd = new float[MaxParticles];
        readonly Bolt[] bolts = new Bolt[MaxBolts];
        int nextBolt, written;
        uint lcg = 0x9E3779B9u;

        WeatherDef shownDef;
        Look look = Unknown;
        Vector3 drift, wind = new Vector3(0.92f, 0f, 0.38f);
        float clock, flashAt = -100f, nextThunder = -1f, flash;

        /// <summary>Whether the match's weather is on right now (its look may still be fading in).</summary>
        public bool Active { get; private set; }

        /// <summary>How much of the weather shows: 0 none, 1 all of it. Moves over about a second at each change.</summary>
        public float Level { get; private set; }

        /// <summary>The id of the weather shown or fading out; empty before any.</summary>
        public string WeatherId { get { return shownDef != null ? shownDef.id : ""; } }

        /// <summary>Particles drawn this frame (bolts not counted).</summary>
        public int ParticleCount { get; private set; }

        /// <summary>Quads in the mesh this frame: particles and bolts.</summary>
        public int QuadCount { get; private set; }

        /// <summary>The colour the picture is multiplied by now: white with no weather showing.</summary>
        public Color Tint { get { return Color.Lerp(Color.white, look.Grade.Filter, Level); } }

        /// <summary>The lightning brightening now, 0 to 1.</summary>
        public float Flash { get { return flash; } }

        /// <summary>The object holding everything this view draws: one mesh renderer.</summary>
        public Transform Root { get; private set; }

        /// <summary>False with lightning flashes turned off in the player's settings.</summary>
        public static bool FlashesAllowed { get { return PlayerPrefs.GetInt(FlashesKey, 1) != 0; } }

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            if (runner == null) runner = FindAnyObjectByType<MatchRunner>();
            for (int i = 0; i < MaxParticles; i++)
            {
                seeds[i] = new Vector3(Next(), Next(), Next());
                odd[i] = Next();
            }
            for (int i = 0; i < MaxBolts; i++) bolts[i].Born = -100f;
        }

        // A small generator of this view's own: the weather's looks never touch the rules' dice.
        float Next()
        {
            lcg = lcg * 1664525u + 1013904223u;
            return (lcg >> 8) * (1f / 16777216f);
        }

        static float Hash(int n)
        {
            uint h = (uint)n * 2654435761u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return (h & 0xFFFFFF) * (1f / 16777216f);
        }

        void Build()
        {
            built = true;
            var art = ViewArt.Current;
            if (art == null || art.Soft == null) return; // no art (a bare test scene): the tint still works
            mesh = new Mesh { name = "Weather" };
            mesh.MarkDynamic();
            var uvs = new Vector2[MaxQuads * 4];
            var tris = new int[MaxQuads * 6];
            for (int q = 0; q < MaxQuads; q++)
            {
                int v = q * 4, t = q * 6;
                uvs[v] = new Vector2(0, 0); uvs[v + 1] = new Vector2(0, 1); uvs[v + 2] = new Vector2(1, 1); uvs[v + 3] = new Vector2(1, 0);
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0, false);
            var go = new GameObject("Weather particles");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = art.Soft;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            meshRenderer.enabled = false;
            Root = go.transform;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        /// <summary>
        /// A lightning bolt at a place: a short jagged bolt, a flash on the ground there, and the sky's brightening
        /// (kept to one in four seconds, and none with flashes off). View only.
        /// </summary>
        public void Strike(Vector3 worldPos)
        {
            ref var b = ref bolts[nextBolt];
            b.At = worldPos;
            b.Born = clock;
            b.Seed = nextBolt * 7919 + Time.frameCount;
            nextBolt = (nextBolt + 1) % MaxBolts;
            TryFlash();
        }

        bool TryFlash()
        {
            if (clock - flashAt < FlashGap || !FlashesAllowed) return false;
            flashAt = clock;
            return true;
        }

        void Update()
        {
            if (!built) Build();
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            if (atmosphere == null) { atmosphere = GetComponent<Atmosphere>(); if (atmosphere == null) atmosphere = FindAnyObjectByType<Atmosphere>(); }
            bool frozen = runner.Paused || runner.IsLoading;
            float dt = frozen ? 0f : Time.deltaTime;
            clock += dt;

            var s = m.State;
            var def = s.Weather;
            bool on = def != null && WeatherSystem.Active(s) && s.Winner == Winner.None;
            if (on && def != shownDef)
            {
                // A new weather (or a new match): its look, and the wind it blows on.
                shownDef = def;
                look = LookFor(def.id);
                var w = TerrainTuning.Current.Wind;
                w.y = 0f;
                if (w.sqrMagnitude > 1e-4f) wind = w.normalized;
                drift = wind * look.Wind + Vector3.down * look.Fall;
                nextThunder = -1f;
            }
            else if (def == null && shownDef != null && Level <= 0f) shownDef = null;
            Active = on;
            Level = Mathf.MoveTowards(Level, on ? 1f : 0f, dt / FadeSeconds);

            // Lightning of a thunderstorm: now and then, never closer together than the gap.
            if (look.Flash && on && Level > 0.9f)
            {
                if (nextThunder < 0f) nextThunder = clock + 3f + Next() * 6f;
                else if (clock >= nextThunder)
                {
                    TryFlash();
                    nextThunder = clock + FlashGap + 2f + Next() * 9f;
                }
            }
            float age = clock - flashAt;
            flash = age < 0f || age >= FlashLife ? 0f : (age < 0.06f ? age / 0.06f : 1f - (age - 0.06f) / (FlashLife - 0.06f)) * FlashStrength;

            if (atmosphere != null) atmosphere.SetWeather(Level, look.Grade, flash);
            Draw();
        }

        void Draw()
        {
            if (meshRenderer == null) return;
            bool anyBolt = false;
            for (int i = 0; i < MaxBolts; i++) if (clock - bolts[i].Born < BoltLife) { anyBolt = true; break; }
            bool particles = Level > 0f && look.Shape != Shape.None;
            if (!particles && !anyBolt)
            {
                if (meshRenderer.enabled) meshRenderer.enabled = false;
                ParticleCount = 0; QuadCount = 0;
                return;
            }
            if (cam == null) cam = Camera.main;
            if (rts == null) rts = FindAnyObjectByType<RtsCamera>();
            var focus = rts != null ? rts.Focus : new Vector3(64f, 0f, 64f);
            Vector3 camRight = Vector3.right, camUp = Vector3.up, camForward = Vector3.forward;
            if (cam != null) { var t = cam.transform; camRight = t.right; camUp = t.up; camForward = t.forward; }

            int q = 0;
            if (particles)
            {
                int count = Mathf.Min(MaxParticles, Mathf.RoundToInt(MaxParticles * look.Density * DetailScale()));
                float height = Mathf.Max(0.5f, look.Ceiling - look.Floor);
                var size = new Vector3(Box.x, height, Box.z);
                var origin = new Vector3(focus.x - size.x * 0.5f, focus.y + look.Floor, focus.z - size.z * 0.5f);
                var across = new Vector3(-wind.z, 0f, wind.x);
                float half = look.Size * 0.5f;
                Vector3 tail = Vector3.zero, side = Vector3.zero;
                if (look.Shape == Shape.Streak)
                {
                    var dir = drift.sqrMagnitude > 1e-6f ? drift.normalized : Vector3.down;
                    tail = dir * look.Length;
                    side = Vector3.Cross(dir, camForward);
                    side = side.sqrMagnitude > 1e-6f ? side.normalized * half : camRight * half;
                }
                Vector3 right = camRight * half, up = camUp * half;
                var col = look.Color;
                float baseAlpha = col.a * Level;
                for (int i = 0; i < count; i++)
                {
                    var sd = seeds[i];
                    float o = odd[i];
                    float speed = 0.8f + o * 0.4f;
                    // A place fixed in the world that drifts and wraps inside the box around the view, so moving the
                    // camera slides the box over the weather instead of dragging the weather along.
                    float x = sd.x * size.x + drift.x * speed * clock;
                    float y = sd.y * size.y + drift.y * speed * clock;
                    float z = sd.z * size.z + drift.z * speed * clock;
                    if (look.Sway > 0f)
                    {
                        float sway = Mathf.Sin(clock * (0.7f + o) + o * 40f) * look.Sway;
                        x += across.x * sway; z += across.z * sway;
                        if (look.Shape == Shape.Streak) y += sway * 0.4f;
                    }
                    x -= origin.x; y -= origin.y; z -= origin.z;
                    x -= Mathf.Floor(x / size.x) * size.x;
                    y -= Mathf.Floor(y / size.y) * size.y;
                    z -= Mathf.Floor(z / size.z) * size.z;
                    // Faded out towards the box's sides (and its top and floor), so nothing pops as it wraps.
                    float edge = Mathf.Min(Mathf.Min(x, size.x - x), Mathf.Min(z, size.z - z)) * 0.25f;
                    float lid = Mathf.Min(y, size.y - y) * 2f;
                    float fade = Mathf.Clamp01(Mathf.Min(edge, lid));
                    var p = new Vector3(origin.x + x, origin.y + y, origin.z + z);
                    var c = col;
                    int v = q * 4;
                    if (look.Debris && (i % 6) == 0)
                    {
                        // A speck of something torn loose, tumbling by.
                        c = new Color32(86, 70, 52, (byte)(210f * Level * fade));
                        var r2 = camRight * (0.07f + o * 0.07f); var u2 = camUp * (0.07f + o * 0.07f);
                        verts[v] = p - r2 - u2; verts[v + 1] = p - r2 + u2; verts[v + 2] = p + r2 + u2; verts[v + 3] = p + r2 - u2;
                    }
                    else if (look.Shape == Shape.Streak)
                    {
                        c.a = (byte)(baseAlpha * fade * (0.6f + o * 0.4f));
                        var e = p - tail * (0.7f + o * 0.6f);
                        verts[v] = p - side; verts[v + 1] = e - side; verts[v + 2] = e + side; verts[v + 3] = p + side;
                    }
                    else
                    {
                        c.a = (byte)(baseAlpha * fade);
                        float k = 0.6f + o * 0.8f;
                        var r2 = right * k; var u2 = up * k;
                        verts[v] = p - r2 - u2; verts[v + 1] = p - r2 + u2; verts[v + 2] = p + r2 + u2; verts[v + 3] = p + r2 - u2;
                    }
                    colors[v] = c; colors[v + 1] = c; colors[v + 2] = c; colors[v + 3] = c;
                    q++;
                }
            }
            ParticleCount = q;

            if (anyBolt)
            {
                for (int i = 0; i < MaxBolts; i++)
                {
                    float age = clock - bolts[i].Born;
                    if (age < 0f || age >= BoltLife) continue;
                    q = DrawBolt(q, bolts[i], 1f - age / BoltLife, camForward);
                }
            }

            // Quads drawn last frame and not this one collapse to nothing.
            int used = q * 4;
            for (int v = used; v < written; v++) verts[v] = Vector3.zero;
            written = used;
            QuadCount = q;
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.bounds = new Bounds(focus + Vector3.up * 8f, new Vector3(Box.x + 80f, 60f, Box.z + 80f));
            if (!meshRenderer.enabled) meshRenderer.enabled = true;
        }

        // A jagged bolt from the sky down to the place, and a flash lying on the ground there.
        int DrawBolt(int q, in Bolt b, float left, Vector3 camForward)
        {
            byte a = (byte)(255f * Mathf.Clamp01(left * 1.6f));
            var col = new Color32(236, 242, 255, a);
            var top = b.At + new Vector3((Hash(b.Seed) - 0.5f) * 5f, 16f, (Hash(b.Seed + 1) - 0.5f) * 5f);
            var from = top;
            for (int i = 1; i <= BoltSegments; i++)
            {
                float t = i / (float)BoltSegments;
                var to = Vector3.Lerp(top, b.At, t);
                if (i < BoltSegments)
                {
                    to.x += (Hash(b.Seed + i * 3) - 0.5f) * 1.8f;
                    to.z += (Hash(b.Seed + i * 3 + 1) - 0.5f) * 1.8f;
                }
                var along = to - from;
                var side = Vector3.Cross(along, camForward);
                side = side.sqrMagnitude > 1e-6f ? side.normalized * (0.07f + 0.1f * left) : Vector3.right * 0.1f;
                int v = q * 4;
                verts[v] = from - side; verts[v + 1] = to - side; verts[v + 2] = to + side; verts[v + 3] = from + side;
                colors[v] = col; colors[v + 1] = col; colors[v + 2] = col; colors[v + 3] = col;
                q++;
                from = to;
            }
            {
                float r = 1.4f + (1f - left) * 1.6f;
                var c = new Color32(255, 248, 220, (byte)(170f * left));
                var p = b.At + Vector3.up * 0.06f;
                int v = q * 4;
                verts[v] = p + new Vector3(-r, 0f, -r); verts[v + 1] = p + new Vector3(-r, 0f, r);
                verts[v + 2] = p + new Vector3(r, 0f, r); verts[v + 3] = p + new Vector3(r, 0f, -r);
                colors[v] = c; colors[v + 1] = c; colors[v + 2] = c; colors[v + 3] = c;
                q++;
            }
            return q;
        }

        // Fewer particles on the lower graphics levels (the level the other world views read).
        static float DetailScale()
        {
            switch (TownLife.Detail)
            {
                case GraphicsQuality.Level.Low: return 0.4f;
                case GraphicsQuality.Level.Medium: return 0.7f;
                default: return 1f;
            }
        }
    }
}
