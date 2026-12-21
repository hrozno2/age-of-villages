using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // Pace: how the bot opens, and how it uses food for gold, masterworks, the siege train and the landmark.
    public sealed partial class BotController
    {
        const string MarketId = "market";
        const int OpeningEndsTick = 2400, FoodLow = 40, SpareGold = 100;

        /// <summary>For the harness: the opening this bot plays (index into pace.openings.list) instead of drawing one; -1 draws.</summary>
        public int Opening = -1;

        int openingStep;
        bool openingDone;

        uint PaceRoll(uint salt)
        {
            uint x = unchecked((uint)pickRoll * 2654435761u ^ salt * 0x85EBCA6Bu);
            x ^= x >> 16; x = unchecked(x * 0x7FEB352Du); x ^= x >> 15;
            return x;
        }

        // The build order waits for each act, so what later acts open goes to the back of it, in the same order otherwise.
        void PaceOrder(MatchState s, GameDefs d)
        {
            if (!PaceSystem.On(s)) return;
            var sorted = new List<string>();
            for (int tier = 1; tier <= TownTech.MaxTier(d); tier++)
            {
                if (tier == 2 && DefIndex.Building(d, MarketId) >= 0) sorted.Add(MarketId); // gold buys the wood the second act needs
                foreach (var id in order)
                {
                    int def = DefIndex.Building(d, id);
                    if (def >= 0 && Math.Max(1, d.buildings[def].hallTier) == tier && !(tier == 2 && id == MarketId)) sorted.Add(id);
                }
            }
            order = sorted.ToArray();
            if (Opening >= 0) return;
            var list = d.pace.openings.list;
            int total = 0;
            foreach (var o in list) total += Math.Max(0, o.botWeight);
            if (total <= 0) { openingDone = true; return; }
            int roll = (int)(PaceRoll(11) % (uint)total);
            for (int k = 0; k < list.Count; k++)
            {
                roll -= Math.Max(0, list[k].botWeight);
                if (roll < 0) { Opening = k; return; }
            }
        }

        // The opening's first buildings in order, then, in the last act, the landmark. True while the rest has to wait.
        bool OpeningBuild(MatchState s, GameDefs d, List<Command> output)
        {
            if (!PaceSystem.On(s)) return false;
            if (openingDone)
            {
                int tier = TownTech.HallTier(s, player);
                LeanMine(s, d, tier, output);
                if (tier > 1) return LandmarkBuild(s, d, output);
                if (s.Tick < d.pace.botSaveTierTicks[1]) return s.Builders[player].Queue.Count == 0 && CrowdedHouse(s, d, output);
                if (s.Builders[player].Queue.Count == 0 && CrowdedHouse(s, d, output)) return true;
                // Late in the first act the hall comes first: food, houses and camps go on, what heroes ask for waits.
                if (!Gather(s, d, output)) Build(s, d, output);
                return true;
            }
            var first = Opening >= 0 && Opening < d.pace.openings.list.Count ? d.pace.openings.list[Opening].botFirst : null;
            if (first == null || openingStep >= first.Count || s.Tick >= OpeningEndsTick) { openingDone = true; return false; }
            if (s.Builders[player].Queue.Count > 0) return true;
            int def = DefIndex.Building(d, first[openingStep]);
            if (def < 0 || HasBuilding(s, def)) { openingStep++; return true; }
            FactionSystem.BuildingCost(s, d, player, def, out int wood, out int gold);
            var p = s.Players[player];
            if (p.Wood < wood * 1000L || p.Gold < gold * 1000L) return true;
            var kind = Gathering.CampResource(d, def);
            if (kind != Resource.None && Gathering.Active(s, d)) BotGathering.Claim(s, d, player, def, kind, output);
            else if (FindSite(s, d, def, out TilePos at)) output.Add(new PlaceBuilding { Player = player, Def = def, Origin = at });
            openingStep++;
            return true;
        }

        // In the first act's last stretch a town that has far more gold or food than the hall needs, but not the hall's
        // wood or gold, takes all but one of its people off the buildings making the surplus, so they work where the hall
        // is short; once the hall is bought (or the surplus is spent) they staff themselves again. Each starts at twice
        // what it stops at, so it does not switch back and forth each think.
        const int LeanFoodFrom = 400, LeanFoodTo = 200;
        bool leanGold, leanFood;
        void LeanMine(MatchState s, GameDefs d, int tier, List<Command> output)
        {
            var p = s.Players[player];
            bool gold = false, food = false;
            if (tier == 1 && s.Tick >= d.pace.botSaveTierTicks[1] && TownTech.MaxTier(d) >= 2)
            {
                var price = TownTech.TierPrice(d, 2);
                bool woodShort = p.Wood < price.Wood * 1000L, goldShort = p.Gold < price.Gold * 1000L;
                long g = leanGold ? price.Gold + SpareGold : 2L * price.Gold + SpareGold;
                gold = woodShort && p.Gold >= g * 1000L;
                food = (woodShort || goldShort) && p.Food >= (leanFood ? LeanFoodTo : LeanFoodFrom) * 1000L;
            }
            if (gold || leanGold) Lean(s, d, "Gold", Resource.Gold, gold, output);
            if (food || leanFood) Lean(s, d, "Food", Resource.Food, food, output);
            leanGold = gold; leanFood = food;
        }

        void Lean(MatchState s, GameDefs d, string produces, Resource kind, bool want, List<Command> output)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete) continue;
                var def = d.buildings[b.Def];
                if (def.workers <= 1 || (def.produces != produces && Gathering.CampResource(d, b.Def) != kind)) continue;
                if (want && b.Assigned > 1) output.Add(new SetWorkers { Player = player, BuildingId = b.Id, Count = 1 });
                else if (!want && b.HandSet) output.Add(new AutoWorkers { Player = player, BuildingId = b.Id });
            }
        }

        // A house when nobody more fits: a camp without people brings nothing.
        bool CrowdedHouse(MatchState s, GameDefs d, List<Command> output)
        {
            var p = s.Players[player];
            int house = DefIndex.Building(d, BotBuildOrders.House);
            if (p.Population < p.PopulationCap || house < 0 || !MaySite(s, house)) return false;
            FactionSystem.BuildingCost(s, d, player, house, out int wood, out int gold);
            if (p.Wood < wood * 1000L || p.Gold < gold * 1000L || !FindSite(s, d, house, out TilePos at)) return false;
            output.Add(new PlaceBuilding { Player = player, Def = house, Origin = at });
            return true;
        }

        // Orders the town's act has not opened yet are not sent.
        void DropHeld(MatchState s, GameDefs d, List<Command> output, int from)
        {
            if (!PaceSystem.On(s)) return;
            for (int i = output.Count - 1; i >= from; i--) if (PaceSystem.Held(s, d, output[i])) output.RemoveAt(i);
        }

        bool LandmarkBuild(MatchState s, GameDefs d, List<Command> output)
        {
            var side = PaceSystem.Side(s, player);
            if (side.Landmark >= 0 || side.Rising >= 0 || s.Builders[player].Queue.Count > 0 || TownTech.HallTier(s, player) < TownTech.MaxTier(d)) return false;
            var list = d.pace.landmarks.list;
            int pick = (int)(PaceRoll(23) % (uint)list.Count);
            for (int k = 0; k < list.Count; k++) if (focus != null && list[k].focus == focus.id) pick = k;
            int def = DefIndex.Building(d, list[pick].building.id);
            FactionSystem.BuildingCost(s, d, player, def, out int wood, out int gold);
            var p = s.Players[player];
            if (def < 0 || !MaySite(s, def) || p.Wood < wood * 1000L || p.Gold < gold * 1000L) return false;
            if (!FindSite(s, d, def, out TilePos at)) { noSiteVersion[def] = s.Occupancy.Version; return false; }
            output.Add(new PlaceBuilding { Player = player, Def = def, Origin = at });
            return true;
        }

        void PaceThink(MatchState s, GameDefs d, List<Command> output)
        {
            if (!PaceSystem.On(s)) return;
            var p = s.Players[player];
            if (p.Food < FoodLow * 1000 && p.Gold >= (d.pace.openings.foodGold + SpareGold) * 1000 && Openings.CanBuyFood(s, d, player)) output.Add(new BuyFood { Player = player });
            // The hall's first upgrade as soon as it can be paid, with no reserve: everything waits for it.
            if (openingDone && TownTech.HallTier(s, player) == 1 && TownTech.CheckTier(s, d, player) == TechResult.Ok) output.Add(new BuyHallTier { Player = player });
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, player, slot);
                var e = PaceSystem.Hero(s, h);
                if (e == null || e.Work >= 0 || e.AskedAt < 0) continue;
                int n = d.pace.masterworks.list.Count, from = (int)(PaceRoll((uint)(31 + slot)) % (uint)n);
                for (int k = 0; k < n; k++)
                {
                    int w = (from + k) % n;
                    if (Masterworks.Check(s, d, h, w) != WorkResult.Ok) continue;
                    output.Add(new MakeMasterwork { Player = player, Hero = slot, Work = w });
                    break;
                }
            }
            int lane = Camps.PushLane(s, d, player);
            if (lane >= 0 && SiegeTrain.Check(s, d, player, lane) == TrainResult.Ok && p.Gold >= (d.pace.siegeTrain.costGold + SpareGold) * 1000L)
                output.Add(new SendSiegeTrain { Player = player, Lane = lane });
        }
    }
}
