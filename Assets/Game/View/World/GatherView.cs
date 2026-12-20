using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Gathering on the map (gathering round): each resource point is a ring on the ground the size of its claim
    /// area, in the colour of its resource (crop green food, pine wood, gold), with one stake per richness tier; and
    /// every hauler is a small figure in its team's colour walking between its camp and drop-off, a sack on its back
    /// while it carries a load, lying down while it is out of work. Added to the match runner by
    /// <see cref="GatherHud"/>.
    /// </summary>
    public sealed class GatherView : MonoBehaviour
    {
        MatchRunner runner;
        GameObject points;
        Mesh pointMesh;
        readonly Mesh[] figure = new Mesh[2];
        Mesh sackMesh, logsMesh, oreMesh;
        readonly Dictionary<int, Transform> haulers = new Dictionary<int, Transform>();
        readonly List<int> stale = new List<int>();
        readonly HashSet<int> seen = new HashSet<int>();
        object shownMap;

        PlacementController placement;

        void Awake() { runner = GetComponent<MatchRunner>(); placement = FindAnyObjectByType<PlacementController>(); }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            if (!ReferenceEquals(shownMap, m.State.Map)) Rebuild(m);
            if (m.State.Map.ResourcePoints == null) return;
            // Land round: no rings on the ground but while a camp is being placed; what is left shows itself (LandView).
            bool rings = !Land.On(m.State) || (placement != null && placement.Active && Gathering.IsCamp(m.Defs, placement.Def));
            if (points != null && points.activeSelf != rings) points.SetActive(rings);
            SyncHaulers(m);
            SyncHand(m);
        }

        // The builder sent to gather by hand: a brass ring round the place, and the load on their shoulder.
        GameObject handRing, handLoad;
        Mesh handRingMesh;

        void SyncHand(Match m)
        {
            int me = runner.HumanPlayer;
            if (me < 0 || me >= m.State.Builders.Length || m.Defs.gather == null) return;
            var b = m.State.Builders[me];
            if (handRing == null)
            {
                if (b.HandPoint == 0 && b.HandCarry == 0) return;
                var kit = new MeshKit();
                float r = m.Defs.gather.claimRadius + 0.5f;
                kit.Ring(Vector3.zero, r + 0.1f, r + 0.38f, 32, Swatch.Brass);
                handRingMesh = kit.ToMesh("Gathering by hand");
                handRing = Part("Gathering by hand", handRingMesh);
                handLoad = Part("Builder's load", null);
            }
            bool to = b.HandPoint > 0;
            if (handRing.activeSelf != to) handRing.SetActive(to);
            if (to) handRing.transform.position = WorldSpace.TileCenter(HandGather.PosOf(m.State, b.HandPoint - 1)) + Vector3.up * 0.06f;
            bool full = b.HandCarry > 0;
            if (handLoad.activeSelf != full) { handLoad.SetActive(full); if (full) handLoad.transform.position = WorldSpace.FromMilli(b.Pos); }
            if (!full) return;
            var cargo = Cargo(b.HandKind);
            var filter = handLoad.GetComponent<MeshFilter>();
            if (filter.sharedMesh != cargo) filter.sharedMesh = cargo;
            var aim = WorldSpace.FromMilli(b.Pos);
            handLoad.transform.position = Vector3.MoveTowards(handLoad.transform.position, aim, ViewClock.Delta * (m.Defs.rules.builderSpeed / (float)Geo.Tile) * 15f);
        }

        GameObject Part(string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
            go.SetActive(false);
            return go;
        }

        void OnDestroy()
        {
            Clear();
            for (int i = 0; i < figure.Length; i++) if (figure[i] != null) Destroy(figure[i]);
            if (sackMesh != null) Destroy(sackMesh);
            if (logsMesh != null) Destroy(logsMesh);
            if (oreMesh != null) Destroy(oreMesh);
        }

        void Clear()
        {
            if (points != null) Destroy(points);
            if (pointMesh != null) Destroy(pointMesh);
            points = null; pointMesh = null;
            if (handRing != null) Destroy(handRing);
            if (handLoad != null) Destroy(handLoad);
            if (handRingMesh != null) Destroy(handRingMesh);
            handRing = null; handLoad = null; handRingMesh = null;
            foreach (var kv in haulers) if (kv.Value != null) Destroy(kv.Value.gameObject);
            haulers.Clear();
        }

        public static Swatch ResourceSwatch(Resource kind)
        {
            return kind == Resource.Food ? Swatch.Crop : kind == Resource.Wood ? Swatch.PineLight : Swatch.GoldFleck;
        }

        void Rebuild(Match m)
        {
            Clear();
            shownMap = m.State.Map;
            var list = m.State.Map.ResourcePoints;
            if (list == null || m.Defs.gather == null) return;
            var kit = new MeshKit();
            float r = m.Defs.gather.claimRadius + 0.5f;
            foreach (var p in list)
            {
                if (p.Kind == Resource.Wood && Land.On(m.State)) continue; // a Lumber camp goes wherever there are trees
                var c = WorldSpace.TileCenter(p.Pos) + Vector3.up * 0.04f;
                var sw = ResourceSwatch(p.Kind);
                kit.Ring(c, r - 0.12f, r, 28, sw);
                for (int t = 0; t <= p.Tier; t++)
                {
                    float a = Mathf.PI * (0.25f + 0.22f * t);
                    var at = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    kit.Cylinder(at, 0.09f, 0.07f, 0.55f, 5, Swatch.Brass, sw);
                }
            }
            pointMesh = kit.ToMesh("Resource points");
            points = new GameObject("Resource points");
            points.transform.SetParent(transform, false);
            points.AddComponent<MeshFilter>().sharedMesh = pointMesh;
            points.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
        }

        Mesh Figure(int owner)
        {
            if (figure[owner] != null) return figure[owner];
            var kit = new MeshKit();
            kit.Block(Vector3.zero, new Vector3(0.12f, 0.22f, 0.1f), Swatch.Denim);
            kit.Block(new Vector3(0, 0.22f, 0), new Vector3(0.2f, 0.22f, 0.13f), Swatches.Team(owner));
            kit.Blob(new Vector3(0, 0.52f, 0), new Vector3(0.08f, 0.08f, 0.08f), 6, 3, Swatch.Skin);
            kit.Cylinder(new Vector3(0, 0.58f, 0), 0.13f, 0.12f, 0.03f, 8, Swatch.Felt, Swatch.Felt);
            figure[owner] = kit.ToMesh("Hauler " + owner);
            return figure[owner];
        }

        // Buildings lane: the load shows what it is: a sack of grain with ears of wheat, a bundle of logs on the
        // shoulder, a pan heaped with gold ore.
        Mesh Cargo(Resource kind)
        {
            if (kind == Resource.Wood)
            {
                if (logsMesh != null) return logsMesh;
                var k = new MeshKit();
                for (int i = 0; i < 3; i++)
                {
                    k.Push(Matrix4x4.TRS(new Vector3(-0.2f, 0.5f + (i == 2 ? 0.07f : 0f), -0.06f + (i == 1 ? 0.07f : 0f) - (i == 2 ? 0.035f : 0f)), Quaternion.Euler(0f, 0f, -90f), Vector3.one));
                    k.Cylinder(Vector3.zero, 0.04f, 0.04f, 0.42f, 6, Swatch.Bark, Swatch.Plank);
                    k.Pop();
                }
                k.Beam(new Vector3(0.02f, 0.46f, -0.1f), new Vector3(0.02f, 0.58f, -0.02f), 0.015f, Swatch.Leather);
                logsMesh = k.ToMesh("Hauler logs");
                return logsMesh;
            }
            if (kind == Resource.Gold)
            {
                if (oreMesh != null) return oreMesh;
                var k = new MeshKit();
                k.Cylinder(new Vector3(0, 0.26f, 0.13f), 0.07f, 0.11f, 0.06f, 8, Swatch.Iron, Swatch.Iron);
                for (int i = 0; i < 4; i++)
                    k.Blob(new Vector3(-0.04f + (i % 2) * 0.07f, 0.33f + (i / 2) * 0.03f, 0.1f + (i % 3) * 0.03f), Vector3.one * 0.035f, 5, 3, Swatch.GoldFleck, 0.2f, i);
                oreMesh = k.ToMesh("Hauler ore");
                return oreMesh;
            }
            if (sackMesh != null) return sackMesh;
            var kit = new MeshKit();
            kit.Blob(new Vector3(0, 0.36f, -0.12f), new Vector3(0.11f, 0.13f, 0.08f), 6, 3, Swatch.Canvas);
            for (int i = 0; i < 3; i++)
                kit.Beam(new Vector3(-0.03f + i * 0.03f, 0.46f, -0.12f), new Vector3(-0.06f + i * 0.06f, 0.6f, -0.14f), 0.02f, Swatch.Hay);
            sackMesh = kit.ToMesh("Hauler sack");
            return sackMesh;
        }

        void SyncHaulers(Match m)
        {
            var g = m.State.Gather;
            seen.Clear();
            float step = ViewClock.Delta * (m.Defs.gather.haulerSpeed / (float)Geo.Tile) * 10f * 1.5f;
            foreach (var h in g.Haulers)
            {
                seen.Add(h.Id);
                if (!haulers.TryGetValue(h.Id, out var t) || t == null)
                {
                    t = MakeHauler(h.Owner);
                    t.position = WorldSpace.FromMilli(h.Pos);
                    haulers[h.Id] = t;
                }
                var target = WorldSpace.FromMilli(h.Pos);
                var dir = target - t.position;
                if (dir.sqrMagnitude > 4f) t.position = target;
                else t.position = Vector3.MoveTowards(t.position, target, Mathf.Max(step, dir.magnitude * 0.2f));
                bool down = h.State == HaulerState.Down;
                if (!down && dir.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z));
                var body = t.GetChild(0);
                bool walking = !down && dir.sqrMagnitude > 1e-5f;
                float bob = walking ? Mathf.Abs(Mathf.Sin(ViewClock.Time * 11f + h.Id)) * 0.03f : 0f;
                body.localRotation = down ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.Euler(walking ? Mathf.Sin(ViewClock.Time * 11f + h.Id) * 4f : 0f, 0f, 0f);
                body.localPosition = down ? new Vector3(0f, 0.08f, 0f) : new Vector3(0f, bob, 0f);
                int kind = h.Kind == Resource.Wood ? 1 : h.Kind == Resource.Gold ? 2 : 0;
                var errand = GoldRush.ErrandOf(m.State, h.Id); // house rules: a fallen hero's gold on its back
                bool loaded = h.Carry > 0;
                if (errand != null && errand.Carry > 0) { loaded = true; kind = 0; }
                for (int c = 0; c < 3; c++)
                {
                    var load = body.GetChild(c).gameObject;
                    bool on = loaded && c == kind;
                    if (load.activeSelf != on) load.SetActive(on);
                }
            }
            stale.Clear();
            foreach (var kv in haulers) if (!seen.Contains(kv.Key)) stale.Add(kv.Key);
            foreach (var id in stale)
            {
                if (haulers[id] != null) Destroy(haulers[id].gameObject);
                haulers.Remove(id);
            }
        }

        Transform MakeHauler(int owner)
        {
            var mat = ViewArt.Require().ModelMaterial;
            var root = new GameObject("Hauler").transform;
            root.SetParent(transform, false);
            var body = new GameObject("Body");
            body.transform.SetParent(root, false);
            body.AddComponent<MeshFilter>().sharedMesh = Figure(owner == 1 ? 1 : 0);
            body.AddComponent<MeshRenderer>().sharedMaterial = mat;
            for (int c = 0; c < 3; c++)
            {
                var load = new GameObject(c == 0 ? "Sack" : c == 1 ? "Logs" : "Ore");
                load.transform.SetParent(body.transform, false);
                load.AddComponent<MeshFilter>().sharedMesh = Cargo(c == 0 ? Resource.Food : c == 1 ? Resource.Wood : Resource.Gold);
                load.AddComponent<MeshRenderer>().sharedMaterial = mat;
                load.SetActive(false);
            }
            return root;
        }

        /// <summary>How many hauler figures are shown (for tests).</summary>
        public int ShownHaulers { get { return haulers.Count; } }

        /// <summary>Whether the resource point rings are built (for tests).</summary>
        public bool ShowsPoints { get { return points != null; } }
    }
}
