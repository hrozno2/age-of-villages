using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The core game's orders for many buildings at once (see <see cref="Stream"/>): one trail for every soldier building,
    /// the next level for a whole group as far as the stock goes, an upgrade bought wherever it can be. Nothing here
    /// changes the match: each returns the existing commands to send, so a replay holds them as they were sent.
    /// </summary>
    public static class StreamOrders
    {
        /// <summary>The player's soldier buildings (those with a trail), in the order they were placed.</summary>
        public static List<int> SoldierBuildings(MatchState s, int player)
        {
            var ids = new List<int>();
            if (!Stream.On(s)) return ids;
            foreach (var p in s.HouseRules.Posts)
            {
                var b = TownTech.Find(s, p.Building);
                if (b != null && b.Owner == player && b.Hp > 0) ids.Add(b.Id);
            }
            return ids;
        }

        /// <summary>The trail every one of these buildings is set to, or -1 when they differ or none has one.</summary>
        public static int SharedLane(MatchState s, List<int> ids)
        {
            int lane = -1;
            foreach (int id in ids)
            {
                int l = Stream.LaneOf(s, id);
                if (l < 0) continue;
                if (lane >= 0 && l != lane) return -1;
                lane = l;
            }
            return lane;
        }

        /// <summary>A trail change for each of these buildings not on it yet (lane: a trail, or the number of trails for "split").</summary>
        public static List<Command> SetLane(MatchState s, int player, List<int> ids, int lane)
        {
            var list = new List<Command>();
            foreach (int id in ids)
            {
                int now = Stream.LaneOf(s, id);
                if (now < 0 || now == lane) continue;
                list.Add(new SetBuildingLane { Player = player, BuildingId = id, Lane = lane });
            }
            return list;
        }

        /// <summary>The whole town down one trail (or split over all): every soldier building set to it, and out again whoever was called home.</summary>
        public static List<Command> AllTo(MatchState s, int player, int lane)
        {
            var list = SetLane(s, player, SoldierBuildings(s, player), lane);
            if (Stream.IsHome(s, player)) list.Add(new ComeHome { Player = player, On = false });
            return list;
        }

        /// <summary>
        /// The next level for as many of these buildings as the wood and gold pay for, cheapest first (ties: the one
        /// placed first). Those that cannot take a level now for another reason (top level, hall tier, busy) are left out.
        /// </summary>
        public static List<Command> LevelUp(MatchState s, GameDefs d, int player, List<int> ids)
        {
            var ready = new List<KeyValuePair<long, int>>();
            foreach (int id in ids)
            {
                var r = TownTech.CheckLevel(s, d, player, id);
                if (r != TechResult.Ok && r != TechResult.CannotAfford) continue;
                var p = LevelPrice(s, d, player, id);
                ready.Add(new KeyValuePair<long, int>((long)(p.Wood + p.Gold) * 100000 + ready.Count, id));
            }
            ready.Sort((a, b) => a.Key.CompareTo(b.Key));
            var list = new List<Command>();
            var pl = s.Players[player];
            long wood = pl.Wood, gold = pl.Gold;
            foreach (var kv in ready)
            {
                var p = LevelPrice(s, d, player, kv.Value);
                if (wood < p.Wood * 1000L || gold < p.Gold * 1000L) continue;
                wood -= p.Wood * 1000L; gold -= p.Gold * 1000L;
                list.Add(new BuyLevel { Player = player, BuildingId = kv.Value });
            }
            return list;
        }

        /// <summary>What the next level of this building costs the player now.</summary>
        public static TechPrice LevelPrice(MatchState s, GameDefs d, int player, int buildingId)
        {
            var b = TownTech.Find(s, buildingId);
            if (b == null) return new TechPrice();
            return BountyBoard.Price(s, player, TownTech.LevelPrice(d, b.Def, TownTech.Level(s, b) + 1));
        }

        /// <summary>
        /// Where the player could research this upgrade: the building of its kind that takes it now, else the one that
        /// comes nearest (its answer in <paramref name="result"/>). 0 when the player has no building of that kind.
        /// </summary>
        public static int UpgradeAt(MatchState s, GameDefs d, int player, int upgrade, out UpgradeResult result)
        {
            result = UpgradeResult.Unknown;
            int best = 0;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != player || b.Hp <= 0) continue;
                var r = StreamUpgrades.Check(s, d, player, b.Id, upgrade);
                if (r == UpgradeResult.Unknown) continue;
                if (best == 0 || Rank(r) < Rank(result)) { best = b.Id; result = r; }
                if (r == UpgradeResult.Ok) break;
            }
            return best;
        }

        // Which answer is nearest to "can be bought now".
        static int Rank(UpgradeResult r)
        {
            switch (r)
            {
                case UpgradeResult.Ok: return 0;
                case UpgradeResult.CannotAfford: return 1;
                case UpgradeResult.Busy: return 2;
                case UpgradeResult.NeedsLevel: return 3;
                case UpgradeResult.NeedsEarlier: return 4;
                case UpgradeResult.Unfinished: return 5;
                case UpgradeResult.Done: return 6;
                default: return 7;
            }
        }

        /// <summary>The command that buys this upgrade at a building that takes it now, or null.</summary>
        public static Command BuyUpgrade(MatchState s, GameDefs d, int player, int upgrade)
        {
            int at = UpgradeAt(s, d, player, upgrade, out var r);
            return r == UpgradeResult.Ok ? new BuyUpgrade { Player = player, BuildingId = at, Upgrade = upgrade } : null;
        }
    }
}
