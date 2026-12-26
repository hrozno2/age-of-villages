using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What a bot does with walls. Default: Ring on a map with walls when defs walls.botWalls is set, else Off. Ring
    /// builds the standard wall plan; Spend puts the same wood and gold into the town instead (see BotWalls).
    /// </summary>
    public enum BotWallMode : byte { Default, Off, Ring, Spend }

    /// <summary>
    /// The bot's Town Wall (town-wall round). Ring: it buys the Town Wall (FortSystem) from fort.botWallStartTicks, a town
    /// building the fort.botFocus focus at any hall tier and any other once its hall reaches fort.botOtherTier, and
    /// upgrades it to fort.botFocusLevel (that focus) or keeps level 1; it repairs once a fifth of the ring's health is
    /// gone. It keeps fort.botWallReserveWood / Gold in stock. Default: the botFocus town always walls, any other only
    /// when its roll (from the bot's seed) is under fort.botOtherPercent. Spend: from the same tick it banks the price
    /// and spends it on watchtower upgrades and military levels instead (see <see cref="SpendThink"/>). Commands only.
    /// The standard ring (<see cref="StandardPlan"/>) is the one the Town Wall raises.
    /// </summary>
    public sealed class BotWalls
    {
        /// <summary>Set by the harness to force a mode; Default follows the defs.</summary>
        public BotWallMode Mode;

        /// <summary>Balance 2: the focus the bot builds (set by BotController each think), null for the generic way.</summary>
        public string Focus;

        /// <summary>0..99 from the bot's seed: under fort.botOtherPercent, a town without the wall focus walls too.</summary>
        public int Roll;

        struct Piece { [SaveDef(DefList.Building)] public int Def; public TilePos At; }

        List<Piece> plan;
        int planWood, planGold, spentWood, spentGold;
        bool budgeted;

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
            if (!FortSystem.Active(s, d) || d.walls == null) return BotWallMode.Off;
            if (Mode != BotWallMode.Default) return Mode;
            if (!d.walls.botWalls) return BotWallMode.Off;
            return WallFocus(d) || Roll < d.fort.botOtherPercent ? BotWallMode.Ring : BotWallMode.Off;
        }

        /// <summary>What a bot that will wall its town keeps in stock for the first wall while it has none.</summary>
        internal TechPrice Saving(MatchState s, GameDefs d, int player)
        {
            if (ModeIn(s, d) != BotWallMode.Ring || s.Tick < d.fort.botWallStartTicks || FortSystem.Side(s, player).Level > 0) return default;
            if (!WallFocus(d) && TownTech.HallTier(s, player) < d.fort.botOtherTier) return default;
            var price = FortSystem.LevelPrice(d, 1);
            return new TechPrice { Wood = price.Wood + d.fort.botWallReserveWood, Gold = price.Gold + d.fort.botWallReserveGold };
        }

        bool WallFocus(GameDefs d) { return !string.IsNullOrEmpty(Focus) && Focus == d.fort.botFocus; }

        /// <summary>The Town Wall level this bot builds up to.</summary>
        public int TargetLevel(GameDefs d) { return WallFocus(d) ? d.fort.botFocusLevel : 1; }

        public void Think(int player, Match m, List<Command> output)
        {
            var s = m.State;
            var d = m.Defs;
            var mode = ModeIn(s, d);
            if (mode == BotWallMode.Off || s.Tick < d.fort.botWallStartTicks) return;
            if (!WallFocus(d) && TownTech.HallTier(s, player) < d.fort.botOtherTier) return;
            if (mode == BotWallMode.Spend)
            {
                if (!budgeted)
                {
                    budgeted = true;
                    for (int l = 1; l <= TargetLevel(d); l++) { var lp = FortSystem.LevelPrice(d, l); planWood += lp.Wood; planGold += lp.Gold; }
                }
                SpendThink(s, d, player, output);
                return;
            }
            var f = FortSystem.Side(s, player);
            var p = s.Players[player];
            long wood = p.Wood - d.fort.botWallReserveWood * 1000L, gold = p.Gold - d.fort.botWallReserveGold * 1000L;
            if (f.Level == 0)
            {
                var price = FortSystem.LevelPrice(d, 1);
                if (FortSystem.CheckBuy(s, d, player) == FortResult.Ok && wood >= price.Wood * 1000L && gold >= price.Gold * 1000L)
                    output.Add(new BuyTownWall { Player = player });
                return;
            }
            if (f.Level < TargetLevel(d) && FortSystem.CheckUpgrade(s, d, player) == FortResult.Ok)
            {
                var price = FortSystem.LevelPrice(d, f.Level + 1);
                if (wood >= price.Wood * 1000L && gold >= price.Gold * 1000L) { output.Add(new UpgradeTownWall { Player = player }); return; }
            }
            if (f.Raise >= f.Ring.Count && f.Ring.Count > 0)
            {
                long full = (long)f.Ring.Count * FortSystem.SectionHp(d, f.Level);
                if (FortSystem.Missing(s, d, player, f) * 5 < full) return;
                var price = FortSystem.RepairPrice(s, d, player);
                if (FortSystem.CheckRepair(s, d, player) == FortResult.Ok && wood >= price.Wood * 1000L && gold >= price.Gold * 1000L)
                    output.Add(new RepairTownWall { Player = player });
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

        static bool Fits(PlayerState p, TechPrice price, int wood, int gold)
        {
            return price.Wood <= wood + 20 && price.Gold <= gold + 20 && p.Wood >= price.Wood * 1000L && p.Gold >= price.Gold * 1000L;
        }

        /// <summary>The standard plan for the player as it would be made now: (building def, tile) in placement order.</summary>
        public static List<KeyValuePair<int, TilePos>> StandardPlan(MatchState s, GameDefs d, int player)
        {
            var list = new List<KeyValuePair<int, TilePos>>();
            if (!Walls.Active(s) || d.walls == null) return list;
            foreach (var p in MakePlan(s, d, player, d.walls.botRingGap, d.walls.botChamfer, 0, true, out _, out _)) list.Add(new KeyValuePair<int, TilePos>(p.Def, p.At));
            return list;
        }

        /// <summary>
        /// Wall-edge round: the Town Wall's preset outline for the player (FortSystem raises it): the ring fort.wallGap
        /// tiles out from the hall with its corner cut by fort.wallChamfer, straight through forest (the view keeps the
        /// line clear of trees), a gate where each lane crosses it and one
        /// toward each of the town's resource points of tier 1 to fort.wallRoadGateTier (the roads out to the near
        /// holdings). Ring tiles in placement order (gates first, then walls nearest a gate) with their gate flags.
        /// Empty off Badlands or without the fort block.
        /// </summary>
        public static List<KeyValuePair<TilePos, bool>> TownWallOutline(MatchState s, GameDefs d, int player)
        {
            return TownWallOutline(s, d, player, TownGrowth.WallStep(s, d, player));
        }

        /// <summary>Land round: the same line for a town of this hall tier, as many tiles further out as its ground grew.</summary>
        public static List<KeyValuePair<TilePos, bool>> TownWallOutline(MatchState s, GameDefs d, int player, int tier)
        {
            var list = new List<KeyValuePair<TilePos, bool>>();
            if (!FortSystem.Active(s, d)) return list;
            int gap = (d.fort.wallGap > 0 ? d.fort.wallGap : d.walls.botRingGap) + TownGrowth.Reach(s, d, tier);
            int chamfer = d.fort.wallChamfer > 0 ? d.fort.wallChamfer : d.walls.botChamfer;
            int gate = Walls.GateDef(s);
            foreach (var p in MakePlan(s, d, player, gap, chamfer, d.fort.wallRoadGateTier, false, out _, out _, true))
                if (Walls.IsPieceDef(s, p.Def)) list.Add(new KeyValuePair<TilePos, bool>(p.At, p.Def == gate));
            return list;
        }

        /// <summary>The plan for this player: gates, walls by distance to the nearest gate, then towers (when asked).
        /// roadTier above 0 adds a gate toward each of the player's resource points of tier 1 to roadTier.</summary>
        static List<Piece> MakePlan(MatchState s, GameDefs d, int player, int gap, int chamfer, int roadTier, bool towers, out int wood, out int gold, bool straight = false)
        {
            var map = s.Map;
            var r = d.walls;
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            var o = map.TownHalls[player];
            // The side frame: player 0's own coordinates; player 1's turned half a circle, so both lay out the same ring
            // (a town in another corner is flipped on the axis it is far along).
            bool farX = o.X * 2 + hall.width > map.Width, farY = o.Y * 2 + hall.height > map.Height;
            int lowX = farX ? map.Width - o.X - hall.width : o.X, lowY = farY ? map.Height - o.Y - hall.height : o.Y;
            int lx = lowX + hall.width - 1 + gap, ly = lowY + hall.height - 1 + gap, c = chamfer;

            var ring = new List<TilePos>();
            // Forest cannot be built on but lets units through, so each leg steps around it: per tile the nearest
            // non-forest offset across the leg (inward first), joined to the previous one so the line stays closed.
            int prev = 0;
            bool middle = SeatSystem.Active(s) && lowX > lx - lowX + c && lowY > ly - lowY + c; // a town away from the edges
            if (middle) { FullRing(ring, o.X + hall.width / 2, o.Y + hall.height / 2, hall.width / 2 + gap, c); farX = farY = false; }
            for (int x = 0; x <= lx - c && !middle; x++)
            {
                int off = straight ? 0 : Around(map, farX, farY, x, ly, false, lowY + hall.height);
                for (int k = System.Math.Min(prev, off); k <= System.Math.Max(prev, off); k++)
                {
                    if (prev != off && x > 0) AddUnique(ring, new TilePos(x - 1, ly + k)); // the join, on both columns
                    AddUnique(ring, new TilePos(x, ly + k));
                }
                prev = off;
            }
            for (int k = 1; k < c && !middle; k++) AddUnique(ring, new TilePos(lx - c + k, ly - k));
            prev = 0;
            for (int y = ly - c; y >= 0 && !middle; y--)
            {
                int off = straight ? 0 : Around(map, farX, farY, lx, y, true, lowX + hall.width);
                for (int k = System.Math.Min(prev, off); k <= System.Math.Max(prev, off); k++)
                {
                    if (prev != off) AddUnique(ring, new TilePos(lx + k, y + 1)); // the join, on both rows
                    AddUnique(ring, new TilePos(lx + k, y));
                }
                prev = off;
            }
            for (int i = 0; i < ring.Count; i++) ring[i] = new TilePos(farX ? map.Width - 1 - ring[i].X : ring[i].X, farY ? map.Height - 1 - ring[i].Y : ring[i].Y);
            var inside = straight && Stream.On(s) ? RoundSpots(s, d, player, ring) : null;

            int wallDef = Walls.WallDef(s), gateDef = Walls.GateDef(s), towerDef = DefIndex.Building(d, "watchtower");
            var gates = new List<int>();
            for (int lane = 0; lane < map.Lanes.Length; lane++)
            {
                if (!Lanes.Ends(s, lane, player)) continue;
                int best = -1;
                long bestDist = long.MaxValue;
                for (int i = 0; i < ring.Count; i++)
                {
                    long dist = LaneDistSq(map.Lanes[lane].Waypoints, ring[i]);
                    if (dist < bestDist) { bestDist = dist; best = i; }
                }
                if (best >= 0 && !gates.Contains(best)) gates.Add(best);
            }
            // Wall-edge round: a gate on the road out to each near holding (the ring tile nearest the point).
            if (roadTier > 0 && map.ResourcePoints != null)
            {
                var own = Defence.HallCentre(s, d, player);
                var other = Defence.HallCentre(s, d, Sides.Rival(s, player));
                foreach (var rp in map.ResourcePoints)
                {
                    if (rp.Tier < 1 || rp.Tier > roadTier || (inside != null && inside[rp.Pos.Y * map.Width + rp.Pos.X])) continue; // no road out to a spot within the wall
                    var at = Geo.TileCenter(rp.Pos);
                    if (Geo.DistSq(at, own) >= Geo.DistSq(at, other)) continue;
                    int best = -1;
                    long bestDist = long.MaxValue;
                    for (int i = 0; i < ring.Count; i++)
                    {
                        long ex = ring[i].X - rp.Pos.X, ey = ring[i].Y - rp.Pos.Y;
                        if (ex * ex + ey * ey < bestDist) { bestDist = ex * ex + ey * ey; best = i; }
                    }
                    if (best >= 0 && !gates.Contains(best)) gates.Add(best);
                }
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

            if (towers && towerDef >= 0)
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

        // The core game: the wall goes round a gathering spot, never through it. A spot whose middle is inside or on the line
        // lies wholly inside, any other wholly outside; the line then runs along the edge of what is inside. Returns the tiles inside.
        static bool[] RoundSpots(MatchState s, GameDefs d, int player, List<TilePos> ring)
        {
            var map = s.Map;
            int w = map.Width, r = d.gather.claimRadius;
            var line = new HashSet<int>();
            foreach (var t in ring) line.Add(t.Y * w + t.X);
            var inside = FortSystem.Within(map, map.TownHalls[player], line);
            var spots = map.ResourcePoints ?? new ResourcePoint[0];
            var within = System.Array.ConvertAll(spots, p => inside[p.Pos.Y * w + p.Pos.X] || line.Contains(p.Pos.Y * w + p.Pos.X));
            for (int i = 0; i < spots.Length; i++) if (!within[i]) Fill(map, inside, spots[i].Pos, r + 1, false); // one more: the line itself passes on the town's side
            for (int i = 0; i < spots.Length; i++) if (within[i]) Fill(map, inside, spots[i].Pos, r, true);
            var outside = new bool[inside.Length];
            for (int i = 0; i < spots.Length; i++) if (!within[i]) Fill(map, outside, spots[i].Pos, r, true);
            ring.Clear();
            bool far = Land.SideOf(s, d, player) < 0; // both towns list their line alike
            for (int k = 0; k < inside.Length; k++)
            {
                int i = far ? inside.Length - 1 - k : k, x = i % w;
                if (inside[i]) continue;
                // Corners too, so every section touches the next along an edge; but not a corner that lies on a spot outside.
                bool beside = false;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++) beside |= (dx == 0 || dy == 0 || !outside[i]) && map.InBounds(x + dx, i / w + dy) && inside[i + dy * w + dx];
                if (beside) ring.Add(new TilePos(x, i / w));
            }
            return inside;
        }

        static void Fill(MapDef map, bool[] tiles, TilePos at, int r, bool value)
        {
            for (int y = System.Math.Max(0, at.Y - r); y <= System.Math.Min(map.Height - 1, at.Y + r); y++)
                for (int x = System.Math.Max(0, at.X - r); x <= System.Math.Min(map.Width - 1, at.X + r); x++) tiles[y * map.Width + x] = value;
        }

        // The whole ring round a town away from the map's edges: a square of half-width r with its corners cut by c, walked
        // round once from the middle of its lower side.
        static void FullRing(List<TilePos> ring, int cx, int cy, int r, int c)
        {
            for (int x = -(r - c); x <= r - c; x++) AddUnique(ring, new TilePos(cx + x, cy - r));
            for (int k = 1; k < c; k++) AddUnique(ring, new TilePos(cx + r - c + k, cy - r + k));
            for (int y = -(r - c); y <= r - c; y++) AddUnique(ring, new TilePos(cx + r, cy + y));
            for (int k = 1; k < c; k++) AddUnique(ring, new TilePos(cx + r - k, cy + r - c + k));
            for (int x = r - c; x >= -(r - c); x--) AddUnique(ring, new TilePos(cx + x, cy + r));
            for (int k = 1; k < c; k++) AddUnique(ring, new TilePos(cx - r + c - k, cy + r - k));
            for (int y = r - c; y >= -(r - c); y--) AddUnique(ring, new TilePos(cx - r, cy + y));
            for (int k = 1; k < c; k++) AddUnique(ring, new TilePos(cx - r + k, cy - r + c - k));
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
        static int Around(MapDef map, bool farX, bool farY, int fx, int fy, bool vertical, int hallEdge)
        {
            for (int k = 0; k <= 6; k++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int off = k * sign;
                    int x = vertical ? fx + off : fx, y = vertical ? fy : fy + off;
                    if ((vertical ? x : y) <= hallEdge) continue;
                    int mx = farX ? map.Width - 1 - x : x, my = farY ? map.Height - 1 - y : y;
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
