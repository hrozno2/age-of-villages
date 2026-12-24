using System;

namespace AgeOfVillages.Sim
{
    /// <summary>Why a placement was refused. Validate runs the checks in this order and reports the first failure.</summary>
    public enum PlacementResult { Ok, UnknownBuilding, OutOfMap, OutOfZone, Occupied, WrongTerrain, CannotAfford, BlocksTownHall, Unreachable, NeedsTier, NeedsPoint, PointTaken, EnemyBase, ReplacedByCamps, UnitInTheWay, TowerCap, OutpostCap, OutpostInTown, PointFull, NeedsField, FieldHasMill, HouseCap, Retired, OnWallLine, TownWallOnly, SlingCooldown, NeedsCamp, OutOfSight, NeedsRail, NeedsLaneTower, PostCap, StreetFull, TowerPostsFull, NeedsTrees, NeedsOutpost, OutpostFull, LedgerCap, KindCap, NeedsTrail }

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
            if (!Stream.Offered(s, d, def, player)) return PlacementResult.UnknownBuilding; // the core game keeps to its own few buildings, and its build board to its picks
            if (Stream.AtCap(s, d, player, def)) return PlacementResult.KindCap; // the core game: at most a few of a kind
            if (!FactionSystem.Offered(s, d, player, def)) return PlacementResult.UnknownBuilding; // factions round: another faction's own building
            if (BuildBoard.HallTierFor(s, d, player, def) > TownTech.HallTier(s, player)) return PlacementResult.NeedsTier; // the build board may open one sooner

            var map = s.Map;
            // Compared this way round so a huge origin cannot overflow.
            if (origin.X < 0 || origin.Y < 0 || origin.X > map.Width - b.width || origin.Y > map.Height - b.height)
                return PlacementResult.OutOfMap;

            // An unknown player has no zone.
            if (player < 0 || player >= s.Players.Length) return PlacementResult.OutOfZone;
            var people = PeoplesSystem.CheckPlace(s, d, player, def, origin); // peoples round: the Depot is the Supply Line's, the slung post the Ruckus's
            if (people != PlacementResult.Ok) return people;
            var grove = StreamElves.CheckPlace(s, d, player, def, origin); // the core game's Elves: a Grove by a trail
            if (grove != PlacementResult.Ok) return grove;
            var frontier = FrontierSystem.CheckPlace(s, d, player, def, origin); // content wave: the Switch House by a rail bed, rods and braziers by a lane tower
            if (frontier != PlacementResult.Ok) return frontier;
            var outwork = Outworks.CheckPlace(s, d, player, def, origin); // land round: round an Outpost
            if (outwork != PlacementResult.Ok) return outwork;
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
            for (int y = site.Y; y < site.Y + site.H && !Gathering.SkipsZone(s, d, def) && !FortSystem.SkipsZone(s, d, def) && !Mills.SkipsZone(s, d, def) && !PeoplesSystem.SkipsZone(s, d, def) && !FrontierSystem.SkipsZone(s, d, def) && !StreamElves.IsGrove(d, def) && !Outworks.SkipsZone(d, def); y++)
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
            Cost(s, d, player, def, out int costWood, out int costGold);
            if (p.Wood < costWood * 1000 || p.Gold < costGold * 1000) return PlacementResult.CannotAfford;
            if (PeoplesSystem.SkipsZone(s, d, def) || StreamElves.IsGrove(d, def)) return PlacementResult.Ok; // peoples round: a slung post is thrown and a Grove grows by itself, so no builder has to reach it

            // Walls round: a gate site is open to its own side, so it seals and strands nothing.
            var blocked = Walls.IsGateDef(s, def) ? new Rect { X = origin.X, Y = origin.Y } : site;
            var ground = OpenGround.Of(s);
            ground.Block(s, d, player, blocked.X, blocked.Y, blocked.W, blocked.H);
            if (SealsHall(ground, player, zone)) return PlacementResult.BlocksTownHall;
            if (StrandsBuilder(s, d, ground, player, site)) return PlacementResult.Unreachable;
            // Soak round two: the wall is the one Town Wall along the town's edge (bought, raised and upgraded as one);
            // a hand-built wall or gate piece is not part of it, so a piece that could otherwise go up is refused here,
            // last, so the preview still names any other reason first. Wall pieces exist only on Badlands.
            if (Walls.IsPieceDef(s, def) && FortSystem.Active(s, d)) return PlacementResult.TownWallOnly;
            return PlacementResult.Ok;
        }

        /// <summary>What this player pays for the building, in whole wood and gold.</summary>
        public static void Cost(MatchState s, GameDefs d, int player, int def, out int wood, out int gold)
        {
            wood = gold = 0;
            if (Stream.NextIsFree(s, d, player, def) || BuildBoard.Free(s, d, player, def)) return; // the core game: the first soldier building; the board's free station
            var b = d.buildings[def];
            int percent = Math.Max(0, 100 + FactionSystem.CostPercent(s, d, player, def) + Stream.CopyPercent(s, d, player, def));
            wood = WheelSystem.Cost(s, d, b.costWood * percent / 100); // content wave: Gold Rain
            gold = WheelSystem.Cost(s, d, b.costGold * percent / 100);
        }

        /// <summary>Whether <see cref="Validate"/> refuses this building wherever it is put, by its def alone: an old zone producer
        /// where camps replaced it, or an old support building where the Meeting House did. For a bot, before it looks for a site.</summary>
        internal static bool Never(MatchState s, GameDefs d, int def)
        {
            return Gathering.ReplacedHere(s, d, def) || SupportSystem.RetiredHere(s, d, def);
        }

        /// <summary>
        /// Whether the tile is the player's building land: its centre is within the build zone's radius (<see cref="TownGrowth"/>)
        /// of the hall's. In the core game the Town Wall's line is the limit: nothing beyond it, and once the wall is bought
        /// everything inside it.
        /// </summary>
        public static bool InZone(MatchState s, GameDefs d, int player, TilePos t)
        {
            if (player < 0 || player >= s.Players.Length) return false;
            return Zone.Of(s, d, player).Contains(t.X, t.Y);
        }

        /// <summary>Ground no one else may settle: the core game keeps all the land inside a town's wall line for that town, bought or not; else its build zone.</summary>
        public static bool Reserved(MatchState s, GameDefs d, int player, TilePos t)
        {
            var inside = s.Map.InBounds(t.X, t.Y) ? FortSystem.InsideWall(s, d, player) : null;
            return inside != null ? inside[t.Y * s.Map.Width + t.X] : InZone(s, d, player, t);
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
        static bool SealsHall(OpenGround ground, int player, Zone zone)
        {
            for (int y = zone.Hall.Y - 1; y <= zone.Hall.Y + zone.Hall.H; y++)
                for (int x = zone.Hall.X - 1; x <= zone.Hall.X + zone.Hall.W; x++)
                    if (zone.Hall.Beside(x, y) && ground.IsOpen(x, y) && ground.LeadsOut(player, ground.PieceOf(x, y))) return false;
            return true;
        }

        // After the site is filled, the builder cannot reach a free tile beside the site,
        // or beside any site already in its queue (so a placement can never strand an earlier order),
        // or is shut in a pocket with no way out of the zone (it stays where it finishes, so it would be stuck there).
        static bool StrandsBuilder(MatchState s, GameDefs d, OpenGround ground, int player, Rect site)
        {
            var builder = s.Builders[player];
            int bx = builder.Pos.X / Geo.Tile, by = builder.Pos.Y / Geo.Tile;
            if (!s.Map.InBounds(bx, by)) return true;
            // The pieces of open ground it can walk on: the one it stands on, or, standing on no open tile (on a new
            // site), those beside it.
            int a = 0, b = 0, c = 0, e = 0;
            if (ground.IsOpen(bx, by)) a = ground.PieceOf(bx, by);
            else
            {
                if (ground.IsOpen(bx + Dx[0], by + Dy[0])) a = ground.PieceOf(bx + Dx[0], by + Dy[0]);
                if (ground.IsOpen(bx + Dx[1], by + Dy[1])) b = ground.PieceOf(bx + Dx[1], by + Dy[1]);
                if (ground.IsOpen(bx + Dx[2], by + Dy[2])) c = ground.PieceOf(bx + Dx[2], by + Dy[2]);
                if (ground.IsOpen(bx + Dx[3], by + Dy[3])) e = ground.PieceOf(bx + Dx[3], by + Dy[3]);
            }
            if (!Reaches(ground, a, b, c, e, site)) return true;
            bool wayOut = (a != 0 && ground.LeadsOut(player, a)) || (b != 0 && ground.LeadsOut(player, b))
                || (c != 0 && ground.LeadsOut(player, c)) || (e != 0 && ground.LeadsOut(player, e)) || Walls.Far(s, d, player, bx, by);
            if (!wayOut) return true;
            for (int i = 0; i < builder.Queue.Count; i++)
            {
                var o = builder.Queue[i];
                if (!Reaches(ground, a, b, c, e, new Rect(o.Origin, d.buildings[o.Def]))) return true;
            }
            return false;
        }

        // Some open tile of one of the pieces (0 for none) lies beside the target footprint.
        static bool Reaches(OpenGround ground, int a, int b, int c, int e, Rect target)
        {
            for (int y = target.Y - 1; y <= target.Y + target.H; y++)
                for (int x = target.X - 1; x <= target.X + target.W; x++)
                {
                    if (!target.Beside(x, y) || !ground.IsOpen(x, y)) continue;
                    int p = ground.PieceOf(x, y);
                    if (p == a || p == b || p == c || p == e) return true;
                }
            return false;
        }

        /// <summary>Neighbour order for every 4-connected search: +X, -X, +Y, -Y.</summary>
        internal static readonly int[] Dx = { 1, -1, 0, 0 };
        internal static readonly int[] Dy = { 0, 0, 1, -1 };

        internal struct Rect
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
        internal struct Zone
        {
            public Rect Hall;
            long cx, cy, r2;
            bool[] inside; // the core game: the tiles within the wall's line; null elsewhere
            bool walled;
            int width;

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
                    inside = FortSystem.InsideWall(s, d, player),
                    walled = FortSystem.WallLevel(s, player) > 0,
                    width = s.Map.Width,
                };
            }

            public bool Contains(int x, int y)
            {
                if (inside != null)
                {
                    if (x < 0 || y < 0 || x >= width || y >= inside.Length / width || !inside[y * width + x]) return false;
                    if (walled) return true;
                }
                long dx = x * 2L + 1 - cx, dy = y * 2L + 1 - cy;
                return dx * dx + dy * dy <= r2;
            }
        }
    }
}
