using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Designed ground marks for the hero the player has picked in the hero panel: a selection ring (a team-coloured
    /// band with four turning brass ticks and inward chevrons), chevrons on the ground ahead of it while it walks
    /// (where it is heading), and, while it fights, four brackets closing on its target with a dashed line out to it.
    /// All of it shows for a few seconds after the hero is picked and while the pointer is on it or the hero; then only a
    /// thin quiet ring stays (the setting Ground markings can keep it all).
    /// Drawn into two fixed batches each frame; nothing allocates. Added beside <see cref="UnitViews"/>.
    /// </summary>
    public sealed class UnitMarks : MonoBehaviour
    {
        MatchRunner runner;
        UnitViews units;
        BuildingViews buildings;
        HeroPanel panel;
        QuadBatch flat, glow;
        int lookedFrame = -1000, lastSlot = -1;
        MarkNeeds needs;
        float strong, strongUntil;
        const float StrongFor = 4f;

        /// <summary>How strongly the picked hero's marks show, 0 (a quiet ring) to 1 (for tests).</summary>
        public float Strength { get { return strong; } }

        static readonly Color Brass = new Color(1f, 0.82f, 0.4f);
        static readonly Color Foe = new Color(1f, 0.38f, 0.28f);

        /// <summary>The unit id the selection ring is under this frame (0: none), for tests.</summary>
        public int SelectedUnit { get; private set; }

        /// <summary>The entity the target brackets are on this frame (0: none), for tests.</summary>
        public int MarkedTarget { get; private set; }

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            needs = MarkNeeds.On(gameObject);
            units = GetComponent<UnitViews>();
            buildings = GetComponent<BuildingViews>();
            var art = ViewArt.Require();
            flat = new QuadBatch("Selection marks", transform, art.Overlay, MarkNeeds.Layer);
            glow = new QuadBatch("Selection glow", transform, art.OverlayGlow, MarkNeeds.Layer);
        }

        void LateUpdate()
        {
            SelectedUnit = 0;
            MarkedTarget = 0;
            flat.Begin();
            glow.Begin();
            var m = runner != null ? runner.Match : null;
            // cine: no marks while a replay has the live figures out of sight.
            if (m != null && units != null && !units.Hidden)
            {
                if (panel == null && Time.frameCount - lookedFrame > 60)
                {
                    lookedFrame = Time.frameCount;
                    panel = FindAnyObjectByType<HeroPanel>();
                }
                if (panel != null) Draw(m.State);
            }
            flat.End();
            glow.End();
        }

        void Draw(MatchState s)
        {
            if (s.Heroes == null) return;
            var h = Teams.At(s, runner.HumanPlayer, panel.Slot);
            if (h == null) return;
            var hu = HeroSystem.HeroUnit(s, h);
            if (hu == null || !units.TryGet(hu.Id, out var v) || v.Dying) return;
            SelectedUnit = hu.Id;
            if (panel.Slot != lastSlot) { if (lastSlot >= 0) strongUntil = Time.unscaledTime + StrongFor; lastSlot = panel.Slot; }
            strong = MarkNeeds.Fade(strong, GroundMarks.Always || Time.unscaledTime < strongUntil || needs.HoveredUnit == hu.Id
                || (hu.TargetEntityId != 0 && (needs.HoveredUnit == hu.TargetEntityId || needs.HoveredBuilding == hu.TargetEntityId)));
            float k1 = strong, quiet = Mathf.Lerp(0.4f, 1f, strong);
            float now = ViewClock.Time;
            var at = v.transform.position;
            float r = 1.06f; // clear of the ring every hero stands in
            var team = Palette.Team(hu.Owner);
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 3f);

            // The ring: a dark under-band for contrast, the team band, four turning brass ticks, inward chevrons.
            Ring(flat, at, r, Mathf.Lerp(0.09f, 0.16f, k1), new Color(0.1f, 0.07f, 0.05f, 0.45f * quiet), 32, 0f, 1f);
            Ring(flat, at, r, Mathf.Lerp(0.05f, 0.08f, k1), new Color(team.r, team.g, team.b, 0.9f * quiet), 32, 0f, 1f);
            float turn = now * 0.6f;
            for (int k = 0; k < 4 && k1 > 0f; k++)
                Ring(glow, at, r + 0.13f, 0.06f, Dim(Brass, (0.55f + 0.2f * pulse) * k1), 6, turn + k * Mathf.PI * 0.5f, 0.12f);
            for (int k = 0; k < 4 && k1 > 0f; k++)
            {
                float a = k * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Chevron(flat, at + d * (r + 0.32f + pulse * 0.05f), -d, 0.14f, new Color(1f, 0.92f, 0.75f, 0.85f * k1));
            }

            // Fighting: brackets on the target and a dashed line to it.
            if (hu.TargetEntityId != 0 && TargetPoint(hu.TargetEntityId, out var tp, out float tr))
            {
                MarkedTarget = hu.TargetEntityId;
                if (k1 <= 0f) return;
                float close = 1f - Mathf.Repeat(now * 1.4f, 1f) * 0.25f;
                for (int k = 0; k < 4; k++)
                {
                    float a = k * Mathf.PI * 0.5f + now * 0.8f;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Chevron(flat, tp + d * (tr + 0.18f) * close, -d, 0.2f, new Color(Foe.r, Foe.g, Foe.b, 0.95f * k1));
                }
                Ring(glow, tp, tr * close, 0.05f, Dim(Foe, 0.6f * k1), 24, 0f, 1f);
                var from = at; var to = tp;
                var along = to - from; along.y = 0f;
                float len = along.magnitude;
                if (len > r + tr + 0.2f)
                {
                    along /= len;
                    float start = r + 0.15f, end = len - tr - 0.15f;
                    float offset = Mathf.Repeat(now * 1.2f, 0.5f);
                    for (float t = start + offset; t + 0.25f < end; t += 0.5f)
                    {
                        var a = WorldGround.On(from + along * t);
                        var b = WorldGround.On(from + along * (t + 0.25f));
                        a.y += 0.06f; b.y += 0.06f;
                        flat.GroundLine(a, b, 0.07f, new Color(Foe.r, Foe.g, Foe.b, 0.6f * k1));
                    }
                }
            }
            else if (k1 > 0f)
            {
                // Walking: chevrons ahead along the way it is going.
                var move = v.Current - v.Previous;
                move.y = 0f;
                if (move.sqrMagnitude > 1e-6f)
                {
                    var d = move.normalized;
                    for (int k = 0; k < 3; k++)
                    {
                        float t = Mathf.Repeat(now * 1.5f + k / 3f, 1f);
                        var p = WorldGround.On(at + d * (r + 0.35f + t * 1.2f));
                        p.y += 0.06f;
                        Chevron(flat, p, d, 0.17f, new Color(team.r, team.g, team.b, 0.85f * k1 * (1f - t)));
                    }
                }
            }
        }

        bool TargetPoint(int id, out Vector3 at, out float radius)
        {
            if (units.TryGet(id, out var tv) && !tv.Dying)
            {
                at = tv.transform.position;
                radius = Mathf.Max(0.45f, tv.Parts.Height * 0.42f);
                return true;
            }
            if (buildings != null && buildings.TryGetSeen(id, out var bv))
            {
                at = bv.transform.position;
                radius = Mathf.Max(bv.Parts.Footprint.x, bv.Parts.Footprint.y) * 0.62f;
                return true;
            }
            at = Vector3.zero;
            radius = 0f;
            return false;
        }

        static Color Dim(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, c.a); }

        // An arc of a ring on the ground: from angle start, covering share of the full circle.
        static void Ring(QuadBatch batch, Vector3 center, float radius, float width, Color color, int segments, float start, float share)
        {
            var col = (Color32)color;
            float y = center.y + 0.055f;
            float step = Mathf.PI * 2f * share / segments;
            for (int i = 0; i < segments; i++)
            {
                float a0 = start + i * step, a1 = a0 + step;
                batch.GroundLine(new Vector3(center.x + Mathf.Cos(a0) * radius, y, center.z + Mathf.Sin(a0) * radius),
                    new Vector3(center.x + Mathf.Cos(a1) * radius, y, center.z + Mathf.Sin(a1) * radius), width, col);
            }
        }

        // A flat chevron on the ground pointing along dir.
        static void Chevron(QuadBatch batch, Vector3 tip, Vector3 dir, float size, Color color)
        {
            var col = (Color32)color;
            var side = new Vector3(-dir.z, 0f, dir.x);
            var y = Vector3.up * 0.055f;
            var back = tip - dir * size;
            batch.GroundLine(tip + y, back + side * size + y, size * 0.35f, col);
            batch.GroundLine(tip + y, back - side * size + y, size * 0.35f, col);
        }
    }
}
