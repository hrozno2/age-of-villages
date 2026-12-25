using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The bot builder's gathering on a map with resource points (gathering round). Reads the state only.</summary>
    public static class BotGathering
    {
        /// <summary>Whether the bot's builder has enough in hand: one job, in the core game three, so a rich town keeps building.</summary>
        internal static bool Busy(MatchState s, int player) { return s.Builders[player].Queue.Count > (Stream.On(s) ? 2 : 0); }

        /// <summary>How many of the bot's people have neither work nor an open place in a camp that stands or goes up.</summary>
        internal static int Idle(MatchState s, GameDefs d, int player)
        {
            int idle = EconomySystem.FreeWorkers(s, d, player);
            foreach (var b in s.Buildings)
            {
                if (b.Owner != player || !Gathering.IsCamp(d, b.Def) || Land.Idle(s, d, b)) continue; // land round: a camp at a spent site is no camp
                if (Land.Lean(s, d, b)) idle += b.Assigned; // its people would rather work elsewhere
                else idle -= d.buildings[b.Def].workers - (b.Complete ? b.Assigned : 0);
            }
            return idle;
        }

        // On a map with resource points, before the build order: a camp for any resource it has none of (while the builder
        // has other jobs, once there are more people than places in its camps); then, one at a time so that the town grows
        // too, a Depot by a camp whose nearest drop-off is further than gather.botDepotTiles, or another camp once
        // gather.botFreeWorkers people stand idle with no camp place for them. The resource is food while food is
        // short, else whichever of wood and gold comes in slower; the point is the nearest free one not in the enemy
        // base, from the hall. True when it placed something, or is saving up for a first camp (the build order waits).
        public static bool Think(MatchState s, GameDefs d, int player, int foodMarginPercent, List<Command> output)
        {
            if (Stream.On(s) && (d.houseRules.stream.zz & 16) != 0) return ZzThink(s, d, player, foodMarginPercent, output);
            if (!Gathering.Active(s, d) || Busy(s, player)) return false;
            var r = d.gather;
            var p = s.Players[player];
            var count = new int[4];
            int places = 0;
            bool inHand = false;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != player || !Gathering.IsGatherBuilding(d, b.Def)) continue;
                if (!b.Complete) inHand = true;
                if (Gathering.IsDepot(d, b.Def) || Land.Idle(s, d, b)) continue; // land round: a camp at a spent site is no camp
                count[(int)Gathering.CampResource(d, b.Def)]++;
                places += d.buildings[b.Def].workers;
            }
            for (int k = 1; k <= 3; k++)
                if (count[k] == 0 && (p.Population > places || s.Builders[player].Queue.Count == 0))
                {
                    int def = CampDef(d, (Resource)k);
                    if (def < 0) continue;
                    if (!Affords(p, d.buildings[def])) return true;
                    if (Claim(s, d, player, def, (Resource)k, output)) return true;
                }

            if (inHand) return false;
            if (Depot(s, d, player, output)) return true;

            if (Idle(s, d, player) < r.botFreeWorkers) return false;
            int house = DefIndex.Building(d, BotBuildOrders.House);
            int mouths = house >= 0 ? d.buildings[house].housing : 0;
            long wanted = (long)(p.Population + mouths) * d.rules.foodPerPersonPerMinute * 1000 * foodMarginPercent / 100;
            var first = EconomySystem.OutputPerMinute(s, d, player, "Food") < wanted ? Resource.Food : Needed(s, d, player);
            for (int k = 0; k < 3; k++)
            {
                var kind = (Resource)(((int)first - 1 + k) % 3 + 1);
                int def = CampDef(d, kind);
                if (def < 0 || !Affords(p, d.buildings[def])) continue;
                if (Claim(s, d, player, def, kind, output)) return true;
            }
            return false;
        }

        static bool ZzThink(MatchState s, GameDefs d, int player, int foodMarginPercent, List<Command> output)
        {
            if (!Gathering.Active(s, d) || s.Builders[player].Queue.Count > 0) return false;
            var r = d.gather;
            var p = s.Players[player];
            var count = new int[4];
            int room = 0, spare = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var kind = Gathering.CampResource(d, b.Def);
                if (b.Owner != player || kind == Resource.None) continue;
                if (Land.Idle(s, d, b)) continue; // land round: a camp at a spent site is no camp
                count[(int)kind]++;
                if (Land.Lean(s, d, b)) { spare += b.Assigned; continue; } // its people would rather work elsewhere
                room += d.buildings[b.Def].workers - (b.Complete ? b.Assigned : 0);
            }
            for (int k = 1; k <= 3; k++)
                if (count[k] == 0)
                {
                    int def = CampDef(d, (Resource)k);
                    if (def < 0) continue;
                    if (!Affords(p, d.buildings[def])) return true;
                    if (Claim(s, d, player, def, (Resource)k, output)) return true;
                }

            if (Depot(s, d, player, output)) return true;

            if (EconomySystem.FreeWorkers(s, d, player) + spare - room < r.botFreeWorkers) return false;
            int house = DefIndex.Building(d, BotBuildOrders.House);
            int mouths = house >= 0 ? d.buildings[house].housing : 0;
            long wanted = (long)(p.Population + mouths) * d.rules.foodPerPersonPerMinute * 1000 * foodMarginPercent / 100;
            var first = EconomySystem.OutputPerMinute(s, d, player, "Food") < wanted ? Resource.Food : Needed(s, d, player);
            for (int k = 0; k < 3; k++)
            {
                var kind = (Resource)(((int)first - 1 + k) % 3 + 1);
                int def = CampDef(d, kind);
                if (def < 0 || !Affords(p, d.buildings[def])) continue;
                if (Claim(s, d, player, def, kind, output)) return true;
            }
            return false;
        }

        // Wood or gold, whichever the bot would take longer to stock for the next hall tier (price plus the tech
        // reserve) at its current income; with no tier left, whichever comes in slower (wood on a tie).
        static Resource Needed(MatchState s, GameDefs d, int player)
        {
            var p = s.Players[player];
            long woodRate = EconomySystem.OutputPerMinute(s, d, player, "Wood"), goldRate = EconomySystem.OutputPerMinute(s, d, player, "Gold");
            int tier = TownTech.HallTier(s, player);
            if (tier >= TownTech.MaxTier(d)) return woodRate <= goldRate ? Resource.Wood : Resource.Gold;
            var price = TownTech.TierPrice(d, tier + 1);
            long woodShort = (price.Wood + BotController.TechReserveWood) * 1000L - p.Wood;
            long goldShort = (price.Gold + BotController.TechReserveGold) * 1000L - p.Gold;
            // Minutes to go, compared as woodShort / woodRate against goldShort / goldRate without dividing.
            if (woodShort <= 0 && goldShort <= 0) return woodRate <= goldRate ? Resource.Wood : Resource.Gold;
            if (woodShort <= 0) return Resource.Gold;
            if (goldShort <= 0) return Resource.Wood;
            return woodShort * System.Math.Max(1, goldRate) >= goldShort * System.Math.Max(1, woodRate) ? Resource.Wood : Resource.Gold;
        }

        /// <summary>
        /// What the bot keeps in stock for its next hall tier, in whole units: that tier's price from
        /// gather.botSaveTierTicks on (on a map with resource points only), else nothing.
        /// </summary>
        public static TechPrice Saving(MatchState s, GameDefs d, int player)
        {
            if (!Gathering.Active(s, d) || d.gather.botSaveTierTicks == null || !Stream.ReadyForHall(s, d, player)) return new TechPrice();
            int next = TownTech.HallTier(s, player) + 1;
            var from = d.gather.botSaveTierTicks;
            if (next > TownTech.MaxTier(d) || next - 1 >= from.Count || from[next - 1] <= 0 || s.Tick < from[next - 1]) return new TechPrice();
            return TownTech.TierPrice(d, next);
        }

        static bool Affords(PlayerState p, BuildingDef b)
        {
            return p.Wood >= b.costWood * 1000 && p.Gold >= b.costGold * 1000;
        }

        static int CampDef(GameDefs d, Resource kind)
        {
            for (int i = 0; i < d.buildings.Count; i++) if (Gathering.CampResource(d, i) == kind) return i;
            return -1;
        }

        // A camp on the nearest point of this kind it may claim (free, or one of its home points with room), at the
        // first valid spot nearest the point.
        internal static bool Claim(MatchState s, GameDefs d, int player, int def, Resource kind, List<Command> output)
        {
            if (kind == Resource.Wood && Land.On(s)) return Lumber(s, d, player, def, output); // land round
            var points = s.Map.ResourcePoints;
            var hall = Defence.HallCentre(s, d, player);
            // Free points first, nearest the hall; when none is left within gather.botStackTiles of the hall, a home
            // point with room takes another of the bot's camps instead (D1: shared home points yield less per camp, but
            // their haulers stay in town).
            long stackReach = (long)d.gather.botStackTiles * Geo.Tile;
            for (int pass = 0; pass < 2; pass++)
            {
                int best = -1;
                long bestDist = 0;
                for (int i = 0; i < points.Length; i++)
                {
                    if (points[i].Kind != kind || Gathering.InEnemyBase(s, d, player, i)) continue;
                    if (Land.On(s) && s.Land.PointLeft[i] <= 0) continue; // land round: worked out
                    var holder = Gathering.ClaimedBy(s, d, i);
                    if (pass == 0 && holder != null) continue;
                    if (pass == 1 && (holder == null || holder.Owner != player || Gathering.CampsOn(s, d, i) >= Gathering.Capacity(s, d, player, i))) continue;
                    if (EnemyNear(s, d, player, points[i].Pos)) continue;
                    long dist = Geo.DistSq(hall, Geo.TileCenter(points[i].Pos));
                    if (best >= 0 && dist >= bestDist) continue;
                    best = i; bestDist = dist;
                }
                if (best >= 0 && pass == 0 && d.gather.botStackTiles > 0 && bestDist > stackReach * stackReach && HomeRoom(s, d, player, kind)) continue;
                if (best >= 0) return PlaceInClaim(s, d, player, def, points[best], output);
            }
            return false;
        }

        // Whether one of the player's home points of this kind holds its camps and has room for one more.
        static bool HomeRoom(MatchState s, GameDefs d, int player, Resource kind)
        {
            var points = s.Map.ResourcePoints;
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i].Kind != kind || (Land.On(s) && s.Land.PointLeft[i] * 2 < s.Land.PointFull[i])) continue; // land round: half gone, better look outside
                var holder = Gathering.ClaimedBy(s, d, i);
                if (holder != null && holder.Owner == player && Gathering.CampsOn(s, d, i) < Gathering.Capacity(s, d, player, i)) return true;
            }
            return false;
        }

        // A Depot in the claim area of the first own complete camp whose nearest drop-off is too far, if affordable.
        static bool Depot(MatchState s, GameDefs d, int player, List<Command> output)
        {
            int depot = DefIndex.Building(d, d.gather.depot);
            if (depot < 0 || !Affords(s.Players[player], d.buildings[depot])) return false;
            long far = (long)d.gather.botDepotTiles * Geo.Tile;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete || !Gathering.IsCamp(d, b.Def)) continue;
                var at = Gathering.Centre(d, b);
                var drop = Gathering.Dropoff(s, d, player, at);
                if (drop == null || Geo.DistSq(at, MovementSystem.NearestPoint(d, drop, at)) <= far * far) continue;
                if (Land.On(s) && Gathering.CampResource(d, b.Def) == Resource.Wood)
                {
                    // Land round: a Lumber camp's Depot goes up next to the camp, wherever that stands.
                    if (Land.Idle(s, d, b)) continue;
                    var cd = d.buildings[b.Def];
                    var by = new ResourcePoint { Pos = FarSide(s, d, player) ? new TilePos(b.Origin.X + cd.width - 1, b.Origin.Y + cd.height - 1) : b.Origin, Kind = Resource.Wood };
                    if (DepotNear(s, d, player, by) || EnemyNear(s, d, player, by.Pos)) continue;
                    if (PlaceInClaim(s, d, player, depot, by, output)) return true;
                    continue;
                }
                int point = Gathering.PointOf(s, d, b);
                if (point < 0 || DepotNear(s, d, player, s.Map.ResourcePoints[point]) || EnemyNear(s, d, player, s.Map.ResourcePoints[point].Pos)) continue;
                if (PlaceInClaim(s, d, player, depot, s.Map.ResourcePoints[point], output)) return true;
            }
            return false;
        }

        // Land round: a Lumber camp where the most wood stands in reach for the shortest way to a drop-off, within
        // land.botWoodTiles of the hall. Looks at every second tile, as seen from the player's own side of the map.
        static bool Lumber(MatchState s, GameDefs d, int player, int def, List<Command> output)
        {
            var b = d.buildings[def];
            int w = s.Map.Width, h = s.Map.Height, reach = d.land.chopReach - 2;
            // Wood standing in every corner rectangle of the map, in whole units.
            var sum = new int[(w + 1) * (h + 1)];
            for (int y = 0; y < h; y++)
            {
                int row = 0;
                for (int x = 0; x < w; x++)
                {
                    row += Land.WoodAt(s, x, y) / 1000;
                    sum[(y + 1) * (w + 1) + x + 1] = sum[y * (w + 1) + x + 1] + row;
                }
            }
            bool far = FarSide(s, d, player);
            var hall = Defence.HallCentre(s, d, player);
            long limit = (long)d.land.botWoodTiles * Geo.Tile;
            var zone = Placement.Zone.Of(s, d, player);
            var camps = new List<Vec2i>(); // the Lumber camps that stand
            var drops = new List<Building>();
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var o = s.Buildings[i];
                if (o.Def == def && o.Hp > 0) camps.Add(Gathering.Centre(d, o));
                if (Gathering.IsDropoff(s, d, player, o)) drops.Add(o);
            }
            bool found = false;
            var best = default(TilePos);
            long bestScore = 0;
            for (int j = 0; j <= h - b.height; j += 2)
                for (int i = 0; i <= w - b.width; i += 2)
                {
                    var at = far ? new TilePos(w - b.width - i, h - b.height - j) : new TilePos(i, j);
                    var c = Land.Centre(b, at);
                    if (Geo.DistSq(c, hall) > limit * limit) continue;
                    int x0 = System.Math.Max(0, at.X - reach), y0 = System.Math.Max(0, at.Y - reach);
                    int x1 = System.Math.Min(w, at.X + b.width + reach), y1 = System.Math.Min(h, at.Y + b.height + reach);
                    long wood = sum[y1 * (w + 1) + x1] - sum[y0 * (w + 1) + x1] - sum[y1 * (w + 1) + x0] + sum[y0 * (w + 1) + x0];
                    // The most this spot could score, right beside a drop-off: no need to measure one that cannot win.
                    if (found && (System.Math.Min(wood, 4000) + 1500) * Geo.Tile / (8 * Geo.Tile) <= bestScore) continue;
                    wood -= WoodSpokenFor(d, camps, c, wood);
                    if (wood < d.land.botWoodInReach) continue;
                    if (wood > 4000) wood = 4000;
                    long nearest = long.MaxValue;
                    for (int k = 0; k < drops.Count; k++) nearest = System.Math.Min(nearest, Geo.DistSq(c, MovementSystem.NearestPoint(d, drops[k], c)));
                    long way = drops.Count == 0 ? limit : Gathering.Sqrt(nearest);
                    long score = (wood + 1500) * Geo.Tile / (way + 8 * Geo.Tile);
                    // Outside the town the way home is in the raiders' reach.
                    if (!zone.Contains(at.X, at.Y)) score = score * 80 / 100;
                    if (found && score <= bestScore) continue;
                    if (Placement.Validate(s, d, player, def, at) != PlacementResult.Ok || EnemyNear(s, d, player, at)) continue;
                    found = true; best = at; bestScore = score;
                }
            if (!found) return false;
            output.Add(new PlaceBuilding { Player = player, Def = def, Origin = best });
            return true;
        }

        // Half the wood round another Lumber camp is that camp's.
        static long WoodSpokenFor(GameDefs d, List<Vec2i> camps, Vec2i c, long wood)
        {
            long near = (long)d.land.chopReach * Geo.Tile;
            for (int i = 0; i < camps.Count; i++) if (Geo.DistSq(camps[i], c) < near * near) return wood / 2;
            return 0;
        }

        // Whether an enemy unit or hero (not a monster) stands within gather.botSafeTiles of the point: the bot
        // does not build into a fight, nor rebuild a camp under the raiders that just burnt it.
        static bool EnemyNear(MatchState s, GameDefs d, int player, TilePos at)
        {
            long r = (long)d.gather.botSafeTiles * Geo.Tile;
            var c = Geo.TileCenter(at);
            foreach (var u in s.Units)
                if (u.Owner != Camps.Neutral && Sides.Hostile(s, u.Owner, player) && u.Hp > 0 && Geo.DistSq(u.Pos, c) <= r * r) return true;
            return false;
        }

        // Whether one of the bot's Depots (or a Depot site) stands in the point's claim area.
        static bool DepotNear(MatchState s, GameDefs d, int player, ResourcePoint point)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !Gathering.IsDepot(d, b.Def)) continue;
                var def = d.buildings[b.Def];
                if (Gathering.InClaim(d, point, b.Origin, def.width, def.height)) return true;
            }
            return false;
        }

        // The valid spot in the claim area nearest its centre (ties to the lower row, then column, as seen from the
        // player's own side of the point-symmetric map, so both seats place the same camp mirrored: sim audit).
        static bool PlaceInClaim(MatchState s, GameDefs d, int player, int def, ResourcePoint point, List<Command> output)
        {
            var b = d.buildings[def];
            int r = d.gather.claimRadius;
            bool found = false;
            TilePos best = default(TilePos);
            long bestDist = 0;
            int side = FarSide(s, d, player) ? -1 : 1;
            for (int y = point.Pos.Y - r; y <= point.Pos.Y + r - b.height + 1; y++)
                for (int x = point.Pos.X - r; x <= point.Pos.X + r - b.width + 1; x++)
                {
                    var at = new TilePos(x, y);
                    long dx = x * 2L + b.width - (point.Pos.X * 2L + 1), dy = y * 2L + b.height - (point.Pos.Y * 2L + 1);
                    long dist = dx * dx + dy * dy;
                    if (found && (dist > bestDist || (dist == bestDist
                        && (y * side > best.Y * side || (y == best.Y && x * side > best.X * side))))) continue;
                    if (Placement.Validate(s, d, player, def, at) != PlacementResult.Ok) continue;
                    found = true; best = at; bestDist = dist;
                }
            if (!found) return false;
            output.Add(new PlaceBuilding { Player = player, Def = def, Origin = best });
            return true;
        }

        // Whether the player's hall lies past the map centre (the point mirror of the first hall).
        static bool FarSide(MatchState s, GameDefs d, int player)
        {
            var o = s.Map.TownHalls[player];
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            long hx = o.X * 2L + hall.width, hy = o.Y * 2L + hall.height;
            return hy > s.Map.Height || (hy == s.Map.Height && hx > s.Map.Width);
        }
    }
}
