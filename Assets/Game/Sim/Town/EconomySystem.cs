namespace AgeOfVillages.Sim
{
    /// <summary>Buffers EconomySystem reuses each tick, per player and per building; rewritten before use, so left out of the checksum.</summary>
    internal sealed class EconomyScratch
    {
        public readonly int[] Available, Assigned, Arrivals;
        public bool[] Works = new bool[0], Lean = new bool[0]; // see CanWork and Land.Lean, asked once a tick for each building

        public EconomyScratch(int players)
        {
            Available = new int[players];
            Assigned = new int[players];
            Arrivals = new int[players];
        }
    }

    public static class EconomySystem
    {
        const int TicksPerMinute = 600;

        public static void Step(MatchState s, GameDefs d)
        {
            AssignWorkers(s, d);
            for (int i = 0; i < s.Buildings.Count; i++) Produce(s, d, s.Buildings[i]);
            Relief(s, d);
        }

        // A sawmill, or a camp that gathers wood.
        static bool GivesWood(GameDefs d, int def)
        {
            return d.buildings[def].produces == "Wood" || Gathering.CampResource(d, def) == Resource.Wood;
        }

        // Playtest 4: a town with no wood building and too little wood to buy one could never build again. Its hall
        // hands out a little wood each minute until it can afford the cheapest wood building.
        static void Relief(MatchState s, GameDefs d)
        {
            int rate = d.rules.reliefWoodPerMinute;
            // Once a minute, on the minute: no state to keep, and a town that dips for a moment gets nothing.
            if (rate <= 0 || s.Tick == 0 || s.Tick % TicksPerMinute != 0) return;
            int cheapest = int.MaxValue;
            for (int i = 0; i < d.buildings.Count; i++)
                if (GivesWood(d, i) && Stream.Offered(s, d, i) && d.buildings[i].costWood < cheapest) cheapest = d.buildings[i].costWood;
            if (cheapest == int.MaxValue) return;
            for (int p = 0; p < s.Players.Length; p++)
            {
                var player = s.Players[p];
                if (player.Wood >= cheapest * 1000) continue;
                bool has = false;
                for (int i = 0; i < s.Buildings.Count && !has; i++)
                    has = s.Buildings[i].Owner == p && GivesWood(d, s.Buildings[i].Def) && !Land.Idle(s, d, s.Buildings[i]);
                if (!has) player.Wood = System.Math.Min(cheapest * 1000, player.Wood + rate * 1000);
            }
        }

        // Assigned is kept between ticks and changed by SetWorkers. Each tick: sites and untouched unpowered buildings
        // hold no one; if the people left (not enlisted) are fewer than those assigned, workers come off the last-built
        // buildings first; then buildings the player never set by hand top themselves up from the free people in list
        // order. Until the player first sets a building by hand they take anyone free, every tick. After that a worker
        // the player freed stays free: an untouched building takes what is free only once, when it opens (finished and,
        // if it needs power, powered), and otherwise only people new to work this tick (Population - Enlisted above
        // what it was last tick). A building is staffed by its assigned people while it is complete and, if it needs
        // power, powered.
        static void AssignWorkers(MatchState s, GameDefs d)
        {
            int players = s.Players.Length;
            var scratch = s.Economy ?? (s.Economy = new EconomyScratch(players));
            var available = scratch.Available;
            var assigned = scratch.Assigned;
            var arrivals = scratch.Arrivals;
            for (int p = 0; p < players; p++)
            {
                var player = s.Players[p];
                available[p] = Available(player);
                assigned[p] = 0;
                arrivals[p] = available[p] > player.WorkersSeen ? available[p] - player.WorkersSeen : 0;
                player.WorkersSeen = available[p];
            }

            if (scratch.Works.Length < s.Buildings.Count) { scratch.Works = new bool[s.Buildings.Count * 2]; scratch.Lean = new bool[s.Buildings.Count * 2]; }
            bool[] works = scratch.Works, lean = scratch.Lean;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                works[i] = CanWork(s, d, def, b);
                if (!b.Complete || def.workers <= 0 || b.Owner < 0 || b.Owner >= players) b.Assigned = 0;
                else if (!works[i] && (!b.HandSet || Land.Idle(s, d, b) || Outworks.Idle(s, d, b))) b.Assigned = 0;
                else if (b.Assigned > def.workers) b.Assigned = def.workers;
                else if (b.Assigned < 0) b.Assigned = 0;
                if (b.Assigned > 0) assigned[b.Owner] += b.Assigned;
            }

            // Land round: a town that staffs itself sends its people where a full load waits; a worked-out home vein or
            // wood is filled last, with whoever is left over.
            bool any = false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                lean[i] = !b.HandSet && b.Owner >= 0 && b.Owner < players && !s.Players[b.Owner].WorkersSetByHand && Land.Lean(s, d, b);
                if (!lean[i]) continue;
                any = true;
                assigned[b.Owner] -= b.Assigned;
                b.Assigned = 0;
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

            if (Stream.On(s)) Stream.Prioritise(s, d, assigned, available); // the core game: the buildings marked Priority first
            if (Stream.On(s)) Stream.Staff(s, d, assigned, available); // the core game: somebody in every soldier building first
            for (int n = 0; n < s.Buildings.Count * (any ? 2 : 1); n++)
            {
                int i = n % s.Buildings.Count;
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                if (n < s.Buildings.Count && lean[i]) continue;
                if (b.HandSet || !b.Complete || def.workers <= 0 || b.Owner < 0 || b.Owner >= players || !works[i]) continue;
                bool opening = !b.Opened;
                b.Opened = true;
                int free = available[b.Owner] - assigned[b.Owner];
                bool limited = s.Players[b.Owner].WorkersSetByHand && !opening;
                if (limited && arrivals[b.Owner] < free) free = arrivals[b.Owner];
                int want = def.workers - b.Assigned;
                int add = want < free ? want : free;
                if (add <= 0) continue;
                b.Assigned += add;
                assigned[b.Owner] += add;
                // Count anyone taken against the newcomers first, so later buildings never reach past them.
                arrivals[b.Owner] = arrivals[b.Owner] > add ? arrivals[b.Owner] - add : 0;
            }

            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                b.Workers = b.Complete && works[i] ? b.Assigned : 0;
            }
        }

        static int Available(PlayerState p)
        {
            int free = p.Population - p.Enlisted;
            return free > 0 ? free : 0;
        }

        internal static bool CanWork(MatchState s, GameDefs d, BuildingDef def, Building b)
        {
            return (!def.requiresPower || b.Powered) && !Land.Idle(s, d, b) && !Outworks.Idle(s, d, b); // land round: nobody works a spent site, nor by a lost Outpost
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
            total += Gathering.OutputPerMinute(s, d, player, resource);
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
                    return OutputPerMinute(s, d, player, resource) - PopulationSystem.FoodEatenPerMinute(p, d);
                case "Gold":
                {
                    long gold = OutputPerMinute(s, d, player, resource);
                    for (int i = 0; i < s.Points.Length; i++)
                        if (s.Points[i].Owner == player) gold += GoldRush.TownGold(s, d, d.rules.pointGoldPerMinute * 1000);
                    return gold;
                }
                case "Wood":
                {
                    long wood = OutputPerMinute(s, d, player, resource);
                    for (int i = 0; i < s.Buildings.Count; i++)
                    {
                        var b = s.Buildings[i];
                        if (b.Owner == player && PowerSystem.IsRunning(s, d, b)) wood -= PowerSystem.BurnPerMinute(d.buildings[b.Def]);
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

        // 100 plus the building's Output modifiers and what its levels add, never below 0.
        static int OutputPercent(MatchState s, GameDefs d, Building b)
        {
            int percent = 100 + Modifiers.Percent(s, d, b, Stat.Output) + TownTech.LevelOutputPercent(s, d, b) + Mills.BoostPercent(s, d, b);
            if (d.buildings[b.Def].produces == "Gold") percent = GoldRush.TownGold(s, d, percent); // house rules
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
