using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The moving and switchable pieces of one placeholder model: the body (scaled while under construction), the
    /// glow shown while powered, scaffolding, spinning parts (windmill fan, saw blade, mine wheel), flags and smoke.
    /// Animates the spinners and flags itself; the owning view decides what is shown.
    /// </summary>
    public sealed class ModelParts : MonoBehaviour
    {
        public Transform Body;
        public GameObject Glow;
        public GameObject Scaffold;
        public Transform[] Spinners;
        public Vector3[] SpinAxes;
        public float[] SpinSpeeds;
        public Transform[] Flags;
        public ParticleSystem[] Smoke;
        /// <summary>Parts that flap about their pivot's z axis (wings), and the side each is on (-1 left, 1 right).</summary>
        public Transform[] Flaps = new Transform[0];
        public float[] FlapSides = new float[0];
        /// <summary>Height of the finished model, in world units; overlays float above it.</summary>
        public float Height = 1f;
        /// <summary>A tower's outline, for its chains at Death March; null on anything else.</summary>
        internal PlaceholderModels.Outline Outline;
        /// <summary>Footprint in tiles (x, z).</summary>
        public Vector2 Footprint = Vector2.one;
        /// <summary>A building's door along its front, from the middle; NaN, or far outside the footprint, without one.</summary>
        public float Door = float.NaN;

        /// <summary>Spinners turn only while this is set (a finished, working building).</summary>
        public bool Spinning = true;

        float phase;
        Quaternion[] flagRest;

        void Awake()
        {
            phase = Random.Range(0f, 10f);
        }

        void Update()
        {
            float dt = ViewClock.Delta;
            if (Spinning && Spinners != null)
                for (int i = 0; i < Spinners.Length; i++)
                    Spinners[i].Rotate(SpinAxes[i], SpinSpeeds[i] * dt, Space.Self);

            if (Flags == null || Flags.Length == 0) return;
            if (flagRest == null || flagRest.Length != Flags.Length)
            {
                // Parts are wired after AddComponent, so the flags' rest poses are captured on first use.
                flagRest = new Quaternion[Flags.Length];
                for (int i = 0; i < Flags.Length; i++) flagRest[i] = Flags[i].localRotation;
            }
            float t = ViewClock.Time + phase;
            for (int i = 0; i < Flags.Length; i++)
            {
                float yaw = Mathf.Sin(t * 2.1f + i) * 14f + Mathf.Sin(t * 5.3f + i * 2f) * 5f;
                Flags[i].localRotation = flagRest[i] * Quaternion.Euler(0f, yaw, 0f);
            }
        }

        /// <summary>Shows the smoke emitters or stops them (letting live puffs fade out).</summary>
        public void SetSmoking(bool on)
        {
            if (Smoke == null) return;
            for (int i = 0; i < Smoke.Length; i++)
            {
                var ps = Smoke[i];
                if (on && !ps.isEmitting) ps.Play(true);
                else if (!on && ps.isEmitting) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
