using System;
using System.Collections.Generic;
using System.Linq;

namespace AgeOfVillages.Sim
{
    /// <summary>What a store of each resource holds, what of it a column costs, the soldier that goes and how many, and the ticks between two looks into the stores.</summary>
    [Serializable]
    public class ColumnRules
    {
        public int store, cost, count, everyTicks;
        public string unit;
        public bool quiet; // being tried: the trail with the fewest enemy soldiers instead of the most
    }

    /// <summary>
    /// What the core game's towns do with more than they can spend: a full store of food, wood or gold sends a column of
    /// wagons down the trail with the most enemy soldiers. By itself, for the computer's towns too, one column at a time.
    /// </summary>
    public static class StreamColumn
    {
        static ColumnRules Rules(GameDefs d) { return d.houseRules.stream.column; }

        internal static void Step(MatchState s, GameDefs d)
        {
            var r = Rules(d);
            if (s.Tick % r.everyTicks != 0) return;
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (SeatSystem.IsOut(s, p)) continue;
                var town = s.Players[p];
                if (EconSystem.Full(s, d, p, Resource.Wood)) town.Wood -= r.cost * 1000;
                else if (EconSystem.Full(s, d, p, Resource.Gold)) town.Gold -= r.cost * 1000;
                else if (EconSystem.Full(s, d, p, Resource.Food)) town.Food -= r.cost * 1000;
                else continue;
                int quiet = Enumerable.Range(0, Lanes.Count(s.Map)).OrderBy(l => s.Units.Count(u => u.Lane == l && BuildBoard.IsFoe(s, u, p))).First();
                BuildBoard.Charge(s, d, p, r.unit, r.count, HouseRuleEventKind.Column, r.quiet ? quiet : -1);
            }
        }

        /// <summary>So many of the column's wagons, in words.</summary>
        public static string Wagons(GameDefs d, int count) { return count + " " + d.units[DefIndex.Unit(d, Rules(d).unit)].name + "s"; }

        /// <summary>The rule in one sentence, for the stocks' card.</summary>
        public static string Says(GameDefs d)
        {
            return "When this store is full, " + Rules(d).cost + " of it sends " + Wagons(d, Rules(d).count) + " down the trail with the most enemy soldiers.";
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = Rules(d);
            if (r == null) { errors.Add("houseRules.stream.column is missing"); return; }
            if (r.cost < 1 || r.cost > r.store || r.count < 1 || r.everyTicks < 1) errors.Add("houseRules.stream.column: cost must be 1 to store, count and everyTicks at least 1");
            if (DefIndex.Unit(d, r.unit) < 0 && !d.houseRules.stream.kinds.Exists(k => k.unit == r.unit)) errors.Add("houseRules.stream.column names '" + r.unit + "', which is no soldier");
        }
    }
}
