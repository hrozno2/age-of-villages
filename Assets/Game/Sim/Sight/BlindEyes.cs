using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// One side's eyes (<see cref="Sight.EyeAt"/>) sorted into squares of the map, so that asking about a few hundred
    /// units and buildings costs a few eyes each. The answers are <see cref="Sight.CanSee(MatchState, int, TilePos)"/>'s,
    /// about the middle of the tile, as the fog's picture asks. Scratch, reused for each side at every look.
    /// </summary>
    internal sealed class BlindEyes
    {
        const int Square = 8 * Geo.Tile;

        readonly Sight sight;
        readonly int wide, high, width, height;
        readonly int[] head;
        int[] eyeOf = new int[4096], next = new int[4096];
        Sight.Eye[] eyes = new Sight.Eye[256];
        int links, count;

        /// <summary>For the look round: enemy soldiers in sight per lane, and the list of known buildings being made.</summary>
        public readonly int[] Count;
        public readonly List<Building> Next = new List<Building>();

        public BlindEyes(MatchState s, GameDefs d)
        {
            sight = new Sight(d.sight, d);
            width = s.Map.Width; height = s.Map.Height;
            wide = (width * Geo.Tile + Square - 1) / Square; high = (height * Geo.Tile + Square - 1) / Square;
            head = new int[wide * high];
            Count = new int[Math.Max(1, s.Map.Lanes.Length)];
        }

        public bool Fits(MatchState s, GameDefs d) { return sight.Fits(d) && s.Map.Width == width && s.Map.Height == height; }

        public void Open(MatchState s, int player)
        {
            for (int i = 0; i < head.Length; i++) head[i] = -1;
            links = count = 0;
            int percent = sight.Percent(s);
            for (int i = 0, n = sight.Places(s); i < n; i++)
            {
                if (!sight.EyeAt(s, player, i, percent, out var e)) continue;
                if (count == eyes.Length) Array.Resize(ref eyes, count * 2);
                eyes[count] = e;
                int x0 = Cell(e.X0 - e.Reach, wide), x1 = Cell(e.X1 + e.Reach, wide), y0 = Cell(e.Y0 - e.Reach, high), y1 = Cell(e.Y1 + e.Reach, high);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        if (links == next.Length) { Array.Resize(ref next, links * 2); Array.Resize(ref eyeOf, links * 2); }
                        eyeOf[links] = count; next[links] = head[y * wide + x]; head[y * wide + x] = links++;
                    }
                count++;
            }
        }

        static int Cell(int at, int cells) { return at < 0 ? 0 : Math.Min(at / Square, cells - 1); }

        /// <summary>Whether the middle of the tile this spot is on is in sight.</summary>
        public bool Sees(Vec2i at) { return SeesTile(at.X / Geo.Tile, at.Y / Geo.Tile); }

        public bool SeesTile(int tx, int ty)
        {
            if (tx < 0 || ty < 0 || tx >= width || ty >= height) return false;
            int x = tx * Geo.Tile + Geo.Tile / 2, y = ty * Geo.Tile + Geo.Tile / 2;
            for (int l = head[y / Square * wide + x / Square]; l >= 0; l = next[l])
                if (eyes[eyeOf[l]].DistSq(x, y) <= (long)eyes[eyeOf[l]].Reach * eyes[eyeOf[l]].Reach) return true;
            return false;
        }

        /// <summary>Whether any tile of the building's footprint is in sight.</summary>
        public bool SeesAny(GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            for (int y = 0; y < def.height; y++)
                for (int x = 0; x < def.width; x++)
                    if (SeesTile(b.Origin.X + x, b.Origin.Y + y)) return true;
            return false;
        }
    }
}
