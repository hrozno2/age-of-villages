using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Land round, on the ground: tells <see cref="MapView"/> which trees have fallen (their chunk is drawn again over the
    /// next frames), draws every gold and food site (a rich outcrop in the middle until somebody builds there and ore
    /// boulders round it, fewer as it is used up; a food site is its ploughed ground), and lights up the trees or
    /// the site the player points at. Added to the match runner by <see cref="LandHud"/>.
    /// </summary>
    public sealed class LandView : MonoBehaviour
    {
        public const int Heaps = 10;

        MatchRunner runner;
        MapView map;
        Camera cam;
        Match shownFor;
        int landVersion, occupancy, lightKey;
        float heapAt;
        readonly Dictionary<int, int> drawn = new Dictionary<int, int>(); // tile -> 0 tree, 1 stump, 2 built over
        MeshFilter light;
        // Each site's heaps are a mesh of their own, so a site that thins out is drawn again alone.
        MeshFilter[] heaps = new MeshFilter[0];
        int[] heapKeys = new int[0];
        readonly MeshKit heapKit = new MeshKit();
        readonly RockMesh heapRock = new RockMesh();
        Material stone; // this map's own rock: the gold sites
        const int SitesPerFrame = 2;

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
                lightKey = 0; heapAt = 0f;
                foreach (var f in heaps) if (f != null) { Destroy(f.sharedMesh); Destroy(f.gameObject); }
                heaps = new MeshFilter[m.State.Map.ResourcePoints != null ? m.State.Map.ResourcePoints.Length : 0]; // a map without sites has none
                heapKeys = new int[heaps.Length];
                if (stone != null) Destroy(stone);
                stone = null;
                Show(light, null);
                if (on) Sites(m, int.MaxValue);
                // The scenery was built from this state: what is felled already is drawn so.
                if (on) foreach (int tile in m.State.Land.Cut) drawn[tile] = Look(m.State, tile);
                landVersion = m.State.Land.Version; occupancy = m.State.Occupancy.Version;
            }
            if (!on) return;
            Trees(m.State);
            if (Time.unscaledTime >= heapAt) { if (Sites(m, SitesPerFrame)) heapAt = Time.unscaledTime + 1f; }
        }

        void OnDestroy()
        {
            foreach (var f in heaps) if (f != null && f.sharedMesh != null) Destroy(f.sharedMesh);
            if (light != null && light.sharedMesh != null) Destroy(light.sharedMesh);
            if (stone != null) Destroy(stone);
        }

        /// <summary>The model a building wears: an Outpost's building may borrow another's (the data's look).</summary>
        public static string Look(GameDefs d, string id)
        {
            if (PlaceholderModels.HasOwnModel(id)) return id;
            if (d.land != null && d.land.outworks != null)
                foreach (var k in d.land.outworks.kinds) if (k.building.id == id && !string.IsNullOrEmpty(k.look)) return k.look;
            if (d.houseRules != null && d.houseRules.stream != null) // the core game's buildings
            {
                foreach (var k in d.houseRules.stream.kinds) if (k.building != null && k.building.id == id && !string.IsNullOrEmpty(k.look)) return k.look;
                var place = StreamPlaces.Of(d, id); // the Railroad Station
                if (place != null && place.building != null && place.building.id == id && !string.IsNullOrEmpty(place.look)) return place.look;
            }
            return id;
        }

        /// <summary>The model of a camp whose site is used up (<see cref="Worn"/>): a boarded pit, a field of stumps, or the
        /// homestead's ploughed field; any other building looks as ever.</summary>
        public static string Look(GameDefs d, int def, bool worn)
        {
            if (worn)
                switch (Gathering.CampResource(d, def))
                {
                    case Resource.Gold: return PlaceholderModels.MineSpentId;
                    case Resource.Wood: return PlaceholderModels.LumberSpentId;
                    case Resource.Food: return PlaceholderModels.FieldId;
                }
            return Look(d, d.buildings[def].id);
        }

        /// <summary>Whether a finished camp's site holds nothing any more. A mine beside a working Deep shaft digs on.</summary>
        public static bool Worn(MatchState s, GameDefs d, Building b)
        {
            if (!Land.On(s) || !b.Complete || Gathering.CampResource(d, b.Def) == Resource.None || Land.YieldPercent(s, d, b) >= 100) return false;
            int point = Gathering.PointOf(s, d, b);
            return Gathering.CampResource(d, b.Def) != Resource.Gold || point < 0 || Outworks.ShaftPercent(s, d, b.Owner, point) == 0;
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
            heapAt = 0f; // a building on a site: what stood there goes at once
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

        // Draws again the sites that have changed, so many at most. Returns whether every site is up to date.
        bool Sites(Match m, int most)
        {
            var s = m.State;
            var points = s.Map.ResourcePoints;
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i].Kind == Resource.Wood) continue;
                bool rocky = points[i].Kind == Resource.Stone; // a big rock with its boulders all round it; it never runs out
                int n = rocky ? Heaps : Standing(m, i);
                // Which heaps stand (a bit each), whether the middle shows, and whether it is used up; the top bit: drawn at all.
                int key = 1 << 30;
                for (int k = 0; k < n; k++) if (s.Occupancy.BuildingAt(Tile(points[i].Pos, k)) == 0) key |= 1 << k;
                bool bare = Bare(s, points[i].Pos), gold = points[i].Kind == Resource.Gold;
                if (bare) key |= 1 << 29;
                if (n == 0) key |= 1 << 28;
                // A camp on the site stands inside it: rocks close round its back and sides, open at the front.
                var camp = bare ? null : Camp(m, i);
                for (int k = 0; k < Rim && camp != null; k++)
                    if (k * Heaps < n * Rim && RimFree(s, camp, RimSpot(m.Defs, camp, k))) key |= 1 << (Heaps + k);
                if (camp != null) key |= (camp.Origin.X - points[i].Pos.X + 3) << 18 | (camp.Origin.Y - points[i].Pos.Y + 3) << 21;
                if (key == heapKeys[i]) continue;
                // Out of sight a site stays as last seen: that somebody builds there is not given away.
                if (heapKeys[i] != 0 && !FogOfWar.SeesAny(new TilePos(points[i].Pos.X - 1, points[i].Pos.Y - 1), 3, 3)) continue;
                if (most-- <= 0) return false;
                heapKeys[i] = key;
                var kit = heapKit.Clear();
                kit.Fine = PlaceholderModels.DrawsCloseUp;
                heapRock.Clear();
                if (bare)
                {
                    var mid = WorldGround.On(WorldSpace.TileCenter(points[i].Pos));
                    if (rocky) PlaceholderModels.StoneOutcrop(kit, mid, i);
                    else if (n == 0) PlaceholderModels.SpentSite(kit, mid, gold, i);
                    else if (gold) PlaceholderModels.OreOutcrop(heapRock, mid, i);
                }
                for (int k = 0; k < n && gold; k += 2) // every other one: a full ring looks laid out by hand
                {
                    if ((key & (1 << k)) == 0) continue;
                    var at = Spot(points[i].Pos, k);
                    at.y = WorldGround.Height(at.x, at.z);
                    float big = 0.65f + 0.6f * Noise.Hash(i, k, 5);
                    PlaceholderModels.OreBoulder(heapRock, at, big, i * 31 + k);
                }
                for (int k = 0; k < n && rocky; k++)
                {
                    if ((key & (1 << k)) == 0) continue;
                    var at = Spot(points[i].Pos, k);
                    at.y = WorldGround.Height(at.x, at.z);
                    PlaceholderModels.StoneBoulder(kit, at, 0.45f + 0.55f * Noise.Hash(i, k, 5), i * 31 + k);
                }
                for (int k = 0; k < Rim && (rocky || gold); k++)
                {
                    if ((key & (1 << (Heaps + k))) == 0) continue;
                    var at = RimSpot(m.Defs, camp, k);
                    at.y = WorldGround.Height(at.x, at.z);
                    // Highest at the back, and together no wider than the rock was before the camp stood in it.
                    float big = 0.75f + 0.3f * Mathf.Sin((k + 0.5f) / Rim * Mathf.PI) + 0.15f * Noise.Hash(i, k, 9);
                    if (rocky) PlaceholderModels.StoneBoulder(kit, at, big * 0.85f, i * 17 + k);
                    else PlaceholderModels.OreBoulder(heapRock, at, big, i * 17 + k);
                }
                const string name = "Veins and berries";
                var plain = ViewArt.Require().ModelMaterial;
                bool rock = heapRock.Tris.Count > 0;
                if (rock && stone == null) stone = RockLook.Material(MapLook.Of(s.Map), ViewArt.Require());
                var mesh = rock ? heapRock.ToMesh(name) : kit.VertexCount > 0 ? kit.ToMesh(name) : null;
                Show(Filter(ref heaps[i], name), mesh);
                heaps[i].GetComponent<MeshRenderer>().sharedMaterial = rock ? stone : Flora.For(mesh, plain);
            }
            return true;
        }

        static int Standing(Match m, int point) { return (LandHud.Left(m, point) * Heaps + 99) / 100; }

        const int Rim = 8;

        // The camp that works the site, or null.
        static Building Camp(Match m, int point)
        {
            foreach (var b in m.State.Buildings)
                if (b.Hp > 0 && Gathering.IsCamp(m.Defs, b.Def) && Gathering.PointOf(m.State, m.Defs, b) == point) return b;
            return null;
        }

        // The k-th of the rocks round a camp, from its right side over the back to its left.
        static Vector3 RimSpot(GameDefs d, Building camp, int k)
        {
            var def = d.buildings[camp.Def];
            float a = Mathf.Lerp(-18f, 198f, k / (Rim - 1f)) * Mathf.Deg2Rad;
            return new Vector3(camp.Origin.X + def.width * 0.5f + Mathf.Cos(a) * (def.width * 0.5f + 0.2f), 0f, camp.Origin.Y + def.height * 0.5f + Mathf.Sin(a) * (def.height * 0.5f + 0.2f));
        }

        // No other building where the rock would lie.
        static bool RimFree(MatchState s, Building camp, Vector3 at)
        {
            for (int i = 0; i < 4; i++)
            {
                var t = new TilePos(Mathf.FloorToInt(at.x + (i % 2 == 0 ? -0.5f : 0.5f)), Mathf.FloorToInt(at.z + (i < 2 ? -0.5f : 0.5f)));
                if (!s.Map.InBounds(t.X, t.Y)) return false;
                int there = s.Occupancy.BuildingAt(t);
                if (there != 0 && there != camp.Id) return false;
            }
            return true;
        }

        // Nothing stands on the middle of the site, so what is left of it shows.
        static bool Bare(MatchState s, TilePos p)
        {
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    if (s.Occupancy.BuildingAt(new TilePos(p.X + x, p.Y + y)) != 0) return false;
            return true;
        }

        // Just outside the ground camps claim, so they are seen beside them, and a little out of line, as things lie and grow.
        public static Vector3 Spot(TilePos p, int k)
        {
            float a = (k + 0.5f) / Heaps * Mathf.PI * 2f * 3f + 0.36f * (Noise.Hash(p.X, p.Y, k) - 0.5f); // round the place three steps at a time: it thins evenly
            float r = 2.85f + 0.65f * Noise.Hash(p.X, p.Y, k + Heaps);
            return new Vector3(p.X + 0.5f + Mathf.Cos(a) * r, 0f, p.Y + 0.5f + Mathf.Sin(a) * r);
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
