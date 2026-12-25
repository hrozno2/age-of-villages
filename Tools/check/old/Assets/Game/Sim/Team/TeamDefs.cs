using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// A hero's one automatic ability. kind is Burst, Hymn, Chain, Stun or Ambush. Ranges and radii are milli-tiles,
    /// times are ticks; a field the kind does not use stays 0.
    /// </summary>
    [Serializable]
    public class AbilityDef
    {
        public string id, name, kind;
        public int cooldownTicks, range, radius, targets, damage, heal, stunTicks, belowPercent, quietTicks,
            bondPercent, bondExtraTargets, bondCap;
        /// <summary>Demolish: damage to each unit near the struck structure.</summary>
        public int splashDamage;
    }

    /// <summary>
    /// Which creeps a hero is bonded to. kind is Trait (id a trait id), Row (id Front, Middle or Back) or Unit
    /// (id a unit id).
    /// </summary>
    [Serializable]
    public class BondDef
    {
        public string kind, id;
    }

    /// <summary>One entry of the Badlands slot table: which hero stands in this team slot, in which lane, and whether it roams.</summary>
    [Serializable]
    public class RosterSlot
    {
        public string hero;
        public int lane;
        public bool roams;
    }
}
