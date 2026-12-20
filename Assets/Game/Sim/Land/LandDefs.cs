using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The land round's numbers, the "land" block of defs.json. A missing block turns the round off; the one-lane
    /// and three-lane maps never use it.</summary>
    [Serializable]
    public class LandRules
    {
        /// <summary>The build zone's radius in tiles by town hall tier, tier 1 first (see <see cref="TownGrowth"/>).</summary>
        public List<int> townRadius;
    }
}
