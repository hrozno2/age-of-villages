using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Weather round: draws the match's weather while its spell is on (view only; it reads the match clock, the
    /// weather id and the storm's own record, and writes nothing the rules read). Streaks or flakes in a box that
    /// follows the camera, in one mesh with a fixed buffer (one draw call, nothing allocated per frame), and a tint
    /// that goes through <see cref="Atmosphere"/> (sun, fog, ambient and its colour grade), fading in and out over
    /// about a second.
    /// Lightning is the rules' lightning: every strike in MatchState.Storm draws a bolt from the sky to where it
    /// landed, a ring on the ground at the strike's real radius, a scorch mark that fades, and one mild brightening
    /// of the sky (at most once in four seconds, never with flashes turned off: <see cref="FlashesKey"/>). The rules
    /// pick the place at the moment of the strike, so there is nothing to warn of beforehand: the ring shows who was
    /// hurt. Nothing here rolls its own lightning.
    /// Wind is the rules' gust: its direction turns the streaks, lays dust or snow along the ground that way, and
    /// leans the figures it shoves (<see cref="LeanAt"/>).
    /// Also the map's own drifting things (embers over Ashfall Caldera). Stands still while the match is held
    /// (<see cref="ViewClock"/>). Added by <see cref="Atmosphere"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class WeatherView : MonoBehaviour
    {
        /// <summary>The most particles drawn at the High graphics level; fewer on Medium and Low.</summary>
        public const int MaxParticles = 360;
        const int MaxBolts = 4, BoltSegments = 8, BranchSegments = 3, RingSegments = 20, MaxScorch = 8, MaxSheets = 8, MaxBanks = 16, MaxEmbers = 40;
        const int BoltQuads = BoltSegments + BranchSegments + 1;
        /// <summary>The most quads the mesh ever holds: the particles, the map's embers, fog banks, rain sheets, bolts, rings and scorch marks together.</summary>
        public const int MaxQuads = MaxParticles + MaxEmbers + MaxBanks + MaxSheets + MaxBolts * (BoltQuads + RingSegments) + MaxScorch;
        /// <summary>PlayerPrefs: 0 turns lightning flashes off (photosensitivity). On unless set.</summary>
        public const string FlashesKey = "video.flashes";
        /// <summary>The least time between two lightning flashes, seconds.</summary>
        public const float FlashGap = 4f;
        /// <summary>How long a bolt, its ring on the ground and its scorch mark show, seconds.</summary>
        public const float BoltLife = 0.45f, RingLife = 1.2f, ScorchLife = 12f;
        /// <summary>A strike older than this many ticks when the view first sees it (a load, a fast-forward) is not drawn.</summary>
        public const int StaleTicks = 20;
        /// <summary>The most a figure leans in the hardest gust, degrees.</summary>
        public const float MaxLean = 13f;
        const float FadeSeconds = 1f, FlashLife = 0.36f, FlashStrength = 0.6f;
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
            public bool Debris;
            /// <summary>The share of the particles that run along the ground as flat streaks, and how long those are.</summary>
            public float Ground, GroundLength;
            /// <summary>Big faint curtains of rain, and low banks of fog (counts at the High level).</summary>
            public int Sheets, Banks;
            /// <summary>How hard the wind looks, 0 calm to 1 violent: it sets how much the streaks surge.</summary>
            public float Violence;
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
            Color = new Color32(214, 180, 128, 105), Ground = 0.25f, GroundLength = 2.4f, Violence = 0.25f,
            Grade = G(C(1f, 0.9f, 0.72f), -8f, -6f, C(0.79f, 0.66f, 0.47f), 0.65f, 0.9f, 0.55f),
        };
        static readonly Look Snow = new Look
        {
            Id = "snow", Shape = Shape.Flake, Wind = 1.6f, Fall = 2.3f, Sway = 0.6f, Size = 0.16f, Floor = 0f, Ceiling = 14f, Density = 1f,
            Color = new Color32(242, 247, 255, 225), Ground = 0.14f, GroundLength = 2f, Violence = 0.2f,
            Grade = G(C(0.86f, 0.93f, 1.05f), -22f, -4f, C(0.84f, 0.89f, 0.96f), 0.7f, 0.85f, 0.6f),
        };
        // High Country Snow: big flakes coming straight down, slowly, out of a still white sky.
        static readonly Look Snowfall = new Look
        {
            Id = "snowfall", Shape = Shape.Flake, Wind = 0.35f, Fall = 1.05f, Sway = 0.9f, Size = 0.36f, Floor = 0f, Ceiling = 14f, Density = 0.9f,
            Color = new Color32(248, 250, 255, 235),
            Grade = G(C(0.9f, 0.95f, 1.04f), -18f, -8f, C(0.88f, 0.91f, 0.96f), 0.62f, 0.88f, 0.7f),
        };
        static readonly Look Rain = new Look
        {
            Id = "rain", Shape = Shape.Streak, Wind = 3.5f, Fall = 22f, Sway = 0f, Length = 1.2f, Size = 0.05f, Floor = 0f, Ceiling = 14f, Density = 1f,
            Color = new Color32(176, 196, 222, 125),
            Grade = G(C(0.95f, 0.98f, 1.05f), -10f, -4f, C(0.62f, 0.68f, 0.75f), 0.5f, 0.92f, 0.75f),
        };
        static readonly Look Thunder = new Look
        {
            Id = "thunder", Shape = Shape.Streak, Wind = 5f, Fall = 24f, Sway = 0f, Length = 1.3f, Size = 0.05f, Floor = 0f, Ceiling = 14f, Density = 1f,
            Color = new Color32(170, 188, 218, 130), Sheets = MaxSheets,
            Grade = G(C(0.6f, 0.66f, 0.8f), -14f, 4f, C(0.3f, 0.34f, 0.43f), 0.7f, 0.56f, 0.62f),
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
            Grade = G(C(0.98f, 0.92f, 0.9f), -18f, -6f, C(0.45f, 0.36f, 0.34f), 0.4f, 0.96f, 0.8f),
        };
        static readonly Look Gale = new Look
        {
            Id = "wind", Shape = Shape.Streak, Wind = 26f, Fall = 0.6f, Sway = 0.8f, Length = 2.8f, Size = 0.07f, Floor = 0.2f, Ceiling = 8f, Density = 0.85f,
            Color = new Color32(228, 218, 198, 95), Debris = true, Ground = 0.25f, GroundLength = 3.2f, Violence = 0.6f,
            Grade = G(C(0.82f, 0.84f, 0.82f), -12f, 0f, C(0.6f, 0.6f, 0.56f), 0.5f, 0.8f, 0.7f),
        };
        // Twister Season: the sky goes green-grey, the grass and the dust go flat along the ground, things fly.
        static readonly Look Twister = new Look
        {
            Id = "twister", Shape = Shape.Streak, Wind = 31f, Fall = 0.4f, Sway = 1.1f, Length = 3.4f, Size = 0.08f, Floor = 0.2f, Ceiling = 7f, Density = 1f,
            Color = new Color32(206, 208, 170, 110), Debris = true, Ground = 0.4f, GroundLength = 4.4f, Violence = 1f,
            Grade = G(C(0.78f, 0.87f, 0.7f), -16f, 4f, C(0.47f, 0.54f, 0.4f), 0.62f, 0.72f, 0.6f),
        };
        static readonly Look Fog = new Look
        {
            Id = "fog", Shape = Shape.None, Banks = MaxBanks,
            Grade = G(C(0.93f, 0.95f, 0.97f), -20f, -22f, C(0.82f, 0.85f, 0.88f), 0.9f, 0.75f, 0.28f),
        };
        // A weather this view has no look for: a faint grey cast, so it still reads as weather.
        static readonly Look Unknown = new Look
        {
            Id = "", Shape = Shape.None,
            Grade = G(C(0.92f, 0.93f, 0.95f), -8f, -4f, C(0.75f, 0.75f, 0.75f), 0.3f, 0.9f, 0.85f),
        };

        // Exact ids first; then anything whose id holds one of these words. Order matters: "thunderstorm" before "storm".
        static readonly string[] Words = { "thunder", "lightning", "hurricane", "twister", "tornado", "wind", "gale", "storm", "dust", "sand", "blizzard", "snowfall", "snow", "rain", "heat", "ash", "fog", "mist" };
        static readonly Look[] WordLooks = { Thunder, Thunder, Gale, Twister, Twister, Gale, Gale, Thunder, Dust, Dust, Snow, Snowfall, Snow, Rain, Heat, Ash, Fog, Fog };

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
                case "snowfall": return Snowfall;
                case "twister": return Twister;
                case "wind": case "hurricane": return Gale;
            }
            for (int i = 0; i < Words.Length; i++)
                if (id.IndexOf(Words[i], System.StringComparison.OrdinalIgnoreCase) >= 0) return WordLooks[i];
            return Unknown;
        }

        // One lightning strike as drawn: its bolt and ring share a slot; its scorch mark, kept longer, has its own.
        struct Mark
        {
            public Vector3 At;
            public float Born, Radius;
            public int Seed;
        }

        MatchRunner runner;
        Atmosphere atmosphere;
        RtsCamera rts;
        Camera cam;
        Mesh mesh;
        MeshRenderer meshRenderer;
        bool built;

        // Fixed buffers, written in place every frame something shows.
        readonly Vector3[] verts = new Vector3[MaxQuads * 4];
        readonly Color32[] colors = new Color32[MaxQuads * 4];
        // The material's texture is a soft disc. A blob takes all of it; a line takes its middle row, soft across
        // and whole along, so bolts and rings are drawn as strokes, not as strings of beads.
        readonly Vector2[] uvs = new Vector2[MaxQuads * 4];
        static readonly Vector2 Uv00 = new Vector2(0f, 0f), Uv01 = new Vector2(0f, 1f), Uv11 = new Vector2(1f, 1f), Uv10 = new Vector2(1f, 0f),
            UvNear = new Vector2(0.12f, 0.5f), UvFar = new Vector2(0.88f, 0.5f);
        // Each particle's place in the box (0 to 1 on each axis) and a number of its own (0 to 1).
        readonly Vector3[] seeds = new Vector3[MaxParticles];
        readonly float[] odd = new float[MaxParticles];
        readonly Mark[] bolts = new Mark[MaxBolts];
        readonly Mark[] scorch = new Mark[MaxScorch];
        static readonly float[] RingCos = new float[RingSegments + 1], RingSin = new float[RingSegments + 1];
        int nextBolt, nextScorch, written, q;
        uint lcg = 0x9E3779B9u;

        Match bound;
        int strikeSeen, gustsSeen = -1;
        bool embers, gusting;
        WeatherDef shownDef;
        Look look = Unknown;
        Vector3 drift, wind = new Vector3(0.92f, 0f, 0.38f);
        float clock, flashAt = -100f, flash;

        // What the figures read to lean (LeanAt): the gust now, and the towns it does not reach.
        static Vector3 push;
        static Vector3[] halls = new Vector3[0];
        static int hallCount;
        static float[] zoneSq = new float[0];
        int zoneKey;

        /// <summary>Whether the match's weather is on right now (its look may still be fading in).</summary>
        public bool Active { get; private set; }

        /// <summary>How much of the weather shows: 0 none, 1 all of it. Moves over about a second at each change.</summary>
        public float Level { get; private set; }

        /// <summary>The id of the weather shown or fading out; empty before any.</summary>
        public string WeatherId { get { return shownDef != null ? shownDef.id : ""; } }

        /// <summary>Particles drawn this frame, the streaks along the ground among them (nothing else counted).</summary>
        public int ParticleCount { get; private set; }

        /// <summary>The particles that run along the ground in the wind's direction this frame.</summary>
        public int GroundStreaks { get; private set; }

        /// <summary>Fog banks, rain sheets and the map's embers drawn this frame.</summary>
        public int BankCount { get; private set; }
        public int SheetCount { get; private set; }
        public int EmberCount { get; private set; }

        /// <summary>Bolts, rings on the ground and scorch marks showing this frame.</summary>
        public int BoltCount { get; private set; }
        public int RingCount { get; private set; }
        public int ScorchCount { get; private set; }

        /// <summary>Quads in the mesh this frame: everything above.</summary>
        public int QuadCount { get; private set; }

        /// <summary>Strikes drawn since the scene began: the rules' and any asked for through <see cref="Strike"/>.</summary>
        public int StrikesShown { get; private set; }

        /// <summary>Where the last strike drawn landed, and its radius in metres.</summary>
        public Vector3 LastStrikeAt { get; private set; }
        public float LastStrikeRadius { get; private set; }

        /// <summary>The way the rules' gust blows now, a unit vector on the ground; zero with no gust blowing.</summary>
        public Vector3 WindDirection { get; private set; }

        /// <summary>The way the streaks run now (the gust's when one blows, else the map's own breeze).</summary>
        public Vector3 StreakDirection { get { return wind; } }

        /// <summary>The colour the picture is multiplied by now: white with no weather showing.</summary>
        public Color Tint { get { return Color.Lerp(Color.white, look.Grade.Filter, Level); } }

        /// <summary>The lightning brightening now, 0 to 1.</summary>
        public float Flash { get { return flash; } }

        /// <summary>The object holding everything this view draws: one mesh renderer.</summary>
        public Transform Root { get; private set; }

        /// <summary>False with lightning flashes turned off in the player's settings.</summary>
        public static bool FlashesAllowed { get { return PlayerPrefs.GetInt(FlashesKey, 1) != 0; } }

        /// <summary>
        /// The gust on a figure standing here: the wind's direction times its strength (0 to 1), or zero where the
        /// rules do not push (no gust blowing, or inside a town's build zone). One compare when the air is still.
        /// </summary>
        public static Vector3 LeanAt(Vector3 pos)
        {
            if (push.x == 0f && push.z == 0f) return push;
            for (int i = 0; i < hallCount; i++)
            {
                float dx = pos.x - halls[i].x, dz = pos.z - halls[i].z;
                if (dx * dx + dz * dz <= zoneSq[i]) return Vector3.zero;
            }
            return push;
        }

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
            for (int i = 0; i < MaxScorch; i++) scorch[i].Born = -100f;
            for (int i = 0; i <= RingSegments; i++)
            {
                float a = i * (Mathf.PI * 2f / RingSegments);
                RingCos[i] = Mathf.Cos(a); RingSin[i] = Mathf.Sin(a);
            }
            push = Vector3.zero;
        }

        // A small generator of this view's own, for where the particles start: the weather's looks never touch the rules' dice.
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
            var tris = new int[MaxQuads * 6];
            for (int i = 0; i < MaxQuads; i++)
            {
                int v = i * 4, t = i * 6;
                uvs[v] = Uv00; uvs[v + 1] = Uv01; uvs[v + 2] = Uv11; uvs[v + 3] = Uv10;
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
            push = Vector3.zero;
            hallCount = 0;
        }

        /// <summary>
        /// A lightning strike at a place: a jagged bolt from the sky, a ring on the ground at the strike's radius
        /// (metres), a scorch mark that fades, and the sky's brightening (kept to one in four seconds, and none
        /// with flashes off). View only. The rules' strikes come through here by themselves.
        /// </summary>
        public void Strike(Vector3 worldPos, float radius = 1.8f)
        {
            worldPos = WorldGround.On(worldPos);
            var mark = new Mark { At = worldPos, Born = clock, Radius = Mathf.Max(0.3f, radius), Seed = StrikesShown * 7919 + 13 };
            bolts[nextBolt] = mark;
            nextBolt = (nextBolt + 1) % MaxBolts;
            scorch[nextScorch] = mark;
            nextScorch = (nextScorch + 1) % MaxScorch;
            StrikesShown++;
            LastStrikeAt = worldPos;
            LastStrikeRadius = mark.Radius;
            TryFlash();
        }

        bool TryFlash()
        {
            if (clock - flashAt < FlashGap || !FlashesAllowed) return false;
            flashAt = clock;
            return true;
        }

        // A new match in this scene: nothing of the last one's storm is drawn, and the towns the wind spares are these.
        void Bind(Match m)
        {
            bound = m;
            var s = m.State;
            strikeSeen = s.Storm.Total;
            gustsSeen = -1;
            for (int i = 0; i < MaxBolts; i++) bolts[i].Born = -100f;
            for (int i = 0; i < MaxScorch; i++) scorch[i].Born = -100f;
            embers = MapTerrainView.LayoutOf(s.Map) == MapLayout.AshfallCaldera;
            int n = s.Map.TownHalls.Length;
            if (halls.Length < n) halls = new Vector3[n];
            for (int i = 0; i < n; i++) halls[i] = WorldSpace.FromMilli(Defence.HallCentre(s, m.Defs, i));
            hallCount = n;
            Zones(m);
        }

        // Land round: each town's shelter grows with its hall.
        void Zones(Match m)
        {
            zoneKey = TownGrowth.Key(m.State, m.Defs);
            if (zoneSq.Length < hallCount) zoneSq = new float[hallCount];
            for (int i = 0; i < hallCount; i++) { float r = TownGrowth.Radius(m.State, m.Defs, i); zoneSq[i] = r * r; }
        }

        void Update()
        {
            if (!built) Build();
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            if (atmosphere == null) { atmosphere = GetComponent<Atmosphere>(); if (atmosphere == null) atmosphere = FindAnyObjectByType<Atmosphere>(); }
            float dt = ViewClock.Delta;
            clock += dt;
            if (!ReferenceEquals(m, bound)) Bind(m);
            else if (zoneKey != TownGrowth.Key(m.State, m.Defs)) Zones(m);

            var s = m.State;
            var def = s.Weather;
            var storm = s.Storm;
            bool on = def != null && WeatherSystem.Active(s) && s.Winner == Winner.None;
            if (on && (def != shownDef || storm.Gusts != gustsSeen))
            {
                // A new weather, a new spell of it or a new match: its look, and the wind it blows on. A weather
                // with wind in the rules blows the rules' gust; any other, the map's own breeze.
                shownDef = def;
                gustsSeen = storm.Gusts;
                look = LookFor(def.id);
                int wx = WeatherSystem.WindX(s), wy = WeatherSystem.WindY(s);
                gusting = wx != 0 || wy != 0;
                var w = gusting ? new Vector3(wx, 0f, wy) : TerrainTuning.Current.Wind;
                w.y = 0f;
                if (w.sqrMagnitude > 1e-4f) wind = w.normalized;
                drift = wind * look.Wind + Vector3.down * look.Fall;
            }
            else if (def == null && shownDef != null && Level <= 0f) shownDef = null;
            Active = on;
            Level = Mathf.MoveTowards(Level, on ? 1f : 0f, dt / FadeSeconds);

            // The gust on the figures: as strong as the rules' push (20 milli-tiles a tick leans all the way).
            float strength = on && gusting && def.windPush > 0 ? Mathf.Clamp01(def.windPush / 20f) : 0f;
            WindDirection = strength > 0f ? wind : Vector3.zero;
            push = wind * (strength * Level);

            // The rules' lightning: every strike not drawn yet. One the view meets late (a load, a fast-forward) is skipped.
            if (strikeSeen > storm.Total) strikeSeen = storm.Total;
            if (strikeSeen < storm.Dropped) strikeSeen = storm.Dropped;
            for (; strikeSeen < storm.Total; strikeSeen++)
            {
                var e = storm.Events[strikeSeen - storm.Dropped];
                if (s.Tick - e.Tick > StaleTicks) continue;
                Strike(WorldSpace.FromMilli(new Vec2i(e.X, e.Y)), e.Radius / (float)Geo.Tile);
            }

            float age = clock - flashAt;
            flash = age < 0f || age >= FlashLife ? 0f : (age < 0.06f ? age / 0.06f : 1f - (age - 0.06f) / (FlashLife - 0.06f)) * FlashStrength;

            if (atmosphere != null) atmosphere.SetWeather(Level, look.Grade, flash);
            Draw();
        }

        // A soft blob: the whole disc on the quad.
        void Put(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 col)
        {
            int v = q * 4;
            verts[v] = a; verts[v + 1] = b; verts[v + 2] = c; verts[v + 3] = d;
            colors[v] = col; colors[v + 1] = col; colors[v + 2] = col; colors[v + 3] = col;
            uvs[v] = Uv00; uvs[v + 1] = Uv01; uvs[v + 2] = Uv11; uvs[v + 3] = Uv10;
            q++;
        }

        // A stroke: a and b are one edge of it, c and d the other.
        void PutLine(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 col)
        {
            int v = q * 4;
            verts[v] = a; verts[v + 1] = b; verts[v + 2] = c; verts[v + 3] = d;
            colors[v] = col; colors[v + 1] = col; colors[v + 2] = col; colors[v + 3] = col;
            uvs[v] = UvNear; uvs[v + 1] = UvNear; uvs[v + 2] = UvFar; uvs[v + 3] = UvFar;
            q++;
        }

        // Where a thing that drifts with the world sits inside the box round the view, and how much its side fades it.
        static float Wrap(float v, float origin, float size)
        {
            v -= origin;
            return v - Mathf.Floor(v / size) * size;
        }

        void Draw()
        {
            if (meshRenderer == null) return;
            bool particles = Level > 0f && look.Shape != Shape.None;
            bool extras = Level > 0f && (look.Banks > 0 || look.Sheets > 0);
            bool marks = false;
            for (int i = 0; i < MaxBolts && !marks; i++) marks = clock - bolts[i].Born < RingLife;
            for (int i = 0; i < MaxScorch && !marks; i++) marks = clock - scorch[i].Born < ScorchLife;
            if (!particles && !extras && !marks && !embers)
            {
                if (meshRenderer.enabled) meshRenderer.enabled = false;
                ParticleCount = 0; GroundStreaks = 0; BankCount = 0; SheetCount = 0; EmberCount = 0;
                BoltCount = 0; RingCount = 0; ScorchCount = 0; QuadCount = 0;
                return;
            }
            if (cam == null) cam = Camera.main;
            if (rts == null) rts = FindAnyObjectByType<RtsCamera>();
            var focus = rts != null ? rts.Focus : new Vector3(64f, 0f, 64f);
            Vector3 camRight = Vector3.right, camUp = Vector3.up, camForward = Vector3.forward;
            if (cam != null) { var t = cam.transform; camRight = t.right; camUp = t.up; camForward = t.forward; }
            float detail = DetailScale();
            float ox = focus.x - Box.x * 0.5f, oz = focus.z - Box.z * 0.5f;
            var across = new Vector3(-wind.z, 0f, wind.x);
            q = 0;

            // Scorch marks first: they lie under everything else.
            int scorched = 0;
            for (int i = 0; i < MaxScorch; i++)
            {
                float age = clock - scorch[i].Born;
                if (age < 0f || age >= ScorchLife) continue;
                float k = 1f - age / ScorchLife;
                float r = scorch[i].Radius * 0.9f;
                var p = scorch[i].At + Vector3.up * 0.04f;
                var c = new Color32(22, 17, 13, (byte)(170f * Mathf.Min(1f, age / 0.12f) * Mathf.Sqrt(k)));
                Put(p + new Vector3(-r, 0f, -r), p + new Vector3(-r, 0f, r), p + new Vector3(r, 0f, r), p + new Vector3(r, 0f, -r), c);
                scorched++;
            }
            ScorchCount = scorched;

            int ground = 0, first = q;
            if (particles)
            {
                int count = Mathf.Min(MaxParticles, Mathf.RoundToInt(MaxParticles * look.Density * detail));
                int groundEvery = look.Ground > 0f ? Mathf.Max(2, Mathf.RoundToInt(1f / look.Ground)) : 0;
                float height = Mathf.Max(0.5f, look.Ceiling - look.Floor);
                var size = new Vector3(Box.x, height, Box.z);
                float oy = focus.y + look.Floor;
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
                    x = Wrap(x, ox, size.x); y = Wrap(y, oy, size.y); z = Wrap(z, oz, size.z);
                    // Faded out towards the box's sides (and its top and floor), so nothing pops as it wraps.
                    float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(x, size.x - x), Mathf.Min(z, size.z - z)) * 0.25f);
                    // The wind comes in surges: the harder the weather, the more the streaks stretch and thin by turns.
                    float surge = 1f + look.Violence * 0.4f * Mathf.Sin(clock * 2.3f + o * 6f);
                    var c = col;
                    if (groundEvery > 0 && i % groundEvery == 0)
                    {
                        // Dust, snow or grass torn flat along the ground: it shows which way the wind blows.
                        var p = new Vector3(ox + x, 0f, oz + z);
                        p.y = WorldGround.Height(p.x, p.z) + 0.07f + o * 0.06f;
                        var run = wind * (look.GroundLength * (0.6f + o * 0.8f) * surge);
                        var wide = across * (0.045f + o * 0.055f);
                        c.a = (byte)Mathf.Min(255f, baseAlpha * 1.5f * edge * (0.6f + o * 0.4f));
                        Put(p - wide, p - run - wide, p - run + wide, p + wide, c);
                        ground++;
                        continue;
                    }
                    float lid = Mathf.Min(y, size.y - y) * 2f;
                    float fade = Mathf.Min(edge, Mathf.Clamp01(lid));
                    var at = new Vector3(ox + x, oy + y, oz + z);
                    if (look.Debris && i % 5 == 2)
                    {
                        // A scrap of something torn loose, tumbling by.
                        c = new Color32(86, 70, 52, (byte)(215f * Level * fade));
                        float spin = clock * (4f + o * 5f) * look.Violence + o * 20f;
                        float cs = Mathf.Cos(spin), sn = Mathf.Sin(spin), k = (0.07f + o * 0.08f) * (1f + look.Violence * 0.6f);
                        var r2 = (camRight * cs + camUp * sn) * k; var u2 = (camUp * cs - camRight * sn) * (k * 0.6f);
                        Put(at - r2 - u2, at - r2 + u2, at + r2 + u2, at + r2 - u2, c);
                    }
                    else if (look.Shape == Shape.Streak)
                    {
                        c.a = (byte)(baseAlpha * fade * (0.6f + o * 0.4f));
                        var e = at - tail * ((0.7f + o * 0.6f) * surge);
                        Put(at - side, e - side, e + side, at + side, c);
                    }
                    else
                    {
                        c.a = (byte)(baseAlpha * fade);
                        float k = 0.6f + o * 0.8f;
                        var r2 = right * k; var u2 = up * k;
                        Put(at - r2 - u2, at - r2 + u2, at + r2 + u2, at + r2 - u2, c);
                    }
                }
            }
            ParticleCount = q - first;
            GroundStreaks = ground;

            // Fog: low banks drifting over the ground, thin round the middle of the view and thick towards its
            // edges, so the far ground is lost first. They lie below a figure's shoulders: fighters stand out of them.
            int banks = 0;
            if (Level > 0f && look.Banks > 0)
            {
                int count = Mathf.Max(4, Mathf.RoundToInt(look.Banks * detail));
                float reach = Mathf.Max(13f, (rts != null ? rts.Height : 24f) * 0.85f);
                for (int i = 0; i < count; i++)
                {
                    float h1 = Hash(i * 31 + 7), h2 = Hash(i * 31 + 11), h3 = Hash(i * 31 + 17);
                    float x = Wrap(h1 * Box.x + wind.x * 0.7f * clock, ox, Box.x);
                    float z = Wrap(h2 * Box.z + wind.z * 0.7f * clock, oz, Box.z);
                    float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(x, Box.x - x), Mathf.Min(z, Box.z - z)) * 0.2f);
                    var p = new Vector3(ox + x, 0.4f + h3 * 0.35f, oz + z);
                    float dx = p.x - focus.x, dz = p.z - focus.z;
                    float far = DesertZones.Step(0.25f, 1f, Mathf.Sqrt(dx * dx + dz * dz) / reach);
                    float r = 6f + h3 * 4.5f;
                    var c = new Color32(228, 232, 236, (byte)(Level * edge * Mathf.Lerp(40f, 135f, far)));
                    Put(p + new Vector3(-r, 0f, -r), p + new Vector3(-r, 0f, r), p + new Vector3(r, 0f, r), p + new Vector3(r, 0f, -r), c);
                    banks++;
                }
            }
            BankCount = banks;

            // Thunder: curtains of rain, big and faint, slanting the way the drops fall.
            int sheets = 0;
            if (Level > 0f && look.Sheets > 0)
            {
                int count = Mathf.Max(3, Mathf.RoundToInt(look.Sheets * detail));
                var dir = drift.sqrMagnitude > 1e-6f ? drift.normalized : Vector3.down;
                var sideways = Vector3.Cross(dir, camForward);
                sideways = sideways.sqrMagnitude > 1e-6f ? sideways.normalized : camRight;
                for (int i = 0; i < count; i++)
                {
                    float h1 = Hash(i * 37 + 5), h2 = Hash(i * 37 + 9), h3 = Hash(i * 37 + 21);
                    float x = Wrap(h1 * Box.x + drift.x * 0.35f * clock, ox, Box.x);
                    float z = Wrap(h2 * Box.z + drift.z * 0.35f * clock, oz, Box.z);
                    float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(x, Box.x - x), Mathf.Min(z, Box.z - z)) * 0.15f);
                    var p = new Vector3(ox + x, focus.y + 13f, oz + z);
                    var down = dir * 15f;
                    var wide = sideways * (3.5f + h3 * 3f);
                    var c = look.Color;
                    c.a = (byte)(Level * edge * (26f + h3 * 14f));
                    Put(p - wide, p + down - wide, p + down + wide, p + wide, c);
                    sheets++;
                }
            }
            SheetCount = sheets;

            // The map's own: embers coming down over the caldera, whatever the weather.
            int lit = 0;
            if (embers)
            {
                int count = Mathf.Max(8, Mathf.RoundToInt(MaxEmbers * detail));
                const float High = 10f;
                for (int i = 0; i < count; i++)
                {
                    float h1 = Hash(i * 17 + 3), h2 = Hash(i * 17 + 5), h3 = Hash(i * 17 + 9), o = Hash(i * 17 + 13);
                    float speed = 0.7f + o * 0.6f;
                    float x = Wrap(h1 * Box.x + wind.x * 0.5f * speed * clock + Mathf.Sin(clock * (0.8f + o) + o * 30f) * 0.5f, ox, Box.x);
                    float y = Wrap(h2 * High - 0.8f * speed * clock, focus.y, High);
                    float z = Wrap(h3 * Box.z + wind.z * 0.5f * speed * clock, oz, Box.z);
                    float edge = Mathf.Min(Mathf.Min(x, Box.x - x), Mathf.Min(z, Box.z - z)) * 0.25f;
                    float fade = Mathf.Clamp01(Mathf.Min(edge, Mathf.Min(y, High - y) * 1.5f));
                    float flick = 0.55f + 0.45f * Mathf.Sin(clock * (7f + o * 5f) + o * 50f);
                    float k = 0.07f + o * 0.08f;
                    var p = new Vector3(ox + x, focus.y + y, oz + z);
                    var c = new Color32(255, (byte)(140f + o * 70f), 58, (byte)(235f * fade * flick));
                    var r2 = camRight * k; var u2 = camUp * k;
                    Put(p - r2 - u2, p - r2 + u2, p + r2 + u2, p + r2 - u2, c);
                    lit++;
                }
            }
            EmberCount = lit;

            // Each strike's ring on the ground, at the radius the rules hurt within, then its bolt.
            int rings = 0, struck = 0;
            for (int i = 0; i < MaxBolts; i++)
            {
                float age = clock - bolts[i].Born;
                if (age < 0f || age >= RingLife) continue;
                DrawRing(bolts[i], age);
                rings++;
            }
            for (int i = 0; i < MaxBolts; i++)
            {
                float age = clock - bolts[i].Born;
                if (age < 0f || age >= BoltLife) continue;
                DrawBolt(bolts[i], 1f - age / BoltLife, camForward);
                struck++;
            }
            RingCount = rings;
            BoltCount = struck;

            // Quads drawn last frame and not this one collapse to nothing.
            int used = q * 4;
            for (int v = used; v < written; v++) verts[v] = Vector3.zero;
            written = used;
            QuadCount = q;
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.bounds = new Bounds(focus + Vector3.up * 8f, new Vector3(Box.x + 80f, 60f, Box.z + 80f));
            if (!meshRenderer.enabled) meshRenderer.enabled = true;
        }

        // A thin bright ring lying on the ground: it snaps out to the strike's radius and fades there.
        void DrawRing(in Mark b, float age)
        {
            float left = 1f - age / RingLife;
            float r = b.Radius * (age < 0.12f ? Mathf.Lerp(0.45f, 1f, age / 0.12f) : 1f);
            float hw = 0.09f + 0.08f * left;
            var col = new Color32(255, 236, 170, (byte)(235f * left));
            var c = b.At + Vector3.up * 0.09f;
            float r0 = r - hw, r1 = r + hw;
            for (int k = 0; k < RingSegments; k++)
            {
                float ca = RingCos[k], sa = RingSin[k], cb = RingCos[k + 1], sb = RingSin[k + 1];
                PutLine(c + new Vector3(ca * r0, 0f, sa * r0), c + new Vector3(cb * r0, 0f, sb * r0),
                    c + new Vector3(cb * r1, 0f, sb * r1), c + new Vector3(ca * r1, 0f, sa * r1), col);
            }
        }

        // A jagged bolt from the sky down to the place, a fork off its middle, and a flash lying on the ground there.
        void DrawBolt(in Mark b, float left, Vector3 camForward)
        {
            byte a = (byte)(255f * Mathf.Clamp01(left * 1.8f));
            var col = new Color32(238, 244, 255, a);
            var top = b.At + new Vector3((Hash(b.Seed) - 0.5f) * 6f, 18f, (Hash(b.Seed + 1) - 0.5f) * 6f);
            var from = top;
            var fork = top;
            for (int i = 1; i <= BoltSegments; i++)
            {
                float t = i / (float)BoltSegments;
                var to = Vector3.Lerp(top, b.At, t);
                if (i < BoltSegments)
                {
                    to.x += (Hash(b.Seed + i * 3) - 0.5f) * 2f;
                    to.z += (Hash(b.Seed + i * 3 + 1) - 0.5f) * 2f;
                }
                Segment(from, to, 0.08f + 0.1f * left, col, camForward);
                if (i == BoltSegments / 2) fork = to;
                from = to;
            }
            var end = fork + new Vector3((Hash(b.Seed + 40) - 0.5f) * 8f, -5.5f, (Hash(b.Seed + 41) - 0.5f) * 8f);
            var dim = col;
            dim.a = (byte)(a * 0.65f);
            from = fork;
            for (int i = 1; i <= BranchSegments; i++)
            {
                var to = Vector3.Lerp(fork, end, i / (float)BranchSegments);
                to.x += (Hash(b.Seed + 50 + i * 3) - 0.5f) * 1.2f;
                to.z += (Hash(b.Seed + 51 + i * 3) - 0.5f) * 1.2f;
                Segment(from, to, 0.05f + 0.06f * left, dim, camForward);
                from = to;
            }
            float r = b.Radius * (0.55f + (1f - left) * 0.45f);
            var p = b.At + Vector3.up * 0.06f;
            Put(p + new Vector3(-r, 0f, -r), p + new Vector3(-r, 0f, r), p + new Vector3(r, 0f, r), p + new Vector3(r, 0f, -r),
                new Color32(255, 248, 220, (byte)(185f * left)));
        }

        void Segment(Vector3 from, Vector3 to, float halfWidth, Color32 col, Vector3 camForward)
        {
            var side = Vector3.Cross(to - from, camForward);
            side = side.sqrMagnitude > 1e-6f ? side.normalized * halfWidth : Vector3.right * halfWidth;
            PutLine(from - side, to - side, to + side, from + side, col);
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
