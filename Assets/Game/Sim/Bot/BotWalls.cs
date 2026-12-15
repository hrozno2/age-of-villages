using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What a bot does with walls. Default: Ring on a map with walls when defs walls.botWalls is set, else Off. Ring
    /// builds the standard wall plan; Spend puts the same wood and gold into the town instead (see BotWalls).
    /// </summary>
    public enum BotWallMode : byte { Default, Off, Ring, Spend }

    /// <summary>
    /// The bot's town wall (walls round). Ring: from walls.botStartTicks, while its builder has nothing queued, it places up to walls.botPiecesPerThink pieces of its plan it can afford above the
    /// reserve and with no enemy within walls.botSafeTiles of it, in plan order: a gate where each lane crosses the ring, the wall pieces nearest the gates first, then
    /// walls.botTowersPerGate watchtowers inside each gate beside the wall. A piece destroyed later is placed again the
    /// same way. The ring runs walls.botRingGap tiles out from the hall's far edges, square to the map edges behind the
    /// hall, with the corner toward the map centre cut by walls.botChamfer tiles; both seats lay it out mirrored.
    /// Spend: from the same tick, it banks the plan's price and spends it on watchtower upgrades and military levels
    /// (see <see cref="SpendThink"/>), the trade a walled town gives up. Commands only; it never writes the state.
    /// </summary>
    public sealed class BotWalls
    {
        /// <summary>Set by the harness to force a mode; Default follows the defs.</summary>
        public BotWallMode Mode;

        /// <summary>Balance 2: the focus the bot builds (set by BotController each think), null for the generic way.</summary>
        public string Focus;

        struct Piece { public int Def; public TilePos At; }

        List<Piece> plan;
        int planWood, planGold, spentWood, spentGold;

        /// <summary>The tiles of the plan, in placement order (for tests and the view); empty before the first think.</summary>
        public List<TilePos> PlanTiles()
        {
            var list = new List<TilePos>();
            if (plan != null) foreach (var p in plan) list.Add(p.At);
            return list;
        }

        /// <summary>The mode this bot plays in this match.</summary>
        public BotWallMode ModeIn(MatchState s, GameDefs d)
        {
            if (!Walls.Active(s) || d.walls == null) return BotWallMode.Off;
            if (Mode != BotWallMode.Default) return Mode;
            return d.walls.botWalls ? BotWallMode.Ring : BotWallMode.Off;
        }

        public void Think(int player, Match m, List<Command> output)
        {
            var s = m.State;
            var d = m.Defs;
            var mode = ModeIn(s, d);
            if (mode == BotWallMode.Off || s.Tick < d.walls.botStartTicks) return;
            // Balance 2: the town walls (or banks the ring's price, on Spend) only once its hall reaches botStartTier, so
            // the ring's wood does not come out of the opening's houses and camps.
            int tier = !string.IsNullOrEmpty(Focus) && Focus == d.walls.botFocus ? d.walls.botFocusTier : d.walls.botStartTier;
            if (TownTech.HallTier(s, player) < tier) return;
            if (plan == null) plan = MakePlan(s, d, player, out planWood, out planGold);
            if (mode == BotWallMode.Spend) { SpendThink(s, d, player, output); return; }
            if (s.Builders[player].Queue.Count > 0) return;
            var p = s.Players[player];
            long wood = p.Wood, gold = p.Gold;
            int placed = 0;
            foreach (var piece in plan)
            {
                if (placed >= d.walls.botPiecesPerThink) break;
                if (s.Occupancy.BuildingAt(piece.At) != 0) continue; // built, or another building closes the tile
                if (EnemyNear(s, player, piece.At, d.walls.botSafeTiles)) continue;
                var b = d.buildings[piece.Def];
                if (wood < (b.costWood + d.walls.botReserveWood) * 1000L || gold < (b.costGold + d.walls.botReserveGold) * 1000L) break;
                if (Placement.Validate(s, d, player, piece.Def, piece.At) != PlacementResult.Ok) continue;
                output.Add(new PlaceBuilding { Player = player, Def = piece.Def, Origin = piece.At });
                wood -= b.costWood * 1000L; gold -= b.costGold * 1000L;
                placed++;
                // Validate sees the state before these commands, so place only pieces that cannot conflict: one gate a
                // think (a later wall must not count it as open yet), and nothing after it.
                if (piece.Def == Walls.GateDef(s)) break;
            }
        }

        // The Spend arm: the plan's wood and gold, banked from botStartTicks, go to the first of: upgrading a complete
        // watchtower (gatling, then sharpshooter), a level on a military building, the next hall tier; each only when
        // the purchase fits in what is left of the budget and the stock.
        void SpendThink(MatchState s, GameDefs d, int player, List<Command> output)
        {
            var p = s.Players[player];
            int wood = planWood - spentWood, gold = planGold - spentGold;
            if (wood <= 0 && gold <= 0) return;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete || d.buildings[b.Def].id != "watchtower") continue;
                foreach (var up in new[] { "gatlingtower", "sharpshootertower" })
                {
                    int to = DefIndex.Building(d, up);
                    if (to < 0 || TownTech.CheckUpgrade(s, d, player, b.Id, to) != TechResult.Ok) continue;
                    var price = TownTech.UpgradePrice(d, to);
                    if (!Fits(p, price, wood, gold)) continue;
                    output.Add(new UpgradeTower { Player = player, BuildingId = b.Id, Into = to });
                    spentWood += price.Wood; spentGold += price.Gold;
                    return;
                }
            }
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete || string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit)) continue;
                if (TownTech.CheckLevel(s, d, player, b.Id) != TechResult.Ok) continue;
                var price = TownTech.LevelPrice(d, b.Def, TownTech.Level(s, b) + 1);
                if (!Fits(p, price, wood, gold)) continue;
                output.Add(new BuyLevel { Player = player, BuildingId = b.Id });
                spentWood += price.Wood; spentGold += price.Gold;
                return;
            }
            // The next hall tier, counted against the wood budget only: wood is what a ring costs, and bot towns sit on
            // unspent gold (the plan's gold alone never reaches a tier's price).
            if (TownTech.CheckTier(s, d, player) == TechResult.Ok)
            {
                var price = TownTech.TierPrice(d, TownTech.HallTier(s, player) + 1);
                if (price.Wood <= wood + 20 && p.Wood >= price.Wood * 1000L && p.Gold >= price.Gold * 1000L)
                {
                    output.Add(new BuyHallTier { Player = player });
                    spentWood += price.Wood; spentGold += price.Gold;
                }
            }
        }

        // A living enemy unit (neutral monsters aside) within this many tiles of the tile's centre.
        static bool EnemyNear(MatchState s, int player, TilePos t, int tiles)
        {
            long r = (long)tiles * Geo.Tile;
            var c = Geo.TileCenter(t);
            foreach (var u in s.Units)
                if (u.Owner != player && u.Owner != Camps.Neutral && u.Hp > 0 && Geo.DistSq(u.Pos, c) <= r * r) return true;
            return false;
        }

        static bool Fits(PlayerState p, TechPrice price, int wood, int gold)
        {
            return price.Wood <= wood + 20 && price.Gold <= gold + 20 && p.Wood >= price.Wood * 1000L && p.Gold >= price.Gold * 1000L;
        }

        /// <summary>The standard plan for the player as it would be made now: (building def, tile) in placement order.</summary>
        public static List<KeyValuePair<int, TilePos>> StandardPlan(MatchState s, GameDefs d, int player)
        {
            var list = new List<KeyValuePair<int, TilePos>>();
            if (!Walls.Active(s) || d.walls == null) return list;
            foreach (var p in MakePlan(s, d, player, out _, out _)) list.Add(new KeyValuePair<int, TilePos>(p.Def, p.At));
            return list;
        }

        /// <summary>The standard plan for this player: gates, walls by distance to the nearest gate, then towers.</summary>
        static List<Piece> MakePlan(MatchState s, GameDefs d, int player, out int wood, out int gold)
        {
            var map = s.Map;
            var r = d.walls;
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            var o = map.TownHalls[player];
            // The side frame: player 0's own coordinates; player 1's turned half a circle, so both lay out the same ring.
            bool far = o.X * 2 + hall.width > map.Width;
            int lowX = far ? map.Width - o.X - hall.width : o.X, lowY = far ? map.Height - o.Y - hall.height : o.Y;
            int lx = lowX + hall.width - 1 + r.botRingGap, ly = lowY + hall.height - 1 + r.botRingGap, c = r.botChamfer;

            var ring = new List<TilePos>();
            // Forest cannot be built on but lets units through, so each leg steps around it: per tile the nearest
            // non-forest offset across the leg (inward first), joined to the previous one so the line stays closed.
            int prev = 0;
            for (int x = 0; x <= lx - c; x++)
            {
                int off = Around(map, far, x, ly, false, lowY + hall.height);
                for (int k = System.Math.Min(prev, off); k <= System.Math.Max(prev, off); k++)
                {
                    if (prev != off && x > 0) AddUnique(ring, new TilePos(x - 1, ly + k)); // the join, on both columns
                    AddUnique(ring, new TilePos(x, ly + k));
                }
                prev = off;
            }
            for (int k = 1; k < c; k++) AddUnique(ring, new TilePos(lx - c + k, ly - k));
            prev = 0;
            for (int y = ly - c; y >= 0; y--)
            {
                int off = Around(map, far, lx, y, true, lowX + hall.width);
                for (int k = System.Math.Min(prev, off); k <= System.Math.Max(prev, off); k++)
                {
                    if (prev != off) AddUnique(ring, new TilePos(lx + k, y + 1)); // the join, on both rows
                    AddUnique(ring, new TilePos(lx + k, y));
                }
                prev = off;
            }
            for (int i = 0; i < ring.Count; i++) ring[i] = far ? new TilePos(map.Width - 1 - ring[i].X, map.Height - 1 - ring[i].Y) : ring[i];

            int wallDef = Walls.WallDef(s), gateDef = Walls.GateDef(s), towerDef = DefIndex.Building(d, "watchtower");
            var gates = new List<int>();
            for (int lane = 0; lane < map.Lanes.Length; lane++)
            {
                int best = -1;
                long bestDist = long.MaxValue;
                for (int i = 0; i < ring.Count; i++)
                {
                    long dist = LaneDistSq(map.Lanes[lane].Waypoints, ring[i]);
                    if (dist < bestDist) { bestDist = dist; best = i; }
                }
                if (best >= 0 && !gates.Contains(best)) gates.Add(best);
            }

            var plan = new List<Piece>();
            foreach (int g in gates) plan.Add(new Piece { Def = gateDef, At = ring[g] });
            var walls = new List<int>();
            for (int i = 0; i < ring.Count; i++) if (!gates.Contains(i)) walls.Add(i);
            // Nearest a gate first (Chebyshev), then ring order: a stable insertion sort keeps it deterministic.
            var key = new int[ring.Count];
            for (int i = 0; i < ring.Count; i++)
            {
                key[i] = int.MaxValue;
                foreach (int g in gates) key[i] = System.Math.Min(key[i], Cheb(ring[i], ring[g]));
            }
            for (int i = 1; i < walls.Count; i++)
                for (int j = i; j > 0 && key[walls[j]] < key[walls[j - 1]]; j--) { int t = walls[j]; walls[j] = walls[j - 1]; walls[j - 1] = t; }
            foreach (int w in walls) plan.Add(new Piece { Def = wallDef, At = ring[w] });

            if (towerDef >= 0)
                foreach (int g in gates)
                    for (int n = 0; n < r.botTowersPerGate; n++)
                    {
                        var spot = TowerSpot(s, d, player, ring, ring[g], plan);
                        if (spot.X >= 0) plan.Add(new Piece { Def = towerDef, At = spot });
                    }

            wood = 0; gold = 0;
            foreach (var p in plan) { wood += d.buildings[p.Def].costWood; gold += d.buildings[p.Def].costGold; }
            return plan;
        }

        // An inside tile beside the ring, two tiles (Chebyshev) from the gate, not on the ring, the plan or a building, nor
        // straight in front of the gate; nearest the hall centre, then first in row-major order. (-1, -1) for none.
        static TilePos TowerSpot(MatchState s, GameDefs d, int player, List<TilePos> ring, TilePos gate, List<Piece> plan)
        {
            var centre = Defence.HallCentre(s, d, player);
            long gateDist = Geo.DistSq(Geo.TileCenter(gate), centre);
            var best = new TilePos(-1, -1);
            long bestDist = long.MaxValue;
            for (int y = gate.Y - 2; y <= gate.Y + 2; y++)
                for (int x = gate.X - 2; x <= gate.X + 2; x++)
                {
                    var t = new TilePos(x, y);
                    if (Cheb(t, gate) != 2 || !s.Map.InBounds(x, y) || s.Map.At(x, y) == Terrain.Forest) continue;
                    if (s.Occupancy.BuildingAt(t) != 0 || Contains(ring, t) || InPlan(plan, t)) continue;
                    if (x == gate.X || y == gate.Y) continue;
                    long dist = Geo.DistSq(Geo.TileCenter(t), centre);
                    if (dist >= gateDist || !Placement.InZone(s, d, player, t)) continue; // inside: nearer the hall than the gate
                    bool beside = false;
                    for (int k = 0; k < ring.Count && !beside; k++) beside = Cheb(ring[k], t) == 1;
                    if (!beside) continue;
                    if (dist < bestDist) { bestDist = dist; best = t; }
                }
            return best;
        }

        // Squared distance from the tile to the lane's line, sampled tile by tile along each segment.
        static long LaneDistSq(TilePos[] w, TilePos t)
        {
            long best = long.MaxValue;
            if (w == null) return best;
            for (int k = 0; k + 1 < w.Length; k++)
            {
                int dx = w[k + 1].X - w[k].X, dy = w[k + 1].Y - w[k].Y;
                int steps = System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy));
                for (int i = 0; i <= steps; i++)
                {
                    long px = w[k].X + (steps == 0 ? 0 : (long)dx * i / steps), py = w[k].Y + (steps == 0 ? 0 : (long)dy * i / steps);
                    long ex = px - t.X, ey = py - t.Y;
                    best = System.Math.Min(best, ex * ex + ey * ey);
                }
            }
            return best;
        }

        // The offset across a ring leg (negative is toward the hall) of the nearest non-forest tile to the side-frame
        // tile (fx, fy), within 6 tiles, inward first, never nearer the hall than one tile beyond `hallEdge`; 0 for none.
        static int Around(MapDef map, bool far, int fx, int fy, bool vertical, int hallEdge)
        {
            for (int k = 0; k <= 6; k++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int off = k * sign;
                    int x = vertical ? fx + off : fx, y = vertical ? fy : fy + off;
                    if ((vertical ? x : y) <= hallEdge) continue;
                    int mx = far ? map.Width - 1 - x : x, my = far ? map.Height - 1 - y : y;
                    if (!map.InBounds(mx, my)) continue;
                    if (map.At(mx, my) != Terrain.Forest) return off;
                    if (k == 0) break;
                }
            return 0;
        }

        static int Cheb(TilePos a, TilePos b) { return System.Math.Max(System.Math.Abs(a.X - b.X), System.Math.Abs(a.Y - b.Y)); }

        static void AddUnique(List<TilePos> list, TilePos t) { if (!Contains(list, t)) list.Add(t); }

        static bool Contains(List<TilePos> list, TilePos t)
        {
            foreach (var p in list) if (p.X == t.X && p.Y == t.Y) return true;
            return false;
        }

        static bool InPlan(List<Piece> plan, TilePos t)
        {
            foreach (var p in plan) if (p.At.X == t.X && p.At.Y == t.Y) return true;
            return false;
        }
    }
}
