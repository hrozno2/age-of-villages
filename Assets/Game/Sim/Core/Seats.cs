using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What a match with more than two seats keeps track of: who plays with whom, who is out, and which enemy each seat
    /// is turned on. Every array is empty in a two-seat match, whose rules, saves and checksums know nothing of this.
    /// </summary>
    public sealed class SeatState
    {
        /// <summary>The team of each seat; empty with two seats (each its own team).</summary>
        public int[] Teams = new int[0];
        /// <summary>The enemy seat each seat is turned on (see <see cref="Sides.Rival"/>); -1 for none left.</summary>
        public int[] Focus = new int[0];
        /// <summary>Seats whose town has fallen: their people are gone and they take no more part.</summary>
        public bool[] Out = new bool[0];
        /// <summary>Tick each seat fell; -1 while it stands.</summary>
        public int[] OutAt = new int[0];
        /// <summary>Percent on the hp and damage of each seat's fighters and heroes (the city's; siege.city.guardPercent).</summary>
        public int[] Guard = new int[0];
    }

    /// <summary>
    /// More than two seats (the final battle): a town that loses its hall, or resigns, is out, and the match goes on
    /// until one team is left. Also keeps each seat's focus: the living enemy town with the least tower and hall health.
    /// </summary>
    public static class SeatSystem
    {
        /// <summary>Ticks between two looks at whom a seat should turn on.</summary>
        const int FocusTicks = 100;

        /// <summary>Whether this match has more than two seats, and so the rules here.</summary>
        public static bool Active(MatchState s) { return s.Seats.Teams.Length > 0; }

        /// <summary>Whether the seat's town has fallen while the match goes on (never with two seats).</summary>
        public static bool IsOut(MatchState s, int player)
        {
            var o = s.Seats.Out;
            return player >= 0 && player < o.Length && o[player];
        }

        /// <summary>The value with the seat's guard percent on it; unchanged with two seats.</summary>
        public static int Guarded(MatchState s, int player, int value)
        {
            var g = s.Seats.Guard;
            return player < 0 || player >= g.Length || g[player] == 0 ? value : (int)((long)value * (100 + g[player]) / 100);
        }

        internal static void Init(MatchState s, GameDefs d, int[] teams)
        {
            int n = s.Players.Length;
            if (n <= 2) return;
            var st = s.Seats;
            st.Teams = new int[n];
            for (int p = 0; p < n; p++) st.Teams[p] = teams != null && p < teams.Length ? teams[p] : p;
            s.Lane.BuffTicks = new int[n]; s.Lane.CampsCleared = new int[n]; s.Lane.BossKills = new int[n];
            s.Gather.Loads = new int[n]; s.Gather.Drops = new int[n]; s.Gather.Delivered = new int[n * 3];
            st.Focus = new int[n];
            st.Out = new bool[n];
            st.OutAt = new int[n];
            st.Guard = new int[n];
            s.Fort.Sides = new FortSide[n];
            for (int p = 0; p < n; p++) s.Fort.Sides[p] = new FortSide();
            for (int p = 0; p < n; p++) { st.OutAt[p] = -1; st.Focus[p] = Weakest(s, d, p); }
        }

        /// <summary>After the fighting, before the victory rule: fallen towns go, and every seat looks to its enemies.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            if (!Active(s)) return;
            Siege.Step(s, d);
            bool fell = false;
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (s.Seats.Out[p] || Sides.Alive(s, p)) continue;
                Fall(s, d, p);
                fell = true;
            }
            if (fell || s.Tick % FocusTicks == 0)
                for (int p = 0; p < s.Players.Length; p++)
                {
                    int to = Weakest(s, d, p);
                    if (to == s.Seats.Focus[p]) continue;
                    s.Seats.Focus[p] = to;
                    s.Occupancy.Touch(); // the fields to "the enemy town" lead somewhere else now
                }
        }

        // The living enemy seat with the least structure health, the last seat on a tie (so the player's town is not picked first); -1 when none is left.
        static int Weakest(MatchState s, GameDefs d, int player)
        {
            int best = -1, least = 0;
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (s.Seats.Out[p] || !Sides.Hostile(s, player, p)) continue;
                int hp = LaneSystem.StructureHealth(s, p, d);
                if (best >= 0 && hp > least) continue;
                best = p; least = hp;
            }
            return best;
        }

        // The town is lost: its hall stays as a ruin at 0 hp, everything else of it leaves the field.
        static void Fall(MatchState s, GameDefs d, int player)
        {
            s.Seats.Out[player] = true;
            s.Seats.OutAt[player] = s.Tick;
            int hallDef = DefIndex.Building(d, Placement.TownHallId);
            int kept = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player) { s.Buildings[kept++] = b; continue; }
                if (b.Def == hallDef) { b.Hp = 0; s.Buildings[kept++] = b; continue; }
                s.Occupancy.Clear(b, d.buildings[b.Def]);
            }
            s.Buildings.RemoveRange(kept, s.Buildings.Count - kept);
            s.Builders[player].Queue.Clear();
            s.Gather.Haulers.RemoveAll(h => h.Owner == player);
            foreach (var u in s.Units) if (u.Owner == player) Board.FreeSlot(s, u); // fighters it had turned free their own town's slot
            s.Units.RemoveAll(u => u.Owner == player);
            var slots = s.Players[player].SlotUnitId;
            Array.Clear(slots, 0, slots.Length);
            foreach (var h in s.Heroes)
            {
                if (h.Owner != player) continue;
                h.Mode = HeroMode.Dead;
                h.UnitId = 0;
                h.RespawnTicks = 0; // never counts down to a return
            }
            // Whoever was fighting down a lane of this town turns to the lanes that are still open.
            foreach (var h in s.Heroes) if (Closed(s, h.Lane, h.Owner)) { h.Lane = Lanes.OfSlot(s, d, h.Owner, h.Slot); }
            foreach (var u in s.Units) if (u.Owner != Camps.Neutral && Closed(s, u.Lane, u.Owner)) u.Lane = u.IsHero ? Teams.Of(s, u).Lane : Lanes.OfSlot(s, d, u.Owner, Math.Max(0, u.Slot));
        }

        static bool Closed(MatchState s, int lane, int owner)
        {
            return owner >= 0 && lane >= 0 && lane < s.Map.Lanes.Length && !IsOut(s, owner) && !Lanes.Open(s, lane, owner);
        }

        /// <summary>The team still standing when only one is, -1 when nobody is, -2 while two or more are.</summary>
        internal static int LastTeam(MatchState s)
        {
            int team = -1;
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (s.Seats.Out[p]) continue;
                int t = Sides.TeamOf(s, p);
                if (team == -1) team = t;
                else if (team != t) return -2;
            }
            return team;
        }

        /// <summary>Everything above, when there is anything: a two-seat match adds nothing to its checksum.</summary>
        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            if (!Active(s)) return;
            for (int p = 0; p < s.Seats.Teams.Length; p++)
            {
                h.Add(s.Seats.Teams[p]); h.Add(s.Seats.Focus[p]); h.Add(s.Seats.Out[p]); h.Add(s.Seats.OutAt[p]); h.Add(s.Seats.Guard[p]);
            }
        }
    }
}
