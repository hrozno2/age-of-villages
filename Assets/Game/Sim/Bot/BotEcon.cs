using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Economy catch-up round: how the bot uses the round (Badlands). It turns the catch-up discount on whenever its
    /// heroes are behind enough for it; provisions on while it has food to spare; patches a hurt lane tower when wood is
    /// plentiful; posts bounties with gold to spare; hires hands while its board is thin and food plentiful.
    /// </summary>
    public static class BotEcon
    {
        public static void Think(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (!EconSystem.Active(s, d) || d.econ.bot == null) return;
            var side = EconSystem.Side(s, player);
            var r = d.econ.bot;
            var p = s.Players[player];
            if (!side.DiscountOn && EconSystem.AllowedPercent(s, d, player) > 0) output.Add(new SetDiscount { Player = player, On = true });
            if (s.Tick < r.fromTicks) return; // the town grows first
            if (!side.Provisions && p.Food >= r.provisionAboveFood * 1000L) output.Add(new SetProvisions { Player = player, On = true });
            else if (side.Provisions && p.Food < r.provisionAboveFood * 500L) output.Add(new SetProvisions { Player = player, On = false });
            if (p.Wood >= r.repairAboveWood * 1000L)
                foreach (var b in s.Buildings)
                {
                    if (b.Owner != player || b.Hp <= 0 || !EconSystem.IsLaneTower(d, b)) continue;
                    if ((long)b.Hp * 100 >= (long)TownTech.MaxHp(s, d, b) * r.repairBelowHpPercent) continue;
                    if (EconSystem.CheckRepair(s, d, player, b.Id) != EconResult.Ok) continue;
                    output.Add(new RepairLaneTower { Player = player, BuildingId = b.Id });
                    break;
                }
            if (p.Gold >= r.bountyAboveGold * 1000L && EconSystem.CheckBounty(s, d, player) == EconResult.Ok)
                output.Add(new PostBounty { Player = player });
            if (p.Food >= r.hireAboveFood * 1000L && EconSystem.CheckHire(s, d, player) == EconResult.Ok)
            {
                int tokens = 0;
                foreach (var x in p.BoardSlots) if (x >= 0) tokens++;
                if (tokens < r.hireBelowTokens) output.Add(new HireHands { Player = player });
            }
        }
    }
}
