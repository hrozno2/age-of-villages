using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The "stone" block of houseRules.stream: the core game's fourth resource, its buildings and what everything costs with it.</summary>
    [Serializable]
    public class StoneRules
    {
        /// <summary>The camp that gathers stone (the Quarry).</summary>
        public string quarry;
        /// <summary>Stone a town starts with.</summary>
        public int start;
        /// <summary>Where a town's rock lies, in tiles from its hall's middle toward the map's near corner.</summary>
        public int spotX, spotY;
        /// <summary>The big rocks out in the country, the same for every town: tiles from the map's corner behind the hall, and how rich.</summary>
        public List<WildRock> wild;
        /// <summary>A load of stone, in percent of any other: nearly everything costs stone and rocks are few, so a load is a little bigger.</summary>
        public int loadPercent;
        /// <summary>How many tiles a Generator reaches here, in place of its def's number.</summary>
        public int powerRadius;
        /// <summary>The Quarry and the camps' helpers.</summary>
        public List<BuildingDef> buildings;
        /// <summary>Which helper stands by which camp, beside the Windmill (see <see cref="Mills"/>).</summary>
        public List<MillPair> mills;
        /// <summary>What buildings, Town Hall levels (hall2, hall3), wall levels (wall1 to wall3) and upgrades cost here.</summary>
        public List<StonePrice> prices;
    }

    [Serializable]
    public class WildRock
    {
        public int x, y, tier;
    }

    [Serializable]
    public class StonePrice
    {
        public string id;
        public int wood, stone, gold;
    }

    /// <summary>
    /// Stone in the core game: every town has one big rock in the corner behind its Town Hall and more lie out in the country, a Quarry works them, and most things cost wood and
    /// stone. A map without resource points has none of it and keeps the old prices.
    /// </summary>
    public static class StreamStone
    {
        static StoneRules Rules(GameDefs d) { return d.houseRules == null || d.houseRules.stream == null ? null : d.houseRules.stream.stone; }

        /// <summary>Whether this match has stone.</summary>
        public static bool On(MatchState s, GameDefs d) { return Stream.On(s) && Quarry(d) >= 0 && Gathering.Active(s, d); }

        /// <summary>The Quarry's def, or -1 outside the core game.</summary>
        public static int Quarry(GameDefs d) { var r = Rules(d); return r == null ? -1 : DefIndex.Building(d, r.quarry); }

        /// <summary>Whether the building exists only with stone.</summary>
        internal static bool Own(GameDefs d, string id) { var r = Rules(d); return r != null && r.buildings.Exists(b => b.id == id); }

        /// <summary>Only for a match that plays the core game: these defs are its own copy. Doing it twice changes nothing more.</summary>
        internal static void Extend(GameDefs d, MapDef map)
        {
            var r = Rules(d);
            if (r == null || d.gather == null || map == null || map.ResourcePoints == null || map.ResourcePoints.Length == 0) return;
            foreach (var b in r.buildings) if (DefIndex.Building(d, b.id) < 0) d.buildings.Add(b);
            if (!d.gather.camps.Exists(c => c.building == r.quarry)) d.gather.camps.Add(new GatherCampDef { building = r.quarry, resource = "Stone" });
            if (d.mills != null) d.mills.more = r.mills;
            foreach (var b in d.buildings) if (b.powerRadius > 0) b.powerRadius = r.powerRadius;
            foreach (var p in r.prices) Price(d, p);
        }

        // One of the buildings; the three that help heroes join them only later as the match starts.
        static BuildingDef Find(GameDefs d, string id)
        {
            int i = DefIndex.Building(d, id);
            if (i >= 0) return d.buildings[i];
            var wells = d.frontier == null ? null : d.frontier.wells;
            return wells == null ? null : wells.kinds.Find(k => k.building.id == id)?.building;
        }

        static void Price(GameDefs d, StonePrice p)
        {
            var b = Find(d, p.id);
            if (b != null) { b.costWood = p.wood; b.costStone = p.stone; b.costGold = p.gold; return; }
            if (p.id.StartsWith("hall")) { var h = d.tech.hallTiers[p.id[4] - '1']; h.costWood = p.wood; h.costStone = p.stone; h.costGold = p.gold; return; }
            if (p.id.StartsWith("wall")) { var w = d.fort.wallLevels[p.id[4] - '1']; w.costWood = p.wood; w.costStone = p.stone; w.costGold = p.gold; return; }
            var u = d.houseRules.stream.upgrades.Find(x => x.id == p.id);
            u.costWood = p.wood; u.costStone = p.stone; u.costGold = p.gold;
        }

        /// <summary>The stone a town starts with, in whole units.</summary>
        internal static int Start(GameDefs d, bool core) { return core && Quarry(d) >= 0 ? Rules(d).start : 0; }

        /// <summary>The match's own map with a rock for every town, added after the map's other points; the map as it is outside the core game.</summary>
        internal static MapDef WithRocks(MapDef map, GameDefs d, bool core)
        {
            if (!core || Quarry(d) < 0 || map.ResourcePoints == null || map.ResourcePoints.Length == 0) return map;
            var own = map.WithOwnTiles();
            var points = new List<ResourcePoint>(map.ResourcePoints);
            var hall = d.buildings[DefIndex.Building(d, Placement.TownHallId)];
            foreach (var at in map.TownHalls)
            {
                var c = new TilePos(at.X + hall.width / 2, at.Y + hall.height / 2);
                int sx = c.X * 2 < map.Width ? -1 : 1, sy = c.Y * 2 < map.Height ? -1 : 1;
                points.Add(new ResourcePoint { Pos = Spot(map, d, points, at, hall, c, sx, sy), Kind = Resource.Stone, Tier = 0 });
            }
            // Which corner each town sits in; a town in the middle has no country behind it.
            var corners = new List<TilePos>();
            foreach (var at in map.TownHalls)
            {
                int cx = at.X + hall.width / 2, cy = at.Y + hall.height / 2;
                if (Math.Abs(cx * 2 - map.Width) >= map.Width / 4) corners.Add(new TilePos(cx * 2 < map.Width ? 1 : -1, cy * 2 < map.Height ? 1 : -1));
            }
            foreach (var w in Rules(d).wild) Wild(own, points, corners, w);
            own.ResourcePoints = points.ToArray();
            return own;
        }

        // The free ground nearest the wanted spot, looked for the same way from every corner, so all towns mirror.
        static TilePos Spot(MapDef map, GameDefs d, List<ResourcePoint> points, TilePos at, BuildingDef hall, TilePos c, int sx, int sy)
        {
            var r = Rules(d);
            for (int ring = 0; ring <= 12; ring++)
                for (int j = -ring; j <= ring; j++)
                    for (int i = -ring; i <= ring; i++)
                    {
                        if (Math.Max(Math.Abs(i), Math.Abs(j)) != ring) continue;
                        var t = new TilePos(c.X + sx * (r.spotX + i), c.Y + sy * (r.spotY + j));
                        if (Free(map, points, at, hall, t)) return t;
                    }
            return new TilePos(c.X + sx * r.spotX, c.Y + sy * r.spotY);
        }

        // A rock in the country for every town at the same distance, on the nearest open ground that all of them have, with the
        // trees, sand and snow round it gone; none where there is no such ground.
        static void Wild(MapDef own, List<ResourcePoint> points, List<TilePos> corners, WildRock w)
        {
            for (int ring = 0; ring <= 24; ring++)
                for (int j = -ring; j <= ring; j++)
                    for (int i = -ring; i <= ring; i++)
                    {
                        if (Math.Max(Math.Abs(i), Math.Abs(j)) != ring) continue;
                        var spots = corners.ConvertAll(c => new TilePos(c.X > 0 ? w.x + i : own.Width - 1 - w.x - i, c.Y > 0 ? w.y + j : own.Height - 1 - w.y - j));
                        if (!spots.TrueForAll(t => Open(own, points, t) && spots.FindAll(o => Apart(o, t) < 9).Count == 1)) continue;
                        foreach (var t in spots)
                        {
                            for (int y = t.Y - 3; y <= t.Y + 3; y++)
                                for (int x = t.X - 3; x <= t.X + 3; x++)
                                    if (own.At(x, y) == Terrain.Forest || own.At(x, y) == Terrain.Dune) own.Tiles[y * own.Width + x] = Terrain.Grass;
                            points.Add(new ResourcePoint { Pos = t, Kind = Resource.Stone, Tier = w.tier });
                        }
                        return;
                    }
        }

        static bool Open(MapDef map, List<ResourcePoint> points, TilePos t)
        {
            for (int y = t.Y - 3; y <= t.Y + 3; y++)
                for (int x = t.X - 3; x <= t.X + 3; x++)
                    if (!map.InBounds(x, y) || (TerrainRules.Unbuildable(map.At(x, y)) && map.At(x, y) != Terrain.Dune)) return false; // sand and deep snow are cleared like the trees
            foreach (var p in points) if (Apart(p.Pos, t) < 9) return false;
            foreach (var p in map.Points) if (Apart(p, t) < 8) return false;
            foreach (var l in map.LaneTowers) if (Apart(l.Origin, t) < 6) return false;
            if (map.Camps != null) foreach (var c in map.Camps) if (Apart(c.Pos, t) < 8) return false;
            foreach (var lane in map.Lanes)
                for (int i = 0; i + 1 < lane.Waypoints.Length; i++)
                {
                    var a = lane.Waypoints[i]; var b = lane.Waypoints[i + 1];
                    int n = Math.Max(1, Apart(a, b));
                    for (int k = 0; k <= n; k++) if (Apart(new TilePos(a.X + (b.X - a.X) * k / n, a.Y + (b.Y - a.Y) * k / n), t) < 5) return false;
                }
            return true;
        }

        static int Apart(TilePos a, TilePos b) { return Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)); }

        static bool Free(MapDef map, List<ResourcePoint> points, TilePos hallAt, BuildingDef hall, TilePos t)
        {
            for (int y = t.Y - 1; y <= t.Y + 1; y++)
                for (int x = t.X - 1; x <= t.X + 1; x++)
                {
                    if (!map.InBounds(x, y) || map.At(x, y) == Terrain.Forest || TerrainRules.Unbuildable(map.At(x, y))) return false;
                    if (x >= hallAt.X - 1 && x <= hallAt.X + hall.width && y >= hallAt.Y - 1 && y <= hallAt.Y + hall.height) return false; // a way round the hall
                }
            foreach (var p in points) if (p.Kind != Resource.Wood && Math.Max(Math.Abs(p.Pos.X - t.X), Math.Abs(p.Pos.Y - t.Y)) < 5) return false;
            return true;
        }

        /// <summary>The rock's own ground is kept for the Quarry and its Stonecutter: nothing else goes on it.</summary>
        internal static PlacementResult CheckPlace(MatchState s, GameDefs d, int def, TilePos origin)
        {
            if (!On(s, d) || def == Quarry(d) || Mills.Fits(d, def, Quarry(d))) return PlacementResult.Ok;
            var b = d.buildings[def];
            foreach (var p in s.Map.ResourcePoints)
                if (p.Kind == Resource.Stone && origin.X <= p.Pos.X + 1 && origin.X + b.width > p.Pos.X - 1 && origin.Y <= p.Pos.Y + 1 && origin.Y + b.height > p.Pos.Y - 1) return PlacementResult.RockKept;
            return PlacementResult.Ok;
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = Rules(d);
            if (r == null) return;
            if (r.buildings == null || r.mills == null || r.prices == null || r.wild == null) { errors.Add("houseRules.stream.stone needs buildings, mills, prices and wild"); return; }
            if (!r.buildings.Exists(b => b.id == r.quarry)) errors.Add("houseRules.stream.stone.quarry '" + r.quarry + "' is not one of its buildings");
            if (r.start < 0 || r.powerRadius < 1) errors.Add("houseRules.stream.stone: start must not be negative and powerRadius at least 1");
            foreach (var m in r.mills) if (!Own(d, m.mill) || (!Own(d, m.field) && DefIndex.Building(d, m.field) < 0)) errors.Add("houseRules.stream.stone.mills: '" + m.mill + "' or '" + m.field + "' is not a building");
            foreach (var p in r.prices)
            {
                bool known = Own(d, p.id) || Find(d, p.id) != null || StreamKinds.Own(d, p.id) || d.houseRules.stream.upgrades.Exists(u => u.id == p.id)
                    || (p.id.Length == 5 && ((p.id.StartsWith("hall") && p.id[4] >= '1' && p.id[4] - '1' < d.tech.hallTiers.Count) || (p.id.StartsWith("wall") && p.id[4] >= '1' && p.id[4] - '1' < d.fort.wallLevels.Count)));
                if (!known) errors.Add("houseRules.stream.stone.prices: '" + p.id + "' is nothing to buy");
                if (p.wood < 0 || p.stone < 0 || p.gold < 0) errors.Add("houseRules.stream.stone.prices '" + p.id + "' must not be negative");
            }
        }
    }
}
