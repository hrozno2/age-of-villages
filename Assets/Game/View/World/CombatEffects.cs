using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Short-lived feedback that makes fights read at a glance: bright tracers for shots, crackling electric arcs
    /// for sparkers and powered towers, muzzle and impact flashes, and dust puffs for melee hits, deaths, finished
    /// and fallen buildings. Fixed-size pools; nothing allocates per shot.
    /// </summary>
    public sealed class CombatEffects : MonoBehaviour
    {
        public enum Kind : byte { Bullet, Melee, Arc }

        struct Fx
        {
            public Vector3 From, To;
            public Color Color;
            public float Born, Life;
            public Kind Kind;
            public int Seed;
        }

        const int Capacity = 192;
        readonly Fx[] fx = new Fx[Capacity];
        int next, live;
        QuadBatch lines, flashes;
        ParticleSystem dust;
        Camera cam;

        void Awake()
        {
            var art = ViewArt.Require();
            lines = new QuadBatch("Tracers", transform, art.OverlayGlow);
            flashes = new QuadBatch("Flashes", transform, art.SoftGlow);
            dust = DustSystem(transform, art.Soft);
        }

        /// <summary>A shot from one point to another, drawn as the given kind.</summary>
        public void Shot(Vector3 from, Vector3 to, Kind kind, Color color)
        {
            ref var f = ref fx[next];
            f.From = from; f.To = to; f.Color = color; f.Born = Time.time; f.Kind = kind;
            f.Life = kind == Kind.Arc ? 0.3f : kind == Kind.Melee ? 0.26f : 0.2f;
            f.Seed = next * 31 + Time.frameCount;
            next = (next + 1) % Capacity;
            if (live < Capacity) live++;
            if (kind == Kind.Melee) Dust(to, 0.5f, 3);
        }

        /// <summary>A puff of dust: count particles of roughly this size.</summary>
        public void Dust(Vector3 at, float size, int count)
        {
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            for (int i = 0; i < count; i++)
            {
                p.position = at + new Vector3(Random.Range(-0.3f, 0.3f) * size, Random.Range(0f, 0.2f) * size, Random.Range(-0.3f, 0.3f) * size);
                p.velocity = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.2f, 0.7f), Random.Range(-0.4f, 0.4f)) * size;
                p.startSize = size * Random.Range(0.6f, 1.1f);
                p.startLifetime = Random.Range(0.8f, 1.4f);
                dust.Emit(p, 1);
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
            for (int i = 0; i < live; i++)
            {
                ref var f = ref fx[i];
                float age = (now - f.Born) / f.Life;
                if (age < 0f || age >= 1f) continue;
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
                        lines.Line(tail, head, 0.06f, col, camPos);
                        if (age < 0.35f) flashes.Billboard(f.From, right * 0.22f, up * 0.22f, col);
                        if (age > 0.4f) flashes.Billboard(f.To, right * 0.16f * fade, up * 0.16f * fade, col);
                        break;
                    }
                    case Kind.Melee:
                        flashes.Billboard(f.To + Vector3.up * 0.1f, right * 0.4f * fade, up * 0.4f * fade, col);
                        break;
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
                            lines.Line(prev, p, 0.07f, col, camPos);
                            prev = p;
                        }
                        flashes.Billboard(f.From, right * 0.3f, up * 0.3f, col);
                        flashes.Billboard(f.To, right * 0.55f * fade, up * 0.55f * fade, col);
                        break;
                    }
                }
            }
            lines.End();
            flashes.End();
        }

        static ParticleSystem DustSystem(Transform parent, Material soft)
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            main.startColor = Palette.Dust;
            main.gravityModifier = -0.02f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.8f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0.4f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = soft;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }
    }
}
