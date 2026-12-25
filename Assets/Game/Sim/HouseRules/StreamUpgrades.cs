using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>What a level of the Towers or the Town Wall brings beside the level itself (see <see cref="TownLines"/>).</summary>
    [Serializable]
    public class StreamUpgrade
    {
        public string id, name;
        /// <summary>towerDamage, towerRange, towerHp, wallHp or repair (see StreamPlaces.TownPercent), and by how many percent.</summary>
        public string stat;
        public int percent;
        /// <summary>The line of the town board, and the level of it that brings this.</summary>
        public string line;
        public int level;
    }

    /// <summary>Older saves only: an upgrade that was being researched.</summary>
    public sealed class UpgradeJob
    {
        public int Player, Ticks;
        [SaveDef(DefList.Upgrade)] public int Upgrade;
    }

    /// <summary>Older saves and replays only: the board once sold the upgrades one by one. It does nothing now.</summary>
    public sealed class BuyUpgrade : Command
    {
        public int Upgrade;
    }

    /// <summary>The upgrades the core game's Towers and Town Wall lines bring.</summary>
    public static class StreamUpgrades
    {
        /// <summary>Whether the player's town has it: its line has come that far, or an older save had bought it.</summary>
        public static bool Done(MatchState s, GameDefs d, int player, int upgrade)
        {
            var u = d.houseRules.stream.upgrades[upgrade];
            if (s.HouseRules.Upgraded.Contains(player * 1000 + upgrade)) return true;
            if (u.line == TownLines.Wall) return FortSystem.WallLevel(s, player) >= u.level;
            return 1 + s.Tech.Players[player].Raised[TownLines.Index(d, u.line)] >= u.level;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            h.Add(s.HouseRules.Upgraded.Count);
            foreach (int u in s.HouseRules.Upgraded) h.Add(u);
        }
    }
}
