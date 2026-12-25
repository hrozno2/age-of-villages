using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The "demolish" block of defs.json: what cancelling a planned building and tearing down a finished one give back.</summary>
    [Serializable]
    public class DemolishRules
    {
        /// <summary>A site under construction refunds its cost falling linearly from 100% (no work yet) to this at full progress.</summary>
        public int cancelRefundMinPercent;
        /// <summary>A finished building torn down gives back this percent of its cost.</summary>
        public int demolishRefundPercent;
        /// <summary>Ticks a teardown takes (at least 1).</summary>
        public int demolishTicks;
    }

    /// <summary>The teardowns under way, in the order they began; parallel lists. In the checksum only while one runs.</summary>
    public sealed class DemolishState
    {
        public List<int> Ids = new List<int>();
        /// <summary>The tick each teardown ends on.</summary>
        public List<int> Ends = new List<int>();
        /// <summary>What each pays back when it ends, in milli-units.</summary>
        public List<int> Wood = new List<int>(), Gold = new List<int>(), Stone = new List<int>();
    }

    public enum DemolishResult : byte { Ok, NotFound, NotYours, Fixed, Finished, NotFinished, TearingDown }

    /// <summary>Cancels one of the player's planned or unfinished buildings: it leaves at once and pays back
    /// (see <see cref="Demolition.CancelRefund"/>). Bots never send it.</summary>
    public sealed class CancelBuilding : Command
    {
        public int BuildingId;
    }

    /// <summary>Starts tearing down one of the player's finished buildings: its workers leave, and after
    /// demolish.demolishTicks it leaves the field and pays back part of its cost. Bots never send it.</summary>
    public sealed class DemolishBuilding : Command
    {
        public int BuildingId;
    }

    /// <summary>
    /// The player's own way to clear a building: cancelling a planned one and demolishing a finished one. A building
    /// that goes leaves the way a destroyed one does (tiles freed, build orders dropped); housing, workers, power and
    /// auras follow from the systems that recompute them, and a tech job running on it is refunded.
    /// </summary>
    public static class Demolition
    {
        static DemolishRules Rules(GameDefs d) { return d.demolish ?? new DemolishRules(); }

        public static int TeardownTicks(GameDefs d) { return Math.Max(1, Rules(d).demolishTicks); }

        static Building Find(MatchState s, int id)
        {
            if (id <= 0) return null;
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Id == id) return s.Buildings[i];
            return null;
        }

        static int IndexOf(MatchState s, int id) { return s.Demolish == null ? -1 : s.Demolish.Ids.IndexOf(id); }

        /// <summary>Whether the building is being torn down.</summary>
        public static bool TearingDown(MatchState s, int buildingId) { return IndexOf(s, buildingId) >= 0; }

        /// <summary>Ticks the building's teardown still takes, or 0 when it is not being torn down.</summary>
        public static int TicksLeft(MatchState s, int buildingId)
        {
            int i = IndexOf(s, buildingId);
            return i < 0 ? 0 : Math.Max(0, s.Demolish.Ends[i] - s.Tick);
        }

        // Buildings the match keeps for itself: the hall, lane towers, the Hero Shop, the Town Wall and its posts,
        // and the Orc slung posts and the Elves' echoes, which come and go by their own rules.
        static bool IsFixed(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            if (def.id == Placement.TownHallId || def.laneTier > 0 || def.prebuilt) return true;
            if (FortSystem.IsTownWallSection(s, d, b) || b.Def == FortSystem.GuardDef(d)) return true;
            if (Lattice.IsEcho(d, b.Def)) return true;
            if (RuckusSystem.PostTicksLeft(s, b.Id) > 0) return true;
            return false;
        }

        static DemolishResult Common(MatchState s, GameDefs d, int player, int buildingId, out Building b)
        {
            b = Find(s, buildingId);
            if (b == null || b.Hp <= 0) return DemolishResult.NotFound;
            if (b.Owner != player) return DemolishResult.NotYours;
            if (IsFixed(s, d, b)) return DemolishResult.Fixed;
            if (TearingDown(s, buildingId)) return DemolishResult.TearingDown;
            return DemolishResult.Ok;
        }

        public static DemolishResult CheckCancel(MatchState s, GameDefs d, int player, int buildingId)
        {
            var r = Common(s, d, player, buildingId, out var b);
            if (r != DemolishResult.Ok) return r;
            return b.Complete ? DemolishResult.Finished : DemolishResult.Ok;
        }

        public static DemolishResult CheckDemolish(MatchState s, GameDefs d, int player, int buildingId)
        {
            var r = Common(s, d, player, buildingId, out var b);
            if (r != DemolishResult.Ok) return r;
            return b.Complete ? DemolishResult.Ok : DemolishResult.NotFinished;
        }

        /// <summary>The percent of its cost an unfinished building gives back when cancelled: 100 before any work
        /// (a faster builder's head start is not work), falling linearly to cancelRefundMinPercent at full progress.</summary>
        public static int CancelPercent(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            int head = FactionSystem.HeadStart(s, d, b.Owner, b.Def);
            int span = def.buildTicks - head;
            int work = b.BuildProgress - head;
            if (span <= 0 || work <= 0) return 100;
            if (work > span) work = span;
            int min = Math.Max(0, Math.Min(100, Rules(d).cancelRefundMinPercent));
            return 100 - (int)((long)(100 - min) * work / span);
        }

        /// <summary>Wood, gold and stone (whole units) cancelling the building gives back.</summary>
        public static void CancelRefund(MatchState s, GameDefs d, Building b, out int wood, out int gold, out int stone)
        {
            Refund(s, d, b, CancelPercent(s, d, b), out wood, out gold, out stone);
        }

        /// <summary>Wood, gold and stone (whole units) tearing the building down gives back.</summary>
        public static void DemolishRefund(MatchState s, GameDefs d, Building b, out int wood, out int gold, out int stone)
        {
            Refund(s, d, b, Math.Max(0, Math.Min(100, Rules(d).demolishRefundPercent)), out wood, out gold, out stone);
        }

        static void Refund(MatchState s, GameDefs d, Building b, int percent, out int wood, out int gold, out int stone)
        {
            int costWood = b.PaidWood, costGold = b.PaidGold; // what was paid: the next copy costs more than this one did
            if (!Stream.On(s)) FactionSystem.BuildingCost(s, d, b.Owner, b.Def, out costWood, out costGold);
            wood = (int)((long)Math.Max(0, costWood) * percent / 100);
            gold = (int)((long)Math.Max(0, costGold) * percent / 100);
            stone = (int)((long)Math.Max(0, b.PaidStone) * percent / 100);
        }

        /// <summary>Applies the two commands; false for any other.</summary>
        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            switch (c)
            {
                case CancelBuilding cb: Cancel(s, d, c.Player, cb.BuildingId); return true;
                case DemolishBuilding db: Demolish(s, d, c.Player, db.BuildingId); return true;
            }
            return false;
        }

        /// <summary>Orders on a building being torn down are dropped (its workers, levels, research, trades).</summary>
        internal static bool Blocks(MatchState s, Command c)
        {
            if (s.Demolish == null || s.Demolish.Ids.Count == 0) return false;
            int id;
            switch (c)
            {
                case SetWorkers x: id = x.BuildingId; break;
                case AutoWorkers x: id = x.BuildingId; break;
                case BuyLevel x: id = x.BuildingId; break;
                case StartResearch x: id = x.BuildingId; break;
                case UpgradeTower x: id = x.BuildingId; break;
                case FortifyBuilding x: id = x.BuildingId; break;
                case PickBoon x: id = x.BuildingId; break;
                case RepairLaneTower x: id = x.BuildingId; break;
                case Trade x: id = x.MarketId; break;
                default: return false;
            }
            return TearingDown(s, id);
        }

        static void Cancel(MatchState s, GameDefs d, int player, int buildingId)
        {
            if (CheckCancel(s, d, player, buildingId) != DemolishResult.Ok) return;
            var b = Find(s, buildingId);
            CancelRefund(s, d, b, out int wood, out int gold, out int stone);
            var p = s.Players[player];
            p.Wood += wood * 1000;
            p.Gold += gold * 1000;
            p.Stone += stone * 1000;
            if (Stream.On(s)) // the next one is free again
            {
                if (s.HouseRules.FreeBuilding[player] == b.Id) s.HouseRules.FreeBuilding[player] = 0;
                if (s.HouseRules.FreeCamp[player] == b.Id) s.HouseRules.FreeCamp[player] = 0;
            }
            Remove(s, d, b);
        }

        static void Demolish(MatchState s, GameDefs d, int player, int buildingId)
        {
            if (CheckDemolish(s, d, player, buildingId) != DemolishResult.Ok) return;
            var b = Find(s, buildingId);
            DemolishRefund(s, d, b, out int wood, out int gold, out int stone);
            // The workers go home at once and the building no longer fills itself.
            b.Assigned = 0;
            b.Workers = 0;
            b.HandSet = true;
            // A tech job running on it stops, paid back in full.
            var e = TownTech.Entry(s, b.Id);
            if (e != null && e.Job != TechJob.None)
            {
                TechPrice price;
                switch (e.Job)
                {
                    case TechJob.Level: price = TownTech.LevelPrice(d, b.Def, e.JobWhat); break;
                    case TechJob.Research: price = TownTech.ResearchPrice(d, e.JobWhat); break;
                    case TechJob.Upgrade: price = TownTech.UpgradePrice(d, e.JobWhat); break;
                    default: price = new TechPrice(); break;
                }
                var p = s.Players[player];
                p.Wood += price.Wood * 1000;
                p.Gold += price.Gold * 1000;
                p.Stone += price.Stone * 1000;
                e.Job = TechJob.None; e.JobWhat = 0; e.JobTicks = 0; e.JobTotal = 0;
            }
            var st = s.Demolish;
            st.Ids.Add(b.Id);
            st.Ends.Add(s.Tick + TeardownTicks(d));
            st.Wood.Add(wood * 1000);
            st.Gold.Add(gold * 1000);
            st.Stone.Add(stone * 1000);
        }

        /// <summary>Ends the teardowns whose time is up; one whose building fell first is dropped unpaid.</summary>
        public static void Step(MatchState s, GameDefs d)
        {
            var st = s.Demolish;
            if (st == null || st.Ids.Count == 0) return;
            for (int i = 0; i < st.Ids.Count; )
            {
                var b = Find(s, st.Ids[i]);
                if (b != null && b.Hp > 0 && s.Tick + 1 < st.Ends[i])
                {
                    // Still coming down: nobody goes back to work there.
                    b.Assigned = 0; b.Workers = 0;
                    i++;
                    continue;
                }
                if (b != null && b.Hp > 0 && b.Owner >= 0 && b.Owner < s.Players.Length)
                {
                    var p = s.Players[b.Owner];
                    p.Wood += st.Wood[i];
                    p.Gold += st.Gold[i];
                    if (i < st.Stone.Count) p.Stone += st.Stone[i]; // an older save has none
                    Remove(s, d, b);
                }
                st.Ids.RemoveAt(i); st.Ends.RemoveAt(i); st.Wood.RemoveAt(i); st.Gold.RemoveAt(i);
                if (i < st.Stone.Count) st.Stone.RemoveAt(i);
            }
        }

        // Leaves the field as a destroyed building does: its tiles free, and any build order for it is dropped.
        static void Remove(MatchState s, GameDefs d, Building b)
        {
            s.Occupancy.Clear(b, d.buildings[b.Def]);
            for (int k = 0; k < s.Builders.Length; k++)
            {
                var queue = s.Builders[k].Queue;
                for (int q = queue.Count - 1; q >= 0; q--)
                    if (queue[q].BuildingId == b.Id) queue.RemoveAt(q);
            }
            s.Buildings.Remove(b);
            TechJobs.Prune(s);
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.Demolish;
            if (st == null || st.Ids.Count == 0) return; // matches without a teardown keep their checksum
            h.Add(st.Ids.Count);
            for (int i = 0; i < st.Ids.Count; i++) { h.Add(st.Ids[i]); h.Add(st.Ends[i]); h.Add(st.Wood[i]); h.Add(st.Gold[i]); }
            if (Stream.On(s)) foreach (int stone in st.Stone) h.Add(stone);
        }
    }
}
