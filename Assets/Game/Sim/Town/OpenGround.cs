using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Which open tiles (see <see cref="Placement.Walkable"/>) hang together, 4-connected, and what a new building would
    /// cut off: the question behind Placement's last two checks. The pieces are worked out once per Occupancy.Version;
    /// <see cref="Block"/> then only looks round the new site, and searches no further than the smallest piece it cuts
    /// off. Derived from the buildings, so it is neither saved nor in the checksum.
    /// </summary>
    internal sealed class OpenGround
    {
        const int MostArcs = 32;

        readonly int width, height;
        int version = -1, pieces, stamp;
        readonly bool[] open;
        // The piece each open tile belongs to, from 1; 0 for a tile that is not open.
        readonly int[] piece;
        readonly int[] queue;
        // Per player: how many of each piece's tiles are a way out of its town, for the zone radius it was counted at.
        readonly int[][] exits;
        readonly int[] exitsVersion, exitsRadius;

        // The site being asked about, and the search round it: who reached a tile first, one list of tiles to go on from
        // per arc, and the arcs joined so far.
        int siteX, siteY, siteW, siteH;
        readonly int[] seenStamp, seenBy, link, seen;
        int seenCount, arcs;
        readonly int[] head = new int[MostArcs], tail = new int[MostArcs], group = new int[MostArcs];
        readonly bool[] shut = new bool[MostArcs], shutExit = new bool[MostArcs];
        bool split;
        /// <summary>Tiles searched so far, over all questions: the measure of the work done.</summary>
        public long Searched;

        OpenGround(int width, int height, int players)
        {
            this.width = width; this.height = height;
            int n = width * height;
            open = new bool[n]; piece = new int[n]; queue = new int[n];
            exits = new int[players][]; exitsVersion = new int[players]; exitsRadius = new int[players];
            for (int i = 0; i < players; i++) exitsVersion[i] = -1;
            seenStamp = new int[n]; seenBy = new int[n]; link = new int[n]; seen = new int[n];
        }

        /// <summary>The match's open ground as it stands now.</summary>
        public static OpenGround Of(MatchState s)
        {
            var g = s.Open;
            if (g == null) s.Open = g = new OpenGround(s.Map.Width, s.Map.Height, s.Players.Length);
            if (g.version != s.Occupancy.Version) g.Sort(s);
            return g;
        }

        void Sort(MatchState s)
        {
            version = s.Occupancy.Version;
            var ids = s.Occupancy.Ids;
            for (int y = 0, i = 0; y < height; y++)
                for (int x = 0; x < width; x++, i++) { open[i] = ids[i] == 0 || Walls.IsGateAt(s, x, y); piece[i] = 0; }
            pieces = 0;
            for (int i = 0; i < open.Length; i++)
            {
                if (!open[i] || piece[i] != 0) continue;
                int mark = ++pieces, from = 0, to = 0;
                piece[i] = mark; queue[to++] = i;
                while (from < to)
                {
                    int c = queue[from++], x = c % width;
                    if (x + 1 < width) Join(c + 1, mark, ref to);
                    if (x > 0) Join(c - 1, mark, ref to);
                    if (c + width < open.Length) Join(c + width, mark, ref to);
                    if (c >= width) Join(c - width, mark, ref to);
                }
            }
        }

        void Join(int t, int mark, ref int to)
        {
            if (!open[t] || piece[t] != 0) return;
            piece[t] = mark; queue[to++] = t;
        }

        /// <summary>Counts a site's tiles as built on for the questions that follow (none for a width of 0).</summary>
        public void Block(MatchState s, GameDefs d, int player, int x, int y, int w, int h)
        {
            siteX = x; siteY = y; siteW = w; siteH = h;
            split = false;
            CountExits(s, d, player);
            if (w <= 0 || h <= 0) return;
            FindArcs();
            if (arcs > 1) Search(s, d, player);
        }

        /// <summary>Open, on the map and not on the site.</summary>
        public bool IsOpen(int x, int y)
        {
            return x >= 0 && y >= 0 && x < width && y < height && open[y * width + x] && !OnSite(x, y);
        }

        /// <summary>The piece an open tile belongs to with the site built: two tiles are joined when it is the same.</summary>
        public int PieceOf(int x, int y)
        {
            int t = y * width + x;
            if (split && seenStamp[t] == stamp)
            {
                int g = Root(seenBy[t]);
                if (shut[g]) return -1 - g;
            }
            return piece[t];
        }

        /// <summary>Whether a piece holds a way out of the player's town (the player given to <see cref="Block"/>).</summary>
        public bool LeadsOut(int player, int pieceId)
        {
            return pieceId < 0 ? shutExit[-1 - pieceId] : exits[player][pieceId] - TakenExits(pieceId) > 0;
        }

        /// <summary>
        /// The core game lets a town stand wall to wall, so it can build a yard shut with people in it. For a unit of the
        /// player at this spot in such a yard (or on a building between it and the street): the nearest open tile that leads
        /// out of the town.
        /// </summary>
        public static bool ShutIn(MatchState s, GameDefs d, int player, Vec2i pos, out Vec2i street)
        {
            street = pos;
            var at = new TilePos(pos.X / Geo.Tile, pos.Y / Geo.Tile);
            if (!Stream.On(s) || !Placement.InZone(s, d, player, at)) return false;
            var g = Of(s);
            g.Block(s, d, player, 0, 0, 0, 0);
            if (g.IsOpen(at.X, at.Y) && g.LeadsOut(player, g.PieceOf(at.X, at.Y))) return false;
            long best = long.MaxValue;
            for (int ring = 1; ring < g.width && best == long.MaxValue; ring++)
                for (int y = at.Y - ring; y <= at.Y + ring; y++)
                    for (int x = at.X - ring; x <= at.X + ring; x++)
                    {
                        if (Math.Max(Math.Abs(x - at.X), Math.Abs(y - at.Y)) != ring || !g.IsOpen(x, y) || TerrainRules.Blocks(s, new TilePos(x, y)) || !g.LeadsOut(player, g.PieceOf(x, y))) continue;
                        var c = Geo.TileCenter(new TilePos(x, y));
                        long dist = Geo.DistSq(pos, c);
                        if (dist < best) { best = dist; street = c; }
                    }
            return best != long.MaxValue;
        }

        // How many of the piece's ways out are on the site or were cut off it with a pocket.
        int TakenExits(int pieceId) { return pieceId == takenPiece ? taken : 0; }
        int takenPiece, taken;

        void CountExits(MatchState s, GameDefs d, int player)
        {
            var way = Walls.WayOut.Of(s, d, player);
            int radius = TownGrowth.Radius(s, d, player);
            if (exitsVersion[player] != version || exitsRadius[player] != radius)
            {
                exitsVersion[player] = version; exitsRadius[player] = radius;
                if (exits[player] == null || exits[player].Length <= pieces) exits[player] = new int[pieces + 16];
                var count = exits[player];
                Array.Clear(count, 0, count.Length);
                for (int y = 0, i = 0; y < height; y++)
                    for (int x = 0; x < width; x++, i++)
                        if (open[i] && way.At(x, y)) count[piece[i]]++;
            }
            takenPiece = 0; taken = 0;
            for (int y = siteY; y < siteY + siteH; y++)
                for (int x = siteX; x < siteX + siteW; x++)
                {
                    takenPiece = piece[y * width + x]; // a site stands on free ground, so all of it is one piece
                    if (way.At(x, y)) taken++;
                }
        }

        bool OnSite(int x, int y) { return x >= siteX && y >= siteY && x < siteX + siteW && y < siteY + siteH; }

        // Walks once round the site over the ring of tiles touching it. Open tiles that follow each other form an arc; an
        // arc that shares an edge with the site is a way into it. With one arc or none, whatever led across the site can
        // go round it, so nothing is cut off.
        void FindArcs()
        {
            stamp++;
            arcs = 0; seenCount = 0;
            int w = siteW + 1, h = siteH + 1, around = 2 * (w + h), start = -1;
            for (int k = 0; k < around && start < 0; k++) { RingTile(k, w, h, out int x, out int y); if (!IsOpen(x, y)) start = k; }
            if (start < 0) return; // open all the way round
            bool inArc = false;
            for (int n = 1; n <= around; n++)
            {
                RingTile((start + n) % around, w, h, out int x, out int y);
                if (!IsOpen(x, y)) { if (inArc) CloseArc(); inArc = false; continue; }
                if (!inArc) { inArc = true; head[arcs] = tail[arcs] = -1; arcSides = false; }
                bool corner = (x < siteX || x >= siteX + siteW) && (y < siteY || y >= siteY + siteH);
                if (!corner) arcSides = true;
                Add(y * width + x, arcs);
            }
        }

        bool arcSides;

        void CloseArc()
        {
            if (arcSides && arcs + 1 < MostArcs) { group[arcs] = arcs; shut[arcs] = false; shutExit[arcs] = false; arcs++; return; }
            // A lone corner tile is no way into the site.
            for (int t = head[arcs]; t >= 0; t = link[t]) { seenStamp[t] = 0; seenCount--; }
        }

        void Add(int t, int arc)
        {
            seenStamp[t] = stamp; seenBy[t] = arc; link[t] = -1;
            if (tail[arc] >= 0) link[tail[arc]] = t; else head[arc] = t;
            tail[arc] = t;
            seen[seenCount++] = t;
        }

        void RingTile(int k, int w, int h, out int x, out int y)
        {
            int x0 = siteX - 1, y0 = siteY - 1;
            if (k < w) { x = x0 + k; y = y0; return; }
            k -= w;
            if (k < h) { x = x0 + w; y = y0 + k; return; }
            k -= h;
            if (k < w) { x = x0 + w - k; y = y0 + h; return; }
            k -= w;
            x = x0; y = y0 + h - k;
        }

        int Root(int a) { while (group[a] != a) a = group[a]; return a; }

        // The arcs spread out side by side, a tile each in turn. Arcs that meet become one; one that runs out of tiles
        // before it met the last other one is a pocket the site cuts off. It ends when at most one is still going.
        void Search(MatchState s, GameDefs d, int player)
        {
            while (true)
            {
                int going = -1;
                bool more = false;
                for (int a = 0; a < arcs; a++)
                {
                    if (head[a] < 0) continue;
                    int g = Root(a);
                    if (going < 0) going = g;
                    else if (going != g) { more = true; break; }
                }
                if (!more) break;
                for (int a = 0; a < arcs; a++)
                {
                    int t = head[a];
                    if (t < 0) continue;
                    head[a] = link[t];
                    if (head[a] < 0) tail[a] = -1;
                    Searched++;
                    int x = t % width, y = t / width;
                    Spread(x + 1, y, a); Spread(x - 1, y, a); Spread(x, y + 1, a); Spread(x, y - 1, a);
                }
            }
            for (int a = 0; a < arcs; a++) shut[a] = Root(a) == a;
            for (int a = 0; a < arcs; a++) if (head[a] >= 0) shut[Root(a)] = false;
            // When all ran out at once the last piece is a pocket like the others: every tile of it has been seen.
            for (int a = 0; a < arcs; a++) split |= shut[a];
            if (!split) return;
            var way = Walls.WayOut.Of(s, d, player);
            for (int i = 0; i < seenCount; i++)
            {
                int t = seen[i], g = Root(seenBy[t]);
                if (!shut[g] || !way.At(t % width, t / width)) continue;
                shutExit[g] = true;
                taken++;
            }
        }

        void Spread(int x, int y, int arc)
        {
            if (!IsOpen(x, y)) return;
            int t = y * width + x;
            if (seenStamp[t] != stamp) { Add(t, arc); return; }
            int a = Root(arc), b = Root(seenBy[t]);
            if (a != b) group[b] = a;
        }
    }
}
