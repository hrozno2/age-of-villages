using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Ironhorse Cut: the player's Switch House sends the next Night Freight down lane Lane (see <see cref="NightFreight.CheckThrow"/>).</summary>
    public sealed class ThrowSwitch : Command
    {
        public int Lane;
    }

    public enum SwitchResult : byte { Ok, Off, NoLane, NoSwitchHouse, Cooldown, AlreadySet, CannotAfford }

    /// <summary>The Night Freight's mutable state; in the checksum on Ironhorse Cut only.</summary>
    public sealed class NightFreightState
    {
        public bool On;
        public TrainPhase Phase;
        /// <summary>Tick the next (or current) run starts.</summary>
        public int NextRun;
        /// <summary>The lane of the run being warned of or under way, the end it starts from (the player whose hall it leaves) and the side that threw the switch for it (-1 nobody).</summary>
        public int Lane, From, Thrower = -1;
        /// <summary>Milli-tiles the locomotive has come.</summary>
        public int Front;
        public int Runs;
        /// <summary>Where the run after that goes, and who last said so (-1: nobody, so the usual lane).</summary>
        public int NextLane, NextThrower = -1;
        /// <summary>Per player: ticks until it may throw again, and throws so far.</summary>
        public int[] Cooldown = new int[0], Throws = new int[0];
        /// <summary>Ids of the units already hit in this run (a hauler as -(id + 1)).</summary>
        public List<int> Hit = new List<int>();
    }

    /// <summary>
    /// Ironhorse Cut's Night Freight. Every lane is a rail bed; on a schedule a whistle sounds and a train runs one bed
    /// from one hall to the other, from each end in turn. It takes the middle bed unless a side has thrown its Switch
    /// House since the last whistle: the last throw wins, and the whistle locks it. Any unit on the rails outside both
    /// towns takes the train's damage once (the side that threw the switch a share of it, for its men had word). Nobody
    /// is paid for what it kills. Heroes step off the rails in time unless something holds them.
    /// </summary>
    public static class NightFreight
    {
        static NightFreightRules Rules(GameDefs d) { return d.frontier != null ? d.frontier.freight : null; }

        internal static void Init(MatchState s, GameDefs d)
        {
            var r = Rules(d);
            var st = s.Frontier.Freight;
            if (r == null || d.train == null || s.Map.Features == null || s.Map.Features.Shape != MapLayout.IronhorseCut) return;
            st.On = true;
            st.NextRun = r.firstRunTicks;
            st.Lane = st.NextLane = Usual(s, r);
            st.Cooldown = new int[s.Players.Length];
            st.Throws = new int[s.Players.Length];
        }

        static int Usual(MatchState s, NightFreightRules r) { return Math.Min(r.lane, s.Map.Lanes.Length - 1); }

        /// <summary>The lane the next freight takes (the one whistled for or running, else the one the switches stand at).</summary>
        public static int LaneAhead(MatchState s) { var st = s.Frontier.Freight; return st.Phase == TrainPhase.Idle ? st.NextLane : st.Lane; }

        /// <summary>Ticks until the next freight sets off; 0 while one runs.</summary>
        public static int TicksToRun(MatchState s) { var st = s.Frontier.Freight; return st.Phase == TrainPhase.Running ? 0 : Math.Max(0, st.NextRun - s.Tick); }

        // ---- The switch ----

        internal static PlacementResult CheckPlace(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            var h = Rules(d).switchHouse;
            if (FrontierSystem.Count(s, player, def, false) >= h.cap) return PlacementResult.PostCap;
            var b = d.buildings[def];
            var centre = new Vec2i(origin.X * Geo.Tile + b.width * Geo.Tile / 2, origin.Y * Geo.Tile + b.height * Geo.Tile / 2);
            for (int l = 0; l < s.Map.Lanes.Length; l++)
                if (SupplyLine.OnLane(s, 0, l, centre, (long)h.railReach * Geo.Tile, out _)) return PlacementResult.Ok;
            return PlacementResult.NeedsRail;
        }

        /// <summary>Whether the player may throw the switch to this lane now.</summary>
        public static SwitchResult CheckThrow(MatchState s, GameDefs d, int player, int lane)
        {
            var st = s.Frontier.Freight;
            var r = Rules(d);
            if (!st.On || r.switchHouse == null || player < 0 || player >= st.Cooldown.Length) return SwitchResult.Off;
            if (lane < 0 || lane >= s.Map.Lanes.Length) return SwitchResult.NoLane;
            if (FrontierSystem.Count(s, player, FrontierSystem.SwitchDef(s, d), true) == 0) return SwitchResult.NoSwitchHouse;
            if (st.Cooldown[player] > 0) return SwitchResult.Cooldown;
            if (st.NextLane == lane && (st.NextThrower < 0 || !Sides.Hostile(s, st.NextThrower, player))) return SwitchResult.AlreadySet;
            return s.Players[player].Gold < r.switchHouse.costGold * 1000L ? SwitchResult.CannotAfford : SwitchResult.Ok;
        }

        internal static void Throw(MatchState s, GameDefs d, int player, int lane)
        {
            if (CheckThrow(s, d, player, lane) != SwitchResult.Ok) return;
            var st = s.Frontier.Freight;
            var h = Rules(d).switchHouse;
            s.Players[player].Gold -= h.costGold * 1000;
            st.NextLane = lane;
            st.NextThrower = player;
            st.Cooldown[player] = h.cooldownTicks;
            st.Throws[player]++;
            s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.SwitchThrown, Player = player, Lane = lane });
        }

        // ---- The run ----

        internal static void Step(MatchState s, GameDefs d)
        {
            var st = s.Frontier.Freight;
            if (!st.On) return;
            var r = Rules(d);
            for (int p = 0; p < st.Cooldown.Length; p++) if (st.Cooldown[p] > 0) st.Cooldown[p]--;
            switch (st.Phase)
            {
                case TrainPhase.Idle:
                    if (s.Tick < st.NextRun - r.warningTicks) return;
                    if (!ObjectiveSystem.Clear(s, r.warningTicks + (int)((SupplyLine.LaneLength(s, st.NextLane) + r.length) / r.speed))) { st.NextRun = s.Tick + 1 + r.warningTicks; return; } // a big fight goes first
                    st.Phase = TrainPhase.Warning;
                    st.Lane = st.NextLane;
                    st.Thrower = st.NextThrower;
                    st.NextLane = Usual(s, r);
                    st.NextThrower = -1;
                    s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.FreightWarning, Player = st.Thrower, Lane = st.Lane });
                    return;
                case TrainPhase.Warning:
                    if (s.Tick < st.NextRun) return;
                    st.Phase = TrainPhase.Running;
                    st.Front = 0;
                    st.Hit.Clear();
                    s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.FreightRun, Player = st.Thrower, Lane = st.Lane });
                    return;
                default:
                    st.Front += r.speed;
                    Strike(s, d, r);
                    long length = SupplyLine.LaneLength(s, st.Lane);
                    if (st.Front - (long)r.length <= length) return;
                    st.Phase = TrainPhase.Idle;
                    st.Runs++;
                    st.From = 1 - st.From;
                    st.Hit.Clear();
                    st.NextRun += Math.Max(r.intervalTicks, r.warningTicks + 1 + (int)((length + r.length) / r.speed));
                    return;
            }
        }

        static bool InTown(MatchState s, GameDefs d, Vec2i p)
        {
            for (int t = 0; t < s.Map.TownHalls.Length; t++) if (Defence.InZone(s, d, t, p)) return true;
            return false;
        }

        static void Strike(MatchState s, GameDefs d, NightFreightRules r)
        {
            var st = s.Frontier.Freight;
            var train = d.train;
            long hi = st.Front, lo = st.Front - (long)r.length;
            bool anyDead = false;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || !SupplyLine.OnLane(s, st.From, st.Lane, u.Pos, r.halfWidth, out long along) || along < lo || along > hi) continue;
                if (st.Hit.Contains(u.Id) || InTown(s, d, u.Pos)) continue;
                st.Hit.Add(u.Id);
                long damage = (train.damageFlat + (long)u.MaxHp * train.damagePercent / 100) * r.damagePercent / 100;
                if (st.Thrower >= 0 && !Sides.Hostile(s, u.Owner, st.Thrower)) damage = damage * r.throwerPercent / 100;
                if (u.IsHero && !train.killsHeroes && damage >= u.Hp) damage = Math.Max(0, u.Hp - 1);
                u.Hp -= StreamStats.Hit(s, d, null, u, (int)Math.Min(int.MaxValue, damage), HitFrom.World);
                if (u.Hp <= 0) { u.TargetEntityId = 0; anyDead = true; }
                s.Frontier.Add(new FrontierEvent
                {
                    Tick = s.Tick, Kind = FrontierEventKind.FreightHit, Player = u.Owner, Lane = st.Lane, A = u.IsHero ? u.HeroIndex : -1, B = u.Hp <= 0 ? 1 : 0,
                });
            }
            if (anyDead) TrainSystem.RemoveDead(s, d);
            var g = s.Gather;
            if (g == null || d.gather == null) return;
            for (int i = 0; i < g.Haulers.Count; i++)
            {
                var h = g.Haulers[i];
                if (h.State == HaulerState.Down || st.Hit.Contains(-(h.Id + 1))) continue;
                if (!SupplyLine.OnLane(s, st.From, st.Lane, h.Pos, r.halfWidth, out long along) || along < lo || along > hi || InTown(s, d, h.Pos)) continue;
                st.Hit.Add(-(h.Id + 1));
                h.Carry = 0;
                h.DropId = 0;
                h.State = HaulerState.Down;
                h.Timer = d.gather.downTicks;
                if (h.Owner >= 0 && h.Owner < g.Drops.Length) g.Drops[h.Owner]++;
            }
        }

        // ---- Heroes and the rails ----

        // Whether the spot, this far along the run, is (or within dodgeLeadTicks will be) under the train.
        static bool Danger(MatchState s, NightFreightRules r, long along)
        {
            var st = s.Frontier.Freight;
            long front;
            if (st.Phase == TrainPhase.Running) front = st.Front;
            else if (st.Phase == TrainPhase.Warning) front = -(long)Math.Max(0, st.NextRun - s.Tick) * r.speed;
            else return false;
            return along >= front - r.length && along <= front + (long)r.dodgeLeadTicks * r.speed;
        }

        /// <summary>A hero on or beside the rails of the coming freight walks straight off to the side it is on (see TrainSystem.Dodge).</summary>
        public static bool Dodge(MatchState s, GameDefs d, Unit u, out Vec2i to)
        {
            to = u.Pos;
            var st = s.Frontier.Freight;
            if (!st.On || !u.IsHero || st.Phase == TrainPhase.Idle) return false;
            var r = Rules(d);
            long edge = (long)r.halfWidth + r.dodgeMargin;
            if (!SupplyLine.OnLane(s, st.From, st.Lane, u.Pos, edge, out long along) || !Danger(s, r, along) || InTown(s, d, u.Pos)) return false;
            var on = SupplyLine.PointAlong(s, st.From, st.Lane, along, out var dir);
            long dx = dir.X, dy = dir.Y, len = Math.Max(1, HeroRoute.Isqrt(dx * dx + dy * dy));
            long across = (dx * (u.Pos.Y - on.Y) - dy * (u.Pos.X - on.X)) / len;
            // On the line itself: whichever side the unit's number says, so two heroes there do not always pick one.
            int side = across > 0 ? 1 : across < 0 ? -1 : (u.Id & 1) == 0 ? 1 : -1;
            long off = side * (edge + 500);
            to = new Vec2i((int)(on.X - dy * off / len), (int)(on.Y + dx * off / len));
            var t = new TilePos(to.X / Geo.Tile, to.Y / Geo.Tile);
            if (to.X >= 0 && to.Y >= 0 && s.Map.InBounds(t.X, t.Y) && !TerrainRules.Blocks(s, t)) return true;
            to = new Vec2i((int)(on.X + dy * off / len), (int)(on.Y - dx * off / len));
            return true;
        }

        /// <summary>A hero that has just stepped onto the rails in front of the freight steps back (see TrainSystem.Hold).</summary>
        internal static void Hold(MatchState s, GameDefs d, Unit u, Vec2i was)
        {
            var st = s.Frontier.Freight;
            if (!st.On || !u.IsHero || u.Hp <= 0 || st.Phase == TrainPhase.Idle || (was.X == u.Pos.X && was.Y == u.Pos.Y)) return;
            var r = Rules(d);
            long edge = (long)r.halfWidth + r.dodgeMargin;
            if (!SupplyLine.OnLane(s, st.From, st.Lane, u.Pos, edge, out long along) || !Danger(s, r, along) || InTown(s, d, u.Pos)) return;
            if (SupplyLine.OnLane(s, st.From, st.Lane, was, edge, out _)) return;
            u.Pos = was;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.Frontier.Freight;
            if (!st.On) return;
            h.Add((int)st.Phase); h.Add(st.NextRun); h.Add(st.Lane); h.Add(st.From); h.Add(st.Thrower); h.Add(st.Front); h.Add(st.Runs);
            h.Add(st.NextLane); h.Add(st.NextThrower);
            for (int p = 0; p < st.Cooldown.Length; p++) { h.Add(st.Cooldown[p]); h.Add(st.Throws[p]); }
            PeoplesSystem.Add(ref h, st.Hit);
        }
    }
}
