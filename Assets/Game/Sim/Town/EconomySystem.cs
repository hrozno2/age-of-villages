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

        // Rebuilt from scratch every tick: people not enlisted fill complete buildings in list order.
        static void AssignWorkers(MatchState s, GameDefs d)
        {
            var available = new int[s.Players.Length];
            for (int p = 0; p < available.Length; p++)
            {
                int free = s.Players[p].Population - s.Players[p].Enlisted;
                available[p] = free > 0 ? free : 0;
            }
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                b.Workers = 0;
                var def = d.buildings[b.Def];
                if (!b.Complete || b.Owner < 0 || b.Owner >= available.Length) continue;
                if (def.requiresPower && !b.Powered) continue;
                int take = def.workers < available[b.Owner] ? def.workers : available[b.Owner];
                b.Workers = take;
                available[b.Owner] -= take;
            }
        }

        static void Produce(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            if (b.Workers <= 0 || def.workers <= 0 || def.outputPerMinute <= 0) return;

            int percent = 100 + Modifiers.Percent(s, d, b, Stat.Output);
            if (percent < 0) percent = 0;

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
