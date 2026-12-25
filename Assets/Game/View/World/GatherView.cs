using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Gathering on the map (gathering round): the ground shows each resource point by what lies at its edge, one pile
    /// per richness tier (sheaves at a field, stumps and cut logs at a wood, boulders with gold in them at a digging);
    /// the ring of its claim area, in the colour of its resource, shows while the player needs it: while a camp for it
    /// (or a Depot) is placed, while the pointer is on the point or on its camp, and while its camp is selected; and
    /// every hauler is a small figure in its team's colour walking between its camp and drop-off, a sack on its back
    /// while it carries a load, lying down while it is out of work. Added to the match runner by
    /// <see cref="GatherHud"/>.
    /// </summary>
    public sealed class GatherView : MonoBehaviour
    {
        MatchRunner runner;
        GameObject points;
        Mesh pointMesh;
        readonly Mesh[] figure = new Mesh[Sides.MaxSeats];
        Mesh sackMesh, logsMesh, oreMesh, stoneMesh;
        readonly Dictionary<int, Transform> haulers = new Dictionary<int, Transform>();
        readonly List<int> stale = new List<int>();
        readonly HashSet<int> seen = new HashSet<int>();
        object shownMap;
        MarkNeeds needs;
        QuadBatch rings;
        float[] ringShown = new float[0];
        bool ringsDrawn;

        void Awake() { runner = GetComponent<MatchRunner>(); needs = MarkNeeds.On(gameObject); }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            if (!ReferenceEquals(shownMap, m.State.Map)) Rebuild(m);
            if (m.State.Map.ResourcePoints == null) return;
            // Land round: nothing laid out on the ground but while a camp is being placed; what is left shows itself (LandView).
            bool laid = !Land.On(m.State) || (needs.Placing >= 0 && Gathering.IsCamp(m.Defs, needs.Placing));
            if (points != null && points.activeSelf != laid) points.SetActive(laid);
            if (m.Defs.gather != null) Rings(m);
            SyncHaulers(m);
            SyncHand(m);
        }

        /// <summary>How strongly this point's ring shows now, 0 to 1 (for tests).</summary>
        public float RingShown(int point) { return point >= 0 && point < ringShown.Length ? ringShown[point] : 0f; }

        void Rings(Match m)
        {
            var s = m.State; var d = m.Defs;
            var list = s.Map.ResourcePoints;
            if (ringShown.Length != list.Length) ringShown = new float[list.Length];
            int placing = needs.Placing;
            bool all = GroundMarks.Always || (placing >= 0 && Gathering.IsDepot(d, placing) && !Stream.On(s)) /* there it goes anywhere */;
            int ofSelected = CampPoint(s, d, needs.Selected), ofHovered = CampPoint(s, d, needs.HoveredBuilding);
            var kind = placing >= 0 ? Gathering.CampResource(d, placing) : Resource.None;
            bool any = false;
            for (int i = 0; i < list.Length; i++)
            {
                bool want = all || i == needs.HoveredPoint || i == ofSelected || i == ofHovered || (kind == list[i].Kind && Gathering.ClaimedBy(s, d, i) == null); // placing a camp: the free sites of its kind
                want &= list[i].Kind != Resource.Wood || !Land.On(s); // a Lumber camp goes beside any trees
                ringShown[i] = MarkNeeds.Fade(ringShown[i], want);
                any |= ringShown[i] > 0f;
            }
            if (!any && !ringsDrawn) return;
            if (rings == null) rings = new QuadBatch("Claim rings", transform, ViewArt.Require().Overlay);
            rings.Begin();
            float r = d.gather.claimRadius + 0.44f;
            for (int i = 0; i < list.Length && any; i++)
            {
                if (ringShown[i] <= 0f) continue;
                var c = WorldSpace.TileCenter(list[i].Pos) + Vector3.up * 0.05f;
                var col = Swatches.ColorOf(ResourceSwatch(list[i].Kind));
                col.a = 0.9f * ringShown[i];
                const int Parts = 40;
                var from = c + new Vector3(r, 0f, 0f);
                for (int k = 1; k <= Parts; k++)
                {
                    float a = k * Mathf.PI * 2f / Parts;
                    var to = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    rings.GroundLine(from, to, 0.12f, col);
                    from = to;
                }
            }
            rings.End();
            ringsDrawn = any;
        }

        // The point the building with this id is a camp on, or -1.
        static int CampPoint(MatchState s, GameDefs d, int id)
        {
            if (id == 0) return -1;
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Id == id) return Gathering.PointOf(s, d, s.Buildings[i]);
            return -1;
        }

        // The builder sent to gather by hand: a brass ring round the place for a few seconds after the order (and while
        // the pointer is there), and the load on their shoulder.
        const float HandRingFor = 4f;
        int handPoint;
        float handUntil;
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
            if (b.HandPoint != handPoint) { handPoint = b.HandPoint; handUntil = Time.unscaledTime + HandRingFor; }
            bool to = b.HandPoint > 0 && (GroundMarks.Always || Time.unscaledTime < handUntil || needs.HoveredPoint == b.HandPoint - 1);
            if (handRing.activeSelf != to) handRing.SetActive(to);
            if (to) handRing.transform.position = WorldSpace.TileCenter(HandGather.PosOf(m.State, b.HandPoint - 1)) + Vector3.up * 0.06f;
            bool full = b.HandCarry > 0;
            if (handLoad.activeSelf != full) { handLoad.SetActive(full); if (full) handLoad.transform.position = WorldGround.On(WorldSpace.FromMilli(b.Pos)); }
            if (!full) return;
            var cargo = Cargo(b.HandKind);
            var filter = handLoad.GetComponent<MeshFilter>();
            if (filter.sharedMesh != cargo) filter.sharedMesh = cargo;
            var aim = WorldGround.On(WorldSpace.FromMilli(b.Pos));
            handLoad.transform.position = Vector3.MoveTowards(handLoad.transform.position, aim, ViewClock.Delta * (m.Defs.rules.builderSpeed / (float)Geo.Tile) * 15f);
        }

        GameObject Part(string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().TravelMaterial;
            go.SetActive(false);
            return go;
        }

        void OnDestroy()
        {
            Clear();
            if (sackMesh != null) Destroy(sackMesh);
            if (logsMesh != null) Destroy(logsMesh);
            if (stoneMesh != null) Destroy(stoneMesh);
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
            for (int i = 0; i < figure.Length; i++) { if (figure[i] != null) Destroy(figure[i]); figure[i] = null; } // the next match may have other people
        }

        public static Swatch ResourceSwatch(Resource kind)
        {
            return kind == Resource.Food ? Swatch.Crop : kind == Resource.Wood ? Swatch.PineLight : kind == Resource.Stone ? Swatch.Stone : Swatch.GoldFleck;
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
                for (int t = 0; t <= p.Tier; t++)
                {
                    float a = Mathf.PI * (0.25f + 0.22f * t);
                    var at = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    Pile(kit, at, p.Kind, p.Pos.X * 7 + p.Pos.Y * 13 + t);
                }
            }
            pointMesh = kit.ToMesh("Resource points");
            points = new GameObject("Resource points");
            points.transform.SetParent(transform, false);
            points.AddComponent<MeshFilter>().sharedMesh = pointMesh;
            points.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
        }

        // What lies at the edge of a point: two sheaves, a stump by cut logs, or a boulder with gold in it.
        static void Pile(MeshKit kit, Vector3 at, Resource kind, int seed)
        {
            kit.Push(at, seed * 53f % 360f, 1f);
            if (kind == Resource.Wood)
            {
                kit.Cylinder(new Vector3(-0.42f, 0f, 0.1f), 0.17f, 0.14f, 0.2f, 7, Swatch.Bark, Swatch.Plank);
                for (int i = 0; i < 3; i++)
                {
                    kit.Push(Matrix4x4.TRS(new Vector3(-0.1f, i == 2 ? 0.25f : 0.09f, (i == 0 ? -0.1f : i == 1 ? 0.1f : 0f) - 0.12f), Quaternion.Euler(0f, 0f, -90f), Vector3.one));
                    kit.Cylinder(Vector3.zero, 0.09f, 0.085f, 0.72f, 6, Swatch.Bark, Swatch.Plank);
                    kit.Pop();
                }
            }
            else if (kind == Resource.Stone)
                for (int i = 0; i < 3; i++) kit.Blob(new Vector3(i * 0.3f - 0.3f, 0.08f, i % 2 * 0.16f), new Vector3(0.22f, 0.17f, 0.2f), 6, 3, i == 1 ? Swatch.RockDark : Swatch.Stone, 0.2f, seed + i);
            else if (kind == Resource.Gold)
            {
                kit.Blob(new Vector3(0f, 0.1f, 0f), new Vector3(0.3f, 0.24f, 0.25f), 7, 4, Swatch.Rock, 0.22f, seed);
                kit.Blob(new Vector3(0.32f, 0.05f, 0.12f), new Vector3(0.16f, 0.13f, 0.15f), 6, 3, Swatch.RockDark, 0.22f, seed + 1);
                for (int i = 0; i < 4; i++)
                    kit.Blob(new Vector3(-0.14f + i * 0.1f, 0.24f + (i % 2) * 0.05f, -0.1f + (i % 3) * 0.08f), Vector3.one * 0.06f, 5, 3, Swatch.GoldFleck, 0.2f, seed + i);
            }
            else
                for (int i = 0; i < 2; i++)
                {
                    var foot = new Vector3(i * 0.4f - 0.2f, 0f, i * 0.16f);
                    kit.Cylinder(foot, 0.15f, 0.06f, 0.26f, 6, Swatch.Hay, Swatch.Hay);
                    kit.Cylinder(foot + Vector3.up * 0.26f, 0.06f, 0.17f, 0.2f, 6, Swatch.Hay, Swatch.Hay);
                }
            kit.Pop();
        }

        Mesh Figure(int owner)
        {
            if (figure[owner] != null) return figure[owner];
            figure[owner] = PlaceholderModels.HaulerMesh(owner);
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
            if (kind == Resource.Stone)
            {
                if (stoneMesh != null) return stoneMesh;
                var k = new MeshKit();
                k.Block(new Vector3(0f, 0.27f, 0.16f), new Vector3(0.2f, 0.12f, 0.14f), Swatch.Stone, Swatch.Stone);
                stoneMesh = k.ToMesh("Hauler stone");
                return stoneMesh;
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
                    t.position = WorldGround.On(WorldSpace.FromMilli(h.Pos));
                    haulers[h.Id] = t;
                }
                var target = WorldGround.On(WorldSpace.FromMilli(h.Pos));
                var dir = target - t.position;
                bool sees = !FogOfWar.Hides(h.Owner, target); // fog of war
                if (t.gameObject.activeSelf != sees) t.gameObject.SetActive(sees);
                if (dir.sqrMagnitude > 4f || !sees) t.position = target;
                else t.position = Vector3.MoveTowards(t.position, target, Mathf.Max(step, dir.magnitude * 0.2f));
                bool down = h.State == HaulerState.Down;
                if (!down && dir.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z));
                var body = t.GetChild(0);
                bool walking = !down && dir.sqrMagnitude > 1e-5f;
                float bob = walking ? Mathf.Abs(Mathf.Sin(ViewClock.Time * 11f + h.Id)) * 0.03f : 0f;
                body.localRotation = down ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.Euler(walking ? Mathf.Sin(ViewClock.Time * 11f + h.Id) * 4f : 0f, 0f, 0f);
                body.localPosition = down ? new Vector3(0f, 0.08f, 0f) : new Vector3(0f, bob, 0f);
                int kind = h.Kind == Resource.Wood ? 1 : h.Kind == Resource.Gold ? 2 : h.Kind == Resource.Stone ? 3 : 0;
                var errand = GoldRush.ErrandOf(m.State, h.Id); // house rules: a fallen hero's gold on its back
                bool loaded = h.Carry > 0;
                if (errand != null && errand.Carry > 0) { loaded = true; kind = 0; }
                for (int c = 0; c < 4; c++)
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
            var mat = ViewArt.Require().FigureMaterial;
            var root = new GameObject("Hauler").transform;
            root.SetParent(transform, false);
            var body = new GameObject("Body");
            body.transform.SetParent(root, false);
            body.AddComponent<MeshFilter>().sharedMesh = Figure(owner > 0 && owner < Sides.MaxSeats ? owner : 0);
            body.AddComponent<MeshRenderer>().sharedMaterial = mat;
            for (int c = 0; c < 4; c++)
            {
                var load = new GameObject(c == 0 ? "Sack" : c == 1 ? "Logs" : c == 2 ? "Ore" : "Stone");
                load.transform.SetParent(body.transform, false);
                load.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                load.AddComponent<MeshFilter>().sharedMesh = Cargo(c == 0 ? Resource.Food : c == 1 ? Resource.Wood : c == 2 ? Resource.Gold : Resource.Stone);
                load.AddComponent<MeshRenderer>().sharedMaterial = mat;
                load.SetActive(false);
            }
            return root;
        }

        /// <summary>How many hauler figures are shown (for tests).</summary>
        public int ShownHaulers { get { return haulers.Count; } }

        /// <summary>Whether the resource points are laid out on the ground (for tests).</summary>
        public bool ShowsPoints { get { return points != null; } }
    }
}
