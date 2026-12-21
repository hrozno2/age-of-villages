using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>One Badlands-family layout's design, read by <see cref="BadlandsFamily"/>; the four are in <see cref="FamilyLayouts"/>.</summary>
    internal sealed class LayoutSpec
    {
        public MapLayout Layout;
        /// <summary>Player 0's lanes, hall to hall; the list must be its own point mirror (lane i walks back as lane count-1-i).</summary>
        public TilePos[][] Lanes;
        public int LaneHalfWidth = 2;
        /// <summary>Which side of its lane a tower stands: +1 toward the map's centre, -1 away (a lane through the centre: its left).</summary>
        public int TowerSide = 1;
        /// <summary>The Badlands arroyo and its train run on this layout.</summary>
        public bool Arroyo;
        /// <summary>Bridge (true) or ford (false) where lane i meets water.</summary>
        public bool[] LaneBridges;
        public int ForestPercent = 40;
        /// <summary>Player 0's camp sites (small, large), shifted by up to CampJitter each with the seed.</summary>
        public TilePos[] Small = new TilePos[0], Large = new TilePos[0];
        public int CampJitter = 3;
        /// <summary>The boss stands on the anti-diagonal x + y = 127 (as far from both halls) at u = x - y in this odd range.</summary>
        public int BossULo, BossUHi;
        /// <summary>Its mirror spot gets a large camp ("the boss's twin").</summary>
        public bool BossTwin;
        /// <summary>Player 0's resource points (tier 0 ones in the base are left as authored), shifted by up to PointJitter.</summary>
        public ResourcePoint[] Resources = new ResourcePoint[0];
        public int PointJitter = 3;
        /// <summary>Mesa outcrops on player 0's side (seed picks how many in [RocksLo, RocksHi]); none on the plain map.</summary>
        public int RocksLo, RocksHi;
        /// <summary>Where a rock may stand (besides the general rules).</summary>
        public Func<MapCanvas, int, int, bool> RockArea;
        /// <summary>Paints the layout's ground before the lanes (rivers, walls, mesas, salt).</summary>
        public Action<MapCanvas> Ground;
        /// <summary>Paints what needs the lanes (side fords, gaps, ruins, dunes, islands), after the lanes and towers.</summary>
        public Action<MapCanvas> Extras;
        /// <summary>Names a crossing (its lane or -1, bridge or ford, its centre); null leaves it to the generic "crossingN".</summary>
        public Func<MapCanvas, int, bool, TilePos, string> NameCrossing;
        /// <summary>Hazards round: the camp kinds (lane.campKinds ids) that stand on the Small and Large sites.</summary>
        public string SmallKind = "small", LargeKind = "large";
        /// <summary>Hazards round: player 0's guard camps (one big monster by something worth having) and their kind; none by default.</summary>
        public TilePos[] Guard = new TilePos[0];
        public string GuardKind = "hollowback";
        /// <summary>Hazards round: the last brush, after the camps, resource points (player 0's, as placed), rocks and forest:
        /// lava round the gold, snow over what is left. Null on the older layouts.</summary>
        public Action<MapCanvas, ResourcePoint[]> Finish;
    }

    /// <summary>
    /// Maps round: the Badlands-family layouts. Each is a 128x128 map with the Badlands towns (same halls and authored
    /// zones, so town tuning carries over) and its own lanes and ground, point-symmetric about the centre, the same for
    /// the same seed. Inside safe bounds the seed moves fords, gaps, camps, resource points, rocks, ruins and dunes. A
    /// map that fails <see cref="MapCheck"/> is drawn again from the next attempt; after a few the plain map (every
    /// choice at its middle) is used, which always passes. MapDef.Layout reads Badlands so every Badlands rule applies;
    /// MapDef.Features carries the exact layout and the terrain.
    /// </summary>
    public static class BadlandsFamily
    {
        const int N = MapCanvas.N, B = MapCanvas.B;
        public const int Attempts = 6;
        static readonly TilePos Hall0 = new TilePos(12, 12), Hall1 = new TilePos(B - 14, B - 14);

        /// <summary>The family's layouts, in menu order.</summary>
        public static readonly MapLayout[] Layouts =
        {
            MapLayout.Splitwater, MapLayout.SawtoothGorge, MapLayout.BitterFlats, MapLayout.CrownMesa,
            MapLayout.HoarfrostPass, MapLayout.ThunderheadStrand, MapLayout.WindscourPrairie, MapLayout.AshfallCaldera,
            MapLayout.LongwinterHollow, MapLayout.HangmossBayou, MapLayout.IronhorseCut, MapLayout.Wheelhouse,
        };

        /// <summary>Hazards round: every camp kind a family layout places; each must be in lane.campKinds.</summary>
        public static readonly string[] CampKinds = { "small", "large", Boss, "stalkers", "lurker", "hollowback" };

        /// <summary>The boss camp's kind on every layout.</summary>
        public const string Boss = "thunderbird";

        /// <summary>True for a layout this generator makes (not Badlands itself, which stays MapGenerator's).</summary>
        public static bool Owns(MapLayout layout) { return layout >= MapLayout.Splitwater && layout <= MapLayout.Wheelhouse; }

        /// <summary>True for Badlands and every layout of its family.</summary>
        public static bool IsFamily(MapLayout layout) { return layout == MapLayout.Badlands || Owns(layout); }

        /// <summary>The map for the layout and seed (see the class summary). Throws for a layout outside the family.</summary>
        public static MapDef Create(MapLayout layout, int seed)
        {
            var spec = FamilyLayouts.Spec(layout);
            for (int a = 0; a < Attempts; a++)
            {
                var map = Build(spec, seed, a);
                if (MapCheck.Sound(map, out _)) return map;
            }
            return Build(spec, seed, -1);
        }

        /// <summary>One attempt (attempt -1: the plain map). Public for tests; the game uses <see cref="Create"/>.</summary>
        public static MapDef Build(MapLayout layout, int seed, int attempt) { return Build(FamilyLayouts.Spec(layout), seed, attempt); }

        internal static MapDef Build(LayoutSpec spec, int seed, int attempt)
        {
            var c = new MapCanvas(seed, spec.Layout, attempt);
            var lanes = new LaneDef[spec.Lanes.Length];
            for (int l = 0; l < lanes.Length; l++) lanes[l] = new LaneDef { Waypoints = (TilePos[])spec.Lanes[l].Clone() };
            c.Lanes.Lanes = lanes;

            spec.Ground?.Invoke(c);
            PaintLanes(c, spec);
            if (spec.Arroyo) PaintArroyo(c);
            // The towns as on Badlands (the first gold vein off the main street's dirt), then mirrored.
            MapGenerator.AuthorZone(c.T, N, new TilePos(19, 15));
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                    if (MapGenerator.InZone(x, y))
                    {
                        if (TerrainRules.Unbuildable(c.Get(x, y)) || c.Get(x, y) == Terrain.Salt) c.T[y * N + x] = Terrain.Grass;
                        c.T[(B - y) * N + (B - x)] = c.Get(x, y);
                    }
            var towers = Towers(c, spec);
            spec.Extras?.Invoke(c);
            var camps = Camps(c, spec);
            var points = ResourcePoints(c, spec);
            Rocks(c, spec);
            Forest(c, spec, towers);
            if (spec.Finish != null)
            {
                var own = new ResourcePoint[points.Length / 2];
                Array.Copy(points, own, own.Length);
                spec.Finish(c, own);
            }
            FillPockets(c);

            var map = new MapDef
            {
                Layout = MapLayout.Badlands,
                Width = N,
                Height = N,
                Tiles = c.T,
                TownHalls = new[] { Hall0, Hall1 },
                Points = new TilePos[0],
                LaneTowers = towers,
                Lanes = lanes,
                Arroyo = spec.Arroyo ? new[] { new TilePos(8, 119), new TilePos(119, 8) } : new TilePos[0],
                Camps = camps,
                ResourcePoints = points,
            };
            var f = new MapFeatures { Shape = spec.Layout, Variant = attempt };
            f.Crossings = Crossings(c, spec);
            var named = new List<MapPoint> { new MapPoint { Id = "mid", Pos = new TilePos(63, 63) } };
            foreach (var cr in f.Crossings) named.Add(new MapPoint { Id = cr.Id, Pos = cr.Centre });
            named.AddRange(c.Points);
            f.Points = named.ToArray();
            f.Events = MapEventSites.For(spec.Layout); // map events round
            map.Features = f;
            f.Index(map);
            return map;
        }

        // Lane dirt LaneHalfWidth either side of each centre line; water under it becomes the lane's bridge or ford and
        // mesa is cut away, so a lane is always open.
        static void PaintLanes(MapCanvas c, LayoutSpec spec)
        {
            int hw = spec.LaneHalfWidth;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                    for (int l = 0; l < spec.Lanes.Length; l++)
                    {
                        if (!c.OnLane(l, x, y, hw)) continue;
                        var t = c.Get(x, y);
                        bool bridge = spec.LaneBridges != null && l < spec.LaneBridges.Length && spec.LaneBridges[l];
                        if (t == Terrain.Water || t == Terrain.Ford || t == Terrain.Bridge)
                            c.T[y * N + x] = t == Terrain.Bridge || bridge ? Terrain.Bridge : Terrain.Ford;
                        else c.T[y * N + x] = Terrain.Dirt;
                        break;
                    }
            // A bridge is a little wider than its road, and a ford's bed reaches a tile beyond the road.
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    if (c.Get(x, y) != Terrain.Water) continue;
                    for (int l = 0; l < spec.Lanes.Length; l++)
                        if (c.OnLane(l, x, y, hw + 1))
                        {
                            bool bridge = spec.LaneBridges != null && l < spec.LaneBridges.Length && spec.LaneBridges[l];
                            c.T[y * N + x] = bridge ? Terrain.Bridge : Terrain.Ford;
                            break;
                        }
                }
        }

        // The Badlands arroyo: |x + y - 127| <= 3 from x = 8 to 119, dirt (the train's track runs along it).
        static void PaintArroyo(MapCanvas c)
        {
            for (int y = 0; y < N; y++)
                for (int x = 8; x <= 119; x++)
                {
                    int d = Math.Abs(x + y - B);
                    if (d > 3) continue;
                    var t = c.Get(x, y);
                    if (t == Terrain.Bridge || t == Terrain.Ford) continue;
                    c.T[y * N + x] = Terrain.Dirt;
                }
        }

        // ---------------- Towers ----------------

        // Player 0's towers per lane (outer beside the lane about a third of the way, inner where it leaves the zone),
        // player 1's the mirror of player 0's on the mirror lane, as Badlands orders them.
        static LaneTowerSite[] Towers(MapCanvas c, LayoutSpec spec)
        {
            int lanes = spec.Lanes.Length;
            var own = new TilePos[lanes][];
            for (int l = 0; l < lanes; l++)
            {
                var wp = spec.Lanes[l];
                long length = Length(wp);
                long inner = 0;
                var hall = new Vec2i(13500, 13500);
                while (inner < length && Geo.DistSq(At(wp, inner), hall) < 16L * 16 * Geo.Tile * Geo.Tile) inner += 500;
                long outer = Math.Max(inner + 20 * Geo.Tile, length * 31 / 100);
                own[l] = new[] { TowerAt(c, spec, wp, outer), TowerAt(c, spec, wp, inner) };
            }
            var sites = new LaneTowerSite[lanes * 4];
            for (int owner = 0; owner < 2; owner++)
                for (int l = 0; l < lanes; l++)
                    for (int tier = 1; tier <= 2; tier++)
                    {
                        var o = own[owner == 0 ? l : lanes - 1 - l][tier - 1];
                        if (owner == 1) o = new TilePos(B - 1 - o.X, B - 1 - o.Y);
                        sites[owner * lanes * 2 + l * 2 + tier - 1] = new LaneTowerSite { Owner = owner, Lane = l, Tier = tier, Origin = o };
                    }
            return sites;
        }

        static TilePos TowerAt(MapCanvas c, LayoutSpec spec, TilePos[] wp, long arc)
        {
            for (int k = 0; k < 24; k++)
            {
                long a = arc + (k % 2 == 0 ? 1 : -1) * (k + 1) / 2 * Geo.Tile;
                var o = TowerOrigin(spec, wp, a);
                if (TowerFits(c, o))
                {
                    for (int y = o.Y - 1; y <= o.Y + 2; y++)
                        for (int x = o.X - 1; x <= o.X + 2; x++)
                            if (c.Get(x, y) == Terrain.Forest || c.Get(x, y) == Terrain.Dune || c.Get(x, y) == Terrain.Ruins) c.Set(x, y, Terrain.Grass);
                    c.Take(new TilePos(o.X, o.Y), 3);
                    return o;
                }
            }
            return TowerOrigin(spec, wp, arc);
        }

        // The footprint and the ring round it are on open ground (no water, mesa or crossing) off the lane's dirt.
        static bool TowerFits(MapCanvas c, TilePos o)
        {
            for (int y = o.Y - 1; y <= o.Y + 2; y++)
                for (int x = o.X - 1; x <= o.X + 2; x++)
                {
                    if (!MapCanvas.In(x, y)) return false;
                    var t = c.Get(x, y);
                    if (t == Terrain.Water || t == Terrain.Mesa || t == Terrain.Ford || t == Terrain.Bridge || t >= Terrain.Ice) return false;
                    if (x >= o.X && x <= o.X + 1 && y >= o.Y && y <= o.Y + 1 && t == Terrain.Dirt) return false;
                }
            return true;
        }

        static TilePos TowerOrigin(LayoutSpec spec, TilePos[] wp, long arc)
        {
            Dir(wp, arc, out var p, out long dx, out long dy);
            long len = HeroRoute.Isqrt(dx * dx + dy * dy);
            if (len == 0) len = 1;
            // Left normal (-dy, dx); flipped to face (or face away from) the centre.
            long nx = -dy, ny = dx;
            long toward = (63500 - p.X) * nx + (63500 - p.Y) * ny;
            long across = Math.Abs(toward) / len;
            if (across > 3 * Geo.Tile && (toward > 0) != (spec.TowerSide > 0)) { nx = -nx; ny = -ny; }
            long off = (spec.LaneHalfWidth * 2 + 5) * Geo.Tile / 2;
            long qx = p.X + nx * off / len, qy = p.Y + ny * off / len;
            return new TilePos((int)((qx - 1000) / Geo.Tile), (int)((qy - 1000) / Geo.Tile));
        }

        static long Length(TilePos[] wp)
        {
            long sum = 0;
            for (int i = 0; i + 1 < wp.Length; i++) sum += HeroRoute.Isqrt(Geo.DistSq(Geo.TileCenter(wp[i]), Geo.TileCenter(wp[i + 1])));
            return sum;
        }

        static Vec2i At(TilePos[] wp, long arc) { Dir(wp, arc, out var p, out _, out _); return p; }

        // The point at this arc length along the polyline (tile centres, milli-tiles) and its segment's direction.
        static void Dir(TilePos[] wp, long arc, out Vec2i p, out long dx, out long dy)
        {
            for (int i = 0; i + 1 < wp.Length; i++)
            {
                var a = Geo.TileCenter(wp[i]);
                var b = Geo.TileCenter(wp[i + 1]);
                long len = HeroRoute.Isqrt(Geo.DistSq(a, b));
                dx = b.X - a.X; dy = b.Y - a.Y;
                if (arc <= len || i + 2 == wp.Length)
                {
                    long t = Math.Max(0, Math.Min(arc, len));
                    p = len == 0 ? a : new Vec2i(a.X + (int)(dx * t / len), a.Y + (int)(dy * t / len));
                    return;
                }
                arc -= len;
            }
            p = Geo.TileCenter(wp[0]); dx = 1; dy = 0;
        }

        // ---------------- Camps and resource points ----------------

        const int CampClearing = 2;

        static CampSite[] Camps(MapCanvas c, LayoutSpec spec)
        {
            var small = new List<TilePos>();
            var large = new List<TilePos>();
            var guard = new List<TilePos>();
            foreach (var p in spec.Small) small.Add(CampAt(c, spec, p));
            foreach (var p in spec.Large) large.Add(CampAt(c, spec, p));
            foreach (var p in spec.Guard) guard.Add(CampAt(c, spec, p));
            int u = c.BossU != int.MinValue ? c.BossU : c.PickOdd(spec.BossULo, spec.BossUHi);
            var boss = new TilePos((B + u) / 2, B - (B + u) / 2);
            Clearing(c, boss);
            c.Take(boss, 6);
            c.Point("boss", boss);
            if (spec.BossTwin) c.Point("bossTwin", MapCanvas.Mirror(boss));
            var list = new List<CampSite>();
            for (int m = 0; m < 2; m++)
            {
                foreach (var p in small) list.Add(new CampSite { Pos = m == 0 ? p : MapCanvas.Mirror(p), Kind = spec.SmallKind });
                foreach (var p in large) list.Add(new CampSite { Pos = m == 0 ? p : MapCanvas.Mirror(p), Kind = spec.LargeKind });
                foreach (var p in guard) list.Add(new CampSite { Pos = m == 0 ? p : MapCanvas.Mirror(p), Kind = spec.GuardKind });
            }
            list.Add(new CampSite { Pos = boss, Kind = Boss });
            if (spec.BossTwin) list.Add(new CampSite { Pos = MapCanvas.Mirror(boss), Kind = spec.LargeKind });
            return list.ToArray();
        }

        static TilePos CampAt(MapCanvas c, LayoutSpec spec, TilePos at)
        {
            var best = at;
            bool fits = false;
            for (int k = 0; k < 6 && !fits; k++)
            {
                var p = new TilePos(at.X + c.Jitter(spec.CampJitter), at.Y + c.Jitter(spec.CampJitter));
                if (CampFits(c, p)) { best = p; fits = true; }
            }
            for (int r = 0; r <= 4 && !fits; r++)
                for (int dy = -r; dy <= r && !fits; dy++)
                    for (int dx = -r; dx <= r && !fits; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        var p = new TilePos(at.X + dx, at.Y + dy);
                        if (CampFits(c, p)) { best = p; fits = true; }
                    }
            Clearing(c, best);
            c.Take(best, 6);
            return best;
        }

        static bool CampFits(MapCanvas c, TilePos p)
        {
            return c.Open(p.X, p.Y, CampClearing + 1, 3) && !c.OnLane(p.X, p.Y, 6) && !MapCanvas.InZone(p.X, p.Y)
                && Math.Abs(p.X + p.Y - B) >= 6 && c.Clear(p.X, p.Y, 2);
        }

        // A grass clearing round the camp (a mesa or water tile stays: the check refuses such a site).
        static void Clearing(MapCanvas c, TilePos p)
        {
            for (int y = p.Y - CampClearing; y <= p.Y + CampClearing; y++)
                for (int x = p.X - CampClearing; x <= p.X + CampClearing; x++)
                {
                    if (!MapCanvas.In(x, y)) continue;
                    var t = c.Get(x, y);
                    if (t == Terrain.Forest || t == Terrain.Dune || t == Terrain.Ruins || t == Terrain.Salt) c.Set(x, y, Terrain.Grass);
                }
        }

        static ResourcePoint[] ResourcePoints(MapCanvas c, LayoutSpec spec)
        {
            var own = new ResourcePoint[spec.Resources.Length];
            for (int i = 0; i < own.Length; i++)
            {
                var p = spec.Resources[i];
                if (p.Tier > 0)
                {
                    var best = p.Pos;
                    bool fits = false;
                    for (int k = 0; k < 6 && !fits; k++)
                    {
                        var q = new TilePos(p.Pos.X + c.Jitter(spec.PointJitter), p.Pos.Y + c.Jitter(spec.PointJitter));
                        if (PointFits(c, q)) { best = q; fits = true; }
                    }
                    // None of the seed's shifts fits: the nearest spot that does, ring by ring round the design's.
                    for (int r = 0; r <= 6 && !fits; r++)
                        for (int dy = -r; dy <= r && !fits; dy++)
                            for (int dx = -r; dx <= r && !fits; dx++)
                            {
                                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                                var q = new TilePos(p.Pos.X + dx, p.Pos.Y + dy);
                                if (PointFits(c, q)) { best = q; fits = true; }
                            }
                    p.Pos = best;
                    c.Take(best, 4);
                }
                own[i] = p;
            }
            var all = new ResourcePoint[own.Length * 2];
            for (int i = 0; i < own.Length; i++)
            {
                all[i] = own[i];
                all[own.Length + i] = new ResourcePoint { Pos = MapCanvas.Mirror(own[i].Pos), Kind = own[i].Kind, Tier = own[i].Tier };
                if (own[i].Tier > 0) Dress(c, own[i], 2);
            }
            return all;
        }

        // Nine tiles from every camp (as Badlands keeps), open ground round it, off the lanes, outside the zones.
        static bool PointFits(MapCanvas c, TilePos p)
        {
            if (!c.Open(p.X, p.Y, 3, 4) || c.OnLane(p.X, p.Y, 4) || MapCanvas.InZone(p.X, p.Y) || Math.Abs(p.X + p.Y - B) < 6) return false;
            return c.Clear(p.X, p.Y, 3);
        }

        // As ResourcePointLayout dresses Badlands' points: forest cleared from the claim area, then fertile soil, a gold
        // vein, or a stand of forest just outside it.
        static void Dress(MapCanvas c, ResourcePoint p, int r)
        {
            int px = p.Pos.X, py = p.Pos.Y;
            for (int y = py - r; y <= py + r; y++)
                for (int x = px - r; x <= px + r; x++)
                    if (MapCanvas.In(x, y))
                    {
                        var t = c.Get(x, y);
                        if (t == Terrain.Forest || t == Terrain.Dune || t == Terrain.Ruins || t == Terrain.Salt) c.Set(x, y, Terrain.Grass);
                    }
            switch (p.Kind)
            {
                case Resource.Food:
                    for (int y = py - 1; y <= py + 1; y++)
                        for (int x = px - 1; x <= px + 1; x++) if (Soft(c, x, y)) c.Set(x, y, Terrain.Fertile);
                    break;
                case Resource.Gold:
                    for (int y = py; y <= py + 1; y++)
                        for (int x = px; x <= px + 1; x++) if (Soft(c, x, y)) c.Set(x, y, Terrain.GoldVein);
                    break;
                case Resource.Wood:
                    for (int y = py - r - 2; y <= py + r + 2; y++)
                        for (int x = px - r - 2; x <= px + r + 2; x++)
                        {
                            int dx = x - px, dy = y - py;
                            bool ring = dx < -r || dx > r || dy < -r || dy > r;
                            if (ring && MapCanvas.In(x, y) && (c.Get(x, y) == Terrain.Grass || c.Get(x, y) == Terrain.Salt) && !c.OnLane(x, y, 4))
                                c.Set(x, y, Terrain.Forest);
                        }
                    break;
            }
        }

        static bool Soft(MapCanvas c, int x, int y)
        {
            if (!MapCanvas.In(x, y)) return false;
            var t = c.Get(x, y);
            return t == Terrain.Grass || t == Terrain.Dirt || t == Terrain.Salt;
        }

        // ---------------- Rocks, forest, pockets ----------------

        static void Rocks(MapCanvas c, LayoutSpec spec)
        {
            if (c.Plain || spec.RocksHi <= 0) return;
            int count = c.Pick(spec.RocksLo, spec.RocksHi);
            for (int k = 0, tries = 0; k < count && tries < count * 12; tries++)
            {
                int x = c.Pick(6, B - 6), y = c.Pick(6, 63);
                int r = c.Pick(1, 2);
                if (!c.Open(x, y, r + 1, 4) || c.OnLane(x, y, spec.LaneHalfWidth + r + 4) || MapCanvas.HallDistSq(x, y) < 22 * 22
                    || Math.Abs(x + y - B) < r + 6 || !c.Clear(x, y, r + 3)) continue;
                if (spec.RockArea != null && !spec.RockArea(c, x, y)) continue;
                c.Blob(x, y, r + 1, r + c.Pick(0, 1), Terrain.Mesa, 100, 9100 + k, null);
                c.Take(new TilePos(x, y), r + 1);
                c.Point("rock" + (k + 1), new TilePos(x, y));
                k++;
            }
        }

        // Badlands-like scrub forest on grass away from the lanes, zones, towers and features.
        static void Forest(MapCanvas c, LayoutSpec spec, LaneTowerSite[] towers)
        {
            int clear = spec.LaneHalfWidth + 2;
            for (int i = 0; i < N * N / 2; i++)
            {
                int x = i % N, y = i / N;
                if (c.Get(x, y) != Terrain.Grass || MapCanvas.InZone(x, y) || c.OnLane(x, y, clear)) continue;
                if (spec.Arroyo && Math.Abs(x + y - B) <= 5) continue;
                if (NearTower(towers, x, y) || NearWater(c, x, y)) continue;
                if (!c.Clear(x, y, -1)) continue; // inside a camp's or point's keep-off
                if (c.Chance(x, y, 4242, spec.ForestPercent)) c.Set(x, y, Terrain.Forest);
            }
        }

        static bool NearTower(LaneTowerSite[] sites, int x, int y)
        {
            for (int i = 0; i < sites.Length; i++)
            {
                var o = sites[i].Origin;
                if (x >= o.X - 1 && x <= o.X + 2 && y >= o.Y - 1 && y <= o.Y + 2) return true;
            }
            return false;
        }

        static bool NearWater(MapCanvas c, int x, int y)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int tx = x + dx, ty = y + dy;
                    if (!MapCanvas.In(tx, ty)) continue;
                    var t = c.Get(tx, ty);
                    if (t == Terrain.Water || t == Terrain.Ford || t == Terrain.Bridge || t == Terrain.Ice) return true;
                }
            return false;
        }

        /// <summary>Open ground no unit can reach from the first hall (shut in by water or mesa) becomes mesa; symmetric, as the map is.</summary>
        static void FillPockets(MapCanvas c)
        {
            var seen = Reach(c.T, new TilePos(15, 13));
            for (int i = 0; i < c.T.Length; i++)
                if (!seen[i] && !TerrainRules.IsBlocking(c.T[i])) c.T[i] = Terrain.Mesa;
        }

        /// <summary>
        /// Tiles reachable from start over open ground, 8-connected, a diagonal only past two open tiles (the rule units
        /// and flow fields keep). Off-map and blocked starts reach nothing.
        /// </summary>
        public static bool[] Reach(Terrain[] tiles, TilePos start)
        {
            var seen = new bool[N * N];
            if (!MapCanvas.In(start.X, start.Y) || TerrainRules.IsBlocking(tiles[start.Y * N + start.X])) return seen;
            var queue = new int[N * N];
            int head = 0, tail = 0;
            int s0 = start.Y * N + start.X;
            seen[s0] = true; queue[tail++] = s0;
            while (head < tail)
            {
                int v = queue[head++];
                int vx = v % N, vy = v / N;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int ux = vx + dx, uy = vy + dy;
                        if (!MapCanvas.In(ux, uy)) continue;
                        int u = uy * N + ux;
                        if (seen[u] || TerrainRules.IsBlocking(tiles[u])) continue;
                        if (dx != 0 && dy != 0 && (TerrainRules.IsBlocking(tiles[vy * N + ux]) || TerrainRules.IsBlocking(tiles[uy * N + vx]))) continue;
                        seen[u] = true;
                        queue[tail++] = u;
                    }
            }
            return seen;
        }

        // ---------------- Crossings ----------------

        // Every bridge and every ford: the 8-connected runs of each kind, in order of their first tile, named by the layout.
        static Crossing[] Crossings(MapCanvas c, LayoutSpec spec)
        {
            var list = new List<Crossing>();
            var done = new bool[N * N];
            var queue = new int[N * N];
            for (int i = 0; i < N * N; i++)
            {
                var kind = c.T[i];
                if (done[i] || (kind != Terrain.Bridge && kind != Terrain.Ford)) continue;
                int head = 0, tail = 0;
                queue[tail++] = i; done[i] = true;
                var tiles = new List<int>();
                long sx = 0, sy = 0;
                while (head < tail)
                {
                    int v = queue[head++];
                    tiles.Add(v);
                    int vx = v % N, vy = v / N;
                    sx += vx; sy += vy;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int ux = vx + dx, uy = vy + dy;
                            if (!MapCanvas.In(ux, uy)) continue;
                            int u = uy * N + ux;
                            if (done[u] || c.T[u] != kind) continue;
                            done[u] = true;
                            queue[tail++] = u;
                        }
                }
                tiles.Sort();
                // The centre: the run's tile nearest its mean.
                long mx = sx * 2 / tiles.Count, my = sy * 2 / tiles.Count;
                int best = tiles[0];
                long bestD = long.MaxValue;
                foreach (int t in tiles)
                {
                    long ddx = (t % N) * 2 - mx, ddy = (t / N) * 2 - my, dd = ddx * ddx + ddy * ddy;
                    if (dd < bestD) { bestD = dd; best = t; }
                }
                var centre = new TilePos(best % N, best / N);
                int lane = -1;
                for (int l = 0; l < spec.Lanes.Length && lane < 0; l++) if (c.OnLane(l, centre.X, centre.Y, spec.LaneHalfWidth + 2)) lane = l;
                var cr = new Crossing { Bridge = kind == Terrain.Bridge, Lane = lane, Centre = centre, Tiles = tiles.ToArray() };
                cr.Id = spec.NameCrossing?.Invoke(c, lane, cr.Bridge, centre);
                list.Add(cr);
            }
            for (int i = 0; i < list.Count; i++)
            {
                if (string.IsNullOrEmpty(list[i].Id)) list[i].Id = "crossing" + (i + 1);
                // Two runs of one name (a sandbar's two fords, say): the later ones get a, b, ...
                int same = 0;
                for (int j = 0; j < i; j++) if (list[j].Id == list[i].Id || list[j].Id.StartsWith(list[i].Id + "_", StringComparison.Ordinal)) same++;
                if (same > 0) list[i].Id = list[i].Id + "_" + same;
            }
            return list.ToArray();
        }
    }
}
