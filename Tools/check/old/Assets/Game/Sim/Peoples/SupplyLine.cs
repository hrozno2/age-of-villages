using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>An Armoured Freight on its run. In the checksum.</summary>
    public sealed class Freight
    {
        public int Owner, Lane;
        /// <summary>The tick it sets off (the call comes freight.warningTicks before).</summary>
        public int StartTick;
        /// <summary>Milli-tiles the locomotive has come from its owner's end of the lane.</summary>
        public int Front;
        /// <summary>Ids of the units it has already hit.</summary>
        public List<int> Hit = new List<int>();
    }

    /// <summary>The Supply Line's mutable state. In the checksum once a Depot has been placed (see <see cref="SupplyLine.Checksum"/>).</summary>
    public sealed class SupplyState
    {
        /// <summary>Freight Depots placed so far in the match; 0 means the mechanic is unused and costs nothing.</summary>
        public int Depots;
        /// <summary>Buildings whose road is cut (ids) and the tick each road is whole again.</summary>
        public List<int> CutIds = new List<int>(), CutUntil = new List<int>();
        /// <summary>Per player: ticks until the next freight may be called, and freights called.</summary>
        public int[] FreightCooldown = new int[0], FreightsCalled = new int[0];
        public List<Freight> Freights = new List<Freight>();
        // The roads, derived from the buildings and the map and rebuilt only when a building is placed, finished or lost.
        [NotSaved] internal SupplyCache Cache;
    }

    /// <summary>The roads as last worked out: per town a distance field from its Depots, and per joined building its road's tiles.</summary>
    internal sealed class SupplyCache
    {
        public int Version = -1, Complete = -1, Changes;
        public bool[] HasDepot = new bool[0];
        /// <summary>Per player, per tile: road tiles from the nearest Depot (1 beside it), or -1 out of reach.</summary>
        public int[][] Dist;
        public int[][] Parent;
        /// <summary>Per player, per tile: whether one of the town's roads runs over it.</summary>
        public bool[][] Road;
        public int[] Queue;
        /// <summary>The joined buildings: id, def, owner and the slice of PathTiles its road takes (from the building back to the Depot).</summary>
        public readonly List<int> Ids = new List<int>(), Defs = new List<int>(), Owners = new List<int>(), PathStart = new List<int>(), PathLen = new List<int>();
        public readonly List<int> PathTiles = new List<int>();
        public int[] SegLen = new int[0];
    }

    /// <summary>
    /// The Supply Line (Humans, and players with no race). A Freight Depot joins each of the town's training buildings
    /// (those that unlock a unit) and hero buildings (supply.heroCategory, supply.heroBuildings) to it by a road of at
    /// most supply.roadReach tiles, laid free along the shortest way over open ground. A joined building is supplied:
    /// the fighters it trains take the field with fighterPercent more health and damage, and while any hero building is
    /// supplied the town's heroes come back respawnPercent sooner. An enemy fighter or hero standing on a road cuts it
    /// for cutTicks (looked at every cutCheckTicks); a building in the way or a lost Depot reroutes or ends it. The
    /// roads are a cache worked out from the buildings and the map, rebuilt only when a building is placed, finished
    /// or lost. Town ability, Armoured Freight: a freight run down one lane from the town's end; each enemy fighter or
    /// hero on the lane where it passes takes freight.trainDamagePercent of the train's damage once (no reward to
    /// anyone, as with the train). Until a Depot is placed none of this runs and nothing is added to the checksum.
    /// </summary>
    public static class SupplyLine
    {
        static SupplyRules Rules(GameDefs d) { return d.peoples != null ? d.peoples.supply : null; }

        internal static void Init(MatchState s, GameDefs d)
        {
            var st = s.Peoples.Supply;
            st.FreightCooldown = new int[s.Players.Length];
            st.FreightsCalled = new int[s.Players.Length];
        }

        /// <summary>Whether any Depot has been placed in this match.</summary>
        public static bool Active(MatchState s) { return s.Peoples.Supply.Depots > 0; }

        // ---- Roads ----

        /// <summary>A building that trains fighters.</summary>
        public static bool IsTraining(GameDefs d, int def) { return !string.IsNullOrEmpty(d.buildings[def].unlocksUnit); }

        /// <summary>A building that serves the heroes.</summary>
        public static bool IsHeroBuilding(GameDefs d, int def)
        {
            var r = Rules(d);
            var b = d.buildings[def];
            if (r == null) return false;
            if (!string.IsNullOrEmpty(r.heroCategory) && b.category == r.heroCategory) return true;
            return r.heroBuildings != null && r.heroBuildings.Contains(b.id);
        }

        static bool Open(MatchState s, int x, int y)
        {
            return Placement.Walkable(s, x, y) && !TerrainRules.IsBlocking(s.Map.At(x, y));
        }

        // The roads as they are now: rebuilt when the buildings standing or finished have changed since the last look.
        static SupplyCache Ensure(MatchState s, GameDefs d)
        {
            var st = s.Peoples.Supply;
            var c = st.Cache ?? (st.Cache = new SupplyCache());
            int complete = 0;
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Complete) complete++;
            if (c.Version == s.Occupancy.Version && c.Complete == complete) return c;
            c.Version = s.Occupancy.Version; c.Complete = complete;
            Rebuild(s, d, c);
            return c;
        }

        static void Rebuild(MatchState s, GameDefs d, SupplyCache c)
        {
            var map = s.Map;
            var r = Rules(d);
            int w = map.Width, n = w * map.Height, players = s.Players.Length;
            if (c.Dist == null || c.Dist.Length != players || c.Queue.Length != n)
            {
                c.Dist = new int[players][]; c.Parent = new int[players][]; c.Road = new bool[players][];
                for (int p = 0; p < players; p++) { c.Dist[p] = new int[n]; c.Parent[p] = new int[n]; c.Road[p] = new bool[n]; }
                c.Queue = new int[n];
                c.HasDepot = new bool[players];
            }
            c.Ids.Clear(); c.Defs.Clear(); c.Owners.Clear(); c.PathStart.Clear(); c.PathLen.Clear(); c.PathTiles.Clear();
            c.Changes++;
            int depot = PeoplesSystem.DepotDef(s, d);
            for (int p = 0; p < players; p++)
            {
                var dist = c.Dist[p]; var parent = c.Parent[p]; var road = c.Road[p];
                for (int i = 0; i < n; i++) dist[i] = -1;
                Array.Clear(road, 0, n);
                c.HasDepot[p] = false;
                if (PeoplesSystem.Kind(s, p) != PeopleKind.Supply || r == null) continue;

                // Breadth-first from the open tiles beside every finished Depot, out to roadReach.
                int head = 0, tail = 0;
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b.Owner != p || b.Def != depot || !b.Complete || b.Hp <= 0) continue;
                    c.HasDepot[p] = true;
                    var def = d.buildings[b.Def];
                    for (int y = b.Origin.Y - 1; y <= b.Origin.Y + def.height; y++)
                        for (int x = b.Origin.X - 1; x <= b.Origin.X + def.width; x++)
                        {
                            if (!Placement.Beside(b.Origin, def, x, y) || !Open(s, x, y)) continue;
                            int t = y * w + x;
                            if (dist[t] >= 0) continue;
                            dist[t] = 1; parent[t] = -1; c.Queue[tail++] = t;
                        }
                }
                if (!c.HasDepot[p]) continue;
                while (head < tail)
                {
                    int t = c.Queue[head++];
                    if (dist[t] >= r.roadReach) continue;
                    int tx = t % w, ty = t / w;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = tx + Placement.Dx[k], ny = ty + Placement.Dy[k];
                        if (!Open(s, nx, ny)) continue;
                        int m = ny * w + nx;
                        if (dist[m] >= 0) continue;
                        dist[m] = dist[t] + 1; parent[m] = t; c.Queue[tail++] = m;
                    }
                }

                // Each training or hero building takes the shortest road from a tile beside it back to a Depot.
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b.Owner != p || b.Def == depot || !b.Complete || b.Hp <= 0) continue;
                    if (!IsTraining(d, b.Def) && !IsHeroBuilding(d, b.Def)) continue;
                    int best = BestBeside(dist, w, map, b.Origin, d.buildings[b.Def]);
                    if (best < 0) continue;
                    c.Ids.Add(b.Id); c.Defs.Add(b.Def); c.Owners.Add(p); c.PathStart.Add(c.PathTiles.Count);
                    int len = 0;
                    for (int t = best; t >= 0; t = parent[t]) { c.PathTiles.Add(t); road[t] = true; len++; }
                    c.PathLen.Add(len);
                }
            }
        }

        // The tile beside the footprint nearest a Depot by road (first in scan order on a tie), or -1 when none is in reach.
        static int BestBeside(int[] dist, int w, MapDef map, TilePos origin, BuildingDef def)
        {
            int best = -1;
            for (int y = origin.Y - 1; y <= origin.Y + def.height; y++)
                for (int x = origin.X - 1; x <= origin.X + def.width; x++)
                {
                    if (!map.InBounds(x, y) || !Placement.Beside(origin, def, x, y)) continue;
                    int t = y * w + x;
                    if (dist[t] >= 1 && (best < 0 || dist[t] < dist[best])) best = t;
                }
            return best;
        }

        static int Entry(SupplyCache c, int buildingId)
        {
            for (int i = 0; i < c.Ids.Count; i++) if (c.Ids[i] == buildingId) return i;
            return -1;
        }

        /// <summary>Ticks until the building's cut road is whole again (0: not cut).</summary>
        public static int CutTicks(MatchState s, int buildingId)
        {
            var st = s.Peoples.Supply;
            for (int i = 0; i < st.CutIds.Count; i++) if (st.CutIds[i] == buildingId) return Math.Max(0, st.CutUntil[i] - s.Tick);
            return 0;
        }

        /// <summary>Whether the player has a finished Depot standing.</summary>
        public static bool HasDepot(MatchState s, GameDefs d, int player)
        {
            if (!Active(s)) return false;
            var c = Ensure(s, d);
            return player >= 0 && player < c.HasDepot.Length && c.HasDepot[player];
        }

        /// <summary>Whether a road joins the building to a Depot (cut or not).</summary>
        public static bool Joined(MatchState s, GameDefs d, Building b)
        {
            return Active(s) && Entry(Ensure(s, d), b.Id) >= 0;
        }

        /// <summary>Whether the building is supplied now: joined to a Depot by a road nobody has cut.</summary>
        public static bool Supplied(MatchState s, GameDefs d, Building b)
        {
            return Joined(s, d, b) && CutTicks(s, b.Id) == 0;
        }

        /// <summary>The player's supplied and joined-or-not training and hero buildings, counted (finished ones only).</summary>
        public static void Count(MatchState s, GameDefs d, int player, out int supplied, out int total)
        {
            supplied = total = 0;
            if (!Active(s)) return;
            int depot = PeoplesSystem.DepotDef(s, d);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || b.Def == depot || !b.Complete || b.Hp <= 0) continue;
                if (!IsTraining(d, b.Def) && !IsHeroBuilding(d, b.Def)) continue;
                total++;
                if (Supplied(s, d, b)) supplied++;
            }
        }

        /// <summary>A number that changes whenever the roads are worked out again (the view redraws them then).</summary>
        public static int RoadsVersion(MatchState s, GameDefs d) { return Active(s) ? Ensure(s, d).Changes : 0; }

        /// <summary>Whether one of the player's roads runs over the tile.</summary>
        public static bool RoadAt(MatchState s, GameDefs d, int player, int x, int y)
        {
            if (!Active(s) || !s.Map.InBounds(x, y)) return false;
            var c = Ensure(s, d);
            return player >= 0 && player < c.Road.Length && c.Road[player][y * s.Map.Width + x];
        }

        /// <summary>The percent a fighter of this unit def gains on taking the field: its trainer is supplied.</summary>
        public static int FighterPercent(MatchState s, GameDefs d, int player, string unitId)
        {
            if (!Active(s) || PeoplesSystem.Kind(s, player) != PeopleKind.Supply) return 0;
            var c = Ensure(s, d);
            for (int i = 0; i < c.Ids.Count; i++)
                if (c.Owners[i] == player && d.buildings[c.Defs[i]].unlocksUnit == unitId && CutTicks(s, c.Ids[i]) == 0) return Rules(d).fighterPercent;
            return 0;
        }

        /// <summary>A wave fighter just fielded: more health and damage when its training building is supplied.</summary>
        public static void Spawned(MatchState s, GameDefs d, Unit u)
        {
            if (!Active(s) || u.Def < 0 || u.Def >= d.units.Count) return;
            int percent = FighterPercent(s, d, u.Owner, d.units[u.Def].id);
            if (percent == 0) return;
            u.PlainMaxHp = Scale(u.PlainMaxHp, percent);
            u.MaxHp = Scale(u.MaxHp, percent);
            u.Hp = u.MaxHp;
            u.PlainDamage = Scale(u.PlainDamage, percent);
            u.Damage = Scale(u.Damage, percent);
        }

        static int Scale(int value, int percent)
        {
            long v = (long)value * (100 + percent) / 100;
            return v < 1 ? 1 : (int)v;
        }

        /// <summary>Whether a hero building of the player's is supplied now.</summary>
        public static bool HeroesSupplied(MatchState s, GameDefs d, int player)
        {
            if (!Active(s) || PeoplesSystem.Kind(s, player) != PeopleKind.Supply) return false;
            var c = Ensure(s, d);
            for (int i = 0; i < c.Ids.Count; i++)
                if (c.Owners[i] == player && IsHeroBuilding(d, c.Defs[i]) && CutTicks(s, c.Ids[i]) == 0) return true;
            return false;
        }

        /// <summary>A hero just died and started its respawn wait: a supplied hero building shortens it.</summary>
        public static void HeroDown(MatchState s, GameDefs d, HeroState h)
        {
            if (h == null || !HeroesSupplied(s, d, h.Owner)) return;
            h.RespawnTicks = Math.Max(1, (int)((long)h.RespawnTicks * (100 - Rules(d).respawnPercent) / 100));
        }

        /// <summary>
        /// The bot's site score for a building at this spot: supply.bot.siteScore for a training or hero building a road
        /// would reach. A Depot keeps clear of the town's buildings and they keep clear of it: one walled in on all
        /// four sides supplies nothing.
        /// </summary>
        internal sealed class SiteScorer
        {
            MatchState s;
            GameDefs d;
            int player, def;
            // The buildings a site must not touch, and whether a road to this def's site counts.
            readonly List<Building> clearOf = new List<Building>();
            bool roads;
            int[] dist;

            public void Prepare(MatchState s, GameDefs d, int player, int def)
            {
                this.s = s; this.d = d; this.player = player; this.def = def;
                clearOf.Clear(); roads = false; dist = null;
                var r = Rules(d);
                int depot = PeoplesSystem.DepotDef(s, d);
                if (r == null || r.bot == null || r.bot.siteScore == 0 || depot < 0) return;
                if (def != depot && !Active(s)) return;
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var o = s.Buildings[i];
                    if (o.Owner == player && o.Hp > 0 && (def == depot || o.Def == depot)) clearOf.Add(o);
                }
                roads = def != depot && (IsTraining(d, def) || IsHeroBuilding(d, def));
            }

            public int At(int x, int y)
            {
                var b = d.buildings[def];
                int score = 0;
                for (int i = 0; i < clearOf.Count; i++)
                {
                    var o = clearOf[i];
                    var od = d.buildings[o.Def];
                    // Corners count.
                    if (x > o.Origin.X + od.width || x + b.width < o.Origin.X || y > o.Origin.Y + od.height || y + b.height < o.Origin.Y) continue;
                    score = -DoorstepScore;
                    break;
                }
                if (!roads) return score;
                if (dist == null)
                {
                    var c = Ensure(s, d);
                    if (player < 0 || player >= c.HasDepot.Length || !c.HasDepot[player]) { roads = false; return score; }
                    dist = c.Dist[player];
                }
                return BestBeside(dist, s.Map.Width, s.Map, new TilePos(x, y), b) >= 0 ? score + Rules(d).bot.siteScore : score;
            }
        }

        const int DoorstepScore = 1000;

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!Active(s)) return;
            var st = s.Peoples.Supply;
            var r = Rules(d);
            for (int i = st.CutIds.Count - 1; i >= 0; i--)
                if (st.CutUntil[i] <= s.Tick) { st.CutIds.RemoveAt(i); st.CutUntil.RemoveAt(i); }
            for (int p = 0; p < st.FreightCooldown.Length; p++) if (st.FreightCooldown[p] > 0) st.FreightCooldown[p]--;
            if (s.Tick % r.cutCheckTicks == 0) CutRoads(s, d, r);
            if (st.Freights.Count > 0) RunFreights(s, d);
        }

        // An enemy fighter or hero standing on a road tile cuts every road that runs over it.
        static void CutRoads(MatchState s, GameDefs d, SupplyRules r)
        {
            var c = Ensure(s, d);
            if (c.Ids.Count == 0) return;
            int w = s.Map.Width;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || u.Owner < 0 || u.Owner >= s.Players.Length) continue;
                int tx = u.Pos.X / Geo.Tile, ty = u.Pos.Y / Geo.Tile;
                if (!s.Map.InBounds(tx, ty)) continue;
                int t = ty * w + tx;
                for (int p = 0; p < c.Road.Length; p++)
                {
                    if (!Sides.Hostile(s, p, u.Owner) || !c.Road[p][t]) continue;
                    for (int e = 0; e < c.Ids.Count; e++)
                    {
                        if (c.Owners[e] != p) continue;
                        int from = c.PathStart[e], to = from + c.PathLen[e];
                        for (int k = from; k < to; k++)
                            if (c.PathTiles[k] == t) { Cut(s, c.Ids[e], s.Tick + r.cutTicks); break; }
                    }
                }
            }
        }

        static void Cut(MatchState s, int buildingId, int until)
        {
            var st = s.Peoples.Supply;
            for (int i = 0; i < st.CutIds.Count; i++)
                if (st.CutIds[i] == buildingId) { st.CutUntil[i] = until; return; }
            st.CutIds.Add(buildingId); st.CutUntil.Add(until);
        }

        // ---- Armoured Freight ----

        /// <summary>Ticks until the player may call the next freight (0: ready).</summary>
        public static int FreightWait(MatchState s, int player)
        {
            var cd = s.Peoples.Supply.FreightCooldown;
            return player >= 0 && player < cd.Length ? cd[player] : 0;
        }

        /// <summary>Whether the player may call the freight down the lane now.</summary>
        public static PeoplesResult CheckFreight(MatchState s, GameDefs d, int player, int lane)
        {
            var r = Rules(d);
            if (r == null || r.freight == null || d.train == null || s.Map.Lanes.Length == 0) return PeoplesResult.Off;
            if (player < 0 || player >= s.Players.Length || PeoplesSystem.Kind(s, player) != PeopleKind.Supply) return PeoplesResult.Off;
            if (!HasDepot(s, d, player)) return PeoplesResult.NoDepot;
            if (lane < 0 || lane >= s.Map.Lanes.Length || s.Map.Lanes[lane].Waypoints == null || s.Map.Lanes[lane].Waypoints.Length < 2) return PeoplesResult.NoLane;
            if (s.Peoples.Supply.FreightCooldown[player] > 0) return PeoplesResult.Cooldown;
            if (s.Players[player].Gold < r.freight.costGold * 1000) return PeoplesResult.CannotAfford;
            return PeoplesResult.Ok;
        }

        internal static void Call(MatchState s, GameDefs d, int player, int lane)
        {
            if (CheckFreight(s, d, player, lane) != PeoplesResult.Ok) return;
            var st = s.Peoples.Supply;
            var f = Rules(d).freight;
            s.Players[player].Gold -= f.costGold * 1000;
            st.FreightCooldown[player] = f.cooldownTicks;
            st.FreightsCalled[player]++;
            st.Freights.Add(new Freight { Owner = player, Lane = lane, StartTick = s.Tick + f.warningTicks });
        }

        // Whether the owner's end of the lane is its last waypoint (so the freight runs the waypoints backwards).
        static bool Reversed(MatchState s, int owner, int lane)
        {
            var wp = s.Map.Lanes[lane].Waypoints;
            var hall = Geo.TileCenter(s.Map.TownHalls[owner]);
            return Geo.DistSq(Geo.TileCenter(wp[wp.Length - 1]), hall) < Geo.DistSq(Geo.TileCenter(wp[0]), hall);
        }

        static Vec2i Waypoint(MatchState s, int owner, int lane, int i)
        {
            var wp = s.Map.Lanes[lane].Waypoints;
            return Geo.TileCenter(wp[Reversed(s, owner, lane) ? wp.Length - 1 - i : i]);
        }

        static long Isqrt(long v)
        {
            if (v <= 0) return 0;
            long x = v, y = (x + 1) / 2;
            while (y < x) { x = y; y = (x + v / x) / 2; }
            return x;
        }

        /// <summary>The lane's length in milli-tiles, waypoint to waypoint.</summary>
        public static long LaneLength(MatchState s, int lane)
        {
            var wp = s.Map.Lanes[lane].Waypoints;
            long total = 0;
            for (int i = 0; i + 1 < wp.Length; i++) total += Isqrt(Geo.DistSq(Geo.TileCenter(wp[i]), Geo.TileCenter(wp[i + 1])));
            return total;
        }

        /// <summary>The point this many milli-tiles along the lane from the owner's end (clamped to the lane), and the way the lane runs there.</summary>
        public static Vec2i PointAlong(MatchState s, int owner, int lane, long along, out Vec2i dir)
        {
            int n = s.Map.Lanes[lane].Waypoints.Length;
            var a = Waypoint(s, owner, lane, 0);
            dir = new Vec2i(0, 0);
            if (along < 0) along = 0;
            for (int i = 0; i + 1 < n; i++)
            {
                var b = Waypoint(s, owner, lane, i + 1);
                long len = Isqrt(Geo.DistSq(a, b));
                dir = new Vec2i(b.X - a.X, b.Y - a.Y);
                if (along <= len || i + 2 == n)
                {
                    if (len == 0) return a;
                    if (along > len) along = len;
                    return new Vec2i((int)(a.X + (b.X - a.X) * along / len), (int)(a.Y + (b.Y - a.Y) * along / len));
                }
                along -= len;
                a = b;
            }
            return a;
        }

        // How far along the lane (from the owner's end) the point's nearest spot on it lies, and whether the point is within halfWidth of the lane.
        internal static bool OnLane(MatchState s, int owner, int lane, Vec2i p, long halfWidth, out long along)
        {
            int n = s.Map.Lanes[lane].Waypoints.Length;
            long bestSq = long.MaxValue, run = 0;
            along = 0;
            var a = Waypoint(s, owner, lane, 0);
            for (int i = 0; i + 1 < n; i++)
            {
                var b = Waypoint(s, owner, lane, i + 1);
                long dx = b.X - a.X, dy = b.Y - a.Y, lenSq = dx * dx + dy * dy, len = Isqrt(lenSq);
                long t = lenSq == 0 ? 0 : ((p.X - a.X) * dx + (long)(p.Y - a.Y) * dy);
                if (t < 0) t = 0; else if (t > lenSq) t = lenSq;
                long nx = lenSq == 0 ? a.X : a.X + dx * t / lenSq, ny = lenSq == 0 ? a.Y : a.Y + dy * t / lenSq;
                long ex = p.X - nx, ey = p.Y - ny, distSq = ex * ex + ey * ey;
                if (distSq < bestSq) { bestSq = distSq; along = run + (lenSq == 0 ? 0 : len * t / lenSq); }
                run += len;
                a = b;
            }
            return bestSq <= halfWidth * halfWidth;
        }

        static void RunFreights(MatchState s, GameDefs d)
        {
            var st = s.Peoples.Supply;
            var f = Rules(d).freight;
            var train = d.train;
            bool anyDead = false;
            for (int i = st.Freights.Count - 1; i >= 0; i--)
            {
                var run = st.Freights[i];
                if (s.Tick < run.StartTick) continue;
                run.Front += f.speed;
                long lo = run.Front - (long)f.length, hi = run.Front;
                for (int k = 0; k < s.Units.Count; k++)
                {
                    var u = s.Units[k];
                    if (u.Hp <= 0 || !Sides.Hostile(s, u.Owner, run.Owner) || u.Owner < 0 || u.Owner >= s.Players.Length) continue;
                    if (!OnLane(s, run.Owner, run.Lane, u.Pos, f.halfWidth, out long along) || along < lo || along > hi) continue;
                    if (run.Hit.Contains(u.Id)) continue;
                    run.Hit.Add(u.Id);
                    long damage = (train.damageFlat + (long)u.MaxHp * train.damagePercent / 100) * f.trainDamagePercent / 100;
                    if (u.IsHero && !train.killsHeroes && damage >= u.Hp) damage = Math.Max(0, u.Hp - 1);
                    u.Hp -= StreamStats.Hit(s, d, null, u, (int)Math.Min(int.MaxValue, damage), HitFrom.World);
                    if (u.Hp <= 0) { u.TargetEntityId = 0; anyDead = true; }
                }
                if (lo > LaneLength(s, run.Lane)) st.Freights.RemoveAt(i);
            }
            if (anyDead) TrainSystem.RemoveDead(s, d);
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            if (!Active(s)) return;
            var st = s.Peoples.Supply;
            h.Add(st.Depots);
            PeoplesSystem.Add(ref h, st.CutIds);
            PeoplesSystem.Add(ref h, st.CutUntil);
            h.Add(st.FreightCooldown.Length);
            for (int p = 0; p < st.FreightCooldown.Length; p++) { h.Add(st.FreightCooldown[p]); h.Add(st.FreightsCalled[p]); }
            h.Add(st.Freights.Count);
            foreach (var f in st.Freights)
            {
                h.Add(f.Owner); h.Add(f.Lane); h.Add(f.StartTick); h.Add(f.Front);
                PeoplesSystem.Add(ref h, f.Hit);
            }
        }
    }
}
