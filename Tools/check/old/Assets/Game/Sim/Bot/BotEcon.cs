using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Economy catch-up round: how the bot uses the round (Badlands). It turns the catch-up discount on whenever its
    /// heroes are behind enough for it; provisions on while it has food to spare; patches a hurt lane tower when wood is
    /// plentiful; posts bounties with gold to spare; hires hands while its board is thin and food plentiful;
    /// feasts when its store is full and its heroes are fighting or grouping.
    /// </summary>
    public static class BotEcon
    {
        public static void Think(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (!EconSystem.Active(s, d) || d.econ.bot == null) return;
            var side = EconSystem.Side(s, player);
            var r = d.econ.bot;
            var p = s.Players[player];
            if (!Stream.On(s) && !side.DiscountOn && EconSystem.AllowedPercent(s, d, player) > 0) output.Add(new SetDiscount { Player = player, On = true });
            if (r.feastAboveFood > 0 && p.Food >= r.feastAboveFood * 1000L && EconSystem.CheckFeast(s, d, player) == EconResult.Ok)
            {
                // Loss-feedback round: a feast when the store is full and the heroes are in a fight or grouping.
                int busy = 0;
                foreach (var h in s.Heroes)
                    if (h.Owner == player && h.UnitId != 0 && (h.Mode == HeroMode.Fight || h.Mode == HeroMode.Group)) busy++;
                if (busy >= System.Math.Max(1, r.feastHeroes)) output.Add(new Feast { Player = player });
            }
            if (s.Tick < r.fromTicks) return; // the town grows first
            if (Stream.On(s)) { Repair(s, d, player, output); return; } // the core game: the helps a player has there
            if (!side.Provisions && p.Food >= r.provisionAboveFood * 1000L) output.Add(new SetProvisions { Player = player, On = true });
            else if (side.Provisions && p.Food < r.provisionAboveFood * 500L) output.Add(new SetProvisions { Player = player, On = false });
            Repair(s, d, player, output);
            if (p.Gold >= r.bountyAboveGold * 1000L && EconSystem.CheckBounty(s, d, player) == EconResult.Ok)
                output.Add(new PostBounty { Player = player });
            if (p.Food >= r.hireAboveFood * 1000L && EconSystem.CheckHire(s, d, player) == EconResult.Ok)
            {
                int tokens = 0;
                foreach (var x in p.BoardSlots) if (x >= 0) tokens++;
                if (tokens < r.hireBelowTokens) output.Add(new HireHands { Player = player });
            }
        }

        // The first badly hurt lane tower, when there is wood to spare.
        static void Repair(MatchState s, GameDefs d, int player, List<Command> output)
        {
            var r = d.econ.bot;
            if (s.Players[player].Wood < r.repairAboveWood * 1000L) return;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != player || b.Hp <= 0 || !EconSystem.IsLaneTower(d, b)) continue;
                if ((long)b.Hp * 100 >= (long)TownTech.MaxHp(s, d, b) * r.repairBelowHpPercent) continue;
                if (EconSystem.CheckRepair(s, d, player, b.Id) != EconResult.Ok) continue;
                output.Add(new RepairLaneTower { Player = player, BuildingId = b.Id });
                return;
            }
        }
    }
}
