namespace AgeOfVillages.Sim
{
    public static class EconomySystem
    {
        const int TicksPerMinute = 600;

        public static void Step(MatchState s, GameDefs d)
        {
            AssignWorkers(s, d);
            for (int i = 0; i < s.Buildings.Count; i++) Produce(s, d, s.Buildings[i]);
        }

        // Assigned is kept between ticks and changed by SetWorkers. Each tick: sites and untouched unpowered buildings
        // hold no one; if the people left (not enlisted) are fewer than those assigned, workers come off the last-built
        // buildings first; buildings the player never set by hand top themselves up from the free people in list
        // order. A building is staffed by its assigned people while it is complete and, if it needs power, powered.
        static void AssignWorkers(MatchState s, GameDefs d)
        {
            int players = s.Players.Length;
            var available = new int[players];
            var assigned = new int[players];
            for (int p = 0; p < players; p++) available[p] = Available(s.Players[p]);

            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                if (!b.Complete || def.workers <= 0 || b.Owner < 0 || b.Owner >= players) b.Assigned = 0;
                else if (!b.HandSet && !CanWork(def, b)) b.Assigned = 0;
                else if (b.Assigned > def.workers) b.Assigned = def.workers;
                else if (b.Assigned < 0) b.Assigned = 0;
                if (b.Assigned > 0) assigned[b.Owner] += b.Assigned;
            }

            for (int i = s.Buildings.Count - 1; i >= 0; i--)
            {
                var b = s.Buildings[i];
                if (b.Assigned <= 0) continue;
                int over = assigned[b.Owner] - available[b.Owner];
                if (over <= 0) continue;
                int take = over < b.Assigned ? over : b.Assigned;
                b.Assigned -= take;
                assigned[b.Owner] -= take;
            }

            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                if (b.HandSet || !b.Complete || def.workers <= 0 || b.Owner < 0 || b.Owner >= players || !CanWork(def, b)) continue;
                int free = available[b.Owner] - assigned[b.Owner];
                int want = def.workers - b.Assigned;
                int add = want < free ? want : free;
                if (add <= 0) continue;
                b.Assigned += add;
                assigned[b.Owner] += add;
            }

            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                b.Workers = b.Complete && CanWork(d.buildings[b.Def], b) ? b.Assigned : 0;
            }
        }

        static int Available(PlayerState p)
        {
            int free = p.Population - p.Enlisted;
            return free > 0 ? free : 0;
        }

        static bool CanWork(BuildingDef def, Building b)
        {
            return !def.requiresPower || b.Powered;
        }

        /// <summary>People of this player neither enlisted nor assigned to a building; never below 0. Read-only.</summary>
        public static int FreeWorkers(MatchState s, GameDefs d, int player)
        {
            if (player < 0 || player >= s.Players.Length) return 0;
            int free = Available(s.Players[player]);
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Owner == player) free -= s.Buildings[i].Assigned;
            return free > 0 ? free : 0;
        }

        /// <summary>
        /// What the player's buildings producing this resource ("Food", "Wood" or "Gold") make a minute as staffed
        /// now, in milli-units. Read-only; for the HUD and the bot.
        /// </summary>
        public static long OutputPerMinute(MatchState s, GameDefs d, int player, string resource)
        {
            long total = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && d.buildings[b.Def].produces == resource) total += BuildingOutputPerMinute(s, d, b);
            }
            return total;
        }

        /// <summary>
        /// What the player's stock of this resource ("Food", "Wood" or "Gold") gains a minute at the town's present
        /// state, in milli-units: its buildings' output as staffed now, plus pointGoldPerMinute for each capture point
        /// it holds (gold), less what its people eat (food) and what its running generators burn (wood: complete,
        /// staffed, and the town has wood). Spending (buildings, recruits, trades) is not a rate and is left out.
        /// 0 for anything else. Read-only; for the HUD.
        /// </summary>
        public static long RatePerMinute(MatchState s, GameDefs d, int player, string resource)
        {
            if (player < 0 || player >= s.Players.Length) return 0;
            var p = s.Players[player];
            switch (resource)
            {
                case "Food":
                    return OutputPerMinute(s, d, player, resource) - (long)p.Population * d.rules.foodPerPersonPerMinute * 1000;
                case "Gold":
                {
                    long gold = OutputPerMinute(s, d, player, resource);
                    for (int i = 0; i < s.Points.Length; i++)
                        if (s.Points[i].Owner == player) gold += (long)d.rules.pointGoldPerMinute * 1000;
                    return gold;
                }
                case "Wood":
                {
                    long wood = OutputPerMinute(s, d, player, resource);
                    if (p.Wood <= 0) return wood;
                    for (int i = 0; i < s.Buildings.Count; i++)
                    {
                        var b = s.Buildings[i];
                        var def = d.buildings[b.Def];
                        if (b.Owner == player && def.powerRadius > 0 && b.Complete && b.Workers > 0)
                            wood -= (long)def.woodBurnPerMinute * 1000;
                    }
                    return wood;
                }
                default:
                    return 0;
            }
        }

        /// <summary>What this building makes a minute as staffed now, in milli-units of what it produces.</summary>
        public static long BuildingOutputPerMinute(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            if (!b.Complete || b.Workers <= 0 || def.workers <= 0 || def.outputPerMinute <= 0) return 0;
            return (long)def.outputPerMinute * 1000 * b.Workers * OutputPercent(s, d, b) / (def.workers * 100L);
        }

        // 100 plus the building's Output modifiers, never below 0.
        static int OutputPercent(MatchState s, GameDefs d, Building b)
        {
            int percent = 100 + Modifiers.Percent(s, d, b, Stat.Output);
            return percent < 0 ? 0 : percent;
        }

        static void Produce(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            if (b.Workers <= 0 || def.workers <= 0 || def.outputPerMinute <= 0) return;

            int percent = OutputPercent(s, d, b);

            // milli-units per tick = outputPerMinute * 1000 * Workers * percent / (workers * 100 * 600), kept exact by
            // carrying the numerator's remainder to the next tick.
            long denominator = (long)def.workers * 100 * TicksPerMinute;
            long numerator = (long)def.outputPerMinute * 1000 * b.Workers * percent + b.OutputRemainder;
            int whole = (int)(numerator / denominator);
            b.OutputRemainder = (int)(numerator % denominator);

            var p = s.Players[b.Owner];
            switch (def.produces)
            {
                case "Food": p.Food += whole; break;
                case "Wood": p.Wood += whole; break;
                case "Gold": p.Gold += whole; break;
            }
        }
    }
}
