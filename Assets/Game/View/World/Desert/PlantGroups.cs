using AgeOfVillages.Sim;
using UnityEngine;
using Terrain = AgeOfVillages.Sim.Terrain;
using M = AgeOfVillages.View.PlaceholderModels;

namespace AgeOfVillages.View
{
    public static partial class MapFlora
    {
        /// <summary>
        /// Art round, plants: company for the rocks and the roadsides. A mesa's foot catches the rain that runs off it, so
        /// agaves, yuccas, pears and brush (ferns where it is cold or wet) crowd there; along a road's outer verge grass
        /// and low brush run in broken strips. Only on free ground: never on a lane, in a town, at a point or a camp.
        /// tall and low give the kit to write into at a place: with a shadow of its own, or without.
        /// </summary>
        public static int Groups(MapLook look, DesertZones z, int seed, System.Func<Vector2, MeshKit> tall, System.Func<Vector2, MeshKit> low)
        {
            var map = z.Map;
            var f = FloorOf(look);
            bool thin = Flora.Detail == 0;
            int count = 0;
            for (int ty = 0; ty < map.Height; ty++)
                for (int tx = 0; tx < map.Width; tx++)
                {
                    var t = map.At(tx, ty);
                    if (t != Terrain.Dirt && t != Terrain.Grass) continue;
                    int id = tx * 7919 + ty * 104729 + seed * 17;
                    // Which way the rock is, if it stands next to this tile.
                    int rx = 0, rz = 0;
                    for (int i = 0; i < 8; i++)
                    {
                        int dx = Around[i, 0], dz = Around[i, 1];
                        if (map.InBounds(tx + dx, ty + dz) && map.At(tx + dx, ty + dz) == Terrain.Mesa) { rx += dx; rz += dz; }
                    }
                    if (rx != 0 || rz != 0)
                    {
                        // A creeper down the wall that faces the camera, where it is green enough.
                        if (map.InBounds(tx, ty + 1) && map.At(tx, ty + 1) == Terrain.Mesa && H(id, 130) < Creepers(look) * (thin ? 0.5f : 1f))
                        {
                            float wall = Mathf.Min(2.2f, MapRelief.TopAt(tx + 0.5f, ty + 1.7f)) * (0.55f + 0.35f * H(id, 131));
                            var foot = new Vector2(tx + 0.5f, ty + 0.86f);
                            if (wall > 0.5f && z.Free(foot, -1f)) { M.Creeper(tall(foot), On(foot), 0f, 0.8f + 0.4f * H(id, 132), wall, 0.12f, id, f.Bush); count++; }
                        }
                        if (H(id, 100) > (thin ? 0.3f : 0.62f)) continue;
                        var to = new Vector2(rx, rz).normalized;
                        var along = new Vector2(-to.y, to.x);
                        int n = thin ? 1 : 1 + (int)(H(id, 101) * 3f);
                        for (int i = 0; i < n; i++)
                        {
                            var p = new Vector2(tx + 0.5f, ty + 0.5f) + to * (0.1f + 0.3f * H(id, 102 + i)) + along * ((H(id, 106 + i) - 0.5f) * 1.1f);
                            if (!z.Free(p, 0.05f)) continue;
                            if (i == 0) Company(look, tall(p), On(p), H(id, 110 + i) * 360f, 0.85f + 0.5f * H(id, 114 + i), id + i, H(id, 118 + i), f);
                            else GrassClump(low(p), On(p), 0.95f, id + i, f.Grass);
                            count++;
                        }
                        continue;
                    }
                    var c = new Vector2(tx + 0.5f, ty + 0.5f);
                    float road = z.RoadDistance(c);
                    if (road > 2.4f && road < 4.6f)
                    {
                        // The verge: in strips, not a hedge.
                        float strip = Noise.Value(tx * 0.23f, ty * 0.23f, seed + 8306);
                        if (strip < 0.5f || H(id, 120) > (thin ? 0.2f : 0.5f) * f.Grasses) continue;
                        var p = c + new Vector2(H(id, 121) - 0.5f, H(id, 122) - 0.5f) * 0.8f;
                        if (!z.Free(p, 0.1f)) continue;
                        if (H(id, 123) < 0.8f || f.Bushes <= 0f) GrassClump(low(p), On(p), 0.9f, id, f.Grass);
                        else BushOf(tall(p), f, On(p), 0.7f, id);
                        count++;
                    }
                }
            return count;
        }

        static float Creepers(MapLook look)
        {
            switch (look.Biome)
            {
                case MapBiome.River: return look.Thicket ? 0.6f : 0.4f;
                case MapBiome.Mission: case MapBiome.Prairie: return 0.35f;
                case MapBiome.Shore: return 0.25f;
                case MapBiome.Badlands: case MapBiome.Canyon: return 0.12f;
                default: return 0f;
            }
        }

        static readonly int[,] Around = { { 1, 0 }, { 1, 1 }, { 0, 1 }, { -1, 1 }, { -1, 0 }, { -1, -1 }, { 0, -1 }, { 1, -1 } };

        static Vector3 On(Vector2 p) { return At(p.x, p.y); }

        // The larger plant of a group at a rock's foot.
        static void Company(MapLook look, MeshKit k, Vector3 at, float yaw, float sc, int id, float pick, in Floor f)
        {
            switch (look.Biome)
            {
                case MapBiome.Snow:
                    if (pick < 0.45f) M.FernPlant(k, at, yaw, sc, id, M.FrostFern);
                    else if (pick < 0.75f) M.SnowPine(k, at, yaw, sc * 0.5f, id);
                    else GrassClump(k, at, sc, id, f.Grass);
                    return;
                case MapBiome.Ash:
                    if (pick < 0.3f) M.BrownBrush(k, at, yaw, sc, id);
                    else GrassClump(k, at, sc, id, f.Grass);
                    return;
                case MapBiome.Shore:
                case MapBiome.Prairie:
                case MapBiome.River:
                    if (pick < f.Ferns * 0.7f) M.FernPlant(k, at, yaw, sc * 1.15f, id, M.FernGreen);
                    else if (pick < 0.7f) BushOf(k, f, at, sc, id);
                    else M.Wildflowers(k, at, yaw, sc, id);
                    return;
                default:
                    if (pick < 0.28f) M.Agave(k, at, yaw, sc * 1.15f, id);
                    else if (pick < 0.48f) M.PricklyPear(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.62f) M.Yucca(k, at, yaw, sc, id);
                    else if (pick < 0.72f) M.Ocotillo(k, at, yaw, sc * 0.9f, id);
                    else if (pick < 0.92f) M.Sagebrush(k, at, yaw, sc * 1.2f, id);
                    else M.BrownBrush(k, at, yaw, sc, id);
                    return;
            }
        }
    }
}
