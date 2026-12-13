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
            if (built.Count > 0 && builtSeed == runner.Seed && builtLayout == m.State.Map.Layout) return;
            Clear();
            builtSeed = runner.Seed;
            builtLayout = m.State.Map.Layout;
            var map = m.State.Map;
            MapBounds = new Bounds(new Vector3(map.Width * 0.5f, 0, map.Height * 0.5f), new Vector3(map.Width, 1, map.Height));
            Roads = RoadLines(map);
            var art = ViewArt.Require();
            BuildGround(map, art);
            BuildHills(map, art);
            BuildScenery(m, art);
        }

        void Clear()
        {
            for (int i = 0; i < built.Count; i++) if (built[i] != null) Destroy(built[i]);
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            built.Clear();
            owned.Clear();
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

        void BuildGround(MapDef map, ViewArt art)
        {
            var tex = PlaceholderTextures.Ground(map, Border, GroundTextureSize, Roads);
            var mat = new Material(art.Ground) { name = "Ground (runtime)" };
            mat.SetTexture("_BaseMap", tex);
            owned.Add(tex);
            owned.Add(mat);

            float x0 = -Border, z0 = -Border, x1 = map.Width + Border, z1 = map.Height + Border;
            var mesh = new Mesh { name = "Ground" };
            mesh.SetVertices(new List<Vector3> { new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, 0, z0) });
            mesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            owned.Add(mesh);
            var go = MeshObject("Ground", mesh, mat, ShadowCastingMode.Off);
            go.layer = gameObject.layer;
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
                    float y = d <= 0f ? -0.08f : rise * (3f + Noise.Value(x * 0.05f, z * 0.05f, 4242) * 9f + Noise.Value(x * 0.15f, z * 0.15f, 4343) * 2.5f);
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

            var k = new MeshKit();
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
                PlaceholderModels.Mesa(k, c + Vector3.up * y, Noise.Hash(i, 3, 77) * 360f, 5f + Noise.Hash(i, 4, 77) * 7f, 6f + Noise.Hash(i, 5, 77) * 9f, i);
            }
            var mesas = k.ToMesh("Mesas");
            owned.Add(mesas);
            MeshObject("Mesas", mesas, art.ModelMaterial, ShadowCastingMode.On);
        }

        void BuildScenery(Match m, ViewArt art)
        {
            var s = m.State;
            var d = m.Defs;
            var map = s.Map;
            int seed = runner.Seed;
            float zoneR = d.rules.buildZoneRadius + 1.5f;
            float pointR = d.rules.capturePointRadius + 1.5f;
            var halls = new Vector2[map.TownHalls.Length];
            for (int i = 0; i < halls.Length; i++) halls[i] = new Vector2(map.TownHalls[i].X + 1.5f, map.TownHalls[i].Y + 1.5f);

            TreeCount = 0;
            int chunksX = Mathf.CeilToInt((map.Width + 2f * Border) / ChunkTiles);
            var trees = new MeshKit();
            var props = new MeshKit();
            for (int cz = 0; cz < chunksX; cz++)
                for (int cx = 0; cx < chunksX; cx++)
                {
                    trees.Clear();
                    props.Clear();
                    int tx0 = -Border + cx * ChunkTiles, tz0 = -Border + cz * ChunkTiles;
                    for (int tz = tz0; tz < tz0 + ChunkTiles; tz++)
                        for (int tx = tx0; tx < tx0 + ChunkTiles; tx++)
                            DecorateTile(map, tx, tz, seed, halls, zoneR, pointR, trees, props);
                    if (trees.VertexCount > 0)
                    {
                        var mesh = trees.ToMesh("Trees " + cx + "," + cz);
                        owned.Add(mesh);
                        MeshObject(mesh.name, mesh, art.ModelMaterial, ShadowCastingMode.On);
                    }
                    if (props.VertexCount > 0)
                    {
                        var mesh = props.ToMesh("Props " + cx + "," + cz);
                        owned.Add(mesh);
                        MeshObject(mesh.name, mesh, art.ModelMaterial, ShadowCastingMode.On);
                    }
                }
        }

        void DecorateTile(MapDef map, int tx, int tz, int seed, Vector2[] halls, float zoneR, float pointR, MeshKit trees, MeshKit props)
        {
            float r0 = Noise.Hash(tx, tz, seed * 7 + 1), r1 = Noise.Hash(tx, tz, seed * 7 + 2);
            float r2 = Noise.Hash(tx, tz, seed * 7 + 3), r3 = Noise.Hash(tx, tz, seed * 7 + 4);
            int id = tx * 7919 + tz * 104729 + seed;
            bool inside = map.InBounds(tx, tz);
            var t = inside ? map.At(tx, tz) : Terrain.Dirt;

            if (inside && t == Terrain.Forest)
            {
                // One or two trees per forest tile, jittered, spun and sized so no two stand alike.
                int count = r0 < 0.45f ? 2 : 1;
                for (int i = 0; i < count; i++)
                {
                    float jx = count == 1 ? 0.5f + (r1 - 0.5f) * 0.5f : (i == 0 ? 0.3f : 0.7f) + (r1 - 0.5f) * 0.2f;
                    float jz = count == 1 ? 0.5f + (r2 - 0.5f) * 0.5f : (i == 0 ? 0.32f + r2 * 0.1f : 0.68f - r3 * 0.1f);
                    var at = new Vector3(tx + jx, 0, tz + jz);
                    TreeCount++;
                    float scale = (count == 1 ? 1.05f : 0.85f) * (0.82f + Noise.Hash(tx, tz + i, seed + 9) * 0.4f);
                    float yaw = Noise.Hash(tx + i, tz, seed + 10) * 360f;
                    if (Noise.Hash(tx, tz + i, seed + 11) < 0.72f) PlaceholderModels.Pine(trees, at, yaw, scale, id + i);
                    else PlaceholderModels.Juniper(trees, at, yaw, scale * 0.95f, id + i);
                }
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
            if (!inside)
            {
                if (roll < 0.05f) PlaceholderModels.Rock(props, pos, yawP, sc * 1.3f, id);
                else if (roll < 0.085f) PlaceholderModels.Cactus(props, pos, yawP, sc, id);
                else if (roll < 0.12f) PlaceholderModels.DryBush(props, pos, yawP, sc, id);
                else if (roll < 0.15f) PlaceholderModels.Tuft(props, pos, yawP, sc, id);
                else if (roll < 0.16f) PlaceholderModels.Juniper(trees, pos, yawP, sc * 0.8f, id);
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
            r.sharedMaterial = mat;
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
