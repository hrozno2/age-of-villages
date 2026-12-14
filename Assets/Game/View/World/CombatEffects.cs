using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Short-lived feedback that makes fights read at a glance: tracers with a muzzle flash and an impact spark for
    /// shots, a swept arc for melee swings, crackling electric arcs, expanding ground rings for splash and abilities,
    /// a lobbed spark for thrown dynamite, light pillars for level-ups and respawns, and dust and debris for hits,
    /// deaths and falling buildings. Fixed-size pools that overwrite their oldest entry; nothing allocates per shot.
    /// </summary>
    public sealed class CombatEffects : MonoBehaviour
    {
        public enum Kind : byte { Bullet, Melee, Arc, Ring, Lob, Pillar, Slash, Spark }

        struct Fx
        {
            public Vector3 From, To;
            public Color Color;
            public float Born, Life, Size;
            public Kind Kind;
            public int Seed;
        }

        /// <summary>How many effects can be alive at once; the oldest is reused past this.</summary>
        public const int Capacity = 384;
        readonly Fx[] fx = new Fx[Capacity];
        int next, used;
        QuadBatch lines, flashes, rings;
        ParticleSystem dust, debris;
        Camera cam;

        /// <summary>Effect slots ever used (at most <see cref="Capacity"/>).</summary>
        public int PoolSize { get { return used; } }

        /// <summary>Effects still on screen this frame.</summary>
        public int Live { get; private set; }

        /// <summary>The particle budget of the dust and debris systems together (fixed).</summary>
        public int ParticleBudget { get { return dust.main.maxParticles + debris.main.maxParticles; } }

        public int ParticlesAlive { get { return dust.particleCount + debris.particleCount; } }

        void Awake()
        {
            var art = ViewArt.Require();
            lines = new QuadBatch("Tracers", transform, art.OverlayGlow);
            flashes = new QuadBatch("Flashes", transform, art.SoftGlow);
            rings = new QuadBatch("Effect rings", transform, art.OverlayGlow);
            dust = DustSystem(transform, art.Soft, "Dust", 500, -0.02f);
            debris = DustSystem(transform, art.Soft, "Debris", 300, 1.6f);
        }

        ref Fx Add(Kind kind, Vector3 from, Vector3 to, Color color, float life, float size, float delay = 0f)
        {
            ref var f = ref fx[next];
            f.From = from; f.To = to; f.Color = color; f.Born = Time.time + delay; f.Kind = kind; f.Life = life; f.Size = size;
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

        /// <summary>A shot that starts after a delay (a fan of quick shots).</summary>
        public void Shot(Vector3 from, Vector3 to, Kind kind, Color color, float delay)
        {
            float life = kind == Kind.Arc ? 0.3f : kind == Kind.Melee ? 0.3f : kind == Kind.Lob ? 0.55f : 0.22f;
            Add(kind, from, to, color, life, 1f, delay);
            if (kind == Kind.Melee) Dust(to, 0.5f, 3);
        }

        /// <summary>A ring on the ground that grows to radius and fades: splash, a blast's area, a hymn's reach.</summary>
        public void Ring(Vector3 center, float radius, Color color, float life = 0.45f, float delay = 0f)
        {
            Add(Kind.Ring, center, center, color, life, radius, delay);
        }

        /// <summary>A column of light rising from the ground: level-ups (gold) and respawns (pale).</summary>
        public void Pillar(Vector3 at, float height, Color color, float life = 1.1f)
        {
            Add(Kind.Pillar, at, at + Vector3.up * height, color, life, 0.45f);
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

        /// <summary>A puff of dust: count particles of roughly this size.</summary>
        public void Dust(Vector3 at, float size, int count)
        {
            Emit(dust, at, size, count, Palette.Dust, 0.8f, 1.4f, 0.5f);
        }

        /// <summary>Chunks of timber and adobe thrown up and falling back: a building coming down.</summary>
        public void Debris(Vector3 at, float size, int count)
        {
            Emit(debris, at, size * 0.25f, count, Palette.TimberDark, 0.7f, 1.2f, 2.6f);
        }

        static void Emit(ParticleSystem ps, Vector3 at, float size, int count, Color color, float minLife, float maxLife, float kick)
        {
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
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            var camPos = cam.transform.position;
            var right = cam.transform.right;
            var up = cam.transform.up;
            float now = Time.time;
            lines.Begin();
            flashes.Begin();
            rings.Begin();
            int live = 0;
            for (int i = 0; i < used; i++)
            {
                ref var f = ref fx[i];
                float age = (now - f.Born) / f.Life;
                if (age < 0f || age >= 1f) continue;
                live++;
                float fade = 1f - age;
                var c = f.Color;
                c.a = fade;
                var col = (Color32)c;
                switch (f.Kind)
                {
                    case Kind.Bullet:
                    {
                        // A bright streak travelling to the target, with a muzzle flash and an impact spark.
                        var head = Vector3.Lerp(f.From, f.To, Mathf.Clamp01(age * 2.2f));
                        var tail = Vector3.Lerp(f.From, f.To, Mathf.Clamp01(age * 2.2f - 0.45f));
                        lines.Line(tail, head, 0.07f, col, camPos);
                        if (age < 0.3f) flashes.Billboard(f.From, right * 0.3f, up * 0.3f, col);
                        if (age > 0.42f) flashes.Billboard(f.To, right * 0.22f * fade, up * 0.22f * fade, col);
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
                            const int segs = 6;
                            var prev = Vector3.zero;
                            for (int s = 0; s <= segs; s++)
                            {
                                float a = Mathf.Lerp(-1.1f, 1.1f, s / (float)segs * sweep);
                                var p = f.From + (toward * Mathf.Cos(a) + side * Mathf.Sin(a)) * 0.55f + Vector3.up * (0.1f - s * 0.03f);
                                if (s > 0) lines.Line(prev, p, 0.08f * fade, col, camPos);
                                prev = p;
                            }
                        }
                        if (age > 0.25f) flashes.Billboard(f.To + Vector3.up * 0.1f, right * 0.4f * fade, up * 0.4f * fade, col);
                        break;
                    }
                    case Kind.Arc:
                    {
                        // A jagged bolt re-drawn every frame, so it crackles.
                        const int segs = 7;
                        var prev = f.From;
                        int frame = Time.frameCount;
                        for (int s = 1; s <= segs; s++)
                        {
                            var p = Vector3.Lerp(f.From, f.To, s / (float)segs);
                            if (s < segs)
                                p += new Vector3(Noise.Hash(f.Seed, s, frame) - 0.5f, Noise.Hash(f.Seed, s + 9, frame) - 0.5f, Noise.Hash(f.Seed, s + 17, frame) - 0.5f) * 0.35f;
                            lines.Line(prev, p, 0.08f, col, camPos);
                            prev = p;
                        }
                        flashes.Billboard(f.From, right * 0.3f, up * 0.3f, col);
                        flashes.Billboard(f.To, right * 0.55f * fade, up * 0.55f * fade, col);
                        break;
                    }
                    case Kind.Ring:
                    {
                        float grow = 1f - (1f - age) * (1f - age);
                        GroundRing(f.From, Mathf.Lerp(0.2f, f.Size, grow), 0.16f * fade + 0.04f, col);
                        if (age < 0.5f) GroundRing(f.From, Mathf.Lerp(0.1f, f.Size * 0.8f, grow), 0.08f, col);
                        break;
                    }
                    case Kind.Lob:
                    {
                        // A spark on a high arc to its target.
                        float t = Mathf.Clamp01(age * 1.25f);
                        var p = Vector3.Lerp(f.From, f.To, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 1.6f);
                        var q = Vector3.Lerp(f.From, f.To, Mathf.Max(0f, t - 0.08f)) + Vector3.up * (Mathf.Sin(Mathf.Max(0f, t - 0.08f) * Mathf.PI) * 1.6f);
                        lines.Line(q, p, 0.05f, col, camPos);
                        if (t < 1f) flashes.Billboard(p, right * 0.16f, up * 0.16f, col);
                        break;
                    }
                    case Kind.Pillar:
                    {
                        float rise = Mathf.Clamp01(age * 3f);
                        var top = Vector3.Lerp(f.From, f.To, rise);
                        float w = f.Size * (1f - age * 0.6f);
                        lines.Line(f.From, top, w, col, camPos);
                        lines.Line(f.From, top, w * 0.35f, col, camPos);
                        GroundRing(f.From, 0.5f + age * 0.9f, 0.1f * fade, col);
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
                }
            }
            Live = live;
            lines.End();
            flashes.End();
            rings.End();
        }

        void GroundRing(Vector3 center, float radius, float width, Color32 col)
        {
            const int segments = 28;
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

        static ParticleSystem DustSystem(Transform parent, Material soft, string name, int max, float gravity)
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
                : new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.8f));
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
