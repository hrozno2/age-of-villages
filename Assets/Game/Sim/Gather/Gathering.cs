using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Read-only rules of gathering from the map (the gathering round). On a map with resource points (Badlands) the
    /// town's food, wood and gold come from camps (Mine, Lumber camp, Homestead) built on the points: each camp's
    /// workers are haulers who carry loads to the nearest drop-off (the Town Hall or a Depot), and the town gets a
    /// load when it arrives. The old zone producers (gather.replaces) cannot be placed there. A camp must stand wholly
    /// inside the claim area of a free point of its resource that is not in the enemy's base; a Depot inside any
    /// claim area that is not (the core game: anywhere outside another town). On maps without points nothing here applies and the camps cannot be placed.
    /// </summary>
    public static class Gathering
    {
        const int TicksPerMinute = 600;

        public static GatherRules Rules(GameDefs d) { return d.gather; }

        /// <summary>True on a map with resource points and defs with a gather block.</summary>
        public static bool Active(MatchState s, GameDefs d)
        {
            var r = d.gather;
            return r != null && r.camps != null && r.camps.Count > 0 && s.Map.ResourcePoints != null && s.Map.ResourcePoints.Length > 0;
        }

        /// <summary>The resource a camp of this building def gathers; None when it is no camp.</summary>
        public static Resource CampResource(GameDefs d, int def)
        {
            var r = d.gather;
            if (r == null || r.camps == null || def < 0 || def >= d.buildings.Count) return Resource.None;
            string id = d.buildings[def].id;
            for (int i = 0; i < r.camps.Count; i++)
                if (r.camps[i].building == id) return Parse(r.camps[i].resource);
            return Resource.None;
        }

        public static bool IsCamp(GameDefs d, int def) { return CampResource(d, def) != Resource.None; }

        public static bool IsDepot(GameDefs d, int def)
        {
            var r = d.gather;
            return r != null && !string.IsNullOrEmpty(r.depot) && def >= 0 && def < d.buildings.Count && d.buildings[def].id == r.depot;
        }

        /// <summary>A camp or a Depot: the buildings raiders go for.</summary>
        public static bool IsGatherBuilding(GameDefs d, int def) { return IsCamp(d, def) || IsDepot(d, def); }

        /// <summary>An old zone producer that a map with resource points does without.</summary>
        public static bool Replaced(GameDefs d, int def)
        {
            var r = d.gather;
            return r != null && r.replaces != null && def >= 0 && def < d.buildings.Count && r.replaces.Contains(d.buildings[def].id);
        }

        public static Resource Parse(string resource)
        {
            switch (resource)
            {
                case "Food": return Resource.Food;
                case "Wood": return Resource.Wood;
                case "Gold": return Resource.Gold;
                case "Stone": return Resource.Stone;
                default: return Resource.None;
            }
        }

        /// <summary>A point's richness in percent, from its tier.</summary>
        public static int Richness(GameDefs d, ResourcePoint p)
        {
            var list = d.gather != null ? d.gather.richnessPercent : null;
            if (list == null || list.Count == 0) return 100;
            int tier = p.Tier < 0 ? 0 : p.Tier >= list.Count ? list.Count - 1 : p.Tier;
            return list[tier];
        }

        /// <summary>Whether the footprint lies wholly in the point's claim area.</summary>
        public static bool InClaim(GameDefs d, ResourcePoint p, TilePos origin, int w, int h)
        {
            int r = d.gather.claimRadius;
            return origin.X >= p.Pos.X - r && origin.Y >= p.Pos.Y - r && origin.X + w - 1 <= p.Pos.X + r && origin.Y + h - 1 <= p.Pos.Y + r;
        }

        /// <summary>The point a camp stands on (index into the map's ResourcePoints), or -1. Land round: a Lumber camp's is the wood site it stands in, -1 in free forest.</summary>
        public static int PointOf(MatchState s, GameDefs d, Building b)
        {
            var kind = CampResource(d, b.Def);
            if (kind == Resource.None || !Active(s, d)) return -1;
            return PointAt(s, d, b.Def, b.Origin);
        }

        /// <summary>The standing camp that holds the point, or null when it is free.</summary>
        public static Building ClaimedBy(MatchState s, GameDefs d, int point)
        {
            var p = s.Map.ResourcePoints[point];
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0 || CampResource(d, b.Def) != p.Kind) continue;
                if (On(s, d, p, point, b)) return b;
            }
            return null;
        }

        /// <summary>Standing camps of the point's resource on its claim area, any owner.</summary>
        public static int CampsOn(MatchState s, GameDefs d, int point)
        {
            var p = s.Map.ResourcePoints[point];
            int n = 0;
            foreach (var b in s.Buildings)
            {
                if (b.Hp <= 0 || CampResource(d, b.Def) != p.Kind) continue;
                if (On(s, d, p, point, b)) n++;
            }
            return n;
        }

        // Whether a camp of the point's resource belongs to it: in its claim area or, with woods that run out, a Lumber camp in its site.
        static bool On(MatchState s, GameDefs d, ResourcePoint p, int point, Building b)
        {
            var def = d.buildings[b.Def];
            if (p.Kind == Resource.Wood && Land.On(s)) return Land.WoodPointOf(s, d, b.Origin, def.width, def.height) == point;
            return InClaim(d, p, b.Origin, def.width, def.height);
        }

        /// <summary>
        /// How many camps the point takes for this player: gather.homeCampCap for a point inside the player's own build
        /// zone (a home point), else one.
        /// </summary>
        public static int Capacity(MatchState s, GameDefs d, int player, int point)
        {
            if (player < 0 || player >= s.Players.Length || !Placement.InZone(s, d, player, s.Map.ResourcePoints[point].Pos)) return 1;
            return System.Math.Max(1, d.gather.homeCampCap);
        }

        /// <summary>
        /// The camp's yield in percent from sharing its point: on a home point the n-th standing camp there (oldest id
        /// first) gets gather.homeYieldPercent[n]; any other camp 100.
        /// </summary>
        public static int ShareYieldPercent(MatchState s, GameDefs d, Building camp)
        {
            int point = PointOf(s, d, camp);
            var list = d.gather.homeYieldPercent;
            if (point < 0 || list == null || list.Count == 0 || (Land.On(s) && s.Map.ResourcePoints[point].Kind == Resource.Wood) || Capacity(s, d, camp.Owner, point) <= 1) return 100;
            var p = s.Map.ResourcePoints[point];
            int rank = 0;
            foreach (var b in s.Buildings)
            {
                if (b.Hp <= 0 || b.Id >= camp.Id || CampResource(d, b.Def) != p.Kind) continue;
                var def = d.buildings[b.Def];
                if (InClaim(d, p, b.Origin, def.width, def.height)) rank++;
            }
            return list[System.Math.Min(rank, list.Count - 1)];
        }

        /// <summary>The point a camp of this def placed at origin would stand on, or -1.</summary>
        public static int PointAt(MatchState s, GameDefs d, int def, TilePos origin)
        {
            var kind = CampResource(d, def);
            if (kind == Resource.None || !Active(s, d)) return -1;
            var b = d.buildings[def];
            if (kind == Resource.Wood && Land.On(s)) return Land.WoodPointOf(s, d, origin, b.width, b.height);
            var points = s.Map.ResourcePoints;
            for (int i = 0; i < points.Length; i++)
                if (points[i].Kind == kind && InClaim(d, points[i], origin, b.width, b.height)) return i;
            return -1;
        }

        /// <summary>Whether the point lies in the enemy's build zone, where this player may not claim it.</summary>
        public static bool InEnemyBase(MatchState s, GameDefs d, int player, int point)
        {
            return InOthersZone(s, d, player, s.Map.ResourcePoints[point].Pos);
        }

        /// <summary>Whether the tile lies in another seat's own ground (an ally's land is not the player's either).</summary>
        internal static bool InOthersZone(MatchState s, GameDefs d, int player, TilePos at)
        {
            for (int p = 0; p < s.Players.Length; p++)
                if (p != player && Placement.Reserved(s, d, p, at)) return true;
            return false;
        }

        /// <summary>True for a camp or Depot on a map with points: it is placed by its claim area, not the build zone.</summary>
        public static bool SkipsZone(MatchState s, GameDefs d, int def)
        {
            return Active(s, d) && IsGatherBuilding(d, def);
        }

        /// <summary>An old zone producer, on a map where camps do its work.</summary>
        internal static bool ReplacedHere(MatchState s, GameDefs d, int def) { return Active(s, d) && Replaced(d, def); }

        /// <summary>
        /// The gathering checks of a placement (Placement.Validate runs them after the map bounds): Ok for anything they
        /// do not cover. A camp or Depot needs a map with points; an old zone producer is refused on one.
        /// </summary>
        public static PlacementResult CheckSite(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            bool camp = IsCamp(d, def), depot = IsDepot(d, def);
            if (!Active(s, d)) return camp || depot ? PlacementResult.NeedsPoint : PlacementResult.Ok;
            if (ReplacedHere(s, d, def)) return PlacementResult.ReplacedByCamps;
            var rock = StreamStone.CheckPlace(s, d, def, origin); // the core game: a town's rock is for its Quarry
            if (rock != PlacementResult.Ok) return rock;
            if (!camp && !depot) return PlacementResult.Ok;
            var b = d.buildings[def];
            var kind = CampResource(d, def);
            if (kind == Resource.Wood && Land.On(s)) return Land.CheckLumber(s, d, player, def, origin); // land round: wherever there are trees
            if (depot && Stream.On(s)) return CheckDepot(s, d, player, b, origin);
            var points = s.Map.ResourcePoints;
            bool enemyOnly = false;
            for (int i = 0; i < points.Length; i++)
            {
                if ((camp && points[i].Kind != kind) || !InClaim(d, points[i], origin, b.width, b.height)) continue;
                if (InEnemyBase(s, d, player, i)) { enemyOnly = true; continue; }
                if (camp && ClaimedBy(s, d, i) != null)
                {
                    // A home point takes up to gather.homeCampCap camps of its owner's; any other point one.
                    int cap = Capacity(s, d, player, i);
                    if (cap <= 1) return PlacementResult.PointTaken;
                    if (CampsOn(s, d, i) >= cap) return PlacementResult.PointFull;
                }
                return PlacementResult.Ok;
            }
            return enemyOnly ? PlacementResult.EnemyBase : PlacementResult.NeedsPoint;
        }

        // The core game: a Depot goes anywhere but in another town and, away from home, on a trail (it would block it).
        static PlacementResult CheckDepot(MatchState s, GameDefs d, int player, BuildingDef b, TilePos origin)
        {
            bool home = true;
            for (int y = origin.Y; y < origin.Y + b.height; y++)
                for (int x = origin.X; x < origin.X + b.width; x++)
                {
                    var t = new TilePos(x, y);
                    if (InOthersZone(s, d, player, t)) return PlacementResult.EnemyBase;
                    home &= Placement.InZone(s, d, player, t);
                }
            for (int l = 0; l < s.Map.Lanes.Length && !home; l++)
                if (SupplyLine.OnLane(s, player, l, Land.Centre(b, origin), 4 * Geo.Tile, out _)) return PlacementResult.OnTrail;
            return PlacementResult.Ok;
        }

        /// <summary>Where a camp's site is: its point's centre; land round: a Lumber camp's own ground. False when it has none.</summary>
        public static bool SiteOf(MatchState s, GameDefs d, Building camp, out TilePos at)
        {
            at = camp.Origin;
            if (Land.On(s) && CampResource(d, camp.Def) == Resource.Wood) return true;
            int point = PointOf(s, d, camp);
            if (point < 0) return false;
            at = s.Map.ResourcePoints[point].Pos;
            return true;
        }

        /// <summary>The point's richness; 100 for -1, a Lumber camp in free forest.</summary>
        public static int RichnessAt(MatchState s, GameDefs d, int point) { return point < 0 ? 100 : Richness(d, s.Map.ResourcePoints[point]); }

        /// <summary>Milli-units one hauler of this camp carries: haulerLoad x richness, raised by its output bonuses and levels.</summary>
        public static int Load(MatchState s, GameDefs d, Building b)
        {
            int point = PointOf(s, d, b);
            bool free = point < 0 && Land.On(s) && CampResource(d, b.Def) == Resource.Wood; // land round: trees far from any wood point
            if (point < 0 && !free) return 0;
            int percent = 100 + Modifiers.Percent(s, d, b, Stat.Output) + TownTech.LevelOutputPercent(s, d, b) + Mills.BoostPercent(s, d, b) + Outworks.BoostPercent(s, d, b)
                + (Stream.On(s) ? d.houseRules.stream.campPercent : 0);
            if (percent < 0) percent = 0;
            long load = (long)d.gather.haulerLoad * 1000 * RichnessAt(s, d, point) / 100 * percent / 100;
            load = load * ShareYieldPercent(s, d, b) / 100;
            load = load * BattleFrost.Percent(s, d, b) / 100;
            if (Land.On(s)) load = load * Land.YieldPercent(s, d, b) / 100;
            if (CampResource(d, b.Def) == Resource.Stone && StreamStone.On(s, d)) load = load * d.houseRules.stream.stone.loadPercent / 100;
            if (CampResource(d, b.Def) == Resource.Gold) load = GoldRush.TownGold(s, d, (int)load); // house rules
            return FactionSystem.Load(s, d, b.Owner, (int)load); // factions round: Dominion wagons carry more
        }

        /// <summary>The owner's nearest complete, standing drop-off (Town Hall or Depot) to the point; ties to the lowest id. Null for none.</summary>
        public static Building Dropoff(MatchState s, GameDefs d, int owner, Vec2i from)
        {
            Building best = null;
            long bestDist = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!IsDropoff(s, d, owner, b)) continue;
                long dist = Geo.DistSq(from, MovementSystem.NearestPoint(d, b, from));
                if (best != null && (dist > bestDist || (dist == bestDist && b.Id > best.Id))) continue;
                best = b; bestDist = dist;
            }
            return best;
        }

        /// <summary>Whether the owner's haulers can hand in a load at this building now.</summary>
        internal static bool IsDropoff(MatchState s, GameDefs d, int owner, Building b)
        {
            if (b.Owner != owner || b.Hp <= 0 || !b.Complete) return false;
            return d.buildings[b.Def].id == Placement.TownHallId || IsDepot(d, b.Def) || Outworks.TakesLoads(s, d, b);
        }

        /// <summary>The centre of a building's footprint, in milli-tiles.</summary>
        public static Vec2i Centre(GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            return new Vec2i(b.Origin.X * Geo.Tile + def.width * Geo.Tile / 2, b.Origin.Y * Geo.Tile + def.height * Geo.Tile / 2);
        }

        /// <summary>
        /// Ticks of one round trip for this camp as it stands: loading, then the walk to its nearest drop-off and back
        /// (each leg from footprint to footprint, less the hand-over reach). 0 when it has no drop-off.
        /// </summary>
        public static int TripTicks(MatchState s, GameDefs d, Building camp)
        {
            var r = d.gather;
            // Land round: a Lumber camp's people go to and fro between the nearest tree and the drop-off.
            int tree = Land.On(s) && CampResource(d, camp.Def) == Resource.Wood ? Land.NearestTree(s, d, camp.Owner, Centre(d, camp), d.land.chopReach, 0, null) : -1;
            var start = tree >= 0 ? Geo.TileCenter(new TilePos(tree % s.Map.Width, tree / s.Map.Width)) : Centre(d, camp);
            var drop = Dropoff(s, d, camp.Owner, start);
            if (drop == null || r.haulerSpeed <= 0) return 0;
            var at = MovementSystem.NearestPoint(d, drop, start);
            var from = tree >= 0 ? start : MovementSystem.NearestPoint(d, camp, at);
            long dist = Sqrt(Geo.DistSq(at, from)) - r.deliverReach - FactionSystem.GatherReach(s, d, camp.Owner); // factions round
            if (dist < 0) dist = 0;
            long walk = (dist + r.haulerSpeed - 1) / r.haulerSpeed;
            return r.loadTicks + (int)(2 * walk);
        }

        /// <summary>What a camp hands in a minute as staffed now: workers x load / trip time, in milli-units.</summary>
        public static long PerMinute(MatchState s, GameDefs d, Building camp)
        {
            if (!camp.Complete || !IsCamp(d, camp.Def)) return 0;
            int crew = camp.Workers + Outworks.ExtraCrew(s, d, camp);
            if (crew <= 0) return 0;
            int trip = TripTicks(s, d, camp);
            if (trip <= 0) return 0;
            long raw = (long)crew * Load(s, d, camp) * TicksPerMinute / trip;
            // Economy catch-up round: the point gives at most so much a minute (before bonuses), shared by its camps as they draw.
            int point = PointOf(s, d, camp);
            long cap = point >= 0 ? EconSystem.PointPerMinute(s, d, point) : long.MaxValue;
            if (cap == long.MaxValue) return raw;
            long demand = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!b.Complete || b.Hp <= 0 || PointOf(s, d, b) != point) continue;
                int hands = b.Workers + Outworks.ExtraCrew(s, d, b);
                if (hands <= 0) continue;
                int t = TripTicks(s, d, b);
                if (t <= 0) continue;
                long baseDraw = (long)hands * EconSystem.BaseLoad(s, d, b, point) * TicksPerMinute / t;
                demand += baseDraw;
            }
            if (demand <= cap || demand <= 0) return raw;
            return raw * cap / demand;
        }

        /// <summary>What the player's camps of this resource ("Food", "Wood" or "Gold") hand in a minute as staffed now, in milli-units.</summary>
        public static long OutputPerMinute(MatchState s, GameDefs d, int player, string resource)
        {
            if (!Active(s, d)) return 0;
            var kind = Parse(resource);
            long total = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && CampResource(d, b.Def) == kind) total += PerMinute(s, d, b);
            }
            return total;
        }

        /// <summary>The camp's haulers: how many, and how many of them are out of work.</summary>
        public static void Haulers(MatchState s, int campId, out int count, out int down)
        {
            count = down = 0;
            var list = s.Gather.Haulers;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].CampId != campId) continue;
                count++;
                if (list[i].State == HaulerState.Down) down++;
            }
        }

        /// <summary>
        /// A raider hero: on focus Hunt, or a roamer (the jungler). It goes up to gather.raidReach out of its way for an
        /// enemy camp or Depot; any other unit only hits one it meets (within its usual reach).
        /// </summary>
        public static bool Raider(MatchState s, Unit u)
        {
            if (!u.IsHero) return false;
            var h = Teams.Of(s, u);
            if (h == null) return false;
            if (h.Focus == HeroFocus.Hunt) return true;
            var t = TeamSystem.Of(s, h);
            return t != null && t.Roams;
        }

        /// <summary>
        /// The index in s.Buildings of the enemy camp or Depot a unit with nothing else to fight attacks, or -1: the
        /// nearest within reach (a raider hero's: gather.raidReach), that a straight chase can reach and, for a hero
        /// keeping clear of towers, not under one. A defender never goes for one.
        /// </summary>
        public static int RaidTarget(MatchState s, GameDefs d, Unit u, UnitDef def, long reach, bool defending, List<int> avoid)
        {
            if (defending || !Active(s, d) || u.Owner < 0 || u.Owner >= s.Players.Length) return -1;
            if (Raider(s, u)) reach = System.Math.Max(reach, WeatherSystem.Sees(s, d.gather.raidReach));
            long reachSq = reach * reach, rangeSq = (long)def.range * def.range;
            int best = -1;
            long bestDist = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!Sides.Hostile(s, b.Owner, u.Owner) || b.Hp <= 0 || !IsGatherBuilding(d, b.Def)) continue;
                var aim = MovementSystem.NearestPoint(d, b, u.Pos);
                long dist = Geo.DistSq(u.Pos, aim);
                if (dist > reachSq) continue;
                if (best >= 0 && (dist > bestDist || (dist == bestDist && b.Id > s.Buildings[best].Id))) continue;
                if (avoid != null && HeroAi.UnderTower(s, d, avoid, aim)) continue;
                if (dist > rangeSq && !MovementSystem.ClearApproach(s, u.Pos, aim, def.range, b.Id)) continue;
                best = i; bestDist = dist;
            }
            return best;
        }

        /// <summary>Smallest r with r * r >= v, for v >= 0.</summary>
        public static long Sqrt(long v)
        {
            if (v <= 0) return 0;
            long r = (long)System.Math.Sqrt(v);
            while (r * r > v) r--;
            while (r * r < v) r++;
            return r;
        }
    }
}
