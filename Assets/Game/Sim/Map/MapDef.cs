namespace AgeOfVillages.Sim
{
    public enum Terrain : byte { Dirt, Grass, Forest, Fertile, GoldVein }

    /// <summary>OneLane: one road between the towns with three points on it. ThreeLanes: the original open map.</summary>
    public enum MapLayout : byte { OneLane, ThreeLanes }

    /// <summary>Static terrain and landmark layout of a match. Tiles are row-major: index = y * Width + x.</summary>
    public sealed class MapDef
    {
        public MapLayout Layout;
        public int Width, Height;
        public Terrain[] Tiles;
        /// <summary>Origin tile of each 3x3 town hall.</summary>
        public TilePos[] TownHalls;
        public TilePos[] Points;

        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height; }

        public Terrain At(int x, int y) { return Tiles[y * Width + x]; }
    }
}
