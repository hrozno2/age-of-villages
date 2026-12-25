namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Defend town. A defending player's units hold a loose ring round their own town hall: each board slot has a
    /// guard spot on a square ring GuardRingGap tiles out from the hall's footprint, spread evenly round it with the
    /// front row facing the map centre, moved to the nearest free tile in the zone when a building stands there, and
    /// never on the ring of tiles right beside the hall (the builder's door). While defending, units engage any enemy
    /// unit inside the build zone (TownGrowth.Radius from the hall centre) and never step out of the zone after one.
    /// Spots are derived from the occupancy grid and cached by its version, so they are left out of the checksum.
    /// </summary>
    public static class Defence
    {
        /// <summary>Tiles between the hall's footprint and the guard ring.</summary>
        public const int GuardRingGap = 3;
        // How far from its ring tile a spot may move to find a free tile.
        const int SpotSearch = 6;

        /// <summary>True when the point is within the build zone's radius of the centre of the player's town hall.</summary>
        public static bool InZone(MatchState s, GameDefs d, int player, Vec2i p) { return Home.Of(s, d, player).Holds(p); }

        /// <summary>The player's home land, looked up once to ask about many points.</summary>
        internal struct Home
        {
            bool tiles;
            Placement.Zone zone;
            Vec2i hall;
            long reachSq;

            public static Home Of(MatchState s, GameDefs d, int player)
            {
                bool stream = Stream.On(s);
                if (player < 0 || player >= s.Map.TownHalls.Length || (stream && player >= s.Players.Length)) return new Home { reachSq = -1 };
                if (stream) return new Home { tiles = true, zone = Placement.Zone.Of(s, d, player) }; // the core game: home is the land the town may build on
                long r = (long)TownGrowth.Radius(s, d, player) * Geo.Tile;
                return new Home { hall = HallCentre(s, d, player), reachSq = r * r };
            }

            public bool Holds(Vec2i p) { return tiles ? zone.Contains(p.X / Geo.Tile, p.Y / Geo.Tile) : Geo.DistSq(p, hall) <= reachSq; }
        }

        /// <summary>The centre of the player's town hall, in milli-tiles.</summary>
        public static Vec2i HallCentre(MatchState s, GameDefs d, int player)
        {
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            var o = s.Map.TownHalls[player];
            return new Vec2i(o.X * Geo.Tile + hall.width * Geo.Tile / 2, o.Y * Geo.Tile + hall.height * Geo.Tile / 2);
        }

        /// <summary>
        /// Whether a living enemy unit stands inside the player's build zone, and where the one nearest the hall is (ties
        /// to the lowest id). Read-only; for the HUD's alert.
        /// </summary>
        public static bool EnemyInZone(MatchState s, GameDefs d, int player, out Vec2i at)
        {
            at = default(Vec2i);
            if (player < 0 || player >= s.Map.TownHalls.Length) return false;
            var centre = HallCentre(s, d, player);
            var home = Home.Of(s, d, player);
            long best = long.MaxValue;
            int bestId = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!Sides.Hostile(s, u.Owner, player) || u.Owner == Camps.Neutral || u.Hp <= 0 || !home.Holds(u.Pos)) continue;
                long dist = Geo.DistSq(u.Pos, centre);
                if (dist > best || (dist == best && bestId != 0 && u.Id > bestId)) continue;
                best = dist; bestId = u.Id; at = u.Pos;
            }
            return bestId != 0;
        }

        /// <summary>Which guard spot a unit holds: its board slot, or for a unit from no slot one picked by its id.</summary>
        internal static int SpotIndex(GameDefs d, Unit u)
        {
            int slots = SlotCount(d);
            return u.Slot >= 0 && u.Slot < slots ? u.Slot : (int)((uint)u.Id % (uint)slots);
        }

        internal static int SlotCount(GameDefs d)
        {
            int n = d.rules.boardRows * d.rules.boardCols;
            return n > 0 ? n : 1;
        }

        /// <summary>The player's guard spots, one per board slot, for the current occupancy grid.</summary>
        internal static TilePos[] GuardSpots(MatchState s, GameDefs d, int player)
        {
            var cache = FlowFieldCache.Of(s, d);
            if (cache.SpotsVersion[player] == s.Occupancy.Version && cache.Spots[player] != null) return cache.Spots[player];
            cache.Spots[player] = ComputeSpots(s, d, player);
            cache.SpotsVersion[player] = s.Occupancy.Version;
            return cache.Spots[player];
        }

        /// <summary>The tiles a field within this player's town may cover: the box round a build zone of this radius, on the map.</summary>
        internal static void ZoneWindow(MatchState s, GameDefs d, int player, int radius, out int x0, out int y0, out int x1, out int y1)
        {
            var c = HallCentre(s, d, player);
            int r = radius + 1;
            x0 = Clamp(c.X / Geo.Tile - r, 0, s.Map.Width - 1);
            x1 = Clamp(c.X / Geo.Tile + r, 0, s.Map.Width - 1);
            y0 = Clamp(c.Y / Geo.Tile - r, 0, s.Map.Height - 1);
            y1 = Clamp(c.Y / Geo.Tile + r, 0, s.Map.Height - 1);
        }

        static TilePos[] ComputeSpots(MatchState s, GameDefs d, int player)
        {
            var map = s.Map;
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            var o = map.TownHalls[player];
            int x0 = o.X - GuardRingGap, y0 = o.Y - GuardRingGap;
            int x1 = o.X + hall.width - 1 + GuardRingGap, y1 = o.Y + hall.height - 1 + GuardRingGap;
            int w = x1 - x0, h = y1 - y0;
            int perimeter = 2 * (w + h);

            // The ring tile nearest the map centre (in half-tiles), first in walking order on ties.
            int facing = 0;
            long facingDist = long.MaxValue;
            for (int k = 0; k < perimeter; k++)
            {
                var t = RingTile(x0, y0, w, h, k);
                long dx = t.X * 2L + 1 - map.Width, dy = t.Y * 2L + 1 - map.Height;
                long dist = dx * dx + dy * dy;
                if (dist < facingDist) { facingDist = dist; facing = k; }
            }

            int slots = SlotCount(d), cols = d.rules.boardCols > 0 ? d.rules.boardCols : 1;
            var spots = new TilePos[slots];
            var zone = Placement.Zone.Of(s, d, player);
            // Slot k sits k/slots of the way round; the front row is centred on the facing tile.
            int shift = (cols - 1) * perimeter / (2 * slots);
            for (int k = 0; k < slots; k++)
            {
                int index = ((facing + k * perimeter / slots - shift) % perimeter + perimeter) % perimeter;
                var ideal = RingTile(x0, y0, w, h, index);
                spots[k] = FreeSpot(s, zone, hall, o, ideal, spots, k);
            }
            return spots;
        }

        // The k-th tile walking round the rectangle's edge: along the bottom row (+x), up the right side, back along
        // the top row, down the left side.
        static TilePos RingTile(int x0, int y0, int w, int h, int k)
        {
            if (k < w) return new TilePos(x0 + k, y0);
            k -= w;
            if (k < h) return new TilePos(x0 + w, y0 + k);
            k -= h;
            if (k < w) return new TilePos(x0 + w - k, y0 + h);
            k -= w;
            return new TilePos(x0, y0 + h - k);
        }

        // The tile nearest the ideal one that is on the map, in the zone, free of buildings, off the hall's door ring
        // and not already another slot's spot; ties go to the first in row-major order. The ideal tile when none is.
        static TilePos FreeSpot(MatchState s, Placement.Zone zone, BuildingDef hall, TilePos o, TilePos ideal, TilePos[] taken, int count)
        {
            var best = ideal;
            long bestDist = long.MaxValue;
            for (int y = ideal.Y - SpotSearch; y <= ideal.Y + SpotSearch; y++)
                for (int x = ideal.X - SpotSearch; x <= ideal.X + SpotSearch; x++)
                {
                    long dx = x - ideal.X, dy = y - ideal.Y;
                    long dist = dx * dx + dy * dy;
                    if (dist >= bestDist || !Placement.Walkable(s, x, y) || !zone.Contains(x, y)) continue;
                    if (x >= o.X - 1 && x <= o.X + hall.width && y >= o.Y - 1 && y <= o.Y + hall.height) continue;
                    if (Taken(taken, count, x, y)) continue;
                    bestDist = dist; best = new TilePos(x, y);
                }
            return best;
        }

        static bool Taken(TilePos[] taken, int count, int x, int y)
        {
            for (int i = 0; i < count; i++)
                if (taken[i].X == x && taken[i].Y == y) return true;
            return false;
        }

        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
    }
}
