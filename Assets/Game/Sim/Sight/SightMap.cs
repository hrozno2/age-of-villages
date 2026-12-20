namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What one side sees, as a grid of one number a tile, for whoever asks about many spots often (the fog's picture,
    /// the figures to hide). <see cref="Line"/> and over: the tile's middle is in sight, exactly as
    /// <see cref="Sight.CanSee(MatchState, int, TilePos)"/> says; the numbers run over about a tile and a half to each
    /// side of the line so a picture made of them has a soft edge. It is made a few eyes at a time
    /// (<see cref="Step"/>) and only shown when a pass is through, so the work can be spread over frames. Nothing is
    /// allocated after the constructor (but for a side that grows past the most eyes it ever had).
    /// </summary>
    public sealed class SightMap
    {
        /// <summary>In sight from this number up.</summary>
        public const int Line = 128;
        /// <summary>How far the soft edge runs past the line, in milli-tiles.</summary>
        const int Soft = 1500;

        public readonly int Width, Height;
        byte[] now, next;
        readonly byte[] ever;
        Sight.Eye[] eyes = new Sight.Eye[256];
        int place = -1, count;

        public SightMap(int width, int height)
        {
            Width = width; Height = height;
            now = new byte[width * height]; next = new byte[width * height]; ever = new byte[width * height];
        }

        /// <summary>The last finished pass, row by row from tile (0,0); another array after each pass.</summary>
        public byte[] Now { get { return now; } }
        /// <summary>The most each tile was ever seen.</summary>
        public byte[] Ever { get { return ever; } }
        /// <summary>Passes finished.</summary>
        public int Passes { get; private set; }
        /// <summary>Whether a pass is under way.</summary>
        public bool Busy { get { return place >= 0; } }

        public bool Sees(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height && now[y * Width + x] >= Line; }
        public bool Seen(int x, int y) { return x >= 0 && y >= 0 && x < Width && y < Height && ever[y * Width + x] >= Line; }

        /// <summary>Forgets everything.</summary>
        public void Clear()
        {
            System.Array.Clear(now, 0, now.Length); System.Array.Clear(ever, 0, ever.Length);
            place = -1; Passes = 0;
        }

        /// <summary>Starts a pass from how things stand now (an unfinished one is dropped).</summary>
        public void Begin(Sight sight, MatchState s, int player)
        {
            System.Array.Clear(next, 0, next.Length);
            place = count = 0;
            int percent = sight.Percent(s);
            for (int i = 0, n = sight.Places(s); i < n; i++)
            {
                if (!sight.EyeAt(s, player, i, percent, out var e)) continue;
                if (count == eyes.Length) System.Array.Resize(ref eyes, count * 2);
                eyes[count++] = e;
            }
        }

        /// <summary>Looks through up to this many eyes; true when the pass is through and shows.</summary>
        public bool Step(int most)
        {
            if (place < 0) return false;
            for (; place < count && most > 0; most--) Stamp(eyes[place++]);
            if (place < count) return false;
            place = -1;
            var t = now; now = next; next = t;
            for (int i = 0; i < now.Length; i++) if (now[i] > ever[i]) ever[i] = now[i];
            Passes++;
            return true;
        }

        /// <summary>A whole pass at once.</summary>
        public void All(Sight sight, MatchState s, int player)
        {
            Begin(sight, s, player);
            Step(int.MaxValue);
        }

        void Stamp(Sight.Eye e)
        {
            if (e.Reach <= 0) return;
            long reach2 = (long)e.Reach * e.Reach;
            int far = e.Reach + Soft;
            int x0 = Floor(e.X0 - far), x1 = Floor(e.X1 + far), y0 = Floor(e.Y0 - far), y1 = Floor(e.Y1 + far);
            if (x0 < 0) x0 = 0;
            if (y0 < 0) y0 = 0;
            if (x1 >= Width) x1 = Width - 1;
            if (y1 >= Height) y1 = Height - 1;
            for (int y = y0; y <= y1; y++)
            {
                int row = y * Width, cy = y * Geo.Tile + Geo.Tile / 2;
                for (int x = x0; x <= x1; x++)
                {
                    if (next[row + x] == 255) continue;
                    long d2 = e.DistSq(x * Geo.Tile + Geo.Tile / 2, cy);
                    // (reach² - d²) / 2 reach is how far inside the line the tile is, near enough; no square root.
                    long v = Line + Div((reach2 - d2) * Line, 2L * e.Reach * Soft);
                    if (v > next[row + x]) next[row + x] = v > 255 ? (byte)255 : (byte)v;
                }
            }
        }

        // Rounded down, also below 0, so a tile a hair outside the line stays under it.
        static long Div(long a, long b) { return a >= 0 ? a / b : -((-a + b - 1) / b); }
        static int Floor(int milli) { return milli >= 0 ? milli / Geo.Tile : -((-milli + Geo.Tile - 1) / Geo.Tile); }
    }
}
