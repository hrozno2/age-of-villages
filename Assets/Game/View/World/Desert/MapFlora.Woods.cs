using AgeOfVillages.Sim;
using UnityEngine;
using Terrain = AgeOfVillages.Sim.Terrain;
using M = AgeOfVillages.View.PlaceholderModels;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Art round, plants: how a map's forest tiles become a wood. The tiles are the rules' and stay where they are; what
    /// is drawn on each is worked out from the map alone, so a tile always draws the same and can be drawn again on its
    /// own. The trees stand anywhere in their tile, tallest in the depth of the wood and lower towards its edge, one kind
    /// gathered here and another there; young trees, bushes, stumps, fallen trunks, grass and leaf litter spill a little
    /// over the edge onto open ground, so no wood ends in a straight line.
    /// </summary>
    public static partial class MapFlora
    {
        /// <summary>What grows under a map's trees and over the edge of its woods.</summary>
        struct Floor
        {
            public M.Leafage Litter, Grass, Bush, Fern;
            public Leaf BushLeaf;
            /// <summary>How much of each, 0 to 1.</summary>
            public float Litters, Grasses, Bushes, Ferns;
        }

        static Floor FloorOf(MapLook look)
        {
            var f = new Floor { Litter = M.DryLitter, Grass = M.Straw, Bush = M.SageGrey, Fern = M.FernGreen, BushLeaf = Leaf.Sage, Litters = 0.36f, Grasses = 0.8f, Bushes = 0.5f };
            switch (look.Biome)
            {
                case MapBiome.Snow:
                    f.Litter = M.SpruceLitter; f.Grass = M.FrostGrass; f.Fern = M.FrostFern; f.Bush = M.SpruceGreen; f.BushLeaf = Leaf.Needles; f.Litters = 0.25f; f.Grasses = 0.4f; f.Bushes = 0.15f; f.Ferns = 0.45f;
                    break;
                case MapBiome.Ash: f.Litter = M.CinderLitter; f.Grass = M.AshGrass; f.Bushes = 0f; f.Grasses = 0.5f; break;
                case MapBiome.Prairie: f.Litter = M.GoldLitter; f.Bush = M.CottonGreen; f.BushLeaf = Leaf.Broad; f.Grasses = 1f; break;
                case MapBiome.Shore: f.Grass = M.SeaGrass; f.Bush = M.SeaPine; f.BushLeaf = Leaf.Fine; f.Litters = 0.3f; f.Grasses = 1f; break;
                case MapBiome.River:
                    if (look.Thicket) { f.Litter = M.SwampLitter; f.Grass = M.SwampGrass; f.Bush = M.SwampLeaf; f.BushLeaf = Leaf.Broad; f.Litters = 0.3f; f.Grasses = 0.8f; f.Bushes = 0.5f; f.Ferns = 0.7f; }
                    else { f.Litter = M.GoldLitter; f.Grass = M.GreenGrass; f.Bush = M.CottonGreen; f.BushLeaf = Leaf.Broad; f.Ferns = 0.15f; }
                    break;
                case MapBiome.Salt: f.Grasses = 0.4f; f.Litters = 0.2f; break;
                case MapBiome.Mission: f.Bush = M.OakLeaf; f.BushLeaf = Leaf.Oak; break;
            }
            return f;
        }

        // A felled tile still counts: the trees round it keep their place and size.
        static bool Wooded(MatchState s, int x, int z) { return !s.Map.InBounds(x, z) || s.Map.At(x, z) == Terrain.Forest || Land.Stump(s, x, z); }

        /// <summary>Two to a tile at most, one kind of tree gathered here and another there: 0 to 1, for <see cref="Tree"/>.</summary>
        static float Kind(int tx, int tz, int i, int seed)
        {
            float grove = Noise.Value(tx * 0.19f + 7.3f, tz * 0.19f + 2.1f, seed + 8301);
            grove = Mathf.Clamp01((grove - 0.2f) / 0.6f);
            return Mathf.Clamp(Mathf.Lerp(grove, Noise.Hash(tx, tz + i, seed + 11), 0.38f), 0f, 0.999f);
        }

        /// <summary>
        /// Everything that stands on one forest tile, and what spills from it. open: the eight tiles round it that are
        /// free ground (bit 0 the one at +x, then turning towards +z). Returns how many trees.
        /// </summary>
        public static int Wood(MapLook look, MatchState s, int tx, int tz, int seed, int id, int open, MeshKit k)
        {
            int crowd = 0, deep = 0;
            for (int dz = -2; dz <= 2; dz++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (dx == 0 && dz == 0 || !Wooded(s, tx + dx, tz + dz)) continue;
                    if (dx * dx <= 1 && dz * dz <= 1) crowd++; else deep++;
                }
            bool lone = crowd <= 2, edge = crowd < 8;
            float r0 = H(id, 1), r1 = H(id, 2), r2 = H(id, 3);
            // From the edge inwards: low, then full grown; a slow swell over it, so the roof of the wood rolls.
            float swell = 0.84f + 0.36f * Noise.Value(tx * 0.31f, tz * 0.31f, seed + 8302);
            float grown = lone ? 1.02f : !edge ? (deep >= 14 ? 1.12f : 1.02f) : 0.66f + 0.045f * crowd;
            // Along an edge the line is broken: bays where only young trees stand, and headlands of full grown ones.
            if (edge && !lone)
            {
                float bay = Noise.Value(tx * 0.43f + 3.7f, tz * 0.43f + 8.9f, seed + 8305);
                grown *= bay < 0.42f ? 0.42f + 0.36f * H(id, 21) : bay > 0.6f ? 1.24f : 0.95f;
            }
            // No rows: the whole tile to stand in, inside the wood a slow drift that bends the lines, and one tree in four young.
            float drift = edge ? 0f : 0.9f;
            var at = new Vector3(tx + 0.5f + (r1 - 0.5f) * 0.98f + (Noise.Value(tx * 0.37f + 5.1f, tz * 0.37f, seed + 8307) - 0.5f) * drift, 0f,
                tz + 0.5f + (r2 - 0.5f) * 0.98f + (Noise.Value(tx * 0.37f, tz * 0.37f + 9.3f, seed + 8308) - 0.5f) * drift);
            if (!edge && H(id, 22) < 0.26f) grown *= 0.5f + 0.25f * H(id, 23);
            float kind = Kind(tx, tz, 0, seed);
            Tree(look, k, at, H(id, 4) * 360f, grown * swell * (0.86f + 0.28f * H(id, 5)), id, kind);
            int count = 1;
            if (r0 < 0.4f)
            {
                // A younger one in the far corner of the tile.
                var by = new Vector3(tx + (r1 > 0.5f ? 0.2f : 0.8f) + (H(id, 6) - 0.5f) * 0.24f, 0f, tz + (r2 > 0.5f ? 0.2f : 0.8f) + (H(id, 7) - 0.5f) * 0.24f);
                Tree(look, k, by, H(id, 8) * 360f, grown * (0.48f + 0.3f * H(id, 9)), id + 1, Kind(tx, tz, 1, seed));
                count = 2;
            }

            bool low = Flora.Detail == 0;
            var f = FloorOf(look);
            if (H(id, 10) < f.Litters * (low ? 0.4f : 1f)) M.LeafLitter(k, at + new Vector3(0f, H(id, 11) * 0.006f, 0f), H(id, 12) * 360f, 1.2f + 0.7f * H(id, 13), f.Litter, 0.25f + 0.4f * H(id, 14));
            if (low && !edge) return count;
            float under = H(id, 15);
            var spot = new Vector3(tx + 0.15f + 0.7f * H(id, 16), 0f, tz + 0.1f + 0.5f * H(id, 17));
            if (under < f.Ferns * 0.5f) M.FernPlant(k, spot, H(id, 18) * 360f, 0.8f + 0.4f * H(id, 19), id, f.Fern);
            else if (under < f.Ferns * 0.5f + f.Grasses * 0.3f) M.GrassTuft(k, spot, 0f, 0.9f + 0.5f * H(id, 19), id, f.Grass);
            if (open != 0) Spill(look, k, f, tx, tz, id, open, low);
            return count;
        }

        // Over the edge: on each open side a drift of grass that thins outwards, and here and there a bush, a young tree,
        // a stump or a fallen trunk, all within the first tile out.
        static void Spill(MapLook look, MeshKit k, in Floor f, int tx, int tz, int id, int open, bool low)
        {
            for (int side = 0; side < 8; side++)
            {
                if ((open & (1 << side)) == 0) continue;
                bool corner = (side & 1) == 1;
                float a = side * Mathf.PI * 0.25f;
                int dx = Mathf.RoundToInt(Mathf.Cos(a)), dz = Mathf.RoundToInt(Mathf.Sin(a));
                int s = id + side * 977;
                if (!corner)
                {
                    int tufts = low ? 1 : 3;
                    for (int i = 0; i < tufts; i++)
                    {
                        if (H(s, 20 + i) > f.Grasses) continue;
                        float outward = 0.45f + 0.85f * H(s, 24 + i) * H(s, 28 + i) + 0.08f * i, along = H(s, 32 + i) - 0.5f;
                        M.GrassTuft(k, At(tx + 0.5f + dx * outward - dz * along, tz + 0.5f + dz * outward + dx * along), 0f, 0.75f + 0.6f * H(s, 36 + i), s + i, f.Grass, H(s, 40 + i) > 0.8f);
                    }
                    float what = H(s, 44), slide = (H(s, 45) - 0.5f) * 0.8f;
                    float step = 0.66f + 0.34f * H(s, 49);
                    var p = At(tx + 0.5f + dx * step - dz * slide, tz + 0.5f + dz * step + dx * slide);
                    if (what < 0.16f) Tree(look, k, p, H(s, 46) * 360f, 0.34f + 0.36f * H(s, 47) * H(s, 48), s, Kind(tx, tz, 1, id));
                    else if (what < 0.16f + 0.36f * f.Bushes) BushOf(k, f, p, 0.75f + 0.45f * H(s, 47), s);
                    else if (what < 0.4f + 0.2f * f.Ferns && f.Ferns > 0.3f) M.FernPlant(k, p, H(s, 46) * 360f, 0.9f, s, f.Fern);
                    else if (what > 0.95f) M.Stump(k, p, H(s, 46) * 360f, 1f, s);
                    else if (what > 0.925f) M.FallenTrunk(k, p, (dx != 0 ? 90f : 0f) + (H(s, 46) - 0.5f) * 50f, 0.8f, s);
                }
                if (H(s, 50) < f.Litters * 0.7f)
                {
                    float reach = corner ? 0.5f : 0.62f;
                    M.LeafLitter(k, At(tx + 0.5f + dx * reach, tz + 0.5f + dz * reach) + Vector3.up * (H(s, 51) * 0.006f), H(s, 52) * 360f, 0.8f + 0.4f * H(s, 53), f.Litter, 0.4f + 0.4f * H(s, 54));
                }
            }
        }

        static void BushOf(MeshKit k, in Floor f, Vector3 at, float scale, int id)
        {
            if (f.BushLeaf == Leaf.Sage) { if (H(id, 60) < 0.7f) M.Sagebrush(k, at, H(id, 61) * 360f, scale, id); else M.BrownBrush(k, at, H(id, 61) * 360f, scale, id); }
            else M.Bush(k, at, H(id, 61) * 360f, scale * 0.9f, id, f.Bush, f.BushLeaf);
        }

        static float H(int id, int i) { return Noise.Hash(id, i, 8303); }

        /// <summary>
        /// What grows wild comes in company: this bends a tile's roll so that plants and stones gather in some places and
        /// leave others bare, about as many as before in all.
        /// </summary>
        static float Gather(float roll, float x, float z, int seed)
        {
            float thick = Noise.Value(x * 0.21f, z * 0.21f, seed + 8304);
            thick = Mathf.Clamp01((thick - 0.36f) / 0.34f);
            return roll / Mathf.Lerp(0.22f, 2.1f, thick * thick * (3f - 2f * thick));
        }

        /// <summary>A few tufts of grass together, one of them tall.</summary>
        static void GrassClump(MeshKit k, Vector3 at, float scale, int id, in M.Leafage grass)
        {
            int n = Flora.Detail == 0 ? 1 : 2 + (int)(H(id, 70) * 2.9f);
            for (int i = 0; i < n; i++)
            {
                float a = H(id, 71 + i) * 6.28f, d = i == 0 ? 0f : 0.16f + 0.2f * H(id, 75 + i);
                M.GrassTuft(k, at + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), 0f, scale * (0.8f + 0.4f * H(id, 79 + i)), id + i, grass, H(id, 83 + i) > 0.62f);
            }
        }

        // The desert's own country (Badlands, Crown Mesa): sage and straw on the open ground, agaves, yuccas and
        // flowering pears between the rocks.
        static void DesertScatter(MeshKit props, MeshKit trees, int ground, float r, Vector3 pos, float yaw, float sc, int id)
        {
            if (ground == 0)
            {
                if (r < 0.05f) M.Rock(props, pos, yaw, sc * 1.3f, id);
                else if (r < 0.075f) M.Cactus(props, pos, yaw, sc, id);
                else if (r < 0.115f) M.Sagebrush(props, pos, yaw, sc * 1.2f, id);
                else if (r < 0.145f) GrassClump(props, pos, sc, id, M.Straw);
                else if (r < 0.165f) M.Juniper(trees, pos, yaw, sc * 0.8f, id);
                else if (r < 0.19f) M.Agave(props, pos, yaw, sc * 1.1f, id);
                else if (r < 0.205f) M.BrownBrush(props, pos, yaw, sc * 1.1f, id);
            }
            else if (ground == 1)
            {
                if (r < 0.06f) M.Rock(props, pos, yaw, sc, id);
                else if (r < 0.08f) M.Cactus(props, pos, yaw, sc, id);
                else if (r < 0.11f) M.Agave(props, pos, yaw, sc, id);
                else if (r < 0.13f) M.PricklyPear(props, pos, yaw, sc * 1.2f, id);
                else if (r < 0.15f) M.BrownBrush(props, pos, yaw, sc, id);
            }
            else
            {
                if (r < 0.09f) GrassClump(props, pos, sc * 1.1f, id, M.Straw);
                else if (r < 0.12f) M.Sagebrush(props, pos, yaw, sc * 1.1f, id);
                else if (r < 0.14f) M.Rock(props, pos, yaw, sc * 0.9f, id);
                else if (r < 0.155f) M.Cactus(props, pos, yaw, sc, id);
                else if (r < 0.17f) M.PricklyPear(props, pos, yaw, sc * 1.2f, id);
                else if (r < 0.185f) M.Yucca(props, pos, yaw, sc * 0.95f, id);
                else if (r < 0.2f) M.BrownBrush(props, pos, yaw, sc, id);
                else if (r < 0.215f) M.FlowerPatch(props, pos, yaw, sc * 1.1f, id, H(id, 90) > 0.5f ? M.Gold : M.Magenta, M.Straw);
            }
        }
    }
}
