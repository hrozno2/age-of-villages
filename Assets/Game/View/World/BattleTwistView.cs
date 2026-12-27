using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What a campaign battle does differently, on the ground (see <see cref="BattleTwists"/>): ice on the buildings of a
    /// frozen town, thinning as they thaw, the flames of the Campfires, the glow of the risen dead, the light between the
    /// towers that shield each other, marks on the enemy's holes, and the sleepers in their ice. Nothing in any other match.
    /// </summary>
    public sealed class BattleTwistView : MonoBehaviour
    {
        static readonly Color Ice = new Color(0.45f, 0.74f, 1f), Core = new Color(1f, 0.6f, 0.14f), Flame = new Color(1f, 0.2f, 0.02f), Pale = new Color(0.08f, 0.85f, 0.35f), Light = new Color(0.35f, 0.75f, 1f), Warn = new Color(1f, 0.25f, 0.12f), Leaf = new Color(0.36f, 0.5f, 0.2f);

        MatchRunner runner;
        UnitViews units;
        QuadBatch glow, flat;
        CombatEffects effects;
        int noted = -1;
        Transform props;
        MatchState propsOf;
        System.Collections.Generic.List<TilePos> ruins;
        Transform sleepers; // one child for every spot that had sleepers at the start, named by its trail
        Camera cam;
        bool drawn;

        /// <summary>Buildings under ice and fires alight drawn now (tests).</summary>
        public int Iced { get; private set; }
        public int Fires { get; private set; }

        void Awake() { runner = GetComponent<MatchRunner>(); units = GetComponent<UnitViews>(); }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m != null && propsOf != m.State) Props(m.State);
            bool any = m != null && m.State.Mission != null && m.State.Mission.Spec != null && m.State.Mission.Spec.Twists != BattleTwist.None && (units == null || !units.Hidden);
            if (!any && !drawn) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            if (glow == null)
            {
                glow = new QuadBatch("Battle glow", transform, ViewArt.Require().SoftGlow);
                flat = new QuadBatch("Battle ice", transform, ViewArt.Require().Overlay);
                effects = FindAnyObjectByType<CombatEffects>();
            }
            glow.Begin(); flat.Begin();
            Iced = Fires = 0;
            drawn = any;
            if (any)
            {
                var s = m.State; var d = m.Defs;
                if (BattleFrost.On(s)) Frost(s, d);
                if (s.Mission.Twist.Risen.Count > 0) Dead(s);
                if (BattleLights.Lit(s, d)) Lights(s, d);
                foreach (int id in s.Mission.Twist.Holes) Hole(s, d, id);
                if (BattleTwists.Has(s, BattleTwist.Sleepers)) Figures(s, d);
                foreach (var x in s.Mission.Twist.Sleepers) Sleeping(d, x);
                ClearRuins(s);
                Bursts(s);
            }
            glow.End(); flat.End();
        }

        // The camps of the third army and the ruins of the last battle, once for every match.
        void Props(MatchState s)
        {
            propsOf = s;
            if (props != null) Destroy(props.gameObject);
            props = null;
            if (sleepers != null) Destroy(sleepers.gameObject);
            sleepers = null;
            if (s.Mission == null || s.Mission.Spec == null || (s.Mission.Spec.Twists & (BattleTwist.Third | BattleTwist.Scars)) == 0) return;
            props = new GameObject("Battle ground").transform;
            props.SetParent(transform, false);
            int n = 0;
            foreach (var at in s.Mission.Twist.Camps) PlaceholderModels.OutlawCamp(props, n++).transform.position = WorldGround.On(WorldSpace.FromMilli(at));
            ruins = BattleTwists.Ruins(s);
            foreach (var at in ruins)
            {
                var ruin = PlaceholderModels.BattleRuin(props, n);
                ruin.transform.SetPositionAndRotation(WorldGround.On(WorldSpace.FootprintCenter(at, 2, 2)), Quaternion.Euler(0f, 77f * n++, 0f));
            }
        }

        // A ruin goes when somebody builds on it.
        void ClearRuins(MatchState s)
        {
            if (props == null || ruins == null) return;
            for (int i = 0; i < ruins.Count; i++)
            {
                var ruin = props.GetChild(s.Mission.Twist.Camps.Count + i).gameObject;
                if (!ruin.activeSelf) continue;
                for (int k = 0; k < 4; k++) if (s.Occupancy.BuildingAt(new TilePos(ruins[i].X + k % 2, ruins[i].Y + k / 2)) != 0) ruin.SetActive(false);
            }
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

        void Dead(MatchState s)
        {
            if (units == null) return;
            foreach (var u in s.Units)
            {
                if (!BattleDead.Risen(s, u) || !units.TryGet(u.Id, out var v) || v == null || !v.isActiveAndEnabled) continue;
                v.Haunt();
                Glow(v.transform.position + Vector3.up * 0.45f, 0.5f, Pale, 0.35f);
            }
        }

        // A beam from each of the keepers' towers to the next on its trail, and across the trails between the foremost ones.
        void Lights(MatchState s, GameDefs d)
        {
            int foe = s.Mission.Spec.Foe;
            float beat = 0.55f + 0.2f * Mathf.Sin(Time.time * 2.4f);
            Building before = null;
            for (int lane = 0; lane < Lanes.Count(s.Map); lane++)
            {
                Building outer = null, inner = null;
                foreach (var b in s.Buildings)
                {
                    if (b.Owner != foe || b.Lane != lane || b.Hp <= 0) continue;
                    if (d.buildings[b.Def].laneTier == 1) outer = b; else if (d.buildings[b.Def].laneTier == 2) inner = b;
                }
                if (outer != null && inner != null) Beam(d, outer, inner, beat);
                if (outer != null && before != null) Beam(d, before, outer, beat);
                before = outer ?? before;
            }
        }

        void Beam(GameDefs d, Building one, Building two, float alpha)
        {
            Vector3 a = Middle(d, one) + Vector3.up * 2.8f, b = Middle(d, two) + Vector3.up * 2.8f;
            if (!FogOfWar.Sees(a) && !FogOfWar.Sees(b)) return;
            var c = Light; c.a = alpha * 0.35f;
            glow.Line(a, b, 0.7f, c, cam.transform.position);
            c = Color.Lerp(Light, Color.white, 0.6f); c.a = alpha;
            glow.Line(a, b, 0.14f, c, cam.transform.position);
            Glow(a, 0.9f, Light, alpha * 0.6f); Glow(b, 0.9f, Light, alpha * 0.6f);
        }

        // A red ring round a hole, wider and narrower: here they come up, and this can be broken.
        void Hole(MatchState s, GameDefs d, int id)
        {
            var b = s.Buildings.Find(o => o.Id == id);
            if (b == null) return;
            var at = Middle(d, b);
            if (!FogOfWar.Sees(at)) return;
            var c = Warn; c.a = 0.85f;
            Ring(at, 1.1f + 0.2f * Mathf.Sin(Time.time * 4f), 0.12f, c, 1f);
        }

        // The frozen ones themselves: they stand in their ice until somebody wakes them.
        void Figures(MatchState s, GameDefs d)
        {
            var r = BattleTwists.Rules(d);
            if (sleepers == null)
            {
                sleepers = new GameObject("Sleepers").transform;
                sleepers.SetParent(transform, false);
                foreach (var x in s.Mission.Twist.Sleepers)
                {
                    var spot = new GameObject(x.Lane.ToString()).transform;
                    spot.SetParent(sleepers, false);
                    for (int i = 0; i < r.sleepSoldiers; i++)
                    {
                        var one = PlaceholderModels.Unit(r.sleepUnit, Camps.Neutral).transform;
                        one.SetParent(spot, false);
                        one.SetPositionAndRotation(Place(r, x, i), Quaternion.Euler(0f, i * 360f / r.sleepSoldiers, 0f));
                    }
                }
            }
            foreach (Transform spot in sleepers)
            {
                var x = s.Mission.Twist.Sleepers.Find(o => o.Lane.ToString() == spot.name);
                bool there = x != null && FogOfWar.Sees(WorldSpace.FromMilli(x.At));
                if (spot.gameObject.activeSelf != there) spot.gameObject.SetActive(there);
            }
        }

        static Vector3 Place(TwistRules r, Sleeper x, int i)
        {
            return WorldGround.On(WorldSpace.FromMilli(x.At) + Quaternion.Euler(0f, i * 360f / r.sleepSoldiers, 0f) * new Vector3(0f, 0f, 1.1f));
        }

        // Six warriors in blocks of ice, and a ring that fills in the colour of the side standing there.
        void Sleeping(GameDefs d, Sleeper x)
        {
            var r = BattleTwists.Rules(d);
            var at = WorldGround.On(WorldSpace.FromMilli(x.At));
            var c = Light; c.a = 0.5f;
            Ring(at, r.sleepTiles, 0.08f, c, 1f);
            if (x.By >= 0) { c = Palette.Team(x.By); c.a = 0.95f; Ring(at, r.sleepTiles - 0.2f, 0.16f, c, x.Ticks / (float)r.sleepTicks); }
            if (!FogOfWar.Sees(at)) return;
            for (int i = 0; i < r.sleepSoldiers; i++)
            {
                Block(Place(r, x, i), 0.3f, 0.28f, 1f, 0.3f);
            }
            Glow(at + Vector3.up * 0.6f, 2f, Light, 0.16f);
        }

        void Ring(Vector3 at, float radius, float width, Color c, float part)
        {
            const int Steps = 40;
            int n = Mathf.CeilToInt(Steps * Mathf.Clamp01(part));
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / Steps, b = (i + 1) * Mathf.PI * 2f / Steps;
                Vector3 p = at + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius, q = at + new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b)) * radius;
                flat.GroundLine(WorldGround.On(p) + Vector3.up * 0.09f, WorldGround.On(q) + Vector3.up * 0.09f, width, c);
            }
        }

        // One burst for everything new: smoke where a false tower stood, leaves at an ambush, broken ice where sleepers woke.
        void Bursts(MatchState s)
        {
            if (s.Tick < noted) noted = -1; // another match
            int from = noted;
            noted = s.Tick;
            if (effects == null || from < 0) return;
            foreach (var n in s.Mission.Twist.Notes)
            {
                if (n.Tick < from || n.Tick >= s.Tick) continue;
                var at = WorldGround.On(WorldSpace.FromMilli(n.At));
                if (!FogOfWar.Sees(at)) continue;
                switch (n.Kind)
                {
                    case BattleTwist.FalseTowers: effects.Fog(at + Vector3.up, 1.6f, 14, new Color(0.7f, 0.75f, 0.7f, 0.8f)); effects.Spark(at + Vector3.up * 1.2f, 1.2f, Pale); break;
                    case BattleTwist.Hunt: effects.Puff(at + Vector3.up * 0.4f, 0.9f, 18, Leaf); break;
                    case BattleTwist.Sleepers: effects.Debris(at + Vector3.up * 0.4f, 1f, 20); effects.Spark(at + Vector3.up * 0.6f, 1.6f, Light); break;
                    case BattleTwist.Third: effects.Dust(at, 1.4f, 16); break;
                    case BattleTwist.Tunnels: effects.Dust(at, 1f, 12); break;
                }
            }
        }

        static Vector3 Middle(GameDefs d, Building b) { return WorldGround.On(WorldSpace.FootprintCenter(b.Origin, d.buildings[b.Def].width, d.buildings[b.Def].height)); }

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
