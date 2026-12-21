using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// One map event's numbers, from the "mapEvents" block of defs.json. kind picks the mechanic:
    /// <list type="bullet">
    /// <item>"sweep": a front runs down a line of the map (the site's Lines) and hits what stands in its band.</item>
    /// <item>"strikes": marked spots (picked with the match's own dice, always in mirrored pairs) are hit after the warning.</item>
    /// <item>"closure": a strip of ground shuts for a while: what stands in it is hit, and nobody walks in until it opens.</item>
    /// <item>"prize": something worth having crosses the map; the side whose heroes ride with it longest is paid.</item>
    /// </list>
    /// Every event warns for warningTicks first. All numbers are first guesses.
    /// </summary>
    [Serializable]
    public class MapEventDef
    {
        public string id, name, kind;
        /// <summary>Tick the first one starts (its warning comes warningTicks before), and ticks from start to start.</summary>
        public int firstTicks, intervalTicks, warningTicks;
        /// <summary>Sweep and prize: milli-tiles a tick. Sweep: the front's depth and half its width, in milli-tiles.</summary>
        public int speed, length, halfWidth;
        /// <summary>Sweep: every line of the site at once (true), or one line a run, in turn (false).</summary>
        public bool together;
        /// <summary>Sweep and closure: only units standing on these terrains (Terrain names) are touched; empty: any ground.</summary>
        public List<string> onTerrain;
        /// <summary>A hit: flat damage plus a percent of max hp (less a hero's hazard ward), and ticks stunned.</summary>
        public int damageFlat, damagePercent, stunTicks;
        /// <summary>Whether a hit may kill a hero (false: it keeps 1 hp).</summary>
        public bool killsHeroes;
        /// <summary>Sweep: a hit unit is put this far (milli-tiles) beyond the band's edge, or, with carry, that far along the front's way.</summary>
        public int pushMargin, carry;
        /// <summary>Strikes: pairs of spots a volley, each spot's radius, how far a spot may land from the road it is aimed at
        /// (milli-tiles), how many volleys and the ticks between them.</summary>
        public int spots, radius, scatter, volleys, volleyGapTicks;
        /// <summary>Closure: ticks it stays shut.</summary>
        public int activeTicks;
        /// <summary>Prize: gold into the purse of every hero of the side that rode with it longest, the radius (milli-tiles)
        /// that counts as riding with it, and how far off (milli-tiles) an idle hero turns to join it.</summary>
        public int gold, escortRadius, lureRange;
        /// <summary>Hero AI: a hero gets out of the way when the hit is this many ticks off or less, and waits this far outside.</summary>
        public int dodgeLeadTicks, dodgeMargin;
    }

    /// <summary>The "mapEvents" block of defs.json. A missing block (or enabled false) means no map events.</summary>
    [Serializable]
    public class MapEventRules
    {
        public bool enabled;
        public List<MapEventDef> events;
    }

    public enum MapEventPhase : byte { Idle, Warning, Active }

    public enum MapEventLogKind : byte { Warning, Start, Hit, End, Prize }

    /// <summary>Something a map event did, for the view and the log. In the checksum.</summary>
    public struct MapEventLog
    {
        public int Tick;
        public MapEventLogKind Kind;
        /// <summary>Site: index into MapFeatures.Events. Hit: the unit, its owner, hero index (-1 none), damage, whether it died.
        /// Prize: Owner is the side paid (-1 nobody) and Damage the gold each of its heroes got.</summary>
        public int Site, UnitId, Owner, HeroIndex, Damage;
        public bool Killed;
        public Vec2i At;
    }

    /// <summary>One site's mutable state; every field is in <see cref="MapEventSystem.Checksum"/>.</summary>
    public sealed class MapEventSiteState
    {
        public MapEventPhase Phase;
        /// <summary>Tick the next (or current) one starts, after its warning.</summary>
        public int NextStart;
        public int Runs;
        /// <summary>Sweep and prize: milli-tiles come from the line's start. Closure and strikes: the tick it ends.</summary>
        public int Front, EndsAt;
        /// <summary>Units already hit this run.</summary>
        public List<int> HitThisRun = new List<int>();
        /// <summary>Strikes: this run's spots and the tick each lands (-1 once it has).</summary>
        public List<Vec2i> Marks = new List<Vec2i>();
        public List<int> MarkAt = new List<int>();
        /// <summary>Prize: hero-ticks each side has ridden with it this run, and the side paid last time (-1 nobody).</summary>
        public int[] Escort = new int[2];
        public int LastWinner = -1;
    }

    /// <summary>The map events' state, on <see cref="LaneState"/>; never null.</summary>
    public sealed class MapEventsState
    {
        public MapEventSiteState[] Sites = new MapEventSiteState[0];
        /// <summary>Recent events, bounded like TrainState.Events: event n is Events[n - Dropped] while n >= Dropped.</summary>
        public List<MapEventLog> Events = new List<MapEventLog>();
        public int Dropped;
        public const int Keep = 256;
        public int Total => Dropped + Events.Count;
        /// <summary>Per site, the event's onTerrain as bits by Terrain number (-1 not yet read); made again from the defs.</summary>
        [NotSaved] internal int[] TerrainMasks;

        public void Add(MapEventLog e)
        {
            Events.Add(e);
            if (Events.Count < 2 * Keep) return;
            Events.RemoveRange(0, Events.Count - Keep);
            Dropped += Keep;
        }
    }

    /// <summary>
    /// Map events: each family layout names one (see <see cref="MapEventSites"/>) and "mapEvents" in defs.json gives its
    /// numbers. On a schedule the event warns (warningTicks), then acts, then waits for the next. Nobody is credited
    /// for what an event kills (as with the train); camp monsters are never touched. Creeps never dodge; heroes do
    /// (<see cref="Dodge"/>, <see cref="Hold"/>). Runs in LaneSystem.Step, after combat. A map without sites (OneLane,
    /// ThreeLanes, Badlands, Bitter Flats) has none of this, in the tick or the checksum.
    /// </summary>
    public static class MapEventSystem
    {
        public const string Sweep = "sweep", Strikes = "strikes", Closure = "closure", Prize = "prize";

        /// <summary>Whether the match has map events: the map names sites and mapEvents.enabled.</summary>
        public static bool Active(MatchState s, GameDefs d)
        {
            var f = s.Map.Features;
            return d.mapEvents != null && d.mapEvents.enabled && d.mapEvents.events != null && f != null && f.Events != null
                && f.Events.Length > 0 && s.Lane.Events.Sites.Length == f.Events.Length;
        }

        /// <summary>The site's rules, or null when the defs have none of that id.</summary>
        public static MapEventDef Def(GameDefs d, MapEventSite site)
        {
            if (d.mapEvents == null || d.mapEvents.events == null || site == null) return null;
            var list = d.mapEvents.events;
            for (int i = 0; i < list.Count; i++) if (list[i] != null && list[i].id == site.Event) return list[i];
            return null;
        }

        internal static void Init(MatchState s, GameDefs d)
        {
            var f = s.Map.Features;
            var st = s.Lane.Events;
            int n = f != null && f.Events != null && d.mapEvents != null && d.mapEvents.enabled && !SeatSystem.Active(s) ? f.Events.Length : 0;
            st.Sites = new MapEventSiteState[n];
            for (int i = 0; i < n; i++)
            {
                var def = Def(d, f.Events[i]);
                st.Sites[i] = new MapEventSiteState { NextStart = def != null ? Math.Max(1, def.firstTicks) : int.MaxValue };
            }
        }

        // ---- Geometry (milli-tiles) ----

        static void Project(Vec2i a, Vec2i b, Vec2i p, out long along, out long across, out long len)
        {
            long dx = b.X - a.X, dy = b.Y - a.Y;
            len = Isqrt(dx * dx + dy * dy);
            long px = p.X - a.X, py = p.Y - a.Y;
            if (len == 0) { along = 0; across = 0; return; }
            along = (px * dx + py * dy) / len;
            across = (dx * py - dy * px) / len;
        }

        static Vec2i PointAt(Vec2i a, Vec2i b, long along, long across)
        {
            long dx = b.X - a.X, dy = b.Y - a.Y, len = Isqrt(dx * dx + dy * dy);
            if (len == 0) return a;
            return new Vec2i((int)(a.X + (dx * along - dy * across) / len), (int)(a.Y + (dy * along + dx * across) / len));
        }

        /// <summary>A site line's ends as milli-tile points (tile centres).</summary>
        public static void Ends(MapEventSite site, int line, out Vec2i a, out Vec2i b)
        {
            a = Geo.TileCenter(site.Lines[line].From);
            b = Geo.TileCenter(site.Lines[line].To);
        }

        /// <summary>The length of a site's line in milli-tiles.</summary>
        public static long LineLength(MapEventSite site, int line)
        {
            Ends(site, line, out var a, out var b);
            return Isqrt(Geo.DistSq(a, b));
        }

        static long LongestLine(MapEventSite site)
        {
            long max = 0;
            for (int i = 0; i < site.Lines.Length; i++) max = Math.Max(max, LineLength(site, i));
            return max;
        }

        /// <summary>Whether this line of a sweep runs now (or will, on the run being warned of).</summary>
        public static bool LineRuns(MapEventDef def, MapEventSite site, MapEventSiteState st, int line)
        {
            return def.together || site.Lines.Length == 0 || line == st.Runs % site.Lines.Length;
        }

        /// <summary>Where a sweep's front (or a prize) is on a line now.</summary>
        public static Vec2i FrontPoint(MapEventSite site, MapEventSiteState st, int line)
        {
            Ends(site, line, out var a, out var b);
            return PointAt(a, b, Math.Min(st.Front, LineLength(site, line)), 0);
        }

        static int Mask(MatchState s, GameDefs d, int siteIndex, MapEventDef def)
        {
            var st = s.Lane.Events;
            if (st.TerrainMasks == null || st.TerrainMasks.Length != st.Sites.Length)
            {
                st.TerrainMasks = new int[st.Sites.Length];
                for (int i = 0; i < st.TerrainMasks.Length; i++) st.TerrainMasks[i] = -1;
            }
            if (st.TerrainMasks[siteIndex] >= 0) return st.TerrainMasks[siteIndex];
            int mask = 0;
            if (def.onTerrain != null)
                foreach (var name in def.onTerrain)
                    if (Enum.TryParse(name, out Terrain t)) mask |= 1 << (int)t;
            st.TerrainMasks[siteIndex] = mask;
            return mask;
        }

        static bool OnTerrain(MatchState s, int mask, Vec2i p)
        {
            if (mask == 0) return true;
            int tx = p.X / Geo.Tile, ty = p.Y / Geo.Tile;
            return s.Map.InBounds(tx, ty) && (mask & (1 << (int)s.Map.At(tx, ty))) != 0;
        }

        /// <summary>A closure's tiles (row-major indices): those within the site's Radius of one of its lines, on the event's terrain. Made once a map.</summary>
        public static int[] Zone(MatchState s, GameDefs d, int siteIndex)
        {
            var f = s.Map.Features;
            if (f.EventZones == null || f.EventZones.Length != f.Events.Length) f.EventZones = new int[f.Events.Length][];
            if (f.EventZones[siteIndex] != null) return f.EventZones[siteIndex];
            var site = f.Events[siteIndex];
            var def = Def(d, site);
            int mask = def != null ? Mask(s, d, siteIndex, def) : 0;
            var list = new List<int>();
            long r = (long)site.Radius * Geo.Tile + Geo.Tile / 2;
            for (int y = 0; y < s.Map.Height; y++)
                for (int x = 0; x < s.Map.Width; x++)
                {
                    var c = Geo.TileCenter(new TilePos(x, y));
                    if (!OnTerrain(s, mask, c) || TerrainRules.IsBlocking(s.Map.At(x, y))) continue;
                    for (int l = 0; l < site.Lines.Length; l++)
                    {
                        Ends(site, l, out var a, out var b);
                        Project(a, b, c, out long along, out long across, out long len);
                        if (along < 0 || along > len || Math.Abs(across) > r) continue;
                        list.Add(y * s.Map.Width + x);
                        break;
                    }
                }
            return f.EventZones[siteIndex] = list.ToArray();
        }

        /// <summary>
        /// Keeps the map's shut tiles (MapFeatures.Shut, read by TerrainRules.Blocks) in step with this match's state:
        /// the map is not saved and can be shared, so the tiles are laid again whenever another state, or another
        /// closure, was there last. Cheap when nothing changed.
        /// </summary>
        public static void Sync(MatchState s, GameDefs d)
        {
            var f = s.Map.Features;
            if (f == null || f.Events == null || f.Events.Length == 0) return;
            int key = 0;
            var sites = s.Lane.Events.Sites;
            for (int i = 0; i < sites.Length && i < f.Events.Length; i++)
            {
                var def = Def(d, f.Events[i]);
                if (def != null && def.kind == Closure && sites[i].Phase == MapEventPhase.Active) key |= 1 << i;
            }
            if (ReferenceEquals(f.ShutFor, s) && f.ShutKey == key) return;
            if (!ReferenceEquals(f.ShutFor, s) && f.ShutKey == 0 && key == 0) { f.ShutFor = s; return; }
            f.ShutFor = s;
            f.ShutKey = key;
            int n = s.Map.Width * s.Map.Height;
            if (key == 0) { f.Shut = null; return; }
            f.Shut = new bool[n];
            for (int i = 0; i < sites.Length && i < f.Events.Length; i++)
                if ((key & (1 << i)) != 0)
                    foreach (int t in Zone(s, d, i)) f.Shut[t] = true;
        }

        // ---- Hero AI ----

        // Whether p is where site i is about to hit (within `lead` ticks), and if so the way out.
        static bool Danger(MatchState s, GameDefs d, int i, int owner, Vec2i p, long margin, int lead, out Vec2i away)
        {
            away = p;
            var f = s.Map.Features;
            var site = f.Events[i];
            var st = s.Lane.Events.Sites[i];
            var def = Def(d, site);
            if (def == null || st.Phase == MapEventPhase.Idle) return false;
            int mask = Mask(s, d, i, def);
            if (def.kind == Sweep)
            {
                if (!OnTerrain(s, mask, p)) return false;
                int wait = st.Phase == MapEventPhase.Warning ? Math.Max(0, st.NextStart - s.Tick) : 0;
                long edge = (long)def.halfWidth + margin;
                for (int l = 0; l < site.Lines.Length; l++)
                {
                    if (!LineRuns(def, site, st, l)) continue;
                    Ends(site, l, out var a, out var b);
                    Project(a, b, p, out long along, out long across, out long len);
                    if (along < 0 || along > len + margin || Math.Abs(across) > edge) continue;
                    long front = st.Phase == MapEventPhase.Active ? st.Front : 0;
                    if (along < front - def.length) continue; // it has passed
                    long ticks = along <= front ? 0 : (along - front + def.speed - 1) / Math.Max(1, def.speed);
                    if (wait + ticks > lead) continue;
                    // With carry the band may be wide (a river): leave the terrain by the nearest way. Otherwise step off the side.
                    if (mask != 0 && NearestOff(s, d, owner, p, mask, false, out away)) return true;
                    // Off the nearer side, or out past the line's end when that is nearer (a wide front).
                    if (edge - Math.Abs(across) <= len + margin - along) away = PointAt(a, b, along, (across >= 0 ? 1 : -1) * (edge + 500));
                    else away = PointAt(a, b, len + margin + 500, across);
                    return true;
                }
                return false;
            }
            if (def.kind == Strikes)
            {
                long r = (long)def.radius + margin;
                for (int k = 0; k < st.Marks.Count; k++)
                {
                    int at = st.MarkAt[k];
                    if (at < 0 || at - s.Tick > lead) continue;
                    var m = st.Marks[k];
                    long dx = p.X - m.X, dy = p.Y - m.Y, dsq = dx * dx + dy * dy;
                    if (dsq > r * r) continue;
                    long dist = Isqrt(dsq);
                    if (dist == 0) { dx = 1; dy = 0; dist = 1; }
                    away = new Vec2i((int)(m.X + dx * (r + 500) / dist), (int)(m.Y + dy * (r + 500) / dist));
                    return true;
                }
                return false;
            }
            if (def.kind == Closure)
            {
                if (st.Phase != MapEventPhase.Warning || st.NextStart - s.Tick > lead) return false;
                int tx = p.X / Geo.Tile, ty = p.Y / Geo.Tile;
                if (!s.Map.InBounds(tx, ty) || !InZone(s, d, i, ty * s.Map.Width + tx)) return false;
                NearestOff(s, d, owner, p, i, true, out away);
                return true;
            }
            return false;
        }

        static bool InZone(MatchState s, GameDefs d, int siteIndex, int tile)
        {
            return Array.BinarySearch(Zone(s, d, siteIndex), tile) >= 0;
        }

        // The centre of the nearest open tile off the terrain mask (or, byZone, outside closure zone `key`), by rings.
        static bool NearestOff(MatchState s, GameDefs d, int owner, Vec2i p, int key, bool byZone, out Vec2i to)
        {
            to = p;
            int sx = p.X / Geo.Tile, sy = p.Y / Geo.Tile;
            const int R = 10;
            int side = Sides.Far(s, owner) ? -1 : 1; // ties as seen from the owner's town
            long best = long.MaxValue;
            for (int r = 1; r <= R && best == long.MaxValue; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        int x = sx + dx * side, y = sy + dy * side;
                        if (!s.Map.InBounds(x, y) || TerrainRules.IsBlocking(s.Map.At(x, y)) || s.Occupancy.BuildingAt(new TilePos(x, y)) != 0) continue;
                        if (byZone ? InZone(s, d, key, y * s.Map.Width + x) : (key & (1 << (int)s.Map.At(x, y))) != 0) continue;
                        var c = Geo.TileCenter(new TilePos(x, y));
                        long dsq = Geo.DistSq(p, c);
                        if (dsq < best) { best = dsq; to = c; }
                    }
            return best != long.MaxValue;
        }

        /// <summary>
        /// A hero standing where an event is about to hit walks out of it, whatever it was doing (MovementSystem moves
        /// it there instead of anything else). Creeps and monsters never dodge.
        /// </summary>
        public static bool Dodge(MatchState s, GameDefs d, Unit u, out Vec2i to)
        {
            to = u.Pos;
            if (!u.IsHero || !Active(s, d)) return false;
            var f = s.Map.Features;
            for (int i = 0; i < f.Events.Length; i++)
            {
                var def = Def(d, f.Events[i]);
                if (def != null && Danger(s, d, i, u.Owner, u.Pos, def.dodgeMargin, def.dodgeLeadTicks, out to)) return true;
            }
            to = u.Pos;
            return false;
        }

        /// <summary>A hero that has just stepped from safe ground into where an event is about to hit steps back and waits.</summary>
        internal static void Hold(MatchState s, GameDefs d, Unit u, Vec2i was)
        {
            if (!u.IsHero || u.Hp <= 0 || (was.X == u.Pos.X && was.Y == u.Pos.Y) || !Active(s, d)) return;
            var f = s.Map.Features;
            for (int i = 0; i < f.Events.Length; i++)
            {
                var def = Def(d, f.Events[i]);
                if (def == null) continue;
                if (!Danger(s, d, i, u.Owner, u.Pos, def.dodgeMargin, def.dodgeLeadTicks, out _)) continue;
                if (Danger(s, d, i, u.Owner, was, def.dodgeMargin, def.dodgeLeadTicks, out _)) continue;
                u.Pos = was;
                return;
            }
        }

        /// <summary>
        /// A hero with nothing to shoot at, in the field and within lureRange of a prize on its way, rides over to it
        /// (to half the escort radius). Heroes going home, healing or defending are left alone.
        /// </summary>
        public static bool Lure(MatchState s, GameDefs d, Unit u, HeroMode mode, out Vec2i to, out int stop)
        {
            to = u.Pos; stop = 0;
            if (!u.IsHero || u.TargetEntityId != 0 || !Active(s, d)) return false;
            if (mode != HeroMode.Lane && mode != HeroMode.Rotate && mode != HeroMode.Group && mode != HeroMode.Jungle) return false;
            var f = s.Map.Features;
            for (int i = 0; i < f.Events.Length; i++)
            {
                var def = Def(d, f.Events[i]);
                var st = s.Lane.Events.Sites[i];
                if (def == null || def.kind != Prize || st.Phase != MapEventPhase.Active || def.lureRange <= 0 || f.Events[i].Lines.Length == 0) continue;
                var at = FrontPoint(f.Events[i], st, st.Runs % f.Events[i].Lines.Length);
                long dsq = Geo.DistSq(u.Pos, at);
                stop = def.escortRadius / 2;
                if (dsq > (long)def.lureRange * def.lureRange || dsq <= (long)stop * stop) continue;
                to = at;
                return true;
            }
            return false;
        }

        // ---- The tick ----

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!Active(s, d)) return;
            var f = s.Map.Features;
            for (int i = 0; i < f.Events.Length; i++)
            {
                var site = f.Events[i];
                var def = Def(d, site);
                if (def == null) continue;
                var st = s.Lane.Events.Sites[i];
                switch (st.Phase)
                {
                    case MapEventPhase.Idle:
                        if (s.Tick < st.NextStart - def.warningTicks) break;
                        if (!ObjectiveSystem.Clear(s, def.warningTicks + Length(def, site))) { st.NextStart = s.Tick + 1 + def.warningTicks; break; } // a big fight goes first
                        st.Phase = MapEventPhase.Warning;
                        if (st.NextStart < s.Tick + 1) st.NextStart = s.Tick + 1;
                        if (def.kind == Strikes) PickMarks(s, def, site, st);
                        Log(s, i, MapEventLogKind.Warning, site.Focus);
                        break;
                    case MapEventPhase.Warning:
                        if (s.Tick < st.NextStart) break;
                        st.Phase = MapEventPhase.Active;
                        st.Front = 0;
                        st.HitThisRun.Clear();
                        st.Escort[0] = st.Escort[1] = 0;
                        st.EndsAt = s.Tick + Math.Max(1, def.activeTicks);
                        Log(s, i, MapEventLogKind.Start, site.Focus);
                        if (def.kind == Closure)
                        {
                            s.Occupancy.Version++; // flow fields are made again with the strip shut (their corners)
                            Sync(s, d);
                            HitZone(s, d, i, def);
                        }
                        else if (def.kind == Sweep) HitBand(s, d, i, def);
                        else if (def.kind == Strikes) Land(s, d, i, def);
                        break;
                    default:
                        if (def.kind == Sweep)
                        {
                            st.Front += def.speed;
                            HitBand(s, d, i, def);
                            if (st.Front - (long)def.length > LongestLine(site)) End(s, i, def);
                        }
                        else if (def.kind == Strikes)
                        {
                            Land(s, d, i, def);
                            bool left = false;
                            for (int k = 0; k < st.MarkAt.Count; k++) if (st.MarkAt[k] >= 0) left = true;
                            if (!left) { st.Marks.Clear(); st.MarkAt.Clear(); End(s, i, def); }
                        }
                        else if (def.kind == Closure)
                        {
                            if (s.Tick < st.EndsAt) break;
                            End(s, i, def);
                            s.Occupancy.Version++;
                            Sync(s, d);
                        }
                        else if (def.kind == Prize)
                        {
                            int line = site.Lines.Length == 0 ? 0 : st.Runs % site.Lines.Length;
                            st.Front += def.speed;
                            Ride(s, def, site, st, line);
                            if (site.Lines.Length == 0 || st.Front >= LineLength(site, line)) { Pay(s, d, i, def); End(s, i, def); }
                        }
                        else End(s, i, def);
                        break;
                }
            }
        }

        // About how long one run lasts, from its start to its end.
        static int Length(MapEventDef def, MapEventSite site)
        {
            switch (def.kind)
            {
                case Closure: return def.activeTicks;
                case Strikes: return def.volleys * def.volleyGapTicks;
                default: return (int)((LongestLine(site) + def.length) / Math.Max(1, def.speed));
            }
        }

        static void End(MatchState s, int i, MapEventDef def)
        {
            var st = s.Lane.Events.Sites[i];
            st.Phase = MapEventPhase.Idle;
            st.Runs++;
            st.Front = 0;
            st.HitThisRun.Clear();
            long next = (long)st.NextStart + Math.Max(1, def.intervalTicks);
            st.NextStart = (int)Math.Min(int.MaxValue, Math.Max(next, (long)s.Tick + def.warningTicks + 1));
            Log(s, i, MapEventLogKind.End, s.Map.Features.Events[i].Focus);
        }

        static void Log(MatchState s, int site, MapEventLogKind kind, TilePos at)
        {
            s.Lane.Events.Add(new MapEventLog { Tick = s.Tick, Kind = kind, Site = site, HeroIndex = -1, Owner = -1, At = Geo.TileCenter(at) });
        }

        // Strikes: every volley's spots, picked when the warning starts. Each pick is a point along one of the site's
        // lines (the roads it is aimed at) moved by up to scatter, and its mirror through the map's centre, so both
        // towns get the same.
        static void PickMarks(MatchState s, MapEventDef def, MapEventSite site, MapEventSiteState st)
        {
            st.Marks.Clear(); st.MarkAt.Clear();
            if (site.Lines.Length == 0) return;
            int w = s.Map.Width * Geo.Tile, h = s.Map.Height * Geo.Tile;
            for (int v = 0; v < Math.Max(1, def.volleys); v++)
                for (int k = 0; k < Math.Max(1, def.spots); k++)
                {
                    int line = s.Rng.Next(site.Lines.Length);
                    Ends(site, line, out var a, out var b);
                    long t = s.Rng.Next(1001);
                    int x = (int)(a.X + (b.X - a.X) * t / 1000) + s.Rng.Next(2 * def.scatter + 1) - def.scatter;
                    int y = (int)(a.Y + (b.Y - a.Y) * t / 1000) + s.Rng.Next(2 * def.scatter + 1) - def.scatter;
                    x = Math.Max(0, Math.Min(w - 1, x)); y = Math.Max(0, Math.Min(h - 1, y));
                    int at = st.NextStart + v * Math.Max(0, def.volleyGapTicks);
                    st.Marks.Add(new Vec2i(x, y)); st.MarkAt.Add(at);
                    st.Marks.Add(new Vec2i(w - 1 - x, h - 1 - y)); st.MarkAt.Add(at);
                }
        }

        // Strikes: every spot due now hits what stands within its radius.
        static void Land(MatchState s, GameDefs d, int i, MapEventDef def)
        {
            var st = s.Lane.Events.Sites[i];
            bool anyDead = false;
            long rsq = (long)def.radius * def.radius;
            for (int k = 0; k < st.Marks.Count; k++)
            {
                if (st.MarkAt[k] < 0 || st.MarkAt[k] > s.Tick) continue;
                st.MarkAt[k] = -1;
                var m = st.Marks[k];
                for (int n = 0; n < s.Units.Count; n++)
                {
                    var u = s.Units[n];
                    if (u.Hp <= 0 || u.Owner == Camps.Neutral || Geo.DistSq(u.Pos, m) > rsq) continue;
                    if (Harm(s, d, i, def, u, u.Pos)) anyDead = true;
                }
            }
            if (anyDead) TrainSystem.RemoveDead(s, d);
        }

        // Sweep: every living unit in the band the front covers now, on the event's terrain, not yet hit this run.
        static void HitBand(MatchState s, GameDefs d, int i, MapEventDef def)
        {
            var site = s.Map.Features.Events[i];
            var st = s.Lane.Events.Sites[i];
            int mask = Mask(s, d, i, def);
            bool anyDead = false;
            for (int l = 0; l < site.Lines.Length; l++)
            {
                if (!LineRuns(def, site, st, l)) continue;
                Ends(site, l, out var a, out var b);
                for (int n = 0; n < s.Units.Count; n++)
                {
                    var u = s.Units[n];
                    if (u.Hp <= 0 || u.Owner == Camps.Neutral) continue;
                    Project(a, b, u.Pos, out long along, out long across, out long len);
                    if (Math.Abs(across) > def.halfWidth || along < 0 || along > len || along > st.Front || along < st.Front - (long)def.length) continue;
                    if (!OnTerrain(s, mask, u.Pos) || st.HitThisRun.Contains(u.Id)) continue;
                    st.HitThisRun.Add(u.Id);
                    Vec2i push = u.Pos;
                    if (def.carry > 0) push = PointAt(a, b, Math.Min(len, along + def.carry), across);
                    else if (def.pushMargin > 0) push = PointAt(a, b, along, (across >= 0 ? 1 : -1) * ((long)def.halfWidth + def.pushMargin));
                    if (Harm(s, d, i, def, u, push)) anyDead = true;
                }
            }
            if (anyDead) TrainSystem.RemoveDead(s, d);
        }

        // Closure: what stands in the strip as it shuts is hit; it then wades out by itself (TerrainRules.WadeOut).
        static void HitZone(MatchState s, GameDefs d, int i, MapEventDef def)
        {
            bool anyDead = false;
            for (int n = 0; n < s.Units.Count; n++)
            {
                var u = s.Units[n];
                if (u.Hp <= 0 || u.Owner == Camps.Neutral) continue;
                int tx = u.Pos.X / Geo.Tile, ty = u.Pos.Y / Geo.Tile;
                if (!s.Map.InBounds(tx, ty) || !InZone(s, d, i, ty * s.Map.Width + tx)) continue;
                if (Harm(s, d, i, def, u, u.Pos)) anyDead = true;
            }
            if (anyDead) TrainSystem.RemoveDead(s, d);
        }

        // One hit: damage (less a hero's hazard ward), a stun, a push to `to` when a unit can stand there. True when it died.
        static bool Harm(MatchState s, GameDefs d, int site, MapEventDef def, Unit u, Vec2i to)
        {
            long damage = def.damageFlat + (long)u.MaxHp * def.damagePercent / 100;
            int ward = TerrainRules.Ward(s, d, u);
            if (ward > 0) damage = damage * (100 - ward) / 100;
            if (u.IsHero && !def.killsHeroes && damage >= u.Hp) damage = Math.Max(0, u.Hp - 1);
            var at = u.Pos;
            u.Hp -= (int)Math.Min(int.MaxValue, damage);
            if (def.stunTicks > u.StunTicks) u.StunTicks = def.stunTicks;
            if ((to.X != u.Pos.X || to.Y != u.Pos.Y) && Placeable(s, to)) u.Pos = to;
            u.TargetEntityId = 0;
            s.Lane.Events.Add(new MapEventLog
            {
                Tick = s.Tick, Kind = MapEventLogKind.Hit, Site = site, UnitId = u.Id, Owner = u.Owner,
                HeroIndex = u.IsHero ? u.HeroIndex : -1, Damage = (int)damage, Killed = u.Hp <= 0, At = at,
            });
            return u.Hp <= 0;
        }

        static bool Placeable(MatchState s, Vec2i p)
        {
            if (p.X < 0 || p.Y < 0 || p.X >= s.Map.Width * Geo.Tile || p.Y >= s.Map.Height * Geo.Tile) return false;
            return s.Occupancy.BuildingAt(new TilePos(p.X / Geo.Tile, p.Y / Geo.Tile)) == 0;
        }

        // Prize: each living hero within escortRadius of it this tick counts one for its side.
        static void Ride(MatchState s, MapEventDef def, MapEventSite site, MapEventSiteState st, int line)
        {
            if (site.Lines.Length == 0) return;
            var at = FrontPoint(site, st, line);
            long rsq = (long)def.escortRadius * def.escortRadius;
            for (int n = 0; n < s.Units.Count; n++)
            {
                var u = s.Units[n];
                if (!u.IsHero || u.Hp <= 0 || u.Owner < 0 || u.Owner > 1 || Geo.DistSq(u.Pos, at) > rsq) continue;
                st.Escort[u.Owner]++;
            }
        }

        // Prize: the side that rode with it longer has `gold` put in each of its heroes' purses; a tie pays nobody.
        static void Pay(MatchState s, GameDefs d, int i, MapEventDef def)
        {
            var st = s.Lane.Events.Sites[i];
            int winner = st.Escort[0] > st.Escort[1] ? 0 : st.Escort[1] > st.Escort[0] ? 1 : -1;
            st.LastWinner = winner;
            if (winner >= 0 && d.heroes != null && d.heroes.Count > 0)
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    var h = Teams.At(s, winner, slot);
                    if (h == null) break;
                    h.Purse += def.gold * 1000;
                }
            var site = s.Map.Features.Events[i];
            s.Lane.Events.Add(new MapEventLog
            {
                Tick = s.Tick, Kind = MapEventLogKind.Prize, Site = i, Owner = winner, HeroIndex = -1, Damage = winner >= 0 ? def.gold : 0,
                At = site.Lines.Length > 0 ? FrontPoint(site, st, st.Runs % site.Lines.Length) : Geo.TileCenter(site.Focus),
            });
        }

        // ---- Read-outs (view, tests) ----

        /// <summary>Ticks until the site's next warning starts (0 during a warning or while it acts).</summary>
        public static int TicksToWarning(MatchState s, GameDefs d, int site)
        {
            if (!Active(s, d) || site < 0 || site >= s.Lane.Events.Sites.Length) return 0;
            var st = s.Lane.Events.Sites[site];
            var def = Def(d, s.Map.Features.Events[site]);
            if (def == null || st.Phase != MapEventPhase.Idle) return 0;
            return Math.Max(0, st.NextStart - def.warningTicks - s.Tick);
        }

        /// <summary>Debug and test hook: the site's next event starts `ticks` from now (its warning at once if that is inside the warning time).</summary>
        public static void StartIn(MatchState s, int site, int ticks)
        {
            if (site < 0 || site >= s.Lane.Events.Sites.Length) return;
            var st = s.Lane.Events.Sites[site];
            if (st.Phase == MapEventPhase.Active) return;
            st.NextStart = s.Tick + Math.Max(1, ticks);
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var e = s.Lane.Events;
            if (e.Sites.Length == 0) return;
            h.Add(e.Sites.Length);
            foreach (var st in e.Sites)
            {
                h.Add((int)st.Phase); h.Add(st.NextStart); h.Add(st.Runs); h.Add(st.Front); h.Add(st.EndsAt);
                h.Add(st.HitThisRun.Count);
                for (int i = 0; i < st.HitThisRun.Count; i++) h.Add(st.HitThisRun[i]);
                h.Add(st.Marks.Count);
                for (int i = 0; i < st.Marks.Count; i++) { h.Add(st.Marks[i].X); h.Add(st.Marks[i].Y); h.Add(st.MarkAt[i]); }
                h.Add(st.Escort[0]); h.Add(st.Escort[1]); h.Add(st.LastWinner);
            }
            h.Add(e.Dropped);
            h.Add(e.Events.Count);
            foreach (var x in e.Events)
            {
                h.Add(x.Tick); h.Add((int)x.Kind); h.Add(x.Site); h.Add(x.UnitId); h.Add(Camps.InSum(x.Owner)); h.Add(x.HeroIndex); h.Add(x.Damage);
                h.Add(x.Killed); h.Add(x.At.X); h.Add(x.At.Y);
            }
        }

        /// <summary>The numbers a match divides by or counts with must make sense. Errors start with "mapEvents.".</summary>
        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.mapEvents;
            if (r == null || r.events == null) return;
            var seen = new HashSet<string>();
            foreach (var e in r.events)
            {
                if (e == null || string.IsNullOrEmpty(e.id)) { errors.Add("mapEvents.events has an entry without an id"); continue; }
                string p = "mapEvents." + e.id + ": ";
                if (!seen.Add(e.id)) errors.Add(p + "listed twice");
                if (e.kind != Sweep && e.kind != Strikes && e.kind != Closure && e.kind != Prize) errors.Add(p + "kind '" + e.kind + "' is not sweep, strikes, closure or prize");
                if (string.IsNullOrEmpty(e.name)) errors.Add(p + "needs a name");
                if (e.warningTicks < 1) errors.Add(p + "warningTicks must be at least 1");
                if (e.firstTicks <= e.warningTicks) errors.Add(p + "firstTicks must be more than warningTicks");
                if (e.intervalTicks < 1) errors.Add(p + "intervalTicks must be at least 1");
                if (e.damageFlat < 0 || e.damagePercent < 0 || e.stunTicks < 0 || e.dodgeLeadTicks < 0 || e.dodgeMargin < 0) errors.Add(p + "damage, stun and dodge numbers must not be negative");
                if ((e.kind == Sweep || e.kind == Prize) && e.speed < 1) errors.Add(p + "speed must be at least 1");
                if (e.kind == Sweep && (e.length < 1 || e.halfWidth < 1)) errors.Add(p + "length and halfWidth must be at least 1");
                if (e.kind == Strikes && (e.radius < 1 || e.spots < 1 || e.volleys < 1 || e.scatter < 0 || e.volleyGapTicks < 0)) errors.Add(p + "radius, spots and volleys must be at least 1");
                if (e.kind == Closure && e.activeTicks < 1) errors.Add(p + "activeTicks must be at least 1");
                if (e.kind == Prize && (e.gold < 0 || e.escortRadius < 1 || e.lureRange < 0)) errors.Add(p + "gold must not be negative and escortRadius must be at least 1");
                if (e.onTerrain != null)
                    foreach (var t in e.onTerrain)
                        if (!Enum.TryParse(t, out Terrain _)) errors.Add(p + "onTerrain '" + t + "' is not a terrain");
            }
            foreach (var layout in BadlandsFamily.Layouts)
                foreach (var site in MapEventSites.For(layout))
                {
                    MapEventDef def = null;
                    foreach (var e in r.events) if (e != null && e.id == site.Event) def = e;
                    if (def == null) errors.Add("mapEvents: " + layout + " names the event '" + site.Event + "', which is not listed");
                }
        }

        static long Isqrt(long v)
        {
            if (v <= 0) return 0;
            long r = (long)Math.Sqrt(v);
            while (r * r > v) r--;
            while ((r + 1) * (r + 1) <= v) r++;
            return r;
        }
    }
}
