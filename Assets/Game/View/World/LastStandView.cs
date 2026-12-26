using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The powers of Death March on the ground: the burning train, the bulls, the walking trees and the storm on their
    /// way, burning feet and buildings, bursts of dynamite, thorns and ice, buildings frozen shut, and ghosts. Flames and
    /// ice are quads in three meshes, however many there are. Nothing is drawn before the first power is bought.
    /// </summary>
    public sealed class LastStandView : MonoBehaviour
    {
        const int MostBursts = 5; // a tick: a big fight fells dozens at once
        static readonly Color Core = new Color(1f, 0.6f, 0.14f), Flame = new Color(1f, 0.2f, 0.02f), Smoke = new Color(0.56f, 0.52f, 0.5f), Dust = new Color(0.72f, 0.58f, 0.42f);
        // Strong colours: the red light of Death March turns pale ones to cream.
        static readonly Color Ice = new Color(0.3f, 0.68f, 1f), Thorn = new Color(0.2f, 0.8f, 0.1f), Bolt = new Color(0.25f, 0.5f, 1f), Pale = new Color(0.08f, 0.85f, 0.35f);

        sealed class Body
        {
            public GameObject Root;
            public Vector3 From, To, Way;
            public bool Seen;
        }

        MatchRunner runner;
        UnitViews units;
        CombatEffects effects;
        QuadBatch glow, soft, flat;
        Camera cam;
        readonly Dictionary<int, Body> bodies = new Dictionary<int, Body>();
        readonly List<int> gone = new List<int>();
        readonly List<Mesh> meshes = new List<Mesh>();
        Mesh engine, bull;
        Match shownFor;
        int tick = -1, lastFlash;
        bool drawn;

        /// <summary>Things on the move, flames and frozen buildings drawn now (tests).</summary>
        public int Bodies { get { return bodies.Count; } }
        public int Flames { get; private set; }
        public int FrozenDrawn { get; private set; }

        void Awake() { runner = GetComponent<MatchRunner>(); units = GetComponent<UnitViews>(); }

        void OnDestroy() { Clear(); foreach (var m in meshes) Destroy(m); }

        void Clear()
        {
            foreach (var b in bodies.Values) Destroy(b.Root);
            bodies.Clear();
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m != shownFor) { Clear(); shownFor = m; tick = -1; lastFlash = m != null ? m.State.Tick : 0; }
            var st = m != null ? m.State.HouseRules.LastStand : null;
            bool any = st != null && StreamLastStand.Open(m.State, m.Defs) && !units.Hidden;
            if (!any && !drawn) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            if (glow == null)
            {
                var art = ViewArt.Require();
                glow = new QuadBatch("Last stand glow", transform, art.SoftGlow);
                soft = new QuadBatch("Last stand smoke", transform, art.Soft);
                flat = new QuadBatch("Last stand ice", transform, art.Overlay);
                effects = FindAnyObjectByType<CombatEffects>();
            }
            glow.Begin(); soft.Begin(); flat.Begin();
            Flames = FrozenDrawn = 0;
            drawn = any;
            if (any)
            {
                var s = m.State; var d = m.Defs;
                if (s.Tick != tick) { tick = s.Tick; Ticked(s, d); }
                foreach (var x in st.Movers) if (bodies.TryGetValue(x.Id, out var b)) Move(s, d, x, b);
                foreach (var f in st.Fires) BuildingFire(s, d, f);
                Soldiers(s, d);
                Frozen(s, d);
            }
            else Clear();
            glow.End(); soft.End(); flat.End();
        }

        // ---------------- once a tick ----------------

        void Ticked(MatchState s, GameDefs d)
        {
            var st = s.HouseRules.LastStand;
            foreach (var b in bodies.Values) b.Seen = false;
            foreach (var x in st.Movers)
            {
                var at = WorldSpace.FromMilli(x.Pos);
                if (!bodies.TryGetValue(x.Id, out var b)) bodies[x.Id] = b = new Body { Root = Make(s, d, x), From = at, To = at, Way = Vector3.forward };
                b.From = b.To; b.To = at; b.Seen = true;
                if ((b.To - b.From).sqrMagnitude > 1e-5f) b.Way = (b.To - b.From).normalized;
            }
            gone.Clear();
            foreach (var kv in bodies) if (!kv.Value.Seen) gone.Add(kv.Key);
            foreach (int id in gone)
            {
                var at = WorldGround.On(bodies[id].To);
                if (effects != null && FogOfWar.Sees(at)) { effects.Spark(at + Vector3.up, 1.6f, Core); effects.Debris(at + Vector3.up * 0.3f, 1f, 16); effects.Scorch(at, 1.6f); }
                Destroy(bodies[id].Root);
                bodies.Remove(id);
            }
            int flashesFrom = lastFlash;
            lastFlash = s.Tick; // a burst carries the tick before the one it is seen in
            if (effects == null) return;
            int shown = 0;
            for (int i = st.Flashes.Count - 1; i >= 0 && shown < MostBursts; i--)
            {
                var f = st.Flashes[i];
                if (f.Tick < flashesFrom) break;
                var at = WorldGround.On(WorldSpace.FromMilli(f.At));
                if (!FogOfWar.Sees(at)) continue;
                shown++;
                Burst(StreamRaces.Of(s, d, f.Owner), at, StreamLastStand.Of(s, d, f.Owner).buff.radius / (float)Geo.Tile);
            }
        }

        void Burst(string race, Vector3 at, float radius)
        {
            if (race == StreamRaces.Human)
            {
                effects.Spark(at + Vector3.up * 0.4f, 0.9f, Core);
                effects.Ring(at, radius, Flame, 0.45f);
                effects.Debris(at + Vector3.up * 0.2f, 0.5f, 6);
                effects.Puff(at + Vector3.up * 0.4f, 0.5f, 3, Smoke, 0.08f);
                effects.Scorch(at, radius * 0.4f);
                return;
            }
            var c = race == StreamRaces.Elf ? Thorn : Ice;
            effects.Ring(at, radius, c, 0.4f);
            effects.Puff(at + Vector3.up * 0.4f, 0.5f, 6, c, 0f, true); // thorns or shards flying out
        }

        GameObject Make(MatchState s, GameDefs d, StandMover x)
        {
            var root = new GameObject("Last stand " + x.Id);
            root.transform.SetParent(transform, false);
            var art = ViewArt.Require();
            switch (StreamRaces.Of(s, d, x.Owner))
            {
                case StreamRaces.AncientElf: break; // all light and cloud
                case StreamRaces.Elf:
                    var tree = PlaceholderModels.Building("grove", x.Owner);
                    tree.transform.SetParent(root.transform, false);
                    tree.transform.localScale = Vector3.one * 2f;
                    break;
                case StreamRaces.Orc:
                    if (bull == null) meshes.Add(bull = PlaceholderModels.Bull());
                    for (int i = 0; i < 9; i++)
                    {
                        var t = Part("Bull", bull, root.transform, art.TravelMaterial);
                        t.localPosition = new Vector3((i % 3 - 1) * 1.1f + (Noise.Hash(i, 1, 77) - 0.5f) * 0.5f, 0f, 1.2f - i / 3 * 1.5f + Noise.Hash(i, 2, 77) * 0.6f);
                        t.localScale = Vector3.one * 2.4f;
                    }
                    break;
                default:
                    if (engine == null) meshes.Add(engine = PlaceholderModels.NightEngine());
                    var car = PlaceholderModels.TroopCar(x.Owner);
                    meshes.Add(car);
                    Part("Engine", engine, root.transform, art.TravelMaterial);
                    Part("Car", car, root.transform, art.TravelMaterial).localPosition = new Vector3(0f, 0f, -3.05f);
                    Part("Car", car, root.transform, art.TravelMaterial).localPosition = new Vector3(0f, 0f, -5.45f);
                    break;
            }
            return root;
        }

        static Transform Part(string name, Mesh mesh, Transform parent, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        // ---------------- every frame ----------------

        void Move(MatchState s, GameDefs d, StandMover x, Body b)
        {
            var at = WorldGround.On(Vector3.Lerp(b.From, b.To, runner.TickAlpha));
            bool seen = !FogOfWar.Hides(x.Owner, at);
            if (b.Root.activeSelf != seen) b.Root.SetActive(seen);
            if (!seen) return;
            var root = b.Root.transform;
            root.position = at;
            root.rotation = Quaternion.RotateTowards(root.rotation, Quaternion.LookRotation(b.Way), 240f * Time.deltaTime);
            float t = (s.Tick + runner.TickAlpha) * MatchRunner.TickSeconds;
            switch (StreamRaces.Of(s, d, x.Owner))
            {
                case StreamRaces.AncientElf: Storm(at, StreamLastStand.Of(s, d, x.Owner).spell.radius / (float)Geo.Tile, t); return;
                case StreamRaces.Elf: // it rocks from root to root
                    root.GetChild(0).localRotation = Quaternion.Euler(Mathf.Sin(t * 3f + x.Id) * 5f, 0f, Mathf.Cos(t * 1.5f + x.Id) * 6f);
                    for (int i = 0; i < 6; i++) Cloud(at + Around(i, 1.1f) + Vector3.up * 0.2f, 0.9f, Dust, 0.6f);
                    return;
                case StreamRaces.Orc:
                    for (int i = 0; i < root.childCount; i++)
                    {
                        var c = root.GetChild(i);
                        var p = c.localPosition; p.y = Mathf.Abs(Mathf.Sin(t * 9f + i * 1.7f)) * 0.25f; c.localPosition = p;
                        c.localRotation = Quaternion.Euler(Mathf.Sin(t * 9f + i * 1.7f) * 9f, 0f, 0f);
                        for (int k = -1; k <= 1; k++) Fire(c.TransformPoint(0f, 0.36f, k * 0.17f), 0.6f, i * 3 + k + x.Id * 10);
                    }
                    for (int i = 0; i < 6; i++) Cloud(root.TransformPoint((i % 3 - 1) * 1.1f, 0.4f, -3f - i * 0.4f), 1.2f, Dust, 0.65f);
                    return;
                default:
                    for (int i = 0; i < 21; i++) Fire(root.TransformPoint((i % 3 - 1) * 0.55f, i % 3 == 1 ? 1.5f : 0.9f, 1.4f - i * 0.4f), 0.6f, i + x.Id * 10);
                    for (int i = 0; i < 8; i++) Cloud(root.TransformPoint(Mathf.Sin(t * 2f + i) * 0.3f, 2.4f + i * 0.35f, 0.9f - i * 1.1f), 0.8f + i * 0.22f, Smoke, 0.95f - i * 0.08f);
                    return;
            }
        }

        // A dark lid of cloud, low enough for the camera, and bolts that hit somewhere new several times a second.
        void Storm(Vector3 at, float radius, float t)
        {
            for (int i = 0; i < 34; i++)
            {
                float a = i * 2.4f + t * 0.25f, r = radius * Mathf.Sqrt((i + 0.5f) / 34f);
                Cloud(at + new Vector3(Mathf.Cos(a) * r, 5f + Mathf.Sin(i * 1.7f) * 0.5f, Mathf.Sin(a) * r), 2f, new Color(0.24f, 0.28f, 0.42f), 0.8f);
            }
            for (int k = 0; k < 6; k++)
            {
                float turn = t * 3f + k * 0.17f;
                int n = Mathf.FloorToInt(turn);
                float age = turn - n;
                if (age > 0.45f) continue;
                float a = Noise.Hash(n, k, 91) * Mathf.PI * 2f, r = radius * Mathf.Sqrt(Noise.Hash(n, k, 92));
                var foot = WorldGround.On(at + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                var p = foot + Vector3.up * 5f;
                Color32 c = Bolt; c.a = (byte)(255 * (1f - age / 0.45f));
                for (int j = 1; j <= 5; j++)
                {
                    var q = Vector3.Lerp(foot + Vector3.up * 5f, foot, j / 5f);
                    if (j < 5) q += new Vector3(Noise.Hash(n, j, 93) - 0.5f, 0f, Noise.Hash(n, j, 94) - 0.5f) * 0.9f;
                    glow.Line(p, q, 0.28f, c, cam.transform.position);
                    p = q;
                }
                Glow(foot + Vector3.up * 0.8f, 0.8f, Bolt, 0.4f * (1f - age / 0.45f));
            }
        }

        void BuildingFire(MatchState s, GameDefs d, StandFire f)
        {
            var b = s.Buildings.Find(x => x.Id == f.Building);
            if (b == null) return;
            var def = d.buildings[b.Def];
            var at = WorldGround.On(WorldSpace.FootprintCenter(b.Origin, def.width, def.height));
            if (!FogOfWar.Sees(at)) return;
            int n = Mathf.Min(8, 2 + def.width * def.height / 2);
            for (int i = 0; i < n; i++)
            {
                var p = at + new Vector3((Noise.Hash(b.Id, i, 81) - 0.5f) * def.width * 0.9f, 0.5f + Noise.Hash(b.Id, i, 82) * 1.1f, (Noise.Hash(b.Id, i, 83) - 0.5f) * def.height * 0.9f);
                Fire(p, 0.6f, b.Id * 9 + i);
                if ((i & 1) == 0) Cloud(p + Vector3.up * 1.5f, 1f, Smoke, 0.8f);
            }
        }

        // Burning feet, the lit fuse of a dynamite belt, a spark on a storm rifle, the light round a ghost.
        void Soldiers(MatchState s, GameDefs d)
        {
            var st = s.HouseRules.LastStand;
            bool buff = false;
            foreach (var side in st.Sides) buff |= side.Buff;
            if (!buff) return;
            foreach (var u in s.Units)
            {
                var side = StreamLastStand.Side(s, u.Owner);
                if (u.IsHero || side == null || !side.Buff || !units.TryGet(u.Id, out var v) || v == null || !v.isActiveAndEnabled) continue;
                var at = v.transform.position;
                switch (StreamRaces.Of(s, d, u.Owner))
                {
                    case StreamRaces.Orc:
                        Fire(at + Vector3.up * 0.12f, 0.3f, u.Id);
                        break;
                    case StreamRaces.Human:
                        if (Noise.Hash(u.Id, (int)(Time.time * 9f), 85) > 0.5f) Glow(at + v.transform.right * 0.12f + Vector3.up * 0.28f, 0.045f, Core, 0.5f);
                        break;
                    case StreamRaces.AncientElf:
                        if (d.units[u.Def].range > 2000) Glow(at + Vector3.up * 0.55f, 0.16f, Bolt, 0.15f + 0.25f * Noise.Hash(u.Id, (int)(Time.time * 10f), 86));
                        break;
                    case StreamRaces.Hag:
                        if (!StreamLastStand.Ghost(s, u)) break;
                        v.Haunt();
                        Glow(at + Vector3.up * 0.45f, 0.6f, Pale, 0.4f);
                        Cloud(at + Vector3.up * 0.15f, 0.5f, Pale, 0.35f);
                        break;
                }
            }
        }

        // A block of ice over each frozen soldier building, thinning in its last three seconds.
        void Frozen(MatchState s, GameDefs d)
        {
            foreach (var b in s.Buildings)
            {
                if (b.Hp <= 0 || !b.Complete || !StreamLastStand.Frozen(s, b.Owner) || !MatchStats.TrainsSoldiers(d, b.Def)) continue;
                var def = d.buildings[b.Def];
                var at = WorldGround.On(WorldSpace.FootprintCenter(b.Origin, def.width, def.height));
                if (!FogOfWar.Sees(at)) continue;
                FrozenDrawn++;
                float fade = Mathf.Clamp01(StreamLastStand.Side(s, b.Owner).Frozen / 30f), x = def.width * 0.52f, z = def.height * 0.52f, h = 1.9f;
                Color side = Ice, top = Color.Lerp(Ice, Color.white, 0.5f);
                side.a = 0.42f * fade; top.a = 0.55f * fade;
                Vector3 a = at + new Vector3(-x, 0f, -z), e = at + new Vector3(x, 0f, -z), f = at + new Vector3(x, 0f, z), g = at + new Vector3(-x, 0f, z);
                Vector3 up = Vector3.up * h;
                Vector3 In(Vector3 p) { return at + (p - at) * 0.86f + up; }
                flat.Quad(a, In(a), In(e), e, side); flat.Quad(e, In(e), In(f), f, side);
                flat.Quad(f, In(f), In(g), g, side); flat.Quad(g, In(g), In(a), a, side);
                flat.Quad(In(a), In(g), In(f), In(e), top);
                Cloud(at + up, 1.3f, Color.white, 0.25f * fade);
            }
        }

        // ---------------- small brushes ----------------

        static Vector3 Around(int i, float r) { return Quaternion.Euler(0f, i * 60f, 0f) * new Vector3(0f, 0f, r); }

        void Glow(Vector3 at, float size, Color c, float alpha) { c.a = alpha; glow.Billboard(at, cam.transform.right * size, cam.transform.up * size, c); }

        void Cloud(Vector3 at, float size, Color c, float alpha) { c.a = alpha; soft.Billboard(at, cam.transform.right * size, cam.transform.up * size, c); }

        // One flame: four puffs of light one after the other, each rising from the foot, narrowing and reddening as it goes.
        void Fire(Vector3 at, float size, int seed)
        {
            Flames++;
            for (int k = 0; k < 4; k++)
            {
                float p = Mathf.Repeat(Time.time * 1.7f + seed * 0.37f + k * 0.25f, 1f);
                var c = Color.Lerp(Core, Flame, p * 1.4f); c.a = 0.6f * (1f - p);
                float wide = size * 0.42f * (1f - p * 0.75f), sway = Mathf.Sin(Time.time * 6f + seed + k * 2f) * size * 0.14f * p;
                glow.Billboard(at + Vector3.up * size * (p * 1.7f - 0.2f) + cam.transform.right * sway, cam.transform.right * wide, cam.transform.up * wide * 1.5f, c);
            }
        }
    }
}
