using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Good neighbours on the ground (<see cref="StreamNeighbours"/>): one small sign by the doors where two buildings of
    /// the player's town help each other, one for each pair a building is the heart of (a Saloon among ten houses has one). While placing: the friends
    /// already in town in a white outline, gold tiles where the building may stand beside one, and the same path between the
    /// ghost and its friends. Nothing is built again until the links, the spot or the town change. Added to the match
    /// runner by <see cref="HouseRulesView"/>.
    /// </summary>
    public sealed class NeighbourView : MonoBehaviour
    {
        MatchRunner runner;
        PlacementController placement;
        QuadBatch gold;
        readonly List<GameObject> paths = new List<GameObject>(), ghosts = new List<GameObject>();
        List<NeighbourLink> shownLinks;
        int shownVersion = -1, shownTown = -1, spotsDef = -1;
        bool drawn, paid;
        readonly List<Building> friends = new List<Building>();
        readonly HashSet<TilePos> spots = new HashSet<TilePos>();

        static readonly Color32 Fill = new Color32(255, 200, 60, 90), Edge = new Color32(255, 250, 235, 255);

        /// <summary>Paths standing now, and gold tiles while placing (for tests).</summary>
        public int Paths { get; private set; }
        public int GoldTiles { get { return drawn ? spots.Count : 0; } }
        public ICollection<TilePos> GoodGround { get { return good; } }

        const int Around = 44;
        static readonly Color32 Good = new Color32(110, 225, 90, 95);
        readonly HashSet<TilePos> good = new HashSet<TilePos>();

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            placement = GetComponent<PlacementController>();
            gold = new QuadBatch("Good neighbours", transform, ViewArt.Require().Overlay);
        }

        void LateUpdate()
        {
            var m = runner.Match;
            if (m == null) return;
            var links = StreamNeighbours.Links(m.State, m.Defs);
            if (!ReferenceEquals(links, shownLinks))
            {
                shownLinks = links;
                Paths = Lay(m, links, paths, false);
            }
            if (!AgeOfVillages.Sim.Stream.On(m.State) || placement == null || (!drawn && !placement.Active)) return;
            if (placement.Version == shownVersion && m.State.Occupancy.Version == shownTown) return;
            shownVersion = placement.Version; shownTown = m.State.Occupancy.Version;
            Placing(m);
        }

        void Placing(Match m)
        {
            drawn = placement.Active;
            gold.Begin();
            if (drawn) Glow(m); else { good.Clear(); spotsDef = -1; }
            gold.End();
            Lay(m, drawn && placement.HasSpot && placement.Result == PlacementResult.Ok ? placement.Links : Nothing, ghosts, true);
        }

        static readonly List<NeighbourLink> Nothing = new List<NeighbourLink>();

        int spotsTown = -1;

        void Glow(Match m)
        {
            var s = m.State; var d = m.Defs;
            int def = placement.Def, me = runner.HumanPlayer;
            FactionSystem.BuildingCost(s, d, me, def, out int wood, out int cost, out int stone);
            bool pays = s.Players[me].Wood >= wood * 1000 && s.Players[me].Stone >= stone * 1000 && s.Players[me].Gold >= cost * 1000;
            if (def != spotsDef || spotsTown != s.Occupancy.Version || pays != paid)
            {
                spotsDef = def; spotsTown = s.Occupancy.Version; paid = pays;
                FindSpots(s, d, me, def);
                FindGoodGround(s, d, me, def);
            }
            const float y = 0.06f, inset = 0.05f;
            foreach (var t in good) gold.Quad(new Vector3(t.X + inset, y, t.Y + inset), new Vector3(t.X + inset, y, t.Y + 1 - inset), new Vector3(t.X + 1 - inset, y, t.Y + 1 - inset), new Vector3(t.X + 1 - inset, y, t.Y + inset), Good);
            foreach (var t in spots) gold.Quad(new Vector3(t.X + inset, y, t.Y + inset), new Vector3(t.X + inset, y, t.Y + 1 - inset), new Vector3(t.X + 1 - inset, y, t.Y + 1 - inset), new Vector3(t.X + 1 - inset, y, t.Y + inset), Fill);
            foreach (var b in friends)
            {
                var bd = d.buildings[b.Def];
                Vector3 a = new Vector3(b.Origin.X, y + 0.02f, b.Origin.Y), c = a + new Vector3(bd.width, 0f, bd.height);
                gold.GroundLine(a, new Vector3(c.x, a.y, a.z), 0.12f, Edge); gold.GroundLine(new Vector3(c.x, a.y, a.z), c, 0.12f, Edge);
                gold.GroundLine(c, new Vector3(a.x, a.y, c.z), 0.12f, Edge); gold.GroundLine(new Vector3(a.x, a.y, c.z), a, 0.12f, Edge);
            }
        }

        // Where a camp goes: a Homestead or Mine on its field or vein, a Lumber camp right beside trees. Lit whether the
        // town can pay or not. Looks no farther than Around tiles from the hall.
        void FindGoodGround(MatchState s, GameDefs d, int me, int def)
        {
            good.Clear();
            if (!Gathering.IsCamp(d, def)) return;
            var bd = d.buildings[def];
            var hall = s.Map.TownHalls[me];
            bool wood = Gathering.CampResource(d, def) == Resource.Wood;
            for (int y = Mathf.Max(1, hall.Y - Around); y < Mathf.Min(s.Map.Height - bd.height - 1, hall.Y + Around); y++)
                for (int x = Mathf.Max(1, hall.X - Around); x < Mathf.Min(s.Map.Width - bd.width - 1, hall.X + Around); x++)
                {
                    if (wood && !BesideTrees(s, bd, x, y)) continue;
                    if (Gathering.CheckSite(s, d, me, def, new TilePos(x, y)) != PlacementResult.Ok || !Free(s, bd, x, y)) continue;
                    for (int j = 0; j < bd.height; j++) for (int i = 0; i < bd.width; i++) good.Add(new TilePos(x + i, y + j));
                }
        }

        static bool Free(MatchState s, BuildingDef bd, int x, int y)
        {
            for (int j = y; j < y + bd.height; j++)
                for (int i = x; i < x + bd.width; i++)
                {
                    var t = s.Map.At(i, j);
                    if (t == Sim.Terrain.Forest || TerrainRules.Unbuildable(t) || s.Occupancy.BuildingAt(new TilePos(i, j)) != 0) return false;
                }
            return true;
        }

        static bool BesideTrees(MatchState s, BuildingDef bd, int x, int y)
        {
            for (int j = y - 1; j <= y + bd.height; j++)
                for (int i = x - 1; i <= x + bd.width; i++)
                    if (Land.WoodAt(s, i, j) > 0) return true;
            return false;
        }

        // The tiles the building would cover on every spot the rules allow that touches a friend.
        void FindSpots(MatchState s, GameDefs d, int me, int def)
        {
            spots.Clear();
            var bd = d.buildings[def];
            placement.Sites.Buildings(friends);
            foreach (var f in friends)
            {
                var fd = d.buildings[f.Def];
                for (int y = f.Origin.Y - bd.height; y <= f.Origin.Y + fd.height; y++)
                    for (int x = f.Origin.X - bd.width; x <= f.Origin.X + fd.width; x++)
                    {
                        if (placement.Sites.At(x, y) == 0 || Placement.Validate(s, d, me, def, new TilePos(x, y)) != PlacementResult.Ok) continue;
                        for (int j = 0; j < bd.height; j++) for (int i = 0; i < bd.width; i++) spots.Add(new TilePos(x + i, y + j));
                    }
            }
        }

        // One path for each link of the player's town, in the pool's objects; the rest of the pool goes out of sight.
        int Lay(Match m, List<NeighbourLink> links, List<GameObject> pool, bool ghost)
        {
            var s = m.State; var d = m.Defs;
            int n = 0;
            signed.Clear();
            for (int i = 0; i < links.Count; i++)
            {
                var a = s.Buildings.Find(x => x.Id == links[i].A);
                var b = s.Buildings.Find(x => x.Id == links[i].B);
                if ((ghost ? a ?? b : b == null ? null : a) == null || (a ?? b).Owner != runner.HumanPlayer || StreamNeighbours.Again(links, i)) continue;
                if (!ghost)
                {
                    if (!links[i].Works || !SignSpot(s, d, links, i, a, b)) continue;
                    signed.Add((b.Id, links[i].Pair));
                }
                if (pool.Count == n)
                {
                    var go = new GameObject("Neighbours' path");
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>();
                    go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
                    pool.Add(go);
                }
                var path = pool[n++];
                Seam(Foot(d, a), Foot(d, b), out var at, out bool turned);
                if (!ghost) { turned = false; at.z -= SignOut; }
                at.y = WorldGround.Height(at.x, at.z) + (turned ? 0.7f : 0f); // behind a roof the sign stands higher
                path.transform.localPosition = at;
                path.transform.localRotation = Quaternion.Euler(0f, turned ? 90f : 0f, 0f);
                path.GetComponent<MeshFilter>().sharedMesh = ghost ? PlaceholderModels.NeighbourPath(StreamNeighbours.Pairs(d)[links[i].Pair].prop, true)
                    : PlaceholderModels.NeighbourSign(StreamNeighbours.Pairs(d)[links[i].Pair].prop);
                path.SetActive(true);
            }
            for (int i = n; i < pool.Count; i++) pool[i].SetActive(false);
            return n;
        }

        const float SignOut = 0.35f; // before the wall, from the seam's near end
        readonly HashSet<(int, int)> signed = new HashSet<(int, int)>();

        // A sign goes where the two stand side by side and nothing is built before their shared wall; one for each heart and pair.
        bool SignSpot(MatchState s, GameDefs d, List<NeighbourLink> links, int i, Building a, Building b)
        {
            if (signed.Contains((b.Id, links[i].Pair))) return false;
            Seam(Foot(d, a), Foot(d, b), out var at, out bool turned);
            if (turned) return false;
            int x = Mathf.RoundToInt(at.x), y = Mathf.FloorToInt(at.z) - 1;
            return s.Occupancy.BuildingAt(new TilePos(x - 1, y)) == 0 && s.Occupancy.BuildingAt(new TilePos(x, y)) == 0;
        }

        // The building's footprint, or the ghost's for the one being placed.
        Rect Foot(GameDefs d, Building b)
        {
            var bd = d.buildings[b != null ? b.Def : placement.Def];
            var o = b != null ? b.Origin : placement.Origin;
            return new Rect(o.X, o.Y, bd.width, bd.height);
        }

        // Where the path crosses the wall two touching footprints share: at its near end, by the doors; in its middle (turned) when one stands behind the other.
        static void Seam(Rect a, Rect b, out Vector3 at, out bool turned)
        {
            float x0 = Mathf.Max(a.xMin, b.xMin), x1 = Mathf.Min(a.xMax, b.xMax), z0 = Mathf.Max(a.yMin, b.yMin), z1 = Mathf.Min(a.yMax, b.yMax);
            turned = x1 - x0 > z1 - z0;
            at = new Vector3((x0 + x1) * 0.5f, 0f, turned ? (z0 + z1) * 0.5f : z0 + 0.1f);
        }

        /// <summary>The glow of what a soldier carries from its door: the first hit still to come, else the Smithy's steel.</summary>
        public static Color Gift(GameDefs d, int gifts)
        {
            var color = new Color(1f, 0.62f, 0.18f);
            for (int k = 0; k < StreamNeighbours.Pairs(d).Count; k++)
            {
                var p = StreamNeighbours.Pairs(d)[k];
                if ((gifts & 1 << k) == 0 || p.effect == StreamNeighbours.SoldierDamage) continue;
                color = p.effect == StreamNeighbours.FirstBlast ? new Color(1f, 0.2f, 0.05f) : p.radius > 0 ? new Color(0.3f, 0.75f, 1f) : new Color(1f, 0.95f, 0.6f);
            }
            return color;
        }
    }
}
