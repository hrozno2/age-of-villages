using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using Terrain = AgeOfVillages.Sim.Terrain;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Draws the static world: one ground mesh textured from the map's tiles, a desert border with hills and mesas
    /// so the world never ends in a void, forests, and scattered rocks, cacti and grass outside the build zones.
    /// Trees and props are merged into a few chunk meshes. Purely visual: nothing here affects the match.
    /// </summary>
    public sealed class MapView : MonoBehaviour
    {
        /// <summary>Tiles of flat textured desert drawn beyond each map edge.</summary>
        public const int Border = 24;
        const int GroundTextureSize = 3072;
        const int ChunkTiles = 16;
        const float HillReach = 110f;

        MatchRunner runner;
        readonly List<GameObject> built = new List<GameObject>();
        readonly List<Object> owned = new List<Object>();
        int builtSeed = int.MinValue;
        MapLayout builtLayout;

        /// <summary>Road centre lines, in tile coordinates, as pairs of points.</summary>
        public Vector2[] Roads { get; private set; }

        public Bounds MapBounds { get; private set; }

        /// <summary>The trees placed by the last scenery build, for tests.</summary>
        public int TreeCount { get; private set; }

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            if (runner == null) runner = FindAnyObjectByType<MatchRunner>();
        }

        void OnEnable() { if (runner != null) runner.MatchStarted += Rebuild; }

        void OnDisable() { if (runner != null) runner.MatchStarted -= Rebuild; }

        void Start()
        {
            if (built.Count == 0) Rebuild();
        }

        void OnDestroy() { Clear(); }

        void Rebuild()
        {
            var m = runner.Match;
            if (m == null) return;
            WorldGround.Use(m);
            if (built.Count > 0 && !treesCut && builtSeed == runner.Seed && builtLayout == MapTerrainView.LayoutOf(m.State.Map)) return;
            Clear();
            builtSeed = runner.Seed;
            builtLayout = MapTerrainView.LayoutOf(m.State.Map);
            var map = m.State.Map;
            MapBounds = new Bounds(new Vector3(map.Width * 0.5f, 0, map.Height * 0.5f), new Vector3(map.Width, 1, map.Height));
            Roads = RoadLines(map);
            RockLook.OnMap.Clear();
            var art = ViewArt.Require();
            BuildGround(m, art);
            BuildStream(map, art);
            BuildHills(map, art);
            BuildScenery(m, art);
            BuildLandmarks(m, art);
            MapTerrainView.Build(map, transform, built, owned, art); // maps round
            BlackSpireView.Build(map, transform, built, owned, art); // the final battle's spires and lanterns
            HazardTerrainView.Build(map, transform, built, owned, art); // hazards round: ice, lava, thicket crowns
        }

        void Clear()
        {
            foreach (var go in built)
            {
                if (go == null) continue;
                go.transform.SetParent(null, false); // gone at the frame's end only: until then whoever looks for "Ground" must find the new one
                go.SetActive(false);
                Destroy(go);
            }
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            foreach (var f in treeChunks) if (f != null && f.sharedMesh != null) Destroy(f.sharedMesh);
            built.Clear();
            owned.Clear();
            treeChunks.Clear(); dirtyChunks.Clear(); // land round
            cutting = -1; treesCut = false;
        }

        /// <summary>The road centre lines drawn for this map, in tile coordinates, as pairs of points.</summary>
        public static Vector2[] RoadLines(MapDef map)
        {
            // Wagon tracks: on the one-lane map the lane itself, hall to hall through the points; otherwise from each
            // town hall to each capture point. Visual only, they follow no path rules.
            var list = new List<Vector2>();
            if (map.Lanes != null && map.Lanes.Length > 0)
            {
                // A map with lanes: wagon tracks along each lane's waypoint segments. The arroyo is left as plain dirt.
                for (int l = 0; l < map.Lanes.Length; l++)
                {
                    var w = map.Lanes[l].Waypoints;
                    for (int i = 0; i + 1 < w.Length; i++)
                    {
                        list.Add(new Vector2(w[i].X + 0.5f, w[i].Y + 0.5f));
                        list.Add(new Vector2(w[i + 1].X + 0.5f, w[i + 1].Y + 0.5f));
                    }
                }
                return list.ToArray();
            }
            if (map.Layout == MapLayout.OneLane && map.TownHalls.Length == 2)
            {
                list.Add(new Vector2(map.TownHalls[0].X + 1.5f, map.TownHalls[0].Y + 1.5f));
                list.Add(new Vector2(map.TownHalls[1].X + 1.5f, map.TownHalls[1].Y + 1.5f));
                return list.ToArray();
            }
            for (int h = 0; h < map.TownHalls.Length; h++)
            {
                var hall = new Vector2(map.TownHalls[h].X + 1.5f, map.TownHalls[h].Y + 1.5f);
                for (int p = 0; p < map.Points.Length; p++)
                {
                    list.Add(hall);
                    list.Add(new Vector2(map.Points[p].X + 0.5f, map.Points[p].Y + 0.5f));
                }
            }
            return list.ToArray();
        }

        void BuildGround(Match m, ViewArt art)
        {
            var map = m.State.Map;
            var tex = PlaceholderTextures.Ground(map, Border, GroundTextureSize, Marks(m));
            var mat = new Material(art.Ground) { name = "Ground (runtime)" };
            mat.SetTexture("_BaseMap", tex);
            owned.Add(tex);
            owned.Add(mat);

            // A grid one tile to a cell, so the arroyo can be cut into it; flat everywhere else.
            float x0 = -Border, z0 = -Border;
            int n = map.Width + 2 * Border, nz = map.Height + 2 * Border;
            var verts = new List<Vector3>((n + 1) * (nz + 1));
            var uvs = new List<Vector2>((n + 1) * (nz + 1));
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= n; i++)
                {
                    float x = x0 + i, z = z0 + j;
                    verts.Add(new Vector3(x, WorldGround.Earth(x, z), z));
                    uvs.Add(new Vector2(i / (float)n, j / (float)nz));
                }
            var tris = new List<int>(n * nz * 6);
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i, b = a + n + 1;
                    tris.Add(a); tris.Add(b); tris.Add(b + 1);
                    tris.Add(a); tris.Add(b + 1); tris.Add(a + 1);
                }
            var mesh = new Mesh { name = "Ground", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            owned.Add(mesh);
            var go = MeshObject("Ground", mesh, mat, ShadowCastingMode.Off);
            go.layer = gameObject.layer;
        }

        // What the ground texture marks: the lane trails, both towns' zones, the arroyo and the camps.
        PlaceholderTextures.GroundMarks Marks(Match m)
        {
            var s = m.State;
            var map = s.Map;
            var marks = new PlaceholderTextures.GroundMarks
            {
                Trails = Roads,
                Arroyo = map.Arroyo != null && map.Arroyo.Length >= 2,
                ZoneOwner = new sbyte[map.Width * map.Height],
            };
            for (int i = 0; i < marks.ZoneOwner.Length; i++) marks.ZoneOwner[i] = -1;
            for (int p = 0; p < s.Players.Length; p++)
                for (int y = 0; y < map.Height; y++)
                    for (int x = 0; x < map.Width; x++)
                        if (Placement.InZone(s, m.Defs, p, new TilePos(x, y))) marks.ZoneOwner[y * map.Width + x] = (sbyte)p;
            if (map.Camps != null)
            {
                marks.Camps = new Vector3[map.Camps.Length];
                for (int i = 0; i < map.Camps.Length; i++)
                    marks.Camps[i] = new Vector3(map.Camps[i].Pos.X + 0.5f, map.Camps[i].Pos.Y + 0.5f, CampRadius(map.Camps[i].Kind));
            }
            return marks;
        }

        static float CampRadius(string kind)
        {
            return kind == "thunderbird" ? 3.6f : kind == "large" || kind == "lurker" || kind == "hollowback" ? 2.7f : 2.1f;
        }

        // The arroyo's trickle: a thin glinting ribbon wandering down the middle of the wash.
        void BuildStream(MapDef map, ViewArt art)
        {
            if (map.Arroyo == null || map.Arroyo.Length < 2) return;
            var water = new Material(art.Ground) { name = "Water (runtime)" };
            water.SetColor("_BaseColor", Palette.Water);
            water.SetFloat("_Smoothness", 0.9f);
            owned.Add(water);
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var across = new Vector2(1f, 1f).normalized;
            const float step = 0.5f;
            float y = -WorldGround.ArroyoDepth + 0.025f;
            // u = fx - fy runs from -111 to 111 along the wash; the centre line is fx + fy = 128.
            for (float u = -116f; u <= 116f; u += step)
            {
                float fx = (128f + u) * 0.5f, fy = (128f - u) * 0.5f;
                float along = PlaceholderTextures.ArroyoAlong(fx);
                float off = PlaceholderTextures.ArroyoMeander(u) / Mathf.Sqrt(2f);
                float half = (0.16f + Noise.Value(u * 0.15f, 1f, 4801) * 0.2f) * along;
                var c = new Vector2(fx, fy) + across * off;
                var l = c - across * half; var r = c + across * half;
                verts.Add(new Vector3(l.x, y, l.y)); verts.Add(new Vector3(r.x, y, r.y));
                normals.Add(Vector3.up); normals.Add(Vector3.up);
                uvs.Add(new Vector2(0, u)); uvs.Add(new Vector2(1, u));
                int k = verts.Count - 4;
                if (k >= 0) { tris.Add(k); tris.Add(k + 2); tris.Add(k + 3); tris.Add(k); tris.Add(k + 3); tris.Add(k + 1); }
            }
            var mesh = new Mesh { name = "Stream" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            owned.Add(mesh);
            MeshObject("Stream", mesh, water, ShadowCastingMode.Off);
        }

        // Camp markers (a ring of stones, a skull post; the Thunderbird's nest of standing rocks round a dead tree),
        // trail posts along the lanes, and red boulders on the arroyo's banks. One merged mesh.
        void BuildLandmarks(Match m, ViewArt art)
        {
            var map = m.State.Map;
            var k = new MeshKit { Rocks = RockLook.OnMap };
            if (map.Camps != null)
                for (int i = 0; i < map.Camps.Length; i++)
                {
                    var c = map.Camps[i];
                    var at = new Vector3(c.Pos.X + 0.5f, 0, c.Pos.Y + 0.5f);
                    float r = CampRadius(c.Kind);
                    bool boss = c.Kind == "thunderbird";
                    int stones = boss ? 9 : 7;
                    for (int j = 0; j < stones; j++)
                    {
                        float a = (j + Noise.Hash(i, j, 4901) * 0.4f) * Mathf.PI * 2f / stones;
                        var p = at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (r + 0.15f);
                        p.y = WorldGround.Height(p.x, p.z);
                        if (boss) PlaceholderModels.RedBoulder(k, p, a * 57f, 1.1f + Noise.Hash(i, j, 4902) * 0.6f, i * 31 + j);
                        else PlaceholderModels.Rock(k, p, a * 57f, 0.8f + Noise.Hash(i, j, 4902) * 0.4f, i * 31 + j);
                    }
                    var post = at + new Vector3(r * 0.7f, 0, -r * 0.7f);
                    post.y = WorldGround.Height(post.x, post.z);
                    if (boss) PlaceholderModels.DeadTree(k, post, 30f, 1.4f, i);
                    else PlaceholderModels.SkullPost(k, post, 200f + i * 40f, c.Kind == "large" ? 1.25f : 1f);
                }

            if (map.Lanes != null)
                for (int l = 0; l < map.Lanes.Length; l++)
                {
                    var w = map.Lanes[l].Waypoints;
                    float carry = 6f;
                    int side = 1;
                    for (int i = 0; i + 1 < w.Length; i++)
                    {
                        var a = new Vector2(w[i].X + 0.5f, w[i].Y + 0.5f);
                        var b = new Vector2(w[i + 1].X + 0.5f, w[i + 1].Y + 0.5f);
                        float len = (b - a).magnitude;
                        if (len < 1e-3f) continue;
                        var dir = (b - a) / len;
                        var normal = new Vector2(-dir.y, dir.x);
                        for (float t = carry; t < len; t += 11f)
                        {
                            var p = a + dir * t + normal * (2.7f * side);
                            side = -side;
                            if (!FreeForPost(m, p)) continue;
                            var at = new Vector3(p.x, 0, p.y);
                            at.y = WorldGround.Height(at.x, at.z);
                            PlaceholderModels.TrailPost(k, at, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + 90f, l * 100 + i);
                        }
                        carry = Mathf.Repeat(carry - len, 11f);
                    }
                }

            if (map.Arroyo != null && map.Arroyo.Length >= 2)
                for (float u = -110f; u <= 110f; u += 2.3f)
                    for (int bankSide = -1; bankSide <= 1; bankSide += 2)
                    {
                        float roll = Noise.Hash(Mathf.RoundToInt(u * 10f), bankSide, 4903);
                        if (roll > 0.42f) continue;
                        float fx = (128f + u) * 0.5f, fy = (128f - u) * 0.5f;
                        var across = new Vector2(1f, 1f).normalized * (bankSide * (2.5f + roll * 1.6f));
                        var p = new Vector2(fx, fy) + across;
                        if (NearRoad(p, 2.2f) || !map.InBounds((int)p.x, (int)p.y)) continue;
                        var at = new Vector3(p.x, 0, p.y);
                        at.y = WorldGround.Height(at.x, at.z);
                        PlaceholderModels.RedBoulder(k, at, roll * 900f, 0.7f + roll, Mathf.RoundToInt(u * 7f) + bankSide);
                    }

            if (k.VertexCount == 0) return;
            var mesh = k.ToMesh("Landmarks");
            owned.Add(mesh);
            MeshObject("Landmarks", mesh, art.ModelMaterial, ShadowCastingMode.On);
        }

        bool FreeForPost(Match m, Vector2 p)
        {
            var map = m.State.Map;
            int tx = Mathf.FloorToInt(p.x), ty = Mathf.FloorToInt(p.y);
            if (!map.InBounds(tx, ty) || map.At(tx, ty) == Terrain.Forest) return false;
            if (NearRoad(p, 2.0f)) return false;
            float town = TownGrowth.MaxRadius(m.State, m.Defs) + 1.5f; // no post where a town may build
            for (int i = 0; i < map.TownHalls.Length; i++)
                if ((p - new Vector2(map.TownHalls[i].X + 1.5f, map.TownHalls[i].Y + 1.5f)).sqrMagnitude < town * town) return false;
            for (int i = 0; i < map.LaneTowers.Length; i++)
                if ((p - new Vector2(map.LaneTowers[i].Origin.X + 1f, map.LaneTowers[i].Origin.Y + 1f)).sqrMagnitude < 9f) return false;
            return Mathf.Abs(PlaceholderTextures.ArroyoAcross(p.x, p.y)) > 5f || map.Arroyo == null || map.Arroyo.Length < 2;
        }

        void BuildHills(MapDef map, ViewArt art)
        {
            // A grid around the flat border that rises into rolling desert hills; inside the border it sits just
            // under the ground mesh, so the seam is hidden.
            const float cell = 3f;
            float inner = Border, reach = Border + HillReach;
            float x0 = -reach, z0 = -reach, size = map.Width + 2f * reach;
            int n = Mathf.CeilToInt(size / cell);
            var verts = new List<Vector3>((n + 1) * (n + 1));
            var uvs = new List<Vector2>((n + 1) * (n + 1));
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float x = x0 + i * cell, z = z0 + j * cell;
                    float dx = Mathf.Max(0f, Mathf.Max(-inner - x, x - (map.Width + inner)));
                    float dz = Mathf.Max(0f, Mathf.Max(-inner - z, z - (map.Height + inner)));
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 2f) / 40f));
                    float inside = Mathf.Max(0f, Mathf.Min(Mathf.Min(x + inner, map.Width + inner - x), Mathf.Min(z + inner, map.Height + inner - z)));
                    float y = d <= 0f ? (inside > cell * 1.5f ? -1.5f : -0.08f) : rise * (3f + Noise.Value(x * 0.05f, z * 0.05f, 4242) * 9f + Noise.Value(x * 0.15f, z * 0.15f, 4343) * 2.5f);
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(x / 8f, z / 8f));
                }
            var tris = new List<int>(n * n * 6);
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i, b = a + n + 1;
                    tris.Add(a); tris.Add(b); tris.Add(b + 1);
                    tris.Add(a); tris.Add(b + 1); tris.Add(a + 1);
                }
            var mesh = new Mesh { name = "Hills", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            owned.Add(mesh);
            MeshObject("Hills", mesh, art.Hills, ShadowCastingMode.Off);

            RockLook.FarStands.Clear();
            for (int i = 0; i < 18; i++)
            {
                float a = i * (360f / 18f) + Noise.Hash(i, 1, 77) * 14f;
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                // Measured square-wise from the map's edge, so corners get no closer than the sides.
                float beyond = 18f + Noise.Hash(i, 2, 77) * 30f;
                float dist = (map.Width * 0.5f + beyond) / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z));
                var c = new Vector3(map.Width * 0.5f, 0, map.Height * 0.5f) + dir * dist;
                float y = 0f;
                // Sink the base into the hill under it.
                float dx = Mathf.Max(0f, Mathf.Max(-inner - c.x, c.x - (map.Width + inner)));
                float dz = Mathf.Max(0f, Mathf.Max(-inner - c.z, c.z - (map.Height + inner)));
                if (dx + dz > 0f) y = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Mathf.Sqrt(dx * dx + dz * dz) - 2f) / 40f)) * 2f;
                // Rock round: the buttes themselves are the rock scape's (RockScape.FarStands).
                RockLook.FarStands.Add(new Vector4(c.x, c.z, 4f + Noise.Hash(i, 4, 77) * 5f, y + 6f + Noise.Hash(i, 5, 77) * 8f));
            }
        }

        readonly System.Collections.Generic.HashSet<long> wallLine = new System.Collections.Generic.HashSet<long>();
        // Map looks round: the look of the map being built (its trees and scatter).
        MapLook look = MapLook.Default;

        void BuildScenery(Match m, ViewArt art)
        {
            var s = m.State;
            var d = m.Defs;
            var map = s.Map;
            look = MapLook.Of(map);
            int seed = runner.Seed;
            float zoneR = TownGrowth.MaxRadius(s, d) + 1.5f; // land round: kept clear out to the town's last edge
            float pointR = d.rules.capturePointRadius + 1.5f;
            var halls = new Vector2[map.TownHalls.Length];
            for (int i = 0; i < halls.Length; i++) halls[i] = new Vector2(map.TownHalls[i].X + 1.5f, map.TownHalls[i].Y + 1.5f);

            // Wall-edge round: the Town Walls' preset lines are kept clear of trees, so the edge of each town shows
            // before its wall is bought and the wall stands on open ground after.
            wallLine.Clear();
            if (FortSystem.Active(s, d))
                for (int p = 0; p < map.TownHalls.Length; p++)
                    foreach (var kv in BotWalls.TownWallOutline(s, d, p)) wallLine.Add(((long)kv.Key.X << 32) | (uint)kv.Key.Y);
            TreeCount = 0;
            // Cinematic round: above Low the trees are noted chunk by chunk and drawn from shared detailed meshes.
            var forest = Forest.On(gameObject, art.ModelMaterial, "Detailed trees");
            int chunksX = Mathf.CeilToInt((map.Width + 2f * Border) / ChunkTiles);
            var trees = new MeshKit();
            var props = new MeshKit { StonesAt = RockScape.Stony, Rocks = RockLook.OnMap }; // rock round: loose stones lie in drifts, never alone
            for (int cz = 0; cz < chunksX; cz++)
                for (int cx = 0; cx < chunksX; cx++)
                {
                    trees.Clear();
                    props.Clear();
                    treeChunks.Add(null);
                    trees.Grove = props.Grove = forest != null ? new Grove() : null;
                    int tx0 = -Border + cx * ChunkTiles, tz0 = -Border + cz * ChunkTiles;
                    for (int tz = tz0; tz < tz0 + ChunkTiles; tz++)
                        for (int tx = tx0; tx < tx0 + ChunkTiles; tx++)
                            DecorateTile(s, tx, tz, seed, halls, zoneR, pointR, trees, props);
                    if (forest != null) forest.Set(cz * 1024 + cx, trees.Grove);
                    if (trees.VertexCount > 0)
                    {
                        var mesh = trees.ToMesh("Trees " + cx + "," + cz);
                        treeChunks[treeChunks.Count - 1] = MeshObject(mesh.name, mesh, art.ModelMaterial, ShadowCastingMode.On).GetComponent<MeshFilter>();
                    }
                    if (props.VertexCount > 0)
                    {
                        var mesh = props.ToMesh("Props " + cx + "," + cz);
                        owned.Add(mesh);
                        MeshObject(mesh.name, mesh, art.ModelMaterial, ShadowCastingMode.On);
                    }
                }
            // Kept for the trees that fall later: already as big as a chunk needs, so the first one costs no half megabyte.
            trees.Grove = props.Grove = null; props.StonesAt = null; props.Rocks = null;
            cutKit = trees; sideKit = props;
        }

        // ---------------- Land round: trees that fall ----------------

        // One entry per chunk in build order (null: no trees), and the chunks with a tile to redraw.
        readonly List<MeshFilter> treeChunks = new List<MeshFilter>();
        readonly List<int> dirtyChunks = new List<int>();
        const int RowsPerFrame = 2;
        int cutting = -1, cuttingRow;
        bool treesCut;
        MeshKit cutKit, sideKit;
        Vector2[] cutHalls;

        /// <summary>A tree fell on this tile, or a building covers its stump: its chunk's trees are drawn again over the next frames.</summary>
        public void TreeChanged(int tx, int tz)
        {
            var map = runner != null && runner.Match != null ? runner.Match.State.Map : null;
            if (map == null || treeChunks.Count == 0) return;
            int chunksX = Mathf.CeilToInt((map.Width + 2f * Border) / ChunkTiles);
            int chunk = ((int)(tz + Border) / ChunkTiles) * chunksX + (int)(tx + Border) / ChunkTiles;
            if (chunk < 0 || chunk >= treeChunks.Count) return;
            treesCut = true;
            if (!dirtyChunks.Contains(chunk)) dirtyChunks.Add(chunk);
        }

        /// <summary>A building stands here now: the woods beside it are drawn again, so no young tree grows through it.</summary>
        public void BuiltOn(TilePos origin, int width, int height)
        {
            var map = runner != null && runner.Match != null ? runner.Match.State.Map : null;
            if (map == null) return;
            for (int y = origin.Y - 1; y <= origin.Y + height; y++)
                for (int x = origin.X - 1; x <= origin.X + width; x++)
                    if (map.InBounds(x, y) && map.At(x, y) == Terrain.Forest) TreeChanged(x, y);
        }

        /// <summary>Chunks still to be drawn again (for tests).</summary>
        public int TreesToRedraw { get { return dirtyChunks.Count + (cutting >= 0 ? 1 : 0); } }

        // Two rows of one chunk a frame, then its mesh: a falling tree never costs a whole chunk in one frame.
        void Update()
        {
            if (cutting < 0 && dirtyChunks.Count == 0) return;
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var s = m.State;
            var map = s.Map;
            if (cutting < 0)
            {
                cutting = dirtyChunks[0];
                dirtyChunks.RemoveAt(0);
                cuttingRow = 0;
                cutKit.Clear();
                cutHalls = new Vector2[map.TownHalls.Length];
                for (int i = 0; i < cutHalls.Length; i++) cutHalls[i] = new Vector2(map.TownHalls[i].X + 1.5f, map.TownHalls[i].Y + 1.5f);
            }
            int chunksX = Mathf.CeilToInt((map.Width + 2f * Border) / ChunkTiles);
            int tx0 = -Border + cutting % chunksX * ChunkTiles, tz0 = -Border + cutting / chunksX * ChunkTiles;
            float zoneR = TownGrowth.MaxRadius(s, m.Defs) + 1.5f, pointR = m.Defs.rules.capturePointRadius + 1.5f;
            for (int end = Mathf.Min(ChunkTiles, cuttingRow + RowsPerFrame); cuttingRow < end; cuttingRow++)
            {
                sideKit.Clear();
                for (int tx = tx0; tx < tx0 + ChunkTiles; tx++) DecorateTile(s, tx, tz0 + cuttingRow, runner.Seed, cutHalls, zoneR, pointR, cutKit, sideKit);
            }
            if (cuttingRow < ChunkTiles) return;
            var filter = treeChunks[cutting];
            if (filter != null)
            {
                var old = filter.sharedMesh;
                filter.sharedMesh = cutKit.ToMesh(old != null ? old.name : "Trees");
                if (old != null) Destroy(old);
            }
            cutting = -1;
        }

        void DecorateTile(MatchState s, int tx, int tz, int seed, Vector2[] halls, float zoneR, float pointR, MeshKit trees, MeshKit props)
        {
            var map = s.Map;
            float r0 = Noise.Hash(tx, tz, seed * 7 + 1), r1 = Noise.Hash(tx, tz, seed * 7 + 2);
            float r2 = Noise.Hash(tx, tz, seed * 7 + 3), r3 = Noise.Hash(tx, tz, seed * 7 + 4);
            int id = tx * 7919 + tz * 104729 + seed;
            bool inside = map.InBounds(tx, tz);
            var t = inside ? map.At(tx, tz) : Terrain.Dirt;

            if (inside && Land.Stump(s, tx, tz))
            {
                // Land round: a felled tile keeps its stump until something is built on it.
                treesCut = true;
                if (wallLine.Contains(((long)tx << 32) | (uint)tz) || s.Occupancy.BuildingAt(new TilePos(tx, tz)) != 0) return;
                var foot = new Vector3(tx + 0.3f + r1 * 0.4f, 0f, tz + 0.3f + r2 * 0.4f);
                trees.Cylinder(foot, 0.13f + r3 * 0.05f, 0.11f + r3 * 0.04f, 0.12f + r0 * 0.1f, 6, Swatch.Bark, Swatch.Plank);
                return;
            }
            if (inside && t == Terrain.Forest && wallLine.Contains(((long)tx << 32) | (uint)tz)) return;
            if (inside && t == Terrain.Forest)
            {
                // Art round: the wood's own picture of this tile, and what spills from it onto open ground.
                TreeCount += MapFlora.Wood(look, s, tx, tz, seed, id, OpenRound(s, tx, tz, pointR), trees);
                return;
            }
            if (inside && t != Terrain.Grass && t != Terrain.Dirt) return;

            var c = new Vector2(tx + 0.5f, tz + 0.5f);
            for (int i = 0; i < halls.Length; i++) if ((c - halls[i]).sqrMagnitude < zoneR * zoneR) return;
            for (int i = 0; i < map.Points.Length; i++)
            {
                var p = new Vector2(map.Points[i].X + 0.5f, map.Points[i].Y + 0.5f);
                if ((c - p).sqrMagnitude < pointR * pointR) return;
            }
            for (int i = 0; i < map.LaneTowers.Length; i++)
            {
                // A 2x2 tower's centre is one tile in from its origin.
                var p = new Vector2(map.LaneTowers[i].Origin.X + 1f, map.LaneTowers[i].Origin.Y + 1f);
                if ((c - p).sqrMagnitude < pointR * pointR) return;
            }
            if (NearRoad(c, 1.1f)) return;

            var pos = new Vector3(tx + 0.2f + r1 * 0.6f, 0, tz + 0.2f + r2 * 0.6f);
            float yawP = r3 * 360f;
            float sc = 0.8f + Noise.Hash(tx, tz, seed + 20) * 0.5f;
            // Open desert beyond the edge is sparser in grass and richer in rock and cactus.
            float roll = r0;
            if (MapFlora.Scatter(look, map, inside, t, roll, pos, yawP, sc, id, trees, props)) return; // map looks round: the map's own country
            if (!inside)
            {
                if (roll < 0.05f) PlaceholderModels.Rock(props, pos, yawP, sc * 1.3f, id);
                else if (roll < 0.085f) PlaceholderModels.Cactus(props, pos, yawP, sc, id);
                else if (roll < 0.12f) PlaceholderModels.DryBush(props, pos, yawP, sc, id);
                else if (roll < 0.15f) PlaceholderModels.Tuft(props, pos, yawP, sc, id);
                else if (roll < 0.16f) PlaceholderModels.Juniper(trees, pos, yawP, sc * 0.8f, id);
                return;
            }
            if (t == Terrain.Dirt && map.Arroyo != null && map.Arroyo.Length >= 2 && Mathf.Abs(PlaceholderTextures.ArroyoAcross(pos.x, pos.z)) < 4.6f)
            {
                // The wash: only pebbles and the odd rock, sitting on its sunken bed.
                pos.y = WorldGround.Earth(pos.x, pos.z);
                if (roll < 0.07f) PlaceholderModels.Rock(props, pos, yawP, sc * 0.7f, id);
                return;
            }
            if (t == Terrain.Dirt)
            {
                if (roll < 0.08f) PlaceholderModels.Rock(props, pos, yawP, sc, id);
                else if (roll < 0.12f) PlaceholderModels.Cactus(props, pos, yawP, sc, id);
                else if (roll < 0.15f) PlaceholderModels.DryBush(props, pos, yawP, sc, id);
                return;
            }
            if (roll < 0.11f) PlaceholderModels.Tuft(props, pos, yawP, sc, id);
            else if (roll < 0.135f) PlaceholderModels.Rock(props, pos, yawP, sc * 0.9f, id);
            else if (roll < 0.16f) PlaceholderModels.Cactus(props, pos, yawP, sc, id);
            else if (roll < 0.18f) PlaceholderModels.DryBush(props, pos, yawP, sc, id);
            if (Noise.Hash(tx, tz, seed + 30) < 0.12f)
                PlaceholderModels.Tuft(props, new Vector3(tx + 1f - r2 * 0.7f, 0, tz + 1f - r1 * 0.7f), r1 * 360f, 0.8f, id + 5);
        }

        // Which of the eight tiles round a forest tile are free ground its undergrowth may creep onto: not a road, a
        // town's wall line, a building or a capture point. Bit 0 is the one at +x, then turning towards +z.
        int OpenRound(MatchState s, int tx, int tz, float pointR)
        {
            var map = s.Map;
            int open = 0;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                int x = tx + Mathf.RoundToInt(Mathf.Cos(a)), z = tz + Mathf.RoundToInt(Mathf.Sin(a));
                if (!map.InBounds(x, z) || (map.At(x, z) != Terrain.Grass && map.At(x, z) != Terrain.Dirt)) continue;
                if (wallLine.Contains(((long)x << 32) | (uint)z) || s.Occupancy.BuildingAt(new TilePos(x, z)) != 0) continue;
                var c = new Vector2(x + 0.5f, z + 0.5f);
                bool free = !NearRoad(c, 1.1f);
                for (int p = 0; free && p < map.Points.Length; p++)
                    free = (c - new Vector2(map.Points[p].X + 0.5f, map.Points[p].Y + 0.5f)).sqrMagnitude >= pointR * pointR;
                if (free) open |= 1 << i;
            }
            return open;
        }

        bool NearRoad(Vector2 p, float within)
        {
            var roads = Roads;
            for (int i = 0; i + 1 < roads.Length; i += 2)
            {
                var a = roads[i]; var ab = roads[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                if ((a + ab * t - p).sqrMagnitude < within * within) return true;
            }
            return false;
        }

        GameObject MeshObject(string name, Mesh mesh, Material mat, ShadowCastingMode shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Flora.For(mesh, mat);
            r.shadowCastingMode = shadows;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.isStatic = false;
            built.Add(go);
            return go;
        }
    }
}
