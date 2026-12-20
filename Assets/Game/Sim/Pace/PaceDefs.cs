using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The pace of a match on the Badlands maps: three acts opened by the hall's tiers, four founding buildings, and
    /// three late things worth saving for. Off (on = false, or any other map) the match plays as before.
    /// </summary>
    [Serializable]
    public class PaceRules
    {
        public bool on;
        /// <summary>Ticks to the first wave.</summary>
        public int firstWaveTicks;
        /// <summary>The first hero asks for a build from pickFromTicks on, the next pickGapTicks after it, one at a time.</summary>
        public int pickFromTicks, pickGapTicks;
        /// <summary>What the hall's first upgrade costs here.</summary>
        public int firstTierWood, firstTierGold, firstTierTicks;
        /// <summary>The ticks from which the bot keeps the next tier's price in stock, by tier (see gather.botSaveTierTicks).</summary>
        public List<int> botSaveTierTicks;
        /// <summary>The hall tier that opens each of these buildings and this research.</summary>
        public List<PaceUnlock> buildings, research;
        /// <summary>The tier that opens discounts, provisions, bounties and hired hands; hauler escorts; and three-star soldiers.</summary>
        public int helpsTier, escortTier, starThreeTier;
        /// <summary>The tier that opens the first Town Wall level.</summary>
        public int wallTier;
        public List<PaceAct> acts;
        public OpeningRules openings;
        public MasterworkRules masterworks;
        public SiegeTrainRules siegeTrain;
        public LandmarkRules landmarks;
    }

    [Serializable]
    public class PaceUnlock { public int tier; public List<string> ids; }

    [Serializable]
    public class PaceAct { public string name, text; }

    [Serializable]
    public class OpeningRules
    {
        public List<OpeningDef> list;
        /// <summary>Sheriff: the posse's riders, and what a monster camp its side clears pays the town.</summary>
        public UnitDef posseUnit;
        /// <summary>The soldier it is drawn as.</summary>
        public string posseLooks;
        public int posseCount, posseFirstTicks, posseBackTicks, posseHpPercentPerAct, campFood, campGold;
        /// <summary>Mine: a lot of food for gold, and the wait between two.</summary>
        public int foodLot, foodGold, foodWaitTicks;
    }

    [Serializable]
    public class OpeningDef
    {
        public string building, name, text;
        /// <summary>Percent more growth, percent off buildings (negative), extra work in percent, and gold for each hero at once.</summary>
        public int growthPercent, costPercent, workPercent, heroStake;
        public bool posse, buysFood;
        /// <summary>The bot's chance to open this way, and its first buildings.</summary>
        public int botWeight;
        public List<string> botFirst;
    }

    [Serializable]
    public class MasterworkRules
    {
        public int tier, price;
        /// <summary>A hero that asked and got no answer chooses for itself after this many ticks.</summary>
        public int timeoutTicks;
        public List<MasterworkDef> list;
    }

    [Serializable]
    public class MasterworkDef
    {
        public string id, name, text;
        /// <summary>The hero must carry an item of one of these families.</summary>
        public List<string> families;
        /// <summary>Percent more damage, and on top of it against buildings.</summary>
        public int damagePercent, buildingPercent;
        /// <summary>Hits also strike enemies this near the target, for this percent.</summary>
        public int cleavePercent, cleaveRadius;
        /// <summary>A killing blow leaves the hero with this percent of its health instead, once in windTicks.</summary>
        public int windPercent, windTicks;
        /// <summary>Own units this near move faster, take less damage, and get back this percent of their health a second.</summary>
        public int auraRadius, auraSpeed, auraArmor, auraHeal;
        /// <summary>Every stormTicks the nearest stormTargets enemies within stormRadius take this percent of the hero's damage.</summary>
        public int stormTicks, stormRadius, stormTargets, stormPercent;
    }

    [Serializable]
    public class SiegeTrainRules
    {
        public int tier, costWood, costGold;
        /// <summary>Gold that heroes with a masterwork must have together; they pay it in equal shares.</summary>
        public int purseGold;
        /// <summary>Both sides are told this many ticks before it leaves the hall; waitTicks between two of one side.</summary>
        public int warnTicks, waitTicks;
        public UnitDef unit;
        /// <summary>The soldier it counts as where one is needed.</summary>
        public string looks;
        /// <summary>Own units this near take this much less damage; what the side that stops it is paid.</summary>
        public int guardRadius, guardPercent, stopGold;
        /// <summary>How many creeps it counts for when heroes look where they are needed.</summary>
        public int weight;
    }

    [Serializable]
    public class LandmarkRules
    {
        /// <summary>Every 10 ticks each hero with a masterwork gives up to this much gold to a landmark being built, for this many ticks of work.</summary>
        public int giftGold, giftTicks;
        public List<LandmarkDef> list;
    }

    [Serializable]
    public class LandmarkDef
    {
        public BuildingDef building;
        public string text;
        /// <summary>The town direction (comps.focuses) whose bot builds it.</summary>
        public string focus;
        /// <summary>Percent off heroes' wait after a fall; percent of health heroes get back every ten seconds.</summary>
        public int respawnPercent, healPercent;
        /// <summary>Percent more damage for the side's heroes and soldiers.</summary>
        public int damagePercent;
        /// <summary>Percent less damage to the side's buildings, and percent of health its lane towers mend every ten seconds.</summary>
        public int guardPercent, mendPercent;
        /// <summary>A siege train leaves by itself, for nothing, this often.</summary>
        public int trainTicks;
    }
}
