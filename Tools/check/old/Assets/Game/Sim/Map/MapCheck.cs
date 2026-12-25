using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Maps round: whether a Badlands-family map is fit to play. Fair: the tiles, towers, camps and resource points are
    /// point-symmetric about the centre and the boss stands as far from both halls. Connected: every open tile is
    /// reachable from the first hall (so from the second), every lane's road is open end to end, every tower, camp and
    /// resource point stands on open ground, and the towns hold no new terrain. The generator redraws a map that fails.
    /// </summary>
    public static class MapCheck
    {
        public static bool Sound(MapDef map, out string why)
        {
            why = null;
            int n = map.Width, count = n * map.Height;
            var t = map.Tiles;
            if (map.Width != map.Height || t == null || t.Length != count) { why = "not a square map"; return false; }
            for (int i = 0; i < count / 2; i++)
                if (t[i] != t[count - 1 - i]) { why = "tile " + (i % n) + "," + (i / n) + " is not its mirror's"; return false; }

            var reach = BadlandsFamily.Reach(t, new TilePos(15, 13));
            for (int i = 0; i < count; i++)
                if (!reach[i] && !TerrainRules.IsBlocking(t[i])) { why = "open tile " + (i % n) + "," + (i / n) + " cannot be reached"; return false; }
            if (!reach[(n - 14) * n + (n - 16)]) { why = "the second hall cannot be reached"; return false; }

            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var k = t[y * n + x];
                    if (k >= Terrain.Water && (MapGenerator.InZone(x, y) || MapGenerator.InZone(n - 1 - x, n - 1 - y)))
                    { why = "new terrain in a town at " + x + "," + y; return false; }
                    for (int l = 0; l < map.Lanes.Length; l++)
                    {
                        if (TerrainRules.IsBlocking(k) && LaneCorridor.Contains(map, l, x, y, 1)) { why = "lane " + l + " is blocked at " + x + "," + y; return false; }
                        // Hazards round: no lava on a road or within a tile of its edge (a road is two tiles either side of its line).
                        if (k == Terrain.Lava && LaneCorridor.Contains(map, l, x, y, LavaOffLane)) { why = "lane " + l + " runs by lava at " + x + "," + y; return false; }
                    }
                }

            var towers = map.LaneTowers;
            for (int i = 0; i < towers.Length; i++)
            {
                var o = towers[i].Origin;
                if (!Open(map, o.X - 1, o.Y - 1, o.X + 2, o.Y + 2)) { why = "tower " + i + " is not on open ground"; return false; }
                var m = new TilePos(n - 2 - o.X, n - 2 - o.Y);
                bool paired = false;
                for (int j = 0; j < towers.Length; j++)
                    if (towers[j].Origin.X == m.X && towers[j].Origin.Y == m.Y && towers[j].Owner == 1 - towers[i].Owner
                        && towers[j].Tier == towers[i].Tier && towers[j].Lane == map.Lanes.Length - 1 - towers[i].Lane) paired = true;
                if (!paired) { why = "tower " + i + " has no mirror"; return false; }
                for (int j = i + 1; j < towers.Length; j++)
                    if (Math.Abs(towers[j].Origin.X - o.X) < 3 && Math.Abs(towers[j].Origin.Y - o.Y) < 3) { why = "towers " + i + " and " + j + " overlap"; return false; }
            }

            var camps = map.Camps ?? new CampSite[0];
            int bosses = 0;
            foreach (var c in camps)
            {
                if (!Open(map, c.Pos.X - 2, c.Pos.Y - 2, c.Pos.X + 2, c.Pos.Y + 2)) { why = c.Kind + " camp at " + c.Pos.X + "," + c.Pos.Y + " is not on open ground"; return false; }
                if (c.Kind == BadlandsFamily.Boss)
                {
                    bosses++;
                    if (c.Pos.X + c.Pos.Y != n - 1) { why = "the boss is nearer one hall"; return false; }
                    continue;
                }
                // The boss's twin (a large camp on the boss's mirror spot) pairs with the boss.
                bool paired = false;
                foreach (var o in camps)
                    if ((o.Kind == c.Kind || (c.Kind != "small" && o.Kind == BadlandsFamily.Boss)) && o.Pos.X == n - 1 - c.Pos.X && o.Pos.Y == n - 1 - c.Pos.Y) paired = true;
                if (!paired) { why = c.Kind + " camp at " + c.Pos.X + "," + c.Pos.Y + " has no mirror"; return false; }
            }
            if (bosses != 1) { why = bosses + " bosses"; return false; }

            var points = map.ResourcePoints ?? new ResourcePoint[0];
            if (points.Length % 2 != 0) { why = "an odd number of resource points"; return false; }
            int half = points.Length / 2;
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                if (!Open(map, p.Pos.X - 1, p.Pos.Y - 1, p.Pos.X + 1, p.Pos.Y + 1)) { why = "resource point " + i + " is not on open ground"; return false; }
                if (i < half)
                {
                    var q = points[half + i];
                    if (q.Kind != p.Kind || q.Tier != p.Tier || q.Pos.X != n - 1 - p.Pos.X || q.Pos.Y != n - 1 - p.Pos.Y) { why = "resource point " + i + " has no mirror"; return false; }
                }
                if (p.Tier == 0) continue;
                foreach (var c in camps)
                {
                    int dx = c.Pos.X - p.Pos.X, dy = c.Pos.Y - p.Pos.Y;
                    if (dx * dx + dy * dy < 81) { why = "resource point " + i + " is within nine tiles of a camp"; return false; }
                }
            }
            return true;
        }

        /// <summary>Hazards round: lava keeps at least this many tiles from every lane's centre line.</summary>
        public const int LavaOffLane = 4;

        // Every tile of the box is on the map and open (no water or mesa), and none is lava.
        static bool Open(MapDef map, int x0, int y0, int x1, int y1)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (!map.InBounds(x, y) || TerrainRules.IsBlocking(map.At(x, y)) || map.At(x, y) == Terrain.Lava) return false;
            return true;
        }
    }
}
