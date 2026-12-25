using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The core game's orders for many buildings at once (see <see cref="Stream"/>): one trail for every soldier building.
    /// Nothing here changes the match: each returns the existing commands to send, so a replay holds them as they were sent.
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

        /// <summary>A trail change for each of these buildings not on it yet, or for all while the player has never chosen one (lane: a trail, or the number of trails for "split").</summary>
        public static List<Command> SetLane(MatchState s, int player, List<int> ids, int lane)
        {
            var list = new List<Command>();
            foreach (int id in ids)
            {
                int now = Stream.LaneOf(s, id);
                if (now < 0 || (now == lane && s.HouseRules.TrailChosen[player])) continue;
                list.Add(new SetBuildingLane { Player = player, BuildingId = id, Lane = lane });
            }
            return list;
        }
    }
}
