using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The core game's bot turns one Watchtower after another into a Gatling or a Sharpshooter Tower, whichever the town has fewer of, with gold the next Town Hall level does not need.</summary>
    static class BotTowers
    {
        internal static void Think(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (s.Tech.Buildings.Exists(t => t.Job == TechJob.Upgrade && TownTech.Find(s, t.BuildingId)?.Owner == player)) return;
            var kinds = new List<int>();
            TownTech.UpgradesOf(d, DefIndex.Building(d, "watchtower"), kinds);
            int Has(int def) { return s.Buildings.FindAll(b => b.Owner == player && b.Def == def).Count; }
            int into = -1, zz = d.houseRules.stream.zz, turned = 0;
            foreach (int k in kinds) turned += Has(k);
            if ((zz & 2) != 0 || ((zz & 32) != 0 && turned >= 4)) return;
            foreach (int k in kinds) if (into < 0 || Has(k) < Has(into)) into = k;
            var tower = s.Buildings.Find(b => TownTech.CheckUpgrade(s, d, player, b.Id, into) == TechResult.Ok);
            TechPrice price = TownTech.UpgradePrice(d, into), save = BotGathering.Saving(s, d, player);
            var p = s.Players[player];
            if (tower == null || p.Wood < (price.Wood + save.Wood) * 1000L || p.Gold < (price.Gold + save.Gold) * 1000L) return;
            output.Add(new UpgradeTower { Player = player, BuildingId = tower.Id, Into = into });
        }
    }
}
