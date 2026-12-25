using System;

namespace AgeOfVillages.Sim
{
    /// <summary>One hall tier: its name and what reaching it costs (whole units) and takes. The first is the start.</summary>
    [Serializable]
    public class HallTierDef
    {
        public string name;
        public int costWood, costGold, costStone, ticks;
    }

    /// <summary>
    /// One research, bought at a building of def id <c>building</c> once the hall is at least <c>hallTier</c> and the
    /// research <c>requires</c> (an id, or "") is done. stat: CreepHp, CreepDamage, CreepRange, CreepSpeed or
    /// LaneTowerHp; unit "" means every creep; amount is a percent.
    /// </summary>
    [Serializable]
    public class ResearchDef
    {
        public string id, name, building, requires, stat, unit;
        public int hallTier, costWood, costGold, ticks, amount;
    }
}
