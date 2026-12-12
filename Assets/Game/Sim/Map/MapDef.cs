namespace AgeOfVillages.Sim
{
    public enum Terrain : byte { Dirt, Grass, Forest, Fertile, GoldVein }

    /// <summary>OneLane: one road between the towns with two lane towers a side and no points. ThreeLanes: the original open map.</summary>
    public enum MapLayout : byte { OneLane, ThreeLanes }

    /// <summary>A lane tower placed complete at match start: its owner, its tier (1 outer, 2 inner) and its 2x2 origin.</summary>
    public struct LaneTowerSite
    {
        public int Owner, Tier;
        public TilePos Origin;
    }

    /// <summary>Static terrain and landmark layout of a match. Tiles are row-major: index = y * Width + x.</summary>
    public sealed class MapDef
    {
        public MapLayout Layout;
        public int Width, Height;
        public Terrain[] Tiles;
        /// <summary>Origin tile of each 3x3 town hall.</summary>
        public TilePos[] TownHalls;
        public TilePos[] Points;
        /// <summary>Lane towers built at match start; never null. Order: player 0 outer, inner, then player 1 outer, inner.</summary>
        public LaneTowerSite[] LaneTowers;

        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height; }

        public Terrain At(int x, int y) { return Tiles[y * Width + x]; }
    }
}
