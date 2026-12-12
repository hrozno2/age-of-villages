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

        float shownProgress = -1f;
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
            if (!Mathf.Approximately(progress, shownProgress))
            {
                // Rises out of its foundation inside the scaffolding as the builder works.
                Parts.Body.localScale = new Vector3(1f, Mathf.Lerp(0.06f, 1f, progress), 1f);
                shownProgress = progress;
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
            return fired;
        }

        /// <summary>Starts the fall: the building tilts and sinks into its own dust, then removes itself.</summary>
        public void Collapse()
        {
            collapseStart = Time.time;
            Parts.SetSmoking(false);
            Parts.Spinning = false;
            if (Parts.Glow != null) Parts.Glow.SetActive(false);
            if (Parts.Scaffold != null) Parts.Scaffold.SetActive(false);
        }

        void Update()
        {
            if (collapseStart < 0f) return;
            float t = (Time.time - collapseStart) / 1.4f;
            if (t >= 1f) { Destroy(gameObject); return; }
            Parts.Body.localPosition = new Vector3(0f, -t * t * Parts.Height, 0f);
            Parts.Body.localRotation = Quaternion.Euler(t * 9f, 0f, t * 6f);
        }
    }
}
