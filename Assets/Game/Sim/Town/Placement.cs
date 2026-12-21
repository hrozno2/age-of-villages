using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Why a placement was refused. Validate runs the checks in this order and reports the first failure.</summary>
    public enum PlacementResult { Ok, UnknownBuilding, OutOfMap, OutOfZone, Occupied, WrongTerrain, CannotAfford, BlocksTownHall, Unreachable, NeedsTier, NeedsPoint, PointTaken, EnemyBase, ReplacedByCamps, UnitInTheWay, TowerCap, OutpostCap, OutpostInTown, PointFull, NeedsField, FieldHasMill, HouseCap, Retired, OnWallLine, TownWallOnly, SlingCooldown, NeedsCamp, OutOfSight, NeedsRail, NeedsLaneTower, PostCap, StreetFull, TowerPostsFull, NeedsTrees, NeedsOutpost, OutpostFull, LedgerCap }

    /// <summary>
    /// Where a player may put a building. Read-only queries over the state.
    /// A tile is walkable when it is on the map and no building, complete or queued, covers it; terrain never blocks.
    /// </summary>
    public static class Placement
    {
        public const string TownHallId = "townhall";

        public static PlacementResult Validate(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            if (def < 0 || def >= d.buildings.Count) return PlacementResult.UnknownBuilding;
            var b = d.buildings[def];
            if (b.id == TownHallId || b.laneTier > 0 || !string.IsNullOrEmpty(b.upgradeOf) || b.prebuilt) return PlacementResult.UnknownBuilding;
            if (!FactionSystem.Offered(s, d, player, def)) return PlacementResult.UnknownBuilding; // factions round: another faction's own building
            if (b.hallTier > TownTech.HallTier(s, player)) return PlacementResult.NeedsTier;

            var map = s.Map;
            // Compared this way round so a huge origin cannot overflow.
            if (origin.X < 0 || origin.Y < 0 || origin.X > map.Width - b.width || origin.Y > map.Height - b.height)
                return PlacementResult.OutOfMap;

            // An unknown player has no zone.
            if (player < 0 || player >= s.Players.Length) return PlacementResult.OutOfZone;
            var people = PeoplesSystem.CheckPlace(s, d, player, def, origin); // peoples round: the Depot is the Supply Line's, the slung post the Ruckus's
            if (people != PlacementResult.Ok) return people;
            var frontier = FrontierSystem.CheckPlace(s, d, player, def, origin); // content wave: the Switch House by a rail bed, rods and braziers by a lane tower
            if (frontier != PlacementResult.Ok) return frontier;
            var outwork = Outworks.CheckPlace(s, d, player, def, origin); // land round: round an Outpost
            if (outwork != PlacementResult.Ok) return outwork;
            var landmark = TownLandmarks.CheckPlace(s, d, player, def); // pace: one landmark a town
            if (landmark != PlacementResult.Ok) return landmark;
            var gather = Gathering.CheckSite(s, d, player, def, origin);
            if (gather != PlacementResult.Ok) return gather;
            var mill = Mills.CheckSite(s, d, player, def, origin);
            if (mill != PlacementResult.Ok) return mill;
            var zone = Zone.Of(s, d, player);
            var site = new Rect(origin, b);
            var fort = FortSystem.CheckPlace(s, d, player, def, origin);
            if (fort != PlacementResult.Ok) return fort;
            var house = SupportSystem.CheckPlace(s, d, player, def); // Meeting House round
            if (house != PlacementResult.Ok) return house;
            for (int y = site.Y; y < site.Y + site.H && !Gathering.SkipsZone(s, d, def) && !FortSystem.SkipsZone(s, d, def) && !Mills.SkipsZone(s, d, def) && !PeoplesSystem.SkipsZone(s, d, def) && !FrontierSystem.SkipsZone(s, d, def) && !Outworks.SkipsZone(d, def); y++)
                for (int x = site.X; x < site.X + site.W; x++)
                    if (!zone.Contains(x, y)) return PlacementResult.OutOfZone;

            for (int y = site.Y; y < site.Y + site.H; y++)
                for (int x = site.X; x < site.X + site.W; x++)
                    if (s.Occupancy.BuildingAt(new TilePos(x, y)) != 0) return PlacementResult.Occupied;
            var wallCheck = Walls.CheckPlace(s, d, def, origin);
            if (wallCheck != PlacementResult.Ok) return wallCheck;

            bool needsTerrain = !string.IsNullOrEmpty(b.requiresTerrain);
            Terrain required = Terrain.Dirt;
            if (needsTerrain && !Enum.TryParse(b.requiresTerrain, out required)) return PlacementResult.WrongTerrain;
            for (int y = site.Y; y < site.Y + site.H; y++)
                for (int x = site.X; x < site.X + site.W; x++)
                {
                    var t = map.At(x, y);
                    if (t == Terrain.Forest || TerrainRules.Unbuildable(t) || (needsTerrain && t != required)) return PlacementResult.WrongTerrain; // maps round: water, mesa, ruins and the rest
                }

            var p = s.Players[player];
            FactionSystem.BuildingCost(s, d, player, def, out int costWood, out int costGold); // factions round
            if (p.Wood < costWood * 1000 || p.Gold < costGold * 1000) return PlacementResult.CannotAfford;
            if (PeoplesSystem.SkipsZone(s, d, def)) return PlacementResult.Ok; // peoples round: a slung post is thrown, so no builder has to reach it

            // Walls round: a gate site is open to its own side, so it seals and strands nothing.
            var blocked = Walls.IsGateDef(s, def) ? new Rect { X = origin.X, Y = origin.Y } : site;
            if (SealsHall(s, d, player, zone, blocked)) return PlacementResult.BlocksTownHall;
            if (StrandsBuilder(s, d, player, zone, site, blocked)) return PlacementResult.Unreachable;
            // Soak round two: the wall is the one Town Wall along the town's edge (bought, raised and upgraded as one);
            // a hand-built wall or gate piece is not part of it, so a piece that could otherwise go up is refused here,
            // last, so the preview still names any other reason first. Wall pieces exist only on Badlands.
            if (Walls.IsPieceDef(s, def) && FortSystem.Active(s, d)) return PlacementResult.TownWallOnly;
            return PlacementResult.Ok;
        }

        /// <summary>True when the tile's centre is within the build zone's radius (<see cref="TownGrowth"/>) of the centre of the player's town hall.</summary>
        public static bool InZone(MatchState s, GameDefs d, int player, TilePos t)
        {
            if (player < 0 || player >= s.Players.Length) return false;
            return Zone.Of(s, d, player).Contains(t.X, t.Y);
        }

        /// <summary>On the map and not covered by any building.</summary>
        public static bool Walkable(MatchState s, int x, int y)
        {
            return s.Map.InBounds(x, y) && (s.Occupancy.BuildingAt(new TilePos(x, y)) == 0 || Walls.IsGateAt(s, x, y));
        }

        /// <summary>Shares an edge with the footprint at origin with the def's size (and is not inside it).</summary>
        internal static bool Beside(TilePos origin, BuildingDef def, int x, int y)
        {
            return new Rect(origin, def).Beside(x, y);
        }

        // After the site is filled, no walkable tile beside the hall connects to a tile outside the zone.
        static bool SealsHall(MatchState s, GameDefs d, int player, Zone zone, Rect site)
        {
            var map = s.Map;
            var sources = new List<int>();
            for (int y = zone.Hall.Y - 1; y <= zone.Hall.Y + zone.Hall.H; y++)
                for (int x = zone.Hall.X - 1; x <= zone.Hall.X + zone.Hall.W; x++)
                    if (zone.Hall.Beside(x, y) && Open(s, site, x, y)) sources.Add(y * map.Width + x);

            var reached = Flood(s, site, sources);
            for (int i = 0; i < reached.Length; i++)
                if (reached[i] && !zone.Contains(i % map.Width, i / map.Width) && Walls.Far(s, d, player, i % map.Width, i / map.Width)) return false;
            return true;
        }

        // After the site is filled, the builder cannot reach a free tile beside the site,
        // or beside any site already in its queue (so a placement can never strand an earlier order),
        // or is shut in a pocket with no way out of the zone (it stays where it finishes, so it would be stuck there).
        static bool StrandsBuilder(MatchState s, GameDefs d, int player, Zone zone, Rect site, Rect blocked)
        {
            var map = s.Map;
            var builder = s.Builders[player];
            int bx = builder.Pos.X / Geo.Tile, by = builder.Pos.Y / Geo.Tile;
            var sources = new List<int>();
            if (map.InBounds(bx, by)) sources.Add(by * map.Width + bx);

            var reached = Flood(s, blocked, sources);
            if (!Reaches(s, blocked, reached, site)) return true;
            bool wayOut = false;
            for (int i = 0; i < reached.Length && !wayOut; i++)
                wayOut = reached[i] && !zone.Contains(i % map.Width, i / map.Width) && Walls.Far(s, d, player, i % map.Width, i / map.Width);
            if (!wayOut) return true;
            for (int i = 0; i < builder.Queue.Count; i++)
            {
                var o = builder.Queue[i];
                if (!Reaches(s, blocked, reached, new Rect(o.Origin, d.buildings[o.Def]))) return true;
            }
            return false;
        }

        // Some reached, open tile lies beside the target footprint.
        static bool Reaches(MatchState s, Rect blocked, bool[] reached, Rect target)
        {
            int w = s.Map.Width;
            for (int y = target.Y - 1; y <= target.Y + target.H; y++)
                for (int x = target.X - 1; x <= target.X + target.W; x++)
                    if (target.Beside(x, y) && Open(s, blocked, x, y) && reached[y * w + x]) return true;
            return false;
        }

        static bool Open(MatchState s, Rect blocked, int x, int y)
        {
            return Walkable(s, x, y) && !blocked.Contains(x, y);
        }

        // 4-connected breadth-first fill over open tiles, starting from the given tile indices.
        // Sources are marked reached even if they are not open themselves (a builder standing on a new site).
        static bool[] Flood(MatchState s, Rect blocked, List<int> sources)
        {
            int w = s.Map.Width;
            var reached = new bool[w * s.Map.Height];
            var queue = new int[reached.Length];
            int head = 0, tail = 0;
            for (int i = 0; i < sources.Count; i++)
                if (!reached[sources[i]]) { reached[sources[i]] = true; queue[tail++] = sources[i]; }

            while (head < tail)
            {
                int c = queue[head++];
                int cx = c % w, cy = c / w;
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + Dx[k], ny = cy + Dy[k];
                    if (!Open(s, blocked, nx, ny)) continue;
                    int n = ny * w + nx;
                    if (reached[n]) continue;
                    reached[n] = true;
                    queue[tail++] = n;
                }
            }
            return reached;
        }

        /// <summary>Neighbour order for every 4-connected search: +X, -X, +Y, -Y.</summary>
        internal static readonly int[] Dx = { 1, -1, 0, 0 };
        internal static readonly int[] Dy = { 0, 0, 1, -1 };

        struct Rect
        {
            public int X, Y, W, H;

            public Rect(TilePos origin, BuildingDef def) { X = origin.X; Y = origin.Y; W = def.width; H = def.height; }

            public bool Contains(int x, int y) { return x >= X && y >= Y && x < X + W && y < Y + H; }

            public bool Beside(int x, int y)
            {
                bool inCols = x >= X && x < X + W, inRows = y >= Y && y < Y + H;
                return (inCols && (y == Y - 1 || y == Y + H)) || (inRows && (x == X - 1 || x == X + W));
            }
        }

        // Distances in half-tiles, so the hall centre and tile centres are both whole numbers.
        struct Zone
        {
            public Rect Hall;
            long cx, cy, r2;

            public static Zone Of(MatchState s, GameDefs d, int player)
            {
                var hall = d.buildings[DefIndex.Building(d, TownHallId)];
                var origin = s.Map.TownHalls[player];
                long r = TownGrowth.Radius(s, d, player) * 2L;
                return new Zone
                {
                    Hall = new Rect(origin, hall),
                    cx = origin.X * 2L + hall.width,
                    cy = origin.Y * 2L + hall.height,
                    r2 = r * r,
                };
            }

            public bool Contains(int x, int y)
            {
                long dx = x * 2L + 1 - cx, dy = y * 2L + 1 - cy;
                return dx * dx + dy * dy <= r2;
            }
        }
    }
}
