using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // Plain serializable data read from defs.json with JsonUtility: public fields only, no properties, no dictionaries.
    // Resource amounts here are whole units; systems multiply by 1000 when they apply them.

    [Serializable]
    public class GameDefs
    {
        public RulesDef rules;
        public List<BuildingDef> buildings;
        public List<UnitDef> units;
        public List<TraitDef> traits;
    }

    [Serializable]
    public class RulesDef
    {
        public int waveIntervalTicks, buildZoneRadius, startFood, startWood, startGold, startPopulation,
            foodPerPersonPerMinute, growthThreshold, starveIntervalTicks, capturePointRadius, captureTicks, pointGoldPerMinute,
            boardRows, boardCols, tokensPerMilitaryBuilding, enemyBuildingPathCost, builderSpeed, aggroExtraRange,
            poweredTowerSplashRadius;
        /// <summary>A marketplace trade: marketLot wood or food for marketSellGold gold, or marketBuyGold gold for
        /// marketLot wood or food; then the market waits marketCooldownTicks.</summary>
        public int marketLot, marketSellGold, marketBuyGold, marketCooldownTicks;
        /// <summary>Newly gained recruits join the board by themselves only while at least this many people would
        /// still be working afterwards.</summary>
        public int autoEnlistMinWorkers;
        /// <summary>Percent of damage a shielded lane structure takes (25 = it takes 75% less).</summary>
        public int shieldedDamagePercent;
        /// <summary>Gold the town of the attacker receives when an enemy lane tower is destroyed.</summary>
        public int towerBountyGold;
    }

    /// <summary>category: Town, Economy, Military or Defence, the build bar tab it is on.</summary>
    [Serializable]
    public class BuildingDef
    {
        public string id, name, category;
        public int width, height, costWood, costGold, buildTicks, hp, workers, housing;
        public string requiresTerrain, produces;
        public int outputPerMinute, woodBurnPerMinute, powerRadius, growthPoints;
        public string unlocksUnit;
        public bool isIndustry, requiresPower;
        public int towerRange, towerDamage, towerCooldownTicks;
        /// <summary>0 for buildings the player places; 1 outer tower, 2 inner tower, 3 town hall. A lane structure is
        /// shielded while one with a lower tier of its owner stands.</summary>
        public int laneTier;
        public List<ModifierDef> modifiers;
    }

    /// <summary>
    /// stat: Output, Growth, UnitDamage or TowerDamage.
    /// source: AdjacentBuilding, BuildingInRadius, TerrainInRadius or Powered.
    /// sourceId: a building id, a Terrain name, or @industry (unused for Powered).
    /// maxPercent caps the total; a negative percentEach with a negative maxPercent is a floor.
    /// </summary>
    [Serializable]
    public class ModifierDef
    {
        public string stat, source, sourceId;
        public int radius, percentEach, maxPercent;
    }

    /// <summary>targeting: Nearest or BackLine. preferredRow: Front, Middle or Back, the board row its newly gained
    /// tokens fill first.</summary>
    [Serializable]
    public class UnitDef
    {
        public string id, name;
        public int hp, damage, range, cooldownTicks, speed, splashRadius, costFood, costGold;
        public string targeting, preferredRow;
        public List<string> traits;
    }

    /// <summary>stat: Hp, Damage or AttackSpeed. thresholds and percents are parallel lists.</summary>
    [Serializable]
    public class TraitDef
    {
        public string id, name, stat;
        public List<int> thresholds, percents;
    }
}
