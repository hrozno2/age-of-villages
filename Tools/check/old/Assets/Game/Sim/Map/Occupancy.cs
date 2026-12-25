namespace AgeOfVillages.Sim
{
    /// <summary>Which building, by entity id, covers each map tile.</summary>
    public sealed class Occupancy
    {
        readonly int width, height;
        readonly int[] ids;

        /// <summary>Increments on every Set or Clear, so callers can cache derived data such as paths.</summary>
        public int Version;

        public Occupancy(int width, int height)
        {
            this.width = width;
            this.height = height;
            ids = new int[width * height];
        }

        /// <summary>Whether the grid is the map's size (a loaded save is checked with it).</summary>
        internal bool Fits(int w, int h) { return width == w && height == h && ids != null && ids.Length == w * h; }

        /// <summary>Entity id of the building on this tile, or 0 for none or off the map.</summary>
        public int BuildingAt(TilePos p)
        {
            if (p.X < 0 || p.Y < 0 || p.X >= width || p.Y >= height) return 0;
            return ids[p.Y * width + p.X];
        }

        /// <summary>The grid itself, row-major, to read in loops over many tiles.</summary>
        internal int[] Ids { get { return ids; } }

        /// <summary>Makes every cache built from the grid build again (the grid itself is as it was).</summary>
        public void Touch() { Version++; }

        public void Set(Building b, BuildingDef def)
        {
            Write(b, def, b.Id, true);
        }

        /// <summary>Clears only the tiles that still belong to this building.</summary>
        public void Clear(Building b, BuildingDef def)
        {
            Write(b, def, 0, false);
        }

        /// <summary>Clears every tile holding this building id (a loaded save drops a building whose def is gone).</summary>
        internal void ClearId(int id)
        {
            for (int i = 0; i < ids.Length; i++) if (ids[i] == id) ids[i] = 0;
            Version++;
        }

        // Writes value over the footprint's on-map tiles; with overwrite false, only over tiles holding b.Id.
        void Write(Building b, BuildingDef def, int value, bool overwrite)
        {
            for (int y = b.Origin.Y; y < b.Origin.Y + def.height; y++)
                for (int x = b.Origin.X; x < b.Origin.X + def.width; x++)
                {
                    if (x < 0 || y < 0 || x >= width || y >= height) continue;
                    int i = y * width + x;
                    if (overwrite || ids[i] == b.Id) ids[i] = value;
                }
            Version++;
        }
    }
}
