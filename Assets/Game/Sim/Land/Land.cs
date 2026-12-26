using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Land round: what the ground holds runs out (the Badlands family only). Every forest tile holds wood; a Lumber camp
    /// stands anywhere with trees in reach, its people walk to the nearest tree, cut a load and carry it to a drop-off,
    /// and an emptied tile becomes open ground that can be built on. A gold vein and a wild herd hold a stated amount. In
    /// a town a spent vein or wood still gives land.homeSpentPercent of a load, and any food site gives land.fieldPercent
    /// as a field; outside, a spent vein or wood still gives land.spentYieldPercent, so a camp there is never wasted. Integers only; every choice is
    /// made in a stable order, mirrored for the far town.
    /// </summary>
    public static class Land
    {
        const int TicksPerMinute = 600;

        /// <summary>Whether this match has sites that run out.</summary>
        public static bool On(MatchState s) { return s.Land != null && s.Land.On; }

        static bool Wanted(MapDef map, GameDefs d)
        {
            return d.land != null && d.land.treeWood > 0 && map.Layout == MapLayout.Badlands && map.ResourcePoints != null && map.ResourcePoints.Length > 0;
        }

        /// <summary>The map the match plays on: its own copy of the tiles where they change, so the setup's map stays as made.</summary>
        internal static MapDef Own(MapDef map, GameDefs d) { return Wanted(map, d) ? map.WithOwnTiles() : map; }

        internal static void Init(MatchState s, GameDefs d, bool core)
        {
            s.Land = new LandState();
            if (!Wanted(s.Map, d) || !Gathering.Active(s, d)) return;
            var st = s.Land;
            var r = d.land;
            var points = s.Map.ResourcePoints;
            int n = points.Length;
            st.On = true;
            st.PointLeft = new int[n]; st.PointFull = new int[n]; st.TreeWood = new int[n];
            var trees = new int[n];
            for (int i = 0; i < s.Map.Tiles.Length; i++)
            {
                if (s.Map.Tiles[i] != Terrain.Forest) continue;
                int p = WoodPointAt(s, d, i % s.Map.Width, i / s.Map.Width);
                if (p >= 0) trees[p]++;
            }
            for (int i = 0; i < n; i++)
            {
                int amount = Amount(core && points[i].Kind == Resource.Gold ? d.houseRules.stream.veinGold : core && points[i].Kind == Resource.Food ? d.houseRules.stream.fieldFood : d.land.siteAmount, points[i].Tier);
                if (points[i].Kind == Resource.Wood)
                    st.TreeWood[i] = Math.Max(r.treeWood, Math.Min(Math.Max(r.treeWood, r.treeWoodMax), trees[i] > 0 ? amount / trees[i] : r.treeWood)) * 1000;
                else st.PointFull[i] = st.PointLeft[i] = amount * 1000;
            }
            Ensure(s, d);
            // The Town Walls' first lines are open ground from the start, as they have always been drawn.
            if (FortSystem.Active(s, d))
                for (int p = 0; p < s.Map.TownHalls.Length; p++)
                    foreach (var kv in BotWalls.TownWallOutline(s, d, p, 1)) ClearNow(s, kv.Key);
        }

        static int Amount(List<int> list, int tier)
        {
            return list == null || list.Count == 0 ? 0 : list[Math.Max(0, Math.Min(tier, list.Count - 1))];
        }

        /// <summary>The derived tables, and the open ground of every felled tile on a map that does not have it yet (a
        /// loaded save starts from a new map; the regrown groves go on first).</summary>
        internal static void Ensure(MatchState s, GameDefs d)
        {
            var st = s.Land;
            if (st == null || !st.On || (st.Full != null && st.Full.Length == s.Map.Tiles.Length)) return;
            var map = s.Map;
            st.Full = new int[map.Tiles.Length];
            st.Record = new int[map.Tiles.Length];
            map.TileChanges++;
            for (int i = 0; i < st.Full.Length; i++)
            {
                int p = WoodPointAt(s, d, i % map.Width, i / map.Width);
                st.Full[i] = p >= 0 ? st.TreeWood[p] : d.land.treeWood * 1000;
            }
            for (int k = 0; k < st.Cut.Count; k++)
            {
                int i = st.Cut[k];
                st.Record[i] = k + 1;
                if (st.Taken[k] >= st.Full[i] && map.Tiles[i] == Terrain.Forest && !st.Fallen.Contains(i)) map.Tiles[i] = Terrain.Grass;
            }
        }

        // ---------------- Trees ----------------

        /// <summary>The wood point whose site the tile belongs to (the nearest within land.siteRadius), or -1.</summary>
        static int WoodPointAt(MatchState s, GameDefs d, int x, int y)
        {
            var points = s.Map.ResourcePoints;
            int best = -1, bestDist = d.land.siteRadius * d.land.siteRadius;
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i].Kind != Resource.Wood) continue;
                int dx = points[i].Pos.X - x, dy = points[i].Pos.Y - y, dist = dx * dx + dy * dy;
                if (dist < bestDist || (dist == bestDist && best < 0)) { best = i; bestDist = dist; }
            }
            return best;
        }

        /// <summary>The wood point whose site holds the footprint's centre, or -1 (a camp in free forest).</summary>
        public static int WoodPointOf(MatchState s, GameDefs d, TilePos origin, int w, int h) { return WoodPointAt(s, d, origin.X + w / 2, origin.Y + h / 2); }

        /// <summary>Milli-units of wood left in the tile; 0 where there is no tree.</summary>
        public static int WoodAt(MatchState s, int x, int y)
        {
            var st = s.Land;
            if (!On(s) || !s.Map.InBounds(x, y)) return 0;
            int i = y * s.Map.Width + x;
            if (s.Map.Tiles[i] != Terrain.Forest) return 0;
            int k = st.Record[i], left = st.Full[i] - (k > 0 ? st.Taken[k - 1] : 0);
            return left > 0 ? left : 0;
        }

        /// <summary>Whether a tree stands on the tile to the eye: forest with wood in it, or any forest where nothing runs out.</summary>
        public static bool TreeStands(MatchState s, int x, int y)
        {
            return s.Map.InBounds(x, y) && s.Map.At(x, y) == Terrain.Forest && (!On(s) || WoodAt(s, x, y) > 0);
        }

        /// <summary>The ground at this tile was forest and has been cut bare (stumps).</summary>
        public static bool Stump(MatchState s, int x, int y)
        {
            if (!On(s) || !s.Map.InBounds(x, y)) return false;
            int i = y * s.Map.Width + x, k = s.Land.Record[i];
            return k > 0 && s.Land.Taken[k - 1] >= s.Land.Full[i];
        }

        static void Mix(LandState st, int tile, int taken) { unchecked { st.Hash = (st.Hash * 16777619 ^ tile) * 16777619 ^ taken; } }

        // Takes up to want milli-units out of the tile; an emptied tile falls and waits to be cleared.
        static int Take(MatchState s, int tile, int want)
        {
            var st = s.Land;
            int left = WoodAt(s, tile % s.Map.Width, tile / s.Map.Width), take = Math.Min(left, want);
            if (take <= 0) return 0;
            if (st.Record[tile] == 0) { st.Cut.Add(tile); st.Taken.Add(0); st.Record[tile] = st.Cut.Count; }
            int k = st.Record[tile] - 1;
            st.Taken[k] += take;
            Mix(st, tile, st.Taken[k]);
            if (take < left) return take;
            st.Fallen.Add(tile);
            st.Felled++; st.Version++;
            return take;
        }

        // The tile is open ground now; a regrown grove tile is no longer the Elves'.
        static void Clear(MatchState s, int tile)
        {
            s.Map.Tiles[tile] = Terrain.Grass;
            s.Map.TileChanges++;
            Groves.Cut(s, tile);
        }

        /// <summary>Clears a tree out of the way at once, its wood lost (a wall section goes up there). The caller changes the occupancy.</summary>
        internal static void ClearNow(MatchState s, TilePos t)
        {
            if (!On(s) || !s.Map.InBounds(t.X, t.Y) || s.Map.At(t.X, t.Y) != Terrain.Forest) return;
            int tile = t.Y * s.Map.Width + t.X;
            Take(s, tile, int.MaxValue);
            s.Land.Fallen.Remove(tile);
            Clear(s, tile);
        }

        /// <summary>Groves calls it: new forest stands on the tile, with all its wood.</summary>
        internal static void Regrown(MatchState s, int tile)
        {
            if (!On(s)) return;
            var st = s.Land;
            st.Fallen.Remove(tile);
            int k = st.Record[tile];
            if (k > 0) { st.Taken[k - 1] = 0; Mix(st, tile, 0); }
            st.Version++;
        }

        /// <summary>1 for the first town, -1 for the one past the map's centre: ties mirror, so both seats choose alike.</summary>
        internal static int SideOf(MatchState s, GameDefs d, int player)
        {
            if (player < 0 || player >= s.Map.TownHalls.Length) return 1;
            var o = s.Map.TownHalls[player];
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            long hx = o.X * 2L + hall.width, hy = o.Y * 2L + hall.height;
            return hy > s.Map.Height || (hy == s.Map.Height && hx > s.Map.Width) ? -1 : 1;
        }

        /// <summary>
        /// The tree nearest to the spot (milli-tiles) within reach tiles that still has wood for one more: a tile's index,
        /// or -1. Wood other haulers are on their way to is counted as gone (need milli-units each), self excepted.
        /// </summary>
        public static int NearestTree(MatchState s, GameDefs d, int player, Vec2i from, int reach, int need, Hauler self)
        {
            if (!On(s)) return -1;
            int w = s.Map.Width, cx = from.X / Geo.Tile, cy = from.Y / Geo.Tile, side = SideOf(s, d, player);
            long best = 0, max = (long)reach * Geo.Tile * reach * Geo.Tile;
            int pick = -1;
            for (int y = cy - reach; y <= cy + reach; y++)
                for (int x = cx - reach; x <= cx + reach; x++)
                {
                    int left = WoodAt(s, x, y);
                    if (left <= 0) continue;
                    var c = new Vec2i(x * Geo.Tile + Geo.Tile / 2, y * Geo.Tile + Geo.Tile / 2);
                    long dist = Geo.DistSq(from, c);
                    if (dist > max || (pick >= 0 && (dist > best || (dist == best && (y * w + x) * side > pick * side)))) continue;
                    int tile = y * w + x;
                    if (need > 0 && Promised(s, tile, self) * (long)need >= left) continue;
                    best = dist; pick = tile;
                }
            return pick;
        }

        static int Promised(MatchState s, int tile, Hauler self)
        {
            int n = 0;
            var list = s.Gather.Haulers;
            for (int i = 0; i < list.Count; i++) if (list[i].Tree == tile + 1 && list[i] != self) n++;
            return n;
        }

        /// <summary>Wood standing within land.chopReach of the spot, and what stood there at the start, in milli-units.</summary>
        public static void WoodInReach(MatchState s, GameDefs d, Vec2i at, out long left, out long full)
        {
            left = full = 0;
            if (!On(s)) return;
            int reach = d.land.chopReach, cx = at.X / Geo.Tile, cy = at.Y / Geo.Tile, w = s.Map.Width;
            long max = (long)reach * Geo.Tile * reach * Geo.Tile;
            for (int y = cy - reach; y <= cy + reach; y++)
                for (int x = cx - reach; x <= cx + reach; x++)
                {
                    if (!s.Map.InBounds(x, y) || Geo.DistSq(at, new Vec2i(x * Geo.Tile + Geo.Tile / 2, y * Geo.Tile + Geo.Tile / 2)) > max) continue;
                    int i = y * w + x;
                    if (s.Map.Tiles[i] == Terrain.Forest) { left += WoodAt(s, x, y); full += s.Land.Full[i]; }
                    else if (s.Land.Record[i] > 0) full += s.Land.Full[i];
                }
        }

        /// <summary>Whether any tree with wood stands within land.chopReach of the spot.</summary>
        public static bool AnyTree(MatchState s, GameDefs d, Vec2i at)
        {
            int reach = d.land.chopReach, cx = at.X / Geo.Tile, cy = at.Y / Geo.Tile;
            long max = (long)reach * Geo.Tile * reach * Geo.Tile;
            for (int y = cy - reach; y <= cy + reach; y++)
                for (int x = cx - reach; x <= cx + reach; x++)
                    if (WoodAt(s, x, y) > 0 && Geo.DistSq(at, new Vec2i(x * Geo.Tile + Geo.Tile / 2, y * Geo.Tile + Geo.Tile / 2)) <= max) return true;
            return false;
        }

        /// <summary>Where a Lumber camp may stand: trees in reach of it, and its ground not in the enemy's base.</summary>
        internal static PlacementResult CheckLumber(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            var b = d.buildings[def];
            int rival = Sides.Rival(s, player);
            for (int y = origin.Y; y < origin.Y + b.height; y++)
                for (int x = origin.X; x < origin.X + b.width; x++)
                    if (Placement.Reserved(s, d, rival, new TilePos(x, y))) return PlacementResult.EnemyBase;
            return AnyTree(s, d, Centre(b, origin)) ? PlacementResult.Ok : PlacementResult.NeedsTrees;
        }

        public static Vec2i Centre(BuildingDef b, TilePos origin)
        {
            return new Vec2i(origin.X * Geo.Tile + b.width * Geo.Tile / 2, origin.Y * Geo.Tile + b.height * Geo.Tile / 2);
        }

        // ---------------- Sites ----------------

        /// <summary>A complete wood or gold camp at a worked-out site that still gives part of a load.</summary>
        public static bool Lean(MatchState s, GameDefs d, Building b)
        {
            if (!On(s) || !b.Complete || b.Hp <= 0) return false;
            var kind = Gathering.CampResource(d, b.Def);
            return (kind == Resource.Wood || kind == Resource.Gold) && YieldPercent(s, d, b) < 100;
        }

        /// <summary>What a load from this camp is worth now, in percent: 100 while its site holds anything; then a field's
        /// or a spent home site's share; 0 when there is nothing left to work (its people are free).</summary>
        public static int YieldPercent(MatchState s, GameDefs d, Building camp)
        {
            if (!On(s)) return 100;
            var kind = Gathering.CampResource(d, camp.Def);
            if (kind == Resource.None) return 100;
            int point = Gathering.PointOf(s, d, camp);
            if (kind == Resource.Wood && AnyTree(s, d, Gathering.Centre(d, camp))) return 100;
            return kind != Resource.Wood && point >= 0 && s.Land.PointLeft[point] > 0 ? 100 : SpentPercent(s, d, kind, point, camp.Owner);
        }

        static int SpentPercent(MatchState s, GameDefs d, Resource kind, int point, int player = -1)
        {
            if (kind == Resource.Food) return d.land.fieldPercent;
            int home = point >= 0 && s.Map.ResourcePoints[point].Tier == 0 ? d.land.homeSpentPercent : d.land.spentYieldPercent;
            return kind == Resource.Gold && point >= 0 && player >= 0 ? Math.Max(home, Outworks.ShaftPercent(s, d, player, point)) : home;
        }

        /// <summary>A camp with nothing left to work: it takes no people.</summary>
        public static bool Idle(MatchState s, GameDefs d, Building b)
        {
            return On(s) && Gathering.CampResource(d, b.Def) != Resource.None && YieldPercent(s, d, b) <= 0;
        }

        /// <summary>The point's vein or herd in percent of what it held; for a wood point, the trees of its site.</summary>
        public static int PointPercent(MatchState s, GameDefs d, int point)
        {
            if (!On(s)) return 100;
            var p = s.Map.ResourcePoints[point];
            return p.Kind == Resource.Wood ? WoodPercent(s, d, Geo.TileCenter(p.Pos)) : Percent(s.Land.PointLeft[point], s.Land.PointFull[point]);
        }

        /// <summary>The wood within a camp's reach of the spot, in percent of the start's.</summary>
        public static int WoodPercent(MatchState s, GameDefs d, Vec2i at)
        {
            WoodInReach(s, d, at, out long left, out long full);
            return Percent(left, full);
        }

        // Rounded up, so a site with anything left never reads 0.
        static int Percent(long left, long full) { return full <= 0 ? 0 : (int)((left * 100 + full - 1) / full); }

        /// <summary>What the camp still has to work, in milli-units, and the share of the start's in percent.</summary>
        public static long LeftFor(MatchState s, GameDefs d, Building camp, out int percent)
        {
            percent = 100;
            if (!On(s)) return 0;
            if (Gathering.CampResource(d, camp.Def) == Resource.Wood)
            {
                WoodInReach(s, d, Gathering.Centre(d, camp), out long left, out long full);
                percent = Percent(left, full);
                return left;
            }
            int point = Gathering.PointOf(s, d, camp);
            if (point < 0) { percent = 0; return 0; }
            percent = Percent(s.Land.PointLeft[point], s.Land.PointFull[point]);
            return s.Land.PointLeft[point];
        }

        /// <summary>
        /// A hauler's load leaves the ground: base is its size before bonuses (already a spent site's share). Returns the
        /// part of it the ground gave, in milli-units; a spent site that still gives has no stock to take from.
        /// </summary>
        internal static int TakeLoad(MatchState s, GameDefs d, Hauler h, Building camp, int point, int need)
        {
            int got = need;
            if (h.Kind == Resource.Wood)
            {
                if (Stream.On(s)) { if (h.Tree > 0) Take(s, h.Tree - 1, need * d.houseRules.stream.treePercent / 100); } // the core game: woods last longer, rocks for ever
                else if (h.Tree > 0) got = Take(s, h.Tree - 1, need);
            }
            else if (point >= 0 && h.Kind != Resource.Stone) s.Land.PointLeft[point] = Math.Max(0, s.Land.PointLeft[point] - need);
            Count(s, d, h.Owner, h.Kind, new TilePos(h.Pos.X / Geo.Tile, h.Pos.Y / Geo.Tile), got);
            return got;
        }

        static void Count(MatchState s, GameDefs d, int player, Resource kind, TilePos at, int amount)
        {
            int slot = kind == Resource.Stone ? -1 : player * 3 + (int)kind - 1;
            if (slot < 0 || slot >= 6) return;
            if (Placement.InZone(s, d, player, at)) s.Land.Home[slot] += amount; else s.Land.Away[slot] += amount;
        }

        /// <summary>The builder's armful, from a point's vein or herd: the milli-units there are to carry.</summary>
        internal static int HandTake(MatchState s, GameDefs d, int player, int point, int tree, Resource kind, int want)
        {
            int got;
            if (kind == Resource.Wood && tree >= 0) got = Take(s, tree, want);
            else if (kind != Resource.Wood && s.Land.PointLeft[point] > 0)
            {
                got = Math.Min(want, s.Land.PointLeft[point]);
                if (kind != Resource.Stone) s.Land.PointLeft[point] -= got;
            }
            else got = want * SpentPercent(s, d, kind, point) / 100;
            var at = tree >= 0 ? new TilePos(tree % s.Map.Width, tree / s.Map.Width) : s.Map.ResourcePoints[point].Pos;
            Count(s, d, player, kind, at, got);
            return got;
        }

        /// <summary>Whether the point gives anything at all, if only a spent home site's share.</summary>
        internal static bool Gives(MatchState s, GameDefs d, int point)
        {
            var p = s.Map.ResourcePoints[point];
            if (p.Kind == Resource.Wood) return SpentPercent(s, d, p.Kind, point) > 0 || NearestTree(s, d, 0, Geo.TileCenter(p.Pos), d.land.siteRadius, 0, null) >= 0;
            return s.Land.PointLeft[point] > 0 || SpentPercent(s, d, p.Kind, point) > 0;
        }

        // ---------------- What the player sees ----------------

        /// <summary>What a camp of this kind would have to work at the spot, in milli-units, and for how many minutes a full
        /// crew finds work there (0: nothing, or no drop-off to carry it to).</summary>
        public static int MinutesLeft(MatchState s, GameDefs d, int player, int def, TilePos origin, out long left)
        {
            left = 0;
            var kind = Gathering.CampResource(d, def);
            if (!On(s) || kind == Resource.None) return 0;
            var c = Centre(d.buildings[def], origin);
            int point = Gathering.PointAt(s, d, def, origin);
            if (kind == Resource.Wood) WoodInReach(s, d, c, out left, out _);
            else if (point >= 0) left = s.Land.PointLeft[point];
            var drop = Gathering.Dropoff(s, d, player, c);
            if (drop == null || left <= 0) return 0;
            long way = Gathering.Sqrt(Geo.DistSq(c, MovementSystem.NearestPoint(d, drop, c)));
            if (kind == Resource.Wood) way += d.land.chopReach * Geo.Tile / 2; // to a tree on the far side, half the time
            long trip = 2 * way / Math.Max(1, d.gather.haulerSpeed) + d.gather.loadTicks;
            long perMinute = (long)d.buildings[def].workers * d.gather.haulerLoad * 1000 * Gathering.RichnessAt(s, d, point) / 100 * TicksPerMinute / Math.Max(1, trip);
            if (point >= 0) perMinute = Math.Min(perMinute, EconSystem.PointPerMinute(s, d, point));
            return perMinute <= 0 ? 0 : (int)Math.Max(1, (left + perMinute / 2) / perMinute);
        }

        /// <summary>The nearest site of this kind to the player's hall that nobody works and that still holds more than the
        /// warning share, outside the enemy's base; -1 for none.</summary>
        public static int FreeSite(MatchState s, GameDefs d, int player, Resource kind)
        {
            var points = s.Map.ResourcePoints;
            var hall = Defence.HallCentre(s, d, player);
            int best = -1;
            long bestDist = 0;
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i].Kind != kind || Gathering.InEnemyBase(s, d, player, i) || Gathering.ClaimedBy(s, d, i) != null) continue;
                if (PointPercent(s, d, i) <= d.land.warnPercent) continue;
                long dist = Geo.DistSq(hall, Geo.TileCenter(points[i].Pos));
                if (best >= 0 && dist >= bestDist) continue;
                best = i; bestDist = dist;
            }
            return best;
        }

        // ---------------- Step ----------------

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!On(s)) return;
            var st = s.Land;
            Ensure(s, d);
            if (st.Fallen.Count > 0 && ++st.ClearTimer >= d.land.clearEveryTicks)
            {
                st.ClearTimer = 0;
                foreach (int tile in st.Fallen) Clear(s, tile);
                st.Fallen.Clear();
                st.Version++;
                s.Occupancy.Version++; // the paths, and what may be built where, see the open ground
            }
            // Wild food nobody works comes back, once a second; not in the core game.
            if (Stream.On(s) || s.Tick % 10 != 0 || d.land.wildFoodPerMinute <= 0) return;
            var points = s.Map.ResourcePoints;
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i].Kind != Resource.Food || st.PointLeft[i] >= st.PointFull[i] || Gathering.ClaimedBy(s, d, i) != null) continue;
                st.PointLeft[i] = Math.Min(st.PointFull[i], st.PointLeft[i] + d.land.wildFoodPerMinute * 1000 * 10 / TicksPerMinute);
            }
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            if (!On(s)) return;
            var st = s.Land;
            for (int i = 0; i < st.PointLeft.Length; i++) { h.Add(st.PointLeft[i]); h.Add(st.TreeWood[i]); }
            h.Add(st.Cut.Count); h.Add(st.Hash); h.Add(st.Fallen.Count); h.Add(st.ClearTimer); h.Add(st.Felled); h.Add(st.Version);
            for (int i = 0; i < 6; i++) { h.Add(st.Home[i]); h.Add(st.Away[i]); }
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.land;
            if (r == null || r.treeWood <= 0) return;
            Outworks.Validate(d, errors);
            if (r.siteAmount == null || r.siteAmount.Count == 0) errors.Add("land.siteAmount needs at least one amount");
            if (r.chopReach < 2 || r.chopReach > 20) errors.Add("land.chopReach must be 2 to 20");
            if (r.siteRadius < 1 || r.clearEveryTicks < 1) errors.Add("land.siteRadius and land.clearEveryTicks must be 1 or more");
            if (r.spentYieldPercent < 0 || r.spentYieldPercent > 100) errors.Add("land.spentYieldPercent must be 0 to 100");
            if (r.homeSpentPercent <= 0 || r.fieldPercent <= 0) errors.Add("land.homeSpentPercent and land.fieldPercent must be above 0: a town must always have something to come back with");
        }
    }
}
