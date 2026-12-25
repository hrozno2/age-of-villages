using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>The power line of a building's card: in the core game only the electric buildings need a Generator, and an unpowered one says why in a few words (the next-step line says the rest).</summary>
    public static class PowerText
    {
        /// <summary>What an electric building asks for, said on its card and on the ghost while it is placed.</summary>
        public static string Need(GameDefs d) { return "it works only with a Generator within " + d.buildings[DefIndex.Building(d, "generator")].powerRadius + " tiles"; }

        public static string Of(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            if (Stream.On(s) && !def.requiresPower) return "Needs no power";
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
