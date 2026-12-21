using AgeOfVillages.Sim;
using UnityEngine;
using Terrain = AgeOfVillages.Sim.Terrain;
using M = AgeOfVillages.View.PlaceholderModels;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Map looks round: which trees and wild scenery a map's country grows (view only). The map view asks it for each
    /// forest tile's tree and each open tile's scatter; the desert props ask it for their big and small pieces. Every
    /// answer is written into the caller's merged kit, so nothing here adds a mesh, a material or per-frame work.
    /// How a forest tile is filled, and the desert's own scatter, are in MapFlora.Woods.cs.
    /// </summary>
    public static partial class MapFlora
    {
        /// <summary>The yaw that points a model's local +x down the wind.</summary>
        static float WindYaw { get { return TerrainTuning.Current.windHeading - 90f; } }

        /// <summary>One forest tree, in the map's species. Every one reads as a tree to fell.</summary>
        public static void Tree(MapLook look, MeshKit k, Vector3 at, float yaw, float scale, int id, float pick)
        {
            switch (look.Biome)
            {
                case MapBiome.Snow:
                    if (pick < 0.74f) M.SnowPine(k, at, yaw, scale * 1.08f, id);
                    else if (pick < 0.9f) M.BareTree(k, at, yaw, scale * 1.15f, id, Swatch.Bark, Swatch.Weathered, Swatch.Snow);
                    else M.SnowPine(k, at, yaw, scale * 0.78f, id);
                    break;
                case MapBiome.Ash:
                    if (pick < 0.62f) M.CharredTrunk(k, at, yaw, scale * 1.15f, id);
                    else if (pick < 0.86f) M.BareTree(k, at, yaw, scale * 1.2f, id, Swatch.FeltBlack, Swatch.Iron, Swatch.FeltBlack);
                    else M.BareTree(k, at, yaw, scale * 1.1f, id, Swatch.Weathered, Swatch.Iron, Swatch.Weathered);
                    break;
                case MapBiome.Prairie:
                    if (pick < 0.3f) M.Cottonwood(k, at, WindYaw + (pick - 0.35f) * 60f, scale, id, M.Gold, 0.35f);
                    else if (pick < 0.82f) M.Cottonwood(k, at, WindYaw + (pick - 0.5f) * 60f, scale, id, M.CottonGreen.Toward(new Color(0.78f, 0.7f, 0.28f), Noise.Hash(id, 6, 8201) * 0.6f), 0.35f);
                    else M.LiveOak(k, at, yaw, scale, id);
                    break;
                case MapBiome.Shore:
                    if (pick < 0.78f) M.ShorePine(k, at, WindYaw + (pick - 0.4f) * 70f, scale * 1.1f, id);
                    else M.Juniper(k, at, yaw, scale * 0.85f, id);
                    break;
                case MapBiome.River when look.Thicket: // the bayou
                    if (pick < 0.7f) M.SwampCypress(k, at, yaw, scale * 1.1f, id);
                    else if (pick < 0.88f) M.SwampCypress(k, at, yaw, scale * 0.75f, id);
                    else M.BareTree(k, at, yaw, scale * 1.15f, id, Swatch.Weathered, Swatch.Bark, Swatch.Weathered);
                    break;
                case MapBiome.Bog: // drowned trees, most of them dead
                    if (pick < 0.6f) M.DeadTree(k, at, yaw, scale * 1.35f, id);
                    else if (pick < 0.8f) M.CharredTrunk(k, at, yaw, scale * 1.2f, id);
                    else M.Cottonwood(k, at, yaw, scale * 0.8f, id, Swatch.Juniper, Swatch.Juniper);
                    break;
                case MapBiome.River:
                    if (pick < 0.14f) M.Maple(k, at, yaw, scale * 1.08f, id, M.Burning);
                    else if (pick < 0.34f) M.Cottonwood(k, at, yaw, scale * 1.05f, id, M.Gold);
                    else if (pick < 0.8f) M.Cottonwood(k, at, yaw, scale, id, M.CottonGreen.Toward(new Color(0.62f, 0.66f, 0.3f), Noise.Hash(id, 6, 8201) * 0.5f));
                    else M.Juniper(k, at, yaw, scale, id);
                    break;
                case MapBiome.Canyon:
                    if (pick < 0.5f) M.Mesquite(k, at, yaw, scale * 1.15f, id, false);
                    else if (pick < 0.76f) M.Pine(k, at, yaw, scale * 0.9f, id);
                    else M.Mesquite(k, at, yaw, scale * 1.15f, id, true);
                    break;
                case MapBiome.Salt:
                    if (pick < 0.45f) M.Mesquite(k, at, yaw, scale * 1.25f, id, true);
                    else if (pick < 0.8f) M.Mesquite(k, at, yaw, scale * 1.15f, id, false);
                    else M.BareTree(k, at, yaw, scale * 1.1f, id, Swatch.Weathered, Swatch.Paint, Swatch.Weathered);
                    break;
                case MapBiome.Trail:
                    if (pick < 0.1f) M.Cottonwood(k, at, yaw, scale, id, M.Gold);
                    else if (pick < 0.46f) M.Juniper(k, at, yaw, scale, id);
                    else if (pick < 0.64f) M.Pine(k, at, yaw, scale * 1.05f, id);
                    else if (pick < 0.8f) M.TallPine(k, at, yaw, scale, id, M.PineDull);
                    else M.BareTree(k, at, yaw, scale * 1.15f, id, Swatch.Weathered, Swatch.Bark, Swatch.Weathered);
                    break;
                case MapBiome.Mission:
                    if (pick < 0.62f) M.LiveOak(k, at, yaw, scale * 1.08f, id);
                    else if (pick < 0.82f) M.Cypress(k, at, yaw, scale, id);
                    else M.Juniper(k, at, yaw, scale * 0.95f, id);
                    break;
                default:
                    // The badlands: tall ragged pines, twisted pinyons and silver junipers, mesquite at the dry end, and
                    // once in a long while one great tree on fire with autumn.
                    if (pick < 0.025f) M.Maple(k, at, yaw, scale * 1.2f, id, M.Burning);
                    else if (pick < 0.06f) M.Cottonwood(k, at, yaw, scale, id, M.Gold);
                    else if (pick < 0.6f) M.TallPine(k, at, yaw, scale, id, M.PineDull.Toward(new Color(0.45f, 0.44f, 0.28f), Noise.Hash(id, 6, 8201) * 0.45f));
                    else if (pick < 0.76f) M.Pine(k, at, yaw, scale, id);
                    else if (pick < 0.92f) M.Juniper(k, at, yaw, scale, id);
                    else M.Mesquite(k, at, yaw, scale * 1.1f, id, pick > 0.975f);
                    break;
            }
        }

        /// <summary>
        /// The map view's light scatter on one open tile (inside the map or in the border beyond it). True when this
        /// took the tile: because the map's country has its own scatter, a landmark stands here, or low graphics
        /// thinned it away. False leaves the desert's own scatter to the caller.
        /// </summary>
        public static bool Scatter(MapLook look, MapDef map, bool inside, Terrain t, float roll, Vector3 pos, float yaw, float sc, int id, MeshKit trees, MeshKit props)
        {
            if (inside && MapLandmarks.Covers(map, pos.x, pos.z)) return true;
            bool desert = look.Biome == MapBiome.Badlands || look.Biome == MapBiome.Mesa;
            // The wash keeps the map view's own pebbles.
            if (desert && inside && t == Terrain.Dirt && map.Arroyo != null && map.Arroyo.Length >= 2 && Mathf.Abs(PlaceholderTextures.ArroyoAcross(pos.x, pos.z)) < 4.6f) return false;
            // Low graphics: half the scatter.
            if (GameSettings.Quality <= 0 && Noise.Hash(id, 3, 8201) < 0.5f) return true;
            pos.y = WorldGround.Height(pos.x, pos.z);
            int tx = Mathf.FloorToInt(pos.x), tz = Mathf.FloorToInt(pos.z);
            int ground = !inside ? 0 : t == Terrain.Dirt ? 1 : 2;
            bool wet = inside && (look.Biome == MapBiome.River || look.Biome == MapBiome.Shore || look.Biome == MapBiome.Bog) && NearWater(map, tx, tz, 2);
            float r = wet ? roll : Gather(roll, pos.x, pos.z, map.Width);
            if (desert) { DesertScatter(props, trees, ground, r, pos, yaw, sc, id); return true; }
            switch (look.Biome)
            {
                case MapBiome.Snow:
                    if (ground == 0)
                    {
                        if (r < 0.05f) M.SnowBoulder(props, pos, yaw, sc * 1.4f, id);
                        else if (r < 0.09f) M.SnowPine(trees, pos, yaw, sc * 0.85f, id);
                        else if (r < 0.115f) M.BareTree(props, pos, yaw, sc, id, Swatch.Bark, Swatch.Weathered, Swatch.Snow);
                        else if (r < 0.15f) M.Hummock(props, pos, yaw, sc * 1.4f, id, Swatch.Snow);
                        else if (r < 0.17f) M.IceShards(props, pos, yaw, sc, id);
                    }
                    else if (ground == 1)
                    {
                        if (r < 0.06f) M.SnowBoulder(props, pos, yaw, sc * 0.8f, id);
                        else if (r < 0.1f) M.Hummock(props, pos, yaw, sc, id, Swatch.Snow);
                        else if (r < 0.12f) M.IceShards(props, pos, yaw, sc * 0.7f, id);
                    }
                    else
                    {
                        if (r < 0.04f) M.Hummock(props, pos, yaw, sc * 1.1f, id, Swatch.Snow);
                        else if (r < 0.07f) M.FernPlant(props, pos, yaw, sc * 0.9f, id, M.FrostFern);
                        else if (r < 0.1f) M.SnowBoulder(props, pos, yaw, sc * 0.85f, id);
                        else if (r < 0.125f) M.TuftOf(props, pos, yaw, sc, id, Swatch.Weathered, Swatch.Snow);
                        else if (r < 0.145f) M.BareTree(props, pos, yaw, sc * 0.65f, id, Swatch.Bark, Swatch.Weathered, Swatch.Snow);
                        else if (r < 0.16f) M.IceShards(props, pos, yaw, sc * 0.8f, id);
                        else if (r < 0.172f) M.SnowPine(props, pos, yaw, sc * 0.5f, id);
                    }
                    return true;
                case MapBiome.Ash:
                    if (ground == 0)
                    {
                        if (r < 0.06f) M.BlackRock(props, pos, yaw, sc * 1.4f, id);
                        else if (r < 0.09f) M.CharredTrunk(props, pos, yaw, sc, id);
                        else if (r < 0.115f) M.CinderVent(props, pos, yaw, sc * 1.2f, id);
                        else if (r < 0.14f) M.TuftOf(props, pos, yaw, sc, id, Swatch.Weathered, Swatch.Iron);
                        else if (r < 0.16f) M.CinderCrack(props, pos, yaw, sc * 1.4f, id);
                    }
                    else if (ground == 1)
                    {
                        if (r < 0.07f) M.BlackRock(props, pos, yaw, sc, id);
                        else if (r < 0.1f) M.CinderCrack(props, pos, yaw, sc, id);
                        else if (r < 0.12f) M.Hummock(props, pos, yaw, sc, id, Swatch.Weathered);
                    }
                    else
                    {
                        if (r < 0.06f) M.BlackRock(props, pos, yaw, sc * 0.9f, id);
                        else if (r < 0.09f) M.TuftOf(props, pos, yaw, sc, id, Swatch.Weathered, Swatch.RockDark);
                        else if (r < 0.115f) M.CharredTrunk(props, pos, yaw, sc * 0.7f, id);
                        else if (r < 0.135f) M.CinderVent(props, pos, yaw, sc * 0.8f, id);
                        else if (r < 0.16f) M.CinderCrack(props, pos, yaw, sc * 1.2f, id);
                        else if (r < 0.175f) M.Hummock(props, pos, yaw, sc, id, Swatch.Weathered);
                    }
                    return true;
                case MapBiome.Prairie:
                    if (ground == 0)
                    {
                        if (r < 0.1f) M.TallGrass(props, pos, WindYaw + r * 300f, sc * 1.2f, id);
                        else if (r < 0.13f) M.Wildflowers(props, pos, yaw, sc, id);
                        else if (r < 0.15f) M.Rock(props, pos, yaw, sc, id);
                        else if (r < 0.158f) M.HayBale(props, pos, yaw, sc, id);
                    }
                    else if (ground == 1)
                    {
                        if (r < 0.06f) M.TuftOf(props, pos, yaw, sc, id, Swatch.Tuft, Swatch.Hay);
                        else if (r < 0.09f) M.Rock(props, pos, yaw, sc, id);
                    }
                    else
                    {
                        if (r < 0.13f) M.TallGrass(props, pos, WindYaw + r * 300f, sc, id);
                        else if (r < 0.17f) M.Wildflowers(props, pos, yaw, sc, id);
                        else if (r < 0.185f) M.Rock(props, pos, yaw, sc * 0.8f, id);
                        else if (r < 0.2f) M.Sagebrush(props, pos, yaw, sc, id);
                        if (Noise.Hash(id, 5, 8202) < 0.1f)
                            M.TallGrass(props, At(tx + 1f - (pos.x - tx) * 0.8f, tz + 1f - (pos.z - tz) * 0.8f), WindYaw + r * 200f, 0.9f, id + 5);
                    }
                    return true;
                case MapBiome.Shore:
                    if (wet)
                    {
                        if (r < 0.2f) M.Reeds(props, pos, yaw, sc, id);
                        else if (r < 0.28f) M.Driftwood(props, pos, yaw, sc, id);
                        else if (r < 0.34f) M.SeaRock(props, pos, yaw, sc * 0.7f, id);
                        else if (r < 0.42f) M.TuftOf(props, pos, yaw, sc, id, Swatch.Crop, Swatch.Tuft, 0.32f);
                    }
                    else if (ground == 0)
                    {
                        if (r < 0.05f) M.SeaRock(props, pos, yaw, sc * 1.3f, id);
                        else if (r < 0.09f) M.Driftwood(props, pos, yaw, sc * 1.2f, id);
                        else if (r < 0.13f) M.TuftOf(props, pos, yaw, sc, id, Swatch.Crop, Swatch.Tuft, 0.32f);
                        else if (r < 0.15f) M.Reeds(props, pos, yaw, sc, id);
                    }
                    else if (ground == 1)
                    {
                        if (r < 0.05f) M.Driftwood(props, pos, yaw, sc, id);
                        else if (r < 0.08f) M.Rock(props, pos, yaw, sc, id);
                        else if (r < 0.1f) M.TuftOf(props, pos, yaw, sc, id, Swatch.Crop, Swatch.Tuft, 0.3f);
                    }
                    else
                    {
                        if (r < 0.09f) M.TuftOf(props, pos, yaw, sc, id, Swatch.Crop, Swatch.Tuft, 0.32f);
                        else if (r < 0.12f) M.Driftwood(props, pos, yaw, sc, id);
                        else if (r < 0.14f) M.SeaRock(props, pos, yaw, sc * 0.7f, id);
                        else if (r < 0.16f) M.Reeds(props, pos, yaw, sc, id);
                        else if (r < 0.172f) M.Sagebrush(props, pos, yaw, sc, id);
                    }
                    return true;
                case MapBiome.Bog:
                    if (wet && r < 0.34f) M.Reeds(props, pos, yaw, sc * 1.1f, id);
                    else if (r < 0.03f) M.DeadLog(props, pos, yaw, sc, id);
                    else if (r < 0.1f) M.Tuft(props, pos, yaw, sc, id);
                    else if (r < 0.115f && ground != 1) M.DeadTree(trees, pos, yaw, sc * 1.1f, id);
                    else if (r < 0.13f) M.Bones(props, pos, yaw, sc * 0.8f, id);
                    return true;
                case MapBiome.River:
                    if (wet)
                    {
                        if (r < 0.3f) M.Reeds(props, pos, yaw, sc * 1.1f, id);
                        else if (r < 0.37f) M.WetStone(props, pos, yaw, sc * 1.2f, id);
                        else if (r < 0.45f) M.Cottonwood(trees, pos, yaw, sc * 0.75f, id, Swatch.Juniper, Swatch.Crop);
                    }
                    else if (ground == 0)
                    {
                        if (r < 0.05f) M.Rock(props, pos, yaw, sc * 1.3f, id);
                        else if (r < 0.09f) M.Sagebrush(props, pos, yaw, sc * 1.2f, id);
                        else if (r < 0.13f) GrassClump(props, pos, sc, id, M.Straw);
                        else if (r < 0.15f) M.Cottonwood(trees, pos, yaw, sc * 0.7f, id, Swatch.Juniper, Swatch.Crop);
                    }
                    else if (ground == 1)
                    {
                        if (r < 0.06f) M.Rock(props, pos, yaw, sc, id);
                        else if (r < 0.09f) M.BrownBrush(props, pos, yaw, sc, id);
                        else if (r < 0.11f) GrassClump(props, pos, sc, id, M.Straw);
                    }
                    else
                    {
                        if (r < 0.1f) GrassClump(props, pos, sc, id, M.Straw);
                        else if (r < 0.13f) M.Sagebrush(props, pos, yaw, sc, id);
                        else if (r < 0.15f) M.Rock(props, pos, yaw, sc * 0.9f, id);
                        else if (r < 0.165f) M.Cottonwood(props, pos, yaw, sc * 0.55f, id, Swatch.Juniper, Swatch.Crop);
                        else if (r < 0.185f) M.Wildflowers(props, pos, yaw, sc, id);
                    }
                    return true;
                case MapBiome.Canyon:
                    if (ground == 0)
                    {
                        if (r < 0.05f) M.RedBoulder(props, pos, yaw, sc * 1.5f, id);
                        else if (r < 0.075f) M.Hoodoo(props, pos, yaw, sc * 0.75f, id);
                        else if (r < 0.105f) M.Mesquite(props, pos, yaw, sc, id, true);
                        else if (r < 0.135f) M.Agave(props, pos, yaw, sc, id);
                        else if (r < 0.15f) M.Ocotillo(props, pos, yaw, sc, id);
                    }
                    else if (ground == 1)
                    {
                        if (r < 0.07f) M.RedBoulder(props, pos, yaw, sc * 0.8f, id);
                        else if (r < 0.1f) M.Rock(props, pos, yaw, sc, id);
                        else if (r < 0.12f) M.Mesquite(props, pos, yaw, sc * 0.7f, id, true);
                    }
                    else
                    {
                        if (r < 0.05f) M.RedBoulder(props, pos, yaw, sc, id);
                        else if (r < 0.075f) M.Hoodoo(props, pos, yaw, sc * 0.5f, id);
                        else if (r < 0.105f) M.Mesquite(props, pos, yaw, sc * 0.8f, id, true);
                        else if (r < 0.13f) M.Agave(props, pos, yaw, sc * 0.9f, id);
                        else if (r < 0.15f) GrassClump(props, pos, sc, id, M.Straw);
                        else if (r < 0.165f) M.Ocotillo(props, pos, yaw, sc * 0.9f, id);
                    }
                    return true;
                case MapBiome.Salt:
                    if (ground == 0)
                    {
                        if (r < 0.04f) M.Rock(props, pos, yaw, sc * 1.2f, id);
                        else if (r < 0.07f) M.Bones(props, pos, yaw, sc * 1.3f, id);
                        else if (r < 0.1f) M.Hummock(props, pos, yaw, sc * 1.3f, id, Swatch.Paint);
                        else if (r < 0.12f) M.Mesquite(props, pos, yaw, sc, id, true);
                        else if (r < 0.135f) M.Skull(props, pos, yaw, sc * 1.2f);
                    }
                    else if (ground == 1)
                    {
                        if (r < 0.05f) M.Rock(props, pos, yaw, sc, id);
                        else if (r < 0.08f) M.Bones(props, pos, yaw, sc, id);
                    }
                    else
                    {
                        if (r < 0.05f) M.Hummock(props, pos, yaw, sc, id, Swatch.Paint);
                        else if (r < 0.08f) M.Bones(props, pos, yaw, sc * 1.2f, id);
                        else if (r < 0.105f) M.TuftOf(props, pos, yaw, sc, id, Swatch.Weathered, Swatch.Paint);
                        else if (r < 0.125f) M.Mesquite(props, pos, yaw, sc * 0.8f, id, true);
                        else if (r < 0.138f) M.Skull(props, pos, yaw, sc * 1.1f);
                        else if (r < 0.155f) M.Rock(props, pos, yaw, sc, id);
                    }
                    return true;
                case MapBiome.Trail:
                    if (ground == 0)
                    {
                        if (r < 0.05f) M.Rock(props, pos, yaw, sc * 1.3f, id);
                        else if (r < 0.09f) M.Sagebrush(props, pos, yaw, sc * 1.3f, id);
                        else if (r < 0.12f) M.Tumbleweed(props, pos, yaw, sc, id);
                        else if (r < 0.14f) M.BareTree(props, pos, yaw, sc, id, Swatch.Weathered, Swatch.Bark, Swatch.Weathered);
                        else if (r < 0.155f) M.Cactus(props, pos, yaw, sc, id);
                    }
                    else if (ground == 1)
                    {
                        if (r < 0.07f) M.Rock(props, pos, yaw, sc, id);
                        else if (r < 0.1f) M.Tumbleweed(props, pos, yaw, sc, id);
                        else if (r < 0.12f) M.Sagebrush(props, pos, yaw, sc, id);
                    }
                    else
                    {
                        if (r < 0.08f) M.Sagebrush(props, pos, yaw, sc * 1.2f, id);
                        else if (r < 0.11f) M.Tumbleweed(props, pos, yaw, sc, id);
                        else if (r < 0.135f) GrassClump(props, pos, sc, id, M.Straw);
                        else if (r < 0.155f) M.Rock(props, pos, yaw, sc * 0.9f, id);
                        else if (r < 0.168f) M.BareTree(props, pos, yaw, sc * 0.7f, id, Swatch.Weathered, Swatch.Bark, Swatch.Weathered);
                        else if (r < 0.176f) M.Cactus(props, pos, yaw, sc, id);
                    }
                    return true;
                case MapBiome.Mission:
                    if (ground == 0)
                    {
                        if (r < 0.05f) M.Rock(props, pos, yaw, sc * 1.3f, id);
                        else if (r < 0.09f) M.Agave(props, pos, yaw, sc * 1.2f, id);
                        else if (r < 0.12f) M.Yucca(props, pos, yaw, sc, id);
                        else if (r < 0.14f) M.PricklyPear(props, pos, yaw, sc * 1.2f, id);
                        else if (r < 0.155f) M.LiveOak(trees, pos, yaw, sc * 0.8f, id);
                    }
                    else if (ground == 1)
                    {
                        if (r < 0.06f) M.Rock(props, pos, yaw, sc, id);
                        else if (r < 0.09f) M.Agave(props, pos, yaw, sc, id);
                        else if (r < 0.11f) M.BrownBrush(props, pos, yaw, sc, id);
                    }
                    else
                    {
                        if (r < 0.07f) GrassClump(props, pos, sc, id, M.Straw);
                        else if (r < 0.1f) M.Agave(props, pos, yaw, sc, id);
                        else if (r < 0.125f) M.Yucca(props, pos, yaw, sc * 0.9f, id);
                        else if (r < 0.145f) M.PricklyPear(props, pos, yaw, sc * 1.1f, id);
                        else if (r < 0.165f) M.Wildflowers(props, pos, yaw, sc, id);
                        else if (r < 0.178f) M.Rock(props, pos, yaw, sc * 0.9f, id);
                    }
                    return true;
            }
            return false;
        }

        static Vector3 At(float x, float z) { return new Vector3(x, WorldGround.Height(x, z), z); }

        static bool NearWater(MapDef map, int tx, int tz, int ring)
        {
            for (int y = tz - ring; y <= tz + ring; y++)
                for (int x = tx - ring; x <= tx + ring; x++)
                    if (map.InBounds(x, y) && (map.At(x, y) == Terrain.Water || map.At(x, y) == Terrain.Ford)) return true;
            return false;
        }

        /// <summary>
        /// One big prop of the desert scatter in the map's country. zone: 0 packed ground, 1 drifts, 2 salt, 3 rock,
        /// 4 scrub. roomy: there is space for a wide piece. False leaves the desert's own table to the caller.
        /// </summary>
        public static bool Big(MapLook look, MeshKit k, MeshKit small, int zone, Vector3 at, float yaw, float sc, int id, float pick, bool inside, bool roomy)
        {
            switch (look.Biome)
            {
                case MapBiome.Snow:
                    if (zone == 3)
                    {
                        if (pick < 0.5f) M.SnowBoulder(k, at, yaw, sc * (inside ? 1.5f : 2.2f), id);
                        else if (pick < 0.72f) M.IceShards(k, at, yaw, sc * 1.5f, id);
                        else M.BareTree(k, at, yaw, sc * 1.1f, id, Swatch.Bark, Swatch.Weathered, Swatch.Snow);
                    }
                    else if (pick < 0.24f) M.SnowPine(k, at, yaw, sc * (inside ? 0.7f : 1.1f), id);
                    else if (pick < 0.46f) M.BareTree(k, at, yaw, sc * 1.15f, id, Swatch.Bark, Swatch.Weathered, Swatch.Snow);
                    else if (pick < 0.68f) M.SnowBoulder(k, at, yaw, sc * 1.25f, id);
                    else if (pick < 0.86f) M.Hummock(k, at, yaw, sc * 1.7f, id, Swatch.Snow);
                    else M.IceShards(k, at, yaw, sc * 1.2f, id);
                    return true;
                case MapBiome.Ash:
                    if (zone == 3)
                    {
                        if (pick < 0.5f) M.BlackRock(k, at, yaw, sc * (inside ? 1.6f : 2.4f), id);
                        else if (pick < 0.76f) M.CinderVent(k, at, yaw, sc * 1.4f, id);
                        else M.CharredTrunk(k, at, yaw, sc * 1.1f, id);
                    }
                    else if (pick < 0.3f) M.CharredTrunk(k, at, yaw, sc * 1.15f, id);
                    else if (pick < 0.5f) M.BlackRock(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.68f) M.CinderVent(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.86f) M.CinderCrack(k, at, yaw, sc * 1.8f, id);
                    else M.BareTree(k, at, yaw, sc * 1.1f, id, Swatch.Weathered, Swatch.Iron, Swatch.Weathered);
                    return true;
                case MapBiome.Prairie:
                    if (zone == 3)
                    {
                        if (pick < 0.6f) M.RockPile(k, at, yaw, sc, id);
                        else M.Sagebrush(k, at, yaw, sc * 1.3f, id);
                    }
                    else if (pick < 0.5f) M.TallGrass(k, at, WindYaw + pick * 100f, sc * 1.5f, id);
                    else if (pick < 0.6f) M.HayBale(k, at, yaw, sc * 1.1f, id);
                    else if (pick < 0.76f) M.Sagebrush(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.92f) M.Wildflowers(k, at, yaw, sc * 1.5f, id);
                    else M.Snag(k, at, yaw, sc * 0.8f, id);
                    return true;
                case MapBiome.Shore:
                    if (zone == 3)
                    {
                        if (pick < 0.6f) M.SeaRock(k, at, yaw, sc * (inside ? 1.4f : 2.2f), id);
                        else M.Driftwood(k, at, yaw, sc * 1.4f, id);
                    }
                    else if (pick < 0.3f) M.Driftwood(k, at, yaw, sc * 1.3f, id);
                    else if (pick < 0.52f) M.TuftOf(k, at, yaw, sc * 1.5f, id, Swatch.Crop, Swatch.Tuft, 0.34f);
                    else if (pick < 0.66f) M.SeaRock(k, at, yaw, sc, id);
                    else if (pick < 0.8f) M.Reeds(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.9f) M.ShorePine(k, at, WindYaw + pick * 40f, sc * 0.7f, id);
                    else M.DeadLog(k, at, yaw, sc, id);
                    return true;
                case MapBiome.Bog:
                    if (pick < 0.4f) M.DeadTree(k, at, yaw, sc * 1.3f, id);
                    else if (pick < 0.65f) M.Reeds(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.85f) M.DeadLog(k, at, yaw, sc, id);
                    else M.Snag(k, at, yaw, sc, id);
                    return true;
                case MapBiome.River:
                    if (zone == 3) return false;
                    if (pick < 0.25f) M.Sagebrush(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.45f) M.Reeds(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.62f) M.Cottonwood(k, at, yaw, sc * 0.65f, id, Swatch.Juniper, Swatch.Crop);
                    else if (pick < 0.76f) M.BrownBrush(k, at, yaw, sc * 1.3f, id);
                    else if (pick < 0.9f) M.DeadLog(k, at, yaw, sc, id);
                    else M.Snag(k, at, yaw, sc, id);
                    return true;
                case MapBiome.Canyon:
                    if (zone == 3)
                    {
                        if (pick < 0.32f) M.RockPile(k, at, yaw, sc, id);
                        else if (pick < 0.5f && roomy) M.Boulder(k, at, yaw, sc * (inside ? 1f : 1.6f), id);
                        else if (pick < 0.74f) M.Hoodoo(k, at, yaw, sc * (inside ? 0.7f : 1.3f), id);
                        else M.RedBoulder(k, at, yaw, sc * 1.7f, id);
                    }
                    else if (pick < 0.3f) M.Mesquite(k, at, yaw, sc * 1.1f, id, true);
                    else if (pick < 0.48f) M.Agave(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.62f) M.Ocotillo(k, at, yaw, sc, id);
                    else if (pick < 0.8f) M.RedBoulder(k, at, yaw, sc * 1.4f, id);
                    else if (pick < 0.9f) M.Hoodoo(k, at, yaw, sc * 0.55f, id);
                    else M.Sagebrush(k, at, yaw, sc, id);
                    return true;
                case MapBiome.Salt:
                    if (pick < 0.22f) M.Rock(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.4f) M.Skeleton(k, at, yaw, sc * 0.8f, id);
                    else if (pick < 0.58f) M.Hummock(k, at, yaw, sc * 1.5f, id, Swatch.Paint);
                    else if (pick < 0.8f) M.Mesquite(k, at, yaw, sc * 1.1f, id, true);
                    else if (pick < 0.9f) M.Skull(small, at, yaw, sc * 1.3f);
                    else M.DeadLog(k, at, yaw, sc, id);
                    return true;
                case MapBiome.Trail:
                    if (zone == 3) return false;
                    if (pick < 0.34f) M.Sagebrush(k, at, yaw, sc * 1.3f, id);
                    else if (pick < 0.54f) M.Tumbleweed(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.7f) M.BareTree(k, at, yaw, sc * 1.1f, id, Swatch.Weathered, Swatch.Bark, Swatch.Weathered);
                    else if (pick < 0.8f) M.Snag(k, at, yaw, sc, id);
                    else if (pick < 0.9f) M.BarrelCactus(k, at, yaw, sc * 1.2f, id);
                    else M.DeadLog(k, at, yaw, sc, id);
                    return true;
                case MapBiome.Mission:
                    if (zone == 3) return false;
                    if (pick < 0.25f) M.Agave(k, at, yaw, sc * 1.3f, id);
                    else if (pick < 0.44f) M.Yucca(k, at, yaw, sc * 1.2f, id);
                    else if (pick < 0.6f) M.PricklyPear(k, at, yaw, sc * 1.3f, id);
                    else if (pick < 0.74f) M.Sagebrush(k, at, yaw, sc * 1.1f, id);
                    else if (pick < 0.84f) M.AdobeChunk(k, at, yaw, sc, id);
                    else if (pick < 0.92f) M.ClayPot(k, at, yaw, sc * 1.4f, id);
                    else M.Ocotillo(k, at, yaw, sc, id);
                    return true;
            }
            return false;
        }

        /// <summary>One small, shadowless prop of the desert scatter in the map's country; false leaves the desert's own.</summary>
        public static bool Small(MapLook look, MeshKit k, int zone, Vector3 at, float yaw, float sc, int id, float pick)
        {
            switch (look.Biome)
            {
                case MapBiome.Snow:
                    if (pick < 0.35f) M.Hummock(k, at, yaw, sc * 0.7f, id, Swatch.Snow);
                    else if (pick < 0.6f) M.TuftOf(k, at, yaw, sc, id, Swatch.Weathered, Swatch.Snow);
                    else if (pick < 0.8f) M.SnowBoulder(k, at, yaw, sc * 0.5f, id);
                    else M.IceShards(k, at, yaw, sc * 0.5f, id);
                    return true;
                case MapBiome.Ash:
                    if (pick < 0.3f) M.BlackRock(k, at, yaw, sc * 0.5f, id);
                    else if (pick < 0.55f) M.TuftOf(k, at, yaw, sc, id, Swatch.Weathered, Swatch.RockDark);
                    else if (pick < 0.8f) M.CinderCrack(k, at, yaw, sc * 0.8f, id);
                    else M.Bones(k, at, yaw, sc, id);
                    return true;
                case MapBiome.Prairie:
                    if (pick < 0.5f) M.TuftOf(k, at, yaw, sc * 1.2f, id, Swatch.Tuft, Swatch.Hay, 0.3f);
                    else if (pick < 0.8f) M.Wildflowers(k, at, yaw, sc, id);
                    else M.Rock(k, at, yaw, sc * 0.45f, id);
                    return true;
                case MapBiome.Shore:
                    if (pick < 0.4f) M.TuftOf(k, at, yaw, sc, id, Swatch.Crop, Swatch.Tuft, 0.28f);
                    else if (pick < 0.65f) M.Rock(k, at, yaw, sc * 0.5f, id);
                    else if (pick < 0.85f) M.Driftwood(k, at, yaw, sc * 0.55f, id);
                    else M.Bones(k, at, yaw, sc * 0.8f, id);
                    return true;
                case MapBiome.Bog:
                    if (pick < 0.5f) M.Tuft(k, at, yaw, sc, id);
                    else if (pick < 0.8f) M.Reeds(k, at, yaw, sc * 0.7f, id);
                    else M.Bones(k, at, yaw, sc * 0.7f, id);
                    return true;
                case MapBiome.River:
                    if (pick < 0.4f) M.Tuft(k, at, yaw, sc, id);
                    else if (pick < 0.65f) M.Reeds(k, at, yaw, sc * 0.7f, id);
                    else if (pick < 0.85f) M.WetStone(k, at, yaw, sc, id);
                    else M.Wildflowers(k, at, yaw, sc, id);
                    return true;
                case MapBiome.Canyon:
                    if (pick < 0.4f) M.RedBoulder(k, at, yaw, sc * 0.5f, id);
                    else if (pick < 0.65f) M.Tuft(k, at, yaw, sc, id);
                    else if (pick < 0.85f) M.Agave(k, at, yaw, sc * 0.6f, id);
                    else M.Bones(k, at, yaw, sc, id);
                    return true;
                case MapBiome.Salt:
                    if (pick < 0.35f) M.Bones(k, at, yaw, sc, id);
                    else if (pick < 0.5f) M.Skull(k, at, yaw, sc);
                    else if (pick < 0.8f) M.Hummock(k, at, yaw, sc * 0.6f, id, Swatch.Paint);
                    else M.Rock(k, at, yaw, sc * 0.5f, id);
                    return true;
                case MapBiome.Trail:
                    if (pick < 0.35f) M.Tuft(k, at, yaw, sc, id);
                    else if (pick < 0.6f) M.Tumbleweed(k, at, yaw, sc * 0.6f, id);
                    else if (pick < 0.85f) M.Rock(k, at, yaw, sc * 0.45f, id);
                    else M.Bones(k, at, yaw, sc, id);
                    return true;
                case MapBiome.Mission:
                    if (pick < 0.35f) M.Tuft(k, at, yaw, sc, id);
                    else if (pick < 0.6f) M.Agave(k, at, yaw, sc * 0.6f, id);
                    else if (pick < 0.85f) M.Rock(k, at, yaw, sc * 0.45f, id);
                    else M.ClayPot(k, at, yaw, sc, id);
                    return true;
            }
            return false;
        }
    }
}
