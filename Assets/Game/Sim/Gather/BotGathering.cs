using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The bot builder's gathering on a map with resource points (gathering round). Reads the state only.</summary>
    public static class BotGathering
    {
        // On a map with resource points, before the build order: a camp for any resource it has none of; then a
        // Depot by a camp whose nearest drop-off is further than gather.botDepotTiles; then another camp once
        // gather.botFreeWorkers people stand idle with no camp place for them. The resource is food while food is
        // short, else whichever of wood and gold comes in slower; the point is the nearest free one not in the enemy
        // base, from the hall. True when it placed something, or is saving up for a first camp (the build order waits).
        public static bool Think(MatchState s, GameDefs d, int player, int foodMarginPercent, List<Command> output)
        {
            if (!Gathering.Active(s, d) || s.Builders[player].Queue.Count > 0) return false;
            var r = d.gather;
            var p = s.Players[player];
            var count = new int[4];
            int room = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var kind = Gathering.CampResource(d, b.Def);
                if (b.Owner != player || kind == Resource.None) continue;
                count[(int)kind]++;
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

            if (EconomySystem.FreeWorkers(s, d, player) - room < r.botFreeWorkers) return false;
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
            if (!Gathering.Active(s, d) || d.gather.botSaveTierTicks == null) return new TechPrice();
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
        static bool Claim(MatchState s, GameDefs d, int player, int def, Resource kind, List<Command> output)
        {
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
                if (points[i].Kind != kind) continue;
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
                int point = Gathering.PointOf(s, d, b);
                if (point < 0 || DepotNear(s, d, player, s.Map.ResourcePoints[point]) || EnemyNear(s, d, player, s.Map.ResourcePoints[point].Pos)) continue;
                if (PlaceInClaim(s, d, player, depot, s.Map.ResourcePoints[point], output)) return true;
            }
            return false;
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
