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
                ready.Add(new KeyValuePair<long, int>((long)(p.Wood + p.Gold + p.Stone) * 100000 + ready.Count, id));
            }
            ready.Sort((a, b) => a.Key.CompareTo(b.Key));
            var list = new List<Command>();
            var pl = s.Players[player];
            long wood = pl.Wood, gold = pl.Gold, stone = pl.Stone;
            foreach (var kv in ready)
            {
                var p = LevelPrice(s, d, player, kv.Value);
                if (wood < p.Wood * 1000L || gold < p.Gold * 1000L || stone < p.Stone * 1000L) continue;
                wood -= p.Wood * 1000L; gold -= p.Gold * 1000L; stone -= p.Stone * 1000L;
                list.Add(new BuyLevel { Player = player, BuildingId = kv.Value });
            }
            return list;
        }

        /// <summary>
        /// Repairs for as many of these buildings as the stock pays for, the worst hurt first, and for the Town Wall when
        /// asked. `price` is what those sent cost together; `hurt` says whether anything among them is damaged at all.
        /// </summary>
        public static List<Command> Repair(MatchState s, GameDefs d, int player, List<int> ids, bool wall, out TechPrice price, out bool hurt)
        {
            var list = new List<Command>();
            price = new TechPrice();
            hurt = false;
            var pl = s.Players[player];
            if (wall)
            {
                var r = FortSystem.CheckRepair(s, d, player);
                hurt = r == FortResult.Ok || r == FortResult.CannotAfford;
                if (r == FortResult.Ok) { price = FortSystem.RepairPrice(s, d, player); list.Add(new RepairTownWall { Player = player }); }
            }
            var ready = new List<KeyValuePair<long, Building>>();
            foreach (int id in ids)
            {
                var r = EconSystem.CheckRepair(s, d, player, id);
                hurt |= r == EconResult.Ok || r == EconResult.CannotAfford || r == EconResult.Cooldown;
                var b = TownTech.Find(s, id);
                if (r == EconResult.Ok) ready.Add(new KeyValuePair<long, Building>(b.Hp * 1000L / TownTech.MaxHp(s, d, b) * 100000 + ready.Count, b));
            }
            ready.Sort((a, b) => a.Key.CompareTo(b.Key));
            foreach (var kv in ready)
            {
                var p = EconSystem.RepairPrice(s, d, player, kv.Value);
                if (pl.Wood < (price.Wood + p.Wood) * 1000L || pl.Stone < (price.Stone + p.Stone) * 1000L || pl.Gold < (price.Gold + p.Gold) * 1000L) continue;
                price.Wood += p.Wood; price.Stone += p.Stone; price.Gold += p.Gold;
                list.Add(new RepairLaneTower { Player = player, BuildingId = kv.Value.Id });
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
    }
}
