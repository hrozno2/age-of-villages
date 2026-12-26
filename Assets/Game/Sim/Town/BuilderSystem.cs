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
                b.Path = FindPath(s, d, b, (x, y) => Placement.Beside(site.Origin, def, x, y));
                b.PathIndex = 0;
                b.PathBuildingId = site.Id;
                b.PathVersion = s.Occupancy.Version;
            }
            // No route: wait. Placement refuses anything that would strand a queued site, and occupancy changes retry.
            if (b.Path == null) return;

            while (b.PathIndex < b.Path.Count && At(b.Pos, b.Path[b.PathIndex])) b.PathIndex++;
            if (b.PathIndex < b.Path.Count) { Walk(b, WeatherSystem.WorkSpeed(s, d, b.Pos, d.rules.builderSpeed)); return; } // weather mechanics round: heat and snow

            // Weather mechanics round: a tick counts for 0, 1 or 2 ticks of work in heat or snow; always 1 otherwise.
            for (int n = WeatherSystem.WorkSteps(s, d, b.Pos) + RuckusSystem.ExtraWork(s, d, b.Owner); n > 0; n--) // peoples round: the Ruckus speeds the builder
                if (Build(s, d, b, site, def)) return;
        }

        // One tick of work on the site; true when that finished it.
        static bool Build(MatchState s, GameDefs d, Builder b, Building site, BuildingDef def)
        {
            if (!Grow(s, d, site, def)) return false;
            b.Queue.RemoveAt(0);
            return true;
        }

        /// <summary>
        /// One tick of work on an unfinished site (a builder's, a gallery dig, a Spire going up); true when it finished it.
        /// Hp grows by the step in the build curve, so damage taken while under construction is kept. The curve rises to
        /// the site's max health when that is below the def's (rain or ash lower it), and hp never passes the max: a site
        /// that grew while the weather was off keeps no more than the max when it comes on.
        /// </summary>
        internal static bool Grow(MatchState s, GameDefs d, Building site, BuildingDef def)
        {
            int top = CurveTop(s, d, site, def);
            int prev = BuiltHp(top, def.buildTicks, site.BuildProgress);
            site.BuildProgress++;
            if (site.BuildProgress >= def.buildTicks)
            {
                site.Complete = true;
                int max = TownTech.MaxHp(s, d, site); // town-wall round: a stronger watchtower on Badlands
                site.Hp += max - prev;
                if (site.Hp > max) site.Hp = max;
                return true;
            }
            site.Hp += BuiltHp(top, def.buildTicks, site.BuildProgress) - prev;
            if (site.Hp > top) site.Hp = top;
            return false;
        }

        /// <summary>The health an unfinished site's curve rises to: the def's, or its max health when that is lower.</summary>
        internal static int CurveTop(MatchState s, GameDefs d, Building site, BuildingDef def)
        {
            return System.Math.Min(def.hp, TownTech.MaxHp(s, d, site));
        }

        // Hp an undamaged site has after this many build ticks: max(1, top * progress / buildTicks). New sites start at 1.
        static int BuiltHp(int top, int buildTicks, int progress)
        {
            if (buildTicks <= 0) return 1;
            long hp = (long)top * progress / buildTicks;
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
                b.Path = FindPath(s, d, b, fits);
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
        // The core game: it walks on to the tile ahead instead. (On the very edge of a tile only a builder walking towards the
        // map's first corner stepped back, so one town's builder lost time and the other's did not.)
        // Also the core game: shut in or shut out by the own buildings, it goes over the own sites, or else through the own houses.
        static List<TilePos> FindPath(MatchState s, GameDefs d, Builder b, System.Func<int, int, bool> fits)
        {
            var path = FindPath(s, d, b, fits, (x, y) => Placement.Walkable(s, x, y));
            if (path != null || !Stream.On(s)) return path;
            return FindPath(s, d, b, fits, (x, y) => Placement.Walkable(s, x, y) || Own(s, b, x, y, false))
                ?? FindPath(s, d, b, fits, (x, y) => Placement.Walkable(s, x, y) || Own(s, b, x, y, true));
        }

        static bool Own(MatchState s, Builder b, int x, int y, bool finished)
        {
            var there = s.Map.InBounds(x, y) ? Find(s, s.Occupancy.BuildingAt(new TilePos(x, y))) : null;
            return there != null && there.Owner == b.Owner && (finished || !there.Complete);
        }

        // Kept between searches, so a town that changes every second makes no garbage; every search fills Parent anew.
        [System.ThreadStatic] static int[] Parent;
        [System.ThreadStatic] static int[] Queue;

        static List<TilePos> FindPath(MatchState s, GameDefs d, Builder b, System.Func<int, int, bool> fits, System.Func<int, int, bool> open)
        {
            var map = s.Map;
            int w = map.Width;
            var from = new TilePos(b.Pos.X / Geo.Tile, b.Pos.Y / Geo.Tile);
            if (Stream.On(s) && b.Path != null && b.PathIndex < b.Path.Count && Placement.Walkable(s, b.Path[b.PathIndex].X, b.Path[b.PathIndex].Y)) from = b.Path[b.PathIndex];
            int sx = from.X, sy = from.Y, turn = Stream.Turn(s, d, b.Owner);
            if (!map.InBounds(sx, sy)) return null;

            int tiles = w * map.Height;
            if (Parent == null || Parent.Length < tiles) { Parent = new int[tiles]; Queue = new int[tiles]; }
            var parent = Parent; var queue = Queue;
            for (int i = 0; i < tiles; i++) parent[i] = -1;
            int head = 0, tail = 0, start = sy * w + sx, goal = -1;
            parent[start] = start;
            queue[tail++] = start;

            while (head < tail)
            {
                int c = queue[head++];
                int cx = c % w, cy = c / w;
                if (open(cx, cy) && fits(cx, cy)) { goal = c; break; }
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + Placement.Dx[k] * turn, ny = cy + Placement.Dy[k] * turn;
                    if (!open(nx, ny)) continue;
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
