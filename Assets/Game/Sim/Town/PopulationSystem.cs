namespace AgeOfVillages.Sim
{
    public static class PopulationSystem
    {
        const int TicksPerMinute = 600;

        public static void Step(MatchState s, GameDefs d)
        {
            // Housing comes only from complete buildings.
            for (int i = 0; i < s.Players.Length; i++) s.Players[i].PopulationCap = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Complete && b.Owner >= 0 && b.Owner < s.Players.Length)
                    s.Players[b.Owner].PopulationCap += TownTech.Housing(s, d, b);
            }

            for (int p = 0; p < s.Players.Length; p++)
            {
                Eat(s.Players[p], d);
                var player = s.Players[p];
                if (player.Food > 0)
                {
                    player.StarveProgress = 0;
                    Grow(s, d, p);
                }
                else
                {
                    Starve(player, d);
                }
            }
        }

        /// <summary>Milli-food the player's people eat a minute: Population * foodPerPersonPerMinute. Read-only.</summary>
        public static long FoodEatenPerMinute(PlayerState p, GameDefs d)
        {
            return (long)p.Population * d.rules.foodPerPersonPerMinute * 1000;
        }

        // People eat FoodEatenPerMinute / 600 milli-food per tick; the fraction is carried in FoodRemainder.
        static void Eat(PlayerState p, GameDefs d)
        {
            long numerator = FoodEatenPerMinute(p, d) + p.FoodRemainder;
            long meal = numerator / TicksPerMinute;
            if (meal >= p.Food)
            {
                // Nothing left to owe against: the store empties and the fraction is dropped.
                p.Food = 0;
                p.FoodRemainder = 0;
            }
            else
            {
                p.Food -= (int)meal;
                p.FoodRemainder = (int)(numerator % TicksPerMinute);
            }
        }

        // Only while there is room. Above the cap (housing was lost) nobody dies and progress simply stops.
        static void Grow(MatchState s, GameDefs d, int player)
        {
            var p = s.Players[player];
            if (p.Population >= p.PopulationCap) return;

            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!b.Complete || b.Owner != player) continue;
                int points = d.buildings[b.Def].growthPoints;
                if (points <= 0) continue;
                int percent = 100 + Modifiers.Percent(s, d, b, Stat.Growth) + FactionSystem.GrowthPercent(s, d, player) + Openings.GrowthPercent(s, d, player) // factions round
                    + StreamNeighbours.Percent(s, d, b, StreamNeighbours.Growth);
                if (percent < 0) percent = 0;
                p.GrowthProgress += points * percent / 100;
            }

            if (p.GrowthProgress >= d.rules.growthThreshold)
            {
                p.Population++;
                p.GrowthProgress -= d.rules.growthThreshold;
            }
        }

        static void Starve(PlayerState p, GameDefs d)
        {
            if (p.Population <= d.rules.starveFloor) { p.StarveProgress = 0; return; }
            p.StarveProgress++;
            if (p.StarveProgress >= d.rules.starveIntervalTicks)
            {
                p.Population--;
                p.StarveProgress = 0;
            }
        }
    }
}
