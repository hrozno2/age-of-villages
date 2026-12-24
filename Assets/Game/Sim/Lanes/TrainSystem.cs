using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The train's numbers, from the "train" block of defs.json. A missing block (or enabled false) means no train.</summary>
    [Serializable]
    public class TrainRules
    {
        public bool enabled;
        /// <summary>Tick the first run starts (the warning comes warningTicks before it), and ticks between run starts.</summary>
        public int firstRunTicks, intervalTicks, warningTicks;
        /// <summary>Milli-tiles a tick, and the train's length in milli-tiles (locomotive and cars).</summary>
        public int speed, length;
        /// <summary>A unit whose centre lies within this many milli-tiles of the track's centre line is on the track.</summary>
        public int halfWidth;
        /// <summary>Damage to a unit hit: flat plus a percent of its max hp.</summary>
        public int damageFlat, damagePercent;
        /// <summary>Whether the train may kill a hero (false: it leaves a hero at 1 hp at least).</summary>
        public bool killsHeroes;
        /// <summary>A hit unit is put this many milli-tiles beyond the track's edge.</summary>
        public int pushMargin;
        /// <summary>Hero AI: a hero leaves (and does not step onto) the track when the train reaches its spot within this many ticks; the margin is how far off the edge it waits.</summary>
        public int dodgeLeadTicks, dodgeMargin;
        /// <summary>The train crosses the Thunderbird's hollow on a trestle: no hits within this many milli-tiles (along the track) of a boss camp.</summary>
        public int trestleHalfLength;
    }

    public enum TrainPhase : byte { Idle, Warning, Running }

    public enum TrainEventKind : byte { Warning, Run, Hit, End }

    /// <summary>Something the train did, for the log and the view. In the checksum.</summary>
    public struct TrainEvent
    {
        public int Tick;
        public TrainEventKind Kind;
        /// <summary>Hit: the unit's id, owner (2 neutral), hero index (-1 none), damage dealt and whether it died. Run: Dir.</summary>
        public int UnitId, Owner, HeroIndex, Damage, Dir;
        public bool Killed;
    }

    /// <summary>The train's mutable state; every field is in <see cref="TrainSystem.Checksum"/>.</summary>
    public sealed class TrainState
    {
        public TrainPhase Phase;
        /// <summary>Tick the next (or current) run starts.</summary>
        public int NextRun;
        /// <summary>+1: from the track's first point to its last; -1 back.</summary>
        public int Dir = 1;
        /// <summary>While running: milli-tiles the locomotive has come from its starting end.</summary>
        public int Front;
        public int Runs;
        /// <summary>Units already hit in this run.</summary>
        public List<int> HitThisRun = new List<int>();
        /// <summary>
        /// The train's recent events, in order. QA 2: bounded like ShopState.Events: event number n (counted from the
        /// match start) is Events[n - Dropped] while n >= Dropped; the live list and Dropped are in the checksum.
        /// </summary>
        public List<TrainEvent> Events = new List<TrainEvent>();
        public int Dropped;
        public const int Keep = 256;
        public int Total => Dropped + Events.Count;

        public void Add(TrainEvent e)
        {
            Events.Add(e);
            if (Events.Count < 2 * Keep) return;
            Events.RemoveRange(0, Events.Count - Keep);
            Dropped += Keep;
        }
    }

    /// <summary>
    /// The Badlands railway along the arroyo. On a schedule a warning sounds (warningTicks), then a train runs the
    /// track end to end at a set speed, alternating direction. Any unit, hero or neutral on the track where the train
    /// passes takes damageFlat + damagePercent of its max hp and is pushed off the nearest side. Nobody gets credit:
    /// no xp, no purse, no kill. Creeps never dodge; heroes do (see <see cref="Dodge"/> and <see cref="Hold"/>).
    /// Runs in LaneSystem.Step, after combat.
    /// </summary>
    public static class TrainSystem
    {
        /// <summary>Whether the match has a train: Badlands (a map with lanes and an arroyo) and train.enabled.</summary>
        public static bool Active(MatchState s, GameDefs d)
        {
            return d.train != null && d.train.enabled && s.Map.Arroyo != null && s.Map.Arroyo.Length >= 2
                && s.Map.Lanes.Length > 0 && d.train.speed > 0;
        }

        internal static void Init(MatchState s, GameDefs d)
        {
            var t = s.Lane.Train;
            t.Phase = TrainPhase.Idle;
            t.Dir = 1;
            t.NextRun = d.train != null ? Math.Max(1, d.train.firstRunTicks) : 0;
        }

        // ---- Track geometry (milli-tiles) ----

        /// <summary>The track's ends, tile centres of the arroyo's first and last points.</summary>
        public static Vec2i TrackStart(MatchState s) { return Geo.TileCenter(s.Map.Arroyo[0]); }
        public static Vec2i TrackEnd(MatchState s) { return Geo.TileCenter(s.Map.Arroyo[s.Map.Arroyo.Length - 1]); }

        /// <summary>The track's length in milli-tiles.</summary>
        public static long Length(MatchState s)
        {
            var a = TrackStart(s); var b = TrackEnd(s);
            return Isqrt(Geo.DistSq(a, b));
        }

        /// <summary>Distance of p along the track from its first point, and its signed distance from the centre line (positive toward the second player's side on Badlands).</summary>
        public static void Project(MatchState s, Vec2i p, out long along, out long across)
        {
            var a = TrackStart(s); var b = TrackEnd(s);
            long dx = b.X - a.X, dy = b.Y - a.Y, len = Isqrt(dx * dx + dy * dy);
            long px = p.X - a.X, py = p.Y - a.Y;
            if (len == 0) { along = 0; across = 0; return; }
            along = (px * dx + py * dy) / len;
            across = (dx * py - dy * px) / len;
        }

        /// <summary>The point at this distance along the track and this signed distance off it.</summary>
        public static Vec2i PointAt(MatchState s, long along, long across)
        {
            var a = TrackStart(s); var b = TrackEnd(s);
            long dx = b.X - a.X, dy = b.Y - a.Y, len = Isqrt(dx * dx + dy * dy);
            if (len == 0) return a;
            return new Vec2i((int)(a.X + (dx * along - dy * across) / len), (int)(a.Y + (dy * along + dx * across) / len));
        }

        /// <summary>Whether the train hits what stands here, or within this many milli-tiles of here.</summary>
        public static bool Near(MatchState s, GameDefs d, Vec2i p, int margin)
        {
            if (!Active(s, d)) return false;
            Project(s, p, out _, out long across);
            return Math.Abs(across) <= (long)d.train.halfWidth + margin;
        }

        /// <summary>The span of the track the train covers now, as distances from the first point; false unless it is running.</summary>
        public static bool Body(MatchState s, GameDefs d, out long lo, out long hi)
        {
            lo = hi = 0;
            var t = s.Lane.Train;
            if (t.Phase != TrainPhase.Running) return false;
            long len = Length(s);
            long front = t.Front, tail = t.Front - (long)d.train.length;
            if (t.Dir > 0) { lo = tail; hi = front; }
            else { lo = len - front; hi = len - tail; }
            return true;
        }

        static bool OnTrestle(MatchState s, GameDefs d, long along)
        {
            long half = d.train.trestleHalfLength;
            if (half <= 0 || s.Lane.Camps == null) return false;
            for (int c = 0; c < s.Lane.Camps.Length; c++)
            {
                if (!Camps.IsBoss(s, d, c)) continue;
                Project(s, Camps.Centre(s, c), out long at, out _);
                if (along >= at - half && along <= at + half) return true;
            }
            return false;
        }

        /// <summary>
        /// Ticks until the train reaches this spot of the track (0 while it covers it); -1 when it has passed this run,
        /// or the spot is under the trestle or off the track's ends.
        /// </summary>
        public static int ArrivalTicks(MatchState s, GameDefs d, long along)
        {
            var t = s.Lane.Train;
            long len = Length(s);
            if (along < 0 || along > len || OnTrestle(s, d, along)) return -1;
            long fromStart = t.Dir > 0 ? along : len - along;
            long speed = d.train.speed;
            if (t.Phase != TrainPhase.Running)
                return (int)Math.Min(int.MaxValue, Math.Max(0, t.NextRun - s.Tick) + (fromStart + speed - 1) / speed);
            if (fromStart < t.Front - (long)d.train.length) return -1;
            if (fromStart <= t.Front) return 0;
            return (int)((fromStart - t.Front + speed - 1) / speed);
        }

        // Danger at a spot: the train gets there within dodgeLeadTicks.
        static bool Danger(MatchState s, GameDefs d, long along)
        {
            int arrive = ArrivalTicks(s, d, along);
            return arrive >= 0 && arrive <= d.train.dodgeLeadTicks;
        }

        // ---- Hero AI ----

        /// <summary>
        /// A hero on or beside the track (within halfWidth + dodgeMargin) when the train is about to reach its spot
        /// walks straight off to the nearer side, dodgeMargin beyond the edge. MovementSystem moves it there instead of
        /// anything else. Creeps and monsters never dodge.
        /// </summary>
        public static bool Dodge(MatchState s, GameDefs d, Unit u, out Vec2i to)
        {
            to = u.Pos;
            if (!u.IsHero || !Active(s, d)) return false;
            Project(s, u.Pos, out long along, out long across);
            long edge = (long)d.train.halfWidth + d.train.dodgeMargin;
            if (Math.Abs(across) > edge || !Danger(s, d, along)) return false;
            to = PointAt(s, along, Side(s, d, u, across) * (edge + 500));
            return true;
        }

        /// <summary>
        /// A hero that has just stepped from beside the track onto it while the train is about to reach that spot steps
        /// back: it does not start a crossing it cannot finish. It waits at the edge (and fights from there).
        /// </summary>
        internal static void Hold(MatchState s, GameDefs d, Unit u, Vec2i was)
        {
            if (!u.IsHero || u.Hp <= 0 || (was.X == u.Pos.X && was.Y == u.Pos.Y) || !Active(s, d)) return;
            long edge = (long)d.train.halfWidth + d.train.dodgeMargin;
            Project(s, u.Pos, out long along, out long across);
            if (Math.Abs(across) > edge) return;
            Project(s, was, out _, out long before);
            if (Math.Abs(before) <= edge || !Danger(s, d, along)) return;
            u.Pos = was;
        }

        // +1 or -1: the side of the track the unit is on; on the centre line, its own hall's side (a monster: its camp's).
        static int Side(MatchState s, GameDefs d, Unit u, long across)
        {
            if (across != 0) return across > 0 ? 1 : -1;
            Vec2i home;
            if (u.Owner == Camps.Neutral && u.Slot >= 0 && u.Slot < s.Lane.Camps.Length) home = Camps.Centre(s, u.Slot);
            else if (u.Owner >= 0 && u.Owner < s.Players.Length) home = Defence.HallCentre(s, d, u.Owner);
            else return 1;
            Project(s, home, out _, out long h);
            return h >= 0 ? 1 : -1;
        }

        // ---- The tick ----

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!Active(s, d)) return;
            var t = s.Lane.Train;
            var r = d.train;
            switch (t.Phase)
            {
                case TrainPhase.Idle:
                    if (s.Tick >= t.NextRun - r.warningTicks)
                    {
                        if (!ObjectiveSystem.Clear(s, r.warningTicks + (int)((Length(s) + r.length) / r.speed))) { t.NextRun = s.Tick + 1 + r.warningTicks; break; } // a big fight goes first
                        t.Phase = TrainPhase.Warning;
                        t.Add(new TrainEvent { Tick = s.Tick, Kind = TrainEventKind.Warning, Dir = t.Dir, HeroIndex = -1 });
                    }
                    break;
                case TrainPhase.Warning:
                    if (s.Tick >= t.NextRun)
                    {
                        t.Phase = TrainPhase.Running;
                        t.Front = 0;
                        t.HitThisRun.Clear();
                        t.Add(new TrainEvent { Tick = s.Tick, Kind = TrainEventKind.Run, Dir = t.Dir, HeroIndex = -1 });
                        Hit(s, d);
                    }
                    break;
                default:
                    t.Front += r.speed;
                    Hit(s, d);
                    if (t.Front - (long)r.length > Length(s))
                    {
                        t.Phase = TrainPhase.Idle;
                        t.Runs++;
                        t.Dir = -t.Dir;
                        t.HitThisRun.Clear();
                        t.NextRun += Math.Max(r.intervalTicks, r.warningTicks + 1 + (int)((Length(s) + r.length) / r.speed));
                        t.Add(new TrainEvent { Tick = s.Tick, Kind = TrainEventKind.End, Dir = t.Dir, HeroIndex = -1 });
                    }
                    break;
            }
        }

        // Every living unit on the track within the train's span (not under the trestle) not yet hit this run takes
        // the hit and is pushed off; the dead leave the field with no reward for anyone.
        static void Hit(MatchState s, GameDefs d)
        {
            if (!Body(s, d, out long lo, out long hi)) return;
            var t = s.Lane.Train;
            var r = d.train;
            bool anyDead = false;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0) continue;
                Project(s, u.Pos, out long along, out long across);
                if (Math.Abs(across) > r.halfWidth || along < lo || along > hi || along < 0 || along > Length(s)) continue;
                if (OnTrestle(s, d, along) || t.HitThisRun.Contains(u.Id)) continue;
                t.HitThisRun.Add(u.Id);
                long damage = r.damageFlat + (long)u.MaxHp * r.damagePercent / 100;
                if (u.IsHero && !r.killsHeroes && damage >= u.Hp) damage = Math.Max(0, u.Hp - 1);
                u.Hp -= StreamStats.Hit(s, d, null, u, (int)Math.Min(int.MaxValue, damage), HitFrom.World);
                var push = PointAt(s, along, Side(s, d, u, across) * ((long)r.halfWidth + r.pushMargin));
                if (Placeable(s, push)) u.Pos = push;
                u.TargetEntityId = 0;
                t.Add(new TrainEvent
                {
                    Tick = s.Tick, Kind = TrainEventKind.Hit, UnitId = u.Id, Owner = u.Owner, HeroIndex = u.IsHero ? u.HeroIndex : -1,
                    Damage = (int)damage, Dir = t.Dir, Killed = u.Hp <= 0,
                });
                if (u.Hp <= 0) anyDead = true;
            }
            if (anyDead) RemoveDead(s, d);
            HitHaulers(s, d, lo, hi);
        }

        // QA 2 I2: a hauler on the track where the train passes is knocked down: it drops its load and is out of work
        // for gather.downTicks, as when raided (one hit per run; in HitThisRun as -(id + 1)).
        static void HitHaulers(MatchState s, GameDefs d, long lo, long hi)
        {
            var g = s.Gather;
            if (g == null || g.Haulers.Count == 0 || d.gather == null) return;
            var t = s.Lane.Train;
            var r = d.train;
            for (int i = 0; i < g.Haulers.Count; i++)
            {
                var h = g.Haulers[i];
                if (h.State == HaulerState.Down) continue;
                Project(s, h.Pos, out long along, out long across);
                if (Math.Abs(across) > r.halfWidth || along < lo || along > hi || along < 0 || along > Length(s)) continue;
                if (OnTrestle(s, d, along) || t.HitThisRun.Contains(-(h.Id + 1))) continue;
                t.HitThisRun.Add(-(h.Id + 1));
                h.Carry = 0;
                h.DropId = 0;
                h.State = HaulerState.Down;
                h.Timer = d.gather.downTicks;
                if (h.Owner >= 0 && h.Owner < g.Drops.Length) g.Drops[h.Owner]++;
            }
        }

        static bool Placeable(MatchState s, Vec2i p)
        {
            if (p.X < 0 || p.Y < 0 || p.X >= s.Map.Width * Geo.Tile || p.Y >= s.Map.Height * Geo.Tile) return false;
            return s.Occupancy.BuildingAt(new TilePos(p.X / Geo.Tile, p.Y / Geo.Tile)) == 0;
        }

        // The train's dead: a hero starts its respawn wait (nobody is paid), a creep frees its board slot, a monster
        // counts toward its camp's clear but pays nobody.
        internal static void RemoveDead(MatchState s, GameDefs d)
        {
            int kept = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp > 0) { s.Units[kept++] = u; continue; }
                if (u.Owner == Camps.Neutral) { Camps.MonsterDied(s, d, u, false); continue; } // QA 2 M1: no reward
                if (u.Owner < 0 || u.Owner >= s.Players.Length) continue;
                if (u.IsHero)
                {
                    var own = Teams.Of(s, u);
                    if (own != null && own.UnitId == u.Id)
                    {
                        own.Mode = HeroMode.Dead;
                        own.UnitId = 0;
                        own.RespawnTicks = HeroSystem.RespawnTicksFor(d, own.Level);
                        SheriffsHand.HeroDown(s, own); // the Sheriff's Hand: the longer wait after a Last Round
                        var credit = TeamSystem.Of(s, own); if (credit != null) credit.LastKiller = -1; // wiring: the train credits nobody
                        TeamSystem.HeroDied(s, own);
                        MatchStats.HeroDied(s, own); // loss-feedback round
                        BattleMissions.HeroDied(s, own); // campaign
                    }
                    continue;
                }
                Board.FreeSlot(s, u); // a turned fighter frees its slot on the board it was turned from
            }
            s.Units.RemoveRange(kept, s.Units.Count - kept);
        }

        // ---- Read-outs (view, log, harness) ----

        /// <summary>Ticks until the next warning starts (0 during a warning or a run).</summary>
        public static int TicksToWarning(MatchState s, GameDefs d)
        {
            var t = s.Lane.Train;
            if (t.Phase != TrainPhase.Idle || d.train == null) return 0;
            return Math.Max(0, t.NextRun - d.train.warningTicks - s.Tick);
        }

        /// <summary>The lanes' crossings: where each lane's waypoint line meets the track (milli-tile points; one per lane at most).</summary>
        public static List<Vec2i> Crossings(MatchState s)
        {
            var list = new List<Vec2i>();
            foreach (var lane in s.Map.Lanes)
            {
                var w = lane.Waypoints;
                for (int i = 0; i + 1 < w.Length; i++)
                {
                    Project(s, Geo.TileCenter(w[i]), out long a0, out long c0);
                    Project(s, Geo.TileCenter(w[i + 1]), out long a1, out long c1);
                    if ((c0 > 0) == (c1 > 0) && c0 != 0 && c1 != 0) continue;
                    long span = c0 - c1;
                    long along = span == 0 ? a0 : a0 + (a1 - a0) * c0 / span;
                    list.Add(PointAt(s, along, 0));
                    break;
                }
            }
            return list;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var t = s.Lane.Train;
            h.Add((int)t.Phase); h.Add(t.NextRun); h.Add(t.Dir); h.Add(t.Front); h.Add(t.Runs);
            h.Add(t.HitThisRun.Count);
            for (int i = 0; i < t.HitThisRun.Count; i++) h.Add(t.HitThisRun[i]);
            h.Add(t.Dropped);
            h.Add(t.Events.Count);
            foreach (var e in t.Events)
            {
                h.Add(e.Tick); h.Add((int)e.Kind); h.Add(e.UnitId); h.Add(Camps.InSum(e.Owner)); h.Add(e.HeroIndex); h.Add(e.Damage); h.Add(e.Dir); h.Add(e.Killed);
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
