using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>Sim to Unity coordinates: one tile is one unit, and sim (x, y) is Unity (x, 0, y).</summary>
    public static class WorldSpace
    {
        public static Vector3 FromMilli(Vec2i p) { return new Vector3(p.X / (float)Geo.Tile, 0f, p.Y / (float)Geo.Tile); }

        public static Vector3 TileCenter(TilePos t) { return new Vector3(t.X + 0.5f, 0f, t.Y + 0.5f); }

        /// <summary>Centre of a w x h footprint whose lowest corner tile is origin.</summary>
        public static Vector3 FootprintCenter(TilePos origin, int w, int h) { return new Vector3(origin.X + w * 0.5f, 0f, origin.Y + h * 0.5f); }

        public static TilePos ToTile(Vector3 world) { return new TilePos(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.z)); }
    }
}
