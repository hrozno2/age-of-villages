using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The walls round's numbers, read from the "walls" block of defs.json. A missing block loads empty: no walls.</summary>
    [Serializable]
    public class WallRules
    {
        /// <summary>Ids of the two pieces in <see cref="pieces"/>.</summary>
        public string wallId, gateId;
        /// <summary>The wall and gate building defs; they join the building list on maps with lanes (Badlands) only.</summary>
        public List<BuildingDef> pieces;
        /// <summary>What entering a wall or a gate costs an enemy's route, per tile (open ground costs 1).</summary>
        public int wallPathCost, gatePathCost;
        /// <summary>Percent of its damage an attacker deals to a wall piece: a creep, a creep with splash, a hero.</summary>
        public int creepDamagePercent, splashCreepDamagePercent, heroDamagePercent;
        /// <summary>A unit inside its town's closed ring takes coverDamagePercent of the damage from an attacker outside it
        /// whose range is at least coverMinRange (milli-tiles).</summary>
        public int coverDamagePercent, coverMinRange;
        /// <summary>Extra range (milli-tiles) of a watchtower with one of its town's wall pieces beside it.</summary>
        public int towerRangeBonus;
        /// <summary>A defending ranged hero inside a closed ring holds at the wall instead of walking out.</summary>
        public bool holdBehindWalls;
        /// <summary>A town counts as open while a free path leads from beside its hall to a tile more than this many tiles
        /// beyond its build zone (the map corner behind a Badlands hall lies outside the zone but inside any ring).</summary>
        public int openMarginTiles;
        /// <summary>The bot walls its town (BotWalls): from botStartTicks, a ring botRingGap tiles out from the hall with
        /// its corner cut by botChamfer, a gate where each lane crosses it and botTowersPerGate watchtowers inside each
        /// gate; it keeps botReserveWood / botReserveGold and places at most botPiecesPerThink pieces per think.</summary>
        public bool botWalls;
        /// <summary>Balance 2: the bot walls only from this hall tier on (0 or 1: from botStartTicks alone).</summary>
        public int botStartTier;
        /// <summary>Balance 2: a bot building this focus walls from botFocusTier instead (the Defensive town walls once its
        /// turrets are up).</summary>
        public string botFocus;
        public int botFocusTier;
        public int botStartTicks, botSafeTiles, botRingGap, botChamfer, botTowersPerGate, botReserveWood, botReserveGold, botPiecesPerThink;
    }

    /// <summary>
    /// Walls and gates (Badlands only). Both are 1x1 buildings: a wall blocks every ground unit, a gate lets its own
    /// side's units, heroes and builder through and stops the enemy; enemies route through either at a cost and break
    /// the piece in their way (the blocker rule). A town can never be sealed without a gate (Placement). Layout rules:
    /// a unit inside its own closed ring takes less damage from ranged attackers outside it; a watchtower beside its own
    /// wall gains range; a defending ranged hero holds at the wall (MovementSystem.HoldBehindWall). Siege: creeps,
    /// splash creeps and heroes deal set percents of their damage to pieces, after the Thunderbird's structure bonus.
    /// The grid and the rings are derived from the buildings and cached by Occupancy.Version: none of it is checksummed.
    /// </summary>
    public static class Walls
    {
        public const byte None = 0, WallPiece = 1, GatePiece = 2;

        /// <summary>Adds the wall and gate defs to the building list for a map with lanes, once (by id).</summary>
        public static void AddPieces(GameDefs d, MapDef map)
        {
            if (d == null || d.walls == null || d.walls.pieces == null || map == null || map.Lanes == null || map.Lanes.Length == 0) return;
            if (d.buildings == null) return;
            foreach (var piece in d.walls.pieces)
                if (piece != null && DefIndex.Building(d, piece.id) < 0) d.buildings.Add(piece);
        }

        /// <summary>Creates the wall grid for a match with lanes whose defs carry the pieces; leaves it null otherwise.</summary>
        internal static void Init(MatchState s, GameDefs d)
        {
            if (s.Map.Lanes.Length == 0 || d.walls == null) return;
            int wall = DefIndex.Building(d, d.walls.wallId), gate = DefIndex.Building(d, d.walls.gateId);
            if (wall < 0 && gate < 0) return;
            s.WallGrid = new WallGrid(s.Map.Width, s.Map.Height, s.Players.Length, wall, gate);
        }

        /// <summary>True when walls exist in this match (a Badlands match with the pieces defined).</summary>
        public static bool Active(MatchState s) { return s.WallGrid != null; }

        /// <summary>Whether the building def is the wall or the gate of this match.</summary>
        public static bool IsPieceDef(MatchState s, int def)
        {
            var g = s.WallGrid;
            return g != null && def >= 0 && (def == g.WallDef || def == g.GateDef);
        }

        public static bool IsGateDef(MatchState s, int def)
        {
            var g = s.WallGrid;
            return g != null && def >= 0 && def == g.GateDef;
        }

        public static int WallDef(MatchState s) { return s.WallGrid != null ? s.WallGrid.WallDef : -1; }

        public static int GateDef(MatchState s) { return s.WallGrid != null ? s.WallGrid.GateDef : -1; }

        /// <summary>None, WallPiece or GatePiece on the tile (sites included).</summary>
        public static byte KindAt(MatchState s, int x, int y)
        {
            var g = Grid(s);
            if (g == null || x < 0 || y < 0 || x >= g.Width || y >= g.Height) return None;
            return g.Kind[y * g.Width + x];
        }

        /// <summary>The owner of the wall piece on the tile, or -1.</summary>
        public static int OwnerAt(MatchState s, int x, int y)
        {
            var g = Grid(s);
            if (g == null || x < 0 || y < 0 || x >= g.Width || y >= g.Height) return -1;
            int i = y * g.Width + x;
            return g.Kind[i] == None ? -1 : g.Owner[i];
        }

        /// <summary>A gate of any owner stands on the tile.</summary>
        public static bool IsGateAt(MatchState s, int x, int y) { return KindAt(s, x, y) == GatePiece; }

        /// <summary>The player's own gate stands on the tile: its units may stand on and walk through it.</summary>
        public static bool IsOwnGate(MatchState s, TilePos t, int owner)
        {
            return owner >= 0 && KindAt(s, t.X, t.Y) == GatePiece && !Sides.Hostile(s, OwnerAt(s, t.X, t.Y), owner);
        }

        /// <summary>A building blocks a unit of this owner on the tile: any building except the owner's own gate.</summary>
        internal static bool BlocksUnit(MatchState s, TilePos t, int owner)
        {
            return s.Occupancy.BuildingAt(t) != 0 && !IsOwnGate(s, t, owner);
        }

        /// <summary>What an enemy's route pays to enter this building's tiles: the piece's cost, else the general rule.</summary>
        internal static int EnemyPathCost(MatchState s, GameDefs d, Building b, int general)
        {
            var g = s.WallGrid;
            if (g == null || d.walls == null) return general;
            // The core game: a wall is as good a way in as a gate, so nobody walks round to one.
            if (b.Def == g.WallDef && d.walls.wallPathCost > 0) return Stream.On(s) ? d.walls.gatePathCost : d.walls.wallPathCost;
            if (b.Def == g.GateDef && d.walls.gatePathCost > 0) return d.walls.gatePathCost;
            return general;
        }

        /// <summary>
        /// Placement rules of the pieces, after the footprint is known free: no pieces without lanes, and none on a tile a
        /// living unit stands on. Ok for every other building.
        /// </summary>
        internal static PlacementResult CheckPlace(MatchState s, GameDefs d, int def, TilePos origin)
        {
            if (d.walls == null || d.walls.pieces == null) return PlacementResult.Ok;
            string id = d.buildings[def].id;
            bool piece = id == d.walls.wallId || id == d.walls.gateId;
            if (!piece) return PlacementResult.Ok;
            if (s.WallGrid == null) return PlacementResult.UnknownBuilding;
            if (Match.UnitOn(s, origin)) return PlacementResult.UnitInTheWay;
            return PlacementResult.Ok;
        }

        // ---- Combat ----

        /// <summary>The damage an attack deals to a building: a wall piece takes the attacker's siege percent.</summary>
        public static int Siege(MatchState s, GameDefs d, Unit attacker, UnitDef def, Building target, int damage)
        {
            if (!IsPieceDef(s, target.Def)) return BuildingCover(s, d, attacker, def, target, damage);
            var r = d.walls;
            int p = attacker.IsHero ? r.heroDamagePercent : def.splashRadius > 0 ? r.splashCreepDamagePercent : r.creepDamagePercent;
            if (p <= 0) return damage;
            return (int)((long)damage * p / 100);
        }

        /// <summary>
        /// The damage an attack deals to a unit: coverDamagePercent of it when the victim is inside its own closed ring (or
        /// on its own gate), the attacker is not, and the attacker's range is at least coverMinRange.
        /// </summary>
        public static int Cover(MatchState s, GameDefs d, Unit attacker, UnitDef def, Unit victim, int damage)
        {
            if (s.WallGrid == null || d.walls.coverDamagePercent <= 0 || def.range < d.walls.coverMinRange) return damage;
            if (victim.Owner < 0 || victim.Owner >= s.Players.Length) return damage;
            if (!FortSystem.CoverOn(s, d, victim.Owner)) return damage; // town-wall round: a Town Wall covers from its coverLevel
            if (!Behind(s, d, victim.Owner, victim.Pos) || Behind(s, d, victim.Owner, attacker.Pos)) return damage;
            return (int)((long)damage * d.walls.coverDamagePercent / 100);
        }

        /// <summary>
        /// Town-wall round: a building of a town whose Town Wall gives cover (FortSystem.coverLevel) takes coverDamagePercent
        /// from a ranged attacker outside the ring when it stands inside. Placed walls (no Town Wall) never cover buildings.
        /// </summary>
        static int BuildingCover(MatchState s, GameDefs d, Unit attacker, UnitDef def, Building target, int damage)
        {
            if (s.WallGrid == null || d.walls.coverDamagePercent <= 0 || def.range < d.walls.coverMinRange) return damage;
            int owner = target.Owner;
            if (owner < 0 || owner >= s.Players.Length || FortSystem.WallLevel(s, owner) == 0 || !FortSystem.CoverOn(s, d, owner)) return damage;
            if (Behind(s, d, owner, attacker.Pos)) return damage;
            // A building's own tiles are never in the fill: it is inside when a free tile beside it is.
            var bd = d.buildings[target.Def];
            for (int y = target.Origin.Y - 1; y <= target.Origin.Y + bd.height; y++)
                for (int x = target.Origin.X - 1; x <= target.Origin.X + bd.width; x++)
                    if (Behind(s, d, owner, Geo.TileCenter(new TilePos(x, y)))) return (int)((long)damage * d.walls.coverDamagePercent / 100);
            return damage;
        }

        /// <summary>Extra range of a watchtower (a tower that is no lane structure) with one of its own wall pieces beside it.</summary>
        public static int TowerRangeBonus(MatchState s, GameDefs d, Building tower)
        {
            if (s.WallGrid == null || d.walls.towerRangeBonus <= 0) return 0;
            var def = d.buildings[tower.Def];
            if (def.laneTier > 0 || IsPieceDef(s, tower.Def)) return 0;
            if (!FortSystem.WalkwayOn(s, d, tower.Owner)) return 0; // town-wall round: a Town Wall's walkway from walkwayLevel
            for (int y = tower.Origin.Y - 1; y <= tower.Origin.Y + def.height; y++)
                for (int x = tower.Origin.X - 1; x <= tower.Origin.X + def.width; x++)
                    if (KindAt(s, x, y) != None && OwnerAt(s, x, y) == tower.Owner) return d.walls.towerRangeBonus;
            return 0;
        }

        // ---- Rings ----

        /// <summary>
        /// Whether the player's town is closed: no open path (free tiles, 4-connected; gates count as closed) leads from
        /// beside its hall to a tile outside its build zone. False without walls.
        /// </summary>
        public static bool Enclosed(MatchState s, GameDefs d, int player)
        {
            return InsideMask(s, d, player) != null;
        }

        /// <summary>
        /// Inside the player's closed ring: the point's tile was reached by the enclosure fill, or holds the player's own
        /// gate. False when the town is open.
        /// </summary>
        public static bool Behind(MatchState s, GameDefs d, int player, Vec2i p)
        {
            var inside = InsideMask(s, d, player);
            if (inside == null) return false;
            int x = p.X / Geo.Tile, y = p.Y / Geo.Tile;
            if (x < 0 || y < 0 || x >= s.Map.Width || y >= s.Map.Height) return false;
            return inside[y * s.Map.Width + x] || IsOwnGate(s, new TilePos(x, y), player);
        }

        /// <summary>Inside tiles beside one of the player's own wall pieces (the firing step), in row-major order; empty when open.</summary>
        public static List<TilePos> Posts(MatchState s, GameDefs d, int player)
        {
            var g = Grid(s);
            if (g == null || player < 0 || player >= g.Posts.Length) return new List<TilePos>();
            InsideMask(s, d, player);
            return g.Posts[player];
        }

        /// <summary>
        /// Whether placing this piece would close the player's town (no open path out of the zone afterwards) while it is
        /// open now. For the placement preview; read-only.
        /// </summary>
        public static bool WouldClose(MatchState s, GameDefs d, int player, TilePos tile)
        {
            if (s.WallGrid == null || player < 0 || player >= s.Players.Length) return false;
            if (Enclosed(s, d, player)) return false;
            return Fill(s, d, player, tile, null);
        }

        // The player's inside mask for the current occupancy, or null when the town is open.
        static bool[] InsideMask(MatchState s, GameDefs d, int player)
        {
            var g = Grid(s);
            if (g == null || player < 0 || player >= g.Inside.Length) return null;
            if (g.InsideVersion[player] == s.Occupancy.Version) return g.Closed[player] ? g.Inside[player] : null;
            if (g.Inside[player] == null) g.Inside[player] = new bool[g.Width * g.Height];
            var mask = g.Inside[player];
            bool closed = Fill(s, d, player, new TilePos(-1, -1), mask);
            g.Closed[player] = closed;
            g.InsideVersion[player] = s.Occupancy.Version;
            var posts = g.Posts[player];
            posts.Clear();
            if (closed)
                for (int y = 0, i = 0; y < g.Height; y++)
                    for (int x = 0; x < g.Width; x++, i++)
                    {
                        if (!mask[i]) continue;
                        bool beside = false;
                        for (int dy = -1; dy <= 1 && !beside; dy++)
                            for (int dx = -1; dx <= 1 && !beside; dx++)
                                beside = (dx != 0 || dy != 0) && KindAt(s, x + dx, y + dy) != None && OwnerAt(s, x + dx, y + dy) == player;
                        if (beside) posts.Add(new TilePos(x, y));
                    }
            return closed ? mask : null;
        }

        // 4-connected fill from the free tiles beside the player's hall over free tiles (with `extra` counted as built
        // on), into mask when given. True when it never reaches a tile outside the build zone.
        static bool Fill(MatchState s, GameDefs d, int player, TilePos extra, bool[] mask)
        {
            var map = s.Map;
            int w = map.Width;
            var g = s.WallGrid;
            var reached = mask ?? g.Scratch;
            Array.Clear(reached, 0, reached.Length);
            var queue = g.Queue;
            int head = 0, tail = 0;
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            var o = map.TownHalls[player];
            for (int y = o.Y - 1; y <= o.Y + hall.height; y++)
                for (int x = o.X - 1; x <= o.X + hall.width; x++)
                {
                    bool ring = x == o.X - 1 || x == o.X + hall.width || y == o.Y - 1 || y == o.Y + hall.height;
                    if (!ring || !Free(s, x, y, extra)) continue;
                    int i = y * w + x;
                    if (reached[i]) continue;
                    reached[i] = true;
                    queue[tail++] = i;
                }
            if (tail == 0) return false;
            var way = WayOut.Of(s, d, player);
            while (head < tail)
            {
                int c = queue[head++];
                int cx = c % w, cy = c / w;
                if (way.At(cx, cy)) return false;
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + Placement.Dx[k], ny = cy + Placement.Dy[k];
                    if (!Free(s, nx, ny, extra)) continue;
                    int n = ny * w + nx;
                    if (reached[n]) continue;
                    reached[n] = true;
                    queue[tail++] = n;
                }
            }
            return true;
        }

        /// <summary>
        /// A tile a path out of the town must reach to count as a way out: outside the build zone and, on a map with
        /// walls, more than walls.openMarginTiles beyond it (tile centre to hall centre).
        /// </summary>
        internal static bool Far(MatchState s, GameDefs d, int player, int x, int y)
        {
            return WayOut.Of(s, d, player).At(x, y);
        }

        /// <summary><see cref="Far"/> for one player, to ask about many tiles.</summary>
        internal struct WayOut
        {
            Placement.Zone zone;
            bool margin;
            Vec2i centre;
            long r2;

            public static WayOut Of(MatchState s, GameDefs d, int player)
            {
                var way = new WayOut { zone = Placement.Zone.Of(s, d, player) };
                if (s.WallGrid == null || d.walls == null) return way;
                long r = (long)((Stream.On(s) ? TownGrowth.MaxRadius(s, d) : TownGrowth.Radius(s, d, player)) + d.walls.openMarginTiles) * Geo.Tile;
                way.margin = true;
                way.centre = Defence.HallCentre(s, d, player);
                way.r2 = r * r;
                return way;
            }

            public bool At(int x, int y)
            {
                if (zone.Contains(x, y)) return false;
                return !margin || Geo.DistSq(Geo.TileCenter(new TilePos(x, y)), centre) > r2;
            }
        }

        static bool Free(MatchState s, int x, int y, TilePos extra)
        {
            if (!s.Map.InBounds(x, y) || (x == extra.X && y == extra.Y)) return false;
            return s.Occupancy.BuildingAt(new TilePos(x, y)) == 0;
        }

        // The match's grid, refreshed from the buildings when the occupancy has changed; null without walls.
        static WallGrid Grid(MatchState s)
        {
            var g = s.WallGrid;
            if (g == null) return null;
            if (g.Version == s.Occupancy.Version) return g;
            Array.Clear(g.Kind, 0, g.Kind.Length);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                byte kind = b.Def == g.WallDef ? WallPiece : b.Def == g.GateDef ? GatePiece : None;
                if (kind == None) continue;
                int x = b.Origin.X, y = b.Origin.Y;
                if (x < 0 || y < 0 || x >= g.Width || y >= g.Height) continue;
                if (s.Occupancy.BuildingAt(b.Origin) != b.Id) continue;
                g.Kind[y * g.Width + x] = kind;
                g.Owner[y * g.Width + x] = (sbyte)b.Owner;
            }
            g.Version = s.Occupancy.Version;
            return g;
        }
    }

    /// <summary>
    /// Where the wall pieces stand and which tiles each town's closed ring holds, rebuilt from the buildings when
    /// Occupancy.Version changes. Derived from checksummed state, so it is left out of the checksum.
    /// </summary>
    internal sealed class WallGrid
    {
        public readonly int Width, Height, WallDef, GateDef;
        public int Version = -1;
        public readonly byte[] Kind;
        public readonly sbyte[] Owner;
        public readonly bool[][] Inside;
        public readonly bool[] Closed;
        public readonly int[] InsideVersion;
        public readonly List<TilePos>[] Posts;
        public readonly bool[] Scratch;
        public readonly int[] Queue;

        public WallGrid(int width, int height, int players, int wallDef, int gateDef)
        {
            Width = width; Height = height; WallDef = wallDef; GateDef = gateDef;
            Kind = new byte[width * height];
            Owner = new sbyte[width * height];
            Inside = new bool[players][];
            Closed = new bool[players];
            InsideVersion = new int[players];
            Posts = new List<TilePos>[players];
            for (int i = 0; i < players; i++) { InsideVersion[i] = -1; Posts[i] = new List<TilePos>(); }
            Scratch = new bool[width * height];
            Queue = new int[width * height];
        }
    }
}
