namespace AgeOfVillages.Sim
{
    /// <summary>Gold a fallen hero left on the ground.</summary>
    public sealed class GoldSack
    {
        public int Id;
        /// <summary>Milli-gold in it, and the ticks it still lies there.</summary>
        public int Gold, Ticks;
        /// <summary>Index of the hero who left it.</summary>
        public int Hero;
        public Vec2i Pos;
    }

    /// <summary>A hauler's walk to a sack and home with it; the hauler's own camp work waits meanwhile.</summary>
    public sealed class SackErrand
    {
        public int Hauler, Owner;
        /// <summary>The sack walked to; 0 once it is on the hauler's back.</summary>
        public int Sack;
        /// <summary>Milli-gold carried; 0 on the way out.</summary>
        public int Carry;
        public int Hero = -1;
        /// <summary>Where the hauler was last: a carried sack falls there if the hauler goes.</summary>
        public Vec2i At;
    }

    /// <summary>
    /// House rule, Gold Rush Fever. Towns earn more gold and hero purses fill faster; a hero that is killed leaves a
    /// share of its purse on the ground in a sack. Either town's nearest idle hauler walks out for it (one hauler per
    /// town and sack, none while an enemy stands by it), carries it to its nearest drop-off, and the whole sack goes into
    /// that town's stock. A hauler that is hit drops the sack where it stands; a sack nobody fetches is lost in time. On
    /// a map without resource points there are no haulers, so nothing is dropped.
    /// </summary>
    public static class GoldRush
    {
        // How often idle haulers look for sacks.
        const int LookEvery = 5;

        static bool On(MatchState s) { return HouseRules.On(s, HouseRule.GoldRush); }

        /// <summary>An amount of town gold income with the rush in it.</summary>
        public static int TownGold(MatchState s, GameDefs d, int amount)
        {
            return On(s) ? (int)((long)amount * (100 + d.houseRules.goldRush.townGoldPercent) / 100) : amount;
        }

        /// <summary>A hero's purse pay a minute with the rush in it.</summary>
        public static int HeroPay(MatchState s, GameDefs d, int amount)
        {
            return On(s) ? (int)((long)amount * (100 + d.houseRules.goldRush.purseGoldPercent) / 100) : amount;
        }

        internal static void HeroDown(MatchState s, GameDefs d, HeroState h, Vec2i at)
        {
            var r = d.houseRules.goldRush;
            if (!Gathering.Active(s, d)) return;
            int gold = (int)((long)h.Purse * r.sackPursePercent / 100) / 1000 * 1000;
            if (gold < r.sackMinGold * 1000) return;
            h.Purse -= gold;
            Drop(s, r, gold, h.Index, at);
        }

        static void Drop(MatchState s, GoldRushRules r, int gold, int hero, Vec2i at)
        {
            var st = s.HouseRules;
            if (st.Sacks.Count >= r.maxSacks) Lose(s, 0);
            st.Sacks.Add(new GoldSack { Id = st.NextSackId++, Gold = gold, Ticks = r.sackLifeTicks, Hero = hero, Pos = at });
            Event(s, HouseRuleEventKind.SackDropped, hero >= 0 ? s.Heroes[hero].Owner : -1, hero, gold, at);
        }

        static void Lose(MatchState s, int index)
        {
            var k = s.HouseRules.Sacks[index];
            s.HouseRules.Sacks.RemoveAt(index);
            Event(s, HouseRuleEventKind.SackLost, -1, k.Hero, k.Gold, k.Pos);
        }

        static void Event(MatchState s, HouseRuleEventKind kind, int player, int hero, int milliGold, Vec2i at)
        {
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = kind, Player = player, Hero = hero, Gold = milliGold / 1000, At = at });
        }

        /// <summary>Sacks grow old; errands whose hauler is gone end (a carried sack falls); idle haulers are sent out.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            var st = s.HouseRules;
            var r = d.houseRules.goldRush;
            for (int i = st.Sacks.Count - 1; i >= 0; i--) if (--st.Sacks[i].Ticks <= 0) Lose(s, i);
            for (int i = st.Errands.Count - 1; i >= 0; i--)
            {
                var e = st.Errands[i];
                if (HaulerOf(s, e.Hauler) != null) continue;
                st.Errands.RemoveAt(i);
                if (e.Carry > 0) Drop(s, r, e.Carry, e.Hero, e.At);
            }
            if (st.Sacks.Count == 0 || s.Tick % LookEvery != 0) return;
            for (int i = 0; i < st.Sacks.Count; i++)
                for (int p = 0; p < s.Players.Length; p++) Send(s, r, st.Sacks[i], p);
        }

        // Sends the player's nearest idle hauler (ties to the lowest id) for the sack, unless one is on its way or an
        // enemy fighter or hero stands by the sack.
        static void Send(MatchState s, GoldRushRules r, GoldSack sack, int player)
        {
            var st = s.HouseRules;
            for (int i = 0; i < st.Errands.Count; i++) if (st.Errands[i].Owner == player && st.Errands[i].Sack == sack.Id) return;
            long danger = (long)r.fetchDangerTiles * Geo.Tile, reach = (long)r.fetchTiles * Geo.Tile;
            int rival = Sides.Rival(s, player);
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Owner == rival && u.Hp > 0 && Geo.DistSq(u.Pos, sack.Pos) <= danger * danger) return;
            }
            Hauler best = null;
            long bestDist = reach * reach;
            var list = s.Gather.Haulers;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i];
                if (h.Owner != player || h.Carry > 0 || (h.State != HaulerState.Loading && h.State != HaulerState.ToCamp)) continue;
                long dist = Geo.DistSq(h.Pos, sack.Pos);
                if (dist > bestDist || (best != null && dist == bestDist && h.Id > best.Id) || ErrandOf(s, h.Id) != null) continue;
                best = h; bestDist = dist;
            }
            if (best == null) return;
            best.State = HaulerState.ToCamp;
            best.Timer = 0;
            st.Errands.Add(new SackErrand { Hauler = best.Id, Owner = player, Sack = sack.Id, Hero = sack.Hero, At = best.Pos });
        }

        /// <summary>The errand the hauler is on, or null.</summary>
        public static SackErrand ErrandOf(MatchState s, int hauler)
        {
            var list = s.HouseRules.Errands;
            for (int i = 0; i < list.Count; i++) if (list[i].Hauler == hauler) return list[i];
            return null;
        }

        static Hauler HaulerOf(MatchState s, int id)
        {
            var list = s.Gather.Haulers;
            for (int i = 0; i < list.Count; i++) if (list[i].Id == id) return list[i];
            return null;
        }

        /// <summary>
        /// The hauler's turn while it is on an errand; false when it has none (or just ended it), and its camp work goes
        /// on. Called by GatherSystem for every hauler; with no errand running it costs one look at an empty list.
        /// </summary>
        internal static bool Act(MatchState s, GameDefs d, Hauler h, Building camp)
        {
            var st = s.HouseRules;
            if (st.Errands.Count == 0) return false;
            var e = ErrandOf(s, h.Id);
            if (e == null) return false;
            e.At = h.Pos;
            if (h.State == HaulerState.Down)
            {
                st.Errands.Remove(e);
                if (e.Carry > 0) Drop(s, d.houseRules.goldRush, e.Carry, e.Hero, h.Pos);
                return false;
            }
            if (e.Carry <= 0)
            {
                int at = -1;
                for (int i = 0; i < st.Sacks.Count; i++) if (st.Sacks[i].Id == e.Sack) { at = i; break; }
                if (at < 0) { st.Errands.Remove(e); return false; }
                var sack = st.Sacks[at];
                if (!GatherSystem.WalkTo(s, d, h, sack.Pos, d.gather.deliverReach, camp.Id)) return true;
                e.Carry = sack.Gold;
                e.Sack = 0;
                st.Sacks.RemoveAt(at);
                Event(s, HouseRuleEventKind.SackPicked, h.Owner, sack.Hero, sack.Gold, h.Pos);
                return true;
            }
            var drop = Gathering.Dropoff(s, d, h.Owner, h.Pos);
            if (drop == null || !GatherSystem.WalkTo(s, d, h, drop, camp)) return true;
            s.Players[h.Owner].Gold += e.Carry;
            st.Banked[h.Owner] += e.Carry;
            Event(s, HouseRuleEventKind.SackBanked, h.Owner, e.Hero, e.Carry, h.Pos);
            st.Errands.Remove(e);
            h.State = HaulerState.ToCamp;
            return true;
        }
    }
}
