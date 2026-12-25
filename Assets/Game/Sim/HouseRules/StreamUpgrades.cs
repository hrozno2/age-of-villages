using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>An upgrade a town buys on its board: for its towers and wall, a whole school of soldiers, or one kind.</summary>
    [Serializable]
    public class StreamUpgrade
    {
        public string id, name, school, unit, text;
        /// <summary>towerDamage, towerRange, towerHp, wallHp or repair (see StreamPlaces.TownPercent), damage or hp for soldiers, and by how many percent.</summary>
        public string stat;
        public int percent, costWood, costGold, costStone, ticks;
        /// <summary>The Town Hall level it needs, and the upgrade that comes before it (empty for none).</summary>
        public int needsLevel;
        public string after;
    }

    /// <summary>An upgrade being researched.</summary>
    public sealed class UpgradeJob
    {
        public int Player, Ticks;
        [SaveDef(DefList.Upgrade)] public int Upgrade;
    }

    /// <summary>Buys an upgrade for the player's town.</summary>
    public sealed class BuyUpgrade : Command
    {
        public int Upgrade;
    }

    public enum UpgradeResult : byte { Ok, Unknown, Done, Busy, NeedsLevel, NeedsEarlier, CannotAfford }

    /// <summary>The core game's upgrades: a town buys them on its board, one at a time, with no building for it.</summary>
    public static class StreamUpgrades
    {
        static List<StreamUpgrade> List(GameDefs d) { return d.houseRules.stream.upgrades; }

        public static bool Done(MatchState s, int player, int upgrade) { return s.HouseRules.Upgraded.Contains(player * 1000 + upgrade); }

        /// <summary>The upgrade the player's town works on now, or null.</summary>
        public static UpgradeJob Job(MatchState s, int player) { return s.HouseRules.Researching.Find(j => j.Player == player); }

        public static UpgradeResult Check(MatchState s, GameDefs d, int player, int upgrade)
        {
            if (!Stream.On(s) || upgrade < 0 || upgrade >= List(d).Count || player < 0 || player >= s.Players.Length) return UpgradeResult.Unknown;
            var u = List(d)[upgrade];
            var job = Job(s, player);
            if (Done(s, player, upgrade) || (job != null && job.Upgrade == upgrade)) return UpgradeResult.Done;
            if (job != null) return UpgradeResult.Busy;
            if (TownTech.HallTier(s, player) < u.needsLevel) return UpgradeResult.NeedsLevel;
            if (!string.IsNullOrEmpty(u.after))
            {
                int before = List(d).FindIndex(x => x.id == u.after);
                if (before >= 0 && !Done(s, player, before)) return UpgradeResult.NeedsEarlier;
            }
            var p = s.Players[player];
            return p.Wood < u.costWood * 1000L || p.Gold < u.costGold * 1000L || p.Stone < u.costStone * 1000L ? UpgradeResult.CannotAfford : UpgradeResult.Ok;
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (!(c is BuyUpgrade buy)) return false;
            if (Check(s, d, buy.Player, buy.Upgrade) != UpgradeResult.Ok) return true;
            var u = List(d)[buy.Upgrade];
            var p = s.Players[buy.Player];
            p.Wood -= u.costWood * 1000; p.Gold -= u.costGold * 1000; p.Stone -= u.costStone * 1000;
            s.HouseRules.Researching.Add(new UpgradeJob { Player = buy.Player, Upgrade = buy.Upgrade, Ticks = u.ticks });
            return true;
        }

        internal static void Step(MatchState s)
        {
            var jobs = s.HouseRules.Researching;
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                var j = jobs[i];
                if (--j.Ticks > 0) continue;
                s.HouseRules.Upgraded.Add(j.Player * 1000 + j.Upgrade);
                jobs.RemoveAt(i);
            }
        }

        /// <summary>Percent the player's finished upgrades add to this stat of this kind.</summary>
        public static int Percent(MatchState s, GameDefs d, int player, StreamKind kind, string stat)
        {
            if (kind == null) return 0;
            int sum = 0;
            for (int i = 0; i < List(d).Count; i++)
            {
                var u = List(d)[i];
                if (u.stat != stat || !Done(s, player, i)) continue;
                if (u.unit == kind.unit || (!string.IsNullOrEmpty(u.school) && u.school == kind.school)) sum += u.percent;
            }
            return sum;
        }

        /// <summary>The bot: the first upgrade it can pay with something to spare.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, List<Command> output)
        {
            var p = s.Players[player];
            if (p.Gold < 150000 || p.Wood < 120000) return;
            for (int i = 0; i < List(d).Count; i++)
            {
                if (Check(s, d, player, i) != UpgradeResult.Ok) continue;
                output.Add(new BuyUpgrade { Player = player, Upgrade = i });
                return;
            }
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.HouseRules;
            h.Add(st.Upgraded.Count);
            foreach (int u in st.Upgraded) h.Add(u);
            foreach (var j in st.Researching) { h.Add(j.Player); h.Add(j.Upgrade); h.Add(j.Ticks); }
        }
    }
}
