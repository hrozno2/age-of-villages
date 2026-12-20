using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Each master builder works the head of its queue: it walks a 4-connected shortest path to the nearest free tile
    /// beside the site, then adds one tick of progress per tick until the building is complete.
    /// </summary>
    public static class BuilderSystem
    {
        public static void Step(MatchState s, GameDefs d)
        {
            for (int i = 0; i < s.Builders.Length; i++) Work(s, d, s.Builders[i]);
        }

        static void Work(MatchState s, GameDefs d, Builder b)
        {
            var site = HeadSite(s, b);
            if (site == null)
            {
                if (!HandGather.Work(s, d, b)) { b.Path = null; b.PathBuildingId = 0; }
                return;
            }
            var def = d.buildings[site.Def];

            if (b.PathBuildingId != site.Id || b.PathVersion != s.Occupancy.Version)
            {
                b.Path = FindPath(s, b, (x, y) => Placement.Beside(site.Origin, def, x, y));
                b.PathIndex = 0;
                b.PathBuildingId = site.Id;
                b.PathVersion = s.Occupancy.Version;
            }
            // No route: wait. Placement refuses anything that would strand a queued site, and occupancy changes retry.
            if (b.Path == null) return;

            while (b.PathIndex < b.Path.Count && At(b.Pos, b.Path[b.PathIndex])) b.PathIndex++;
            if (b.PathIndex < b.Path.Count) { Walk(b, WeatherSystem.WorkSpeed(s, d, b.Pos, d.rules.builderSpeed)); return; } // weather mechanics round: heat and snow

            // Weather mechanics round: a tick counts for 0, 1 or 2 ticks of work in heat or snow; always 1 otherwise.
            for (int n = WeatherSystem.WorkSteps(s, d, b.Pos) + RuckusSystem.ExtraWork(s, d, b.Owner) + Openings.ExtraWork(s, d, b.Owner); n > 0; n--) // peoples round: the Ruckus speeds the builder
                if (Build(s, d, b, site, def)) return;
        }

        // One tick of work on the site; true when that finished it.
        static bool Build(MatchState s, GameDefs d, Builder b, Building site, BuildingDef def)
        {
            // Hp grows by the step in the build curve, so damage taken while under construction is kept.
            int prev = BuiltHp(def, site.BuildProgress);
            site.BuildProgress++;
            if (site.BuildProgress >= def.buildTicks)
            {
                site.Complete = true;
                site.Hp += def.hp - prev;
                site.Hp += TownTech.MaxHp(s, d, site) - def.hp; // town-wall round: a stronger watchtower on Badlands
                b.Queue.RemoveAt(0);
                return true;
            }
            site.Hp += BuiltHp(def, site.BuildProgress) - prev;
            return false;
        }

        // Hp an undamaged site has after this many build ticks: max(1, hp * progress / buildTicks). New sites start at 1.
        static int BuiltHp(BuildingDef def, int progress)
        {
            if (def.buildTicks <= 0) return 1;
            long hp = (long)def.hp * progress / def.buildTicks;
            return hp < 1 ? 1 : (int)hp;
        }

        // The building for the head order, dropping orders whose site is gone, destroyed (Hp <= 0) or somehow already complete.
        static Building HeadSite(MatchState s, Builder b)
        {
            while (b.Queue.Count > 0)
            {
                var site = Find(s, b.Queue[0].BuildingId);
                if (site != null && site.Hp > 0 && !site.Complete) return site;
                b.Queue.RemoveAt(0);
            }
            return null;
        }

        static Building Find(MatchState s, int id)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Id == id) return s.Buildings[i];
            return null;
        }

        static bool At(Vec2i pos, TilePos t)
        {
            var c = Geo.TileCenter(t);
            return pos.X == c.X && pos.Y == c.Y;
        }

        // Spends up to speed milli-tiles moving through the path's tile centres, X first then Y.
        // Consecutive waypoints differ along one axis, so the builder never cuts across a corner tile.
        static void Walk(Builder b, int speed)
        {
            int left = speed;
            while (left > 0 && b.PathIndex < b.Path.Count)
            {
                var target = Geo.TileCenter(b.Path[b.PathIndex]);
                b.Pos.X = Approach(b.Pos.X, target.X, ref left);
                b.Pos.Y = Approach(b.Pos.Y, target.Y, ref left);
                if (b.Pos.X == target.X && b.Pos.Y == target.Y) b.PathIndex++;
            }
        }

        static int Approach(int from, int to, ref int left)
        {
            int gap = to - from;
            int step = gap < 0 ? -gap : gap;
            if (step > left) step = left;
            left -= step;
            return gap < 0 ? from - step : from + step;
        }

        /// <summary>
        /// One tick of the builder's way to a tile that fits; true once they stand there. Key names the goal in the path
        /// cache: building ids are positive, so gathering by hand uses negative ones.
        /// </summary>
        internal static bool GoTo(MatchState s, GameDefs d, Builder b, int key, System.Func<int, int, bool> fits)
        {
            if (b.PathBuildingId != key || b.PathVersion != s.Occupancy.Version)
            {
                b.Path = FindPath(s, b, fits);
                b.PathIndex = 0;
                b.PathBuildingId = key;
                b.PathVersion = s.Occupancy.Version;
            }
            if (b.Path == null) return false;
            while (b.PathIndex < b.Path.Count && At(b.Pos, b.Path[b.PathIndex])) b.PathIndex++;
            if (b.PathIndex >= b.Path.Count) return true;
            Walk(b, WeatherSystem.WorkSpeed(s, d, b.Pos, d.rules.builderSpeed));
            return false;
        }

        // Breadth-first from the builder's tile to the nearest walkable tile beside the site; ties go to search order.
        // The path starts with the builder's own tile, so a builder caught between tiles first returns to its centre.
        static List<TilePos> FindPath(MatchState s, Builder b, System.Func<int, int, bool> fits)
        {
            var map = s.Map;
            int w = map.Width;
            int sx = b.Pos.X / Geo.Tile, sy = b.Pos.Y / Geo.Tile;
            if (!map.InBounds(sx, sy)) return null;

            var parent = new int[w * map.Height];
            for (int i = 0; i < parent.Length; i++) parent[i] = -1;
            var queue = new int[parent.Length];
            int head = 0, tail = 0, start = sy * w + sx, goal = -1;
            parent[start] = start;
            queue[tail++] = start;

            while (head < tail)
            {
                int c = queue[head++];
                int cx = c % w, cy = c / w;
                if (Placement.Walkable(s, cx, cy) && fits(cx, cy)) { goal = c; break; }
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + Placement.Dx[k], ny = cy + Placement.Dy[k];
                    if (!Placement.Walkable(s, nx, ny)) continue;
                    int n = ny * w + nx;
                    if (parent[n] >= 0) continue;
                    parent[n] = c;
                    queue[tail++] = n;
                }
            }
            if (goal < 0) return null;

            var path = new List<TilePos>();
            for (int c = goal; ; c = parent[c])
            {
                path.Add(new TilePos(c % w, c / w));
                if (c == start) break;
            }
            path.Reverse();
            return path;
        }
    }
}
