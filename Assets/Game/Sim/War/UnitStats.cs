namespace AgeOfVillages.Sim
{
    /// <summary>Which def a unit's stats come from: a hero reads its hero def's unit, every other unit its unit def.</summary>
    public static class UnitStats
    {
        public static UnitDef Of(MatchState s, GameDefs d, Unit u)
        {
            return u.IsHero ? d.heroes[s.Heroes[u.Owner].Def].unit : d.units[u.Def];
        }
    }
}
