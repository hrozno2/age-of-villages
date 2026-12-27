using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What a campaign battle does differently, on the ground (see <see cref="BattleTwists"/>): ice on the buildings of a
    /// frozen town, thinning as they thaw, and the flames of the Campfires. Nothing is drawn in any other match.
    /// </summary>
    public sealed class BattleTwistView : MonoBehaviour
    {
        static readonly Color Ice = new Color(0.45f, 0.74f, 1f), Core = new Color(1f, 0.6f, 0.14f), Flame = new Color(1f, 0.2f, 0.02f);

        MatchRunner runner;
        UnitViews units;
        QuadBatch glow, flat;
        Camera cam;
        bool drawn;

        /// <summary>Buildings under ice and fires alight drawn now (tests).</summary>
        public int Iced { get; private set; }
        public int Fires { get; private set; }

        void Awake() { runner = GetComponent<MatchRunner>(); units = GetComponent<UnitViews>(); }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            bool any = m != null && m.State.Mission != null && m.State.Mission.Spec != null && m.State.Mission.Spec.Twists != BattleTwist.None && (units == null || !units.Hidden);
            if (!any && !drawn) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            if (glow == null)
            {
                glow = new QuadBatch("Battle glow", transform, ViewArt.Require().SoftGlow);
                flat = new QuadBatch("Battle ice", transform, ViewArt.Require().Overlay);
            }
            glow.Begin(); flat.Begin();
            Iced = Fires = 0;
            drawn = any;
            if (any && BattleFrost.On(m.State)) Frost(m.State, m.Defs);
            glow.End(); flat.End();
        }

        void Frost(MatchState s, GameDefs d)
        {
            int cold = BattleTwists.Rules(d).frozenPercent;
            foreach (var b in s.Buildings)
            {
                if (b.Hp <= 0 || !b.Complete) continue;
                var def = d.buildings[b.Def];
                var at = WorldGround.On(WorldSpace.FootprintCenter(b.Origin, def.width, def.height));
                if (!FogOfWar.Sees(at)) continue;
                if (s.Mission.Twist.Burning.Contains(b.Id)) { Fire(at + Vector3.up * 0.3f, 0.9f, b.Id); continue; }
                int percent = BattleFrost.Percent(s, d, b);
                if (percent >= 100) continue;
                Iced++;
                Block(at, def.width * 0.52f, def.height * 0.52f, 1.5f, 0.12f + 0.3f * (100 - percent) / Mathf.Max(1, 100 - cold));
            }
        }

        // A clear block of ice, narrower at the top.
        void Block(Vector3 at, float x, float z, float h, float alpha)
        {
            Color side = Ice, top = Color.Lerp(Ice, Color.white, 0.5f);
            side.a = alpha; top.a = alpha * 1.2f;
            Vector3 a = at + new Vector3(-x, 0f, -z), e = at + new Vector3(x, 0f, -z), f = at + new Vector3(x, 0f, z), g = at + new Vector3(-x, 0f, z);
            Vector3 In(Vector3 p) { return at + (p - at) * 0.86f + Vector3.up * h; }
            flat.Quad(a, In(a), In(e), e, side); flat.Quad(e, In(e), In(f), f, side);
            flat.Quad(f, In(f), In(g), g, side); flat.Quad(g, In(g), In(a), a, side);
            flat.Quad(In(a), In(g), In(f), In(e), top);
        }

        void Glow(Vector3 at, float size, Color c, float alpha) { c.a = alpha; glow.Billboard(at, cam.transform.right * size, cam.transform.up * size, c); }

        // Five puffs of light, each rising from the foot, narrowing and reddening as it goes, over a warm glow.
        void Fire(Vector3 at, float size, int seed)
        {
            Fires++;
            Glow(at + Vector3.up * size * 0.4f, size * 2.2f, Core, 0.22f);
            for (int k = 0; k < 5; k++)
            {
                float p = Mathf.Repeat(Time.time * 1.5f + seed * 0.37f + k * 0.2f, 1f), wide = size * 0.5f * (1f - p * 0.75f);
                var c = Color.Lerp(Core, Flame, p * 1.4f); c.a = 0.6f * (1f - p);
                var sway = cam.transform.right * Mathf.Sin(Time.time * 6f + seed + k * 2f) * size * 0.14f * p;
                glow.Billboard(at + Vector3.up * size * p * 1.7f + sway, cam.transform.right * wide, cam.transform.up * wide * 1.5f, c);
            }
        }
    }
}
