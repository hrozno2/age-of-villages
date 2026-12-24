using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Short-lived feedback that makes fights read at a glance: tracers with a muzzle flash and an impact puff for
    /// shots, a swept arc for melee swings, forked crackling lightning, expanding ground rings for splash and abilities,
    /// a tumbling stick of dynamite on a high arc with its blast and a scorch left on the ground, a thrown tonic, a
    /// lasso, rising crosses for healing, radiating rays and light pillars for a respawn and a hero's mark, a sinking light
    /// for a fallen hero, a white flash on a hit, and dust and debris for hits, deaths and falling buildings. Fixed-size
    /// pools that overwrite their oldest entry; nothing allocates per shot. On the Low graphics level particle counts are
    /// halved and the secondary sparks are left out.
    /// </summary>
    public sealed class CombatEffects : MonoBehaviour
    {
        public enum Kind : byte
        {
            Bullet, Melee, Arc, Ring, Lob, Pillar, Slash, Spark,
            Muzzle, Flash, Heal, Rays, Rope, Dynamite, Vial, Sink, Cross,
            Fist, // races round: an orc pistol's shot
            Light, // a shot's light on the ground
        }

        struct Fx
        {
            public Vector3 From, To;
            public Color Color;
            public float Born, Life, Size;
            public Kind Kind;
            public int Seed;
        }

        struct Pending
        {
            public Vector3 At;
            public float Time, Size;
            public int Count;
            public Color Color;
            public bool Debris, Fog;
        }

        struct Mark
        {
            public Vector3 At;
            public float Born, Radius;
            public int Seed;
        }

        /// <summary>How many effects can be alive at once; the oldest is reused past this.</summary>
        public const int Capacity = 384;
        const int PendingCapacity = 64, ScorchCapacity = 40;

        // How much one blow shows, together here so a big fight stays easy to read.
        /// <summary>Clouds of gun smoke a shot leaves.</summary>
        public const int SoldierSmoke = 1, HeroSmoke = 3;
        /// <summary>Clouds along the edge of a hero's area, and how big each is against the area's radius.</summary>
        public const int AreaClouds = 4;
        public const float AreaCloudSize = 0.3f;
        /// <summary>The share of an area a hero's flash or song lights up; its ring still shows the whole of it.</summary>
        public const float AreaGlow = 0.5f;
        /// <summary>A figure that is hit flinches and flashes at most this often (seconds), this strongly.</summary>
        public const float HitEvery = 0.4f;
        public static readonly Color HitFlash = new Color(1f, 1f, 1f, 0.45f);

        const float ScorchLife = 9f;
        readonly Fx[] fx = new Fx[Capacity];
        readonly Pending[] pending = new Pending[PendingCapacity];
        readonly Mark[] scorch = new Mark[ScorchCapacity];
        int next, used, nextPending, nextScorch, usedScorch;
        QuadBatch lines, flashes, rings, scorches;
        ParticleSystem dust, debris, smoke;
        // Hats the fallen leave behind: a fixed few, the oldest moved first.
        const int HatCapacity = 24;
        const float HatLife = 14f;
        readonly Transform[] hats = new Transform[HatCapacity];
        readonly MeshFilter[] hatShapes = new MeshFilter[HatCapacity];
        readonly float[] hatBorn = new float[HatCapacity];
        int nextHat, stepFrame, steps;
        Camera cam;

        /// <summary>Effect slots ever used (at most <see cref="Capacity"/>).</summary>
        public int PoolSize { get { return used; } }

        /// <summary>Effects still on screen this frame.</summary>
        public int Live { get; private set; }

        /// <summary>Bytes the effects' drawing allocated last frame (should stay 0).</summary>
        public long LastBytes { get; private set; }

        /// <summary>Scorch marks still on the ground this frame.</summary>
        public int Scorches { get; private set; }

        /// <summary>The particle budget of the dust, smoke and debris systems together (fixed).</summary>
        public int ParticleBudget { get { return dust.main.maxParticles + debris.main.maxParticles + smoke.main.maxParticles; } }

        public int ParticlesAlive { get { return dust.particleCount + debris.particleCount + smoke.particleCount; } }

        static readonly Color Smoke = new Color(0.78f, 0.74f, 0.68f, 1f);
        static readonly Color GunSmoke = new Color(0.97f, 0.94f, 0.88f, 1f);
        static readonly Color Soot = new Color(0.36f, 0.31f, 0.28f, 0.8f);
        static readonly Color Earth = new Color(0.9f, 0.76f, 0.55f, 0.85f);
        static readonly Color Fire = new Color(1f, 0.62f, 0.22f);
        static readonly Color Tonic = new Color(0.45f, 1f, 0.5f);

        void Awake()
        {
            var art = ViewArt.Require();
            scorches = new QuadBatch("Scorch marks", transform, art.Soft);
            lines = new QuadBatch("Tracers", transform, art.OverlayGlow);
            flashes = new QuadBatch("Flashes", transform, art.SoftGlow);
            rings = new QuadBatch("Effect rings", transform, art.OverlayGlow);
            dust = DustSystem(transform, art.Soft, "Dust", 500, -0.02f);
            debris = DustSystem(transform, art.Soft, "Debris", 300, 1.6f);
            smoke = DustSystem(transform, art.Soft, "Gun smoke", 260, -0.012f, 3.2f);
        }

        MatchRunner runner;

        void OnEnable()
        {
            runner = GetComponent<MatchRunner>();
            if (runner != null) runner.MatchStarted += Clear;
        }

        void OnDisable() { if (runner != null) runner.MatchStarted -= Clear; }

        // A new match or a load: nothing of the last one goes on.
        void Clear()
        {
            next = used = nextScorch = usedScorch = 0;
            System.Array.Clear(pending, 0, pending.Length);
            foreach (var h in hats) if (h != null) h.gameObject.SetActive(false);
            dust.Clear(); debris.Clear(); smoke.Clear();
        }

        ref Fx Add(Kind kind, Vector3 from, Vector3 to, Color color, float life, float size, float delay = 0f)
        {
            ref var f = ref fx[next];
            f.From = from; f.To = to; f.Color = color; f.Born = ViewClock.Time + delay; f.Kind = kind; f.Life = life; f.Size = size;
            f.Seed = next * 31 + Time.frameCount;
            next = (next + 1) % Capacity;
            if (used < Capacity) used++;
            return ref f;
        }

        /// <summary>A shot from one point to another, drawn as the given kind.</summary>
        public void Shot(Vector3 from, Vector3 to, Kind kind, Color color)
        {
            Shot(from, to, kind, color, 0f);
        }

        /// <summary>A shot that starts after a delay (a fan of quick shots). Of a shotgun's pellets only one raises dust.</summary>
        public void Shot(Vector3 from, Vector3 to, Kind kind, Color color, float delay, bool dust = true)
        {
            float life = kind == Kind.Arc ? 0.3f : kind == Kind.Melee ? 0.3f : kind == Kind.Lob ? 0.55f : kind == Kind.Fist ? 0.36f : 0.22f;
            Add(kind, from, to, color, life, 1f, delay);
            if (kind == Kind.Melee) Puff(to, 0.5f, 3, Palette.Dust, delay + 0.1f);
            if (kind == Kind.Bullet && dust)
            {
                // It strikes with a puff off the cloth or wall, and kicks up the dirt under and behind it.
                Puff(to, 0.3f, 2, Smoke, delay + 0.07f);
                if (!FigureStyle.Low)
                {
                    var past = to + (to - from).normalized * 0.35f;
                    past.y = WorldGround.Height(past.x, past.z) + 0.05f;
                    Puff(past, 0.42f, 2, Earth, delay + 0.09f);
                }
            }
            if (kind == Kind.Arc && !FigureStyle.Low)
            {
                // The bolt lights the ground it runs to and leaves a wisp.
                GroundLight(to, 1.1f, color, 0.28f, delay);
                Fog(to, 0.3f, 1, GunSmoke, delay + 0.12f);
            }
            if (kind == Kind.Fist) Puff(to, 0.42f, 3, Palette.Dust, delay + 0.16f);
        }

        /// <summary>A ring on the ground that grows to radius and fades: splash, a blast's area, a hymn's reach.</summary>
        public void Ring(Vector3 center, float radius, Color color, float life = 0.45f, float delay = 0f)
        {
            Add(Kind.Ring, center, center, color, life, radius, delay);
        }

        /// <summary>A thin, dim column of light rising from the ground: a hero's mark (brass), a respawn (pale), the Preacher's light.</summary>
        public void Pillar(Vector3 at, float height, Color color, float life = 1.1f)
        {
            Add(Kind.Pillar, at, at + Vector3.up * height, color, life, 0.2f);
        }

        /// <summary>Two crossing slashes at a point: the Outlaw's ambush.</summary>
        public void Slash(Vector3 at, Color color, float delay = 0f)
        {
            Add(Kind.Slash, at, at, color, 0.35f, 0.6f, delay);
        }

        /// <summary>A bright starburst flash: a blast, a big impact.</summary>
        public void Spark(Vector3 at, float size, Color color, float delay = 0f)
        {
            Add(Kind.Spark, at, at, color, 0.35f, size, delay);
        }

        /// <summary>A muzzle flash at the gun's end, stretched along the line of fire, and its clouds of smoke.</summary>
        public void Muzzle(Vector3 at, Vector3 toward, float size, Color color, float delay = 0f, int clouds = SoldierSmoke)
        {
            var along = (toward - at).normalized;
            Add(Kind.Muzzle, at, at + along * size * 2.4f, color, 0.11f, size, delay);
            if (FigureStyle.Low) return;
            var ground = at + along * size;
            ground.y = WorldGround.Height(ground.x, ground.z);
            Add(Kind.Light, ground, ground, new Color(1f, 0.5f, 0.16f), 0.16f, size * 3.4f, delay);
            GunFog(at + along * size * 1.2f, along, size, clouds);
        }

        // The white smoke of black powder: thrown out along the barrel, it hangs, swells and drifts off with the wind.
        void GunFog(Vector3 at, Vector3 along, float size, int clouds)
        {
            if (!FogOfWar.Sees(at)) return;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = true, startColor = GunSmoke };
            for (int i = 0; i < clouds; i++)
            {
                p.position = at + along * (size * 0.5f * i);
                p.velocity = along * Random.Range(0.25f, 0.6f) + new Vector3(Random.Range(0.12f, 0.3f), Random.Range(0.06f, 0.16f), Random.Range(-0.08f, 0.12f));
                p.startSize = size * Random.Range(1.1f, 1.7f);
                p.startLifetime = Random.Range(1.6f, 2.8f);
                smoke.Emit(p, 1);
            }
        }

        /// <summary>Light thrown on the ground for a moment: by a shot, a blast, a bolt.</summary>
        public void GroundLight(Vector3 at, float radius, Color color, float life, float delay = 0f)
        {
            at.y = WorldGround.Height(at.x, at.z);
            Add(Kind.Light, at, at, color, life, radius, delay);
        }

        /// <summary>Smoke that stays: count clouds that swell, drift with the wind and thin out over two to three seconds.</summary>
        public void Fog(Vector3 at, float size, int count, Color color, float delay = 0f)
        {
            if (delay <= 0.005f) { EmitFog(at, size, count, color); return; }
            ref var p = ref pending[nextPending];
            p.At = at; p.Size = size; p.Count = count; p.Color = color; p.Time = ViewClock.Time + delay; p.Debris = false; p.Fog = true;
            nextPending = (nextPending + 1) % PendingCapacity;
        }

        void EmitFog(Vector3 at, float size, int count, Color color)
        {
            if (!FogOfWar.Sees(at)) return;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = true, startColor = color };
            for (int i = 0; i < count; i++)
            {
                p.position = at + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0f, 0.25f), Random.Range(-0.35f, 0.35f)) * size;
                p.velocity = new Vector3(Random.Range(0.12f, 0.32f), Random.Range(0.2f, 0.42f), Random.Range(-0.08f, 0.14f));
                p.startSize = size * Random.Range(0.75f, 1.1f);
                p.startLifetime = Random.Range(1.8f, 3f);
                smoke.Emit(p, 1);
            }
        }

        /// <summary>A few small clouds near the edge of an area, so the fight in the middle stays in sight.</summary>
        public void EdgeFog(Vector3 at, float radius, Color color, float delay = 0f)
        {
            int n = FigureStyle.Low ? AreaClouds - 1 : AreaClouds;
            for (int i = 0; i < n; i++)
            {
                float a = (i + Random.value * 0.5f) * Mathf.PI * 2f / n;
                Fog(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius * 0.85f), radius * AreaCloudSize, 1, color, delay);
            }
        }

        /// <summary>The dust of one step or hoofbeat. At most a handful are drawn in a frame, however many march.</summary>
        public void Step(Vector3 at, float size)
        {
            if (stepFrame != Time.frameCount) { stepFrame = Time.frameCount; steps = 0; }
            if (++steps > 8) return;
            at.y = WorldGround.Height(at.x, at.z) + 0.04f;
            Emit(dust, at, size, 1, Earth, 0.6f, 1.1f, 0.35f);
        }

        /// <summary>The hat of somebody who fell stays on the ground for a while.</summary>
        public void LeaveHat(Vector3 at, int owner, float turn)
        {
            int i = nextHat;
            nextHat = (nextHat + 1) % HatCapacity;
            if (hats[i] == null)
            {
                var go = new GameObject("Hat");
                go.transform.SetParent(transform, false);
                hatShapes[i] = go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
                hats[i] = go.transform;
            }
            hatShapes[i].sharedMesh = PlaceholderModels.FallenHat(owner);
            at.y = WorldGround.Height(at.x, at.z) + 0.05f;
            hats[i].localPosition = at;
            hats[i].localRotation = Quaternion.Euler(12f, turn, -9f);
            hats[i].localScale = Vector3.one;
            hats[i].gameObject.SetActive(true);
            hatBorn[i] = ViewClock.Time;
        }

        /// <summary>A quick white flash, as strong as the colour's alpha: over a figure that was hit, a blast.</summary>
        public void Flash(Vector3 at, float size, Color color, float delay = 0f)
        {
            Add(Kind.Flash, at, at, color, 0.13f, size, delay);
        }

        /// <summary>Green crosses rising around a figure being healed.</summary>
        public void Heal(Vector3 at, float height, Color color, float delay = 0f)
        {
            Add(Kind.Heal, at, at + Vector3.up * height, color, 1.1f, height, delay);
        }

        /// <summary>Rays thrown out flat from a point and up from it.</summary>
        public void Rays(Vector3 at, float radius, Color color, float life = 0.7f, float delay = 0f)
        {
            Add(Kind.Rays, at, at, color, life, radius, delay);
        }

        /// <summary>A lasso thrown in an arc, its loop closing round the target.</summary>
        public void Rope(Vector3 from, Vector3 to, Color color, float delay = 0f)
        {
            Add(Kind.Rope, from, to, color, 0.7f, 1f, delay);
        }

        /// <summary>A big cross of light: the Sawbones at work.</summary>
        public void Cross(Vector3 at, float size, Color color, float delay = 0f)
        {
            Add(Kind.Cross, at, at, color, 0.9f, size, delay);
        }

        /// <summary>A hero falls: a column of light that sinks into the ground, a closing ring, dust.</summary>
        public void Sink(Vector3 at, float height, Color color)
        {
            Add(Kind.Sink, at, at + Vector3.up * height, color, 1.2f, 0.5f);
            Add(Kind.Ring, at, at, color, 0.5f, 1.4f);
            Puff(at, 0.9f, 8, Palette.Dust, 0.1f);
        }

        /// <summary>
        /// A stick of dynamite lobbed from one point to another, tumbling, fuse spitting; on landing a fireball, a
        /// shock ring the size of the blast, dust, and a scorch mark that stays a while.
        /// </summary>
        public void Dynamite(Vector3 from, Vector3 to, float radius, float flight = 0.45f, float delay = 0f)
        {
            Add(Kind.Dynamite, from, to, Fire, flight, 1f, delay);
            float land = delay + flight;
            var ground = to;
            ground.y = WorldGround.Height(ground.x, ground.z);
            Spark(ground + Vector3.up * 0.35f, 0.9f + radius * 0.5f, Fire, land);
            Flash(ground + Vector3.up * 0.3f, 1.2f + radius * 0.4f, new Color(1f, 0.9f, 0.6f), land);
            Ring(ground, Mathf.Max(0.6f, radius), Fire, 0.5f, land);
            Puff(ground, 0.7f + radius * 0.3f, 8, Earth, land);
            if (!FigureStyle.Low)
            {
                GroundLight(ground, 1.4f + radius, Fire, 0.35f, land);
                Puff(ground, 0.35f, 6, Palette.TimberDark, land, true);
                // Two heads of dark smoke that stand over the spot for a while after the fire is gone.
                Fog(ground + Vector3.up * 0.35f, 0.75f + radius * 0.22f, 3, Soot, land + 0.06f);
                Fog(ground + Vector3.up * 0.8f, 0.6f + radius * 0.18f, 2, Soot, land + 0.2f);
            }
            Scorch(ground, Mathf.Max(0.5f, radius * 0.8f), land);
        }

        /// <summary>The Sapper's plain throw: one small stick, a spark and a little dirt. The great blast is its ability's.</summary>
        public void Stick(Vector3 from, Vector3 to, float flight)
        {
            Add(Kind.Dynamite, from, to, Fire, flight, 1f);
            to.y = WorldGround.Height(to.x, to.z);
            Spark(to + Vector3.up * 0.35f, 0.6f, Fire, flight);
            Puff(to, 0.45f, 4, Earth, flight);
        }

        /// <summary>A tonic bottle lobbed at a target, bursting in a green puff.</summary>
        public void Vial(Vector3 from, Vector3 to, float flight = 0.4f)
        {
            Add(Kind.Vial, from, to, Tonic, flight, 1f);
            Spark(to, 0.45f, Tonic, flight);
            Puff(to, 0.45f, 4, new Color(0.6f, 0.85f, 0.55f), flight);
        }

        /// <summary>
        /// A dark burnt patch on the ground that fades after a few seconds. Hits on ground that is already burnt keep
        /// that patch fresh instead of laying another over it: a dozen on one spot added up to a black hole.
        /// </summary>
        public void Scorch(Vector3 at, float radius, float delay = 0f)
        {
            float now = ViewClock.Time;
            for (int i = 0; i < usedScorch; i++)
            {
                ref var old = ref scorch[i];
                float near = Mathf.Max(old.Radius, radius) * 0.8f;
                if (now - old.Born >= ScorchLife || (old.At - at).sqrMagnitude > near * near) continue;
                if (now > old.Born) old.Born = Mathf.Max(old.Born, now - 0.2f); // past its fade-in, so it does not blink
                old.Radius = Mathf.Max(old.Radius, radius);
                return;
            }
            ref var m = ref scorch[nextScorch];
            m.At = at; m.Radius = radius; m.Born = ViewClock.Time + delay; m.Seed = nextScorch * 7 + Time.frameCount;
            nextScorch = (nextScorch + 1) % ScorchCapacity;
            if (usedScorch < ScorchCapacity) usedScorch++;
        }

        /// <summary>A puff of dust: count particles of roughly this size.</summary>
        public void Dust(Vector3 at, float size, int count)
        {
            Emit(dust, at, size, Scaled(count), Palette.Dust, 0.8f, 1.4f, 0.5f);
        }

        /// <summary>Chunks of timber and adobe thrown up and falling back: a building coming down.</summary>
        public void Debris(Vector3 at, float size, int count)
        {
            Emit(debris, at, size * 0.25f, Scaled(count), Palette.TimberDark, 0.7f, 1.2f, 2.6f);
        }

        /// <summary>Dust or smoke in a colour, now or after a delay (a puff where a shot lands).</summary>
        public void Puff(Vector3 at, float size, int count, Color color, float delay = 0f, bool chunks = false)
        {
            if (delay <= 0.005f)
            {
                if (chunks) Emit(debris, at, size * 0.25f, Scaled(count), color, 0.6f, 1f, 2.2f);
                else Emit(dust, at, size, Scaled(count), color, 0.6f, 1.1f, 0.45f);
                return;
            }
            ref var p = ref pending[nextPending];
            p.At = at; p.Size = size; p.Count = count; p.Color = color; p.Time = ViewClock.Time + delay; p.Debris = chunks; p.Fog = false;
            nextPending = (nextPending + 1) % PendingCapacity;
        }

        static int Scaled(int count) { return FigureStyle.Low ? Mathf.Max(1, count / 2) : count; }

        static void Emit(ParticleSystem ps, Vector3 at, float size, int count, Color color, float minLife, float maxLife, float kick)
        {
            if (!FogOfWar.Sees(at)) return;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = true, startColor = color };
            for (int i = 0; i < count; i++)
            {
                p.position = at + new Vector3(Random.Range(-0.3f, 0.3f) * size, Random.Range(0f, 0.2f) * size, Random.Range(-0.3f, 0.3f) * size);
                p.velocity = new Vector3(Random.Range(-0.4f, 0.4f) * kick, Random.Range(0.2f, 0.7f) * kick, Random.Range(-0.4f, 0.4f) * kick) * Mathf.Max(0.5f, size);
                p.startSize = size * Random.Range(0.6f, 1.1f);
                p.startLifetime = Random.Range(minLife, maxLife);
                ps.Emit(p, 1);
            }
        }

        void LateUpdate()
        {
            long bytes = System.GC.GetAllocatedBytesForCurrentThread();
            Draw();
            LastBytes = System.GC.GetAllocatedBytesForCurrentThread() - bytes;
        }

        void Draw()
        {
            float now = ViewClock.Time;
            for (int i = 0; i < PendingCapacity; i++)
            {
                ref var p = ref pending[i];
                if (p.Count <= 0 || now < p.Time) continue;
                if (p.Fog) EmitFog(p.At, p.Size, p.Count, p.Color);
                else if (p.Debris) Emit(debris, p.At, p.Size * 0.25f, Scaled(p.Count), p.Color, 0.6f, 1f, 2.2f);
                else Emit(dust, p.At, p.Size, Scaled(p.Count), p.Color, 0.6f, 1.1f, 0.45f);
                p.Count = 0;
            }

            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            var camPos = cam.transform.position;
            var right = cam.transform.right;
            var up = cam.transform.up;
            bool low = FigureStyle.Low;
            lines.Begin();
            flashes.Begin();
            rings.Begin();
            scorches.Begin();
            int live = 0;
            for (int i = 0; i < used; i++)
            {
                ref var f = ref fx[i];
                float age = (now - f.Born) / f.Life;
                if (age < 0f || age >= 1f) continue;
                if (!FogOfWar.Sees(f.From) && !FogOfWar.Sees(f.To)) continue; // fog of war: a shot shows when either end does
                live++;
                float fade = 1f - age;
                var c = f.Color;
                c.a = fade;
                var col = (Color32)c;
                switch (f.Kind)
                {
                    case Kind.Bullet:
                    {
                        // A bright streak travelling to the target, then the impact spark.
                        var head = Vector3.Lerp(f.From, f.To, Mathf.Clamp01(age * 2.2f));
                        var tail = Vector3.Lerp(f.From, f.To, Mathf.Clamp01(age * 2.2f - 0.45f));
                        lines.Line(tail, head, 0.05f, new Color32(255, 196, 96, col.a), camPos);
                        lines.Line(Vector3.Lerp(tail, head, 0.5f), head, 0.03f, new Color32(255, 250, 230, 255), camPos);
                        if (age > 0.42f) flashes.Billboard(f.To, right * 0.3f * fade, up * 0.3f * fade, new Color32(255, 214, 140, col.a));
                        break;
                    }
                    case Kind.Fist:
                    {
                        // A fat knuckle of a slug, slower than a bullet, with a short smear behind it and a thump where it lands.
                        float t = Mathf.Clamp01(age * 1.45f);
                        var head = Vector3.Lerp(f.From, f.To, t);
                        var tail = Vector3.Lerp(f.From, f.To, Mathf.Max(0f, t - 0.16f));
                        lines.Line(tail, head, 0.13f, col, camPos);
                        if (t < 1f) flashes.Billboard(head, right * 0.24f, up * 0.24f, col);
                        else flashes.Billboard(f.To, right * 0.4f * fade, up * 0.4f * fade, col);
                        break;
                    }
                    case Kind.Melee:
                    {
                        // A swept arc in front of the swinger, then the impact flash on the target.
                        var toward = f.To - f.From;
                        toward.y = 0f;
                        if (toward.sqrMagnitude > 1e-4f)
                        {
                            toward.Normalize();
                            var side = new Vector3(-toward.z, 0f, toward.x);
                            float sweep = Mathf.Clamp01(age * 2.5f);
                            const int segs = 7;
                            var prev = Vector3.zero;
                            for (int s = 0; s <= segs; s++)
                            {
                                float a = Mathf.Lerp(-1.1f, 1.1f, s / (float)segs * sweep);
                                var p = f.From + (toward * Mathf.Cos(a) + side * Mathf.Sin(a)) * 0.6f + Vector3.up * (0.25f - s * 0.06f);
                                if (s > 0) lines.Line(prev, p, (0.05f + 0.07f * s / segs) * fade, col, camPos);
                                prev = p;
                            }
                        }
                        if (age > 0.25f) flashes.Billboard(f.To + Vector3.up * 0.1f, right * 0.42f * fade, up * 0.42f * fade, col);
                        break;
                    }
                    case Kind.Arc:
                    {
                        // Forked lightning re-drawn every frame, so it crackles: a white core in a coloured glow, and
                        // two short forks off the main bolt.
                        const int segs = 8;
                        var prev = f.From;
                        int frame = (int)(now * 30f); // on the view clock: the bolt holds its shape while the match is paused
                        var core = new Color32(235, 245, 255, col.a);
                        float len = (f.To - f.From).magnitude;
                        float wild = Mathf.Clamp(len * 0.08f, 0.15f, 0.45f);
                        for (int s = 1; s <= segs; s++)
                        {
                            var p = Vector3.Lerp(f.From, f.To, s / (float)segs);
                            if (s < segs)
                                p += new Vector3(Noise.Hash(f.Seed, s, frame) - 0.5f, Noise.Hash(f.Seed, s + 9, frame) - 0.5f, Noise.Hash(f.Seed, s + 17, frame) - 0.5f) * (wild * 2f);
                            lines.Line(prev, p, 0.085f, col, camPos);
                            lines.Line(prev, p, 0.028f, core, camPos);
                            if (!low && (s == 3 || s == 6))
                            {
                                var fork = p + new Vector3(Noise.Hash(f.Seed, s + 31, frame) - 0.5f, -0.3f - Noise.Hash(f.Seed, s + 41, frame) * 0.3f, Noise.Hash(f.Seed, s + 53, frame) - 0.5f) * 0.7f;
                                lines.Line(p, fork, 0.05f, col, camPos);
                            }
                            prev = p;
                        }
                        flashes.Billboard(f.From, right * 0.32f, up * 0.32f, col);
                        flashes.Billboard(f.To, right * 0.6f * fade, up * 0.6f * fade, col);
                        break;
                    }
                    case Kind.Ring:
                    {
                        float grow = 1f - (1f - age) * (1f - age);
                        // A wave running out over the ground: a broad faint band with a brighter front, gone as it arrives.
                        float edge = Mathf.Lerp(0.2f, f.Size, grow), broad = Mathf.Min(0.5f, f.Size * 0.3f);
                        var pale = col; pale.a = (byte)(col.a * 0.3f * fade);
                        var front = col; front.a = (byte)(col.a * 0.7f);
                        GroundRing(f.From, Mathf.Max(0.05f, edge - broad * 0.5f), broad, pale);
                        GroundRing(f.From, edge, 0.06f * fade + 0.015f, front);
                        break;
                    }
                    case Kind.Lob:
                    {
                        // A spark on a high arc to its target.
                        float t = Mathf.Clamp01(age * 1.25f);
                        var p = Arc(f.From, f.To, t, 1.6f);
                        var q = Arc(f.From, f.To, Mathf.Max(0f, t - 0.08f), 1.6f);
                        lines.Line(q, p, 0.05f, col, camPos);
                        if (t < 1f) flashes.Billboard(p, right * 0.16f, up * 0.16f, col);
                        break;
                    }
                    case Kind.Dynamite:
                    case Kind.Vial:
                    {
                        // A tumbling stick (or bottle) on a high arc, a trail of fuse sparks behind it.
                        float t = age;
                        float apex = f.Kind == Kind.Dynamite ? 1.5f : 1.1f;
                        var p = Arc(f.From, f.To, t, apex);
                        float spin = (now - f.Born) * (f.Kind == Kind.Dynamite ? 18f : 12f);
                        var axis = (right * Mathf.Cos(spin) + up * Mathf.Sin(spin)) * (f.Kind == Kind.Dynamite ? 0.13f : 0.08f);
                        var body = f.Kind == Kind.Dynamite ? new Color32(190, 45, 35, 255) : new Color32(90, 220, 110, 255);
                        lines.Line(p - axis, p + axis, f.Kind == Kind.Dynamite ? 0.07f : 0.09f, body, camPos);
                        flashes.Billboard(p + axis, right * 0.12f, up * 0.12f, new Color32(255, 210, 120, 255));
                        if (!low)
                            for (int k = 1; k <= 3; k++)
                            {
                                var q = Arc(f.From, f.To, Mathf.Max(0f, t - k * 0.05f), apex);
                                byte a = (byte)(200 / k);
                                flashes.Billboard(q, right * 0.06f, up * 0.06f, new Color32(255, 180, 90, a));
                            }
                        break;
                    }
                    case Kind.Pillar:
                    {
                        float rise = Mathf.Clamp01(age * 3f);
                        var top = Vector3.Lerp(f.From, f.To, rise);
                        float w = f.Size * (1f - age * 0.6f);
                        col.a /= 2;
                        lines.Line(f.From, top, w, col, camPos);
                        lines.Line(f.From, top, w * 0.35f, col, camPos);
                        GroundRing(f.From, 0.5f + age * 0.9f, 0.1f * fade, col);
                        break;
                    }
                    case Kind.Sink:
                    {
                        // The column comes down from above into the ground and the ring closes on it.
                        float drop = Mathf.Clamp01(age * 1.4f);
                        var top = Vector3.Lerp(f.To, f.From, drop);
                        float w = f.Size * fade;
                        lines.Line(f.From, top, w, col, camPos);
                        lines.Line(f.From, top, w * 0.3f, col, camPos);
                        GroundRing(f.From, Mathf.Lerp(1.3f, 0.15f, age), 0.12f * fade + 0.03f, col);
                        break;
                    }
                    case Kind.Slash:
                    {
                        float s = f.Size * Mathf.Clamp01(age * 4f);
                        var a = right * s + up * s * 0.6f;
                        var b = right * s - up * s * 0.6f;
                        lines.Line(f.From - a, f.From + a, 0.09f * fade + 0.02f, col, camPos);
                        lines.Line(f.From - b, f.From + b, 0.09f * fade + 0.02f, col, camPos);
                        break;
                    }
                    case Kind.Spark:
                    {
                        float s = f.Size * (0.6f + age * 0.8f);
                        flashes.Billboard(f.From, right * s * fade, up * s * fade, col);
                        flashes.Billboard(f.From, right * s * 0.35f, up * s * 1.6f * fade, col);
                        flashes.Billboard(f.From, right * s * 1.6f * fade, up * s * 0.35f, col);
                        break;
                    }
                    case Kind.Light:
                    {
                        // Flat on the ground, so the dirt and the legs near it light up for a moment.
                        float s = f.Size * (0.85f + age * 0.3f);
                        var at = f.From + Vector3.up * 0.07f;
                        var warm = col; warm.a = (byte)(col.a * 0.55f);
                        var x = new Vector3(s, 0f, 0f); var z = new Vector3(0f, 0f, s);
                        flashes.Quad(at - x - z, at - x + z, at + x + z, at + x - z, warm);
                        break;
                    }
                    case Kind.Muzzle:
                    {
                        // A star of flame at the muzzle and a tongue of it along the line of fire.
                        float s = f.Size * (1f - age * 0.4f);
                        var hot = new Color32(255, 236, 170, col.a);
                        flashes.Billboard(f.From, right * s, up * s, col);
                        flashes.Billboard(f.From, right * s * 0.3f, up * s * 0.3f, hot);
                        lines.Line(f.From, Vector3.Lerp(f.From, f.To, 0.6f), s * 0.5f, col, camPos);
                        lines.Line(f.From, f.To, s * 0.2f, hot, camPos);
                        break;
                    }
                    case Kind.Flash:
                    {
                        var white = new Color32(255, 255, 255, (byte)(col.a * f.Color.a * 0.8f));
                        float s = f.Size * (0.7f + age * 0.5f);
                        flashes.Billboard(f.From, right * s, up * s, white);
                        break;
                    }
                    case Kind.Heal:
                    {
                        // Five small crosses rising around the figure and fading as they go.
                        int n = low ? 3 : 5;
                        for (int k = 0; k < n; k++)
                        {
                            float a = f.Seed * 0.7f + k * (Mathf.PI * 2f / n);
                            float rise = Mathf.Repeat(age + k * 0.13f, 1f);
                            var p = f.From + new Vector3(Mathf.Cos(a) * 0.45f, 0.2f + rise * f.Size, Mathf.Sin(a) * 0.45f);
                            var cc = col; cc.a = (byte)(255 * Mathf.Clamp01((1f - rise) * 1.6f) * fade);
                            flashes.Billboard(p, right * 0.12f, up * 0.04f, cc);
                            flashes.Billboard(p, right * 0.04f, up * 0.12f, cc);
                        }
                        GroundRing(f.From, 0.55f + age * 0.25f, 0.06f * fade, col);
                        break;
                    }
                    case Kind.Cross:
                    {
                        float s = f.Size * (0.6f + Mathf.Min(1f, age * 5f) * 0.4f);
                        var p = f.From + Vector3.up * (age * 0.6f);
                        flashes.Billboard(p, right * s, up * s * 0.3f, col);
                        flashes.Billboard(p, right * s * 0.3f, up * s, col);
                        break;
                    }
                    case Kind.Rays:
                    {
                        // Rays out along the ground and up, spreading and fading.
                        int n = low ? 6 : 9;
                        float reach = Mathf.Lerp(0.3f, f.Size, 1f - (1f - age) * (1f - age));
                        for (int k = 0; k < n; k++)
                        {
                            float a = k * (Mathf.PI * 2f / n) + f.Seed * 0.1f;
                            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                            rings.GroundLine(f.From + d * (reach * 0.45f) + Vector3.up * 0.07f, f.From + d * reach + Vector3.up * 0.07f, 0.13f * fade, col);
                        }
                        if (!low)
                            for (int k = 0; k < 6; k++)
                            {
                                float a = k * (Mathf.PI / 3f) + f.Seed;
                                var d = new Vector3(Mathf.Cos(a) * 0.35f, 1f, Mathf.Sin(a) * 0.35f);
                                lines.Line(f.From + d * (reach * 0.4f), f.From + d * (reach * 1.1f), 0.06f * fade, col, camPos);
                            }
                        break;
                    }
                    case Kind.Rope:
                    {
                        // The loop flies out on a flat arc, then the rope runs back taut while the loop cinches.
                        float t = Mathf.Clamp01(age * 2.2f);
                        var tip = Arc(f.From, f.To, t, 0.6f);
                        const int segs = 8;
                        var prev = f.From;
                        for (int s = 1; s <= segs; s++)
                        {
                            float u = s / (float)segs;
                            var p = Arc(f.From, tip, u, 0.6f * t * (1f - age));
                            lines.Line(prev, p, 0.035f, col, camPos);
                            prev = p;
                        }
                        float loop = Mathf.Lerp(0.45f, age > 0.45f ? 0.22f : 0.45f, Mathf.Clamp01((age - 0.45f) * 5f));
                        var lp = tip;
                        for (int s = 0; s < 10; s++)
                        {
                            float a0 = s * (Mathf.PI * 2f / 10f), a1 = a0 + Mathf.PI * 2f / 10f;
                            var p0 = lp + right * (Mathf.Cos(a0) * loop) + up * (Mathf.Sin(a0) * loop * 0.6f);
                            var p1 = lp + right * (Mathf.Cos(a1) * loop) + up * (Mathf.Sin(a1) * loop * 0.6f);
                            lines.Line(p0, p1, 0.035f, col, camPos);
                        }
                        break;
                    }
                }
            }
            Live = live;

            for (int i = 0; i < HatCapacity; i++)
            {
                if (hats[i] == null || !hats[i].gameObject.activeSelf) continue;
                float left = HatLife - (now - hatBorn[i]);
                if (left <= 0f) hats[i].gameObject.SetActive(false);
                else if (left < 1f) hats[i].localScale = Vector3.one * left;
            }

            int marks = 0;
            for (int i = 0; i < usedScorch; i++)
            {
                ref var m = ref scorch[i];
                float age = now - m.Born;
                if (age < 0f || age >= ScorchLife || !FogOfWar.Sees(m.At)) continue;
                marks++;
                float a = Mathf.Clamp01((ScorchLife - age) / 2.5f) * Mathf.Clamp01(age * 8f);
                var col = new Color32(64, 46, 34, (byte)(95 * a)); // burnt earth, never a black hole
                float r = m.Radius * (0.9f + Mathf.Min(age, 0.2f) * 0.5f);
                float y = m.At.y + 0.05f;
                float turn = m.Seed * 0.37f;
                var u = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * r;
                var v = new Vector3(-u.z, 0f, u.x) * 0.85f;
                var c0 = new Vector3(m.At.x, y, m.At.z);
                scorches.Quad(c0 - u - v, c0 - u + v, c0 + u + v, c0 + u - v, col);
                if (!low) scorches.Quad(c0 - u * 0.5f - v * 0.6f + u * 0.3f, c0 - u * 0.5f + v * 0.6f + u * 0.3f, c0 + u * 0.8f + v * 0.6f, c0 + u * 0.8f - v * 0.6f, col);
            }
            Scorches = marks;
            lines.End();
            flashes.End();
            rings.End();
            scorches.End();
        }

        static Vector3 Arc(Vector3 from, Vector3 to, float t, float apex)
        {
            return Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * apex);
        }

        void GroundRing(Vector3 center, float radius, float width, Color32 col)
        {
            int segments = FigureStyle.Low ? 18 : 28;
            float y = center.y + 0.06f;
            float step = Mathf.PI * 2f / segments;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * step, a1 = a0 + step;
                var p0 = new Vector3(center.x + Mathf.Cos(a0) * radius, y, center.z + Mathf.Sin(a0) * radius);
                var p1 = new Vector3(center.x + Mathf.Cos(a1) * radius, y, center.z + Mathf.Sin(a1) * radius);
                rings.GroundLine(p0, p1, width, col);
            }
        }

        static ParticleSystem DustSystem(Transform parent, Material soft, string name, int max, float gravity, float swell = 1.8f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startColor = Palette.Dust;
            main.gravityModifier = gravity;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = gravity > 0f
                ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.6f))
                : new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, swell));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                gravity > 0f
                    ? new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) }
                    : new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0.4f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            if (gravity > 0f)
            {
                var collision = ps.collision;
                collision.enabled = true;
                collision.type = ParticleSystemCollisionType.Planes;
                collision.dampen = 0.6f;
                collision.bounce = 0.2f;
                var floor = new GameObject("Floor").transform;
                floor.SetParent(go.transform, false);
                collision.SetPlane(0, floor);
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = soft;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }
    }
}
