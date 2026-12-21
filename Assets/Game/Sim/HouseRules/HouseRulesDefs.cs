using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // Plain serializable data read from the "houseRules" block of defs.json with JsonUtility: public fields only.
    [Serializable]
    public class HouseRuleDef
    {
        public string id, name, blurb;
        /// <summary>The name where room is short (the setup's strip, the match's row).</summary>
        public string shortName;
    }

    /// <summary>Gold Rush Fever's numbers (see <see cref="GoldRush"/>).</summary>
    [Serializable]
    public class GoldRushRules
    {
        /// <summary>Percent added to the town's gold income: mines, gold loads and capture points.</summary>
        public int townGoldPercent;
        /// <summary>Percent added to what every hero's purse earns by the minute.</summary>
        public int purseGoldPercent;
        /// <summary>Percent of a fallen hero's purse that is left on the ground, when that is at least sackMinGold whole gold.</summary>
        public int sackPursePercent, sackMinGold;
        /// <summary>Ticks a sack lies before it is lost, and how many lie at once (the oldest goes first).</summary>
        public int sackLifeTicks, maxSacks;
        /// <summary>An idle hauler within fetchTiles of a sack walks to it, unless an enemy stands within fetchDangerTiles of the sack.</summary>
        public int fetchTiles, fetchDangerTiles;
    }

    /// <summary>The Bounty Board's numbers (see <see cref="BountyBoard"/>).</summary>
    [Serializable]
    public class BountyRules
    {
        /// <summary>The first posting, the ticks between postings, and how long a mark stays up.</summary>
        public int firstTick, everyTicks, markTicks;
        /// <summary>How many free upgrade steps a town can have waiting.</summary>
        public int maxFreeSteps;
        /// <summary>Milli-tiles within which a hero that is not careful goes for the marked enemy hero before anyone else.</summary>
        public int huntReach;
    }

    /// <summary>The Eclipse's numbers (see <see cref="Eclipse"/>).</summary>
    [Serializable]
    public class EclipseRules
    {
        /// <summary>Percent on the range of ranged fighters and heroes who stand in the dark (negative).</summary>
        public int rangedRangePercent;
        /// <summary>Tiles round a lit building's footprint that its lamps light.</summary>
        public int litTiles;
        /// <summary>The building a bot adds for its light, how many, from which tick, and the stock it keeps.</summary>
        public string botLamp;
        public int botLamps, botLampFromTick, botReserveWood, botReserveGold;
    }

    [Serializable]
    public class HouseRulesDef
    {
        public List<HouseRuleDef> rules;
        public GoldRushRules goldRush;
        public BountyRules bounty;
        public EclipseRules eclipse;
        public StreamRules stream;
    }
}
