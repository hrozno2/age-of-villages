using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Draws one unit (or a builder): glides between its last two tick positions, faces where it walks or what it
    /// shoots, bobs as it walks, and topples when it dies.
    /// </summary>
    public sealed class UnitView : MonoBehaviour
    {
        public int EntityId;
        public int Owner;
        public int Def;

        public ModelParts Parts { get; private set; }
        public Vector3 Previous { get; private set; }
        public Vector3 Current { get; private set; }
        /// <summary>Where shots leave from and arrive at.</summary>
        public Vector3 Chest { get { return transform.position + Vector3.up * (Parts.Height * 0.55f); } }
        public int LastCooldown;
        /// <summary>The level label and health bar; only on a hero.</summary>
        public HeroBars Bars { get; set; }
        /// <summary>Set by the "working" builder: swings its hammer instead of walking.</summary>
        public bool Working;

        float yaw, phase, attackUntil, dyingSince = -1f;
        Vector3 faceTarget;

        public void Init(int id, int owner, int def, ModelParts parts, Vector3 at, int cooldown)
        {
            EntityId = id; Owner = owner; Def = def; Parts = parts;
            Previous = Current = at;
            LastCooldown = cooldown;
            phase = (id * 0.618f) % 1f * 10f;
            // Fresh recruits face the enemy's side of the map.
            yaw = owner == 0 ? 45f : 225f;
            transform.localPosition = at;
            transform.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        /// <summary>Called once per tick with the new sim position.</summary>
        public void Step(Vector3 at)
        {
            Previous = Current;
            Current = at;
        }

        public void Attacked(Vector3 target)
        {
            faceTarget = target;
            attackUntil = Time.time + 0.6f;
        }

        public bool Dying { get { return dyingSince >= 0f; } }

        public void Die()
        {
            dyingSince = Time.time;
            if (Bars != null) Bars.gameObject.SetActive(false);
        }

        /// <summary>Per frame: interpolate, turn, bob. alpha is the runner's TickAlpha.</summary>
        public void Render(float alpha, float dt)
        {
            if (Dying)
            {
                float t = Time.time - dyingSince;
                if (t > 1.9f) { Destroy(gameObject); return; }
                // Topple sideways, then sink into the dust.
                float fall = Mathf.Clamp01(t / 0.35f);
                Parts.Body.localRotation = Quaternion.Euler(0f, 0f, 88f * fall * fall);
                Parts.Body.localPosition = new Vector3(0f, -Mathf.Clamp01((t - 1.1f) / 0.8f) * 0.6f, 0f);
                return;
            }

            var pos = Vector3.Lerp(Previous, Current, alpha);
            var move = Current - Previous;
            bool moving = move.sqrMagnitude > 1e-6f;
            float want = yaw;
            if (Time.time < attackUntil)
            {
                var toward = faceTarget - pos;
                if (toward.sqrMagnitude > 1e-4f) want = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
            }
            else if (moving) want = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg;
            yaw = Mathf.MoveTowardsAngle(yaw, want, 540f * dt);

            phase += dt * (moving ? 11f : Working ? 7f : 1.6f);
            float bob = moving ? Mathf.Abs(Mathf.Sin(phase)) * 0.05f : 0f;
            float lean = moving ? Mathf.Sin(phase) * 3f : Working ? Mathf.Max(0f, Mathf.Sin(phase)) * 14f : 0f;
            float breathe = moving ? 1f : 1f + Mathf.Sin(phase) * 0.012f;
            transform.localPosition = pos;
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Parts.Body.localPosition = new Vector3(0f, bob, 0f);
            Parts.Body.localRotation = Working ? Quaternion.Euler(lean, 0f, 0f) : Quaternion.Euler(0f, 0f, lean);
            Parts.Body.localScale = new Vector3(1f, breathe, 1f);
        }
    }
}
