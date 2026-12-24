using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Loop-shop round: each town's supply wagon on the road, the <see cref="PlaceholderModels.SupplyWagonMesh"/> in its
    /// team's colour, eased toward its sim position and turned the way it drives. Added to the match runner by
    /// <see cref="SupplyMoment"/>.
    /// </summary>
    public sealed class WagonView : MonoBehaviour
    {
        MatchRunner runner;
        readonly Dictionary<int, Transform> carts = new Dictionary<int, Transform>();
        // Buildings lane: each cart's moving parts: wheels that roll with the road, the mule's walking legs, the cover
        // and a crate per item it carries; and one shared dust trail.
        internal sealed class Rig
        {
            public Transform Body;
            public Transform[] Wheels, Legs, Crates;
            public float[] Radius;
            public GameObject Cover;
            public float Rolled, Moved;
            public Vector3 Last;
        }
        readonly Dictionary<int, Rig> rigs = new Dictionary<int, Rig>();
        ParticleSystem dust;

        /// <summary>For tests: how many crates the first shown wagon shows, and how far its wheels have turned.</summary>
        public int CratesShown { get; private set; }
        public float WheelTurn { get; private set; }
        readonly List<int> stale = new List<int>();
        readonly HashSet<int> seen = new HashSet<int>();

        /// <summary>How many wagons are shown (for tests).</summary>
        public int Shown { get { return carts.Count; } }

        void Awake() { runner = GetComponent<MatchRunner>(); }

        void OnEnable() { if (runner != null) runner.MatchStarted += Clear; }

        void OnDisable() { if (runner != null) runner.MatchStarted -= Clear; }

        // A new match (Play again, a load): the wagons are made again where they stand, not eased over from where the
        // last match had them (ids repeat across matches, possibly for the other side's wagon).
        void Clear()
        {
            foreach (var kv in carts) if (kv.Value != null) Destroy(kv.Value.gameObject);
            carts.Clear();
            rigs.Clear();
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            seen.Clear();
            if (m != null && m.State.Shop != null && m.Defs.shopLoop != null && m.Defs.shopLoop.wagon != null)
            {
                float step = ViewClock.Delta * (m.Defs.shopLoop.wagon.speed / (float)Geo.Tile) * 10f * 1.5f;
                var all = m.State.Shop.Players;
                for (int p = 0; p < all.Length; p++)
                {
                    var cart = all[p].Wagon.Cart;
                    if (cart == null) continue;
                    seen.Add(cart.Id);
                    var target = WorldGround.On(WorldSpace.FromMilli(cart.Pos));
                    if (!carts.TryGetValue(cart.Id, out var t) || t == null)
                    {
                        var rig = Make(transform, p);
                        t = rig.Body.parent;
                        if (dust == null) dust = Dust(transform, ViewArt.Require().Soft);
                        t.position = target;
                        rig.Last = target;
                        carts[cart.Id] = t;
                        rigs[cart.Id] = rig;
                    }
                    bool sees = !FogOfWar.Hides(p, target); // fog of war
                    if (t.gameObject.activeSelf != sees) t.gameObject.SetActive(sees);
                    var dir = target - t.position;
                    if (dir.sqrMagnitude > 9f) t.position = target;
                    else t.position = Vector3.MoveTowards(t.position, target, Mathf.Max(step, dir.magnitude * 0.2f));
                    if (dir.sqrMagnitude > 1e-4f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z)), 0.25f);
                    if (sees && rigs.TryGetValue(cart.Id, out var r)) 
                    {
                        Animate(r, t, cart.Items.Count);
                        if (p == 0) { CratesShown = Mathf.Min(cart.Items.Count, r.Crates.Length); WheelTurn = r.Rolled; }
                        if (r.Moved > 0.002f) Raise(t, r.Moved);
                    }
                }
            }
            stale.Clear();
            foreach (var kv in carts) if (!seen.Contains(kv.Key)) stale.Add(kv.Key);
            foreach (var id in stale)
            {
                if (carts[id] != null) Destroy(carts[id].gameObject);
                carts.Remove(id);
                rigs.Remove(id);
            }
        }

        // Wheels roll by the distance driven, legs swing in a walk, the load shows a crate per item (up to four) under
        // the cover; empty on the way home the cover is struck.
        internal static void Animate(Rig r, Transform t, int items)
        {
            var moved = t.position - r.Last;
            moved.y = 0f;
            float d = r.Moved = moved.magnitude;
            r.Last = t.position;
            r.Rolled += d;
            for (int i = 0; i < r.Wheels.Length; i++) r.Wheels[i].localRotation = Quaternion.Euler(r.Rolled / r.Radius[i] * Mathf.Rad2Deg, 0f, 0f);
            float stride = r.Rolled * 9f;
            for (int i = 0; i < r.Legs.Length; i++) r.Legs[i].localRotation = Quaternion.Euler(Mathf.Sin(stride + (i == 0 || i == 3 ? 0f : Mathf.PI)) * 28f, 0f, 0f);
            r.Body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(stride * 0.5f)) * 0.025f, 0f);
            int shown = Mathf.Min(items, r.Crates.Length);
            for (int i = 0; i < r.Crates.Length; i++)
                if (r.Crates[i].gameObject.activeSelf != (i < shown)) r.Crates[i].gameObject.SetActive(i < shown);
            if (r.Cover.activeSelf != (items > 0)) r.Cover.SetActive(items > 0);
        }

        // Dust kicks up behind while it moves (not on Low).
        void Raise(Transform t, float d)
        {
            if (TownLife.Detail != GraphicsQuality.Level.Low && dust != null && Random.value < Mathf.Clamp01(d * 6f))
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = t.TransformPoint(new Vector3((Random.value - 0.5f) * 0.8f, 0.1f, -0.7f)),
                    startSize = 0.35f + Random.value * 0.3f,
                    applyShapeToPosition = false,
                };
                dust.Emit(ep, 1);
            }
        }

        internal static Rig Make(Transform parent, int owner)
        {
            var mat = ViewArt.Require().TravelMaterial;
            var root = new GameObject("Supply wagon").transform;
            root.SetParent(parent, false);
            var rig = new Rig();
            rig.Body = Part("Bed", root, PlaceholderModels.SupplyWagonBed(owner), mat, Vector3.zero);
            rig.Wheels = new Transform[4];
            rig.Radius = new float[4];
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                var at = new Vector3(i % 2 == 0 ? -0.44f : 0.44f, front ? 0.3f : 0.34f, front ? 0.35f : -0.55f);
                rig.Wheels[i] = Part("Wheel", rig.Body, PlaceholderModels.WagonWheel(!front), mat, at);
                rig.Radius[i] = front ? 0.24f : 0.3f;
            }
            rig.Legs = new Transform[4];
            for (int i = 0; i < 4; i++)
                rig.Legs[i] = Part("Leg", rig.Body, PlaceholderModels.MuleLeg(), mat, new Vector3(i % 2 == 0 ? -0.08f : 0.08f, 0.36f, i < 2 ? 1.02f : 1.38f));
            rig.Cover = Part("Cover", rig.Body, PlaceholderModels.WagonCover(), mat, Vector3.zero).gameObject;
            rig.Crates = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var at = new Vector3(i % 2 == 0 ? -0.16f : 0.16f, 0.44f + (i / 2) * 0.22f, -0.5f + (i % 2) * 0.03f + (i / 2) * 0.05f);
                rig.Crates[i] = Part("Crate", rig.Body, PlaceholderModels.WagonCrate(), mat, at);
                rig.Crates[i].localRotation = Quaternion.Euler(0f, i * 17f - 20f, 0f);
            }
            return rig;
        }

        internal static Transform Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        // One dust trail for every wagon: tan puffs that drift and fade.
        internal static ParticleSystem Dust(Transform parent, Material soft)
        {
            var go = new GameObject("Wheel dust");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startSpeed = 0f;
            main.startColor = new Color(Palette.Dust.r, Palette.Dust.g, Palette.Dust.b, 0.5f);
            var emission = ps.emission;
            emission.enabled = false;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.25f);
            vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = soft;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        void OnDestroy()
        {
            foreach (var kv in carts) if (kv.Value != null) Destroy(kv.Value.gameObject);
            carts.Clear();
        }
    }
}
