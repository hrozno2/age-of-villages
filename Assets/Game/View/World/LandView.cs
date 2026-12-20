using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Land round, on the ground: tells <see cref="MapView"/> which trees have fallen (their chunk is drawn again over the
    /// next frames), draws at every gold and food site a ring of ore boulders or berry bushes that thins out as the site
    /// is used up, and lights up the trees or the site the player points at. Added to the match runner by
    /// <see cref="LandHud"/>.
    /// </summary>
    public sealed class LandView : MonoBehaviour
    {
        const int Heaps = 10;

        MatchRunner runner;
        MapView map;
        Camera cam;
        Match shownFor;
        int landVersion, occupancy, heapKey, lightKey;
        float heapAt;
        readonly Dictionary<int, int> drawn = new Dictionary<int, int>(); // tile -> 0 tree, 1 stump, 2 built over
        MeshFilter heaps, light;

        /// <summary>Felled tiles passed on to the map (for tests).</summary>
        public int TreesFallen { get; private set; }

        void Awake() { runner = GetComponent<MatchRunner>(); }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            bool on = Land.On(m.State);
            if (!ReferenceEquals(shownFor, m))
            {
                shownFor = m;
                drawn.Clear();
                TreesFallen = 0;
                heapKey = 0; lightKey = 0; heapAt = 0f;
                Show(heaps, null); Show(light, null);
                // The scenery was built from this state: what is felled already is drawn so.
                if (on) foreach (int tile in m.State.Land.Cut) drawn[tile] = Look(m.State, tile);
                landVersion = m.State.Land.Version; occupancy = m.State.Occupancy.Version;
            }
            if (!on) return;
            Trees(m.State);
            if (Time.unscaledTime >= heapAt) { heapAt = Time.unscaledTime + 1f; Sites(m); }
        }

        void OnDestroy()
        {
            foreach (var f in new[] { heaps, light }) if (f != null && f.sharedMesh != null) Destroy(f.sharedMesh);
        }

        /// <summary>The model a building wears: an Outpost's building borrows another's until it has one of its own.</summary>
        public static string Look(GameDefs d, string id)
        {
            if (d.land != null && d.land.outworks != null)
                foreach (var k in d.land.outworks.kinds) if (k.building.id == id && !string.IsNullOrEmpty(k.look)) return k.look;
            return id;
        }

        static int Look(MatchState s, int tile)
        {
            var t = new TilePos(tile % s.Map.Width, tile / s.Map.Width);
            return !Land.Stump(s, t.X, t.Y) ? 0 : s.Occupancy.BuildingAt(t) != 0 ? 2 : 1;
        }

        void Trees(MatchState s)
        {
            if (landVersion == s.Land.Version && occupancy == s.Occupancy.Version) return;
            landVersion = s.Land.Version; occupancy = s.Occupancy.Version;
            if (map == null) map = FindAnyObjectByType<MapView>();
            foreach (int tile in s.Land.Cut)
            {
                int now = Look(s, tile);
                drawn.TryGetValue(tile, out int was);
                if (was == now) continue;
                drawn[tile] = now;
                if (was == 0) TreesFallen++;
                if (map != null) map.TreeChanged(tile % s.Map.Width, tile / s.Map.Width);
            }
        }

        // ---------------- Veins and herds ----------------

        void Sites(Match m)
        {
            var s = m.State;
            var points = s.Map.ResourcePoints;
            int key = 17;
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i].Kind == Resource.Wood) continue;
                int n = Standing(m, i);
                for (int k = 0; k < n; k++) if (s.Occupancy.BuildingAt(Tile(points[i].Pos, k)) != 0) key = key * 31 + i * Heaps + k;
                key = key * 31 + n;
            }
            if (key == heapKey) return;
            heapKey = key;
            var kit = new MeshKit();
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i].Kind == Resource.Wood) continue;
                int n = Standing(m, i);
                for (int k = 0; k < n; k++)
                {
                    if (s.Occupancy.BuildingAt(Tile(points[i].Pos, k)) != 0) continue;
                    var at = Spot(points[i].Pos, k);
                    at.y = WorldGround.Height(at.x, at.z);
                    float big = 0.8f + 0.4f * Noise.Hash(i, k, 5);
                    if (points[i].Kind == Resource.Gold)
                    {
                        kit.Blob(at + Vector3.up * 0.14f * big, new Vector3(0.34f, 0.24f, 0.3f) * big, 6, 4, Swatch.RockDark, 0.25f, i * 31 + k);
                        for (int g = 0; g < 3; g++)
                            kit.Blob(at + new Vector3(-0.16f + g * 0.15f, 0.25f, -0.1f + g % 2 * 0.17f) * big, Vector3.one * 0.085f * big, 5, 3, Swatch.GoldFleck, 0.2f, k * 7 + g);
                    }
                    else
                    {
                        kit.Blob(at + Vector3.up * 0.2f * big, new Vector3(0.32f, 0.26f, 0.32f) * big, 7, 4, Swatch.Juniper, 0.25f, i * 31 + k);
                        for (int g = 0; g < 4; g++)
                            kit.Blob(at + new Vector3(Mathf.Cos(g * 1.7f) * 0.26f, 0.2f + g * 0.06f, Mathf.Sin(g * 1.7f) * 0.26f) * big, Vector3.one * 0.05f, 4, 3, Swatch.TeamRedDark, 0f, g);
                    }
                }
            }
            Show(Filter(ref heaps, "Veins and berries"), kit.VertexCount > 0 ? kit.ToMesh("Veins and berries") : null);
        }

        static int Standing(Match m, int point) { return (LandHud.Left(m, point) * Heaps + 99) / 100; }

        // Just outside the ground camps claim, so they are seen beside them.
        static Vector3 Spot(TilePos p, int k)
        {
            float a = (k + 0.5f) / Heaps * Mathf.PI * 2f * 3f + k * 0.21f; // round the place three steps at a time: it thins evenly
            return new Vector3(p.X + 0.5f + Mathf.Cos(a) * 3.05f, 0f, p.Y + 0.5f + Mathf.Sin(a) * 3.05f);
        }

        static TilePos Tile(TilePos p, int k) { var at = Spot(p, k); return new TilePos(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z)); }

        // ---------------- What the pointer means ----------------

        /// <summary>Lights up the trees in reach of a camp (def, or a tree's own tile with def -1 and point -1), or the vein or
        /// herd of the point; nothing with def -1 and point 0 at the default tile.</summary>
        public void Highlight(TilePos at, int def, int point)
        {
            var m = runner != null ? runner.Match : null;
            bool none = m == null || !Land.On(m.State) || (def < 0 && point == 0 && at.X == 0 && at.Y == 0);
            int key = none ? 0 : 1 + ((at.Y * 512 + at.X) * 64 + def + 1) * 31 + point + m.State.Land.Version * 1000003;
            if (key == lightKey) return;
            lightKey = key;
            if (none) { Show(light, null); return; }
            var s = m.State; var d = m.Defs;
            var kit = new MeshKit();
            var kind = def >= 0 ? Gathering.CampResource(d, def) : point < 0 ? Resource.Wood : s.Map.ResourcePoints[point].Kind;
            if (kind == Resource.Wood)
            {
                var c = def >= 0 ? new Vec2i(at.X * Geo.Tile + d.buildings[def].width * Geo.Tile / 2, at.Y * Geo.Tile + d.buildings[def].height * Geo.Tile / 2) : Geo.TileCenter(at);
                int reach = d.land.chopReach, cx = c.X / Geo.Tile, cy = c.Y / Geo.Tile;
                long max = (long)reach * Geo.Tile * reach * Geo.Tile;
                for (int y = cy - reach; y <= cy + reach; y++)
                    for (int x = cx - reach; x <= cx + reach; x++)
                        if (Land.WoodAt(s, x, y) > 0 && Geo.DistSq(c, Geo.TileCenter(new TilePos(x, y))) <= max)
                            kit.Ring(new Vector3(x + 0.5f, 0.07f, y + 0.5f), 0.34f, 0.47f, 8, Swatch.Brass);
            }
            else if (point >= 0)
                kit.Ring(WorldSpace.TileCenter(s.Map.ResourcePoints[point].Pos) + Vector3.up * 0.07f, 3.5f, 3.7f, 36, Swatch.Brass);
            Show(Filter(ref light, "Site pointed at"), kit.VertexCount > 0 ? kit.ToMesh("Site pointed at") : null);
        }

        /// <summary>The ground under a screen point.</summary>
        public bool Ground(Vector2 screen, out Vector3 at)
        {
            at = default;
            if (cam == null) cam = Camera.main;
            if (cam == null) return false;
            var ray = cam.ScreenPointToRay(screen);
            if (ray.direction.y >= -1e-4f) return false;
            at = ray.origin + ray.direction * (-ray.origin.y / ray.direction.y);
            return true;
        }

        MeshFilter Filter(ref MeshFilter f, string name)
        {
            if (f != null) return f;
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            f = go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
            return f;
        }

        static void Show(MeshFilter f, Mesh mesh)
        {
            if (f == null) return;
            if (f.sharedMesh != null) Destroy(f.sharedMesh);
            f.sharedMesh = mesh;
            f.gameObject.SetActive(mesh != null);
        }
    }
}
