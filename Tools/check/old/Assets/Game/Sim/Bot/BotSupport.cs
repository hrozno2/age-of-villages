using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Support round: the bot's support buildings and team calls. It builds the buildings of its plan (one focus
    /// group deep, or one of each group), then raises their levels, and makes team calls once it has a Telegraph
    /// Office (from the start in a match with open calls). On Badlands only unless forced; <see cref="BuildsSupport"/> turns it off for the harness.
    /// </summary>
    public sealed partial class BotController
    {
        /// <summary>The support plans: each a list of support building ids, built in order then levelled.</summary>
        public static readonly Dictionary<string, string[]> SupportPlans = new Dictionary<string, string[]>
        {
            { "healer", new[] { SupportSystem.DocsOffice, SupportSystem.Chapel } },
            { "aggressive", new[] { SupportSystem.TrainingYard, SupportSystem.Stagecoach } },
            { "jungle", new[] { SupportSystem.Telegraph, SupportSystem.Bank } },
            { "spread", new[] { SupportSystem.Telegraph, SupportSystem.DocsOffice, SupportSystem.TrainingYard } },
        };

        /// <summary>Whether this bot builds support buildings: true or false forces it; null (default) on Badlands only.</summary>
        public bool? BuildsSupport;
        /// <summary>Whether it makes team calls (when it has a Telegraph Office). Default true.</summary>
        public bool MakesCalls = true;
        /// <summary>Its plan, a key of <see cref="SupportPlans"/>; null picks by its build order.</summary>
        public string SupportPlan;

        static readonly string[] DefaultPlans = { "healer", "spread", "aggressive" };

        /// <summary>The plan this bot follows.</summary>
        public string SupportPlanName
        {
            get { return SupportPlan != null && SupportPlans.ContainsKey(SupportPlan) ? SupportPlan : DefaultPlans[OrderIndex % DefaultPlans.Length]; }
        }

        bool SupportOn(MatchState s)
        {
            if (BuildsSupport.HasValue) return BuildsSupport.Value;
            return s.Map != null && s.Map.Layout == MapLayout.Badlands;
        }

        // The one entry from Think: build, level, call.
        void Support(MatchState s, GameDefs d, List<Command> output)
        {
            if (!SupportOn(s) || d.support == null) return;
            if (SupportSystem.HouseOn(s, d)) { HouseSupport(s, d, output); if (MakesCalls) Call(s, d, output); return; }
            var r = d.support;
            var p = s.Players[player];
            var plan = SupportPlans[SupportPlanName];
            bool placing = false;
            long wantWood = 0; // wood the plan waits for, in milli-units
            foreach (var c in output) if (c is PlaceBuilding || c is BuyLevel || c is BuyHallTier || c is StartResearch) placing = true;

            if (!placing && s.Tick >= r.botStartTick && s.Builders[player].Queue.Count == 0)
                foreach (var id in plan)
                {
                    int def = DefIndex.Building(d, id);
                    if (def < 0 || Owns(s, def)) continue;
                    var bd = d.buildings[def];
                    if (bd.hallTier > TownTech.HallTier(s, player))
                    {
                        // The plan needs the next hall tier: buy it with the support reserve, else wait, in plan order.
                        var tier = TownTech.TierPrice(d, TownTech.HallTier(s, player) + 1);
                        if (TownTech.CheckTier(s, d, player) == TechResult.Ok
                            && p.Wood >= (tier.Wood + r.botReserveWood) * 1000L && p.Gold >= (tier.Gold + r.botReserveGold) * 1000L)
                        {
                            output.Add(new BuyHallTier { Player = player });
                            placing = true;
                        }
                        else wantWood = (tier.Wood + r.botReserveWood) * 1000L;
                        break;
                    }
                    if (p.Wood < (bd.costWood + r.botReserveWood) * 1000L || p.Gold < (bd.costGold + r.botReserveGold) * 1000L)
                    {
                        wantWood = (bd.costWood + r.botReserveWood) * 1000L;
                        break;
                    }
                    if (!MaySite(s, def)) continue;
                    if (FindSite(s, d, def, out var origin))
                    {
                        output.Add(new PlaceBuilding { Player = player, Def = def, Origin = origin });
                        placing = true;
                    }
                    else noSiteVersion[def] = s.Occupancy.Version;
                    break;
                }

            if (wantWood > p.Wood) placing |= WoodForGold(s, d, output, placing);
            if (!placing) placing = HouseForStaff(s, d, output, plan);

            if (!placing && d.tech != null)
                for (int level = 1; level < d.tech.maxLevel && !placing; level++)
                    for (int i = 0; i < s.Buildings.Count; i++)
                    {
                        var b = s.Buildings[i];
                        if (b.Owner != player || !b.Complete || System.Array.IndexOf(plan, d.buildings[b.Def].id) < 0) continue;
                        if (TownTech.Level(s, b) != level || TownTech.CheckLevel(s, d, player, b.Id) != TechResult.Ok) continue;
                        var price = TownTech.LevelPrice(d, b.Def, level + 1);
                        if (p.Wood < (price.Wood + r.botReserveWood) * 1000L || p.Gold < (price.Gold + r.botReserveGold) * 1000L) continue;
                        output.Add(new BuyLevel { Player = player, BuildingId = b.Id });
                        placing = true;
                        break;
                    }

            if (MakesCalls) Call(s, d, output);
        }

        // Meeting House round: build the house, pick boons that fit the drawn comp, raise its levels (buying the hall
        // tier a level needs from botHouseTierTick), keep it staffed.
        void HouseSupport(MatchState s, GameDefs d, List<Command> output)
        {
            var r = d.support;
            var p = s.Players[player];
            int def = SupportSystem.HouseDef(d);
            bool placing = false;
            foreach (var c in output) if (c is PlaceBuilding || c is BuyLevel || c is BuyHallTier || c is StartResearch) placing = true;
            var house = SupportSystem.House(s, d, player);
            bool queued = false;
            foreach (var o in s.Builders[player].Queue) if (o.Def == def) queued = true;
            if (house == null && !queued)
            {
                if (placing || s.Tick < r.botStartTick || s.Builders[player].Queue.Count > 0) return;
                var bd = d.buildings[def];
                if (p.Wood < (bd.costWood + r.botReserveWood) * 1000L || p.Gold < (bd.costGold + r.botReserveGold) * 1000L)
                {
                    if (p.Wood < (bd.costWood + r.botReserveWood) * 1000L) WoodForGold(s, d, output, false);
                    return;
                }
                if (!MaySite(s, def)) return;
                if (FindSite(s, d, def, out var origin)) output.Add(new PlaceBuilding { Player = player, Def = def, Origin = origin });
                else noSiteVersion[def] = s.Occupancy.Version;
                return;
            }
            if (house == null || !house.Complete) return;
            if (SupportSystem.Unspent(s, d, player) > 0)
            {
                int boon = BestBoon(s, d);
                if (boon >= 0) output.Add(new PickBoon { Player = player, BuildingId = house.Id, Boon = (Boon)boon });
            }
            if (!placing) placing = HouseForStaff(s, d, output, new[] { d.buildings[def].id });
            if (placing || d.tech == null) return;
            var check = TownTech.CheckLevel(s, d, player, house.Id);
            int level = TownTech.Level(s, house);
            if (check == TechResult.Ok)
            {
                var price = TownTech.LevelPrice(d, house.Def, level + 1);
                if (p.Wood >= (price.Wood + r.botReserveWood) * 1000L && p.Gold >= (price.Gold + r.botReserveGold) * 1000L)
                    output.Add(new BuyLevel { Player = player, BuildingId = house.Id });
                else if (p.Wood < (price.Wood + r.botReserveWood) * 1000L) WoodForGold(s, d, output, false);
            }
            else if (check == TechResult.NeedsTier && r.botHouseTierTick > 0 && s.Tick >= r.botHouseTierTick && TownTech.CheckTier(s, d, player) == TechResult.Ok)
            {
                var tier = TownTech.TierPrice(d, TownTech.HallTier(s, player) + 1);
                if (p.Wood >= (tier.Wood + r.botReserveWood) * 1000L && p.Gold >= (tier.Gold + r.botReserveGold) * 1000L)
                    output.Add(new BuyHallTier { Player = player });
            }
        }

        /// <summary>
        /// The boon this bot picks next: the free boon whose focus its drawn comp fits best (TeamComps.Fit on the old
        /// building's focus tag), ties by its support plan's order, then by the boons' order. -1 when all are taken.
        /// </summary>
        public int BestBoon(MatchState s, GameDefs d)
        {
            var comp = TeamComps.CompOf(s, d, player);
            var plan = SupportPlans[SupportPlanName];
            var picks = SupportSystem.Picks(s, player);
            int best = -1, bestFit = int.MinValue, bestRank = int.MaxValue;
            for (int k = 0; k < SupportSystem.Ids.Length; k++)
            {
                if (picks.Contains(k)) continue;
                int def = DefIndex.Building(d, SupportSystem.Ids[k]);
                int f = def >= 0 ? TeamComps.TagFocus(d, def) : -1;
                int fit = comp != null && f >= 0 ? TeamComps.Fit(comp, d.comps.focuses[f].id) : 100;
                fit += BoonLikeScore(s, d, SupportSystem.Ids[k]); // loop-town: boons the heroes like
                int rank = System.Array.IndexOf(plan, SupportSystem.Ids[k]);
                if (rank < 0) rank = plan.Length + k;
                if (fit > bestFit || (fit == bestFit && rank < bestRank)) { best = k; bestFit = fit; bestRank = rank; }
            }
            return best;
        }

        // The plan waits for wood while gold piles up: buy wood at an own marketplace, or place one first. True when
        // it placed a building.
        bool WoodForGold(MatchState s, GameDefs d, List<Command> output, bool placing)
        {
            var p = s.Players[player];
            var r = d.support;
            bool hasMarket = false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || d.buildings[b.Def].id != MarketSystem.MarketId) continue;
                hasMarket = true;
                if (MarketSystem.Live(s, d)) return false; // market round: MarketSystem.BotThink buys instead
                if (p.Gold < (long)System.Math.Max(r.botTradeAboveGold, d.rules.marketBuyGold) * 1000L) return false;
                if (MarketSystem.Check(s, d, player, b.Id, Resource.Gold, Resource.Wood) != TradeResult.Ok) continue;
                output.Add(new Trade { Player = player, MarketId = b.Id, Give = Resource.Gold, Get = Resource.Wood });
                return false;
            }
            int market = DefIndex.Building(d, MarketSystem.MarketId);
            if (hasMarket || placing || market < 0 || s.Builders[player].Queue.Count > 0 || !MaySite(s, market)) return false;
            if (p.Wood < d.buildings[market].costWood * 1000L || p.Gold < d.buildings[market].costGold * 1000L) return false;
            if (FindSite(s, d, market, out var origin)) { output.Add(new PlaceBuilding { Player = player, Def = market, Origin = origin }); return true; }
            noSiteVersion[market] = s.Occupancy.Version;
            return false;
        }

        // A support building of the plan short of workers at the population cap: one more house, even when food is
        // short (the bot's own house rule waits for food), so the plan's buildings are staffed. True when it placed one.
        bool HouseForStaff(MatchState s, GameDefs d, List<Command> output, string[] plan)
        {
            var p = s.Players[player];
            int house = DefIndex.Building(d, BotBuildOrders.House);
            if (house < 0 || p.Population < p.PopulationCap || s.Builders[player].Queue.Count > 0 || !MaySite(s, house)) return false;
            if (p.Wood < (d.buildings[house].costWood + d.support.botReserveWood) * 1000L) return false;
            bool short_ = false;
            for (int i = 0; i < s.Buildings.Count && !short_; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && b.Complete && System.Array.IndexOf(plan, d.buildings[b.Def].id) >= 0 && b.Workers < d.buildings[b.Def].workers)
                    short_ = true;
            }
            if (!short_) return false;
            if (FindSite(s, d, house, out var origin)) { output.Add(new PlaceBuilding { Player = player, Def = house, Origin = origin }); return true; }
            noSiteVersion[house] = s.Occupancy.Version;
            return false;
        }

        bool Owns(MatchState s, int def)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Owner == player && s.Buildings[i].Def == def && s.Buildings[i].Hp > 0) return true;
            return false;
        }

        // Back off when many heroes are hurt; the Thunderbird when enough would answer; Group up on the lane in most need.
        void Call(MatchState s, GameDefs d, List<Command> output)
        {
            var r = d.support;
            if (!TeamCalls.Allowed(s, d, player)) return;
            if (TeamCalls.Running(s, player, out _)) return;
            int hurt = 0, fit = 0, first = Teams.First(s, player);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var hu = HeroSystem.HeroUnit(s, s.Heroes[first + slot]);
                if (hu == null) continue;
                long pct = (long)hu.Hp * 100 / System.Math.Max(1, hu.MaxHp);
                if (pct < r.botBackOffHpPercent) hurt++;
                if (pct >= 60) fit++;
            }
            if (hurt >= r.botBackOffHeroes && TeamCalls.Check(s, d, player, TeamCallKind.BackOff, 0) == CallResult.Ok)
            {
                output.Add(new TeamCall { Player = player, Call = TeamCallKind.BackOff });
                return;
            }
            if (fit >= r.botBossHeroes && TeamCalls.Check(s, d, player, TeamCallKind.Thunderbird, 0) == CallResult.Ok)
            {
                output.Add(new TeamCall { Player = player, Call = TeamCallKind.Thunderbird });
                return;
            }
            int best = -1, bestNeed = r.botGroupNeed - 1;
            for (int lane = 0; lane < s.Map.Lanes.Length; lane++)
            {
                int need = TeamSystem.LaneNeed(s, player, lane);
                if (need > bestNeed) { best = lane; bestNeed = need; }
            }
            if (best >= 0 && TeamCalls.Check(s, d, player, TeamCallKind.GroupUp, best) == CallResult.Ok)
                output.Add(new TeamCall { Player = player, Call = TeamCallKind.GroupUp, Lane = best });
        }
    }
}
