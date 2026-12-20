using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The desert's seeded prop scatter (view only). Every tile of the drawn ground rolls once against its zone's
    /// table (scrub grows cactus and brush, red rock piles boulders, dunes are bare but for bones and yucca, salt flats
    /// almost empty); a coarser grid rolls set pieces (a broken wagon, a fence run, a drovers' camp, a skeleton, First
    /// Landing wreckage). Nothing lands where <see cref="DesertZones.Free"/> says no, so lanes, towns, points, towers,
    /// camps and gathering spots stay clear. Outputs chunked meshes: big props cast shadows, small ones do not.
    /// </summary>
    public sealed class DesertProps
    {
        const int Chunk = 32;
        const int SetCell = 13;

        /// <summary>Where the camps' fires burn (smoke and embers rise here).</summary>
        public readonly List<Vector3> Fires = new List<Vector3>();
        /// <summary>The meshes made, for the caller to draw and destroy: (mesh, casts shadows).</summary>
        public readonly List<KeyValuePair<Mesh, bool>> Meshes = new List<KeyValuePair<Mesh, bool>>();
        /// <summary>How many props and set pieces were placed (tests).</summary>
        public int PropCount, SetPieceCount;

        /// <summary>Where each scattered prop and set piece stands (map xz), for the keep-clear test.</summary>
        public readonly List<Vector2> Placed = new List<Vector2>();

        readonly DesertZones z;
        readonly TerrainLevelTuning t;
        readonly int seed;
        readonly Dictionary<int, MeshKit> bigKits = new Dictionary<int, MeshKit>();
        readonly Dictionary<int, MeshKit> smallKits = new Dictionary<int, MeshKit>();
        readonly List<Vector3> taken = new List<Vector3>();

        public DesertProps(DesertZones zones, TerrainLevelTuning tuning, int seed)
        {
            z = zones;
            t = tuning;
            this.seed = seed;
        }

        public void Build()
        {
            if (t.setPieces) SetPieces();
            Scatter();
            Horizon();
            Flush("Desert props", bigKits, true);
            Flush("Desert small props", smallKits, false);
        }

        MeshKit Kit(Vector2 p, bool big)
        {
            int cx = Mathf.FloorToInt((p.x - z.MinX) / Chunk), cz = Mathf.FloorToInt((p.y - z.MinX) / Chunk);
            int key = cz * 64 + cx;
            var kits = big ? bigKits : smallKits;
            if (!kits.TryGetValue(key, out var k)) { k = new MeshKit(); kits[key] = k; }
            return k;
        }

        void Flush(string name, Dictionary<int, MeshKit> kits, bool shadows)
        {
            var keys = new List<int>(kits.Keys);
            keys.Sort();
            foreach (var key in keys)
            {
                var k = kits[key];
                if (k.VertexCount == 0) continue;
                Meshes.Add(new KeyValuePair<Mesh, bool>(k.ToMesh(name + " " + key), shadows));
            }
        }

        static Vector3 On(Vector2 p) { return new Vector3(p.x, WorldGround.Height(p.x, p.y), p.y); }

        bool Clear(Vector2 p, float r)
        {
            for (int i = 0; i < taken.Count; i++)
                if ((new Vector2(taken[i].x, taken[i].y) - p).sqrMagnitude < (r + taken[i].z) * (r + taken[i].z)) return false;
            return true;
        }

        // ---- Per-tile scatter ----

        void Scatter()
        {
            int x0 = -z.Border, x1 = z.Map.Width + z.Border;
            for (int ty = x0; ty < x1; ty++)
                for (int tx = x0; tx < x1; tx++)
                {
                    float r0 = Noise.Hash(tx, ty, seed * 13 + 6301);
                    var c = new Vector2(tx + 0.5f, ty + 0.5f);
                    var terrain = z.TerrainAt(c, out bool inside);
                    if (inside && terrain != Sim.Terrain.Dirt && terrain != Sim.Terrain.Grass) continue;
                    var mix = z.Mix(c, terrain, inside);
                    float rest = Mathf.Clamp01(1f - mix.x - mix.y - mix.z - mix.w);
                    // How busy this ground is: rock and scrub the most, salt and dunes the least.
                    float busy = rest * 0.6f + mix.x * 0.35f + mix.y * 0.22f + mix.z * 1.25f + mix.w * 1f;
                    float chance = (inside ? 0.06f : 0.07f) * busy * t.propDensity * z.PropDensity;
                    float smallChance = (inside ? 0.045f : 0.035f) * t.propDensity * z.PropDensity;
                    var p = new Vector2(tx + 0.15f + Noise.Hash(tx, ty, seed + 6302) * 0.7f, ty + 0.15f + Noise.Hash(tx, ty, seed + 6303) * 0.7f);
                    float yaw = Noise.Hash(tx, ty, seed + 6304) * 360f;
                    float sc = 0.8f + Noise.Hash(tx, ty, seed + 6305) * 0.5f;
                    int id = tx * 7919 + ty * 104729 + seed * 31;
                    // The zone this tile mostly is.
                    int zone = 0; float best = rest * 0.9f;
                    if (mix.x > best) { zone = 1; best = mix.x; }
                    if (mix.y > best) { zone = 2; best = mix.y; }
                    if (mix.z > best) { zone = 3; best = mix.z; }
                    if (mix.w > best) { zone = 4; }
                    if (r0 < chance && z.Free(p, 0.4f))
                    {
                        Big(zone, p, yaw, sc, id, Noise.Hash(tx, ty, seed + 6306), inside);
                        PropCount++;
                        Placed.Add(p);
                    }
                    else if (t.smallProps && r0 > 1f - smallChance && z.Free(p, 0.2f))
                    {
                        Small(zone, p, yaw, sc, id, Noise.Hash(tx, ty, seed + 6307));
                        PropCount++;
                        Placed.Add(p);
                    }
                }
        }

        void Big(int zone, Vector2 p, float yaw, float sc, int id, float pick, bool inside)
        {
            var k = Kit(p, true);
            var at = On(p);
            switch (zone)
            {
                case 4: // scrub
                    if (pick < 0.28f) PlaceholderModels.Sagebrush(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.42f) PlaceholderModels.BarrelCactus(k, at, yaw, sc * 1.3f, id);
                    else if (pick < 0.56f) PlaceholderModels.PricklyPear(k, at, yaw, sc * 1.3f, id);
                    else if (pick < 0.66f) PlaceholderModels.Ocotillo(k, at, yaw, sc, id);
                    else if (pick < 0.78f) PlaceholderModels.Yucca(k, at, yaw, sc * 1.1f, id);
                    else if (pick < 0.88f) PlaceholderModels.Agave(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.94f) PlaceholderModels.Snag(k, at, yaw, sc, id);
                    else PlaceholderModels.DeadLog(k, at, yaw, sc, id);
                    break;
                case 3: // red rock
                    if (pick < 0.38f) PlaceholderModels.RockPile(k, at, yaw, sc, id);
                    else if (pick < 0.6f && z.Free(p, 1.2f)) PlaceholderModels.Boulder(k, at, yaw, sc * (inside ? 1f : 1.6f), id);
                    else if (pick < 0.63f && !inside && z.Free(p, 2f)) PlaceholderModels.Hoodoo(k, at, yaw, sc * (0.9f + pick), id);
                    else if (pick < 0.84f) PlaceholderModels.BarrelCactus(k, at, yaw, sc * 1.2f, id);
                    else PlaceholderModels.Agave(k, at, yaw, sc, id);
                    break;
                case 2: // salt flat
                    if (pick < 0.5f) PlaceholderModels.Rock(k, at, yaw, sc, id);
                    else PlaceholderModels.Skull(Kit(p, false), at, yaw, sc * 1.1f);
                    break;
                case 1: // dunes
                    if (pick < 0.3f) PlaceholderModels.Yucca(k, at, yaw, sc, id);
                    else if (pick < 0.55f) PlaceholderModels.Ocotillo(k, at, yaw, sc * 0.9f, id);
                    else if (pick < 0.75f) PlaceholderModels.DeadLog(k, at, yaw, sc, id);
                    else PlaceholderModels.Sagebrush(k, at, yaw, sc, id);
                    break;
                default: // packed sand
                    if (pick < 0.3f) PlaceholderModels.Sagebrush(k, at, yaw, sc, id);
                    else if (pick < 0.5f) PlaceholderModels.BarrelCactus(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.68f) PlaceholderModels.RockPile(k, at, yaw, sc * 0.8f, id);
                    else if (pick < 0.84f) PlaceholderModels.Ocotillo(k, at, yaw, sc, id);
                    else PlaceholderModels.Snag(k, at, yaw, sc * 0.9f, id);
                    break;
            }
        }

        void Small(int zone, Vector2 p, float yaw, float sc, int id, float pick)
        {
            var k = Kit(p, false);
            var at = On(p);
            if (zone == 2) { if (pick < 0.5f) PlaceholderModels.Bones(k, at, yaw, sc, id); else PlaceholderModels.Rock(k, at, yaw, sc * 0.5f, id); return; }
            if (zone == 3) { PlaceholderModels.Rock(k, at, yaw, sc * 0.6f, id); return; }
            if (pick < 0.08f) PlaceholderModels.Bones(k, at, yaw, sc, id);
            else if (pick < 0.13f) PlaceholderModels.Skull(k, at, yaw, sc);
            else if (pick < 0.45f) PlaceholderModels.Tuft(k, at, yaw, sc, id);
            else if (pick < 0.7f) PlaceholderModels.Agave(k, at, yaw, sc * 0.6f, id);
            else PlaceholderModels.Rock(k, at, yaw, sc * 0.45f, id);
        }

        // ---- Set pieces ----

        void SetPieces()
        {
            int x0 = -z.Border, x1 = z.Map.Width + z.Border;
            int wrecks = 0;
            for (int cy = x0; cy < x1; cy += SetCell)
                for (int cx = x0; cx < x1; cx += SetCell)
                {
                    int gx = (cx - x0) / SetCell, gy = (cy - x0) / SetCell;
                    float roll = Noise.Hash(gx, gy, seed * 17 + 6401);
                    var p = new Vector2(cx + 2f + Noise.Hash(gx, gy, seed + 6402) * (SetCell - 4f), cy + 2f + Noise.Hash(gx, gy, seed + 6403) * (SetCell - 4f));
                    var terrain = z.TerrainAt(p, out bool inside);
                    float chance = inside ? 0.32f : 0.6f;
                    if (roll > chance) continue;
                    // Big pieces keep well off every lane and out of the tree lines.
                    if (!z.Free(p, inside ? 3.5f : 1.5f) || !z.OpenAround(p, 2)) continue;
                    if (inside && z.RoadDistance(p) < 7f) continue;
                    if (!Clear(p, 3f)) continue;
                    float pick = Noise.Hash(gx, gy, seed + 6404);
                    float yaw = Noise.Hash(gx, gy, seed + 6405) * 360f;
                    int id = gx * 977 + gy * 7919 + seed;
                    var k = Kit(p, true);
                    var at = On(p);
                    // The First Landing's wreck lies out in the open desert beyond the map, at least once.
                    bool wreckHere = !inside && (pick < 0.22f || (wrecks == 0 && gy == 0 && gx > 4));
                    if (wreckHere)
                    {
                        Wreck(k, p, yaw, id);
                        wrecks++;
                    }
                    else if (pick < 0.4f)
                    {
                        PlaceholderModels.BrokenWagon(k, at, yaw, id);
                        var bones = p + Rot(new Vector2(1.6f, 0.9f), yaw);
                        if (z.Free(bones, 0.2f)) PlaceholderModels.Skeleton(k, On(bones), yaw + 40f, 0.9f, id);
                    }
                    else if (pick < 0.62f) Fence(p, yaw, id);
                    else if (pick < 0.82f)
                    {
                        PlaceholderModels.Campfire(k, at, yaw, id);
                        Fires.Add(at);
                    }
                    else
                    {
                        PlaceholderModels.Skeleton(k, at, yaw, 1.2f, id);
                        if (Noise.Hash(gx, gy, seed + 6406) > 0.5f) PlaceholderModels.Snag(k, On(p + Rot(new Vector2(-1.2f, 0.6f), yaw)), yaw, 1.2f, id);
                    }
                    taken.Add(new Vector3(p.x, p.y, 2.5f));
                    SetPieceCount++;
                    Placed.Add(p);
                }
        }

        void Wreck(MeshKit k, Vector2 p, float yaw, int id)
        {
            PlaceholderModels.WreckRibs(k, On(p), yaw, 1.3f, id);
            for (int i = 0; i < 4; i++)
            {
                var q = p + Rot(new Vector2(2.5f + Noise.Hash(id, i, 6407) * 2.5f, (Noise.Hash(id, i, 6408) - 0.5f) * 6f), yaw + i * 90f);
                if (z.Free(q, 0.5f)) PlaceholderModels.HullPlate(k, On(q), yaw + i * 77f, 0.7f + Noise.Hash(id, i, 6409) * 0.6f, id + i);
            }
            var mast = p + Rot(new Vector2(-3.5f, 2.5f), yaw);
            if (z.Free(mast, 1f)) PlaceholderModels.ToppledAntenna(k, On(mast), yaw + 120f, 4.5f, id);
        }

        void Fence(Vector2 p, float yaw, int id)
        {
            var dir = Rot(Vector2.up, yaw);
            var a = p;
            int runs = 2 + (int)(Noise.Hash(id, 1, 6410) * 3f);
            for (int i = 0; i < runs; i++)
            {
                float len = 2.5f + Noise.Hash(id, i, 6411) * 3f;
                var b = a + dir * len;
                if (!z.Free(b, 0.6f) || !z.Free((a + b) * 0.5f, 0.6f)) break;
                PlaceholderModels.FenceRun(Kit(a, true), On(a), On(b), id + i);
                a = b;
                dir = Rot(dir, (Noise.Hash(id, i, 6412) - 0.5f) * 50f);
            }
        }

        static Vector2 Rot(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        // ---- The edge of the world ----

        // Buttes and hoodoos just outside the map, tall only on the far (north) side so nothing stands between the
        // camera and the play; low red outcrops elsewhere.
        void Horizon()
        {
            var map = z.Map;
            float w = map.Width, h = map.Height;
            int n = 26;
            for (int i = 0; i < n; i++)
            {
                float u = (i + Noise.Hash(i, 1, seed + 6501) * 0.8f) / n;
                int side = i % 4; // 0 north, 1 east, 2 south, 3 west
                float beyond = 9f + Noise.Hash(i, 2, seed + 6501) * 12f;
                Vector2 p;
                if (side == 0) p = new Vector2(u * w, h + beyond);
                else if (side == 1) p = new Vector2(w + beyond, u * h);
                else if (side == 2) p = new Vector2(u * w, -beyond);
                else p = new Vector2(-beyond, u * h);
                if (!Clear(p, 4f)) continue;
                var k = Kit(p, true);
                float yaw = Noise.Hash(i, 3, seed + 6501) * 360f;
                int id = seed + i * 53;
                if (side == 0)
                {
                    if (Noise.Hash(i, 4, seed + 6501) < 0.8f) PlaceholderModels.Butte(k, On(p), yaw, 2.2f + Noise.Hash(i, 5, seed + 6501) * 2f, 6f + Noise.Hash(i, 6, seed + 6501) * 6f, id);
                    else for (int j = 0; j < 3; j++) PlaceholderModels.Hoodoo(k, On(p + Rot(new Vector2(j * 1.3f, j % 2), yaw)), yaw + j * 40f, 1.3f + j * 0.2f, id + j);
                }
                else if (side == 2)
                {
                    // South: low, the camera looks over them.
                    PlaceholderModels.RockPile(k, On(p), yaw, 2.2f, id);
                    PlaceholderModels.Boulder(k, On(p + new Vector2(1.8f, 0.7f)), yaw, 1.6f, id + 1);
                }
                else
                {
                    if (Noise.Hash(i, 4, seed + 6501) < 0.5f) PlaceholderModels.Butte(k, On(p), yaw, 1.8f + Noise.Hash(i, 5, seed + 6501), 3f + Noise.Hash(i, 6, seed + 6501) * 3f, id);
                    else PlaceholderModels.Boulder(k, On(p), yaw, 2.2f, id);
                }
                taken.Add(new Vector3(p.x, p.y, 4f));
            }
        }

        /// <summary>A ring of far mountains in the haze beyond the hills, one mesh with no shadows.</summary>
        public static Mesh Mountains(MapDef map, int border, int seed)
        {
            var k = new MeshKit();
            var centre = new Vector3(map.Width * 0.5f, 0, map.Height * 0.5f);
            int n = 22;
            for (int i = 0; i < n; i++)
            {
                float a = (i + Noise.Hash(i, 1, seed + 6601) * 0.6f) * Mathf.PI * 2f / n;
                var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                float edge = (map.Width * 0.5f) / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z));
                float dist = edge + border + 80f + Noise.Hash(i, 2, seed + 6601) * 55f;
                var at = centre + dir * dist + Vector3.up * 4f;
                // Each range runs along the ring, so together they wall the world in.
                float yaw = a * Mathf.Rad2Deg + (Noise.Hash(i, 4, seed + 6601) - 0.5f) * 30f;
                PlaceholderModels.MountainRange(k, at, yaw, 70f + Noise.Hash(i, 3, seed + 6601) * 50f, 34f + Noise.Hash(i, 6, seed + 6601) * 22f,
                    16f + Noise.Hash(i, 5, seed + 6601) * 26f, seed + i);
            }
            return k.ToMesh("Far mountains");
        }
    }
}
