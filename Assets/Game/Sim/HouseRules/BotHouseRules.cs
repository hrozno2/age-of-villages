using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // House rules: how the bot plays them. Sacks need nothing of it (its haulers go by themselves).
    public sealed partial class BotController
    {
        // The Bounty Board: a free upgrade step goes on the hall's next tier when it can, else on the dearest research,
        // level or tower upgrade the town can start now. True when it bought one.
        bool SpendFreeStep(MatchState s, GameDefs d, List<Command> output)
        {
            if (s.Tech == null || d.tech == null || BountyBoard.FreeSteps(s, player) <= 0) return false;
            if (TownTech.CheckTier(s, d, player) == TechResult.Ok) { output.Add(new BuyHallTier { Player = player }); return true; }
            Command best = null;
            int bestPrice = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete || b.Hp <= 0) continue;
                if (TownTech.CheckLevel(s, d, player, b.Id) == TechResult.Ok)
                {
                    int price = Sum(TownTech.LevelPrice(d, b.Def, TownTech.Level(s, b) + 1));
                    if (price > bestPrice) { bestPrice = price; best = new BuyLevel { Player = player, BuildingId = b.Id }; }
                }
                for (int r = 0; d.tech.research != null && r < d.tech.research.Count; r++)
                {
                    if (TownTech.CheckResearch(s, d, player, b.Id, r) != TechResult.Ok) continue;
                    int price = Sum(TownTech.ResearchPrice(d, r));
                    if (price > bestPrice) { bestPrice = price; best = new StartResearch { Player = player, BuildingId = b.Id, Research = r }; }
                }
            }
            if (best == null) return false;
            output.Add(best);
            return true;
        }

        static int Sum(TechPrice p) { return p.Wood + p.Gold + p.Stone; }

        // The Eclipse: with its builder idle and the opening behind it, the bot adds a few towers for their light and
        // their full reach. True when it placed one.
        bool EclipseBuild(MatchState s, GameDefs d, List<Command> output)
        {
            if (!HouseRules.On(s, HouseRule.Eclipse)) return false;
            var r = d.houseRules.eclipse;
            if (r.botLamps <= 0 || s.Tick < r.botLampFromTick || s.Builders[player].Queue.Count > 0) return false;
            int def = DefIndex.Building(d, r.botLamp);
            if (def < 0 || !MaySite(s, def) || Owned(s, def) >= r.botLamps) return false;
            var p = s.Players[player];
            FactionSystem.BuildingCost(s, d, player, def, out int wood, out int gold, out int stone);
            if (p.Wood < (wood + r.botReserveWood) * 1000L || p.Gold < (gold + r.botReserveGold) * 1000L || p.Stone < stone * 1000L) return false;
            if (!FindSite(s, d, def, out TilePos at)) { noSiteVersion[def] = s.Occupancy.Version; return false; }
            output.Add(new PlaceBuilding { Player = player, Def = def, Origin = at });
            return true;
        }
    }
}
