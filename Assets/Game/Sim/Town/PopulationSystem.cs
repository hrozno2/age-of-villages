namespace AgeOfVillages.Sim
{
    public static class PopulationSystem
    {
        public static void Step(MatchState s, GameDefs d)
        {
            // Housing comes only from complete buildings.
            for (int i = 0; i < s.Players.Length; i++) s.Players[i].PopulationCap = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Complete && b.Owner >= 0 && b.Owner < s.Players.Length)
                    s.Players[b.Owner].PopulationCap += d.buildings[b.Def].housing;
            }
        }
    }
}
