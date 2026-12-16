using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Draws one building: scaffolding that fills in with build progress, the finished model, its spinning and
    /// smoking parts once it works, and the electric-blue glow while powered.
    /// </summary>
    public sealed class BuildingView : MonoBehaviour
    {
        public int EntityId;
        public int Owner;
        public int Def;
        /// <summary>Wall-edge round: a wall or gate's joins and the Town Wall level its model was drawn for.</summary>
        public int Links, GateLinks, WallLevel;

        public ModelParts Parts { get; private set; }
        public bool Complete { get; private set; }
        public bool Powered { get; private set; }
        /// <summary>Aim point for shots at this building.</summary>
        public Vector3 Center { get { return transform.position + Vector3.up * (Parts.Height * 0.35f); } }

        /// <summary>The point on this building's walls nearest to from, where a hit lands and can be seen.</summary>
        public Vector3 SurfaceToward(Vector3 from)
        {
            var c = transform.position;
            float hx = Parts.Footprint.x * 0.5f, hz = Parts.Footprint.y * 0.5f;
            return new Vector3(Mathf.Clamp(from.x, c.x - hx, c.x + hx), c.y + Mathf.Min(0.8f, Parts.Height * 0.5f),
                Mathf.Clamp(from.z, c.z - hz, c.z + hz));
        }

        /// <summary>The building's level (or the hall's tier); each one above the first draws it 6% bigger.</summary>
        public int Level = 1;

        float shownProgress = -1f;
        int shownLevel = -1;
        CombatEffects effects;
        int collapseStep;
        bool shownComplete, shownPowered, initialised;
        int lastCooldown;
        float collapseStart = -1f;

        public void Init(int id, int owner, int def, ModelParts parts)
        {
            EntityId = id; Owner = owner; Def = def; Parts = parts;
        }

        /// <summary>Brings the drawing up to date with the building's state. Returns true when it just finished.</summary>
        public bool Apply(Building b, BuildingDef def)
        {
            Complete = b.Complete;
            Powered = b.Powered;
            float progress = b.Complete ? 1f : def.buildTicks <= 0 ? 1f : Mathf.Clamp01(b.BuildProgress / (float)def.buildTicks);
            bool justFinished = initialised && b.Complete && !shownComplete;
            if (!initialised || b.Complete != shownComplete)
            {
                if (Parts.Scaffold != null) Parts.Scaffold.SetActive(!b.Complete);
                Parts.Spinning = b.Complete;
                Parts.SetSmoking(b.Complete);
                shownComplete = b.Complete;
            }
            if (!Mathf.Approximately(progress, shownProgress) || Level != shownLevel)
            {
                // Rises out of its foundation inside the scaffolding as the builder works.
                float grow = 1f + 0.06f * Mathf.Clamp(Level - 1, 0, 5);
                Parts.Body.localScale = new Vector3(grow, Mathf.Lerp(0.06f, 1f, progress) * grow, grow);
                shownProgress = progress;
                shownLevel = Level;
            }
            bool glow = b.Complete && b.Powered;
            if (!initialised || glow != shownPowered)
            {
                if (Parts.Glow != null) Parts.Glow.SetActive(glow);
                shownPowered = glow;
            }
            initialised = true;
            return justFinished;
        }

        /// <summary>True on the tick a tower's cooldown restarts, which is the tick it fired.</summary>
        public bool Fired(Building b)
        {
            bool fired = b.Cooldown > lastCooldown;
            lastCooldown = b.Cooldown;
            if (fired) LastShot = Time.time;
            return fired;
        }

        /// <summary>When this tower last fired (Time.time), or -1: its range ring shows for a while after.</summary>
        public float LastShot { get; private set; } = -100f;

        /// <summary>Starts the fall: the building shudders, tilts and sinks into its own dust, throwing up debris.</summary>
        public void Collapse() { Collapse(null); }

        public void Collapse(CombatEffects fx)
        {
            effects = fx;
            collapseStart = Time.time;
            collapseStep = 0;
            if (effects != null)
            {
                float size = Mathf.Max(Parts.Footprint.x, Parts.Footprint.y);
                effects.Dust(transform.position, 1.1f * size, 10 + (int)(size * 6f));
                effects.Debris(transform.position + Vector3.up * Parts.Height * 0.5f, size, 10 + (int)(size * 8f));
                effects.Ring(transform.position, size * 1.4f, Palette.Dust, 0.8f);
            }
            Parts.SetSmoking(false);
            Parts.Spinning = false;
            if (Parts.Glow != null) Parts.Glow.SetActive(false);
            if (Parts.Scaffold != null) Parts.Scaffold.SetActive(false);
        }

        void Update()
        {
            if (collapseStart < 0f) return;
            float t = (Time.time - collapseStart) / 1.6f;
            if (t >= 1f) { Destroy(gameObject); return; }
            // Two more billows of dust as it goes down.
            if (effects != null && collapseStep < 2 && t > 0.3f + collapseStep * 0.3f)
            {
                collapseStep++;
                float size = Mathf.Max(Parts.Footprint.x, Parts.Footprint.y);
                effects.Dust(transform.position + Vector3.up * 0.3f, 1.3f * size, 8 + (int)(size * 4f));
            }
            float shake = t < 0.35f ? Mathf.Sin(Time.time * 70f) * 0.05f * (1f - t / 0.35f) : 0f;
            float sink = Mathf.Max(0f, t - 0.15f) / 0.85f;
            Parts.Body.localPosition = new Vector3(shake, -sink * sink * Parts.Height, 0f);
            Parts.Body.localRotation = Quaternion.Euler(sink * 11f, 0f, sink * 7f);
        }
    }
}
