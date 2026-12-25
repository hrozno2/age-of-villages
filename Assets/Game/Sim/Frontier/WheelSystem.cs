using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>What the Wheel can land on. The numbers are the ids in commands, saves and frontier.wheel.events (entry n - 1).</summary>
    public enum WheelEvent : byte { None, PowderNight, Gravecall, GoldRain, DeadCalm, DoubleStakes, SnakeEyes }

    /// <summary>The Wheelhouse: the player's Croupier's Post number Slot (0 or 1) strikes this event from the Wheel (0: puts it back).</summary>
    public sealed class StrikeWheelEvent : Command
    {
        public int Slot, Event;
    }

    public enum CroupierResult : byte { Ok, Off, NoPost, BadEvent, AlreadyStruck }

    /// <summary>The Wheel's mutable state; in the checksum at the Wheelhouse only.</summary>
    public sealed class WheelState
    {
        public bool On;
        /// <summary>Boss kills per side the Wheel has already turned for.</summary>
        public int[] Seen = new int[0];
        /// <summary>The event under way (0 none), the side that felled the Thunderbird for it and the tick it ends.</summary>
        public int Event, Side = -1, EndTick;
        public int Spins;
        /// <summary>Dead Calm: the weather is off from CalmFrom until CalmUntil (both 0 at first).</summary>
        public int CalmFrom, CalmUntil;
        /// <summary>Per player, MaxBans entries: the event each of its Posts strikes (0 none).</summary>
        public int[] Bans = new int[0];
        /// <summary>Ids of the risen dead still on the field.</summary>
        public List<int> Risen = new List<int>();
        // Reused each tick of a Powder Night: the indexes of this tick's fallen.
        [NotSaved] internal List<int> Fallen = new List<int>();
    }

    /// <summary>
    /// The Wheelhouse's Wheel. Each time the Thunderbird falls the Wheel turns and lands on one event of six that is not
    /// struck out, drawn by the match's own generator, for both towns alike: a new one cuts the old one short.
    /// <list type="bullet">
    /// <item>Powder Night: a fighter that falls goes off like a keg and hurts every fighter and hero near it, whoever's.</item>
    /// <item>Gravecall: packs rise at the ruins and walk their nearest lane against the town they rose by.</item>
    /// <item>Gold Rain: every building costs less.</item>
    /// <item>Dead Calm: the weather stops, and fighters and heroes of both towns mend.</item>
    /// <item>Double Stakes: a hero's purse for kills is doubled.</item>
    /// <item>Snake Eyes: no tower fires, for a short while.</item>
    /// </list>
    /// </summary>
    public static class WheelSystem
    {
        public const int Events = 6, MaxBans = 2;

        static WheelRules Rules(GameDefs d) { return d.frontier != null ? d.frontier.wheel : null; }

        internal static void Init(MatchState s, GameDefs d)
        {
            if (Rules(d) == null || Stream.On(s) || s.Map.Features == null || s.Map.Features.Shape != MapLayout.Wheelhouse) return;
            var st = s.Frontier.Wheel;
            st.On = true;
            st.Seen = new int[s.Players.Length];
            st.Bans = new int[s.Players.Length * MaxBans];
        }

        /// <summary>The event under way now, or None.</summary>
        public static WheelEvent Now(MatchState s) { return (WheelEvent)s.Frontier.Wheel.Event; }

        public static bool Is(MatchState s, WheelEvent e) { return s.Frontier.Wheel.Event == (int)e; }

        /// <summary>Whether Dead Calm holds the weather off at this tick.</summary>
        internal static bool CalmAt(MatchState s, int tick) { var st = s.Frontier.Wheel; return tick >= st.CalmFrom && tick < st.CalmUntil; }

        /// <summary>The event's name and words, or null.</summary>
        public static WheelEventDef Words(GameDefs d, int e)
        {
            var r = Rules(d);
            return r != null && r.events != null && e >= 1 && e <= r.events.Count ? r.events[e - 1] : null;
        }

        // ---- The Croupier's Posts ----

        /// <summary>Complete Posts the player has, at most MaxBans.</summary>
        public static int Posts(MatchState s, GameDefs d, int player)
        {
            return Math.Min(MaxBans, FrontierSystem.Count(s, player, FrontierSystem.CroupierDef(s, d), true));
        }

        /// <summary>The event the player's slot strikes (0 none); it counts only while that many Posts stand.</summary>
        public static int Ban(MatchState s, int player, int slot)
        {
            int i = player * MaxBans + slot;
            var bans = s.Frontier.Wheel.Bans;
            return player >= 0 && slot >= 0 && slot < MaxBans && i < bans.Length ? bans[i] : 0;
        }

        /// <summary>Whether the event is struck from the draw now, by anybody's standing Post.</summary>
        public static bool Struck(MatchState s, GameDefs d, int e)
        {
            if (e <= 0) return false;
            for (int p = 0; p < s.Players.Length; p++)
            {
                int posts = -1;
                for (int k = 0; k < MaxBans; k++)
                {
                    if (Ban(s, p, k) != e) continue;
                    if (posts < 0) posts = Posts(s, d, p);
                    if (k < posts) return true;
                }
            }
            return false;
        }

        public static CroupierResult CheckStrike(MatchState s, GameDefs d, int player, int slot, int e)
        {
            if (!s.Frontier.Wheel.On || player < 0 || player >= s.Players.Length) return CroupierResult.Off;
            if (e < 0 || e > Events || slot < 0 || slot >= MaxBans) return CroupierResult.BadEvent;
            if (Posts(s, d, player) <= slot) return CroupierResult.NoPost;
            for (int k = 0; k < MaxBans && e > 0; k++) if (Ban(s, player, k) == e) return CroupierResult.AlreadyStruck;
            return CroupierResult.Ok;
        }

        internal static void Strike(MatchState s, GameDefs d, int player, int slot, int e)
        {
            if (CheckStrike(s, d, player, slot, e) == CroupierResult.Ok) s.Frontier.Wheel.Bans[player * MaxBans + slot] = e;
        }

        // ---- The draw ----

        internal static void Step(MatchState s, GameDefs d)
        {
            var st = s.Frontier.Wheel;
            if (!st.On) return;
            var kills = s.Lane.BossKills;
            int by = -1;
            for (int p = 0; p < st.Seen.Length && kills != null && p < kills.Length; p++)
                if (kills[p] > st.Seen[p]) { st.Seen[p] = kills[p]; by = p; }
            if (by >= 0) Turn(s, d, by, 0);
            else if (st.Event != 0 && s.Tick >= st.EndTick) End(s, d, true);
            if (st.Event == (int)WheelEvent.DeadCalm) Mend(s, Rules(d));
            for (int i = st.Risen.Count - 1; i >= 0; i--) if (!Alive(s, st.Risen[i])) st.Risen.RemoveAt(i);
        }

        /// <summary>Turns the Wheel for a side: the event given, or (0) one drawn from those not struck out.</summary>
        public static void Turn(MatchState s, GameDefs d, int side, int e)
        {
            var st = s.Frontier.Wheel;
            var r = Rules(d);
            if (e <= 0)
            {
                int open = 0;
                for (int k = 1; k <= Events; k++) if (!Struck(s, d, k)) open++;
                int pick = s.Rng.Next(open);
                for (int k = 1; k <= Events && e <= 0; k++) if (!Struck(s, d, k) && pick-- == 0) e = k;
            }
            if (st.Event != 0) End(s, d, false);
            st.Event = e;
            st.Side = side;
            st.Spins++;
            st.EndTick = s.Tick + (e == (int)WheelEvent.SnakeEyes ? r.snakeEyesTicks : r.eventTicks);
            s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.WheelDrawn, Player = side, Lane = -1, A = e });
            if (e == (int)WheelEvent.DeadCalm)
            {
                // From the next tick, so this tick's change of weather is read the same way before and after it.
                if (s.Tick >= st.CalmUntil) st.CalmFrom = s.Tick + 1;
                st.CalmUntil = st.EndTick + 1;
            }
            if (e == (int)WheelEvent.Gravecall) Rise(s, d, r);
        }

        static void End(MatchState s, GameDefs d, bool tell)
        {
            var st = s.Frontier.Wheel;
            int was = st.Event;
            st.Event = 0;
            if (st.CalmUntil > s.Tick + 1) st.CalmUntil = s.Tick + 1;
            if (was == (int)WheelEvent.Gravecall)
            {
                // The dead lie down again; nobody is paid for it.
                bool any = false;
                for (int i = 0; i < s.Units.Count; i++)
                    if (st.Risen.Contains(s.Units[i].Id) && s.Units[i].Hp > 0) { s.Units[i].Hp = 0; any = true; }
                st.Risen.Clear();
                if (any) TrainSystem.RemoveDead(s, d);
            }
            if (tell) s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.WheelEnded, Player = st.Side, Lane = -1, A = was });
        }

        static bool Alive(MatchState s, int id)
        {
            for (int i = 0; i < s.Units.Count; i++) if (s.Units[i].Id == id) return s.Units[i].Hp > 0;
            return false;
        }

        // ---- The events ----

        // A pack at each ruin ("grave" points) of each half, fighting for the other town, down the nearest lane: what
        // rises by a town walks on it, so both towns are beset alike.
        static void Rise(MatchState s, GameDefs d, WheelRules r)
        {
            int def = DefIndex.Unit(d, r.graveUnit);
            var points = s.Map.Features.Points;
            if (def < 0 || points == null) return;
            var ud = d.units[def];
            for (int side = 0; side < 2; side++)
                for (int k = 0; k < points.Length; k++)
                {
                    if (!points[k].Id.StartsWith("grave", StringComparison.Ordinal)) continue;
                    var at = Geo.TileCenter(points[k].Pos);
                    if (side == 1) at = new Vec2i(s.Map.Width * Geo.Tile - at.X, s.Map.Height * Geo.Tile - at.Y);
                    int lane = NearestLane(s, at);
                    for (int n = 0; n < r.graveCount; n++)
                    {
                        var pos = new Vec2i(at.X + (n % 3 - 1) * 900, at.Y + (n / 3) * 900);
                        if (TerrainRules.Blocks(s, new TilePos(pos.X / Geo.Tile, pos.Y / Geo.Tile))) pos = at;
                        int hp = Math.Max(1, ud.hp * r.graveHpPercent / 100), damage = Math.Max(1, ud.damage * r.graveDamagePercent / 100);
                        var u = new Unit
                        {
                            Id = s.NextEntityId++, Owner = 1 - side, Def = def, Slot = -1, Lane = lane, Pos = pos, Hp = hp, MaxHp = hp, Damage = damage,
                            CooldownTicks = Math.Max(1, ud.cooldownTicks), PlainMaxHp = hp, PlainDamage = damage,
                        };
                        s.Units.Add(u);
                        s.Frontier.Wheel.Risen.Add(u.Id);
                    }
                }
        }

        /// <summary>The lane whose line passes nearest the point (the lower index on a tie).</summary>
        internal static int NearestLane(MatchState s, Vec2i p) { return NearestLane(s, p, -1); }

        /// <summary>As the last, among the lanes that end at the owner's town (-1: any lane).</summary>
        internal static int NearestLane(MatchState s, Vec2i p, int owner)
        {
            int best = owner < 0 ? 0 : Lanes.Nth(s, owner, 0);
            long bestSq = long.MaxValue;
            for (int l = 0; l < s.Map.Lanes.Length; l++)
            {
                if (owner >= 0 && !Lanes.Ends(s, l, owner)) continue;
                SupplyLine.OnLane(s, 0, l, p, 1, out long along);
                long sq = Geo.DistSq(SupplyLine.PointAlong(s, 0, l, along, out _), p);
                if (sq < bestSq) { bestSq = sq; best = l; }
            }
            return best;
        }

        static void Mend(MatchState s, WheelRules r)
        {
            if (r.calmHealPercent <= 0 || s.Tick % r.calmEveryTicks != 0) return;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || u.Owner == Camps.Neutral || u.Hp >= u.MaxHp) continue;
                u.Hp = Math.Min(u.MaxHp, u.Hp + Math.Max(1, (int)((long)u.MaxHp * r.calmHealPercent / 100)));
            }
        }

        /// <summary>
        /// Powder Night: called once the tick's damage has landed, before the dead are removed. Every fighter of either
        /// town that fell this tick bursts; those a burst kills fall with them but do not burst themselves. A hero is
        /// left with 1 health at least.
        /// </summary>
        internal static void Burst(MatchState s, GameDefs d)
        {
            var st = s.Frontier.Wheel;
            if (st.Event != (int)WheelEvent.PowderNight) return;
            var r = Rules(d);
            st.Fallen.Clear();
            for (int i = 0; i < s.Units.Count; i++)
                if (s.Units[i].Hp <= 0 && !s.Units[i].IsHero && s.Units[i].Owner != Camps.Neutral) st.Fallen.Add(i);
            long reach = (long)r.powderRadius * r.powderRadius;
            for (int k = 0; k < st.Fallen.Count; k++)
            {
                var at = s.Units[st.Fallen[k]].Pos;
                s.Frontier.Add(new FrontierEvent { Tick = s.Tick, Kind = FrontierEventKind.PowderBlast, Player = s.Units[st.Fallen[k]].Owner, Lane = -1, A = at.X, B = at.Y });
                for (int i = 0; i < s.Units.Count; i++)
                {
                    var u = s.Units[i];
                    if (u.Hp <= 0 || u.Owner == Camps.Neutral || Geo.DistSq(u.Pos, at) > reach) continue;
                    u.Hp -= StreamStats.Hit(s, d, null, u, r.powderDamage, HitFrom.World);
                    if (u.IsHero && u.Hp < 1) u.Hp = 1;
                }
            }
        }

        /// <summary>A building's price in a Gold Rain; unchanged otherwise.</summary>
        internal static int Cost(MatchState s, GameDefs d, int price)
        {
            return s.Frontier.Wheel.Event == (int)WheelEvent.GoldRain ? (int)((long)price * (100 - Rules(d).goldRainPercent) / 100) : price;
        }

        /// <summary>A hero's purse for a kill under Double Stakes; unchanged otherwise.</summary>
        public static int Purse(MatchState s, GameDefs d, int purse)
        {
            return s.Frontier.Wheel.Event == (int)WheelEvent.DoubleStakes ? (int)((long)purse * Rules(d).stakesPercent / 100) : purse;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.Frontier.Wheel;
            if (!st.On) return;
            h.Add(st.Event); h.Add(st.Side); h.Add(st.EndTick); h.Add(st.Spins); h.Add(st.CalmFrom); h.Add(st.CalmUntil);
            for (int i = 0; i < st.Seen.Length; i++) h.Add(st.Seen[i]);
            for (int i = 0; i < st.Bans.Length; i++) h.Add(st.Bans[i]);
            PeoplesSystem.Add(ref h, st.Risen);
        }
    }
}
