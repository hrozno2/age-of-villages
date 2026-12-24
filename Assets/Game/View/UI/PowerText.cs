using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>The power line of a building's card: nothing needs power in the core game; elsewhere an unpowered building says why in a few words (the next-step line says the rest).</summary>
    public static class PowerText
    {
        public static string Of(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            if (Stream.On(s)) return "Needs no power";
            if (b.Powered) return "Powered";
            if (!def.requiresPower) return "Unpowered";
            switch (PowerSystem.Why(s, d, b))
            {
                case PowerSystem.Lack.GeneratorIdle: return "Generator idle";
                default: return "No Generator near";
            }
        }
    }
}
